// ComboMaker - one key does the whole move; a few letters type the whole phrase.
// Copyright (C) 2026 Sara Drew (jadekitten)
// SPDX-License-Identifier: GPL-3.0-or-later
//
// This program is free software: you can redistribute it and/or modify it under the terms of the
// GNU General Public License as published by the Free Software Foundation, either version 3 of the
// License, or (at your option) any later version.
//
// This program is distributed in the hope that it will be useful, but WITHOUT ANY WARRANTY; without
// even the implied warranty of MERCHANTABILITY or FITNESS FOR A PARTICULAR PURPOSE. See the GNU
// General Public License (LICENSE file) for more details, or <https://www.gnu.org/licenses/>.

using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Collections.Specialized;
using System.Globalization;
using System.Linq;
using System.Text;
using System.Text.Json.Serialization;

namespace ComboMaker
{
    /// <summary>Where a macro's inputs go.</summary>
    public enum MacroOutput { Controller = 0, Keyboard = 1 }
    public enum PadDirections { DPad = 0, LeftStick = 1 }

    /// <summary>One game button: what the macro calls it (LP, HK, BL…), and what it presses on the virtual pad or keyboard.</summary>
    public sealed class ButtonMap : Observable
    {
        string _name = "";
        public string Name { get => _name; set => Set(ref _name, (value ?? "").Trim().ToUpperInvariant()); }

        string _pad = "A";
        /// <summary>Xbox button: A B X Y LB RB LT RT Back Start LS RS.</summary>
        public string Pad { get => _pad; set => Set(ref _pad, value ?? "A"); }

        int _key;
        /// <summary>Keyboard key (virtual-key code) for keyboard output.</summary>
        public int Key { get => _key; set { if (Set(ref _key, value)) Raise(nameof(KeyName)); } }

        string _label = "";
        /// <summary>Plain-English name, e.g. "Light Punch".</summary>
        public string Label { get => _label; set => Set(ref _label, value ?? ""); }

        [JsonIgnore] public string KeyName => _key == 0 ? "Not set" : KeyNames.Key(_key);
        public override string ToString() => $"{_name} ({_label})";
    }

    public sealed class Macro : Observable
    {
        public Guid Id { get; set; } = Guid.NewGuid();

        string _name = "New move";
        public string Name { get => _name; set => Set(ref _name, value ?? ""); }

        string _seq = "";
        /// <summary>Numpad notation, e.g. "2 3 6+HP". See <see cref="MacroCompiler"/>.</summary>
        public string Sequence { get => _seq; set => Set(ref _seq, value ?? ""); }

        int _vk, _mods;
        public int TriggerVk { get => _vk; set { if (Set(ref _vk, value)) Raise(nameof(TriggerName)); } }
        public int TriggerMods { get => _mods; set { if (Set(ref _mods, value)) Raise(nameof(TriggerName)); } }

        bool _enabled = true;
        public bool Enabled { get => _enabled; set => Set(ref _enabled, value); }

        string _notes = "";
        public string Notes { get => _notes; set => Set(ref _notes, value ?? ""); }

        int _uses;
        public int Uses { get => _uses; set => Set(ref _uses, value); }

        [JsonIgnore] public MacroSet Set_ { get; set; }
        string _problem = "";
        [JsonIgnore] public string Problem { get => _problem; set => Set(ref _problem, value ?? ""); }
        [JsonIgnore] public string TriggerName => _vk == 0 ? "No key" : KeyNames.Combo(_vk, _mods);
        [JsonIgnore] public string Pretty => MacroCompiler.Pretty(_seq, Set_);

        protected override void OnChanged(string name)
        {
            if (name != nameof(Pretty) && name != nameof(ListTip)) { Raise(nameof(Pretty)); Raise(nameof(ListTip)); }
        }

        [JsonIgnore]
        public string ListTip
        {
            get
            {
                string s = _vk == 0 ? $"{_name}: no key yet. Select it and click Set key." : $"Press {TriggerName} to do {_name}: {Pretty}";
                if (_notes.Length > 0) s += "\n" + _notes;
                if (!_enabled) s += "\nOff.";
                if (_problem.Length > 0) s += "\n" + _problem;
                return s;
            }
        }

        public override string ToString() => $"{TriggerName}: {_name}";
        public Macro Clone() => new Macro { Name = _name + " copy", Sequence = _seq, Notes = _notes, Enabled = _enabled };
    }

    /// <summary>A set of macros for one game: its buttons, how they're sent, and which way your character faces.</summary>
    public sealed class MacroSet : Observable
    {
        public Guid Id { get; set; } = Guid.NewGuid();

