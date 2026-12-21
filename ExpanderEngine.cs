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
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;

namespace ComboMaker
{
    /// <summary>One expandable abbreviation, copied out of the settings so the hook thread never touches UI objects.</summary>
    public sealed class Entry
    {
        public Guid PhraseId;
        public string Abbr;
        public bool CaseSensitive;
        public PhraseKind Kind;
        public string Text;
        public bool Immediate;
        public AppScope Scope;
        public HashSet<string> Apps;

        public bool AppliesTo(string process)
        {
            if (Scope == AppScope.AllApps) return true;
            bool listed = Apps.Contains(process ?? "");
            return Scope == AppScope.OnlyIn ? listed : !listed;
        }
    }

    public sealed class Snapshot
    {
        public Entry[] Entries = Array.Empty<Entry>();
        public bool WordStart = true, AdaptCase = true, SkipPasswords = true, UndoBackspace = true;
        public InsertMethod Insert;

        /// <summary>Entries indexed by the lower-cased last character of their abbreviation.</summary>
        public Dictionary<char, List<Entry>> ByLast = new Dictionary<char, List<Entry>>();

        public void Index()
        {
            ByLast = new Dictionary<char, List<Entry>>();
            foreach (var e in Entries)
            {
                if (string.IsNullOrEmpty(e.Abbr)) continue;
                char k = char.ToLowerInvariant(e.Abbr[e.Abbr.Length - 1]);
                if (!ByLast.TryGetValue(k, out var l)) ByLast[k] = l = new List<Entry>();
                l.Add(e);
            }
        }
    }

    /// <summary>
    /// Watches typing with a low-level keyboard hook, keeps the last few characters in memory only, and when they end with
    /// an abbreviation, erases it and inserts the phrase. Nothing typed is ever written to disk or sent anywhere.
    /// </summary>
    public sealed class ExpanderEngine : IDisposable
    {
        /// <summary>Marks input ComboMaker sends itself, so the hook ignores it.</summary>
        static readonly IntPtr OwnInput = (IntPtr)0x50484B31;     // "PHK1"
        /// <summary>Marks keys held back during an expansion and replayed after it; the hook treats them as normal typing.</summary>
        static readonly IntPtr ReplayInput = (IntPtr)0x50484B32;  // "PHK2"

        const int MaxBuffer = 96;
        const int VK_BACK = 0x08, VK_TAB = 0x09, VK_RETURN = 0x0D, VK_SHIFT = 0x10, VK_CONTROL = 0x11, VK_MENU = 0x12,
                  VK_CAPITAL = 0x14, VK_ESCAPE = 0x1B, VK_LEFT = 0x25, VK_V = 0x56, VK_LWIN = 0x5B, VK_RWIN = 0x5C,
                  VK_PACKET = 0xE7, VK_LSHIFT = 0xA0, VK_RSHIFT = 0xA1, VK_LCONTROL = 0xA2, VK_RCONTROL = 0xA3, VK_LMENU = 0xA4, VK_RMENU = 0xA5;

        readonly Native.HookProc _kbProc, _msProc;
        IntPtr _kbHook, _msHook;
        Thread _hookThread, _worker;
        uint _hookThreadId;
        readonly BlockingCollection<Job> _jobs = new BlockingCollection<Job>();
        readonly int _selfPid = Environment.ProcessId;

        // ---- hook-thread state ----
        readonly StringBuilder _buf = new StringBuilder();
        IntPtr _lastHwnd;
        string _proc = "";
        uint _procPid;
        bool _caps, _deadKey;

        // ---- shared ----
        volatile Snapshot _snap = new Snapshot();
        volatile bool _busy, _holdSuspended;
        long _busySince;
        readonly ConcurrentQueue<Native.KBDLLHOOKSTRUCT> _held = new ConcurrentQueue<Native.KBDLLHOOKSTRUCT>();
        volatile UndoInfo _undo;
        volatile Action<int, int> _capture;

        public volatile bool Enabled = true;

        // ---- game macros ----
        public MacroPlayer Player;
        public volatile bool MacrosEnabled = true;
        volatile MacroEntry[] _macros = Array.Empty<MacroEntry>();
        volatile MacroSetSnap[] _macroSets = Array.Empty<MacroSetSnap>();
        readonly HashSet<uint> _down = new HashSet<uint>();       // hook thread only: keys held, to ignore auto-repeat
        readonly HashSet<uint> _swallowUp = new HashSet<uint>();  // hook thread only: trigger keys whose release we also hide
        /// <summary>Raised (on a pool thread) when a facing key flips a macro set: set id, now facing left.</summary>
        public event Action<Guid, bool> FacingChanged;

