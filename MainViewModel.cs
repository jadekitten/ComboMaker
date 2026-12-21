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
using System.ComponentModel;
using System.Linq;
using System.Windows;
using System.Windows.Threading;

namespace ComboMaker
{
    public sealed partial class MainViewModel : Observable
    {
        public AppSettings Settings { get; }
        public ExpanderEngine Engine { get; }
        readonly DispatcherTimer _saveTimer;
        readonly Dispatcher _ui = Dispatcher.CurrentDispatcher;
        public event Action<bool> EngineToggled;

        public ObservableCollection<Phrase> Visible { get; } = new ObservableCollection<Phrase>();

        public MainViewModel(AppSettings s, ExpanderEngine engine)
        {
            Settings = s;
            Engine = engine;
            _saveTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(500) };
            _saveTimer.Tick += (o, e) => { _saveTimer.Stop(); SaveNow(); };

            Engine.Enabled = s.Enabled;
            Engine.HotkeyVk = s.HotkeyVk;
            Engine.HotkeyMods = s.HotkeyMods;
            Engine.HotkeyPressed += () => _ui.InvokeAsync(() => EngineEnabled = !EngineEnabled);
            Engine.Expanded += (id, saved) => _ui.InvokeAsync(() => OnExpanded(id, saved));

            Settings.Folders.CollectionChanged += OnFoldersChanged;
            foreach (var f in Settings.Folders) Watch(f);
            InitMacros();
            _selectedFolder = null;
            RefreshVisible();
            SelectedPhrase = Visible.FirstOrDefault();
            Rebuild();
        }

        // ---------------- change tracking ----------------

        void OnFoldersChanged(object s, NotifyCollectionChangedEventArgs e)
        {
            if (e.NewItems != null) foreach (PhraseFolder f in e.NewItems) Watch(f);
            if (e.OldItems != null) foreach (PhraseFolder f in e.OldItems) Unwatch(f);
            Changed();
            RefreshVisible();
        }

        void Watch(PhraseFolder f)
        {
            f.PropertyChanged += OnFolderProp;
            f.Phrases.CollectionChanged += OnPhrasesChanged;
            f.Apps.CollectionChanged += OnAppsChanged;
            foreach (var p in f.Phrases) p.PropertyChanged += OnPhraseProp;
        }

        void Unwatch(PhraseFolder f)
        {
            f.PropertyChanged -= OnFolderProp;
            f.Phrases.CollectionChanged -= OnPhrasesChanged;
            f.Apps.CollectionChanged -= OnAppsChanged;
            foreach (var p in f.Phrases) p.PropertyChanged -= OnPhraseProp;
        }

        void OnFolderProp(object s, PropertyChangedEventArgs e)
        {
            if (e.PropertyName == nameof(PhraseFolder.Name) || e.PropertyName == nameof(PhraseFolder.Enabled) ||
                e.PropertyName == nameof(PhraseFolder.Scope) || e.PropertyName == nameof(PhraseFolder.Trigger)) Changed();
        }

        void OnAppsChanged(object s, NotifyCollectionChangedEventArgs e) => Changed();

        void OnPhrasesChanged(object s, NotifyCollectionChangedEventArgs e)
        {
            if (e.NewItems != null) foreach (Phrase p in e.NewItems) p.PropertyChanged += OnPhraseProp;
            if (e.OldItems != null) foreach (Phrase p in e.OldItems) p.PropertyChanged -= OnPhraseProp;
            Changed();
            RefreshVisible();
        }

        void OnPhraseProp(object s, PropertyChangedEventArgs e)
        {
            string n = e.PropertyName;
            if (n == nameof(Phrase.Abbreviation) || n == nameof(Phrase.Text) || n == nameof(Phrase.Description) || n == nameof(Phrase.Kind) ||
                n == nameof(Phrase.Enabled) || n == nameof(Phrase.CaseSensitive) || n == nameof(Phrase.Uses)) Changed();
            if (s == _selectedPhrase && (n == nameof(Phrase.Text) || n == nameof(Phrase.Abbreviation) || n == nameof(Phrase.Kind) || n == nameof(Phrase.CaseSensitive)))
            { Raise(nameof(PreviewText)); Raise(nameof(PreviewCaption)); }
        }

        /// <summary>Something the user edited: rebuild what the engine expands and save shortly.</summary>
        public void Changed()
        {
            Rebuild();
            _saveTimer.Stop();
            _saveTimer.Start();
        }

