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
using System.Text;

namespace ComboMaker
{
    /// <summary>A fill-in field the user is asked for when a phrase expands: {fill:Label} or {fill:Label=default}.</summary>
    public sealed class FillField
    {
        public string Label { get; set; }
        public string Default { get; set; }
    }

    /// <summary>
    /// The {fields} a phrase can contain. Supported: {date}, {date:format}, {time}, {time:format}, {clipboard},
    /// {cursor}, {enter}, {tab}, {fill:Label}, {fill:Label=default}. {{ and }} give literal braces.
    /// Anything else in braces is left exactly as typed.
    /// </summary>
    public static class Fields
    {
        public static readonly (string token, string name, string tip)[] Buttons =
        {
            ("{date}", "Date", "Today's date in your Windows short-date format. Use {date:d MMMM yyyy} for your own format."),
            ("{time}", "Time", "The time now in your Windows short-time format. Use {time:HH:mm} for your own format."),
            ("{clipboard}", "Clipboard", "Whatever text is on the clipboard when the phrase expands."),
            ("{cursor}", "Cursor", "Leaves the text cursor here after expanding, instead of at the end."),
            ("{fill:Name}", "Fill-in", "Asks you to type something each time the phrase expands. Change Name to the question you want, e.g. {fill:Customer name}. Add =text for a default: {fill:City=Leeds}."),
            ("{enter}", "Enter", "Presses Enter. A new line in the text does the same."),
            ("{tab}", "Tab", "Presses Tab, e.g. to move to the next box in a form."),
        };

        /// <summary>Fill-in fields in order of first appearance; the same label asked once.</summary>
        public static List<FillField> FillFields(string template)
        {
            var list = new List<FillField>();
            var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (var (name, arg) in Tokens(template))
            {
                if (!name.Equals("fill", StringComparison.OrdinalIgnoreCase)) continue;
                SplitFill(arg, out string label, out string def);
                if (seen.Add(label)) list.Add(new FillField { Label = label, Default = def });
            }
            return list;
        }

        public static bool UsesClipboard(string template)
        {
            foreach (var (name, _) in Tokens(template)) if (name.Equals("clipboard", StringComparison.OrdinalIgnoreCase)) return true;
            return false;
        }

        static void SplitFill(string arg, out string label, out string def)
        {
            arg ??= "";
            int eq = arg.IndexOf('=');
            label = (eq >= 0 ? arg.Substring(0, eq) : arg).Trim();
            def = eq >= 0 ? arg.Substring(eq + 1) : "";
            if (label.Length == 0) label = "Text";
        }

        static IEnumerable<(string name, string arg)> Tokens(string t)
        {
            if (string.IsNullOrEmpty(t)) yield break;
            for (int i = 0; i < t.Length; i++)
            {
                if (t[i] != '{') continue;
                if (i + 1 < t.Length && t[i + 1] == '{') { i++; continue; }
                int end = t.IndexOf('}', i + 1);
                if (end < 0) yield break;
                string inner = t.Substring(i + 1, end - i - 1);
                int colon = inner.IndexOf(':');
                yield return colon >= 0 ? (inner.Substring(0, colon).Trim(), inner.Substring(colon + 1)) : (inner.Trim(), null);
                i = end;
            }
        }

        /// <summary>
        /// Turns a phrase into the text to insert. Newlines become '\n' (Enter) and tabs '\t'.
        /// <paramref name="cursor"/> is the index where {cursor} was, or -1.
        /// </summary>
        public static string Resolve(string template, DateTime now, string clipboard, IDictionary<string, string> fills, out int cursor)
        {
            cursor = -1;
            var sb = new StringBuilder();
            string t = (template ?? "").Replace("\r\n", "\n").Replace('\r', '\n');
            for (int i = 0; i < t.Length; i++)
            {
                char c = t[i];
                if (c == '}' && i + 1 < t.Length && t[i + 1] == '}') { sb.Append('}'); i++; continue; }
                if (c != '{') { sb.Append(c); continue; }
                if (i + 1 < t.Length && t[i + 1] == '{') { sb.Append('{'); i++; continue; }
                int end = t.IndexOf('}', i + 1);
                if (end < 0) { sb.Append(t, i, t.Length - i); break; }
                string inner = t.Substring(i + 1, end - i - 1);
                int colon = inner.IndexOf(':');
                string name = (colon >= 0 ? inner.Substring(0, colon) : inner).Trim().ToLowerInvariant();
                string arg = colon >= 0 ? inner.Substring(colon + 1) : null;
                string value = null;
                switch (name)
                {
                    case "date": value = Format(now, arg, "d"); break;
                    case "time": value = Format(now, arg, "t"); break;
                    case "clipboard": value = (clipboard ?? "").Replace("\r\n", "\n").Replace('\r', '\n'); break;
                    case "enter": value = "\n"; break;
                    case "tab": value = "\t"; break;
                    case "cursor": if (cursor < 0) cursor = sb.Length; value = ""; break;
                    case "fill":
                        SplitFill(arg, out string label, out string def);
                        value = fills != null && fills.TryGetValue(label, out var v) ? v : def;
                        break;
                }
                if (value == null) sb.Append('{').Append(inner).Append('}'); // not a field: keep as typed
                else sb.Append(value);
                i = end;
            }
            return sb.ToString();
        }

        static string Format(DateTime now, string fmt, string fallback)
        {
            fmt = string.IsNullOrWhiteSpace(fmt) ? fallback : fmt.Trim();
            try { return now.ToString(fmt, CultureInfo.CurrentCulture); }
            catch (FormatException) { return now.ToString(fallback, CultureInfo.CurrentCulture); }
        }

        /// <summary>How the phrase will look, for the editor's preview (clipboard and fill-ins shown as placeholders).</summary>
        public static string Preview(string template)
        {
            var fills = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            foreach (var f in FillFields(template)) fills[f.Label] = f.Default.Length > 0 ? f.Default : "[" + f.Label + "]";
            string s = Resolve(template, DateTime.Now, "[clipboard text]", fills, out int cursor);
            if (cursor >= 0) s = s.Insert(cursor, "▍");
            return s.Replace("\t", "    ");
        }

        /// <summary>Capitalises the result the way the abbreviation was typed: Btw → By the way, BTW → BY THE WAY.</summary>
        public static string AdaptCase(string typed, string abbreviation, string text)
        {
            if (string.IsNullOrEmpty(typed) || string.IsNullOrEmpty(text)) return text;
            int letters = 0, upper = 0;
            foreach (char ch in typed) if (char.IsLetter(ch)) { letters++; if (char.IsUpper(ch)) upper++; }
            if (letters == 0 || upper == 0) return text;
            // Typed exactly as saved (e.g. the abbreviation itself has capitals): leave the text alone.
            if (string.Equals(typed, abbreviation, StringComparison.Ordinal)) return text;
            if (upper == letters && letters > 1) return text.ToUpper(CultureInfo.CurrentCulture);
            int fi = typed.IndexOfAny(LettersOf(typed));
            if (fi >= 0 && char.IsUpper(typed[fi]))
            {
                for (int i = 0; i < text.Length; i++)
                    if (char.IsLetter(text[i])) return text.Substring(0, i) + char.ToUpper(text[i], CultureInfo.CurrentCulture) + text.Substring(i + 1);
            }
            return text;
        }

        static char[] LettersOf(string s)
        {
            var l = new List<char>();
            foreach (char c in s) if (char.IsLetter(c)) l.Add(c);
            return l.ToArray();
        }
    }
}
