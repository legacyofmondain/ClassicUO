// SPDX-License-Identifier: BSD-2-Clause

using System;
using System.Collections.Generic;
using System.Linq;
using ClassicUO.Configuration;
using ClassicUO.Game.Data;
using ClassicUO.Game.GameObjects;
using ClassicUO.Game.Managers;
using ClassicUO.Game.UI.Controls;
using ClassicUO.Input;
using ClassicUO.Assets;
using ClassicUO.Renderer;
using ClassicUO.Utility;
using ClassicUO.Renderer.Gumps;
using ClassicUO.Utility.Logging;

namespace ClassicUO.Game.UI.Gumps.CharCreation
{
    internal class CreateCharAppearanceGump : Gump
    {
        struct CharacterInfo
        {
            public bool IsFemale;
            public RaceType Race;
        }

        private PlayerMobile _character;
        private CharacterInfo _characterInfo;
        private readonly Button _humanRadio, _elfRadio, _gargoyleRadio;
        private readonly Button _maleRadio, _femaleRadio;
        private Combobox _hairCombobox, _facialCombobox;
        private Label _hairLabel, _facialLabel;
        private readonly StbTextBox _nameTextBox;
        private PaperDollInteractable _paperDoll;
        private readonly Button _nextButton;
        private readonly Dictionary<Layer, Tuple<int, ushort>> CurrentColorOption = new Dictionary<Layer, Tuple<int, ushort>>();
        private readonly Dictionary<Layer, int> CurrentOption = new Dictionary<Layer, int>
        {
            {
                Layer.Hair, 1
            },
            {
                Layer.Beard, 0
            }
        };

        public CreateCharAppearanceGump(World world) : base(world, 0, 0)
        {
            Add
            (
                new ResizePic(0x0E10)
                {
                    X = 82, Y = 125, Width = 151, Height = 310
                },
                1
            );

            Add(new GumpPic(280, 53, 0x0709, 0), 1);
            Add(new GumpPic(240, 73, 0x070A, 0), 1);

            Add
            (
                new GumpPicTiled
                (
                    248,
                    73,
                    215,
                    16,
                    0x070B
                ),
                1
            );

            Add(new GumpPic(463, 73, 0x070C, 0), 1);
            Add(new GumpPic(238, 98, 0x0708, 0), 1);

            Add
            (
                new ResizePic(0x0E10)
                {
                    X = 475, Y = 125, Width = 151, Height = 310
                },
                1
            );

            // Male/Female Radios
            Add
            (
                _maleRadio = new Button((int)Buttons.MaleButton, 0x0768, 0x0767)
                {
                    X = 425, Y = 435, ButtonAction = ButtonAction.Activate
                },
                1
            );

            Add
            (
                _femaleRadio = new Button((int)Buttons.FemaleButton, 0x0768, 0x0767)
                {
                    X = 425, Y = 455, ButtonAction = ButtonAction.Activate
                },
                1
            );

            Add
            (
                new Button((int) Buttons.MaleButton, 0x0710, 0x0712, 0x0711)
                {
                    X = 445, Y = 435, ButtonAction = ButtonAction.Activate
                },
                1
            );

            Add
            (
                new Button((int) Buttons.FemaleButton, 0x070D, 0x070F, 0x070E)
                {
                    X = 445, Y = 455, ButtonAction = ButtonAction.Activate
                },
                1
            );

            Add
            (
                _nameTextBox = new StbTextBox
                (
                    5,
                    16,
                    200,
                    false,
                    hue: 1,
                    style: FontStyle.Fixed
                )
                {
                    X = 257, Y = 65, Width = 200, Height = 20
                    //ValidationRules = (uint) (TEXT_ENTRY_RULES.LETTER | TEXT_ENTRY_RULES.SPACE)
                },
                1
            );

            // Races
            Add
            (
                _humanRadio = new Button((int)Buttons.HumanButton, 0x0768, 0x0767)
                {
                    X = 180, Y = 435, ButtonAction = ButtonAction.Activate
                },
                1
            );

            Add
            (
                new Button((int) Buttons.HumanButton, 0x0702, 0x0704, 0x0703)
                {
                    X = 200, Y = 435, ButtonAction = ButtonAction.Activate
                },
                1
            );

            Add
            (
                _elfRadio = new Button((int)Buttons.ElfButton, 0x0768, 0x0767, 0x0768)
                {
                    X = 180, Y = 455, ButtonAction = ButtonAction.Activate
                },
                1
            );

            Add
            (
                new Button((int) Buttons.ElfButton, 0x0705, 0x0707, 0x0706)
                {
                    X = 200, Y = 455, ButtonAction = ButtonAction.Activate
                },
                1
            );

            if (Client.Game.UO.Version >= ClientVersion.CV_60144)
            {
                Add
                (
                    _gargoyleRadio = new Button((int)Buttons.GargoyleButton, 0x0768, 0x0767)
                    {
                        X = 60, Y = 435, ButtonAction = ButtonAction.Activate
                    },
                    1
                );

                Add
                (
                    new Button((int) Buttons.GargoyleButton, 0x07D3, 0x07D5, 0x07D4)
                    {
                        X = 80, Y = 435, ButtonAction = ButtonAction.Activate
                    },
                    1
                );
            }

            // Prev/Next
            Add
            (
                new Button((int) Buttons.Prev, 0x15A1, 0x15A3, 0x15A2)
                {
                    X = 586, Y = 445, ButtonAction = ButtonAction.Activate
                },
                1
            );

            Add
            (
                _nextButton = new Button((int) Buttons.Next, 0x15A4, 0x15A6, 0x15A5)
                {
                    X = 610, Y = 445, ButtonAction = ButtonAction.Activate
                },
                1
            );

            _maleRadio.IsClicked = true;
            _humanRadio.IsClicked = true;
            _characterInfo.IsFemale = false;
            _characterInfo.Race = RaceType.HUMAN;

            HandleGenreChange();
            HandleRaceChanged();
        }

