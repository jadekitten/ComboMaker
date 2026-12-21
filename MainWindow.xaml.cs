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
using System.ComponentModel;
using System.Diagnostics;
using System.Linq;
using System.Text.RegularExpressions;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Threading;

namespace ComboMaker
{
    public partial class MainWindow : Window
    {
        public static readonly RoutedCommand NewPhraseCmd = new RoutedCommand();
        public static readonly RoutedCommand FindCmd = new RoutedCommand();

        readonly MainViewModel _vm;
        readonly DispatcherTimer _timer;

        public MainWindow(MainViewModel vm)
        {
            InitializeComponent();
            DataContext = _vm = vm;
            Icon = new System.Windows.Media.Imaging.BitmapImage(new Uri("pack://application:,,,/ComboMaker;component/Assets/combomaker-badge-256.png"));

            CommandBindings.Add(new CommandBinding(NewPhraseCmd, (s, e) => NewPhrase()));
            CommandBindings.Add(new CommandBinding(FindCmd, (s, e) => { _vm.ShowSettings = _vm.ShowHelp = false; SearchBox.Focus(); SearchBox.SelectAll(); }));
            SearchBox.KeyDown += (s, e) => { if (e.Key == Key.Escape) { _vm.Search = ""; e.Handled = true; } };

            BuildFieldButtons();
            BuildDirPad();
            BuildSeqChips();
            _vm.PropertyChanged += (s, e) => { if (e.PropertyName == nameof(MainViewModel.SelectedSet)) BuildSeqChips(); };

            _timer = new DispatcherTimer(DispatcherPriority.Background) { Interval = TimeSpan.FromMilliseconds(250) };
            _timer.Tick += (s, e) => _vm.Tick();
            _timer.Start();

            StateChanged += (s, e) =>
            {
                // WindowChrome windows overhang the screen when maximized; pad them back in.
                Root.Margin = WindowState == WindowState.Maximized ? new Thickness(7) : new Thickness(0);
                MaxBtn.Content = WindowState == WindowState.Maximized ? "\uE923" : "\uE922";
            };
            SourceInitialized += (s, e) => ApplyDarkTitle();
            _vm.PropertyChanged += (s, e) => { if (e.PropertyName == nameof(MainViewModel.ThemeGlyph)) ApplyDarkTitle(); };
        }

        void ApplyDarkTitle()
        {
            int on = Theme.IsDark ? 1 : 0;
            var h = new WindowInteropHelper(this).Handle;
            if (h != IntPtr.Zero) Native.DwmSetWindowAttribute(h, 20, ref on, 4);
        }

        App App => (App)Application.Current;

        // ---------------- window chrome ----------------

        void Min_Click(object s, RoutedEventArgs e) => WindowState = WindowState.Minimized;
        void Max_Click(object s, RoutedEventArgs e) => WindowState = WindowState == WindowState.Maximized ? WindowState.Normal : WindowState.Maximized;
        void Close_Click(object s, RoutedEventArgs e) => Close();

        protected override void OnClosing(CancelEventArgs e)
        {
            if (!App.ExitRequested)
            {
                e.Cancel = true;
                CancelCapture();
                _vm.SaveNow();
                if (_vm.CloseToTray) Hide();
                else Dispatcher.BeginInvoke(new Action(App.ExitApp));
                return;
            }
            base.OnClosing(e);
        }

        protected override void OnPreviewKeyDown(KeyEventArgs e)
        {
            if (e.Key == Key.F1) { OpenHelp(null); e.Handled = true; return; }
            if (e.Key == Key.Escape && !_vm.ShowMain && !(e.OriginalSource is TextBox)) { Back_Click(null, null); e.Handled = true; return; }
            base.OnPreviewKeyDown(e);
        }

        void Theme_Click(object s, RoutedEventArgs e) => _vm.Theme = Theme.IsDark ? "Light" : "Dark";
        void Settings_Click(object s, RoutedEventArgs e) { CancelCapture(); _vm.ShowSettings = !_vm.ShowSettings; }
        void Back_Click(object s, RoutedEventArgs e) { CancelCapture(); _vm.ShowSettings = false; _vm.ShowHelp = false; }
        void Help_Click(object s, RoutedEventArgs e) => OpenHelp(null);
        void Donate_Click(object s, RoutedEventArgs e) => Links.Open(Links.Donate);
        void Website_Click(object s, RoutedEventArgs e) => Links.Open(Links.Website);
        void RestartAdmin_Click(object s, RoutedEventArgs e) { _vm.SaveNow(); App.RestartElevated(); }
        void OpenFolder_Click(object s, RoutedEventArgs e)
        {
            System.IO.Directory.CreateDirectory(SettingsStore.Folder);
            Process.Start(new ProcessStartInfo("explorer.exe", "\"" + SettingsStore.Folder + "\"") { UseShellExecute = true });
        }

        // ---------------- folders ----------------

        void AllPhrases_Click(object s, RoutedEventArgs e) { _vm.ShowSettings = _vm.ShowHelp = false; _vm.SelectedFolder = null; }

