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
using System.Threading;
using System.Windows;
using Forms = System.Windows.Forms;

namespace ComboMaker
{
    public partial class App : Application
    {
        Mutex _mutex;
        ExpanderEngine _engine;
        MainViewModel _vm;
        Forms.NotifyIcon _tray;
        System.Drawing.Icon _iconOn, _iconOff;
        public static bool ExitRequested { get; private set; }

        protected override void OnStartup(StartupEventArgs e)
        {
            // When restarting elevated, wait for the old instance to exit first.
            for (int i = 0; i < e.Args.Length - 1; i++)
                if (e.Args[i] == "--wait" && int.TryParse(e.Args[i + 1], out int pid))
                    try { Process.GetProcessById(pid).WaitForExit(5000); } catch { }

            _mutex = new Mutex(true, "ComboMaker.SingleInstance.v1", out bool created);
            if (!created)
            {
                if (Array.IndexOf(e.Args, Autostart.Flag) >= 0) { Shutdown(); return; } // already running at sign-in: stay quiet
                MessageBox.Show("ComboMaker is already running. Look for its icon in the system tray.", "ComboMaker",
                                MessageBoxButton.OK, MessageBoxImage.Information);
                Shutdown();
                return;
            }

            base.OnStartup(e);
            var settings = SettingsStore.Load();
            Theme.Apply(settings.Theme);

            _engine = new ExpanderEngine();
            _engine.AskFills = AskFills;
            _engine.Start(Forms.Control.IsKeyLocked(Forms.Keys.CapsLock));
            _vm = new MainViewModel(settings, _engine);
            _vm.FacingAnnounce += (set, left) => _tray?.ShowBalloonTip(700, "ComboMaker",
                (set?.Name ?? "Game") + (left ? ": facing left ←" : ": facing right →"), Forms.ToolTipIcon.None);

            Microsoft.Win32.SystemEvents.UserPreferenceChanged += (s, a) =>
            {
                if (settings.Theme == "System") Dispatcher.InvokeAsync(_vm.RefreshTheme);
            };

            var w = new MainWindow(_vm);
            MainWindow = w;
            SetupTray();
            // Whatever way ComboMaker goes away, take its icon out of the tray, so none is left behind.
            SessionEnding += (s, a) => RemoveTray();
            DispatcherUnhandledException += (s, a) => RemoveTray();
            AppDomain.CurrentDomain.UnhandledException += (s, a) => Dispatcher.Invoke(RemoveTray);
            AppDomain.CurrentDomain.ProcessExit += (s, a) =>
            {
                try { if (!Dispatcher.HasShutdownStarted) Dispatcher.Invoke(RemoveTray); } catch { }
            };
            _vm.EngineToggled += on => UpdateTray(on, showTip: true);
            UpdateTray(_vm.EngineEnabled, showTip: false);

            // Launched at sign-in: stay quietly in the tray. Otherwise honour "Start minimized".
            bool fromAutostart = Array.IndexOf(e.Args, Autostart.Flag) >= 0;
            Autostart.RepairPath();
            if (!fromAutostart && !settings.StartMinimized) w.Show();
        }

        /// <summary>Called on the engine's worker thread: shows the fill-in box on the UI thread and waits for it.</summary>
        Dictionary<string, string> AskFills(List<FillField> fields, string process)
        {
            return Dispatcher.Invoke(() =>
            {
                var win = new FillWindow(fields, string.IsNullOrEmpty(process) ? null : process + ".exe");
                return win.ShowDialog() == true ? win.Result : null;
            });
        }

        void SetupTray()
        {
            _iconOn = IconHelper.MakeIcon(true);
            _iconOff = IconHelper.MakeIcon(false);
            var menu = new Forms.ContextMenuStrip();
            menu.Items.Add("Open ComboMaker", null, (s, e) => ShowMain());
            var toggle = new Forms.ToolStripMenuItem("Expanding") { CheckOnClick = false };
            toggle.Click += (s, e) => _vm.EngineEnabled = !_vm.EngineEnabled;
            menu.Items.Add(toggle);
            menu.Items.Add("New phrase…", null, (s, e) => { ShowMain(); (MainWindow as MainWindow)?.NewPhrase(); });
            menu.Items.Add(new Forms.ToolStripSeparator());
            menu.Items.Add("Exit", null, (s, e) => ExitApp());
            menu.Opening += (s, e) => toggle.Checked = _vm.EngineEnabled;

            _tray = new Forms.NotifyIcon { Icon = _iconOn, Text = "ComboMaker", Visible = true, ContextMenuStrip = menu };
            _tray.MouseClick += (s, e) => { if (e.Button == Forms.MouseButtons.Left) ShowMain(); };
        }

        void UpdateTray(bool on, bool showTip)
        {
            if (_tray == null) return;
            _tray.Icon = on ? _iconOn : _iconOff;
            _tray.Text = on ? "ComboMaker: expanding" : "ComboMaker: paused";
            if (showTip && (MainWindow == null || !MainWindow.IsActive))
                _tray.ShowBalloonTip(900, "ComboMaker", on ? "On again: phrases and game macros work" : "Paused: no phrases or game macros until you turn it back on", Forms.ToolTipIcon.None);
        }

        public void ShowMain()
        {
            var w = MainWindow;
            if (w == null) return;
            w.Show();
            if (w.WindowState == WindowState.Minimized) w.WindowState = WindowState.Normal;
            w.Activate();
        }

        public void ExitApp()
        {
            ExitRequested = true;
            Shutdown();
        }

        public void RestartElevated()
        {
            try
            {
                Process.Start(new ProcessStartInfo
                {
                    FileName = Environment.ProcessPath,
                    Arguments = "--wait " + Environment.ProcessId,
                    UseShellExecute = true,
                    Verb = "runas",
                });
            }
            catch (System.ComponentModel.Win32Exception) { return; } // UAC prompt cancelled
            ExitApp();
        }

        /// <summary>
        /// Takes the icon out of the tray. Windows leaves an icon behind (until the mouse passes over it) if the app
        /// that made it ends without doing this, so it's called on every way out: Exit, signing out or shutting down,
        /// and a crash.
        /// </summary>
        void RemoveTray()
        {
            var t = _tray;
            _tray = null;
            if (t == null) return;
            try { t.Visible = false; t.Dispose(); } catch { }
        }

        protected override void OnExit(ExitEventArgs e)
        {
            try { _vm?.SaveNow(); } catch { }
            _engine?.Dispose();
            RemoveTray();
            try { _mutex?.ReleaseMutex(); } catch { }
            base.OnExit(e);
        }
    }
}