        private void CreateCharacter(bool isFemale, RaceType race)
        {
            if (_character == null)
            {
                _character = new PlayerMobile(World, 1);
                World.Mobiles.Add(_character);
            }

            LinkedObject first = _character.Items;

            while (first != null)
            {
                LinkedObject next = first.Next;

                World.RemoveItem((Item) first, true);

                first = next;
            }

            _character.Clear();
            _character.Race = race;
            _character.IsFemale = isFemale;

            if (isFemale)
            {
                _character.Flags |= Flags.Female;
            }
            else
            {
                _character.Flags &= ~Flags.Female;
            }

            switch (race)
            {
                case RaceType.GARGOYLE:
                    _character.Graphic = isFemale ? (ushort) 0x029B : (ushort) 0x029A;

                    Item it = CreateItem(0x4001, CurrentColorOption[Layer.Shirt].Item2, Layer.Robe);

                    _character.PushToBack(it);

                    break;

                case RaceType.ELF when isFemale:
                    _character.Graphic = 0x025E;
                    it = CreateItem(0x1710, 0x0384, Layer.Shoes);
                    _character.PushToBack(it);

                    it = CreateItem(0x1531, CurrentColorOption[Layer.Pants].Item2, Layer.Skirt);

                    _character.PushToBack(it);

                    it = CreateItem(0x1518, CurrentColorOption[Layer.Shirt].Item2, Layer.Shirt);

                    _character.PushToBack(it);

                    break;

                case RaceType.ELF:
                    _character.Graphic = 0x025D;
                    it = CreateItem(0x1710, 0x0384, Layer.Shoes);
                    _character.PushToBack(it);

                    it = CreateItem(0x152F, CurrentColorOption[Layer.Pants].Item2, Layer.Pants);

                    _character.PushToBack(it);

                    it = CreateItem(0x1518, CurrentColorOption[Layer.Shirt].Item2, Layer.Shirt);

                    _character.PushToBack(it);

                    break;

                default:

                {
                    if (isFemale)
                    {
                        _character.Graphic = 0x0191;
                        it = CreateItem(0x1710, 0x0384, Layer.Shoes);
                        _character.PushToBack(it);

                        it = CreateItem(0x1531, CurrentColorOption[Layer.Pants].Item2, Layer.Pants);

                        _character.PushToBack(it);

                        it = CreateItem(0x1518, CurrentColorOption[Layer.Shirt].Item2, Layer.Shirt);

                        _character.PushToBack(it);
                    }
                    else
                    {
                        _character.Graphic = 0x0190;
                        it = CreateItem(0x1710, 0x0384, Layer.Shoes);
                        _character.PushToBack(it);

                        it = CreateItem(0x152F, CurrentColorOption[Layer.Pants].Item2, Layer.Pants);

                        _character.PushToBack(it);

                        it = CreateItem(0x1518, CurrentColorOption[Layer.Shirt].Item2, Layer.Shirt);

                        _character.PushToBack(it);
                    }

                    break;
                }
            }
        }

