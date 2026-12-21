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
using System.Collections.Specialized;
using System.ComponentModel;
using System.Diagnostics;
using System.Linq;
using System.Threading.Tasks;

namespace ComboMaker
{
    /// <summary>Game macros: fighting-game special moves and other input sequences, fired by one key.</summary>
    public sealed partial class MainViewModel
    {
        public MacroPlayer Player { get; private set; }

        void InitMacros()
        {
            Player = new MacroPlayer();
            Engine.Player = Player;
            Engine.MacrosEnabled = Settings.MacrosEnabled;
            Engine.FacingChanged += (id, left) => _ui.InvokeAsync(() =>
            {
                var set = Settings.MacroSets.FirstOrDefault(x => x.Id == id);
                if (set != null) { _facingFromHook = true; set.FacingLeft = left; _facingFromHook = false; }
                FacingAnnounce?.Invoke(set, left);
            });
            Player.Played += id => _ui.InvokeAsync(() =>
            {
                var m = Settings.MacroSets.SelectMany(x => x.Macros).FirstOrDefault(x => x.Id == id);
                if (m != null) m.Uses++;
                Settings.Expansions++;
                Raise(nameof(StatsText));
            });

            Settings.MacroSets.CollectionChanged += OnSetsChanged;
            foreach (var s in Settings.MacroSets) WatchSet(s);
            _selectedSet = Settings.MacroSets.FirstOrDefault();
            _selectedMacro = _selectedSet?.Macros.FirstOrDefault();
            RebuildMacros();
        }

        bool _facingFromHook;
        /// <summary>For the tray balloon when a facing key is pressed in a game.</summary>
        public event Action<MacroSet, bool> FacingAnnounce;

        void OnSetsChanged(object s, NotifyCollectionChangedEventArgs e)
        {
            if (e.NewItems != null) foreach (MacroSet m in e.NewItems) WatchSet(m);
            if (e.OldItems != null) foreach (MacroSet m in e.OldItems) UnwatchSet(m);
            MacrosChanged();
        }

        void WatchSet(MacroSet s)
        {
            s.PropertyChanged += OnSetProp;
            s.Macros.CollectionChanged += OnMacroListChanged;
            s.Apps.CollectionChanged += OnMacroListChanged;
            s.Buttons.CollectionChanged += OnMacroListChanged;
            foreach (var m in s.Macros) m.PropertyChanged += OnMacroProp;
            foreach (var b in s.Buttons) b.PropertyChanged += OnButtonProp;
        }

        void UnwatchSet(MacroSet s)
        {
            s.PropertyChanged -= OnSetProp;
            s.Macros.CollectionChanged -= OnMacroListChanged;
            s.Apps.CollectionChanged -= OnMacroListChanged;
            s.Buttons.CollectionChanged -= OnMacroListChanged;
            foreach (var m in s.Macros) m.PropertyChanged -= OnMacroProp;
            foreach (var b in s.Buttons) b.PropertyChanged -= OnButtonProp;
        }

        void OnSetProp(object s, PropertyChangedEventArgs e)
        {
            if (e.PropertyName == nameof(MacroSet.FacingLeft) && _facingFromHook) { _saveTimer.Stop(); _saveTimer.Start(); return; }
            MacrosChanged();
            if (e.PropertyName == nameof(MacroSet.FacingLeft) || e.PropertyName == nameof(MacroSet.FramesPerStep)) RaiseMacroPreview();
        }

        void OnMacroListChanged(object s, NotifyCollectionChangedEventArgs e)
        {
            if (e.NewItems != null) foreach (var o in e.NewItems) { if (o is Macro m) m.PropertyChanged += OnMacroProp; if (o is ButtonMap b) b.PropertyChanged += OnButtonProp; }
            if (e.OldItems != null) foreach (var o in e.OldItems) { if (o is Macro m) m.PropertyChanged -= OnMacroProp; if (o is ButtonMap b) b.PropertyChanged -= OnButtonProp; }
            MacrosChanged();
        }