        public void SaveNow()
        {
            _saveTimer.Stop();
            Settings.Enabled = EngineEnabled;
            SettingsStore.Save(Settings);
        }

        /// <summary>Copies all active phrases into a snapshot the hook thread can read safely, and flags problems.</summary>
        void Rebuild()
        {
            var entries = new List<Entry>();
            var byAbbr = new Dictionary<string, List<Phrase>>(StringComparer.OrdinalIgnoreCase);
            foreach (var f in Settings.Folders)
                foreach (var p in f.Phrases)
                {
                    if (p.Abbreviation.Length == 0) continue;
                    if (!byAbbr.TryGetValue(p.Abbreviation, out var l)) byAbbr[p.Abbreviation] = l = new List<Phrase>();
                    l.Add(p);
                }

            foreach (var f in Settings.Folders)
            {
                bool immediate = (f.Trigger == TriggerMode.Default ? Settings.Trigger : f.Trigger) == TriggerMode.Immediate;
                var apps = new HashSet<string>(f.Apps, StringComparer.OrdinalIgnoreCase);
                foreach (var p in f.Phrases)
                {
                    p.Problem = ProblemFor(p, f, byAbbr);
                    if (!f.Enabled || !p.Enabled || p.Abbreviation.Length == 0 || p.Abbreviation.Any(char.IsWhiteSpace)) continue;
                    if (p.Kind == PhraseKind.Text && p.Text.Length == 0) continue;
                    entries.Add(new Entry
                    {
                        PhraseId = p.Id, Abbr = p.Abbreviation, CaseSensitive = p.CaseSensitive, Kind = p.Kind, Text = p.Text,
                        Immediate = immediate, Scope = f.Scope, Apps = apps,
                    });
                }
            }
            Engine.Update(new Snapshot
            {
                Entries = entries.ToArray(), WordStart = Settings.WordStart, AdaptCase = Settings.AdaptCase,
                SkipPasswords = Settings.SkipPasswordFields, UndoBackspace = Settings.UndoWithBackspace, Insert = Settings.Insert,
            });
            ActiveCount = entries.Count;
        }

        string ProblemFor(Phrase p, PhraseFolder f, Dictionary<string, List<Phrase>> byAbbr)
        {
            if (p.Abbreviation.Length == 0) return "Needs an abbreviation before it can expand.";
            if (p.Abbreviation.Any(char.IsWhiteSpace)) return "Abbreviations can't contain spaces: a space is what makes the phrase expand.";
            if (p.Kind == PhraseKind.Text && p.Text.Length == 0) return "The phrase is empty, so there's nothing to type.";
            if (p.Kind == PhraseKind.Open && p.Text.Trim().Length == 0) return "Add the website address or program to open.";
            if (byAbbr.TryGetValue(p.Abbreviation, out var same) && same.Count > 1)
            {
                var other = same.First(x => x != p);
                string where = other.Folder == f ? "this folder" : $"the folder “{other.Folder?.Name}”";
                return $"Another phrase in {where} also uses “{p.Abbreviation}”. Only one of them will expand.";
            }
            bool immediate = (f.Trigger == TriggerMode.Default ? Settings.Trigger : f.Trigger) == TriggerMode.Immediate;
            if (immediate && p.Abbreviation.Length > 0)
            {
                // With immediate expansion, "ad" fires before "add" can ever be typed.
                foreach (var kv in byAbbr)
                    if (kv.Key.Length > p.Abbreviation.Length && kv.Key.EndsWith(p.Abbreviation, StringComparison.OrdinalIgnoreCase) == false &&
                        kv.Key.StartsWith(p.Abbreviation, StringComparison.OrdinalIgnoreCase))
                        return $"Expands as soon as it's typed, so “{kv.Key}” (which starts with it) can never be typed in full.";
                if (p.Abbreviation.All(char.IsLetter) && p.Abbreviation.Length <= 3)
                    return "Short, letters-only abbreviations that expand immediately can fire inside normal words. Starting it with ; or , avoids that.";
            }
            return "";
        }

        // ---------------- folders & phrases ----------------

        PhraseFolder _selectedFolder;
        /// <summary>Null = "All phrases".</summary>
        public PhraseFolder SelectedFolder
        {
            get => _selectedFolder;
            set
            {
                if (!Set(ref _selectedFolder, value)) return;
                Raise(nameof(IsAll)); Raise(nameof(ListHeading)); Raise(nameof(ListSub));
                RefreshVisible();
                SelectedPhrase = Visible.FirstOrDefault();
            }
        }

