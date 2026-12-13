// SPDX-License-Identifier: BSD-2-Clause

using System;
using System.Linq;
using ClassicUO.Game.Managers;
using ClassicUO.Game.Scenes;
using ClassicUO.Game.UI.Gumps;
using ClassicUO.Input;
using ClassicUO.Assets;
using ClassicUO.Game.Data;
using ClassicUO.Resources;
using SDL3;
using ClassicUO.Renderer.Gumps;

namespace ClassicUO.Game.UI.Controls
{
    internal class MacroControl : Control
    {
        private static readonly string[] _allHotkeysNames = Enum.GetNames(typeof(MacroType));
        private static readonly string[] _allSubHotkeysNames = Enum.GetNames(typeof(MacroSubType));
        private readonly MacroType[] _visibleActions;
        private MacroSubType[] _visibleSubTypes;
        private string[] _visibleSubTypeNames;
        private readonly DataBox _databox;
        private readonly HotkeyBox _hotkeyBox;
        private readonly Gumps.Gump _gump;

        private enum buttonsOption
        {
            AddBtn,
            RemoveBtn,
            CreateNewMacro,
            OpenMacroOptions
        }

        public MacroControl(Gumps.Gump gump, string name, bool isFastAssign = false, int scrollAreaHeight = 280, int scrollAreaWidth = 280)
        {
            CanMove = true;
            _gump = gump;
            _hotkeyBox = new HotkeyBox();
            _hotkeyBox.HotkeyChanged += BoxOnHotkeyChanged;
            _hotkeyBox.HotkeyCancelled += BoxOnHotkeyCancelled;


            Add(_hotkeyBox);

            Add
            (
                new NiceButton
                (
                    0,
                    _hotkeyBox.Height + 3,
                    170,
                    25,
                    ButtonAction.Activate,
                    ResGumps.CreateMacroButton,
                    0,
                    TEXT_ALIGN_TYPE.TS_LEFT
                ) { ButtonParameter = (int)buttonsOption.CreateNewMacro, IsSelectable = false }
            );

            if(!isFastAssign)
            {
                Add
                (
                    new NiceButton
                    (
                        0,
                        _hotkeyBox.Height + 30,
                        50,
                        25,
                        ButtonAction.Activate,
                        ResGumps.Add
                    )
                    { ButtonParameter = (int)buttonsOption.AddBtn, IsSelectable = false }
                );

                Add
                (
                    new NiceButton
                    (
                        52,
                        _hotkeyBox.Height + 30,
                        50,
                        25,
                        ButtonAction.Activate,
                        ResGumps.Remove,
                        0,
                        TEXT_ALIGN_TYPE.TS_LEFT
                    )
                    { ButtonParameter = (int)buttonsOption.RemoveBtn, IsSelectable = false }
                );
            } else {
                Add
                (
                    new NiceButton
                    (
                        0,
                        _hotkeyBox.Height + 30,
                        170,
                        25,
                        ButtonAction.Activate,
                        ResGumps.OpenMacroSettings
                    )
                    { ButtonParameter = (int)buttonsOption.OpenMacroOptions, IsSelectable = false }
                );
            }

            var scrollAreaH = isFastAssign ? 80 : scrollAreaHeight;
            var scrollAreaW = isFastAssign ? 230 : scrollAreaWidth;

            ScrollArea area = new ScrollArea
            (
                10,
                _hotkeyBox.Bounds.Bottom + 80,
                scrollAreaW,
                scrollAreaH,
                true
            );

            Add(area);

            // expose the real bounds so scroll areas / layouts can measure us
            Width = scrollAreaW + 20;
            Height = area.Y + scrollAreaH + 5;

            _databox = new DataBox(0, 0, 280, 280)
            {
                WantUpdateSize = true
            };
            area.Add(_databox);


            Macro = _gump.World.Macros.FindMacro(name) ?? Macro.CreateEmptyMacro(name);

            // hide actions / sub-types the client expansion does not have
            // (placeholders, Stygian Abyss and later entries); combobox indexes
            // must keep mapping to the real enum values, so keep parallel arrays
            LockedFeatureFlags locks = _gump.World.ClientLockedFeatures.Flags;

            _visibleActions = Enum.GetValues(typeof(MacroType))
                .Cast<MacroType>()
                .Where(a => Macro.IsMacroTypeVisible(a, locks))
                .ToArray();

            _visibleSubTypes = Enum.GetValues(typeof(MacroSubType))
                .Cast<MacroSubType>()
                .Where(t => Macro.IsMacroSubTypeVisible(t, locks))
                .ToArray();

            // sub-type values are declaration-contiguous in the used range
            _visibleSubTypeNames = _visibleSubTypes.Select(t => _allSubHotkeysNames[(int) t]).ToArray();

            SetupKeyByDefault();
            SetupMacroUI();
        }


