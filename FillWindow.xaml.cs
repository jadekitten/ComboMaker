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
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Interop;

namespace ComboMaker
{
    /// <summary>Asks for the {fill:…} fields of a phrase.</summary>
    public partial class FillWindow : Window
    {
        readonly List<(FillField field, TextBox box)> _boxes = new List<(FillField, TextBox)>();
        public Dictionary<string, string> Result { get; private set; }

        public FillWindow(List<FillField> fields, string app)
        {
            InitializeComponent();
            if (!string.IsNullOrEmpty(app)) Sub.Text = $"ComboMaker will type the result back into {app}. Enter to finish, Esc to cancel.";
            foreach (var f in fields)
            {
                var label = new TextBlock { Text = f.Label, FontWeight = FontWeights.SemiBold, Margin = new Thickness(0, 0, 0, 5) };
                var box = new TextBox { Text = f.Default, Margin = new Thickness(0, 0, 0, 12) };
                AutomationProperties.SetName(box, f.Label);
                FieldsPanel.Children.Add(label);
                FieldsPanel.Children.Add(box);
                _boxes.Add((f, box));
            }
            SourceInitialized += (s, e) =>
            {
                int on = Theme.IsDark ? 1 : 0;
                Native.DwmSetWindowAttribute(new WindowInteropHelper(this).Handle, 20, ref on, 4);
            };
            Loaded += (s, e) =>
            {
                Activate();
                if (_boxes.Count > 0) { _boxes[0].box.Focus(); _boxes[0].box.SelectAll(); }
            };
        }

        void Ok_Click(object s, RoutedEventArgs e)
        {
            var d = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            foreach (var (f, box) in _boxes) d[f.Label] = box.Text;
            Result = d;
            DialogResult = true;
        }

        void Cancel_Click(object s, RoutedEventArgs e) => DialogResult = false;
    }
}
