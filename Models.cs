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
using System.Collections.ObjectModel;
using System.Collections.Specialized;
using System.ComponentModel;
using System.Linq;
using System.Runtime.CompilerServices;
using System.Text.Json.Serialization;

namespace ComboMaker
{
    /// <summary>When an abbreviation is replaced.</summary>
    public enum TriggerMode { Default = 0, Immediate = 1, AfterDelimiter = 2 }
    /// <summary>Which apps a folder's phrases work in.</summary>
    public enum AppScope { AllApps = 0, OnlyIn = 1, AllExcept = 2 }
    public enum PhraseKind { Text = 0, Open = 1 }
    public enum InsertMethod { Auto = 0, Type = 1, Paste = 2 }

    public abstract class Observable : INotifyPropertyChanged
    {
        public event PropertyChangedEventHandler PropertyChanged;
        protected virtual void OnChanged(string name) { }
        protected void Raise([CallerMemberName] string name = null) => PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(name));
        protected bool Set<T>(ref T field, T value, [CallerMemberName] string name = null)
        {
            if (Equals(field, value)) return false;
            field = value; Raise(name); OnChanged(name); return true;
        }
    }

    public sealed class Phrase : Observable
    {
        public Guid Id { get; set; } = Guid.NewGuid();

        string _abbr = "";
        /// <summary>What you type. No spaces.</summary>
        public string Abbreviation { get => _abbr; set => Set(ref _abbr, (value ?? "").Trim()); }

        string _text = "";
        /// <summary>What it becomes: text with optional {fields}, or (for Open) a website address or program path.</summary>
        public string Text { get => _text; set => Set(ref _text, value ?? ""); }

        string _desc = "";
        /// <summary>Optional name shown in the list instead of the start of the text.</summary>
        public string Description { get => _desc; set => Set(ref _desc, value ?? ""); }

        PhraseKind _kind;
        public PhraseKind Kind { get => _kind; set => Set(ref _kind, value); }

        bool _enabled = true;
        public bool Enabled { get => _enabled; set => Set(ref _enabled, value); }

        bool _caseSensitive;
        /// <summary>Only expand when typed with exactly the same capitals (and don't adapt the capitals of the result).</summary>
        public bool CaseSensitive { get => _caseSensitive; set => Set(ref _caseSensitive, value); }

        int _uses;
        public int Uses { get => _uses; set => Set(ref _uses, value); }

        // ---------- display (not saved) ----------
        [JsonIgnore] public PhraseFolder Folder { get; set; }

        string _problem = "";
        /// <summary>Set by the view model: duplicate abbreviation, spaces, etc. Empty when fine.</summary>
        [JsonIgnore] public string Problem { get => _problem; set => Set(ref _problem, value ?? ""); }

        [JsonIgnore] public string AbbrDisplay => _abbr.Length == 0 ? "(none)" : _abbr;
        [JsonIgnore] public string FolderName => Folder?.Name ?? "";
        [JsonIgnore] public bool IsOpen => _kind == PhraseKind.Open;

        [JsonIgnore]
        public string Title
        {
            get
            {
                if (!string.IsNullOrWhiteSpace(_desc)) return _desc.Trim();
                string t = _text.Replace("\r", "").Replace('\n', ' ').Replace('\t', ' ').Trim();
                if (t.Length == 0) return _kind == PhraseKind.Open ? "(nothing to open yet)" : "(empty)";
                if (_kind == PhraseKind.Open) t = "Open " + t;
                return t.Length > 70 ? t.Substring(0, 69) + "…" : t;
            }
        }

        [JsonIgnore]
        public string ListTip
        {
            get
            {
                if (_abbr.Length == 0) return "This phrase has no abbreviation yet, so it never expands. Select it and type one.";
                string what = _kind == PhraseKind.Open ? $"opens {(_text.Length == 0 ? "(not set)" : _text)}" : "is replaced with this phrase";
                string s = $"Type {_abbr} and it {what}.";
                if (!_enabled) s += "\nOff: it won't expand until you turn it back on.";
                if (_problem.Length > 0) s += "\n" + _problem;
                if (_uses > 0) s += $"\nUsed {_uses} time{(_uses == 1 ? "" : "s")}.";
                return s;
            }
        }

        [JsonIgnore] public string EnabledTip => _enabled ? "On. Click to stop this phrase expanding without deleting it." : "Off. Click to let this phrase expand again.";

        protected override void OnChanged(string name)
        {
            Raise(nameof(Title)); Raise(nameof(ListTip)); Raise(nameof(AbbrDisplay)); Raise(nameof(EnabledTip)); Raise(nameof(IsOpen));
        }

        public override string ToString() => $"{AbbrDisplay}: {Title}"; // what screen readers announce in the list

        public Phrase Clone() => new Phrase { Abbreviation = _abbr, Text = _text, Description = _desc, Kind = _kind, Enabled = _enabled, CaseSensitive = _caseSensitive };
    }

    public sealed class PhraseFolder : Observable
    {
        public Guid Id { get; set; } = Guid.NewGuid();

        string _name = "My phrases";
        public string Name { get => _name; set => Set(ref _name, value ?? ""); }

        bool _enabled = true;
        public bool Enabled { get => _enabled; set => Set(ref _enabled, value); }

        AppScope _scope;
        public AppScope Scope { get => _scope; set => Set(ref _scope, value); }

        TriggerMode _trigger;
        /// <summary>Default = use the setting in Settings.</summary>
        public TriggerMode Trigger { get => _trigger; set => Set(ref _trigger, value); }

        ObservableCollection<string> _apps;
        /// <summary>Process names without ".exe", used by <see cref="Scope"/>.</summary>
        public ObservableCollection<string> Apps
        {
            get => _apps;
            set
            {
                if (_apps != null) _apps.CollectionChanged -= OnAppsChanged;
                _apps = value ?? new ObservableCollection<string>();
                _apps.CollectionChanged += OnAppsChanged;
                Raise(); Raise(nameof(ScopeText)); Raise(nameof(FolderTip));
            }
        }

        ObservableCollection<Phrase> _phrases;
        public ObservableCollection<Phrase> Phrases
        {
            get => _phrases;
            set
            {
                if (_phrases != null) _phrases.CollectionChanged -= OnPhrasesChanged;
                _phrases = value ?? new ObservableCollection<Phrase>();
                foreach (var p in _phrases) p.Folder = this;
                _phrases.CollectionChanged += OnPhrasesChanged;
                Raise(); Raise(nameof(CountText));
            }
        }

        public PhraseFolder()
        {
            Apps = new ObservableCollection<string>();
            Phrases = new ObservableCollection<Phrase>();
        }

        void OnAppsChanged(object s, NotifyCollectionChangedEventArgs e) { Raise(nameof(ScopeText)); Raise(nameof(FolderTip)); Raise(nameof(HasApps)); }
        void OnPhrasesChanged(object s, NotifyCollectionChangedEventArgs e)
        {
            if (e.NewItems != null) foreach (Phrase p in e.NewItems) p.Folder = this;
            Raise(nameof(CountText)); Raise(nameof(FolderTip));
        }

        protected override void OnChanged(string name)
        {
            if (name == nameof(ScopeText) || name == nameof(FolderTip)) return;
            Raise(nameof(ScopeText)); Raise(nameof(FolderTip)); Raise(nameof(ShowApps));
            if (name == nameof(Name)) foreach (var p in _phrases) p.Folder = this; // FolderName shown in "All phrases"
        }

        /// <summary>True when this folder's phrases may expand in the given process.</summary>
        public bool AppliesTo(string process)
        {
            if (_scope == AppScope.AllApps) return true;
            bool listed = _apps.Any(a => string.Equals(a, process, StringComparison.OrdinalIgnoreCase));
            return _scope == AppScope.OnlyIn ? listed : !listed;
        }

        [JsonIgnore] public string CountText => _phrases.Count.ToString();
        [JsonIgnore] public bool ShowApps => _scope != AppScope.AllApps;
        [JsonIgnore] public bool HasApps => _apps.Count > 0;

        [JsonIgnore]
        public string ScopeText
        {
            get
            {
                string list = string.Join(", ", _apps.Select(a => a + ".exe"));
                return _scope switch
                {
                    AppScope.OnlyIn => _apps.Count == 0 ? "Only in the apps you add below. None added yet, so these phrases expand nowhere."
                                                       : $"Only while one of these is the app you're typing in: {list}.",
                    AppScope.AllExcept => _apps.Count == 0 ? "In every app except the ones you add below. None added yet, so that's every app."
                                                          : $"In every app except {list}.",
                    _ => "In every app you type in.",
                };
            }
        }

        [JsonIgnore]
        public string FolderTip
        {
            get
            {
                int n = _phrases.Count;
                string s = $"{_name}: {n} phrase{(n == 1 ? "" : "s")}. {ScopeText}";
                if (!_enabled) s += "\nThis folder is off, so none of its phrases expand.";
                return s;
            }
        }

        public override string ToString() => _name;
    }

    public sealed class AppSettings
    {
        public ObservableCollection<PhraseFolder> Folders { get; set; } = new ObservableCollection<PhraseFolder>();
        public string Theme { get; set; } = "Dark";
        public bool Enabled { get; set; } = true;
        public TriggerMode Trigger { get; set; } = TriggerMode.AfterDelimiter;
        /// <summary>Only expand when the abbreviation starts a word (so "btw" inside "abtw" is left alone).</summary>
        public bool WordStart { get; set; } = true;
        /// <summary>btw → by the way, Btw → By the way, BTW → BY THE WAY.</summary>
        public bool AdaptCase { get; set; } = true;
        public InsertMethod Insert { get; set; } = InsertMethod.Auto;
        public bool SkipPasswordFields { get; set; } = true;
        /// <summary>Pressing Backspace straight after an expansion puts the abbreviation back.</summary>
        public bool UndoWithBackspace { get; set; } = true;
        public int HotkeyVk { get; set; } = 0x50;   // P
        public int HotkeyMods { get; set; } = 3;    // Ctrl+Alt
        public bool CloseToTray { get; set; } = true;
        public bool StartMinimized { get; set; }
        public bool SampleAdded { get; set; }

        // ---- game macros ----
        public ObservableCollection<MacroSet> MacroSets { get; set; } = new ObservableCollection<MacroSet>();
        public bool MacrosEnabled { get; set; } = true;
        public bool MacroSamplesAdded { get; set; }
        public long Expansions { get; set; }
        public long CharsSaved { get; set; }
    }
}