        string _name = "New game";
        public string Name { get => _name; set => Set(ref _name, value ?? ""); }

        string _about = "";
        public string About { get => _about; set => Set(ref _about, value ?? ""); }

        bool _enabled = true;
        public bool Enabled { get => _enabled; set => Set(ref _enabled, value); }

        MacroOutput _output;
        public MacroOutput Output { get => _output; set { if (Set(ref _output, value)) { Raise(nameof(IsController)); Raise(nameof(IsKeyboard)); } } }

        PadDirections _padDirs;
        public PadDirections PadDirections { get => _padDirs; set => Set(ref _padDirs, value); }

        bool _passThrough;
        /// <summary>Copy the real Xbox-style controller into the virtual one, so you can play with your pad and add macros on top.</summary>
        public bool PassThrough { get => _passThrough; set => Set(ref _passThrough, value); }

        bool _facingLeft;
        /// <summary>Numpad notation assumes facing right; when facing left, forward and back swap.</summary>
        public bool FacingLeft { get => _facingLeft; set { if (Set(ref _facingLeft, value)) Raise(nameof(FacingText)); } }

        int _facingVk, _facingMods;
        public int FacingVk { get => _facingVk; set { if (Set(ref _facingVk, value)) Raise(nameof(FacingKeyName)); } }
        public int FacingMods { get => _facingMods; set { if (Set(ref _facingMods, value)) Raise(nameof(FacingKeyName)); } }

        int _frames = 3;
        /// <summary>How long each step is held, in 1/60 s frames.</summary>
        public int FramesPerStep { get => _frames; set { if (Set(ref _frames, Math.Clamp(value, 1, 20))) Raise(nameof(FramesText)); } }

        AppScope _scope;
        public AppScope Scope { get => _scope; set { if (Set(ref _scope, value)) Raise(nameof(ShowApps)); } }

        int _up = 0x26, _down = 0x28, _left = 0x25, _right = 0x27;
        public int KeyUp { get => _up; set { if (Set(ref _up, value)) RaiseDirKeys(); } }
        public int KeyDown { get => _down; set { if (Set(ref _down, value)) RaiseDirKeys(); } }
        public int KeyLeft { get => _left; set { if (Set(ref _left, value)) RaiseDirKeys(); } }
        public int KeyRight { get => _right; set { if (Set(ref _right, value)) RaiseDirKeys(); } }
        void RaiseDirKeys() => Raise(nameof(DirKeysText));

        ObservableCollection<string> _apps;
        public ObservableCollection<string> Apps
        {
            get => _apps;
            set { _apps = value ?? new ObservableCollection<string>(); Raise(); }
        }

        ObservableCollection<ButtonMap> _buttons;
        public ObservableCollection<ButtonMap> Buttons
        {
            get => _buttons;
            set { _buttons = value ?? new ObservableCollection<ButtonMap>(); Raise(); }
        }

        ObservableCollection<Macro> _macros;
        public ObservableCollection<Macro> Macros
        {
            get => _macros;
            set
            {
                if (_macros != null) _macros.CollectionChanged -= OnMacrosChanged;
                _macros = value ?? new ObservableCollection<Macro>();
                foreach (var m in _macros) m.Set_ = this;
                _macros.CollectionChanged += OnMacrosChanged;
                Raise(); Raise(nameof(CountText));
            }
        }

        public MacroSet()
        {
            Apps = new ObservableCollection<string>();
            Buttons = new ObservableCollection<ButtonMap>();
            Macros = new ObservableCollection<Macro>();
        }

        void OnMacrosChanged(object s, NotifyCollectionChangedEventArgs e)
        {
            if (e.NewItems != null) foreach (Macro m in e.NewItems) m.Set_ = this;
            Raise(nameof(CountText));
        }

        public bool AppliesTo(string process)
        {
            if (_scope == AppScope.AllApps) return true;
            bool listed = _apps.Any(a => string.Equals(a, process, StringComparison.OrdinalIgnoreCase));
            return _scope == AppScope.OnlyIn ? listed : !listed;
        }

        [JsonIgnore] public bool IsController => _output == MacroOutput.Controller;
        [JsonIgnore] public bool IsKeyboard => _output == MacroOutput.Keyboard;
        [JsonIgnore] public bool ShowApps => _scope != AppScope.AllApps;
        [JsonIgnore] public string CountText => _macros.Count.ToString();
        [JsonIgnore] public string FacingText => _facingLeft ? "Facing left (on the right of the screen)" : "Facing right (on the left of the screen)";
        [JsonIgnore] public string FacingKeyName => _facingVk == 0 ? "No key" : KeyNames.Combo(_facingVk, _facingMods);
        [JsonIgnore] public string FramesText => $"{_frames} frame{(_frames == 1 ? "" : "s")} ({_frames * 1000 / 60} ms) per step";
        [JsonIgnore] public string DirKeysText => $"{KeyNames.Key(_up)} / {KeyNames.Key(_down)} / {KeyNames.Key(_left)} / {KeyNames.Key(_right)}";
        public override string ToString() => _name;
    }