        public bool IsAll => _selectedFolder == null;
        public int TotalCount => Settings.Folders.Sum(f => f.Phrases.Count);
        public string ListHeading => _selectedFolder?.Name ?? "All phrases";
        public string ListSub => _selectedFolder == null ? $"{TotalCount} phrases in {Settings.Folders.Count} folder{(Settings.Folders.Count == 1 ? "" : "s")}" : _selectedFolder.ScopeText;

        string _search = "";
        public string Search
        {
            get => _search;
            set { if (Set(ref _search, value ?? "")) { RefreshVisible(); if (!Visible.Contains(_selectedPhrase)) SelectedPhrase = Visible.FirstOrDefault(); } }
        }

        public void RefreshVisible()
        {
            var keep = _selectedPhrase;
            IEnumerable<Phrase> src = _selectedFolder != null ? _selectedFolder.Phrases : Settings.Folders.SelectMany(f => f.Phrases);
            string q = _search.Trim();
            if (q.Length > 0)
                src = src.Where(p => p.Abbreviation.Contains(q, StringComparison.OrdinalIgnoreCase) ||
                                     p.Text.Contains(q, StringComparison.OrdinalIgnoreCase) ||
                                     p.Description.Contains(q, StringComparison.OrdinalIgnoreCase));
            var list = src.ToList();
            Visible.Clear();
            foreach (var p in list) Visible.Add(p);
            Raise(nameof(EmptyText)); Raise(nameof(TotalCount)); Raise(nameof(ListSub));
            if (keep != null && Visible.Contains(keep)) { _selectedPhrase = null; SelectedPhrase = keep; }
        }

        public string EmptyText => Visible.Count > 0 ? "" :
            _search.Trim().Length > 0 ? $"No phrases match “{_search.Trim()}”." :
            "No phrases here yet. Click New phrase to add one.";

        Phrase _selectedPhrase;
        public Phrase SelectedPhrase
        {
            get => _selectedPhrase;
            set
            {
                if (!Set(ref _selectedPhrase, value)) return;
                Raise(nameof(HasPhrase)); Raise(nameof(PreviewText)); Raise(nameof(PreviewCaption));
            }
        }
        public bool HasPhrase => _selectedPhrase != null;

        public string PreviewCaption
        {
            get
            {
                var p = _selectedPhrase;
                if (p == null || p.Abbreviation.Length == 0) return "PREVIEW";
                if (p.Kind == PhraseKind.Open) return $"TYPING {p.Abbreviation.ToUpperInvariant()} OPENS";
                bool immediate = ((p.Folder?.Trigger ?? TriggerMode.Default) == TriggerMode.Default ? Settings.Trigger : p.Folder.Trigger) == TriggerMode.Immediate;
                return immediate ? "AS SOON AS YOU TYPE IT, YOU GET" : "TYPE IT, THEN SPACE OR PUNCTUATION, AND YOU GET";
            }
        }

        public string PreviewText
        {
            get
            {
                var p = _selectedPhrase;
                if (p == null) return "";
                if (p.Kind == PhraseKind.Open) return p.Text.Trim().Length == 0 ? "(nothing yet)" : p.Text.Trim();
                return p.Text.Length == 0 ? "(nothing yet)" : Fields.Preview(p.Text);
            }
        }

        public PhraseFolder TargetFolder => _selectedFolder ?? _selectedPhrase?.Folder ?? Settings.Folders.FirstOrDefault();

        public Phrase AddPhrase()
        {
            var f = TargetFolder;
            if (f == null) { f = new PhraseFolder(); Settings.Folders.Add(f); }
            var p = new Phrase();
            Search = "";
            f.Phrases.Add(p);
            SelectedPhrase = p;
            return p;
        }

        public void DeletePhrase(Phrase p)
        {
            if (p?.Folder == null) return;
            int idx = Visible.IndexOf(p);
            p.Folder.Phrases.Remove(p);
            SelectedPhrase = Visible.Count == 0 ? null : Visible[Math.Clamp(idx, 0, Visible.Count - 1)];
        }

        public void MovePhrase(Phrase p, PhraseFolder to)
        {
            if (p?.Folder == null || to == null || p.Folder == to) return;
            p.Folder.Phrases.Remove(p);
            to.Phrases.Add(p);
            RefreshVisible();
            SelectedPhrase = Visible.Contains(p) ? p : Visible.FirstOrDefault();
        }