        void OnMacroProp(object s, PropertyChangedEventArgs e)
        {
            if (e.PropertyName == nameof(Macro.Problem) || e.PropertyName == nameof(Macro.Pretty) || e.PropertyName == nameof(Macro.ListTip)) return;
            MacrosChanged();
            if (s == _selectedMacro) RaiseMacroPreview();
        }

        void OnButtonProp(object s, PropertyChangedEventArgs e) { MacrosChanged(); RaiseMacroPreview(); }

        void MacrosChanged()
        {
            RebuildMacros();
            _saveTimer.Stop();
            _saveTimer.Start();
        }

        /// <summary>Compiles every active macro for the hook and player threads, checks for problems, and creates the virtual pad if needed.</summary>
        void RebuildMacros()
        {
            var entries = new List<MacroEntry>();
            var snaps = new List<MacroSetSnap>();
            var keys = new Dictionary<(int, int), Macro>();

            foreach (var set in Settings.MacroSets)
            {
                var snap = new MacroSetSnap
                {
                    Id = set.Id, Output = set.Output, Dirs = set.PadDirections, PassThrough = set.PassThrough, FacingLeft = set.FacingLeft,
                    FacingVk = set.FacingVk, FacingMods = set.FacingMods, Scope = set.Scope,
                    Apps = new HashSet<string>(set.Apps, StringComparer.OrdinalIgnoreCase),
                    Up = set.KeyUp, Down = set.KeyDown, Left = set.KeyLeft, Right = set.KeyRight,
                };
                foreach (var b in set.Buttons) { if (b.Name.Length == 0) continue; snap.Pad[b.Name] = b.Pad; snap.Keys[b.Name] = b.Key; }

                foreach (var m in set.Macros)
                {
                    var steps = MacroCompiler.Compile(m.Sequence, set, out string err);
                    string problem = err ?? "";
                    if (problem.Length == 0 && m.TriggerVk == 0) problem = "Choose a key to press for this move (Set key).";
                    if (problem.Length == 0 && set.Enabled && m.Enabled)
                    {
                        if (keys.TryGetValue((m.TriggerVk, m.TriggerMods), out var other))
                            problem = $"{m.TriggerName} is also the key for “{other.Name}”{(other.Set_ != set ? $" in {other.Set_?.Name}" : "")}. Only one of them will play.";
                        else keys[(m.TriggerVk, m.TriggerMods)] = m;
                    }
                    if (problem.Length == 0 && set.Output == MacroOutput.Keyboard && IsTriggerAlsoGameKey(set, m.TriggerVk))
                        problem = $"{m.TriggerName} is also one of this game's own keys, so pressing it plays the move instead of that button.";
                    m.Problem = problem;

                    if (!set.Enabled || !m.Enabled || steps == null || m.TriggerVk == 0) continue;
                    entries.Add(new MacroEntry
                    {
                        Id = m.Id, Name = m.Name, Vk = m.TriggerVk, Mods = m.TriggerMods, Set = snap,
                        Steps = steps, Mirrored = MacroCompiler.Compile(m.Sequence, set, out _, mirror: true),
                    });
                }
                if (set.Enabled) snaps.Add(snap);
            }
            Engine.UpdateMacros(entries.ToArray(), snaps.ToArray());
            ActiveMacros = entries.Count;

            bool needPad = Settings.MacrosEnabled && Settings.MacroSets.Any(s => s.Enabled && s.Output == MacroOutput.Controller && s.Macros.Count > 0);
            bool pass = Settings.MacroSets.Any(s => s.Enabled && s.Output == MacroOutput.Controller && s.PassThrough);
            Player.SetPad(needPad, pass);
            Raise(nameof(PadStatus)); Raise(nameof(PadMissing)); Raise(nameof(PadOk));
        }

