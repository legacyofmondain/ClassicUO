// SPDX-License-Identifier: BSD-2-Clause

using ClassicUO.Game.Scenes;
using ClassicUO.Game.UI.Controls;
using ClassicUO.Renderer;
using System;
using Microsoft.Xna.Framework;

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

        public SplashGump(World world, Point logicalSize, Action onFinished = null) : base(world, 0, 0)
        {
            _onFinished = onFinished;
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

                ref readonly var gumpInfo = ref Client.Game.UO.Gumps.GetGump(0x111);

                if (gumpInfo.Texture != null && gumpInfo.UV.Width > 0 && gumpInfo.UV.Height > 0)
                {
                    batcher.Draw(
                        gumpInfo.Texture,
                        new Rectangle(x, y, Width, Height),
                        gumpInfo.UV,
                        hueVector,
                        layerDepth
                    );
                }

                return true;
            });

            return base.AddToRenderLists(renderLists, x, y, ref layerDepthRef);
        }
    }
}
