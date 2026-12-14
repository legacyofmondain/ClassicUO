// SPDX-License-Identifier: BSD-2-Clause

using ClassicUO.Game.Managers;
using ClassicUO.Input;
using ClassicUO.Game.Scenes;
using ClassicUO.Game.UI.Controls;
using ClassicUO.Renderer;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Audio;
using Microsoft.Xna.Framework.Graphics;
using System;
using System.Collections.Generic;

namespace ClassicUO.Game.UI.Gumps
{
    /// <summary>
    ///     Fullscreen .bik intro playback: decodes the original game videos with
    ///     libbinkdec, plays their audio through FNA, and hands over to the next
    ///     video (or the splash) when done. Left click skips the current video.
    /// </summary>
    internal sealed class IntroVideoGump : Gump
    {
        private readonly List<string> _videos;
        private Action _onCompleted;
        private Color[] _frameBuffer;

        private BinkVideoDecoder _decoder;
        private Texture2D _texture;
        private DynamicSoundEffectInstance _audio;
        private Point _uiSize;
        private float _frameAccumulator;
        private bool _finishedSequence;
        private const uint CAPTION_START_SECONDS = 7;

        private readonly string[] _captions;
        private uint _captionStartFrames;
        private int _lastCaptionIndex = -1;
        private RenderedText _captionText;

        public IntroVideoGump(World world, List<string> videos, Action onCompleted, string[] captions = null) : base(world, 0, 0)
        {
            _captions = captions;
            CanMove = false;
            CanCloseWithRightClick = false;
            CanCloseWithEsc = false;
            AcceptMouseInput = true;
            AcceptKeyboardInput = true;

            _videos = videos;
            _onCompleted = onCompleted;

            // the gump renders into the UI render target, which is the UI
            // logical size (the letterboxed/640x480 space), not the window
            Rectangle ui = Client.Game.UiLogicalRectangle;
            _uiSize = new Point(Math.Max(320, ui.Width), Math.Max(240, ui.Height));
            Width = _uiSize.X;
            Height = _uiSize.Y;

            LayerOrder = UILayer.Over;

            OpenNextVideo();
        }

        private void OpenNextVideo()
        {
            while (_videos.Count > 0)
            {
                string path = _videos[0];
                _videos.RemoveAt(0);

                var decoder = new BinkVideoDecoder();

                if (!decoder.Open(path))
                {
                    LogWarn($"intro video could not be opened: {path}");
                    continue;
                }

                _decoder = decoder;
                _frameAccumulator = 0;

                // captions exist only on the intro movie and start 7 seconds in
                if (_captions != null)
                {
                    _captionStartFrames = (uint) (_decoder.FrameRate * CAPTION_START_SECONDS);
                }

                if (_audio != null)
                {
                    _audio.Stop();
                    _audio.Dispose();
                    _audio = null;
                }

                if (_decoder.AudioTrackCount > 0 && _decoder.AudioSampleRate > 0 && _decoder.AudioChannels > 0)
                {
                    try
                    {
                        _audio = new DynamicSoundEffectInstance(
                            (int) _decoder.AudioSampleRate,
                            _decoder.AudioChannels > 1 ? AudioChannels.Stereo : AudioChannels.Mono
                        );
                        _audio.Play();
                    }
                    catch (NoAudioHardwareException)
                    {
                        _audio = null;
                    }
                }

                return;
            }

            FinishSequence();
        }

        private void FinishSequence()
        {
            if (_finishedSequence)
            {
                return;
            }

            _finishedSequence = true;

            StopDecoder();

            Action action = _onCompleted;
            _onCompleted = null;

            action?.Invoke();

            Dispose();
        }

        private void StopDecoder()
        {
            _audio?.Stop();
            _audio?.Dispose();
            _audio = null;
            _decoder?.Dispose();
            _decoder = null;
            _texture?.Dispose();
            _texture = null;
        }

        public override void Update()
        {
            base.Update();

            if (_finishedSequence || IsDisposed)
            {
                return;
            }

            if (Client.Game.UiLogicalRectangle.Width > 0 && (Width != Client.Game.UiLogicalRectangle.Width || Height != Client.Game.UiLogicalRectangle.Height))
            {
                Width = Math.Max(320, Client.Game.UiLogicalRectangle.Width);
                Height = Math.Max(240, Client.Game.UiLogicalRectangle.Height);
            }

            float frameTime = _decoder != null && _decoder.FrameRate > 0
                ? 1f / _decoder.FrameRate
                : 1f / 30f;

            _frameAccumulator += Time.Delta;

            if (_frameAccumulator < frameTime)
            {
                return;
            }

            _frameAccumulator -= frameTime;

            if (!_decoder.GetNextFrame(out BinkVideoFrame frame) || frame.Y == null)
            {
                OpenNextVideo();
                return;
            }

            UploadFrame(frame);

            // audio for the decoded frame (interleaved s16 PCM)
            byte[] pcm = _decoder.GetAudioData();

            if (_audio != null && pcm != null && pcm.Length > 0)
            {
                // keep the queue small: if we fall behind, drop to real time
                if (_audio.PendingBufferCount < 6)
                {
                    _audio.SubmitBuffer(pcm);
                }
            }
        }

        private void SetCaptionText(string caption)
        {
            if (_captionText == null)
            {
                // pre-2024 UO ui font (fonts.mul): unicode font 1; hue 0x43B
                // renders the glyphs as light cyan
                _captionText = RenderedText.Create(
                    string.Empty,
                    hue: 0x43B,
                    font: 1,
                    isunicode: true
                );
            }

            if (_captionText.Text != caption)
            {
                _captionText.Text = caption;
            }
        }

