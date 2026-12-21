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
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Windows;
using System.Windows.Data;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Microsoft.Win32;
using GraphicsPath = System.Drawing.Drawing2D.GraphicsPath;
using SmoothingMode = System.Drawing.Drawing2D.SmoothingMode;

namespace ComboMaker
{
    public static class Links
    {
        /// <summary>Optional tip jar for people who want to thank the author. Opened only when the user clicks.</summary>
        public const string Donate = "https://ko-fi.com/saradrew847";
        public const string Repo = "https://github.com/jadekitten/ComboMaker";
        public const string Website = "https://able-ware.com";
        public const string SupportEmail = "support@able-ware.com";

        public static void Open(string url)
        {
            try { System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(url) { UseShellExecute = true }); } catch { }
        }
    }

    public static class SettingsStore
    {
        public static string Folder => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "ComboMaker");
        public static string FilePath => Path.Combine(Folder, "settings.json");

        public static readonly JsonSerializerOptions Opts = new JsonSerializerOptions
        {
            WriteIndented = true,
            Converters = { new JsonStringEnumConverter() },
        };

        public static AppSettings Load()
        {
            AppSettings s = null;
            bool existed = File.Exists(FilePath);
            try { if (existed) s = JsonSerializer.Deserialize<AppSettings>(File.ReadAllText(FilePath), Opts); }
            catch
            {
                // Corrupt file: keep a copy so nothing is lost, then start fresh.
                try { File.Copy(FilePath, FilePath + ".broken-" + DateTime.Now.ToString("yyyyMMdd-HHmmss"), true); } catch { }
            }
            s ??= new AppSettings();
            s.Folders ??= new System.Collections.ObjectModel.ObservableCollection<PhraseFolder>();
            foreach (var f in s.Folders) f.Phrases = f.Phrases; // re-link phrase → folder
            if (!s.SampleAdded)
            {
                if (s.Folders.Count == 0) s.Folders.Add(Samples.Starter());
                s.SampleAdded = true;
            }
            if (s.Folders.Count == 0) s.Folders.Add(new PhraseFolder());
            s.MacroSets ??= new System.Collections.ObjectModel.ObservableCollection<MacroSet>();
            foreach (var m in s.MacroSets) m.Macros = m.Macros; // re-link macro → set
            if (!s.MacroSamplesAdded)
            {
                // Ready-made fighting-game examples, switched off until the player turns them on.
                s.MacroSets.Add(MacroPresets.StreetFighter2());
                s.MacroSets.Add(MacroPresets.MortalKombat2());
                s.MacroSamplesAdded = true;
            }
            return s;
        }

        public static void Save(AppSettings s)
        {
            try
            {
                Directory.CreateDirectory(Folder);
                string tmp = FilePath + ".tmp";
                File.WriteAllText(tmp, JsonSerializer.Serialize(s, Opts));
                File.Move(tmp, FilePath, true);
            }
            catch { }
        }
    }

    public static class Theme
    {
        public static bool IsDark { get; private set; } = true;

        public static bool SystemIsDark()
        {
            try
            {
                using var k = Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Themes\Personalize");
                return k?.GetValue("AppsUseLightTheme") is int v ? v == 0 : true;
            }
            catch { return true; }
        }

        public static void Apply(string mode)
        {
            bool dark = mode == "Light" ? false : mode == "System" ? SystemIsDark() : true;
            IsDark = dark;
            var r = Application.Current.Resources;
            void C(string key, string hex)
            {
                var b = new SolidColorBrush((Color)ColorConverter.ConvertFromString(hex));
                b.Freeze();
                r[key] = b;
            }
            // Able-Ware blue accent; white text on it passes WCAG AA in both themes.
            if (dark)
            {
                C("Bg", "#0E1014"); C("Surface", "#15181E"); C("Surface2", "#1C2028"); C("Surface3", "#262B35");
                C("Border", "#272C37"); C("Text", "#ECEEF3"); C("SubText", "#9AA2B5"); C("Faint", "#6B7387");
                C("Accent", "#2F6FE0"); C("AccentHover", "#4380EE"); C("AccentSoft", "#262F6FE0"); C("AccentText", "#7FB0FF");
                C("Success", "#2BD98F"); C("SuccessSoft", "#1F2BD98F"); C("Danger", "#FF5C7A"); C("DangerSoft", "#22FF5C7A");
                C("Warning", "#FFB547"); C("WarningSoft", "#22FFB547"); C("ScrollThumb", "#3A4150");
            }
            else
            {
                C("Bg", "#F3F4F8"); C("Surface", "#FFFFFF"); C("Surface2", "#F0F1F5"); C("Surface3", "#E3E6EC");
                C("Border", "#DDE0E7"); C("Text", "#151922"); C("SubText", "#545C6F"); C("Faint", "#8A91A3");
                C("Accent", "#0057B8"); C("AccentHover", "#004A9E"); C("AccentSoft", "#1A0057B8"); C("AccentText", "#0057B8");
                C("Success", "#0E8A57"); C("SuccessSoft", "#1A12A86B"); C("Danger", "#D42F50"); C("DangerSoft", "#18E5395A");
                C("Warning", "#9A5B00"); C("WarningSoft", "#1FC77A00"); C("ScrollThumb", "#C5CAD5");
            }
            var grad = new LinearGradientBrush((Color)ColorConverter.ConvertFromString("#2F6FE0"),
                                               (Color)ColorConverter.ConvertFromString("#0F9F8F"), 45);
            grad.Freeze();
            r["AccentGradient"] = grad;
        }
    }

    public static class IconHelper
    {
        static readonly Dictionary<string, ImageSource> Cache = new Dictionary<string, ImageSource>(StringComparer.OrdinalIgnoreCase);

        public static ImageSource ForExe(string path)
        {
            if (string.IsNullOrEmpty(path)) return null;
            if (Cache.TryGetValue(path, out var img)) return img;
            try
            {
                if (File.Exists(path))
                {
                    using var ico = System.Drawing.Icon.ExtractAssociatedIcon(path);
                    if (ico != null)
                    {
                        img = Imaging.CreateBitmapSourceFromHIcon(ico.Handle, Int32Rect.Empty, BitmapSizeOptions.FromEmptyOptions());
                        img.Freeze();
                    }
                }
            }
            catch { img = null; }
            Cache[path] = img;
            return img;
        }

        /// <summary>Draws the app icon: lines of text with a cursor, blue/teal when expanding, grey when paused.</summary>
        public static System.Drawing.Icon MakeIcon(bool on, int size = 32)
        {
            using var bmp = new System.Drawing.Bitmap(size, size);
            using (var g = System.Drawing.Graphics.FromImage(bmp))
            {
                g.SmoothingMode = SmoothingMode.AntiAlias;
                g.Clear(System.Drawing.Color.Transparent);
                float s = size / 32f;
                var c1 = on ? System.Drawing.Color.FromArgb(47, 111, 224) : System.Drawing.Color.FromArgb(120, 124, 136);
                var c2 = on ? System.Drawing.Color.FromArgb(15, 159, 143) : System.Drawing.Color.FromArgb(78, 82, 94);
                using (var path = new GraphicsPath())
                {
                    float r = 9 * s, x = 1 * s, y = 1 * s, w = 30 * s, h = 30 * s;
                    path.AddArc(x, y, r, r, 180, 90); path.AddArc(x + w - r, y, r, r, 270, 90);
                    path.AddArc(x + w - r, y + h - r, r, r, 0, 90); path.AddArc(x, y + h - r, r, r, 90, 90);
                    path.CloseFigure();
                    using var br = new System.Drawing.Drawing2D.LinearGradientBrush(new System.Drawing.RectangleF(0, 0, size, size), c1, c2, 45f);
                    g.FillPath(br, path);
                }
                using var white = new System.Drawing.SolidBrush(System.Drawing.Color.White);
                void Bar(float x, float y, float w) => g.FillRectangle(white, x * s, y * s, w * s, 3.2f * s);
                Bar(7, 8.5f, 12);    // short abbreviation…
                Bar(7, 14.5f, 18);   // …becomes full lines of text
                Bar(7, 20.5f, 13);
                g.FillRectangle(white, 22 * s, 18.5f * s, 2.4f * s, 7.5f * s); // text cursor
            }
            IntPtr hIcon = bmp.GetHicon();
            var icon = (System.Drawing.Icon)System.Drawing.Icon.FromHandle(hIcon).Clone();
            Native.DestroyIcon(hIcon);
            return icon;
        }

        public static ImageSource ToImageSource(System.Drawing.Icon icon)
        {
            var src = Imaging.CreateBitmapSourceFromHIcon(icon.Handle, Int32Rect.Empty, BitmapSizeOptions.FromEmptyOptions());
            src.Freeze();
            return src;
        }
    }

    /// <summary>Names for the pause hotkey.</summary>
    public static class KeyNames
    {
        public static string Combo(int vk, int mods)
        {
            if (vk == 0) return "None";
            var sb = new StringBuilder();
            if ((mods & 1) != 0) sb.Append("Ctrl+");
            if ((mods & 2) != 0) sb.Append("Alt+");
            if ((mods & 4) != 0) sb.Append("Shift+");
            if ((mods & 8) != 0) sb.Append("Win+");
            return sb.Append(Key(vk)).ToString();
        }

        public static string Key(int vk)
        {
            if (vk >= 0x30 && vk <= 0x39) return ((char)vk).ToString();
            if (vk >= 0x41 && vk <= 0x5A) return ((char)vk).ToString();
            if (vk >= 0x70 && vk <= 0x87) return "F" + (vk - 0x6F);
            switch (vk)
            {
                case 0x08: return "Backspace";
                case 0x09: return "Tab";
                case 0x0D: return "Enter";
                case 0x13: return "Pause";
                case 0x1B: return "Esc";
                case 0x20: return "Space";
                case 0x2D: return "Insert";
                case 0x2E: return "Delete";
                case 0x91: return "Scroll Lock";
            }
            uint sc = Native.MapVirtualKey((uint)vk, 0);
            if (sc != 0)
            {
                var sb = new StringBuilder(64);
                if (Native.GetKeyNameText((int)(sc << 16), sb, sb.Capacity) > 0) return sb.ToString();
            }
            return $"Key 0x{vk:X2}";
        }

        /// <summary>Keys that are safe as a hotkey on their own, without Ctrl/Alt/Win.</summary>
        public static bool SafeAlone(int vk) => (vk >= 0x70 && vk <= 0x87) || vk == 0x13 || vk == 0x91;
    }

    // ---------------- Converters ----------------

    public sealed class BoolVis : IValueConverter
    {
        public bool Invert { get; set; }
        public object Convert(object v, Type t, object p, CultureInfo c) => ((v is bool b && b) ^ Invert) ? Visibility.Visible : Visibility.Collapsed;
        public object ConvertBack(object v, Type t, object p, CultureInfo c) => throw new NotSupportedException();
    }

    /// <summary>Visible when the value is non-null / non-empty (or the reverse with Invert).</summary>
    public sealed class HasValueVis : IValueConverter
    {
        public bool Invert { get; set; }
        public object Convert(object v, Type t, object p, CultureInfo c)
        {
            bool has = v != null && !(v is string s && s.Length == 0) && !(v is int i && i == 0);
            return (has ^ Invert) ? Visibility.Visible : Visibility.Collapsed;
        }
        public object ConvertBack(object v, Type t, object p, CultureInfo c) => throw new NotSupportedException();
    }

    /// <summary>For radio-button groups bound to an enum or string.</summary>
    public sealed class EqualsConverter : IValueConverter
    {
        public object Convert(object v, Type t, object p, CultureInfo c) => string.Equals(v?.ToString(), p?.ToString());
        public object ConvertBack(object v, Type t, object p, CultureInfo c)
        {
            if (!(v is bool b) || !b) return Binding.DoNothing;
            return t.IsEnum ? Enum.Parse(t, p.ToString()) : p;
        }
    }

    /// <summary>Visible only when every bound value is true.</summary>
    public sealed class AllTrueVis : IMultiValueConverter
    {
        public object Convert(object[] v, Type t, object p, CultureInfo c) => v.All(x => x is bool b && b) ? Visibility.Visible : Visibility.Collapsed;
        public object[] ConvertBack(object v, Type[] t, object p, CultureInfo c) => throw new NotSupportedException();
    }

    /// <summary>Virtual-key code → readable key name ("Left Ctrl", "Up").</summary>
    public sealed class VkName : IValueConverter
    {
        public object Convert(object v, Type t, object p, CultureInfo c) => v is int vk && vk != 0 ? KeyNames.Key(vk) : "Not set";
        public object ConvertBack(object v, Type t, object p, CultureInfo c) => Binding.DoNothing;
    }

    public sealed class InvertBool : IValueConverter
    {
        public object Convert(object v, Type t, object p, CultureInfo c) => !(v is bool b && b);
        public object ConvertBack(object v, Type t, object p, CultureInfo c) => !(v is bool b && b);
    }
}