        void AddFolder_Click(object s, RoutedEventArgs e)
        {
            _vm.ShowSettings = _vm.ShowHelp = false;
            _vm.AddFolder();
            FolderSettingsToggle.IsChecked = true;
        }

        void DeleteFolder_Click(object s, RoutedEventArgs e)
        {
            var f = _vm.SelectedFolder;
            if (f == null) return;
            if (f.Phrases.Count > 0 && MessageBox.Show(this, $"Delete the folder “{f.Name}” and its {f.Phrases.Count} phrase(s)?\n\nTip: switching the folder off keeps the phrases but stops them expanding.",
                    "ComboMaker", MessageBoxButton.YesNo, MessageBoxImage.Question, MessageBoxResult.No) != MessageBoxResult.Yes) return;
            _vm.DeleteFolder(f);
            FolderSettingsToggle.IsChecked = false;
        }

        void AddApp_Click(object s, RoutedEventArgs e)
        {
            var f = _vm.SelectedFolder;
            if (f == null) return;
            var picker = new AppPickerWindow { Owner = this };
            if (picker.ShowDialog() != true || picker.Result == null) return;
            if (!f.Apps.Any(a => string.Equals(a, picker.Result.Process, StringComparison.OrdinalIgnoreCase))) f.Apps.Add(picker.Result.Process);
        }

        void RemoveApp_Click(object s, RoutedEventArgs e)
        {
            if ((s as FrameworkElement)?.Tag is string app) _vm.SelectedFolder?.Apps.Remove(app);
        }

        // ---------------- phrases ----------------

        void NewPhrase_Click(object s, RoutedEventArgs e) => NewPhrase();

        public void NewPhrase()
        {
            _vm.ShowSettings = _vm.ShowHelp = false;
            var p = _vm.AddPhrase();
            PhraseList.ScrollIntoView(p);
            Dispatcher.BeginInvoke(new Action(() => { AbbrBox.Focus(); Keyboard.Focus(AbbrBox); }), DispatcherPriority.Input);
        }

        void DeletePhrase_Click(object s, RoutedEventArgs e)
        {
            var p = _vm.SelectedPhrase;
            if (p == null) return;
            if ((p.Abbreviation.Length > 0 || p.Text.Length > 0) &&
                MessageBox.Show(this, $"Delete the phrase “{p.AbbrDisplay}”?", "ComboMaker", MessageBoxButton.YesNo, MessageBoxImage.Question, MessageBoxResult.No) != MessageBoxResult.Yes) return;
            _vm.DeletePhrase(p);
        }

        void Duplicate_Click(object s, RoutedEventArgs e)
        {
            var p = _vm.SelectedPhrase;
            if (p?.Folder == null) return;
            var c = p.Clone();
            c.Abbreviation = p.Abbreviation + "2";
            p.Folder.Phrases.Insert(p.Folder.Phrases.IndexOf(p) + 1, c);
            _vm.RefreshVisible();
            _vm.SelectedPhrase = c;
            AbbrBox.Focus(); AbbrBox.SelectAll();
        }

        void MoveMenu_Click(object s, RoutedEventArgs e)
        {
            var p = _vm.SelectedPhrase;
            if (p == null) return;
            var menu = new ContextMenu { PlacementTarget = (UIElement)s, Placement = System.Windows.Controls.Primitives.PlacementMode.Bottom };
            foreach (var f in _vm.Settings.Folders)
            {
                var mi = new MenuItem { Header = (f == p.Folder ? "✓  " : "     ") + f.Name, IsEnabled = f != p.Folder };
                var target = f;
                mi.Click += (o, a) => _vm.MovePhrase(p, target);
                menu.Items.Add(mi);
            }
            menu.Items.Add(new Separator());
            var nf = new MenuItem { Header = "     New folder…" };
            nf.Click += (o, a) => { var f = new PhraseFolder { Name = "New folder" }; _vm.Settings.Folders.Add(f); _vm.MovePhrase(p, f); };
            menu.Items.Add(nf);
            menu.IsOpen = true;
        }

        void BrowseTarget_Click(object s, RoutedEventArgs e)
        {
            var p = _vm.SelectedPhrase;
            if (p == null) return;
            var dlg = new Microsoft.Win32.OpenFileDialog { Title = "Choose a file or program to open", Filter = "All files (*.*)|*.*|Programs (*.exe)|*.exe" };
            if (dlg.ShowDialog(this) == true) p.Text = dlg.FileName;
        }

        void BuildFieldButtons()
        {
            foreach (var (token, name, tip) in Fields.Buttons)
            {
                var b = new Button { Content = name, ToolTip = tip, Margin = new Thickness(0, 0, 6, 6), Padding = new Thickness(11, 6, 11, 6) };
                b.SetResourceReference(StyleProperty, "BtnBase");
                System.Windows.Automation.AutomationProperties.SetName(b, "Add field: " + name);
                b.Click += (s, e) => InsertField(token);
                FieldButtons.Items.Add(b);
            }
        }

