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
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;

namespace ComboMaker
{
    public sealed class PickEntry
    {
        public string Name { get; set; }
        public string Process { get; set; }
        public string Path { get; set; }
        public string Title { get; set; }
        public ImageSource Icon { get; set; }
        public string ExeName => "  " + Process + ".exe";
        public override string ToString() => $"{Name} ({Process}.exe)"; // screen readers
        public string Tip => $"{Name} — {Process}.exe\n{(string.IsNullOrEmpty(Path) ? "(file location hidden — it may run as administrator)" : Path)}\nWindow: {Title}\nDouble-click to add it.";

        public static string FriendlyName(string path, string fallback)
        {
            try
            {
                if (!string.IsNullOrEmpty(path) && File.Exists(path))
                {
                    var v = FileVersionInfo.GetVersionInfo(path);
                    var d = !string.IsNullOrWhiteSpace(v.FileDescription) ? v.FileDescription.Trim() : v.ProductName?.Trim();
                    if (!string.IsNullOrWhiteSpace(d) && d.Length <= 48) return d;
                }
            }
            catch { }
            return fallback;
        }
    }

    public partial class AppPickerWindow : Window
    {
        List<PickEntry> _all = new List<PickEntry>();
        public PickEntry Result { get; private set; }

        public AppPickerWindow()
        {
            InitializeComponent();
            Loaded += (s, e) => { Load(); Search.Focus(); };
            KeyDown += (s, e) => { if (e.Key == Key.Escape) Close(); };
        }

        void Load()
        {
            int self = Environment.ProcessId;
            var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            var list = new List<PickEntry>();
            foreach (var p in System.Diagnostics.Process.GetProcesses())
            {
                try
                {
                    if (p.Id == self || p.MainWindowHandle == IntPtr.Zero || string.IsNullOrWhiteSpace(p.MainWindowTitle)) continue;
                    string name = p.ProcessName;
                    if (name.Equals("explorer", StringComparison.OrdinalIgnoreCase) ||
                        name.Equals("ApplicationFrameHost", StringComparison.OrdinalIgnoreCase) ||
                        name.Equals("TextInputHost", StringComparison.OrdinalIgnoreCase) || !seen.Add(name)) continue;
                    string path = Native.ProcessPath((uint)p.Id);
                    list.Add(new PickEntry
                    {
                        Process = name,
                        Path = path,
                        Title = p.MainWindowTitle,
                        Name = PickEntry.FriendlyName(path, name),
                        Icon = IconHelper.ForExe(path),
                    });
                }
                catch { }
                finally { p.Dispose(); }
            }
            _all = list.OrderBy(e => e.Name, StringComparer.CurrentCultureIgnoreCase).ToList();
            Filter();
        }

        void Filter()
        {
            string q = Search.Text.Trim();
            var items = string.IsNullOrEmpty(q) ? _all : _all.Where(e =>
                e.Name.Contains(q, StringComparison.OrdinalIgnoreCase) ||
                e.Process.Contains(q, StringComparison.OrdinalIgnoreCase) ||
                (e.Title ?? "").Contains(q, StringComparison.OrdinalIgnoreCase)).ToList();
            List.ItemsSource = items;
            Empty.Visibility = items.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
        }

        void Search_TextChanged(object s, TextChangedEventArgs e) => Filter();
        void Refresh_Click(object s, RoutedEventArgs e) => Load();
        void List_SelectionChanged(object s, SelectionChangedEventArgs e) => AddBtn.IsEnabled = List.SelectedItem != null;
        void List_DoubleClick(object s, MouseButtonEventArgs e) { if (List.SelectedItem != null) Add_Click(s, e); }
        void Cancel_Click(object s, RoutedEventArgs e) { DialogResult = false; }

        void Add_Click(object s, RoutedEventArgs e)
        {
            if (List.SelectedItem is PickEntry p) { Result = p; DialogResult = true; }
        }

        void Browse_Click(object s, RoutedEventArgs e)
        {
            var dlg = new Microsoft.Win32.OpenFileDialog { Filter = "Programs (*.exe)|*.exe", Title = "Choose the program" };
            if (dlg.ShowDialog(this) != true) return;
            string proc = System.IO.Path.GetFileNameWithoutExtension(dlg.FileName);
            Result = new PickEntry { Process = proc, Path = dlg.FileName, Name = PickEntry.FriendlyName(dlg.FileName, proc) };
            DialogResult = true;
        }
    }
}