        public void UpdateMacros(MacroEntry[] entries, MacroSetSnap[] sets) { _macroSets = sets; _macros = entries; }
        public volatile int HotkeyVk, HotkeyMods;
        /// <summary>The program the user is typing in (process name without .exe), for the status bar.</summary>
        public volatile string CurrentProcess = "";

        /// <summary>Raised on the hook thread when the pause/resume hotkey is pressed.</summary>
        public event Action HotkeyPressed;
        /// <summary>Raised on the worker thread after a phrase expanded: phrase id, characters saved.</summary>
        public event Action<Guid, int> Expanded;
        /// <summary>Asks the user for fill-in fields (called on the worker thread; must block). Null result = cancelled.</summary>
        public Func<List<FillField>, string, Dictionary<string, string>> AskFills;

        sealed class Job
        {
            public bool Undo;
            public Entry Entry;
            public string Typed = "";      // the abbreviation as typed
            public int Backspaces;         // characters of it already on screen
            public string Trailing = "";   // swallowed delimiter to put back after the phrase
            public string Resend = "";     // what to type if the expansion is skipped
            public IntPtr Hwnd;
            public string Process;
            public UndoInfo UndoData;
        }

        sealed class UndoInfo { public int Erase; public string Restore; public IntPtr Hwnd; }

        public ExpanderEngine()
        {
            _kbProc = KeyboardProc;
            _msProc = MouseProc;
        }

        public void Start(bool capsLockOn)
        {
            _caps = capsLockOn;
            _worker = new Thread(WorkerLoop) { IsBackground = true, Name = "ComboMaker worker" };
            _worker.SetApartmentState(ApartmentState.STA); // clipboard and UI Automation need STA
            _worker.Start();

            var ready = new ManualResetEventSlim();
            _hookThread = new Thread(() =>
            {
                _hookThreadId = Native.GetCurrentThreadId();
                IntPtr mod = Native.GetModuleHandle(null);
                _kbHook = Native.SetWindowsHookEx(Native.WH_KEYBOARD_LL, _kbProc, mod, 0);
                _msHook = Native.SetWindowsHookEx(Native.WH_MOUSE_LL, _msProc, mod, 0);
                ready.Set();
                while (Native.GetMessage(out var msg, IntPtr.Zero, 0, 0) > 0) { }
                if (_kbHook != IntPtr.Zero) Native.UnhookWindowsHookEx(_kbHook);
                if (_msHook != IntPtr.Zero) Native.UnhookWindowsHookEx(_msHook);
            }) { IsBackground = true, Name = "ComboMaker hook" };
            _hookThread.Start();
            ready.Wait(3000);
        }

        public bool HookOk => _kbHook != IntPtr.Zero;

        public void Update(Snapshot s) { s.Index(); _snap = s; }

        /// <summary>Next key combination pressed goes to <paramref name="cb"/> (vk, modifiers) instead of being typed. Esc gives (0,0).</summary>
        public void BeginCapture(Action<int, int> cb) => _capture = cb;

        public static int CurrentMods()
        {
            int m = 0;
            if (Down(VK_CONTROL)) m |= 1;
            if (Down(VK_MENU)) m |= 2;
            if (Down(VK_SHIFT)) m |= 4;
            if (Down(VK_LWIN) || Down(VK_RWIN)) m |= 8;
            return m;
        }

        static bool Down(int vk) => (Native.GetAsyncKeyState(vk) & 0x8000) != 0;

        static bool IsModifier(uint vk) => vk == VK_SHIFT || vk == VK_CONTROL || vk == VK_MENU || (vk >= VK_LSHIFT && vk <= VK_RMENU)
                                           || vk == VK_LWIN || vk == VK_RWIN || vk == VK_CAPITAL;

        public static bool IsDelimiter(char c) => char.IsWhiteSpace(c) || char.IsPunctuation(c) || char.IsSymbol(c);

        // =====================================================================================
        // Hook thread
        // =====================================================================================

        IntPtr MouseProc(int nCode, IntPtr wParam, IntPtr lParam)
        {
            if (nCode >= 0)
            {
                int m = (int)wParam;
                if (m == Native.WM_LBUTTONDOWN || m == Native.WM_RBUTTONDOWN || m == Native.WM_MBUTTONDOWN || m == Native.WM_XBUTTONDOWN)
                {
                    // The text cursor may have moved: what was typed before no longer sits in front of it.
                    _buf.Clear();
                    _undo = null;
                }
            }
            return Native.CallNextHookEx(_msHook, nCode, wParam, lParam);
        }