        public Macro Macro { get; }

        private string[] _visibleActionNames()
        {
            // values are declaration-contiguous in the used range
            return _visibleActions.Select(a => _allHotkeysNames[(int) a]).ToArray();
        }

        private void AddEmptyMacro()
        {
            MacroObject ob = (MacroObject) Macro.Items;

            if (ob.Code == MacroType.None)
            {
                return;
            }

            while (ob.Next != null)
            {
                MacroObject next = (MacroObject) ob.Next;

                if (next.Code == MacroType.None)
                {
                    return;
                }

                ob = next;
            }

            MacroObject obj = Macro.Create(MacroType.None);

            Macro.PushToBack(obj);

            _databox.Add(new MacroEntry(this, obj, _visibleActions, _visibleActionNames()));
            _databox.WantUpdateSize = true;
            _databox.ReArrangeChildren();
        }

        private void RemoveLastCommand()
        {
            if (_databox.Children.Count != 0)
            {
                LinkedObject last = Macro.GetLast();

                Macro.Remove(last);

                _databox.Children[_databox.Children.Count - 1].Dispose();

                SetupMacroUI();
            }

            if (_databox.Children.Count == 0)
            {
                AddEmptyMacro();
            }
        }

        private void SetupMacroUI()
        {
            if (Macro == null)
            {
                return;
            }

            _databox.Clear();
            _databox.Children.Clear();

            if (Macro.Items == null)
            {
                Macro.Items = Macro.Create(MacroType.None);
            }

            MacroObject obj = (MacroObject) Macro.Items;

            while (obj != null)
            {
                _databox.Add(new MacroEntry(this, obj, _visibleActions, _visibleActionNames()));

                if (obj.Next != null && obj.Code == MacroType.None)
                {
                    break;
                }

                obj = (MacroObject) obj.Next;
            }

            _databox.WantUpdateSize = true;
            _databox.ReArrangeChildren();
        }

        private void SetupKeyByDefault()
        {
            if (Macro == null || _hotkeyBox == null)
            {
                return;
            }

            SDL.SDL_Keymod mod = SDL.SDL_Keymod.SDL_KMOD_NONE;

            if (Macro.Alt)
            {
                mod |= SDL.SDL_Keymod.SDL_KMOD_ALT;
            }

            if (Macro.Shift)
            {
                mod |= SDL.SDL_Keymod.SDL_KMOD_SHIFT;
            }

            if (Macro.Ctrl)
            {
                mod |= SDL.SDL_Keymod.SDL_KMOD_CTRL;
            }

            if (Macro.Key != SDL.SDL_Keycode.SDLK_UNKNOWN)
            {
                _hotkeyBox.SetKey(Macro.Key, mod);
            }
            else if (Macro.MouseButton != MouseButtonType.None)
            {
                _hotkeyBox.SetMouseButton(Macro.MouseButton, mod);
            }
            else if (Macro.WheelScroll == true)
            {
                _hotkeyBox.SetMouseWheel(Macro.WheelUp, mod);
            }
        }