        public PhraseFolder AddFolder(string name = "New folder")
        {
            var f = new PhraseFolder { Name = name };
            Settings.Folders.Add(f);
            SelectedFolder = f;
            return f;
        }

        public void DeleteFolder(PhraseFolder f)
        {
            if (f == null) return;
            Settings.Folders.Remove(f);
            if (Settings.Folders.Count == 0) Settings.Folders.Add(new PhraseFolder());
            SelectedFolder = null;
        }

        void OnExpanded(Guid id, int saved)
        {
            Settings.Expansions++;
            Settings.CharsSaved += saved;
            var p = Settings.Folders.SelectMany(f => f.Phrases).FirstOrDefault(x => x.Id == id);
            if (p != null) p.Uses++;
            Raise(nameof(StatsText));
            _saveTimer.Stop(); _saveTimer.Start();
        }

        // ---------------- engine on/off & status ----------------

        public bool EngineEnabled
        {
            get => Engine.Enabled;
            set
            {
                if (Engine.Enabled == value) return;
                Engine.Enabled = value;
                Settings.Enabled = value;
                Raise(); Raise(nameof(EngineTip)); Raise(nameof(StatusText));
                _saveTimer.Stop(); _saveTimer.Start();
                EngineToggled?.Invoke(value);
            }
        }

        public string HotkeyName => KeyNames.Combo(Settings.HotkeyVk, Settings.HotkeyMods);
        public string EngineTip => (EngineEnabled ? "Expanding: abbreviations turn into phrases as you type. Click to pause." : "Paused: nothing expands. Click to start expanding again.")
                                   + (Settings.HotkeyVk != 0 ? $"\nShortcut from any app: {HotkeyName}." : "");

        int _activeCount;
        public int ActiveCount { get => _activeCount; private set { if (Set(ref _activeCount, value)) Raise(nameof(StatusText)); } }

        string _currentApp = "";
        public string CurrentApp { get => _currentApp; private set { if (Set(ref _currentApp, value)) Raise(nameof(StatusText)); } }

        public string StatusText
        {
            get
            {
                if (!Engine.HookOk) return "ComboMaker couldn't start watching the keyboard. Restart it; if that doesn't help, see Help → Troubleshooting.";
                if (!EngineEnabled) return $"Paused. Nothing expands until you turn it back on{(Settings.HotkeyVk != 0 ? " or press " + HotkeyName : "")}.";
                string app = string.IsNullOrEmpty(_currentApp) || _currentApp.Equals("ComboMaker", StringComparison.OrdinalIgnoreCase)
                    ? "Nothing expands inside ComboMaker itself, so you can edit safely."
                    : $"Typing in {_currentApp}.exe.";
                return $"{_activeCount} phrase{(_activeCount == 1 ? "" : "s")} ready. {app}";
            }
        }

        public string StatsText => Settings.Expansions == 0 ? "No expansions yet" :
            $"{Settings.Expansions:N0} expansion{(Settings.Expansions == 1 ? "" : "s")} · {Settings.CharsSaved:N0} characters you didn't have to type";

        public bool IsAdminProp => IsAdmin;
        public string SettingsPath => SettingsStore.FilePath;
        public string AdminText => IsAdmin ? "Running as administrator" : "Standard user";
        public static bool IsAdmin
        {
            get
            {
                try { return new System.Security.Principal.WindowsPrincipal(System.Security.Principal.WindowsIdentity.GetCurrent()).IsInRole(System.Security.Principal.WindowsBuiltInRole.Administrator); }
                catch { return false; }
            }
        }

        public void Tick() => CurrentApp = Engine.CurrentProcess;

        // ---------------- pages ----------------

        bool _showSettings, _showHelp;
        public bool ShowSettings { get => _showSettings; set { if (Set(ref _showSettings, value)) { if (value) ShowHelp = false; Raise(nameof(ShowMain)); Raise(nameof(ShowMacros)); } } }
        public bool ShowHelp { get => _showHelp; set { if (Set(ref _showHelp, value)) { if (value) ShowSettings = false; Raise(nameof(ShowMain)); Raise(nameof(ShowMacros)); } } }
        public bool ShowMain => !_showSettings && !_showHelp && !_macroMode;
        public bool ShowMacros => !_showSettings && !_showHelp && _macroMode;