        private void UpdateEquipments()
        {
            RaceType race = _characterInfo.Race;
            Layer layer;
            CharacterCreationValues.ComboContent content;

            _character.Hue = CurrentColorOption[Layer.Invalid].Item2;

            if (!_characterInfo.IsFemale && race != RaceType.ELF)
            {
                layer = Layer.Beard;
                content = CharacterCreationValues.GetFacialHairComboContent(race);

                Item iti = CreateItem(content.GetGraphic(CurrentOption[layer]), CurrentColorOption[layer].Item2, layer);

                _character.PushToBack(iti);
            }

            layer = Layer.Hair;
            content = CharacterCreationValues.GetHairComboContent(_characterInfo.IsFemale, race);

            Item it = CreateItem(content.GetGraphic(CurrentOption[layer]), CurrentColorOption[layer].Item2, layer);

            _character.PushToBack(it);
        }

        private void HandleRaceChanged()
        {
            CurrentColorOption.Clear();
            HandleGenreChange();
            RaceType race = _characterInfo.Race;
            CharacterListFlags flags = World.ClientFeatures.Flags;
            LockedFeatureFlags locks = World.ClientLockedFeatures.Flags;

            bool allowElf = (flags & CharacterListFlags.CLF_ELVEN_RACE) != 0 && locks.HasFlag(LockedFeatureFlags.ML);
            bool allowGarg = locks.HasFlag(LockedFeatureFlags.SA);

            if (race == RaceType.ELF && !allowElf)
            {
                _nextButton.IsEnabled = false;
                _nextButton.Hue = 944;
            }
            else if (race == RaceType.GARGOYLE && !allowGarg)
            {
                _nextButton.IsEnabled = false;
                _nextButton.Hue = 944;
            }
            else
            {
                _nextButton.IsEnabled = true;
                _nextButton.Hue = 0;
            }
        }

