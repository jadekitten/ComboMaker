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
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using System.Xml;

namespace ComboMaker
{
    /// <summary>
    /// Reads abbreviation files from Breevy and aBreevy8 (16 Software): abbreviations.bvy, backups and exports.
    /// Both are XML: a root &lt;Breevy&gt; or &lt;aBreevy8&gt;, folders &lt;f n="name"&gt; (aBreevy8, may nest),
    /// abbreviations &lt;a a="abbr" d="description" e="replacement"/&gt; and launchers &lt;p a="abbr" p="path"/&gt;.
    /// Replacement text uses %(…) macros, which are turned into ComboMaker fields where there's an equivalent.
    /// </summary>
    public static class Breevy
    {
        /// <summary>Where Breevy and aBreevy8 keep their abbreviations, newest app first. Only files that exist.</summary>
        public static List<(string app, string path)> FindLocal()
        {
            string appData = Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData);
            var list = new List<(string, string)>();
            foreach (var (app, folder) in new[] { ("aBreevy8", "aBreevy8"), ("Breevy", "Breevy") })
            {
                string p = Path.Combine(appData, folder, "abbreviations.bvy");
                if (File.Exists(p)) list.Add((app, p));
            }
            return list;
        }

        public static List<PhraseFolder> FromXml(string xml, out string note)
        {
            var doc = new XmlDocument { XmlResolver = null };
            try { doc.LoadXml(xml); }
            catch (XmlException ex) { throw new InvalidDataException("This file looks like XML but couldn't be read: " + ex.Message); }
            var root = doc.DocumentElement;
            string app = root.Name.Equals("aBreevy8", StringComparison.OrdinalIgnoreCase) ? "aBreevy8"
                       : root.Name.Equals("Breevy", StringComparison.OrdinalIgnoreCase) ? "Breevy" : null;
            if (app == null) throw new InvalidDataException("This XML file isn't a Breevy or aBreevy8 abbreviation file.");

            var stats = new Stats();
            var folders = new List<PhraseFolder>();
            Walk(root, app, folders, stats, isRoot: true);

            var parts = new List<string>();
            if (stats.Formatting > 0) parts.Add($"{stats.Formatting} phrase(s) used bold/italic/underline, which ComboMaker types as plain text");
            if (stats.Dropped > 0) parts.Add($"{stats.Dropped} phrase(s) had key presses or delays that were left out");
            if (stats.Unknown.Count > 0)
                parts.Add($"{stats.UnknownPhrases} phrase(s) use Breevy commands ComboMaker doesn't have ({string.Join(", ", stats.Unknown.Take(6))}{(stats.Unknown.Count > 6 ? ", …" : "")}); they were kept as text so you can edit them");
            note = parts.Count == 0 ? null : "From " + app + ": " + string.Join("; ", parts) + ".";
            return folders;
        }

        sealed class Stats { public int Formatting, Dropped, UnknownPhrases; public HashSet<string> Unknown = new HashSet<string>(StringComparer.OrdinalIgnoreCase); }

        static void Walk(XmlElement el, string app, List<PhraseFolder> outList, Stats stats, bool isRoot, string parentName = null)
        {
            string name = el.GetAttribute("n");
            if (isRoot) name = string.IsNullOrWhiteSpace(name) || name.StartsWith("All ", StringComparison.OrdinalIgnoreCase) ? app : name;
            else if (parentName != null && !parentName.Equals(app)) name = parentName + " / " + name;
            if (string.IsNullOrWhiteSpace(name)) name = app;

            var folder = new PhraseFolder { Name = name.Trim(), Enabled = el.GetAttribute("d") != "1" };
            foreach (XmlNode n in el.ChildNodes)
            {
                if (!(n is XmlElement c)) continue;
                if (c.Name == "a") folder.Phrases.Add(FromAbbrev(c, stats));
                else if (c.Name == "p") folder.Phrases.Add(new Phrase { Abbreviation = c.GetAttribute("a"), Description = c.GetAttribute("n"), Kind = PhraseKind.Open, Text = c.GetAttribute("p") });
            }
            if (folder.Phrases.Count > 0) outList.Add(folder);
            foreach (XmlNode n in el.ChildNodes)
                if (n is XmlElement c && c.Name == "f") Walk(c, app, outList, stats, isRoot: false, parentName: isRoot ? null : name);
        }

        static Phrase FromAbbrev(XmlElement a, Stats stats)
        {
            var p = new Phrase { Abbreviation = a.GetAttribute("a"), Description = a.GetAttribute("d") };
            string e = a.GetAttribute("e").Replace("\r\n", "\n");
            var launch = Regex.Match(e, @"^\s*%\(Launch\s+(.+?)\)\s*$", RegexOptions.IgnoreCase);
            if (launch.Success) { p.Kind = PhraseKind.Open; p.Text = launch.Groups[1].Value.Trim(); return p; }
            p.Text = ConvertMacros(e, stats);
            return p;
        }

        static readonly Regex Macro = new Regex(@"%\(([^()]*)\)", RegexOptions.Compiled);

        /// <summary>Turns Breevy's %(…) macros into ComboMaker fields; braces in the text become literal {{ }}.</summary>
        public static string ConvertMacros(string e, object statsObj = null)
        {
            var stats = statsObj as Stats ?? new Stats();
            bool fmt = false, dropped = false, unknown = false;
            var sb = new StringBuilder();
            int last = 0;
            foreach (Match m in Macro.Matches(e))
            {
                sb.Append(Escape(e.Substring(last, m.Index - last)));
                last = m.Index + m.Length;
                string inner = m.Groups[1].Value.Trim();
                string word = inner.Split(' ')[0];
                string arg = inner.Length > word.Length ? inner.Substring(word.Length).Trim() : "";
                switch (word.ToLowerInvariant())
                {
                    case "cursor": sb.Append("{cursor}"); break;
                    case "clipboard": case "clip": sb.Append("{clipboard}"); break;
                    case "input": case "fill":
                        string label = arg.Length > 0 ? arg.Replace("}", "").Replace("{", "").Replace(":", " ") : "Text";
                        sb.Append("{fill:").Append(label).Append('}');
                        break;
                    case "key":
                        string k = arg.ToLowerInvariant();
                        if (k == "enter" || k == "return") sb.Append("{enter}");
                        else if (k == "tab") sb.Append("{tab}");
                        else if (k == "ctrl+b" || k == "ctrl+i" || k == "ctrl+u") fmt = true;
                        else dropped = true;
                        break;
                    case "b": case "i": case "u": fmt = true; break;
                    case "delay": case "keydown": case "keyup": dropped = true; break;
                    default:
                        unknown = true; stats.Unknown.Add("%(" + word + ")");
                        sb.Append(Escape(m.Value));
                        break;
                }
            }
            sb.Append(Escape(e.Substring(last)));
            if (fmt) stats.Formatting++;
            if (dropped) stats.Dropped++;
            if (unknown) stats.UnknownPhrases++;
            return sb.ToString();
        }

        static string Escape(string s) => s.Replace("{", "{{").Replace("}", "}}");
    }
}