        // ---------------- settings ----------------

        public string Theme
        {
            get => Settings.Theme;
            set
            {
                if (Settings.Theme == value) return;
                Settings.Theme = value; ComboMaker.Theme.Apply(value);
                Raise(); Raise(nameof(ThemeGlyph)); Raise(nameof(ThemeTip)); Changed();
            }
        }
        public void RefreshTheme() { ComboMaker.Theme.Apply(Settings.Theme); Raise(nameof(ThemeGlyph)); }
        public string ThemeGlyph => ComboMaker.Theme.IsDark ? "\uE706" : "\uE708";
        public string ThemeTip => ComboMaker.Theme.IsDark ? "Switch to light mode" : "Switch to dark mode";

        public TriggerMode Trigger
        {
            get => Settings.Trigger;
            set { if (value == TriggerMode.Default || Settings.Trigger == value) return; Settings.Trigger = value; Raise(); Raise(nameof(PreviewCaption)); Changed(); }
        }
        public bool WordStart { get => Settings.WordStart; set { Settings.WordStart = value; Raise(); Changed(); } }
        public bool AdaptCase { get => Settings.AdaptCase; set { Settings.AdaptCase = value; Raise(); Changed(); } }
        public InsertMethod Insert { get => Settings.Insert; set { Settings.Insert = value; Raise(); Changed(); } }
        public bool SkipPasswordFields { get => Settings.SkipPasswordFields; set { Settings.SkipPasswordFields = value; Raise(); Changed(); } }
        public bool UndoWithBackspace { get => Settings.UndoWithBackspace; set { Settings.UndoWithBackspace = value; Raise(); Changed(); } }
        public bool CloseToTray { get => Settings.CloseToTray; set { Settings.CloseToTray = value; Raise(); Changed(); } }
        public bool StartMinimized { get => Settings.StartMinimized; set { Settings.StartMinimized = value; Raise(); Changed(); } }

        public bool StartWithWindows
        {
            get => Autostart.IsEnabled;
            set
            {
                try { Autostart.Set(value); }
                catch (Exception ex) { MessageBox.Show("Couldn't change the start-up setting:\n" + ex.Message, "ComboMaker", MessageBoxButton.OK, MessageBoxImage.Warning); }
                Raise();
            }
        }

        bool _capturingHotkey;
        public bool CapturingHotkey { get => _capturingHotkey; set { if (Set(ref _capturingHotkey, value)) Raise(nameof(HotkeyButtonText)); } }
        public string HotkeyButtonText => _capturingHotkey ? "Press the keys…  (Esc cancels)" : HotkeyName;

        public string SetHotkey(int vk, int mods)
        {
            CapturingHotkey = false;
            if (vk != 0 && mods == 0 && !KeyNames.SafeAlone(vk))
            {
                Engine.HotkeyVk = Settings.HotkeyVk; Engine.HotkeyMods = Settings.HotkeyMods;
                return $"{KeyNames.Key(vk)} on its own would stop that key typing. Hold Ctrl, Alt or Win with it, or use an F-key, Pause or Scroll Lock.";
            }
            if (vk == 0 && mods == 0) { Engine.HotkeyVk = Settings.HotkeyVk; Engine.HotkeyMods = Settings.HotkeyMods; return null; } // Esc: unchanged
            Settings.HotkeyVk = vk; Settings.HotkeyMods = mods;
            Engine.HotkeyVk = vk; Engine.HotkeyMods = mods;
            Raise(nameof(HotkeyName)); Raise(nameof(HotkeyButtonText)); Raise(nameof(EngineTip)); Changed();
            return null;
        }

        public void ClearHotkey()
        {
            Settings.HotkeyVk = 0; Settings.HotkeyMods = 0;
            Engine.HotkeyVk = 0; Engine.HotkeyMods = 0;
            Raise(nameof(HotkeyName)); Raise(nameof(HotkeyButtonText)); Raise(nameof(EngineTip)); Changed();
        }

        public bool HasTypoFolder => Settings.Folders.Any(f => f.Name == "Common typos");
        public void AddTypos()
        {
            if (HasTypoFolder) { SelectedFolder = Settings.Folders.First(f => f.Name == "Common typos"); return; }
            var f = Samples.Typos();
            Settings.Folders.Add(f);
            Raise(nameof(HasTypoFolder));
            ShowSettings = false;
            SelectedFolder = f;
        }
    }
}