        private void HandleGenreChange()
        {
            RaceType race = _characterInfo.Race;

            // drop the previous gender's (style, hue) selections: the pickers
            // below are rebuilt with fresh random colors, and AddCustomColorPicker
            // would otherwise keep reusing the stale hues from the dictionary
            // (its SetSelectedIndex path is a no-op while the picker grid is closed)
            CurrentColorOption.Clear();

            CurrentOption[Layer.Beard] = 0;

            if (_paperDoll != null)
            {
                Remove(_paperDoll);
            }

            if (_hairCombobox != null)
            {
                Remove(_hairCombobox);
                Remove(_hairLabel);
            }

            if (_facialCombobox != null)
            {
                Remove(_facialCombobox);
                Remove(_facialLabel);
            }

            foreach (CustomColorPicker customPicker in Children.OfType<CustomColorPicker>().ToList())
            {
                Remove(customPicker);
            }

            // Hair
            CharacterCreationValues.ComboContent content = CharacterCreationValues.GetHairComboContent(_characterInfo.IsFemale, race);

            // random style, skipping index 0 ("none"): the doll always has hair
            CurrentOption[Layer.Hair] = content.Labels.Length > 1
                ? RandomHelper.GetValue(1, content.Labels.Length - 1)
                : 0;

            bool isAsianLang = string.Compare(Settings.GlobalSettings.Language, "CHT", StringComparison.InvariantCultureIgnoreCase) == 0 ||
                string.Compare(Settings.GlobalSettings.Language, "KOR", StringComparison.InvariantCultureIgnoreCase) == 0 ||
                string.Compare(Settings.GlobalSettings.Language, "JPN", StringComparison.InvariantCultureIgnoreCase) == 0;

            bool unicode = isAsianLang;
            byte font = (byte)(isAsianLang ? 3 : 9);
            ushort hue = (ushort)(isAsianLang ? 0xFFFF : 0);

            Add
            (
                _hairLabel = new Label(Client.Game.UO.FileManager.Clilocs.GetString(race == RaceType.GARGOYLE ? 1112309 : 3000121), unicode, hue, font: font)
                {
                    X = 98, Y = 140
                },
                1
            );

            Add
            (
                _hairCombobox = new Combobox
                (
                    97,
                    155,
                    120,
                    content.Labels,
                    CurrentOption[Layer.Hair]
                ),
                1
            );

            _hairCombobox.OnOptionSelected += Hair_OnOptionSelected;

            // Facial Hair
            if (!_characterInfo.IsFemale && race != RaceType.ELF)
            {
                content = CharacterCreationValues.GetFacialHairComboContent(race);

                // random starting facial hair style, skipping index 0 ("none")
                CurrentOption[Layer.Beard] = content.Labels.Length > 1
                    ? RandomHelper.GetValue(1, content.Labels.Length - 1)
                    : 0;

                Add
                (
                    _facialLabel = new Label(Client.Game.UO.FileManager.Clilocs.GetString(race == RaceType.GARGOYLE ? 1112511 : 3000122), unicode, hue, font: font)
                    {
                        X = 98, Y = 184
                    },
                    1
                );

                Add
                (
                    _facialCombobox = new Combobox
                    (
                        97,
                        199,
                        120,
                        content.Labels,
                        CurrentOption[Layer.Beard]
                    ),
                    1
                );

                _facialCombobox.OnOptionSelected += Facial_OnOptionSelected;
            }
            else
            {
                _facialCombobox = null;
                _facialLabel = null;
            }

            // Skin
            ushort[] pallet = CharacterCreationValues.GetSkinPallet(race);

            int skinColumns = (pallet.Length + 7) / 8;

            AddCustomColorPicker
            (
                489,
                141,
                PadPalette(pallet, 8 * skinColumns),
                Layer.Invalid,
                3000183,
                8,
                skinColumns
            );

            // Shirt + Pants: one color family, nearby shades, so the outfit
            // looks coordinated. The color grid advances one color family per
            // ColorPickerBox.HueStep, each family holding 5 shades; the grid
            // span is hue 3..998, so stay inside it.
            // +3: ColorPickerBox swatches for the null-palette grid are
            // hue 3 + 5*k, so the outfit must land on selectable swatches
            int outfitFamily = RandomHelper.GetValue(0, 197) * ColorPickerBox.HueStep + 3; // 3 .. 993
            ushort shirtHue = (ushort) (outfitFamily + RandomHelper.GetValue(0, 4));
            ushort pantsHue = (ushort) (outfitFamily + Math.Max(0, RandomHelper.GetValue(-1, 1)));

            // Shirt Color
            AddCustomColorPicker
            (
                489,
                183,
                null,
                Layer.Shirt,
                3000440,
                10,
                20,
                (ushort?) shirtHue
            );

            // Pants Color
            if (race != RaceType.GARGOYLE)
            {
                AddCustomColorPicker
                (
                    489,
                    225,
                    null,
                    Layer.Pants,
                    3000441,
                    10,
                    20,
                    (ushort?) pantsHue
                );
            }

            // Hair
            pallet = CharacterCreationValues.GetHairPallet(race);
            int hairColumns = (pallet.Length + 7) / 8;

            AddCustomColorPicker
            (
                489,
                267,
                PadPalette(pallet, 8 * hairColumns),
                Layer.Hair,
                race == RaceType.GARGOYLE ? 1112322 : 3000184,
                8,
                hairColumns
            );

            if (!_characterInfo.IsFemale && race != RaceType.ELF)
            {
                // Facial: keeps the same color as the randomized hair so both match
                ushort? hairHue = CurrentColorOption.TryGetValue(Layer.Hair, out var hairOption) ? hairOption.Item2 : (ushort?) null;

                AddCustomColorPicker
                (
                    489,
                    309,
                    PadPalette(pallet, 8 * hairColumns),
                    Layer.Beard,
                    race == RaceType.GARGOYLE ? 1112512 : 3000446,
                    8,
                    pallet.Length >> 3,
                    hairHue
                );
            }

            CreateCharacter(_characterInfo.IsFemale, race);

            UpdateEquipments();

            Add
            (
                _paperDoll = new PaperDollInteractable(262, 135, _character, new PaperDollGump(World))
                {
                    AcceptMouseInput = false
                },
                1
            );

            _paperDoll.RequestUpdate();
        }