        IntPtr KeyboardProc(int nCode, IntPtr wParam, IntPtr lParam)
        {
            if (nCode < 0) return Native.CallNextHookEx(_kbHook, nCode, wParam, lParam);
            try
            {
                var k = Marshal.PtrToStructure<Native.KBDLLHOOKSTRUCT>(lParam);
                if (k.dwExtraInfo == OwnInput) return Native.CallNextHookEx(_kbHook, nCode, wParam, lParam);

                int msg = (int)wParam;
                bool down = msg == Native.WM_KEYDOWN || msg == Native.WM_SYSKEYDOWN;

                // While a phrase is being typed, hold back everything else and replay it afterwards, so nothing lands in the middle.
                if (_busy && !_holdSuspended && k.dwExtraInfo != ReplayInput)
                {
                    if (Environment.TickCount64 - Interlocked.Read(ref _busySince) < 4000) { _held.Enqueue(k); return (IntPtr)1; }
                    _busy = false; // something went wrong: never hold keys for long
                }

                if (!down)
                {
                    _down.Remove(k.vkCode);
                    if (_swallowUp.Remove(k.vkCode)) return (IntPtr)1; // release of a macro trigger key: the game never saw it pressed
                    return Native.CallNextHookEx(_kbHook, nCode, wParam, lParam);
                }
                bool repeat = !_down.Add(k.vkCode);
                if (Handle(k, repeat)) return (IntPtr)1;
            }
            catch { /* never let an exception break the user's keyboard */ }
            return Native.CallNextHookEx(_kbHook, nCode, wParam, lParam);
        }