        static bool IsTriggerAlsoGameKey(MacroSet set, int vk) =>
            vk == set.KeyUp || vk == set.KeyDown || vk == set.KeyLeft || vk == set.KeyRight || set.Buttons.Any(b => b.Key == vk);

        int _activeMacros;
        public int ActiveMacros { get => _activeMacros; private set { if (Set(ref _activeMacros, value)) Raise(nameof(MacroSub)); } }

        // ---------------- mode & selection ----------------

        bool _macroMode;
        /// <summary>Sidebar switch: Phrases or Game macros.</summary>
        public bool MacroMode
        {
            get => _macroMode;
            set
            {
                if (!Set(ref _macroMode, value)) return;
                ShowSettings = false; ShowHelp = false;
                Raise(nameof(ShowMain)); Raise(nameof(ShowMacros)); Raise(nameof(PhraseMode));
            }
        }
        public bool PhraseMode { get => !_macroMode; set => MacroMode = !value; }

        MacroSet _selectedSet;
        public MacroSet SelectedSet
        {
            get => _selectedSet;
            set
            {
                if (!Set(ref _selectedSet, value)) return;
                Raise(nameof(HasSet)); Raise(nameof(MacroSub));
                SelectedMacro = value?.Macros.FirstOrDefault();
            }
        }
        public bool HasSet => _selectedSet != null;

        Macro _selectedMacro;
        public Macro SelectedMacro
        {
            get => _selectedMacro;
            set { if (Set(ref _selectedMacro, value)) { Raise(nameof(HasMacro)); RaiseMacroPreview(); } }
        }
        public bool HasMacro => _selectedMacro != null;

        void RaiseMacroPreview() { Raise(nameof(MacroPreview)); Raise(nameof(MacroTiming)); }

        public string MacroPreview => _selectedMacro == null ? "" : MacroCompiler.Pretty(_selectedMacro.Sequence, _selectedSet);
        public string MacroTiming
        {
            get
            {
                if (_selectedMacro == null || _selectedSet == null) return "";
                var steps = MacroCompiler.Compile(_selectedMacro.Sequence, _selectedSet, out string err);
                if (steps == null) return err;
                string side = _selectedSet.FacingLeft ? " Facing left now, so forward and back are swapped when it plays." : "";
                return MacroCompiler.Describe(steps) + "." + side;
            }
        }

        public string MacroSub => _selectedSet == null ? "" :
            $"{_selectedSet.Macros.Count} move{(_selectedSet.Macros.Count == 1 ? "" : "s")} · " +
            (_selectedSet.Enabled ? (_selectedSet.IsController ? "sent to a virtual Xbox controller" : "sent as keyboard keys") : "off: turn it on to use these moves");

        public bool MacrosEnabled
        {
            get => Settings.MacrosEnabled;
            set { Settings.MacrosEnabled = value; Engine.MacrosEnabled = value; Raise(); MacrosChanged(); }
        }

        public string PadStatus
        {
            get
            {
                if (Player == null) return "";
                if (Player.PadReady) { int i = Player.PadIndex; return "Virtual Xbox controller connected" + (i >= 0 ? $" as player {i + 1}." : "."); }
                if (Player.PadError != null) return Player.PadError;
                return "The virtual controller turns on when a game set that uses it is on.";
            }
        }
        public bool PadMissing => Player?.PadError != null;
        public bool PadOk => Player?.PadReady == true;

        // ---------------- editing ----------------

        public MacroSet AddSet(MacroSet s)
        {
            Settings.MacroSets.Add(s);
            SelectedSet = s;
            return s;
        }

        public void DeleteSet(MacroSet s)
        {
            if (s == null) return;
            int i = Settings.MacroSets.IndexOf(s);
            Settings.MacroSets.Remove(s);
            SelectedSet = Settings.MacroSets.Count == 0 ? null : Settings.MacroSets[Math.Clamp(i, 0, Settings.MacroSets.Count - 1)];
        }