        /// <summary>
        ///     Pads a palette to the exact size of its picker grid (rows x
        ///     columns) so every grid cell has a valid entry. The last real hue
        ///     is repeated; padding never introduces colors beyond the palette.
        /// </summary>
        private static ushort[] PadPalette(ushort[] pallet, int cellCount)
        {
            if (pallet == null || pallet.Length >= cellCount)
            {
                return pallet;
            }

            ushort[] padded = new ushort[cellCount];

            for (int i = 0; i < cellCount; i++)
            {
                padded[i] = pallet[Math.Min(i, pallet.Length - 1)];
            }

            return padded;
        }

        private void AddCustomColorPicker
        (
            int x,
            int y,
            ushort[] pallet,
            Layer layer,
            int clilocLabel,
            int rows,
            int columns,
            ushort? forcedHue = null
        )
        {
            CustomColorPicker colorPicker;

            Add
            (
                colorPicker = new CustomColorPicker
                (
                    this,
                    layer,
                    clilocLabel,
                    pallet,
                    rows,
                    columns,
                    forcedHue
                )
                {
                    X = x, Y = y
                },
                1
            );

            if (!CurrentColorOption.ContainsKey(layer))
            {
                CurrentColorOption[layer] = new Tuple<int, ushort>(0, colorPicker.HueSelected);
            }
            else
            {
                colorPicker.SetSelectedIndex(CurrentColorOption[layer].Item1);
            }

            colorPicker.ColorSelected += ColorPicker_ColorSelected;
        }

        private void ColorPicker_ColorSelected(object sender, ColorSelectedEventArgs e)
        {
            if (e.SelectedIndex == 0xFFFF)
            {
                return;
            }

            CurrentColorOption[e.Layer] = new Tuple<int, ushort>(e.SelectedIndex, e.SelectedHue);

            if (e.Layer != Layer.Invalid)
            {
                Item item;

                if (_character.Race == RaceType.GARGOYLE && e.Layer == Layer.Shirt)
                {
                    item = _character.FindItemByLayer(Layer.Robe);
                }
                else
                {
                    item = _character.FindItemByLayer(_characterInfo.IsFemale && e.Layer == Layer.Pants ? Layer.Skirt : e.Layer);
                }

                if (item != null)
                {
                    item.Hue = e.SelectedHue;
                }
            }
            else
            {
                _character.Hue = e.SelectedHue;
            }

            _paperDoll.RequestUpdate();
        }

        private void Facial_OnOptionSelected(object sender, int e)
        {
            CurrentOption[Layer.Beard] = e;
            UpdateEquipments();
            _paperDoll.RequestUpdate();
        }

        private void Hair_OnOptionSelected(object sender, int e)
        {
            CurrentOption[Layer.Hair] = e;
            UpdateEquipments();
            _paperDoll.RequestUpdate();
        }