    // =====================================================================================
    // Notation
    // =====================================================================================

    /// <summary>One moment of a macro: a direction (numpad 1-9, 5 = neutral) plus buttons, held for some frames.</summary>
    public sealed class MacroStep
    {
        public int Dir = 5;
        public List<string> Buttons = new List<string>();
        public int Frames;
    }

    /// <summary>
    /// Fighting-game numpad notation (as if facing right):
    /// <code>
    ///   7 8 9      ↖ ↑ ↗
    ///   4 5 6  =   ← · →      also U D F B, UF UB DF DB, N
    ///   1 2 3      ↙ ↓ ↘
    /// </code>
    /// Steps are separated by spaces or commas. "+" presses things together (6+HP, LP+LK).
    /// ":N" holds a step for N frames (4:60 = hold back for one second). "*N" mashes a button N times (HP*6).
    /// "5:10" waits. Everything is let go at the end.
    /// </summary>
    public static class MacroCompiler
    {
        static readonly Dictionary<string, int> DirWords = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase)
        {
            ["N"] = 5, ["U"] = 8, ["D"] = 2, ["F"] = 6, ["B"] = 4, ["UF"] = 9, ["FU"] = 9, ["UB"] = 7, ["BU"] = 7,
            ["DF"] = 3, ["FD"] = 3, ["DB"] = 1, ["BD"] = 1,
            ["↑"] = 8, ["↓"] = 2, ["→"] = 6, ["←"] = 4, ["↗"] = 9, ["↖"] = 7, ["↘"] = 3, ["↙"] = 1, ["·"] = 5,
        };
        static readonly string[] Arrows = { "", "↙", "↓", "↘", "←", "·", "→", "↖", "↑", "↗" };

        public static int Mirror(int dir) => dir switch { 1 => 3, 3 => 1, 4 => 6, 6 => 4, 7 => 9, 9 => 7, _ => dir };

        /// <summary>Compiles a sequence. Returns null and an error message if it can't be read.</summary>
        public static List<MacroStep> Compile(string seq, MacroSet set, out string error, bool mirror = false)
        {
            error = null;
            var steps = new List<MacroStep>();
            int def = set?.FramesPerStep ?? 3;
            var names = new HashSet<string>((set?.Buttons ?? new ObservableCollection<ButtonMap>()).Select(b => b.Name), StringComparer.OrdinalIgnoreCase);
            if (string.IsNullOrWhiteSpace(seq)) { error = "The move is empty. Type its inputs, e.g. 2 3 6+HP."; return null; }

            foreach (var raw in seq.Split(new[] { ' ', ',', '\t', '\r', '\n', '>' }, StringSplitOptions.RemoveEmptyEntries))
            {
                string tok = raw.Trim();
                int frames = def, mash = 1;
                int star = tok.IndexOf('*');
                if (star > 0)
                {
                    if (!int.TryParse(tok.Substring(star + 1), out mash) || mash < 1 || mash > 60) { error = $"“{raw}”: after * put how many presses (1-60)."; return null; }
                    tok = tok.Substring(0, star);
                }
                int colon = tok.IndexOf(':');
                if (colon > 0)
                {
                    if (!int.TryParse(tok.Substring(colon + 1), out frames) || frames < 1 || frames > 600) { error = $"“{raw}”: after : put how many frames to hold (1-600; 60 = one second)."; return null; }
                    tok = tok.Substring(0, colon);
                }

                var step = new MacroStep { Frames = frames };
                foreach (var part in tok.Split('+', StringSplitOptions.RemoveEmptyEntries))
                {
                    string p = part.Trim();
                    if (p.Length == 1 && p[0] >= '1' && p[0] <= '9') step.Dir = p[0] - '0';
                    else if (DirWords.TryGetValue(p, out int d)) step.Dir = d;
                    else if (names.Contains(p)) step.Buttons.Add(names.First(n => n.Equals(p, StringComparison.OrdinalIgnoreCase)));
                    else
                    {
                        error = names.Count == 0 ? $"“{p}” isn't a direction, and this game has no buttons set up yet."
                                                 : $"“{p}” isn't a direction or one of this game's buttons ({string.Join(", ", names)}).";
                        return null;
                    }
                }
                if (mirror) step.Dir = Mirror(step.Dir);

                // Two identical steps in a row (B B, LP LP) are two taps: let go briefly between them, or the game sees one long hold.
                var prev = steps.Count > 0 ? steps[steps.Count - 1] : null;
                if (prev != null && (prev.Dir != 5 || prev.Buttons.Count > 0) && prev.Dir == step.Dir && prev.Buttons.SequenceEqual(step.Buttons))
                    steps.Add(new MacroStep { Dir = 5, Frames = def });

                if (mash > 1)
                {
                    for (int i = 0; i < mash; i++)
                    {
                        steps.Add(new MacroStep { Dir = step.Dir, Buttons = new List<string>(step.Buttons), Frames = frames });
                        steps.Add(new MacroStep { Dir = step.Dir, Frames = Math.Max(1, frames) }); // let go between presses
                    }
                }
                else steps.Add(step);
            }
            if (steps.Count > 400) { error = "That's too long for one move (400 steps at most)."; return null; }
            return steps;
        }