        private void BoxOnHotkeyChanged(object sender, EventArgs e)
        {
            bool shift = (_hotkeyBox.Mod & SDL.SDL_Keymod.SDL_KMOD_SHIFT) != SDL.SDL_Keymod.SDL_KMOD_NONE;
            bool alt = (_hotkeyBox.Mod & SDL.SDL_Keymod.SDL_KMOD_ALT) != SDL.SDL_Keymod.SDL_KMOD_NONE;
            bool ctrl = (_hotkeyBox.Mod & SDL.SDL_Keymod.SDL_KMOD_CTRL) != SDL.SDL_Keymod.SDL_KMOD_NONE;

            if (_hotkeyBox.Key != SDL.SDL_Keycode.SDLK_UNKNOWN)
            {
                Macro macro = _gump.World.Macros.FindMacro(_hotkeyBox.Key, alt, ctrl, shift);

                if (macro != null)
                {
                    if (Macro == macro)
                    {
                        return;
                    }

                    SetupKeyByDefault();
                    UIManager.Add(new MessageBoxGump(_gump.World, 250, 150, string.Format(ResGumps.ThisKeyCombinationAlreadyExists, macro.Name), null));

                    return;
                }
            }
            else if (_hotkeyBox.MouseButton != MouseButtonType.None)
            {
                Macro macro = _gump.World.Macros.FindMacro(_hotkeyBox.MouseButton, alt, ctrl, shift);

                if (macro != null)
                {
                    if (Macro == macro)
                    {
                        return;
                    }

                    SetupKeyByDefault();
                    UIManager.Add(new MessageBoxGump(_gump.World, 250, 150, string.Format(ResGumps.ThisKeyCombinationAlreadyExists, macro.Name), null));

                    return;
                }
            }
            else if (_hotkeyBox.WheelScroll == true)
            {
                Macro macro = _gump.World.Macros.FindMacro(_hotkeyBox.WheelUp, alt, ctrl, shift);

                if (macro != null)
                {
                    if (Macro == macro)
                    {
                        return;
                    }

                    SetupKeyByDefault();
                    UIManager.Add(new MessageBoxGump(_gump.World, 250, 150, string.Format(ResGumps.ThisKeyCombinationAlreadyExists, macro.Name), null));

                    return;
                }
            }
            else
            {
                return;
            }

            Macro m = Macro;
            m.Key = _hotkeyBox.Key;
            m.MouseButton = _hotkeyBox.MouseButton;
            m.WheelScroll = _hotkeyBox.WheelScroll;
            m.WheelUp = _hotkeyBox.WheelUp;
            m.Shift = shift;
            m.Alt = alt;
            m.Ctrl = ctrl;
        }

        private void BoxOnHotkeyCancelled(object sender, EventArgs e)
        {
            Macro m = Macro;
            m.Alt = m.Ctrl = m.Shift = false;
            m.Key = SDL.SDL_Keycode.SDLK_UNKNOWN;
            m.MouseButton = MouseButtonType.None;
            m.WheelScroll = false;
        }

        public override void OnButtonClick(int buttonID)
        {
            switch (buttonID)
            {
                case (int)buttonsOption.AddBtn:
                    AddEmptyMacro();
                    break;
                case (int)buttonsOption.RemoveBtn:
                    RemoveLastCommand();
                    break;
                case (int)buttonsOption.CreateNewMacro:
                    UIManager.Gumps.OfType<MacroButtonGump>().FirstOrDefault(s => s._macro == Macro)?.Dispose();

                    MacroButtonGump macroButtonGump = new MacroButtonGump(_gump.World, Macro, Mouse.Position.X, Mouse.Position.Y);
                    UIManager.Add(macroButtonGump);
                    break;
                case (int)buttonsOption.OpenMacroOptions:
                    UIManager.Gumps.OfType<MacroGump>().FirstOrDefault()?.Dispose();

                    GameActions.OpenSettings(_gump.World, 4);
                    break;
            }
        }


        private class MacroEntry : Control
        {
            private readonly MacroControl _control;
            private readonly string[] _items;
            private readonly MacroType[] _values;