        void InsertField(string token)
        {
            if (_vm.SelectedPhrase == null) return;
            int at = TextBox1.SelectionStart;
            TextBox1.SelectedText = token;
            TextBox1.Focus();
            if (token.StartsWith("{fill:"))
                TextBox1.Select(at + 6, token.Length - 7); // select "Name" so it can be typed over
            else
                TextBox1.Select(at + token.Length, 0);
        }

        // ---------------- pause shortcut ----------------

        void CaptureHotkey_Click(object s, RoutedEventArgs e)
        {
            HotkeyError.Visibility = Visibility.Collapsed;
            _vm.CapturingHotkey = true;
            _vm.Engine.BeginCapture((vk, mods) => Dispatcher.InvokeAsync(() =>
            {
                if (!_vm.CapturingHotkey) return;
                string err = _vm.SetHotkey(vk, mods);
                HotkeyError.Text = err ?? "";
                HotkeyError.Visibility = err == null ? Visibility.Collapsed : Visibility.Visible;
            }));
        }

        void ClearHotkey_RightClick(object s, MouseButtonEventArgs e)
        {
            CancelCapture();
            _vm.ClearHotkey();
            e.Handled = true;
        }

        void CancelCapture()
        {
            if (_vm.CapturingHotkey) { _vm.CapturingHotkey = false; _vm.Engine.BeginCapture(null); }
        }

        // ---------------- game macros ----------------

        /// <summary>
        /// Segment buttons in the game card: Tag "Property=Value" sets that property on the game. They're one-way toggle
        /// buttons rather than radio buttons, because radio grouping can write stale values back while bindings attach.
        /// </summary>
        void Seg_Click(object s, RoutedEventArgs e)
        {
            var b = (System.Windows.Controls.Primitives.ToggleButton)s;
            var parts = ((string)b.Tag).Split('=');
            var target = b.DataContext;
            var prop = target?.GetType().GetProperty(parts[0]);
            if (prop != null)
            {
                object v = prop.PropertyType.IsEnum ? Enum.Parse(prop.PropertyType, parts[1]) : Convert.ChangeType(parts[1], prop.PropertyType);
                prop.SetValue(target, v);
            }
            b.GetBindingExpression(System.Windows.Controls.Primitives.ToggleButton.IsCheckedProperty)?.UpdateTarget(); // clicking the chosen one keeps it chosen
        }

        void AddSet_Click(object s, RoutedEventArgs e)
        {
            var menu = new ContextMenu { PlacementTarget = (UIElement)s, Placement = System.Windows.Controls.Primitives.PlacementMode.Top };
            void Add(string header, Func<MacroSet> make)
            {
                var mi = new MenuItem { Header = header };
                mi.Click += (o, a) => { _vm.MacroMode = true; var set = make(); set.Enabled = true; _vm.AddSet(set); SetSettingsToggle.IsChecked = true; };
                menu.Items.Add(mi);
            }
            Add("Street Fighter II (examples)", MacroPresets.StreetFighter2);
            Add("Mortal Kombat II (examples)", MacroPresets.MortalKombat2);
            menu.Items.Add(new Separator());
            Add("Empty game (six buttons)", MacroPresets.Blank);
            menu.IsOpen = true;
        }

        void DeleteSet_Click(object s, RoutedEventArgs e)
        {
            var set = _vm.SelectedSet;
            if (set == null) return;
            if (set.Macros.Count > 0 && MessageBox.Show(this, $"Delete “{set.Name}” and its {set.Macros.Count} move(s)?\n\nTip: switching it off keeps the moves but stops the keys working.",
                    "ComboMaker", MessageBoxButton.YesNo, MessageBoxImage.Question, MessageBoxResult.No) != MessageBoxResult.Yes) return;
            _vm.DeleteSet(set);
        }

        void AddSetApp_Click(object s, RoutedEventArgs e)
        {
            var set = _vm.SelectedSet;
            if (set == null) return;
            var picker = new AppPickerWindow { Owner = this };
            if (picker.ShowDialog() != true || picker.Result == null) return;
            if (!set.Apps.Any(a => string.Equals(a, picker.Result.Process, StringComparison.OrdinalIgnoreCase))) set.Apps.Add(picker.Result.Process);
        }

        void RemoveSetApp_Click(object s, RoutedEventArgs e)
        {
            if ((s as FrameworkElement)?.Tag is string app) _vm.SelectedSet?.Apps.Remove(app);
        }

        void NewMacro_Click(object s, RoutedEventArgs e)
        {
            var m = _vm.AddMacro();
            MacroList.ScrollIntoView(m);
            Dispatcher.BeginInvoke(new Action(() => { MacroNameBox.Focus(); MacroNameBox.SelectAll(); }), DispatcherPriority.Input);
        }

        void DeleteMacro_Click(object s, RoutedEventArgs e)
        {
            var m = _vm.SelectedMacro;
            if (m == null) return;
            if (MessageBox.Show(this, $"Delete the move “{m.Name}”?", "ComboMaker", MessageBoxButton.YesNo, MessageBoxImage.Question, MessageBoxResult.No) != MessageBoxResult.Yes) return;
            _vm.DeleteMacro(m);
        }

