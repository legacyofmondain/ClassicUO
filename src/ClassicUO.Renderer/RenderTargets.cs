using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using System;


namespace ClassicUO.Renderer
{
    public class RenderTargets
    {
        private RenderTarget2D _uiRenderTarget;
        private RenderTarget2D _lightRenderTarget;
        private RenderTarget2D _worldRenderTarget;

        private Rectangle _gameWindowOnScreen;
        private Rectangle _gameWindowAfterDPI;
        private Rectangle _gameWorldSceneOnScreen;
        private Rectangle _gameWorldSceneAfterDPI;

        private Func<Vector3> _lightsHue;
        private Func<BlendState> _lightsBlendState;

        private Texture2D _background;
        private SamplerState _defaultSamplerState;

        public RenderTarget2D UiRenderTarget { get => _uiRenderTarget; }
        public RenderTarget2D LightRenderTarget { get => _lightRenderTarget; }
        public RenderTarget2D WorldRenderTarget { get => _worldRenderTarget; }

        /// <summary>
        ///     Where the UI render target is presented in the back-buffer (physical
        ///     pixels). The whole window, except when a scene provides a smaller
        ///     logical UI size, in which case the UI RT is stretched over the window.
        /// </summary>
        public Rectangle UiDestinationOnScreen { get; private set; }

        /// <summary>
        ///     The UI logical size (the UI render target size): gump coordinates
        ///     and mouse positions live in this space.
        /// </summary>
        public Rectangle UiLogicalRectangle => _gameWindowAfterDPI;

        public void SetLightsConfiguration(Func<BlendState> lightsBlendState, Func<Vector3> lightsHue)
        {
            _lightsBlendState = lightsBlendState;
            _lightsHue = lightsHue;
        }

        public void EnsureSizes(GraphicsDevice graphicsDevice, Rectangle gameWindowOnScreen, Rectangle gameWorldSceneAfterDPI, float dpiScale, Point? uiLogicalSize = null)
        {
            _gameWindowOnScreen = gameWindowOnScreen;
            _gameWorldSceneOnScreen = ScaleRectangle(gameWorldSceneAfterDPI, 1/dpiScale);
            _gameWorldSceneAfterDPI = gameWorldSceneAfterDPI;

            if (uiLogicalSize.HasValue
                && uiLogicalSize.Value.X > 0
                && uiLogicalSize.Value.Y > 0
                && (uiLogicalSize.Value.X != gameWindowOnScreen.Width
                    || uiLogicalSize.Value.Y != gameWindowOnScreen.Height))
            {
                // The scene authors its UI at a smaller logical size (e.g. the
                // 640x480 login screen) but the window is bigger (fullscreen):
                // keep the render target at the logical size and present it in a
                // centered, aspect-preserving rectangle of the window, the
                // remainder being covered by the tiled background. Mouse
                // coordinates are remapped accordingly in Input.Mouse.Update.
                _gameWindowAfterDPI = ScaleRectangle(new Rectangle(0, 0, uiLogicalSize.Value.X, uiLogicalSize.Value.Y), dpiScale);

                float scaleX = (float) gameWindowOnScreen.Width / uiLogicalSize.Value.X;
                float scaleY = (float) gameWindowOnScreen.Height / uiLogicalSize.Value.Y;
                float scale = Math.Min(scaleX, scaleY);

                int destW = (int) (uiLogicalSize.Value.X * scale);
                int destH = (int) (uiLogicalSize.Value.Y * scale);

                UiDestinationOnScreen = new Rectangle
                (
                    (gameWindowOnScreen.Width - destW) / 2,
                    (gameWindowOnScreen.Height - destH) / 2,
                    destW,
                    destH
                );
            }
            else
            {
                _gameWindowAfterDPI = ScaleRectangle(gameWindowOnScreen, dpiScale);

                UiDestinationOnScreen = gameWindowOnScreen;
            }

            EnsureSize(graphicsDevice, ref _uiRenderTarget, _gameWindowAfterDPI.Width, _gameWindowAfterDPI.Height);
            EnsureSize(graphicsDevice, ref _lightRenderTarget, _gameWorldSceneAfterDPI.Width, _gameWorldSceneAfterDPI.Height);
            EnsureSize(graphicsDevice, ref _worldRenderTarget, _gameWorldSceneAfterDPI.Width, _gameWorldSceneAfterDPI.Height);

            if (dpiScale == Math.Floor(dpiScale))
            {
                // Use PointClamp for integer DPI scaling to avoid blurriness
                _defaultSamplerState = SamplerState.PointClamp;
            }
            else
            {
                // Use LinearClamp for non-integer DPI scaling for smoother results
                _defaultSamplerState = SamplerState.LinearClamp;
            }
        }

        private static Rectangle ScaleRectangle(Rectangle gameWindowOnScreen, float dpiScale) => new(
                (int)(gameWindowOnScreen.X / dpiScale),
                (int)(gameWindowOnScreen.Y / dpiScale),
                (int)(gameWindowOnScreen.Width / dpiScale),
                (int)(gameWindowOnScreen.Height / dpiScale)
            );

        private static void EnsureSize(GraphicsDevice graphicsDevice, ref RenderTarget2D renderTarget, int width, int height)
        {
            if (width <= 0 || height <= 0)
                return;

            if (renderTarget == null || renderTarget.IsDisposed || renderTarget.Width != width || renderTarget.Height != height)
            {
                renderTarget?.Dispose();

                PresentationParameters pp = graphicsDevice.PresentationParameters;

                renderTarget = new RenderTarget2D(
                    graphicsDevice,
                    width,
                    height,
                    false,
                    pp.BackBufferFormat,
                    pp.DepthStencilFormat,
                    pp.MultiSampleCount,
                    pp.RenderTargetUsage
                    );
            }
        }

        public void InitializeBackground(Texture2D background)
        {
            _background = background ?? throw new ArgumentNullException(nameof(background));
        }

        public void Draw(UltimaBatcher2D batcher)
        {
            // draw world
            Vector3 fullAlphaNoColor = Vector3.UnitZ;

            batcher.Begin();
            batcher.GraphicsDevice.Clear(ClearOptions.Target, Color.Black, 0f, 0);

            var rect = new Rectangle(
                0,
                0,
                _gameWindowOnScreen.Width,
                _gameWindowOnScreen.Height
            );
            batcher.DrawTiled(
                _background,
                rect,
                _background.Bounds,
                new Vector3(0, 0, 0.1f),
                0f
            );

            batcher.SetSampler(_defaultSamplerState);

            batcher.Draw(
                WorldRenderTarget,
                _gameWorldSceneOnScreen,
                fullAlphaNoColor,
                0f
            );

            // draw lights
            batcher.SetBlendState(_lightsBlendState?.Invoke());

            batcher.Draw(
                LightRenderTarget,
                _gameWorldSceneOnScreen,
                _lightsHue?.Invoke() ?? Vector3.Up,
                0f
            );

            batcher.SetBlendState(null);

            // Draw UI. When a scene provides a smaller logical UI size (login screen
            // fullscreen), the render target is drawn into the centered,
            // aspect-preserving destination rect; the bars show the tiled background.
            batcher.Draw(
                UiRenderTarget,
                UiDestinationOnScreen,
                fullAlphaNoColor,
                0f
            );
            
            // Reset sampler to default
            batcher.SetSampler(null);
            batcher.End();
        }
    }
}
