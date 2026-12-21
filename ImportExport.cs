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
using System.IO;
using System.Linq;
using System.Text;
using System.Text.Json;

namespace ComboMaker
{
    /// <summary>Backups (.json) and spreadsheets (.csv). Importing only ever adds; nothing is replaced.</summary>
    public static class ImportExport
    {
        public sealed class Backup
        {
            public string App { get; set; } = "ComboMaker";
            public int Format { get; set; } = 1;
            public List<PhraseFolder> Folders { get; set; } = new List<PhraseFolder>();
        }

        public static void ExportJson(string path, AppSettings s)
        {
            var b = new Backup { Folders = s.Folders.ToList() };
            File.WriteAllText(path, JsonSerializer.Serialize(b, SettingsStore.Opts), new UTF8Encoding(false));
        }

        public static void ExportCsv(string path, AppSettings s)
        {
            var sb = new StringBuilder();
            sb.Append("Folder,Abbreviation,Phrase,Name\r\n");
            foreach (var f in s.Folders)
                foreach (var p in f.Phrases)
                {
                    string text = p.Kind == PhraseKind.Open ? "{open:" + p.Text + "}" : p.Text;
                    sb.Append(Csv(f.Name)).Append(',').Append(Csv(p.Abbreviation)).Append(',').Append(Csv(text)).Append(',').Append(Csv(p.Description)).Append("\r\n");
                }
            File.WriteAllText(path, sb.ToString(), new UTF8Encoding(true)); // BOM so Excel reads accents correctly
        }

        static string Csv(string v)
        {
            v ??= "";
            return v.IndexOfAny(new[] { ',', '"', '\n', '\r' }) >= 0 ? "\"" + v.Replace("\"", "\"\"") + "\"" : v;
        }

        /// <summary>Returns (folders added, phrases added).</summary>
        public static (int folders, int phrases) Import(string path, AppSettings s)
        {
            string text = File.ReadAllText(path);
            string trimmed = text.TrimStart('\uFEFF', ' ', '\r', '\n', '\t');
            LastNote = null;
            var folders = trimmed.StartsWith("<") ? Breevy.FromXml(trimmed, out LastNote)
                        : trimmed.StartsWith("{") || trimmed.StartsWith("[") ? FromJson(trimmed)
                        : FromCsv(text, Path.GetFileNameWithoutExtension(path));

            int fc = 0, pc = 0;
            foreach (var f in folders)
            {
                if (f.Phrases.Count == 0) continue;
                f.Id = Guid.NewGuid();
                foreach (var p in f.Phrases) p.Id = Guid.NewGuid();
                string name = string.IsNullOrWhiteSpace(f.Name) ? "Imported" : f.Name.Trim();
                if (s.Folders.Any(x => string.Equals(x.Name, name, StringComparison.CurrentCultureIgnoreCase))) name += " (imported)";
                f.Name = name;
                s.Folders.Add(f);
                fc++; pc += f.Phrases.Count;
            }
            return (fc, pc);
        }

        /// <summary>Extra information about the last import (e.g. Breevy commands that were left as text), or null.</summary>
        public static string LastNote;

        static List<PhraseFolder> FromJson(string json)
        {
            if (json.StartsWith("["))
                return JsonSerializer.Deserialize<List<PhraseFolder>>(json, SettingsStore.Opts) ?? new List<PhraseFolder>();
            using var doc = JsonDocument.Parse(json);
            // A ComboMaker backup or a whole settings.json: both have "Folders".
            if (doc.RootElement.TryGetProperty("Folders", out var arr))
                return JsonSerializer.Deserialize<List<PhraseFolder>>(arr.GetRawText(), SettingsStore.Opts) ?? new List<PhraseFolder>();
            throw new InvalidDataException("This JSON file isn't a ComboMaker backup.");
        }

        static List<PhraseFolder> FromCsv(string text, string fileName)
        {
            var rows = ParseCsv(text);
            if (rows.Count == 0) return new List<PhraseFolder>();

            // Header row? Look for column names; otherwise assume abbreviation, phrase, name.
            int iFolder = -1, iAbbr = 0, iText = 1, iName = 2, start = 0;
            var head = rows[0].Select(h => h.Trim().ToLowerInvariant()).ToList();
            int Find(params string[] names) => head.FindIndex(h => names.Contains(h));
            if (Find("abbreviation", "abbr", "shortcut", "trigger", "keyword", "snippet") >= 0)
            {
                iAbbr = Find("abbreviation", "abbr", "shortcut", "trigger", "keyword", "snippet");
                iText = Find("phrase", "text", "expansion", "replacement", "content", "value");
                iName = Find("name", "description", "label", "title");
                iFolder = Find("folder", "group", "category");
                start = 1;
                if (iText < 0) throw new InvalidDataException("The CSV has an abbreviation column but no phrase/text column.");
            }

            var byName = new Dictionary<string, PhraseFolder>(StringComparer.CurrentCultureIgnoreCase);
            var order = new List<PhraseFolder>();
            for (int r = start; r < rows.Count; r++)
            {
                var row = rows[r];
                string Get(int i) => i >= 0 && i < row.Count ? row[i] : "";
                string abbr = Get(iAbbr).Trim();
                string phrase = Get(iText);
                if (abbr.Length == 0 && phrase.Length == 0) continue;
                string folder = iFolder >= 0 && Get(iFolder).Trim().Length > 0 ? Get(iFolder).Trim() : fileName;
                if (!byName.TryGetValue(folder, out var f)) { f = new PhraseFolder { Name = folder }; byName[folder] = f; order.Add(f); }

                var p = new Phrase { Abbreviation = abbr, Description = Get(iName) };
                if (phrase.StartsWith("{open:") && phrase.EndsWith("}")) { p.Kind = PhraseKind.Open; p.Text = phrase.Substring(6, phrase.Length - 7); }
                else p.Text = phrase;
                f.Phrases.Add(p);
            }
            return order;
        }

        /// <summary>RFC 4180 CSV: quoted fields, doubled quotes, newlines inside quotes. Also accepts tab- or semicolon-separated files.</summary>
        public static List<List<string>> ParseCsv(string text)
        {
            text = text.TrimStart('\uFEFF');
            string firstLine = text.Split('\n')[0];
            char sep = firstLine.Contains('\t') ? '\t' : (firstLine.Count(c => c == ';') > firstLine.Count(c => c == ',') ? ';' : ',');
            var rows = new List<List<string>>();
            var row = new List<string>();
            var cell = new StringBuilder();
            bool quoted = false;
            for (int i = 0; i < text.Length; i++)
            {
                char c = text[i];
                if (quoted)
                {
                    if (c == '"')
                    {
                        if (i + 1 < text.Length && text[i + 1] == '"') { cell.Append('"'); i++; }
                        else quoted = false;
                    }
                    else if (c != '\r') cell.Append(c);
                    continue;
                }
                if (c == '"' && cell.Length == 0) quoted = true;
                else if (c == sep) { row.Add(cell.ToString()); cell.Clear(); }
                else if (c == '\n') { row.Add(cell.ToString()); cell.Clear(); rows.Add(row); row = new List<string>(); }
                else if (c != '\r') cell.Append(c);
            }
            if (cell.Length > 0 || row.Count > 0) { row.Add(cell.ToString()); rows.Add(row); }
            return rows.Where(r => r.Any(x => x.Length > 0)).ToList();
        }
    }
}