        void DuplicateMacro_Click(object s, RoutedEventArgs e)
        {
            var m = _vm.SelectedMacro;
            if (m?.Set_ == null) return;
            var c = m.Clone();
            m.Set_.Macros.Insert(m.Set_.Macros.IndexOf(m) + 1, c);
            _vm.SelectedMacro = c;
            MacroNameBox.Focus(); MacroNameBox.SelectAll();
        }

        /// <summary>Waits for the next key press (seen by the keyboard hook, so even keys like F12 or Num 5 work). Esc cancels.</summary>
        void CaptureKey(Button b, Action<int, int> done)
        {
            CancelCapture();
            object old = b.Content;
            b.Content = new TextBlock { Text = "Press a key… (Esc cancels)", Foreground = (System.Windows.Media.Brush)FindResource("AccentText") };
            _vm.CapturingHotkey = true;
            _vm.Engine.BeginCapture((vk, mods) => Dispatcher.InvokeAsync(() =>
            {
                b.Content = old;
                if (!_vm.CapturingHotkey) return;
                _vm.CapturingHotkey = false;
                if (vk != 0) done(vk, mods);
            }));
        }

        void CaptureMacroKey_Click(object s, RoutedEventArgs e)
        {
            var m = _vm.SelectedMacro;
            if (m != null) CaptureKey((Button)s, (vk, mods) => _vm.SetMacroTrigger(m, vk, mods));
        }

        void CaptureFacingKey_Click(object s, RoutedEventArgs e)
        {
            var set = _vm.SelectedSet;
            if (set != null) CaptureKey((Button)s, (vk, mods) => _vm.SetFacingKey(set, vk, mods));
        }

        void ClearFacingKey_RightClick(object s, MouseButtonEventArgs e)
        {
            CancelCapture();
            if (_vm.SelectedSet != null) { _vm.SelectedSet.FacingVk = 0; _vm.SelectedSet.FacingMods = 0; }
            e.Handled = true;
        }

        void CaptureDirKey_Click(object s, RoutedEventArgs e)
        {
            var set = _vm.SelectedSet;
            if (set == null) return;
            string which = (string)((Button)s).Tag;
            CaptureKey((Button)s, (vk, mods) =>
            {
                switch (which) { case "Up": set.KeyUp = vk; break; case "Down": set.KeyDown = vk; break; case "Left": set.KeyLeft = vk; break; default: set.KeyRight = vk; break; }
            });
        }

        void CaptureButtonKey_Click(object s, RoutedEventArgs e)
        {
            if ((s as FrameworkElement)?.DataContext is ButtonMap bm) CaptureKey((Button)s, (vk, mods) => bm.Key = vk);
        }

        void PickPad_Click(object s, RoutedEventArgs e)
        {
            if (!((s as FrameworkElement)?.DataContext is ButtonMap bm)) return;
            var menu = new ContextMenu { PlacementTarget = (UIElement)s, Placement = System.Windows.Controls.Primitives.PlacementMode.Bottom };
            foreach (var name in MacroPlayer.PadNames)
            {
                var mi = new MenuItem { Header = (name == bm.Pad ? "✓  " : "     ") + name };
                string n = name;
                mi.Click += (o, a) => bm.Pad = n;
                menu.Items.Add(mi);
            }
            menu.IsOpen = true;
        }

        void AddButton_Click(object s, RoutedEventArgs e)
        {
            var set = _vm.SelectedSet;
            if (set == null) return;
            string name = "B" + (set.Buttons.Count + 1);
            set.Buttons.Add(new ButtonMap { Name = name, Label = "New button", Pad = "LB" });
            BuildSeqChips();
        }

        void RemoveButton_Click(object s, RoutedEventArgs e)
        {
            if ((s as FrameworkElement)?.DataContext is ButtonMap bm) { _vm.SelectedSet?.Buttons.Remove(bm); BuildSeqChips(); }
        }

        static readonly (string token, string glyph, string tip)[] DirKeys =
        {
            ("7", "↖", "Up-back (7)"), ("8", "↑", "Up (8)"), ("9", "↗", "Up-forward (9)"),
            ("4", "←", "Back (4): away from your opponent"), ("5", "·", "Neutral (5): let go of the stick"), ("6", "→", "Forward (6): towards your opponent"),
            ("1", "↙", "Down-back (1)"), ("2", "↓", "Down (2)"), ("3", "↘", "Down-forward (3)"),
        };

        void BuildDirPad()
        {
            foreach (var (token, glyph, tip) in DirKeys)
            {
                var b = new Button { Content = glyph, ToolTip = tip, Margin = new Thickness(2), FontSize = 16, Padding = new Thickness(0) };
                b.SetResourceReference(StyleProperty, "BtnBase");
                System.Windows.Automation.AutomationProperties.SetName(b, "Add direction " + tip);
                b.Click += (s, e) => SeqAppend(token);
                DirPad.Children.Add(b);
            }
        }

