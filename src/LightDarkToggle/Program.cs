// Written by Claude (Claude Sonnet 5.6) on 28 Dec, 2026, for Alex Larkin.
// Copyright © 2026 SIL Global
// SPDX-License-Identifier: MIT

using System;
using System.IO;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Threading;
using LightDarkToggle.Core;
using LightDarkToggle.Platform;
using LightDarkToggle.UI;

namespace LightDarkToggle
{
    // Deliberately not a System.Windows.Application: one path through Main must never load WPF.
    // Keep any WPF call in its own [MethodImpl(MethodImplOptions.NoInlining)] method.
    internal static class Program
    {
        private const string ToggleMutex = @"Local\LightDarkToggle.Toggle";
        private const uint ErrorIcon = 0x10; // MB_ICONERROR, with only an OK button

        [STAThread]
        private static int Main(string[] args)
        {
            return args.Length == 1 && args[0] == "--toggle" ? Toggle() : 0;
        }

        private static int Toggle()
        {
            var log = FileLog.ForCurrentUser();
            try
            {
                return ToggleInTurn(log) ? 0 : 1;
            }
            catch (Exception e)
            {
                log.Error("Could not switch the mode.", e);
                var title = typeof(Program).Assembly.GetCustomAttribute<AssemblyProductAttribute>().Product;
                MessageBox(IntPtr.Zero, Text.Get("error_toggle_failed"), title, ErrorIcon);
                return 1;
            }
        }

        // False if an earlier toggle was still running after the wait.
        private static bool ToggleInTurn(ILog log)
        {
            using var mutex = new Mutex(false, ToggleMutex);
            try
            {
                if (!mutex.WaitOne(TimeSpan.FromSeconds(10)))
                {
                    log.Error("Another toggle was still running, so this one did nothing.");
                    return false;
                }
            }
            catch (AbandonedMutexException)
            {
                // The earlier toggle died; the mutex is now ours.
            }

            try
            {
                var registry = new WindowsRegistry();
                var theme = new WindowsTheme(registry, new SettingsBroadcaster());
                var applier = new AccentApplier(theme, new OriginalThemeStore(registry));
                var settingsPath = Path.Combine(
                    Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
                    "LightDarkToggle",
                    "settings.yaml");
                ToggleCommand.Run(theme, applier, settingsPath, log);
                return true;
            }
            finally
            {
                mutex.ReleaseMutex();
            }
        }

        [DllImport("user32.dll", EntryPoint = "MessageBoxW", CharSet = CharSet.Unicode)]
        private static extern int MessageBox(IntPtr owner, string text, string caption, uint type);
    }
}