        /// <summary>Returns true to swallow the key.</summary>
        bool Handle(Native.KBDLLHOOKSTRUCT k, bool repeat)
        {
            uint vk = k.vkCode;
            if (vk == VK_CAPITAL) _caps = !_caps;
            if (IsModifier(vk)) return false;

            int mods = CurrentMods();

            var cap = _capture;
            if (cap != null)
            {
                _capture = null;
                if (vk == VK_ESCAPE && mods == 0) cap(0, 0); else cap((int)vk, mods);
                return true;
            }

            if (HotkeyVk != 0 && vk == HotkeyVk && mods == HotkeyMods)
            {
                _buf.Clear(); _undo = null;
                ThreadPool.QueueUserWorkItem(_ => HotkeyPressed?.Invoke());
                return true;
            }

            IntPtr hwnd = Native.GetForegroundWindow();
            if (hwnd != _lastHwnd)
            {
                _lastHwnd = hwnd;
                _buf.Clear(); _undo = null; _deadKey = false;
                Native.GetWindowThreadProcessId(hwnd, out uint pid);
                if (pid != _procPid) { _procPid = pid; _proc = Native.ProcessName(pid) ?? ""; }
                CurrentProcess = _proc;
            }

            if (!Enabled || _procPid == _selfPid) { _buf.Clear(); _undo = null; return false; }

            if (MacrosEnabled && Player != null && (_macros.Length > 0 || _macroSets.Length > 0))
            {
                foreach (var set in _macroSets)
                {
                    if (set.FacingVk == 0 || set.FacingVk != vk || set.FacingMods != mods || !set.AppliesTo(_proc)) continue;
                    if (!repeat)
                    {
                        set.FacingLeft = !set.FacingLeft;
                        var id = set.Id; bool left = set.FacingLeft;
                        ThreadPool.QueueUserWorkItem(_ => FacingChanged?.Invoke(id, left));
                    }
                    _swallowUp.Add(vk);
                    return true;
                }
                foreach (var m in _macros)
                {
                    if (m.Vk != vk || m.Mods != mods || !m.Set.AppliesTo(_proc)) continue;
                    if (!repeat) Player.Play(m);
                    _buf.Clear(); _undo = null;
                    _swallowUp.Add(vk);
                    return true;
                }
            }

            bool ctrl = (mods & 1) != 0, alt = (mods & 2) != 0, win = (mods & 8) != 0;
            bool altGr = ctrl && alt && Down(VK_RMENU);
            if (win || ((ctrl || alt) && !altGr)) { _buf.Clear(); _undo = null; return false; }

            var snap = _snap;

            if (vk == VK_BACK)
            {
                var u = _undo;
                _undo = null;
                if (u != null && snap.UndoBackspace && u.Hwnd == hwnd)
                {
                    _buf.Clear();
                    Enqueue(new Job { Undo = true, UndoData = u, Hwnd = hwnd, Process = _proc });
                    return true;
                }
                if (_buf.Length > 0) _buf.Length--;
                return false;
            }
            _undo = null;

            string typed;
            if (vk == VK_RETURN) typed = "\n";
            else if (vk == VK_TAB) typed = "\t";
            else if (vk == VK_PACKET) typed = ((char)k.scanCode).ToString(); // on-screen keyboards, voice typing and other tools send characters this way
            else
            {
                typed = Translate(k, hwnd, altGr);
                if (typed == null) { _buf.Clear(); return false; } // arrows, Esc, F-keys, Delete…: the cursor may have moved
                if (typed.Length == 0) return false;
            }

            if (_deadKey) { _deadKey = false; _buf.Clear(); return false; } // accented letter from a dead key: we can't know it, start over

            char c = typed[typed.Length - 1];
            bool delim = IsDelimiter(c);
            string before = _buf.ToString();
            _buf.Append(typed);
            if (_buf.Length > MaxBuffer) _buf.Remove(0, _buf.Length - MaxBuffer);
            string after = _buf.ToString();

            // Longest match wins: an immediate abbreviation ending with this key, or a wait-for-delimiter one ending just before it.
            Entry best = null; int bestStart = -1; bool bestImmediate = false;
            void Try(string text, bool immediate)
            {
                if (text.Length == 0) return;
                if (!snap.ByLast.TryGetValue(char.ToLowerInvariant(text[text.Length - 1]), out var list)) return;
                foreach (var e in list)
                {
                    if (e.Immediate != immediate || e.Abbr.Length > text.Length) continue;
                    if (best != null && e.Abbr.Length <= best.Abbr.Length) continue;
                    if (!text.EndsWith(e.Abbr, e.CaseSensitive ? StringComparison.Ordinal : StringComparison.OrdinalIgnoreCase)) continue;
                    int start = text.Length - e.Abbr.Length;
                    if (snap.WordStart && char.IsLetterOrDigit(e.Abbr[0]) && start > 0 && char.IsLetterOrDigit(text[start - 1])) continue;
                    if (!e.AppliesTo(_proc)) continue;
                    best = e; bestStart = start; bestImmediate = immediate;
                }
            }
            Try(after, true);
            if (delim) Try(before, false);
            if (best == null) return false;

            var job = new Job { Entry = best, Hwnd = hwnd, Process = _proc, Resend = typed };
            if (bestImmediate)
            {
                job.Typed = after.Substring(bestStart);
                job.Backspaces = job.Typed.Length - typed.Length; // the last key is swallowed, so it never reached the app
                _buf.Clear();
            }
            else
            {
                job.Typed = before.Substring(bestStart);
                job.Backspaces = job.Typed.Length;
                job.Trailing = typed;
                _buf.Clear(); _buf.Append(typed);
            }
            Enqueue(job);
            return true;
        }

        void Enqueue(Job j)
        {
            Interlocked.Exchange(ref _busySince, Environment.TickCount64);
            _busy = true;
            _jobs.Add(j);
        }

        /// <summary>The character(s) a key produces with the current layout, "" for none, null for keys that move the cursor or cancel.</summary>
        string Translate(Native.KBDLLHOOKSTRUCT k, IntPtr hwnd, bool altGr)
        {
            var state = new byte[256];
            if (Down(VK_SHIFT)) { state[VK_SHIFT] = 0x80; state[VK_LSHIFT] = 0x80; }
            if (altGr) { state[VK_CONTROL] = 0x80; state[VK_MENU] = 0x80; state[VK_LCONTROL] = 0x80; state[VK_RMENU] = 0x80; }
            if (_caps) state[VK_CAPITAL] = 0x01;
            uint thread = Native.GetWindowThreadProcessId(hwnd, out _);
            IntPtr hkl = Native.GetKeyboardLayout(thread);
            var sb = new StringBuilder(8);
            // Flag 4: don't change the keyboard state, so dead keys keep working in the app.
            int n = Native.ToUnicodeEx(k.vkCode, k.scanCode, state, sb, sb.Capacity, 4, hkl);
            if (n < 0) { _deadKey = true; return ""; }
            if (n == 0) return null;
            string s = sb.ToString(0, Math.Min(n, sb.Length));
            foreach (char ch in s) if (char.IsControl(ch)) return null;
            return s;
        }