        /// <summary>One chip per game button, rebuilt when the game or its buttons change.</summary>
        void BuildSeqChips()
        {
            ButtonChips.Children.Clear();
            var set = _vm.SelectedSet;
            if (set == null) return;
            foreach (var bm in set.Buttons)
            {
                var b = new Button { Content = bm.Name, ToolTip = $"Add {bm.Label}", Margin = new Thickness(0, 0, 6, 6), Padding = new Thickness(11, 6, 11, 6), FontWeight = FontWeights.SemiBold };
                b.SetResourceReference(StyleProperty, "BtnBase");
                System.Windows.Automation.AutomationProperties.SetName(b, "Add button " + bm.Label);
                string n = bm.Name;
                b.Click += (s, e) => SeqAppend(n);
                ButtonChips.Children.Add(b);
            }
        }

        /// <summary>Adds a direction or button as a new step, or joins it to the last step right after "+".</summary>
        void SeqAppend(string token)
        {
            var m = _vm.SelectedMacro;
            if (m == null) return;
            string seq = m.Sequence.TrimEnd();
            m.Sequence = seq.Length == 0 || seq.EndsWith("+") ? seq + token : seq + " " + token;
            SeqBox.Focus(); SeqBox.CaretIndex = SeqBox.Text.Length;
        }

        void SeqInsert_Click(object s, RoutedEventArgs e)
        {
            var m = _vm.SelectedMacro;
            if (m == null) return;
            string tag = (string)((Button)s).Tag;
            if (tag == "clear") m.Sequence = "";
            else if (tag.StartsWith(" ")) m.Sequence = (m.Sequence.TrimEnd() + tag).Trim();
            else if (m.Sequence.Trim().Length > 0) m.Sequence = m.Sequence.TrimEnd() + tag;
            SeqBox.Focus(); SeqBox.CaretIndex = SeqBox.Text.Length;
        }

        bool _testing;
        async void TestMacro_Click(object s, RoutedEventArgs e)
        {
            if (_testing || _vm.SelectedMacro == null) return;

            _testing = true;
            TestBtn.IsEnabled = false;
            try
            {
                await _vm.TestMacro(n => TestText.Text = n > 0 ? $"Click into your game… {n}" : "Playing…");
                await System.Threading.Tasks.Task.Delay(600);
            }
            finally
            {
                TestText.Text = "Test in 3 seconds";
                TestBtn.IsEnabled = true;
                _testing = false;
            }
        }

        async void InstallViGEm_Click(object s, RoutedEventArgs e)
        {
            if (MessageBox.Show(this,
                    "Game macros can press buttons on a virtual Xbox 360 controller. That needs ViGEmBus, a free, open-source driver by Nefarius Software Solutions.\n\n" +
                    "ComboMaker will download and install it with Windows Package Manager (winget). Windows will ask for administrator permission.\n\nInstall ViGEmBus now?",
                    "ComboMaker", MessageBoxButton.YesNo, MessageBoxImage.Question, MessageBoxResult.Yes) != MessageBoxResult.Yes) return;
            var b = (Button)s;
            b.IsEnabled = false; b.Content = "Installing…";
            var (ok, msg) = await _vm.InstallViGEm();
            b.IsEnabled = true; b.Content = "Install ViGEmBus…";
            MessageBox.Show(this, msg, "ComboMaker", MessageBoxButton.OK, ok ? MessageBoxImage.Information : MessageBoxImage.Warning);
        }

        // ---------------- import / export ----------------

        void AddTypos_Click(object s, RoutedEventArgs e) => _vm.AddTypos();

        void Import_Click(object s, RoutedEventArgs e)
        {
            var dlg = new Microsoft.Win32.OpenFileDialog
            {
                Title = "Import phrases",
                Filter = "Phrases (*.json;*.bvy;*.xml;*.csv;*.txt)|*.json;*.bvy;*.xml;*.csv;*.txt|aBreevy8 / Breevy (*.bvy;*.xml)|*.bvy;*.xml|All files (*.*)|*.*",
            };
            if (dlg.ShowDialog(this) == true) ImportFile(dlg.FileName);
        }

        void ImportFile(string path)
        {
            try
            {
                int before = _vm.Settings.Folders.Count;
                var (folders, phrases) = ImportExport.Import(path, _vm.Settings);
                string msg = phrases == 0 ? "No phrases were found in that file." : $"Imported {phrases} phrase(s) into {folders} folder(s).";
                if (phrases > 0 && ImportExport.LastNote != null) msg += "\n\n" + ImportExport.LastNote;
                MessageBox.Show(this, msg, "ComboMaker", MessageBoxButton.OK, phrases == 0 ? MessageBoxImage.Warning : MessageBoxImage.Information);
                if (phrases > 0) { _vm.MacroMode = false; _vm.ShowSettings = false; _vm.SelectedFolder = _vm.Settings.Folders[before]; }
            }
            catch (Exception ex)
            {
                MessageBox.Show(this, "That file couldn't be imported:\n" + ex.Message, "ComboMaker", MessageBoxButton.OK, MessageBoxImage.Warning);
            }
        }