            public MacroEntry(MacroControl control, MacroObject obj, MacroType[] values, string[] items)
            {
                _control = control;
                _values = values;
                _items = items;

                // a saved macro may reference an action hidden for this
                // expansion: fall back to None
                int selectedIndex = Array.IndexOf(_values, (MacroType) obj.Code);

                if (selectedIndex < 0)
                {
                    selectedIndex = 0;
                    obj.Code = MacroType.None;
                }

                Combobox mainBox = new Combobox
                (
                    0,
                    0,
                    200,
                    _items,
                    selectedIndex
                )
                {
                    Tag = obj
                };

                mainBox.OnOptionSelected += BoxOnOnOptionSelected;

                Add(mainBox);

                Width = mainBox.Width;
                Height = mainBox.Height;

                AddSubMacro(obj);

                WantUpdateSize = true;
            }


            private void AddSubMacro(MacroObject obj)
            {
                if (obj == null || obj.Code == 0)
                {
                    return;
                }

                switch (obj.SubMenuType)
                {
                    case 1:
                        int count = 0;
                        int offset = 0;
                        Macro.GetBoundByCode(obj.Code, ref count, ref offset);

                        // filter the sub-type range to what the expansion has,
                        // pairing each visible name with its real enum value
                        MacroSubType[] subValues = _control._visibleSubTypes
                            .Where(t => (int) t >= offset && (int) t < offset + count)
                            .ToArray();

                        string[] names = subValues.Select(t => _allSubHotkeysNames[(int) t]).ToArray();

                        int subSelectedIndex = Array.IndexOf(subValues, (MacroSubType) obj.SubCode);

                        if (subSelectedIndex < 0)
                        {
                            subSelectedIndex = 0;
                            obj.SubCode = subValues.Length > 0 ? subValues[0] : MacroSubType.MSC_NONE;
                        }

                        Combobox sub = new Combobox
                        (
                            20,
                            Height,
                            180,
                            names,
                            subSelectedIndex,
                            300
                        );

                        sub.OnOptionSelected += (senderr, ee) =>
                        {
                            obj.SubCode = subValues[ee];
                        };

                        Add(sub);

                        Height += sub.Height;


                        break;

                    case 2:

                        ResizePic background = new ResizePic(0x0BB8)
                        {
                            X = 16,
                            Y = Height,
                            Width = 240,
                            Height = 60
                        };

                        Add(background);

                        StbTextBox textbox = new StbTextBox
                        (
                            0xFF,
                            80,
                            236,
                            true,
                            FontStyle.BlackBorder
                        )
                        {
                            X = background.X + 4,
                            Y = background.Y + 4,
                            Width = background.Width - 4,
                            Height = background.Height - 4
                        };

                        textbox.SetText(obj.HasString() ? ((MacroObjectString) obj).Text : string.Empty);

                        textbox.TextChanged += (sss, eee) =>
                        {
                            if (obj.HasString())
                            {
                                ((MacroObjectString) obj).Text = ((StbTextBox) sss).Text;
                            }
                        };

                        Add(textbox);

                        WantUpdateSize = true;
                        Height += background.Height;

                        break;
                }

                _control._databox.ReArrangeChildren();
            }


            private void BoxOnOnOptionSelected(object sender, int e)
            {
                WantUpdateSize = true;

                Combobox box = (Combobox) sender;
                MacroObject currentMacroObj = (MacroObject) box.Tag;

                if (e == 0)
                {
                    _control.Macro.Remove(currentMacroObj);

                    box.Tag = null;

                    Dispose();

                    _control.SetupMacroUI();
                }
                else
                {
                    MacroObject newMacroObj = Macro.Create(_values[e]);

                    _control.Macro.Insert(currentMacroObj, newMacroObj);
                    _control.Macro.Remove(currentMacroObj);

                    box.Tag = newMacroObj;


                    for (int i = 1; i < Children.Count; i++)
                    {
                        Children[i]?.Dispose();
                    }

                    Height = box.Height;

                    AddSubMacro(newMacroObj);
                }
            }
        }
    }
}