        // =====================================================================================
        // Worker thread: does the erasing and typing, away from the hook so the keyboard never stalls.
        // =====================================================================================

        void WorkerLoop()
        {
            foreach (var job in _jobs.GetConsumingEnumerable())
            {
                try
                {
                    if (job.Undo) DoUndo(job);
                    else DoExpand(job);
                }
                catch { }
                finally
                {
                    _holdSuspended = false;
                    if (_jobs.Count == 0) ReleaseHeld();
                }
            }
        }

        void ReleaseHeld()
        {
            _busy = false;
            var list = new List<Native.INPUT>();
            while (_held.TryDequeue(out var k))
            {
                uint flags = (k.flags & 0x80) != 0 ? Native.KEYEVENTF_KEYUP : 0;
                if ((k.flags & 0x1) != 0) flags |= Native.KEYEVENTF_EXTENDEDKEY;
                list.Add(KeyInput((ushort)k.vkCode, (ushort)k.scanCode, flags, ReplayInput));
            }
            if (list.Count > 0) Send(list);
        }

        void DoUndo(Job job)
        {
            var u = job.UndoData;
            var list = new List<Native.INPUT>();
            for (int i = 0; i < u.Erase; i++) AddKey(list, VK_BACK);
            AddText(list, u.Restore);
            Send(list);
        }

        void DoExpand(Job job)
        {
            var e = job.Entry;
            var snap = _snap;

            if (snap.SkipPasswords && IsPasswordField()) { TypeNow(job.Resend); return; }

            if (e.Kind == PhraseKind.Open)
            {
                var erase = new List<Native.INPUT>();
                for (int i = 0; i < job.Backspaces; i++) AddKey(erase, VK_BACK);
                Send(erase);
                OpenTarget(e.Text);
                Expanded?.Invoke(e.PhraseId, 0);
                return;
            }

            // Fill-in fields: ask first, then go back to the app the user was typing in.
            Dictionary<string, string> fills = null;
            var fields = Fields.FillFields(e.Text);
            if (fields.Count > 0)
            {
                var ask = AskFills;
                _holdSuspended = true; // let the user type into the question box
                fills = ask?.Invoke(fields, job.Process);
                _holdSuspended = false;
                if (Native.IsWindow(job.Hwnd)) { Native.SetForegroundWindow(job.Hwnd); Thread.Sleep(150); }
                if (fills == null) { TypeNow(job.Resend); return; }
            }

            string clip = null;
            if (Fields.UsesClipboard(e.Text)) clip = WithRetry(() => Clipboard.ContainsText() ? Clipboard.GetText() : "") ?? "";

            string text = Fields.Resolve(e.Text, DateTime.Now, clip, fills, out int cursor);
            if (snap.AdaptCase && !e.CaseSensitive) text = Fields.AdaptCase(job.Typed, e.Abbr, text);

            // 1. erase the abbreviation
            var pre = new List<Native.INPUT>();
            for (int i = 0; i < job.Backspaces; i++) AddKey(pre, VK_BACK);
            Send(pre);

            // 2. insert the phrase
            bool paste = snap.Insert == InsertMethod.Paste || (snap.Insert == InsertMethod.Auto && (text.Length > 200));
            if (!paste || !PasteText(text)) TypeNow(text);

            // 3. put back the space/punctuation that triggered it, then move the cursor to {cursor}
            var post = new List<Native.INPUT>();
            AddText(post, job.Trailing);
            if (cursor >= 0)
            {
                int back = Elements(text.Substring(cursor)) + Elements(job.Trailing);
                for (int i = 0; i < back; i++) AddKey(post, VK_LEFT, true);
            }
            Send(post);

            if (cursor < 0 && text.IndexOf('\t') < 0)
                _undo = new UndoInfo { Erase = Elements(text) + Elements(job.Trailing), Restore = job.Typed + job.Trailing, Hwnd = job.Hwnd };

            Expanded?.Invoke(e.PhraseId, Math.Max(0, text.Length - job.Typed.Length));
        }

        static int Elements(string s) => string.IsNullOrEmpty(s) ? 0 : new StringInfo(s).LengthInTextElements;

        static void OpenTarget(string target)
        {
            target = Environment.ExpandEnvironmentVariables((target ?? "").Trim());
            if (target.Length == 0) return;
            if (!target.Contains("://") && !target.Contains('\\') && !target.Contains('/') && target.Contains('.') && !target.Contains(' ')
                && !target.EndsWith(".exe", StringComparison.OrdinalIgnoreCase))
                target = "https://" + target; // "able-ware.com" → website
            try { Process.Start(new ProcessStartInfo(target) { UseShellExecute = true }); } catch { }
        }

