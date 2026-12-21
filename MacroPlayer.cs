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
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading;
using Nefarius.ViGEm.Client;
using Nefarius.ViGEm.Client.Targets;
using Nefarius.ViGEm.Client.Targets.Xbox360;

namespace ComboMaker
{
    /// <summary>A macro set copied out for the hook and player threads.</summary>
    public sealed class MacroSetSnap
    {
        public Guid Id;
        public MacroOutput Output;
        public PadDirections Dirs;
        public bool PassThrough;
        /// <summary>Changed straight from the hook thread when the facing key is pressed.</summary>
        public volatile bool FacingLeft;
        public int FacingVk, FacingMods;
        public AppScope Scope;
        public HashSet<string> Apps;
        public Dictionary<string, string> Pad = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        public Dictionary<string, int> Keys = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
        public int Up, Down, Left, Right;

        public bool AppliesTo(string process)
        {
            if (Scope == AppScope.AllApps) return true;
            bool listed = Apps.Contains(process ?? "");
            return Scope == AppScope.OnlyIn ? listed : !listed;
        }
    }

    public sealed class MacroEntry
    {
        public Guid Id;
        public string Name;
        public int Vk, Mods;
        public List<MacroStep> Steps, Mirrored;
        public MacroSetSnap Set;
    }

    /// <summary>
    /// Plays macros frame by frame (1/60 s) into a virtual Xbox 360 controller (ViGEmBus) or as keyboard keys
    /// (scan codes, which DirectInput games and emulators read). Optionally copies the real controller through.
    /// </summary>
    public sealed class MacroPlayer : IDisposable
    {
        public const double FrameMs = 1000.0 / 60.0;
        static readonly IntPtr OwnInput = (IntPtr)0x50484B31; // same tag as the text engine, so the hook ignores it

        readonly BlockingCollection<MacroEntry> _queue = new BlockingCollection<MacroEntry>();
        readonly Thread _thread;
        Thread _passThread;
        volatile bool _passRun;

        ViGEmClient _client;
        IXbox360Controller _pad;
        readonly object _padLock = new object();

        // overlay the macro puts on top of the real controller
        volatile bool _overlayActive;
        ushort _ovButtons; byte _ovLT, _ovRT; int _ovDir = 5; PadDirections _ovDirs;

        public volatile bool Playing;
        public string LastError { get; private set; }
        public string PadError { get; private set; }
        public bool PadReady => _pad != null;
        public event Action<Guid> Played;

        public MacroPlayer()
        {
            _thread = new Thread(Loop) { IsBackground = true, Name = "ComboMaker macros", Priority = ThreadPriority.AboveNormal };
            _thread.Start();
        }

        /// <summary>Queue a macro; ignored if one is already playing (so a held key can't stack moves).</summary>
        public bool Play(MacroEntry m)
        {
            if (Playing || _queue.Count > 0) return false;
            _queue.Add(m);
            return true;
        }

        // ---------------- virtual controller ----------------

        /// <summary>Creates or removes the virtual pad. Returns an error text, or null when fine.</summary>
        public string SetPad(bool needed, bool passThrough)
        {
            lock (_padLock)
            {
                if (needed && _pad == null)
                {
                    try
                    {
                        _client = new ViGEmClient();
                        _pad = _client.CreateXbox360Controller();
                        _pad.AutoSubmitReport = false;
                        _pad.Connect();
                        PadError = null;
                        _padSlot = FindSlot();
                    }
                    catch (Exception ex)
                    {
                        PadError = ex.GetType().Name.Contains("BusNotFound") || ex.Message.Contains("not found", StringComparison.OrdinalIgnoreCase)
                            ? "The free ViGEmBus driver isn't installed, so the virtual controller can't be created." : ex.Message;
                        ClosePad();
                    }
                }
                else if (!needed && _pad != null) ClosePad();
            }

            bool wantPass = needed && passThrough && _pad != null;
            if (wantPass && _passThread == null)
            {
                _passRun = true;
                _passThread = new Thread(PassLoop) { IsBackground = true, Name = "ComboMaker pad pass-through", Priority = ThreadPriority.AboveNormal };
                _passThread.Start();
            }
            else if (!wantPass && _passThread != null)
            {
                _passRun = false;
                _passThread.Join(500);
                _passThread = null;
            }
            return PadError;
        }

        void ClosePad()
        {
            try { _pad?.Disconnect(); } catch { }
            try { _client?.Dispose(); } catch { }
            _pad = null; _client = null; _padSlot = -1;
        }

        int _padSlot = -1;
        public int PadIndex => _pad == null ? -1 : _padSlot;