        public static int TotalFrames(List<MacroStep> steps) => steps?.Sum(s => s.Frames) ?? 0;

        /// <summary>Arrows instead of numbers, for people who don't know numpad notation: "↓ ↘ → + HP".</summary>
        public static string Pretty(string seq, MacroSet set)
        {
            var steps = Compile(seq, set, out string err);
            if (steps == null) return seq;
            var sb = new StringBuilder();
            foreach (var raw in seq.Split(new[] { ' ', ',', '\t', '\r', '\n', '>' }, StringSplitOptions.RemoveEmptyEntries))
            {
                string tok = raw;
                string suffix = "";
                int star = tok.IndexOf('*'); if (star > 0) { suffix = " ×" + tok.Substring(star + 1); tok = tok.Substring(0, star); }
                int colon = tok.IndexOf(':');
                if (colon > 0 && int.TryParse(tok.Substring(colon + 1), out int f)) { suffix = $" (hold {f / 60.0:0.#} s)" + suffix; tok = tok.Substring(0, colon); }
                var parts = tok.Split('+', StringSplitOptions.RemoveEmptyEntries).Select(p =>
                {
                    if (p.Length == 1 && p[0] >= '1' && p[0] <= '9') return Arrows[p[0] - '0'];
                    if (DirWords.TryGetValue(p, out int d)) return Arrows[d];
                    return p.ToUpperInvariant();
                });
                if (sb.Length > 0) sb.Append("  ");
                sb.Append(string.Join("+", parts)).Append(suffix);
            }
            return sb.ToString();
        }

