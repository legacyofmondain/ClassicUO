// SPDX-License-Identifier: BSD-2-Clause

using ClassicUO.Game;
using ClassicUO.Game.GameObjects;
using ClassicUO.Game.Scenes;
using ClassicUO.Configuration;
using ClassicUO.Input;
using ClassicUO.Network;
using ClassicUO.Utility;
using Microsoft.Xna.Framework;
using System;

namespace ClassicUO.Game.UI.Controls
{
    /// <summary>
    ///     Live debug + connection statistics, shown in the options "Stats" tab.
    ///     Laid out as label / value rows under section headers.
    /// </summary>
    internal class StatsControl : Control
    {
        private const ushort HUE_FONT = 0xFFFF;   // white
        private const int LABEL_X = 10;
        private const int VALUE_X = 150;

        private readonly Label _pingLabel, _inLabel, _outLabel;
        private readonly Label _fpsLabel, _objectsLabel, _posLabel, _mouseLabel, _selectedLabel;
        private readonly Label _profilingLabel;
        private readonly World _world;

        private uint _ping, _deltaBytesReceived, _deltaBytesSent;
        private uint _timeToUpdate;
        private int _profilingY;

        public StatsControl(World world)
        {
            _world = world;

            CanMove = false;
            AcceptMouseInput = false;
            AcceptKeyboardInput = false;

            Width = 460;

            int y = 8;

            AddHeader("Connection", ref y);
            _pingLabel = AddRow("Ping:", y);
            y += 25;
            _inLabel = AddRow("Downloads:", y);
            y += 25;
            _outLabel = AddRow("Uploads:", y);
            y += 30;

            AddLine(y);
            y += 10;

            AddHeader("Performance", ref y);
            _fpsLabel = AddRow("FPS / Zoom:", y);
            y += 25;
            _objectsLabel = AddRow("Objects rendered:", y);
            y += 25;
            AddStaticRow("Versions:", $"{CUOEnviroment.Version} / client {Settings.GlobalSettings.ClientVersion}", y);
            y += 25;
            _posLabel = AddRow("Position:", y);
            y += 25;
            _mouseLabel = AddRow("Mouse:", y);
            y += 25;
            _selectedLabel = AddRow("Selected:", y);
            y += 30;
            _profilingY = y;

            _profilingLabel = new Label(string.Empty, true, HUE_FONT, style: FontStyle.BlackBorder)
            {
                X = LABEL_X,
                Y = y
            };

            Add(_profilingLabel);

            Height = y + 25;
            _profilingLabel.IsVisible = false;
        }

        private void AddHeader(string text, ref int y)
        {
            Add
            (
                new Label(text, true, HUE_FONT, style: FontStyle.BlackBorder)
                {
                    X = LABEL_X,
                    Y = y
                }
            );

            y += 25;
        }

        private Label AddRow(string name, int y)
        {
            Add
            (
                new Label(name, true, HUE_FONT, style: FontStyle.BlackBorder)
                {
                    X = LABEL_X,
                    Y = y
                }
            );

            Label value = new Label(string.Empty, true, HUE_FONT, style: FontStyle.BlackBorder)
            {
                X = VALUE_X,
                Y = y
            };

            Add(value);

            return value;
        }

        private void AddStaticRow(string name, string value, int y)
        {
            AddRow(name, y).Text = value;
        }

        private void AddLine(int y)
        {
            Add
            (
                new Line
                (
                    LABEL_X,
                    y,
                    Width - LABEL_X * 2,
                    1,
                    0xFF6F6F6F
                )
            );
        }

        public override void Update()
        {
            base.Update();

            if (IsDisposed || Time.Ticks <= _timeToUpdate)
            {
                return;
            }

            _timeToUpdate = Time.Ticks + 100;

            // connection stats
            if (NetClient.Socket.IsConnected)
            {
                _ping = NetClient.Socket.Statistics.Ping;
                _deltaBytesReceived = NetClient.Socket.Statistics.DeltaBytesReceived;
                _deltaBytesSent = NetClient.Socket.Statistics.DeltaBytesSent;
            }

            _pingLabel.Text = $"{_ping} ms";
            _inLabel.Text = NetStatistics.GetSizeAdaptive(_deltaBytesReceived);
            _outLabel.Text = NetStatistics.GetSizeAdaptive(_deltaBytesSent);

            // debug stats
            GameScene scene = Client.Game.GetScene<GameScene>();

            _fpsLabel.Text = $"{CUOEnviroment.CurrentRefreshRate} / {(!_world.InGame || scene == null ? 1f : scene.Camera.Zoom):0.00}";
            _objectsLabel.Text = scene != null ? scene.RenderedObjectsCount.ToString() : "0";
            _posLabel.Text = _world.InGame ? $"{_world.Player.X}, {_world.Player.Y}, {_world.Player.Z}" : "- , - , -";
            _mouseLabel.Text = $"{Mouse.Position.X}, {Mouse.Position.Y}";
            _selectedLabel.Text = GetSelectedDescription();

            if (Profiler.Enabled)
            {
                double timeDraw = Profiler.GetContext(Profiler.ProfilerContext.RENDER_FRAME).TimeInContext;
                double timeDrawWorld = Profiler.GetContext(Profiler.ProfilerContext.RENDER_FRAME_WORLD).TimeInContext;
                double timeDrawWorldPrepare = Profiler.GetContext(Profiler.ProfilerContext.RENDER_FRAME_WORLD_PREPARE).TimeInContext;
                double timeDrawUi = Profiler.GetContext(Profiler.ProfilerContext.RENDER_FRAME_UI).TimeInContext;
                double timeUpdate = Profiler.GetContext(Profiler.ProfilerContext.UPDATE_WORLD).TimeInContext;
                double timeTotal = Profiler.TrackedTime;

                if (timeTotal > 0)
                {
                    string text =
                        $"Draw: {100d * (timeDraw / timeTotal):0.0}%  (Prepare: {100d * (timeDrawWorldPrepare / timeTotal):0.0}%, World: {100d * (timeDrawWorld / timeTotal):0.0}%, UI: {100d * (timeDrawUi / timeTotal):0.0}%)\n" +
                        $"Update: {100d * (timeUpdate / timeTotal):0.0}%\n" +
                        $"AvgDraw: {Profiler.GetContext(Profiler.ProfilerContext.RENDER_FRAME).AverageTime:0.0} ms";

                    _profilingLabel.Text = text;
                    _profilingLabel.IsVisible = true;
                    Height = _profilingY + _profilingLabel.Height + 5;
                }
            }
            else if (_profilingLabel.IsVisible)
            {
                _profilingLabel.IsVisible = false;
                Height = _profilingY + 25;
            }
        }

        private static string GetSelectedDescription()
        {
            GameObject obj = SelectedObject.Object as GameObject;

            return obj == null
                ? "none"
                : $"({obj.X}, {obj.Y}, {obj.Z})  graphic: 0x{obj.Graphic:X4}" +
                  (obj is Item item ? $"  serial: 0x{item.Serial:X8}" : obj is Mobile mobile ? $"  serial: 0x{mobile.Serial:X8}" : string.Empty);
        }
    }
}