        /// <summary>
        /// Finds which XInput slot (player 1-4) the virtual pad got. ViGEm's own user index can be wrong when other
        /// controllers are connected, so nudge the left trigger to 1/255 (far below any game's dead zone) and look for it.
        /// </summary>
        int FindSlot()
        {
            for (int attempt = 0; attempt < 40; attempt++)
            {
                try { _pad.SetSliderValue(Xbox360Slider.LeftTrigger, 1); _pad.SubmitReport(); } catch { return -1; }
                Thread.Sleep(25);
                for (uint i = 0; i < 4; i++)
                    if (Native.XInputGetState(i, out var st) == 0 && st.Gamepad.bLeftTrigger == 1 && st.Gamepad.wButtons == 0)
                    {
                        try { _pad.SetSliderValue(Xbox360Slider.LeftTrigger, 0); _pad.SubmitReport(); } catch { }
                        return (int)i;
                    }
            }
            try { _pad.SetSliderValue(Xbox360Slider.LeftTrigger, 0); _pad.SubmitReport(); return _pad.UserIndex; } catch { return -1; }
        }

        static readonly Dictionary<string, ushort> PadBits = new Dictionary<string, ushort>(StringComparer.OrdinalIgnoreCase)
        {
            ["A"] = 0x1000, ["B"] = 0x2000, ["X"] = 0x4000, ["Y"] = 0x8000, ["LB"] = 0x0100, ["RB"] = 0x0200,
            ["Back"] = 0x0020, ["Start"] = 0x0010, ["LS"] = 0x0040, ["RS"] = 0x0080,
        };
        public static readonly string[] PadNames = { "A", "B", "X", "Y", "LB", "RB", "LT", "RT", "Back", "Start", "LS", "RS" };

        static ushort DirBits(int dir) => dir switch
        {
            8 => 0x1, 2 => 0x2, 4 => 0x4, 6 => 0x8, 9 => 0x9, 7 => 0x5, 3 => 0xA, 1 => 0x6, _ => 0,
        };

        static (short x, short y) DirStick(int dir) => dir switch
        {
            8 => (0, 32767), 2 => (0, -32768), 4 => (-32768, 0), 6 => (32767, 0),
            9 => (23170, 23170), 7 => (-23170, 23170), 3 => (23170, -23170), 1 => (-23170, -23170), _ => (0, 0),
        };

        void SubmitPad(ushort buttons, byte lt, byte rt, short lx, short ly, short rx, short ry)
        {
            lock (_padLock)
            {
                if (_pad == null) return;
                try
                {
                    _pad.SetButtonsFull(buttons);
                    _pad.SetSliderValue(Xbox360Slider.LeftTrigger, lt);
                    _pad.SetSliderValue(Xbox360Slider.RightTrigger, rt);
                    _pad.SetAxisValue(Xbox360Axis.LeftThumbX, lx);
                    _pad.SetAxisValue(Xbox360Axis.LeftThumbY, ly);
                    _pad.SetAxisValue(Xbox360Axis.RightThumbX, rx);
                    _pad.SetAxisValue(Xbox360Axis.RightThumbY, ry);
                    _pad.SubmitReport();
                }
                catch (Exception ex) { LastError = ex.Message; }
            }
        }

        /// <summary>Copies the first real XInput controller into the virtual one about 1000 times a second, adding the macro on top.</summary>
        void PassLoop()
        {
            Native.timeBeginPeriod(1);
            try
            {
                var last = default(Native.XINPUT_GAMEPAD);
                bool lastOverlay = false;
                while (_passRun)
                {
                    int self = PadIndex;
                    var g = default(Native.XINPUT_GAMEPAD);
                    for (uint i = 0; i < 4; i++)
                    {
                        if (i == self) continue;
                        if (Native.XInputGetState(i, out var st) == 0) { g = st.Gamepad; break; }
                    }
                    bool ov = _overlayActive;
                    if (ov)
                    {
                        // The macro decides the direction; buttons add to what you're pressing.
                        g.wButtons = (ushort)((g.wButtons & ~0x000F) | _ovButtons);
                        if (_ovDirs == PadDirections.DPad) g.wButtons |= DirBits(_ovDir);
                        else { var (x, y) = DirStick(_ovDir); g.sThumbLX = x; g.sThumbLY = y; }
                        if (_ovDirs == PadDirections.DPad) { g.sThumbLX = 0; g.sThumbLY = 0; }
                        g.bLeftTrigger = Math.Max(g.bLeftTrigger, _ovLT);
                        g.bRightTrigger = Math.Max(g.bRightTrigger, _ovRT);
                    }
                    if (ov != lastOverlay || !g.Equals(last))
                    {
                        SubmitPad(g.wButtons, g.bLeftTrigger, g.bRightTrigger, g.sThumbLX, g.sThumbLY, g.sThumbRX, g.sThumbRY);
                        last = g; lastOverlay = ov;
                    }
                    Thread.Sleep(1);
                }
            }
            finally { Native.timeEndPeriod(1); }
        }