        public override void OnButtonClick(int buttonID)
        {
            CharCreationGump charCreationGump = UIManager.GetGump<CharCreationGump>();

            switch ((Buttons) buttonID)
            {
                case Buttons.FemaleButton:
                    _femaleRadio.IsClicked = true;
                    _maleRadio.IsClicked = false;
                    _characterInfo.IsFemale = true;

                    HandleGenreChange();

                    break;

                case Buttons.MaleButton:
                    _maleRadio.IsClicked = true;
                    _femaleRadio.IsClicked = false;
                    _characterInfo.IsFemale = false;

                    HandleGenreChange();

                    break;

                case Buttons.HumanButton:

                    _characterInfo.Race = RaceType.HUMAN;

                    if (!_humanRadio.IsClicked)
                    {
                        _humanRadio.IsClicked = true;

                        if (_elfRadio != null)
                        {
                            _elfRadio.IsClicked = false;
                        }

                        if (_gargoyleRadio != null)
                        {
                            _gargoyleRadio.IsClicked = false;
                        }

                        HandleRaceChanged();
                    }

                    break;

                case Buttons.ElfButton:

                    _characterInfo.Race = RaceType.ELF;

                    if (!_elfRadio.IsClicked)
                    {
                        _elfRadio.IsClicked = true;
                        _humanRadio.IsClicked = false;

                        if (_gargoyleRadio != null)
                        {
                            _gargoyleRadio.IsClicked = false;
                        }

                        HandleRaceChanged();
                    }

                    break;

                case Buttons.GargoyleButton:

                    _characterInfo.Race = RaceType.GARGOYLE;

                    if (!_gargoyleRadio.IsClicked)
                    {
                        _gargoyleRadio.IsClicked = true;
                        _elfRadio.IsClicked = false;
                        _humanRadio.IsClicked = false;

                        HandleRaceChanged();
                    }

                    break;

                case Buttons.Next:
                    _character.Name = _nameTextBox.Text;

                    if (ValidateCharacter(_character))
                    {
                        charCreationGump.SetCharacter(_character);
                    }

                    break;

                case Buttons.Prev:
                    charCreationGump.StepBack();

                    break;
            }

            base.OnButtonClick(buttonID);
        }

        private bool ValidateCharacter(PlayerMobile character)
        {
            int invalid = Validate(character.Name);
            if (invalid > 0)
            {
                UIManager.GetGump<CharCreationGump>()?.ShowMessage(Client.Game.UO.FileManager.Clilocs.GetString(invalid));

                return false;
            }
            
            Log.Trace($"Creating character '{character.Name}'");

            return true;
        }

        public static int Validate(string name)
        {
            return Validate(name, 2, 16, true, false, true, 1, _SpaceDashPeriodQuote, Client.Game.UO.Version >= ClientVersion.CV_5020 ? _Disallowed : new string[] { }, _StartDisallowed);
        }

        public static int Validate(string name, int minLength, int maxLength, bool allowLetters, bool allowDigits, bool noExceptionsAtStart, int maxExceptions, char[] exceptions, string[] disallowed, string[] startDisallowed)
        {
            if (string.IsNullOrEmpty(name) || name.Length < minLength)
                return 3000612;
            else if (name.Length > maxLength)
                return 3000611;
            else if (name.Trim() != name)
                return 3000611;

            int exceptCount = 0;

            name = name.ToLowerInvariant();

            if (!allowLetters || !allowDigits || (exceptions.Length > 0 && (noExceptionsAtStart || maxExceptions < int.MaxValue)))
            {
                for (int i = 0; i < name.Length; ++i)
                {
                    char c = name[i];

                    if (c >= 'a' && c <= 'z')
                    {
                        exceptCount = 0;
                    }
                    else if (c >= '0' && c <= '9')
                    {
                        if (!allowDigits)
                            return 3000611;

                        exceptCount = 0;
                    }
                    else
                    {
                        bool except = false;

                        for (int j = 0; !except && j < exceptions.Length; ++j)
                            if (c == exceptions[j])
                                except = true;

                        if (!except || (i == 0 && noExceptionsAtStart))
                            return 3000611;

                        if (exceptCount++ == maxExceptions)
                            return 3000611;
                    }
                }
            }

            for (int i = 0; i < disallowed.Length; ++i)
            {
                int indexOf = name.IndexOf(disallowed[i]);

                if (indexOf == -1)
                    continue;

                bool badPrefix = (indexOf == 0);

                for (int j = 0; !badPrefix && j < exceptions.Length; ++j)
                    badPrefix = (name[indexOf - 1] == exceptions[j]);

                if (!badPrefix)
                    continue;

                bool badSuffix = ((indexOf + disallowed[i].Length) >= name.Length);

                for (int j = 0; !badSuffix && j < exceptions.Length; ++j)
                    badSuffix = (name[indexOf + disallowed[i].Length] == exceptions[j]);

                if (badSuffix)
                    return 3000611;
            }

            for (int i = 0; i < startDisallowed.Length; ++i)
            {
                if (name.StartsWith(startDisallowed[i]))
                    return 3000611;
            }

            return 0;
        }

