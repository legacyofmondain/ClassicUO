// SPDX-License-Identifier: BSD-2-Clause

using ClassicUO.Game.Scenes;
using ClassicUO.Game.UI.Controls;
using ClassicUO.Renderer;
using ClassicUO.Utility;
using System;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace ClassicUO.Game.UI.Gumps
{
    /// <summary>
    ///     Startup splash: covers the screen with gump art 0x111 for a few
    ///     seconds, fades out, then reveals the login gump underneath.
    /// </summary>
    internal sealed class SplashGump : Gump
    {
        private const int SPLASH_DURATION = 3000;

        private float _elapsed;
        private Action _onFinished;
        private readonly ushort _graphic;
        private readonly bool _flipped;

        // candidate splash arts; the pick is made once per launch
        private static readonly ushort[] _graphicCandidates =
        {
            0x111, // 0x117, 0x0, 0x10F, 0x110, 0x115
        };

        public SplashGump(World world, Point logicalSize, Action onFinished = null) : base(world, 0, 0)
        {
            _onFinished = onFinished;

            ushort graphic = _graphicCandidates[RandomHelper.GetValue(0, _graphicCandidates.Length - 1)];

            if (graphic == 0x0)
            {
                // gump 0x0 ships upside down and is flipped when drawn
                _flipped = true;
            }

            _graphic = graphic;

            CanMove = false;
            CanCloseWithRightClick = false;
            CanCloseWithEsc = false;
            AcceptMouseInput = true;   // swallow input while the splash is up
            AcceptKeyboardInput = true;

            Width = logicalSize.X;
            Height = logicalSize.Y;

            LayerOrder = UILayer.Over;
        }

        public override void Update()
        {
            base.Update();

            if (IsDisposed)
            {
                return;
            }

            // size in the first frames after the render targets exist: the
            // logical UI size is (0,0) while the scene is still loading
            Rectangle ui = Client.Game.UiLogicalRectangle;

            if (ui.Width > 0 && ui.Height > 0)
            {
                Width = ui.Width;
                Height = ui.Height;
            }

            _elapsed += Time.Delta * 1000f;

            if (_elapsed >= SPLASH_DURATION)
            {
                Action action = _onFinished;
                _onFinished = null;

                Dispose();

                action?.Invoke();
            }
        }

        private void DrawSplashArt(
            UltimaBatcher2D batcher,
            ushort graphic,
            int x,
            int y,
            Vector3 hueVector,
            float layerDepth,
            bool flipped
        )
        {
            ref readonly var gumpInfo = ref Client.Game.UO.Gumps.GetGump(graphic);

            if (gumpInfo.Texture == null || gumpInfo.UV.Width == 0 || gumpInfo.UV.Height == 0)
            {
                return;
            }

            if (flipped)
            {
                // gump 0x0 ships upside down: flip it vertically in place
                batcher.Draw(
                    gumpInfo.Texture,
                    new Rectangle(x, y, Width, Height),
                    gumpInfo.UV,
                    hueVector,
                    0f,
                    Vector2.Zero,
                    SpriteEffects.FlipVertically,
                    layerDepth
                );
            }
            else
            {
                // unflipped: plain top-left draw
                batcher.Draw(
                    gumpInfo.Texture,
                    new Rectangle(x, y, Width, Height),
                    gumpInfo.UV,
                    hueVector,
                    layerDepth
                );
            }
        }

        public override bool AddToRenderLists(RenderLists renderLists, int x, int y, ref float layerDepthRef)
        {
            const float alpha = 1f;

            float layerDepth = layerDepthRef;
            Vector3 hueVector = ShaderHueTranslator.GetHueVector(0, false, alpha);

            renderLists.AddGumpNoAtlas(batcher =>
            {
                // black backdrop, then the splash art stretched over it
                batcher.Draw(
                    SolidColorTextureCache.GetTexture(Color.Black),
                    new Rectangle(x, y, Width, Height),
                    hueVector,
                    layerDepth
                );

                DrawSplashArt(batcher, _graphic, x, y, hueVector, layerDepth, _flipped);

                return true;
            });

            return base.AddToRenderLists(renderLists, x, y, ref layerDepthRef);
        }
    }
}