        public static string Describe(List<MacroStep> steps)
        {
            if (steps == null) return "";
            int f = TotalFrames(steps);
            return $"{steps.Count} step{(steps.Count == 1 ? "" : "s")}, {f} frames ({f / 60.0:0.00} s)";
        }
    }

    // =====================================================================================
    // Ready-made examples
    // =====================================================================================

    public static class MacroPresets
    {
        // Virtual-key codes for the defaults
        const int VK_LCONTROL = 0xA2, VK_LMENU = 0xA4, VK_SPACE = 0x20, VK_LSHIFT = 0xA0, VK_Z = 0x5A, VK_X = 0x58;

        static void B(MacroSet s, string name, string label, string pad, int key) =>
            s.Buttons.Add(new ButtonMap { Name = name, Label = label, Pad = pad, Key = key });

        static void M(MacroSet s, string name, string seq, int vk, string notes = "") =>
            s.Macros.Add(new Macro { Name = name, Sequence = seq, TriggerVk = vk, Notes = notes });

        /// <summary>Street Fighter II (Champion Edition / Turbo / Super): six buttons, motion and charge moves.</summary>
        public static MacroSet StreetFighter2()
        {
            var s = new MacroSet
            {
                Name = "Street Fighter II",
                About = "Classic special moves for Street Fighter II and its Champion Edition, Turbo and Super versions. Keyboard keys follow MAME's player 1 defaults; the controller layout matches most Capcom collections.",
                FramesPerStep = 3,
                Enabled = false,
            };
            B(s, "LP", "Light Punch (Jab)", "X", VK_LCONTROL);
            B(s, "MP", "Medium Punch (Strong)", "Y", VK_LMENU);
            B(s, "HP", "Heavy Punch (Fierce)", "RB", VK_SPACE);
            B(s, "LK", "Light Kick (Short)", "A", VK_LSHIFT);
            B(s, "MK", "Medium Kick (Forward)", "B", VK_Z);
            B(s, "HK", "Heavy Kick (Roundhouse)", "RT", VK_X);
            // Number keys 1-0 as triggers: easy to find, and not used by the game's default controls.
            M(s, "Ryu / Ken: Hadoken (fireball)", "2 3 6+HP", 0x31, "Quarter circle forward + punch.");
            M(s, "Ryu / Ken: Shoryuken (dragon punch)", "6 2 3+HP", 0x32, "Forward, down, down-forward + punch.");
            M(s, "Ryu / Ken: Tatsumaki (hurricane kick)", "2 1 4+MK", 0x33, "Quarter circle back + kick.");
            M(s, "Guile: Sonic Boom", "4:60 6+HP", 0x34, "Charge back for about a second, then forward + punch.");
            M(s, "Guile / Chun-Li: Flash Kick / Spinning Bird Kick", "2:60 8+HK", 0x35, "Charge down, then up + kick.");
            M(s, "Chun-Li: Lightning Legs", "HK*6", 0x36, "Mash kick.");
            M(s, "E. Honda / Blanka: Hundred Hand Slap / Electric Thunder", "HP*6", 0x37, "Mash punch.");
            M(s, "Blanka / E. Honda: Rolling Attack / Sumo Headbutt", "4:60 6+HP", 0x38, "Charge back, then forward + punch.");
            M(s, "Dhalsim: Yoga Flame", "6 3 2 1 4+HP", 0x39, "Half circle back + punch.");
            M(s, "Zangief: Spinning Piledriver", "6 3 2 1 4 7 8+HP", 0x30, "Full circle + punch. Get close first.");
            return s;
        }

        /// <summary>Mortal Kombat II (arcade): five buttons, tap and hold-and-release moves.</summary>
        public static MacroSet MortalKombat2()
        {
            var s = new MacroSet
            {
                Name = "Mortal Kombat II",
                About = "Well-known special moves from arcade Mortal Kombat II. B = back (away from your opponent), F = forward. Keyboard keys follow MAME's player 1 defaults; check your emulator's input settings if a button seems swapped. The arcade game runs a little slower than 60 frames a second, so timing is 4 frames.",
                FramesPerStep = 4,
                Enabled = false,
            };
            B(s, "HP", "High Punch", "Y", VK_LCONTROL);
            B(s, "BL", "Block", "RB", VK_LMENU);
            B(s, "HK", "High Kick", "B", VK_SPACE);
            B(s, "LP", "Low Punch", "X", VK_LSHIFT);
            B(s, "LK", "Low Kick", "A", VK_Z);
            M(s, "Scorpion: Spear (“Get over here!”)", "B B LP", 0x31, "Back, back, low punch.");
            M(s, "Scorpion: Teleport Punch", "D B HP", 0x32, "Down, back, high punch.");
            M(s, "Sub-Zero: Ice Blast", "D F LP", 0x33, "Down, forward, low punch.");
            M(s, "Sub-Zero: Slide", "B+LP+BL+LK:6", 0x34, "Back with low punch, block and low kick together.");
            M(s, "Liu Kang: High Fireball", "F F HP", 0x35, "Forward, forward, high punch.");
            M(s, "Liu Kang: Flying Kick", "F F HK", 0x36, "Forward, forward, high kick.");
            M(s, "Liu Kang: Bicycle Kick", "LK:240", 0x37, "Hold low kick for about 4 seconds, then let go.");
            M(s, "Raiden: Teleport", "D U", 0x38, "Down, up.");
            M(s, "Raiden: Torpedo (flying)", "B B F", 0x39, "Back, back, forward.");
            M(s, "Kung Lao: Hat Throw", "B F LP", 0x30, "Back, forward, low punch.");
            M(s, "Kitana: Fan Throw", "F F HP+LP", 0x51, "Forward, forward, high and low punch together. Key: Q.");
            return s;
        }

        /// <summary>An empty set with the six common fighting-game buttons, for any other game.</summary>
        public static MacroSet Blank()
        {
            var s = new MacroSet { Name = "My game", About = "Set up the buttons to match your game, then add moves." };
            B(s, "LP", "Light Punch", "X", VK_LCONTROL);
            B(s, "MP", "Medium Punch", "Y", VK_LMENU);
            B(s, "HP", "Heavy Punch", "RB", VK_SPACE);
            B(s, "LK", "Light Kick", "A", VK_LSHIFT);
            B(s, "MK", "Medium Kick", "B", VK_Z);
            B(s, "HK", "Heavy Kick", "RT", VK_X);
            return s;
        }
    }
}
