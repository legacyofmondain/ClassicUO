// SPDX-License-Identifier: BSD-2-Clause

using Microsoft.Xna.Framework;
using SDL3;

namespace ClassicUO.Input
{
    internal static class Mouse
    {
        public const int MOUSE_DELAY_DOUBLE_CLICK = 350;

        /* Log a button press event at the given time. */
        public static void ButtonPress(MouseButtonType type)
        {
            CancelDoubleClick = false;

            switch (type)
            {
                case MouseButtonType.Left:
                    LButtonPressed = true;
                    LClickPosition = Position;

                    break;

                case MouseButtonType.Middle:
                    MButtonPressed = true;
                    MClickPosition = Position;

                    break;

                case MouseButtonType.Right:
                    RButtonPressed = true;
                    RClickPosition = Position;

                    break;

                case MouseButtonType.XButton1:
                case MouseButtonType.XButton2:
                    XButtonPressed = true;

                    break;
            }

            SDL.SDL_CaptureMouse(true);
        }

        /* Log a button release event at the given time */
        public static void ButtonRelease(MouseButtonType type)
        {
            switch (type)
            {
                case MouseButtonType.Left:
                    LButtonPressed = false;

                    break;

                case MouseButtonType.Middle:
                    MButtonPressed = false;

                    break;

                case MouseButtonType.Right:
                    RButtonPressed = false;

                    break;

                case MouseButtonType.XButton1:
                case MouseButtonType.XButton2:
                    XButtonPressed = false;

                    break;
            }

            if (!(LButtonPressed || RButtonPressed || MButtonPressed))
            {
                SDL.SDL_CaptureMouse(false);
            }
        }

        public static Point Position;

        public static Point LClickPosition;

        public static Point RClickPosition;

        public static Point MClickPosition;

        public static uint LastLeftButtonClickTime { get; set; }

        public static uint LastMidButtonClickTime { get; set; }

        public static uint LastRightButtonClickTime { get; set; }

        public static bool CancelDoubleClick { get; set; }

        public static bool LButtonPressed { get; set; }

        public static bool RButtonPressed { get; set; }

        public static bool MButtonPressed { get; set; }

        public static bool XButtonPressed { get; set; }

        public static bool IsDragging { get; set; }

        public static Point LDragOffset => LButtonPressed ? Position - LClickPosition : Point.Zero;

        public static Point RDragOffset => RButtonPressed ? Position - RClickPosition : Point.Zero;

        public static Point MDragOffset => MButtonPressed ? Position - MClickPosition : Point.Zero;

        public static bool MouseInWindow { get; set; }

        public static void Update()
        {
            if (!MouseInWindow)
            {
                SDL.SDL_GetGlobalMouseState(out float x, out float y);
                SDL.SDL_GetWindowPosition(Client.Game.Window.Handle, out int winX, out int winY);
                Position.X = (int)x - winX;
                Position.Y = (int)y - winY;
            }
            else
            {
                SDL.SDL_GetMouseState(out float x, out float y);
                Position.X = (int)x;
                Position.Y = (int)y;
            }

            // DpiScale is a native call: hoist it, Update runs on every mouse event
            float dpi = Client.Game.DpiScale;

            // Scale the mouse coordinates for the faux-backbuffer and DPI settings
            Position.X = (int) ((double) Position.X * (Client.Game.GraphicManager.PreferredBackBufferWidth / Client.Game.Window.ClientBounds.Width) / dpi);

            Position.Y = (int) ((double) Position.Y * (Client.Game.GraphicManager.PreferredBackBufferHeight / Client.Game.Window.ClientBounds.Height) / dpi);

            // When a scene stretches its UI over a bigger window (e.g. the 640x480
            // login screen in fullscreen), the UI render target only covers part of
            // the back-buffer. Remap the mouse coordinates from window space into
            // the UI logical space so gumps remain clickable.
            //   - UiDestinationOnScreen is in back-buffer physical pixels.
            //   - UiLogicalRectangle is the UI render target size (the space gumps
            //     and Mouse.Position live in).
            Rectangle uiDest = Client.Game.UiDestinationOnScreen;
            Rectangle uiLogical = Client.Game.UiLogicalRectangle;

            int destX = (int)(uiDest.X / dpi);
            int destY = (int)(uiDest.Y / dpi);
            int destW = (int)(uiDest.Width / dpi);
            int destH = (int)(uiDest.Height / dpi);

            if (destW > 0 && destH > 0
                && uiLogical.Width > 0 && uiLogical.Height > 0
                && (destW != uiLogical.Width || destH != uiLogical.Height || destX != 0 || destY != 0))
            {
                Position.X = (int)((double)(Position.X - destX) * uiLogical.Width / destW);
                Position.Y = (int)((double)(Position.Y - destY) * uiLogical.Height / destH);
            }

            IsDragging = LButtonPressed || RButtonPressed || MButtonPressed;
        }
    }
}