        /// <summary>Imports straight from aBreevy8's or Breevy's own file on this PC (read only), or asks for a .bvy file.</summary>
        void ImportBreevy_Click(object s, RoutedEventArgs e)
        {
            var found = Breevy.FindLocal();
            if (found.Count == 0)
            {
                MessageBox.Show(this, "aBreevy8 and Breevy's abbreviation files weren't found on this PC.\n\nIf you have a .bvy file (an export or a backup), choose it next.",
                                "ComboMaker", MessageBoxButton.OK, MessageBoxImage.Information);
                var dlg = new Microsoft.Win32.OpenFileDialog { Title = "Choose a Breevy or aBreevy8 file", Filter = "aBreevy8 / Breevy (*.bvy;*.xml)|*.bvy;*.xml|All files (*.*)|*.*" };
                if (dlg.ShowDialog(this) == true) ImportFile(dlg.FileName);
                return;
            }
            if (found.Count == 1)
            {
                if (MessageBox.Show(this, $"Import your {found[0].app} abbreviations?\n\n{found[0].path}\n\nThey're added as new folders; {found[0].app} itself isn't changed.",
                        "ComboMaker", MessageBoxButton.YesNo, MessageBoxImage.Question, MessageBoxResult.Yes) == MessageBoxResult.Yes) ImportFile(found[0].path);
                return;
            }
            var menu = new ContextMenu { PlacementTarget = (UIElement)s, Placement = System.Windows.Controls.Primitives.PlacementMode.Bottom };
            foreach (var (app, path) in found)
            {
                var mi = new MenuItem { Header = $"Import from {app}", ToolTip = path };
                string p = path;
                mi.Click += (o, a) => ImportFile(p);
                menu.Items.Add(mi);
            }
            var both = new MenuItem { Header = "Import from both" };
            both.Click += (o, a) => { foreach (var (_, path) in found) ImportFile(path); };
            menu.Items.Add(both);
            menu.IsOpen = true;
        }

        void ExportJson_Click(object s, RoutedEventArgs e) => Export(json: true);
        void ExportCsv_Click(object s, RoutedEventArgs e) => Export(json: false);

        void Export(bool json)
        {
            var dlg = new Microsoft.Win32.SaveFileDialog
            {
                Title = json ? "Back up phrases" : "Export phrases as CSV",
                FileName = "ComboMaker phrases " + DateTime.Now.ToString("yyyy-MM-dd") + (json ? ".json" : ".csv"),
                Filter = json ? "ComboMaker backup (*.json)|*.json" : "CSV spreadsheet (*.csv)|*.csv",
            };
            if (dlg.ShowDialog(this) != true) return;
            try
            {
                if (json) ImportExport.ExportJson(dlg.FileName, _vm.Settings); else ImportExport.ExportCsv(dlg.FileName, _vm.Settings);
                MessageBox.Show(this, "Saved to " + dlg.FileName, "ComboMaker", MessageBoxButton.OK, MessageBoxImage.Information);
            }
            catch (Exception ex)
            {
                MessageBox.Show(this, "Couldn't save the file:\n" + ex.Message, "ComboMaker", MessageBoxButton.OK, MessageBoxImage.Warning);
            }
        }

        // ---------------- help ----------------

        bool _helpReady;

        /// <summary>Opens the Help page, optionally at a topic id from <see cref="HelpContent"/>.</summary>
        public void OpenHelp(string topicId)
        {
            CancelCapture();
            if (!_helpReady)
            {
                _helpReady = true;
                var v = typeof(MainWindow).Assembly.GetName().Version;
                HelpVersion.Text = $"ComboMaker {v.Major}.{v.Minor}.{v.Build}, an Able-Ware product by Sara Drew (jadekitten) · Free software under the GPL-3.0, with no warranty (see About & license) · Hover over anything in ComboMaker for a tooltip that explains it. Press F1 to come back here.";
                HelpTopics.ItemsSource = HelpContent.Topics;
            }
            _vm.ShowHelp = true;
            var t = HelpContent.Topics.FirstOrDefault(x => x.Id == topicId);
            if (t != null) { HelpSearch.Text = ""; HelpTopics.SelectedItem = t; }
            else if (HelpTopics.SelectedItem == null) HelpTopics.SelectedIndex = 0;
        }

        void HelpSearch_TextChanged(object s, TextChangedEventArgs e)
        {
            string q = HelpSearch.Text.Trim();
            var keep = HelpTopics.SelectedItem as HelpTopic;
            var list = q.Length == 0 ? HelpContent.Topics : HelpContent.Topics.Where(t =>
                t.Title.Contains(q, StringComparison.OrdinalIgnoreCase) || t.Body.Contains(q, StringComparison.OrdinalIgnoreCase)).ToList();
            HelpTopics.ItemsSource = list;
            HelpNoMatch.Visibility = list.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
            HelpTopics.SelectedItem = keep != null && list.Contains(keep) ? keep : list.FirstOrDefault();
            if (list.Count == 0) HelpBody.Children.Clear();
        }

        void HelpTopics_SelectionChanged(object s, SelectionChangedEventArgs e)
        {
            if (HelpTopics.SelectedItem is HelpTopic t) { RenderHelp(t); HelpScroll.ScrollToTop(); }
        }

