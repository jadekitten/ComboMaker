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
using System.IO;
using Microsoft.Win32;

namespace ComboMaker
{
    /// <summary>"Start with Windows" via the current user's Run key (no admin needed).</summary>
    public static class Autostart
    {
        const string RunKey = @"Software\Microsoft\Windows\CurrentVersion\Run";
        const string ApprovedKey = @"Software\Microsoft\Windows\CurrentVersion\Explorer\StartupApproved\Run";
        const string Name = "ComboMaker";
        public const string Flag = "--autostart";

        static string Command => $"\"{Environment.ProcessPath}\" {Flag}";

        static string Current
        {
            get { using var k = Registry.CurrentUser.OpenSubKey(RunKey); return k?.GetValue(Name) as string; }
        }

        /// <summary>True when the Run entry exists and hasn't been disabled in Task Manager's Startup tab.</summary>
        public static bool IsEnabled
        {
            get
            {
                try
                {
                    if (Current == null) return false;
                    using var k = Registry.CurrentUser.OpenSubKey(ApprovedKey);
                    // Task Manager stores 12 bytes; an odd first byte (e.g. 03) means "disabled".
                    return !(k?.GetValue(Name) is byte[] b && b.Length > 0 && (b[0] & 1) == 1);
                }
                catch { return false; }
            }
        }

        public static void Set(bool on)
        {
            using (var k = Registry.CurrentUser.CreateSubKey(RunKey))
            {
                if (on) k.SetValue(Name, Command);
                else k.DeleteValue(Name, false);
            }
            // Clear any "disabled" mark Task Manager left, so our toggle is what counts.
            using var a = Registry.CurrentUser.OpenSubKey(ApprovedKey, writable: true);
            a?.DeleteValue(Name, false);
        }

        /// <summary>If the exe the Run entry points to no longer exists (ComboMaker was moved), point it here instead.</summary>
        public static void RepairPath()
        {
            try
            {
                string cur = Current;
                if (cur == null || cur == Command) return;
                string exe = cur.StartsWith("\"") ? cur.Substring(1, Math.Max(0, cur.IndexOf('"', 1) - 1)) : cur.Split(' ')[0];
                if (!File.Exists(exe))
                    using (var k = Registry.CurrentUser.CreateSubKey(RunKey)) k.SetValue(Name, Command);
            }
            catch { }
        }
    }
}