        public Macro AddMacro()
        {
            if (_selectedSet == null) AddSet(MacroPresets.Blank());
            var m = new Macro { Sequence = "2 3 6+" + (_selectedSet.Buttons.FirstOrDefault()?.Name ?? "LP") };
            _selectedSet.Macros.Add(m);
            SelectedMacro = m;
            Raise(nameof(MacroSub));
            return m;
        }

        public void DeleteMacro(Macro m)
        {
            if (m?.Set_ == null) return;
            var set = m.Set_;
            int i = set.Macros.IndexOf(m);
            set.Macros.Remove(m);
            SelectedMacro = set.Macros.Count == 0 ? null : set.Macros[Math.Clamp(i, 0, set.Macros.Count - 1)];
            Raise(nameof(MacroSub));
        }

        public void SetMacroTrigger(Macro m, int vk, int mods) { if (m != null && vk != 0) { m.TriggerVk = vk; m.TriggerMods = mods; } }
        public void SetFacingKey(MacroSet s, int vk, int mods) { if (s != null && vk != 0) { s.FacingVk = vk; s.FacingMods = mods; } }

        /// <summary>Plays the selected move after a countdown, so there's time to click into the game.</summary>
        public async Task TestMacro(Action<int> tick)
        {
            var m = _selectedMacro; var set = _selectedSet;
            if (m == null || set == null) return;
            var steps = MacroCompiler.Compile(m.Sequence, set, out _);
            if (steps == null) return;
            if (set.Output == MacroOutput.Controller) Player.SetPad(true, set.PassThrough);
            for (int i = 3; i > 0; i--) { tick(i); await Task.Delay(1000); }
            tick(0);
            var snap = new MacroSetSnap
            {
                Id = set.Id, Output = set.Output, Dirs = set.PadDirections, FacingLeft = set.FacingLeft,
                Up = set.KeyUp, Down = set.KeyDown, Left = set.KeyLeft, Right = set.KeyRight, Scope = AppScope.AllApps, Apps = new HashSet<string>(),
            };
            foreach (var b in set.Buttons) { snap.Pad[b.Name] = b.Pad; snap.Keys[b.Name] = b.Key; }
            Player.Play(new MacroEntry { Id = m.Id, Name = m.Name, Set = snap, Steps = steps, Mirrored = MacroCompiler.Compile(m.Sequence, set, out _, mirror: true) });
            RebuildMacros();
        }

        /// <summary>Installs ViGEmBus with Windows Package Manager after the user confirms.</summary>
        public async Task<(bool ok, string message)> InstallViGEm()
        {
            try
            {
                var psi = new ProcessStartInfo("winget", "install --id ViGEm.ViGEmBus --exact --source winget --silent --accept-package-agreements --accept-source-agreements --disable-interactivity")
                { UseShellExecute = false, CreateNoWindow = true, RedirectStandardOutput = true, RedirectStandardError = true };
                using var p = Process.Start(psi);
                string output = await p.StandardOutput.ReadToEndAsync();
                await Task.Run(() => p.WaitForExit());
                int code = p.ExitCode;
                RebuildMacros();
                if (code == 0 || Player.PadReady) return (true, Player.PadReady ? "ViGEmBus is installed and the virtual controller is connected." : "ViGEmBus is installed. Restart Windows if the virtual controller doesn't appear.");
                return (false, $"ViGEmBus wasn't installed (winget code 0x{code:X8}). The administrator prompt may have been declined.\n\nYou can download it yourself from https://github.com/nefarius/ViGEmBus/releases");
            }
            catch (System.ComponentModel.Win32Exception)
            {
                return (false, "Windows Package Manager (winget) isn't available on this PC.\n\nDownload ViGEmBus yourself from https://github.com/nefarius/ViGEmBus/releases");
            }
        }
    }
}