        static bool IsPasswordField()
        {
            try
            {
                var t = Task.Run(() =>
                {
                    try { return System.Windows.Automation.AutomationElement.FocusedElement?.Current.IsPassword == true; }
                    catch { return false; }
                });
                return t.Wait(300) && t.Result;
            }
            catch { return false; }
        }

        static T WithRetry<T>(Func<T> f)
        {
            for (int i = 0; i < 6; i++)
            {
                try { return f(); } catch { Thread.Sleep(30); }
            }
            return default;
        }

        /// <summary>Puts the text on the clipboard, presses Ctrl+V, then puts back what was there. False if the clipboard was unavailable.</summary>
        bool PasteText(string text)
        {
            DataObject saved = WithRetry(() =>
            {
                var d = new DataObject();
                var cur = Clipboard.GetDataObject();
                if (cur != null)
                    foreach (var f in cur.GetFormats(false))
                    {
                        try { var v = cur.GetData(f); if (v != null) d.SetData(f, v); } catch { }
                    }
                return d;
            });
            if (saved == null) return false;
            bool set = WithRetry(() => { Clipboard.SetDataObject(new DataObject(DataFormats.UnicodeText, text.Replace("\n", "\r\n")), true); return true; });
            if (!set) return false;

            var list = new List<Native.INPUT>();
            bool ctrlDown = Down(VK_CONTROL);
            if (!ctrlDown) list.Add(KeyInput(VK_CONTROL, 0, 0, OwnInput));
            AddKey(list, VK_V);
            if (!ctrlDown) list.Add(KeyInput(VK_CONTROL, 0, Native.KEYEVENTF_KEYUP, OwnInput));
            Send(list);

            Thread.Sleep(350); // let the app read the clipboard before restoring it
            WithRetry(() => { Clipboard.SetDataObject(saved, true); return true; });
            return true;
        }

        void TypeNow(string s)
        {
            var list = new List<Native.INPUT>();
            AddText(list, s);
            Send(list);
        }

        static void AddText(List<Native.INPUT> list, string s)
        {
            if (string.IsNullOrEmpty(s)) return;
            foreach (char ch in s)
            {
                if (ch == '\r') continue;
                if (ch == '\n') { AddKey(list, VK_RETURN); continue; }
                if (ch == '\t') { AddKey(list, VK_TAB); continue; }
                list.Add(KeyInput(0, ch, Native.KEYEVENTF_UNICODE, OwnInput));
                list.Add(KeyInput(0, ch, Native.KEYEVENTF_UNICODE | Native.KEYEVENTF_KEYUP, OwnInput));
            }
        }

        static void AddKey(List<Native.INPUT> list, int vk, bool extended = false)
        {
            uint ext = extended ? Native.KEYEVENTF_EXTENDEDKEY : 0;
            ushort scan = (ushort)Native.MapVirtualKey((uint)vk, 0);
            list.Add(KeyInput((ushort)vk, scan, ext, OwnInput));
            list.Add(KeyInput((ushort)vk, scan, ext | Native.KEYEVENTF_KEYUP, OwnInput));
        }

        static Native.INPUT KeyInput(ushort vk, ushort scan, uint flags, IntPtr tag) => new Native.INPUT
        {
            type = Native.INPUT_KEYBOARD,
            U = new Native.InputUnion { ki = new Native.KEYBDINPUT { wVk = vk, wScan = scan, dwFlags = flags, dwExtraInfo = tag } },
        };

        /// <summary>Sends in small batches: some apps drop keys when flooded.</summary>
        static void Send(List<Native.INPUT> list)
        {
            const int chunk = 40;
            int size = Marshal.SizeOf<Native.INPUT>();
            for (int i = 0; i < list.Count; i += chunk)
            {
                var part = list.GetRange(i, Math.Min(chunk, list.Count - i)).ToArray();
                Native.SendInput((uint)part.Length, part, size);
                if (i + chunk < list.Count) Thread.Sleep(4);
            }
        }

        public void Dispose()
        {
            if (_hookThreadId != 0) Native.PostThreadMessage(_hookThreadId, Native.WM_QUIT, IntPtr.Zero, IntPtr.Zero);
            _jobs.CompleteAdding();
        }
    }
}