        private static readonly char[] _SpaceDashPeriodQuote = new char[]
        {
            ' ', '-', '.', '\''
        };

        private static string[] _StartDisallowed = new string[]
        {
            "seer",
            "counselor",
            "gm",
            "admin",
            "lady",
            "lord"
        };

        private static readonly string[] _Disallowed = new string[]
        {
            "jigaboo",
            "chigaboo",
            "wop",
            "kyke",
            "kike",
            "tit",
            "spic",
            "prick",
            "piss",
            "lezbo",
            "lesbo",
            "felatio",
            "dyke",
            "dildo",
            "chinc",
            "chink",
            "cunnilingus",
            "cum",
            "cocksucker",
            "cock",
            "clitoris",
            "clit",
            "ass",
            "hitler",
            "penis",
            "nigga",
            "nigger",
            "klit",
            "kunt",
            "jiz",
            "jism",
            "jerkoff",
            "jackoff",
            "goddamn",
            "fag",
            "blowjob",
            "bitch",
            "asshole",
            "dick",
            "pussy",
            "snatch",
            "cunt",
            "twat",
            "shit",
            "fuck",
            "tailor",
            "smith",
            "scholar",
            "rogue",
            "novice",
            "neophyte",
            "merchant",
            "medium",
            "master",
            "mage",
            "lb",
            "journeyman",
            "grandmaster",
            "fisherman",
            "expert",
            "chef",
            "carpenter",
            "british",
            "blackthorne",
            "blackthorn",
            "beggar",
            "archer",
            "apprentice",
            "adept",
            "gamemaster",
            "frozen",
            "squelched",
            "invulnerable",
            "osi",
            "origin"
        };

        private Item CreateItem(int id, ushort hue, Layer layer)
        {
            Item existsItem = _character.FindItemByLayer(layer);

            if (existsItem != null)
            {
                World.RemoveItem(existsItem, true);
                _character.Remove(existsItem);
            }

            if (id == 0)
            {
                return null;
            }

            // This is a workaround to avoid to see naked guy
            // We are simulating server objects into World.Items map.
            Item item = World.GetOrCreateItem(0x4000_0000 + (uint) layer); // use layer as unique Serial
            _character.Remove(item);
            item.Graphic = (ushort) id;
            item.Hue = hue;
            item.Layer = layer;
            item.Container = _character;
            //

            return item;
        }

        private enum Buttons
        {
            MaleButton,
            FemaleButton,
            HumanButton,
            ElfButton,
            GargoyleButton,
            Prev,
            Next
        }

        private class ColorSelectedEventArgs : EventArgs
        {
            public ColorSelectedEventArgs(Layer layer, ushort[] pallet, int selectedIndex)
            {
                Layer = layer;
                Pallet = pallet;
                SelectedIndex = selectedIndex;
            }

            public Layer Layer { get; }

            private ushort[] Pallet { get; }

            public int SelectedIndex { get; }

            public ushort SelectedHue => Pallet != null && SelectedIndex >= 0 && SelectedIndex < Pallet.Length ? Pallet[SelectedIndex] : (ushort) 0xFFFF;
        }

        private class CustomColorPicker : Control
        {
            //private readonly ColorBox _box;
            private readonly int _cellH;
            private readonly int _cellW;
            private readonly ColorBox _colorPicker;
            private ColorPickerBox _colorPickerBox;
            private readonly int _columns, _rows;
            private int _lastSelectedIndex;
            private readonly Layer _layer;
            private readonly ushort[] _pallet;
            private readonly Gump _gump;