        void RenderHelp(HelpTopic t)
        {
            HelpBody.Children.Clear();
            HelpBody.Children.Add(Text(t.Title, 21, FontWeights.SemiBold, new Thickness(0, 0, 0, 12)));
            foreach (var raw in t.Body.Split('\n'))
            {
                string l = raw.Trim();
                if (l.Length == 0) continue;
                if (l.StartsWith("## ")) HelpBody.Children.Add(Text(l.Substring(3), 15.5, FontWeights.SemiBold, new Thickness(0, 16, 0, 6)));
                else if (l.StartsWith("- ")) HelpBody.Children.Add(ListRow("•", l.Substring(2), false));
                else if (Regex.Match(l, @"^(\d+)\.\s+(.*)$") is var m && m.Success) HelpBody.Children.Add(ListRow(m.Groups[1].Value, m.Groups[2].Value, true));
                else if (l.StartsWith("$ ")) HelpBody.Children.Add(CodeBox(l.Substring(2)));
                else if (l.StartsWith("! ")) HelpBody.Children.Add(TipBox(l.Substring(2)));
                else if (l == "@license") HelpBody.Children.Add(LicenseBox());
                else if (l == "@donate") HelpBody.Children.Add(LinkButton("☕  Support ComboMaker on Ko-fi", "Opens ko-fi.com/saradrew847 in your web browser. Completely optional.", Links.Donate));
                else if (l == "@brand") HelpBody.Children.Add(BrandLogo());
                else if (l == "@website") HelpBody.Children.Add(LinkButton("Visit able-ware.com", "Opens the Able-Ware website in your web browser.", Links.Website));
                else if (l == "@email") HelpBody.Children.Add(EmailButton());
                else { var p = Rich(l); p.Margin = new Thickness(0, 0, 0, 10); HelpBody.Children.Add(p); }
            }
        }

        static TextBlock Text(string s, double size, FontWeight w, Thickness margin)
        {
            var tb = new TextBlock { Text = s, FontSize = size, FontWeight = w, Margin = margin, TextWrapping = TextWrapping.Wrap };
            tb.SetResourceReference(TextBlock.ForegroundProperty, "Text");
            return tb;
        }

        /// <summary>Paragraph text with **bold** and `code` spans.</summary>
        static TextBlock Rich(string s)
        {
            var tb = new TextBlock { TextWrapping = TextWrapping.Wrap, FontSize = 13.5, LineHeight = 21 };
            tb.SetResourceReference(TextBlock.ForegroundProperty, "Text");
            foreach (var part in Regex.Split(s, @"(\*\*.+?\*\*|`.+?`)"))
            {
                if (part.Length == 0) continue;
                if (part.StartsWith("**") && part.EndsWith("**") && part.Length > 4)
                    tb.Inlines.Add(new Run(part.Substring(2, part.Length - 4)) { FontWeight = FontWeights.SemiBold });
                else if (part.StartsWith("`") && part.EndsWith("`") && part.Length > 2)
                {
                    var r = new Run(part.Substring(1, part.Length - 2)) { FontFamily = new FontFamily("Cascadia Mono, Consolas") };
                    r.SetResourceReference(TextElement.BackgroundProperty, "Surface3");
                    tb.Inlines.Add(r);
                }
                else tb.Inlines.Add(new Run(part));
            }
            return tb;
        }