        private string CurrentCaption()
        {
            if (_captions == null || _captions.Length == 0 || _decoder == null || _decoder.FrameCount == 0)
            {
                return null;
            }

            uint frameNumber = _decoder.FrameNumber;

            if (frameNumber < _captionStartFrames)
            {
                return null;
            }

            // captions spread evenly across the remainder after the start offset
            uint captionFrames = _decoder.FrameCount - _captionStartFrames;

            int index = (int) Math.Min(
                _captions.Length - 1,
                (frameNumber - _captionStartFrames) * _captions.Length / captionFrames
            );

            return index >= 0 ? _captions[index] : null;
        }

        private void UploadFrame(in BinkVideoFrame frame)
        {
            if (_texture == null || _texture.IsDisposed ||
                _texture.Width != (int) frame.Width || _texture.Height != (int) frame.Height)
            {
                _texture?.Dispose();
                _texture = new Texture2D(Client.Game.GraphicsDevice, (int) frame.Width, (int) frame.Height);
            }

            uint width = frame.Width;
            uint height = frame.Height;
            uint pitch = frame.Pitch;

            Color[] pixels;

            if (_frameBuffer != null && _frameBuffer.Length == width * height)
            {
                pixels = _frameBuffer;
            }
            else
            {
                pixels = _frameBuffer = new Color[width * height];
            }

            byte[] yPlane = frame.Y;
            byte[] uPlane = frame.U;
            byte[] vPlane = frame.V;

            for (uint row = 0; row < height; row++)
            {
                long yOffset = row * pitch;
                long uvRow = row >> 1;
                long uOffset = uvRow * (pitch >> 1);
                long vOffset = uvRow * (pitch >> 1);

                long destRow = row * width;

                for (uint col = 0; col < width; col++)
                {
                    int y = yPlane[yOffset + col];
                    int u = uPlane[uOffset + (col >> 1)] - 128;
                    int v = vPlane[vOffset + (col >> 1)] - 128;

                    int r = y + ((91881 * v) >> 16);
                    int g = y - ((22554 * u + 46802 * v) >> 16);
                    int b = y + ((116130 * u) >> 16);

                    r = r < 0 ? 0 : r > 255 ? 255 : r;
                    g = g < 0 ? 0 : g > 255 ? 255 : g;
                    b = b < 0 ? 0 : b > 255 ? 255 : b;

                    pixels[destRow + col] = new Color((byte) r, (byte) g, (byte) b);
                }
            }

            _texture.SetData(pixels);
        }

        public override bool AddToRenderLists(RenderLists renderLists, int x, int y, ref float layerDepthRef)
        {
            if (_texture != null && !_texture.IsDisposed)
            {
                float layerDepth = layerDepthRef;
                Vector3 hueVector = ShaderHueTranslator.GetHueVector(0);

                // aspect-preserving fit, centered (bars stay black)
                float scaleX = Width / (float) _texture.Width;
                float scaleY = Height / (float) _texture.Height;
                float scale = Math.Min(scaleX, scaleY);
                int drawW = (int) (_texture.Width * scale);
                int drawH = (int) (_texture.Height * scale);
                int drawX = x + (Width - drawW) / 2;
                int drawY = y + (Height - drawH) / 2;

                renderLists.AddGumpNoAtlas(batcher =>
                {
                    batcher.Draw(
                        SolidColorTextureCache.GetTexture(Color.Black),
                        new Rectangle(x, y, Width, Height),
                        hueVector,
                        layerDepth
                    );

                    batcher.Draw(
                        _texture,
                        new Rectangle(drawX, drawY, drawW, drawH),
                        hueVector,
                        layerDepth
                    );

                    // intro caption (only plays while the intro video runs)
                    // rendered with the authentic UO font via RenderedText
                    string caption = CurrentCaption();

                    if (!string.IsNullOrEmpty(caption))
                    {
                        SetCaptionText(caption);

                        Vector2 size = new Vector2(_captionText.Width, _captionText.Height);
                        Vector2 pos = new Vector2(x + (Width - size.X) / 2f, y + Height - size.Y - 20);

                        _captionText.Draw(batcher, (int) pos.X, (int) pos.Y, layerDepth, hue: 0x43B);
                    }

                    return true;
                });
            }
            else
            {
                float layerDepth = layerDepthRef;

                renderLists.AddGumpNoAtlas(batcher =>
                {
                    batcher.Draw(
                        SolidColorTextureCache.GetTexture(Color.Black),
                        new Rectangle(x, y, Width, Height),
                        ShaderHueTranslator.GetHueVector(0),
                        layerDepth
                    );

                    return true;
                });
            }

            return base.AddToRenderLists(renderLists, x, y, ref layerDepthRef);
        }

        private static void LogWarn(string message)
        {
            ClassicUO.Utility.Logging.Log.Warn(message);
        }

        protected override void OnMouseDown(int x, int y, MouseButtonType button)
        {
            base.OnMouseDown(x, y, button);

            if (_finishedSequence || IsDisposed)
            {
                return;
            }

            // skip the current video; skipping the last one ends the sequence
            if (_videos.Count > 0)
            {
                StopDecoder();
                OpenNextVideo();
            }
            else
            {
                FinishSequence();
            }
        }
    }
}