        // ---------------- playback ----------------

        void Loop()
        {
            foreach (var m in _queue.GetConsumingEnumerable())
            {
                Playing = true;
                Native.timeBeginPeriod(1);
                try { Run(m); LastError = null; }
                catch (Exception ex) { LastError = ex.ToString(); }
                finally
                {
                    Native.timeEndPeriod(1);
                    Playing = false;
                }
                Played?.Invoke(m.Id);
            }
        }

        void Run(MacroEntry m)
        {
            var set = m.Set;
            var steps = set.FacingLeft ? m.Mirrored : m.Steps;
            var held = new HashSet<int>();
            var sw = Stopwatch.StartNew();
            double t = 0;
            try
            {
                foreach (var step in steps)
                {
                    Apply(set, step, held);
                    t += step.Frames * FrameMs;
                    WaitUntil(sw, t);
                }
            }
            finally
            {
                Apply(set, new MacroStep(), held); // let go of everything
            }
        }

        static void WaitUntil(Stopwatch sw, double ms)
        {
            while (true)
            {
                double left = ms - sw.Elapsed.TotalMilliseconds;
                if (left <= 0) return;
                if (left > 2) Thread.Sleep(1); else Thread.SpinWait(200);
            }
        }

        void Apply(MacroSetSnap set, MacroStep step, HashSet<int> held)
        {
            if (set.Output == MacroOutput.Controller)
            {
                ushort b = 0; byte lt = 0, rt = 0;
                foreach (var name in step.Buttons)
                {
                    if (!set.Pad.TryGetValue(name, out var pad)) continue;
                    if (pad.Equals("LT", StringComparison.OrdinalIgnoreCase)) lt = 255;
                    else if (pad.Equals("RT", StringComparison.OrdinalIgnoreCase)) rt = 255;
                    else if (PadBits.TryGetValue(pad, out var bit)) b |= bit;
                }
                bool neutralEnd = step.Dir == 5 && step.Buttons.Count == 0;
                if (_passThread != null)
                {
                    _ovButtons = b; _ovLT = lt; _ovRT = rt; _ovDir = step.Dir; _ovDirs = set.Dirs;
                    _overlayActive = !(neutralEnd && step.Frames == 0); // the final "let go" step hands control back to the real pad
                    return;
                }
                if (set.Dirs == PadDirections.DPad) SubmitPad((ushort)(b | DirBits(step.Dir)), lt, rt, 0, 0, 0, 0);
                else { var (x, y) = DirStick(step.Dir); SubmitPad(b, lt, rt, x, y, 0, 0); }
            }
            else
            {
                var want = new HashSet<int>();
                int d = step.Dir;
                if (d == 7 || d == 8 || d == 9) want.Add(set.Up);
                if (d == 1 || d == 2 || d == 3) want.Add(set.Down);
                if (d == 1 || d == 4 || d == 7) want.Add(set.Left);
                if (d == 3 || d == 6 || d == 9) want.Add(set.Right);
                foreach (var name in step.Buttons) if (set.Keys.TryGetValue(name, out int vk) && vk != 0) want.Add(vk);
                want.Remove(0);
                var list = new List<Native.INPUT>();
                foreach (var vk in held.Where(k => !want.Contains(k)).ToList()) { list.Add(ScanKey(vk, true)); held.Remove(vk); }
                foreach (var vk in want.Where(k => !held.Contains(k)).ToList()) { list.Add(ScanKey(vk, false)); held.Add(vk); }
                if (list.Count > 0) Native.SendInput((uint)list.Count, list.ToArray(), Marshal.SizeOf<Native.INPUT>());
            }
        }

        static bool IsExtended(int vk) => vk is 0x21 or 0x22 or 0x23 or 0x24 or 0x25 or 0x26 or 0x27 or 0x28 or 0x2D or 0x2E or 0xA3 or 0xA5 or 0x6F or 0x5B or 0x5C;

        static Native.INPUT ScanKey(int vk, bool up)
        {
            ushort scan = (ushort)(Native.MapVirtualKey((uint)vk, 0) & 0xFF);
            uint flags = Native.KEYEVENTF_SCANCODE | (up ? Native.KEYEVENTF_KEYUP : 0) | (IsExtended(vk) ? Native.KEYEVENTF_EXTENDEDKEY : 0);
            return new Native.INPUT
            {
                type = Native.INPUT_KEYBOARD,
                U = new Native.InputUnion { ki = new Native.KEYBDINPUT { wVk = (ushort)vk, wScan = scan, dwFlags = flags, dwExtraInfo = OwnInput } },
            };
        }

        public void Dispose()
        {
            _queue.CompleteAdding();
            _passRun = false;
            lock (_padLock) ClosePad();
        }
    }
}