        static FrameworkElement ListRow(string marker, string text, bool numbered)
        {
            var g = new Grid { Margin = new Thickness(4, 0, 0, 7) };
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(numbered ? 30 : 18) });
            g.ColumnDefinitions.Add(new ColumnDefinition());
            FrameworkElement mk;
            if (numbered)
            {
                var b = new Border { Width = 20, Height = 20, CornerRadius = new CornerRadius(10), VerticalAlignment = VerticalAlignment.Top, Margin = new Thickness(0, 1, 0, 0) };
                b.SetResourceReference(Border.BackgroundProperty, "AccentSoft");
                var n = new TextBlock { Text = marker, FontSize = 11, FontWeight = FontWeights.Bold, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center };
                n.SetResourceReference(TextBlock.ForegroundProperty, "AccentText");
                b.Child = n; mk = b;
            }
            else
            {
                var d = new TextBlock { Text = marker, FontSize = 14, FontWeight = FontWeights.Bold };
                d.SetResourceReference(TextBlock.ForegroundProperty, "AccentText");
                mk = d;
            }
            var body = Rich(text);
            Grid.SetColumn(body, 1);
            g.Children.Add(mk); g.Children.Add(body);
            return g;
        }

        static FrameworkElement CodeBox(string code)
        {
            var border = new Border { CornerRadius = new CornerRadius(8), Padding = new Thickness(12, 4, 4, 4), Margin = new Thickness(0, 2, 0, 10) };
            border.SetResourceReference(Border.BackgroundProperty, "Surface2");
            var g = new Grid();
            g.ColumnDefinitions.Add(new ColumnDefinition());
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            var tb = new TextBox
            {
                Text = code, IsReadOnly = true, BorderThickness = new Thickness(0), Background = Brushes.Transparent, Padding = new Thickness(0, 6, 0, 6),
                FontFamily = new FontFamily("Cascadia Mono, Consolas"), FontSize = 12.5, TextWrapping = TextWrapping.Wrap, VerticalAlignment = VerticalAlignment.Center,
            };
            var copy = new Button { Content = "\uE8C8", ToolTip = "Copy to clipboard", Margin = new Thickness(6, 0, 0, 0) };
            copy.SetResourceReference(StyleProperty, "IconButton");
            System.Windows.Automation.AutomationProperties.SetName(copy, "Copy");
            copy.Click += (s, e) => { try { Clipboard.SetText(code); copy.Content = "\uE73E"; copy.ToolTip = "Copied"; } catch { } };
            Grid.SetColumn(copy, 1);
            g.Children.Add(tb); g.Children.Add(copy);
            border.Child = g;
            return border;
        }

        /// <summary>The Able-Ware logo, in the variant that suits the current theme.</summary>
        static FrameworkElement BrandLogo()
        {
            string file = Theme.IsDark ? "able-ware-logo-dark-128.png" : "able-ware-logo-128.png";
            var img = new Image
            {
                Source = new System.Windows.Media.Imaging.BitmapImage(new Uri("pack://application:,,,/Assets/" + file)),
                Height = 64, HorizontalAlignment = HorizontalAlignment.Left, Margin = new Thickness(0, 2, 0, 12),
                ToolTip = "Able-Ware: accessible software by Sara Drew",
            };
            RenderOptions.SetBitmapScalingMode(img, BitmapScalingMode.HighQuality);
            System.Windows.Automation.AutomationProperties.SetName(img, "Able-Ware logo");
            return img;
        }

        static FrameworkElement EmailButton()
        {
            var v = typeof(MainWindow).Assembly.GetName().Version;
            return LinkButton("Email " + Links.SupportEmail, "Starts a new email to Able-Ware support in your email app.",
                              $"mailto:{Links.SupportEmail}?subject=ComboMaker%20{v.Major}.{v.Minor}.{v.Build}");
        }

        static FrameworkElement LinkButton(string text, string tip, string url)
        {
            var btn = new Button { Content = text, HorizontalAlignment = HorizontalAlignment.Left, Margin = new Thickness(0, 2, 0, 10),
                                   Padding = new Thickness(14, 8, 14, 8), ToolTip = tip };
            btn.SetResourceReference(StyleProperty, "BtnBase");
            btn.Click += (s, e) => Links.Open(url);
            return btn;
        }

        /// <summary>The full GPL text (embedded from LICENSE), revealed on demand.</summary>
        static FrameworkElement LicenseBox()
        {
            string text;
            using (var s = typeof(MainWindow).Assembly.GetManifestResourceStream("ComboMaker.LICENSE"))
            using (var r = new System.IO.StreamReader(s)) text = r.ReadToEnd();
            var panel = new StackPanel { Margin = new Thickness(0, 4, 0, 10) };
            var btn = new Button { Content = "Show the full GNU General Public License v3", HorizontalAlignment = HorizontalAlignment.Left,
                                   ToolTip = "Show or hide the complete license text included with ComboMaker" };
            btn.SetResourceReference(StyleProperty, "BtnBase");
            var box = new TextBox
            {
                Text = text, IsReadOnly = true, TextWrapping = TextWrapping.NoWrap, MaxHeight = 420, Margin = new Thickness(0, 10, 0, 0),
                FontFamily = new FontFamily("Cascadia Mono, Consolas"), FontSize = 11.5, Visibility = Visibility.Collapsed,
                VerticalScrollBarVisibility = ScrollBarVisibility.Auto, HorizontalScrollBarVisibility = ScrollBarVisibility.Auto,
            };
            btn.Click += (s, e) =>
            {
                bool show = box.Visibility != Visibility.Visible;
                box.Visibility = show ? Visibility.Visible : Visibility.Collapsed;
                btn.Content = show ? "Hide the license text" : "Show the full GNU General Public License v3";
            };
            panel.Children.Add(btn); panel.Children.Add(box);
            return panel;
        }

        static FrameworkElement TipBox(string text)
        {
            var border = new Border { CornerRadius = new CornerRadius(10), Padding = new Thickness(14, 10, 14, 10), Margin = new Thickness(0, 4, 0, 12), BorderThickness = new Thickness(1) };
            border.SetResourceReference(Border.BackgroundProperty, "AccentSoft");
            border.SetResourceReference(Border.BorderBrushProperty, "Accent");
            var g = new Grid();
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(26) });
            g.ColumnDefinitions.Add(new ColumnDefinition());
            var icon = new TextBlock { Text = "\uE946", FontSize = 14, Margin = new Thickness(0, 2, 0, 0) };
            icon.SetResourceReference(TextBlock.FontFamilyProperty, "Icons");
            icon.SetResourceReference(TextBlock.ForegroundProperty, "AccentText");
            var body = Rich(text);
            Grid.SetColumn(body, 1);
            g.Children.Add(icon); g.Children.Add(body);
            border.Child = g;
            return border;
        }
    }
}