            public CustomColorPicker(Gump gump, Layer layer, int label, ushort[] pallet, int rows, int columns, ushort? initialHue = null)
            {
                _gump = gump;
                Width = 121;
                Height = 25;
                _cellW = 125 / columns;
                _cellH = 280 / rows;
                _columns = columns;
                _rows = rows;
                _layer = layer;
                _pallet = pallet;

                bool isAsianLang = string.Compare(Settings.GlobalSettings.Language, "CHT", StringComparison.InvariantCultureIgnoreCase) == 0 ||
                    string.Compare(Settings.GlobalSettings.Language, "KOR", StringComparison.InvariantCultureIgnoreCase) == 0 ||
                    string.Compare(Settings.GlobalSettings.Language, "JPN", StringComparison.InvariantCultureIgnoreCase) == 0;

                bool unicode = isAsianLang;
                byte font = (byte)(isAsianLang ? 3 : 9);
                ushort hue = (ushort)(isAsianLang ? 0xFFFF : 0);

                Add
                (
                    new Label(Client.Game.UO.FileManager.Clilocs.GetString(label), unicode, hue, font: font)
                    {
                        X = 0,
                        Y = 0
                    }
                );

                // Random starting color, unless a matching hue was forced from
                // another picker (e.g. facial hair keeps the hair color, or the
                // coordinated shirt/pants outfit). Non-palette pickers pick any
                // hue; palette ones start at index 2: the first entries are plain
                // white / extreme shades that look bad as a default.
                ushort swatchHue;

                if (initialHue.HasValue)
                {
                    swatchHue = initialHue.Value;
                }
                else if (pallet == null || pallet.Length == 0)
                {
                    swatchHue = (ushort) RandomHelper.GetValue(2, 999);
                }
                else
                {
                    // +1: ColorPickerBox swatches display palette[hue] + 1 (see
                    // CreateTexture), so the pick must match a selectable swatch
                    swatchHue = (ushort) (pallet[RandomHelper.GetValue(2, pallet.Length - 1)] + 1);
                }

                Add
                (
                    _colorPicker = new ColorBox(121, 23, swatchHue)
                    {
                        X = 1,
                        Y = 15
                    }
                );

                _colorPicker.MouseUp += ColorPicker_MouseClick;
            }

            public ushort HueSelected => _colorPicker.Hue;

            public event EventHandler<ColorSelectedEventArgs> ColorSelected;

            public void SetSelectedIndex(int index)
            {
                if (_colorPickerBox != null)
                {
                    _colorPickerBox.SelectedIndex = index;

                    SetCurrentHue();
                }
            }

            private void SetCurrentHue()
            {
                _colorPicker.Hue = _colorPickerBox.SelectedHue;
                _lastSelectedIndex = _colorPickerBox.SelectedIndex;

                _colorPickerBox.Dispose();
            }

            private void ColorPickerBoxOnMouseUp(object sender, MouseEventArgs e)
            {
                int column = e.X / _cellW;
                int row = e.Y / _cellH;
                int selectedIndex = row * _columns + column;

                if (selectedIndex >= 0 && selectedIndex < _colorPickerBox.Hues.Length)
                {
                    ColorSelected?.Invoke(this, new ColorSelectedEventArgs(_layer, _colorPickerBox.Hues, selectedIndex));
                    SetCurrentHue();
                }
            }

            private void ColorPicker_MouseClick(object sender, MouseEventArgs e)
            {
                if (e.Button == MouseButtonType.Left)
                {
                    _colorPickerBox?.Dispose();
                    _colorPickerBox = null;

                    if (_colorPickerBox == null)
                    {
                        _colorPickerBox = new ColorPickerBox
                        (
                            _gump.World,
                            489,
                            141,
                            _rows,
                            _columns,
                            _cellW,
                            _cellH,
                            _pallet
                        )
                        {
                            IsModal = true,
                            LayerOrder = UILayer.Over,
                            ModalClickOutsideAreaClosesThisControl = true,
                            ShowLivePreview = false,
                            SelectedIndex = _lastSelectedIndex
                        };

                        UIManager.Add(_colorPickerBox);

                        _colorPickerBox.ColorSelectedIndex += ColorPickerBoxOnColorSelectedIndex;
                        _colorPickerBox.MouseUp += ColorPickerBoxOnMouseUp;
                    }
                }
            }

            private void ColorPickerBoxOnColorSelectedIndex(object sender, EventArgs e)
            {
                ColorSelected?.Invoke(this, new ColorSelectedEventArgs(_layer, _colorPickerBox.Hues, _colorPickerBox.SelectedIndex));
            }
        }
    }
}
