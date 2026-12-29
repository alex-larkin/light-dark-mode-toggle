// Written by Claude (Claude Sonnet 5.6) on 29 Dec, 2026, for Alex Larkin.
// Copyright © 2026 SIL Global
// SPDX-License-Identifier: MIT

using System;
using System.Diagnostics;
using System.IO;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows.Interop;
using System.Windows.Threading;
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
        private const string WindowMutex = @"Local\LightDarkToggle.Window";
        private const string WindowMarker = "LightDarkToggle.SetupWindow";

        // MessageBox styles. Every box also asks to come to the front.
        private const uint OkOnly = 0x0; // MB_OK
        private const uint YesOrNo = 0x4; // MB_YESNO
        private const uint ErrorIcon = 0x10; // MB_ICONERROR
        private const uint QuestionIcon = 0x20; // MB_ICONQUESTION
        private const uint InformationIcon = 0x40; // MB_ICONINFORMATION
        private const uint SecondButtonIsDefault = 0x100; // MB_DEFBUTTON2
        private const uint SetForeground = 0x10000; // MB_SETFOREGROUND
        private const int Yes = 6; // IDYES

        private const int Failed = 1;
        private const int BadArguments = 2;

        private static readonly TimeSpan FirstProcessWait = TimeSpan.FromSeconds(30);
        private static readonly TimeSpan OpeningWait = TimeSpan.FromSeconds(10);
        private static readonly TimeSpan TurnWait = TimeSpan.FromSeconds(10);
        // Windows gives an app little time to answer when signing out.
        private static readonly TimeSpan SignOutWait = TimeSpan.FromSeconds(1);

        [STAThread]
        private static int Main(string[] args)
        {
            var command = CommandLine.Parse(args);
            switch (command.Kind)
            {
                case CommandKind.Window:
                    return OpenSetup();
                case CommandKind.Toggle:
                    return Toggle();
                case CommandKind.Install:
                    return Install();
                case CommandKind.Uninstall:
                    return StartUninstall(command.Quiet);
                case CommandKind.FinishUninstall:
                    return FinishUninstall(command.ProcessId, command.Quiet);
                default:
                    return BadArguments;
            }
        }

        private static int Toggle()
        {
            var log = FileLog.ForCurrentUser();
            try
            {
                var registry = new WindowsRegistry();
                var theme = new WindowsTheme(registry, new SettingsBroadcaster());
                var applier = new AccentApplier(theme, new OriginalThemeStore(registry));
                var settingsPath = InstallPaths.SettingsPathForCurrentUser();
                return InTurn(log, () => ToggleCommand.Run(theme, applier, settingsPath, log), TurnWait) ? 0 : Failed;
            }
            catch (Exception e)
            {
                log.Error("Could not switch the mode.", e);
                Show(Text.Get("error_toggle_failed"), ErrorIcon);
                return Failed;
            }
        }

        // Always quiet, so failures only go to the log.
        private static int Install()
        {
            var log = FileLog.ForCurrentUser();
            try
            {
                var paths = InstallPaths.ForCurrentUser();
                var registry = new WindowsRegistry();
                var theme = new WindowsTheme(registry, new SettingsBroadcaster());
                var installer = NewInstaller(paths, registry, theme, log);
                var installed = false;
                var ran = InTurn(log, () => installed = QuietInstall.Run(
                    installer, HotKeyProbe.ForCurrentUser(), paths, theme, RunningVersion, RunningExe, log), TurnWait);
                return ran && installed ? 0 : Failed;
            }
            catch (Exception e)
            {
                log.Error("Could not install.", e);
                return Failed;
            }
        }

        private static int OpenSetup()
        {
            var log = FileLog.ForCurrentUser();
            try
            {
                var paths = InstallPaths.ForCurrentUser();
                var registry = new WindowsRegistry();
                var theme = new WindowsTheme(registry, new SettingsBroadcaster());
                var installer = NewInstaller(paths, registry, theme, log);

                // An older copy only hands over. The installed exe itself is never "older" than what is
                // installed, whatever the entry says, so it cannot keep starting itself.
                if (installer.State(RunningVersion) == InstallState.RunningIsOlder
                    && !string.Equals(RunningExe, paths.ExePath, StringComparison.OrdinalIgnoreCase))
                {
                    Show(Text.Get("message_newer_installed"), OkOnly | InformationIcon);
                    using var installed = Process.Start(
                        new ProcessStartInfo(paths.ExePath, "--settings") { UseShellExecute = false });
                    return 0;
                }

                using var only = SingleWindow.TryClaim(WindowMutex);
                if (only == null)
                {
                    if (!SingleWindow.BringForward(WindowMarker, OpeningWait))
                    {
                        log.Error("A window is already open, but it could not be brought to the front.");
                    }

                    return 0;
                }

                return ShowSetup(log, paths, registry, theme, installer);
            }
            catch (Exception e)
            {
                log.Error("Could not open the window.", e);
                Show(Text.Get("error_window_failed"), ErrorIcon);
                return Failed;
            }
        }

        // Everything that needs WPF, which a toggle must not load.
        [MethodImpl(MethodImplOptions.NoInlining)]
        private static int ShowSetup(
            ILog log, InstallPaths paths, IRegistry registry, WindowsTheme theme, Installer installer)
        {
            var model = new SetupViewModel(
                installer, HotKeyProbe.ForCurrentUser(), paths, theme, new OriginalThemeStore(registry),
                RunningVersion, RunningExe, log, action => InTurn(log, action, TurnWait),
                action => InTurn(log, action, SignOutWait));
            var window = new SetupWindow(model) { StartUninstall = () => HandOffUninstall(log, quiet: false) };
            window.SourceInitialized += (_, __) =>
                SingleWindow.Mark(new WindowInteropHelper(window).Handle, WindowMarker);
            window.Closing += (_, __) =>
                SingleWindow.Unmark(new WindowInteropHelper(window).Handle, WindowMarker);

            var dispatcher = Dispatcher.CurrentDispatcher;
            var fault = new WindowFault(
                log,
                later: action => dispatcher.BeginInvoke(action),
                // With no handle left, as when the window has closed, the box stands alone.
                tell: () => Show(Text.Get("error_window_failed"), ErrorIcon, new WindowInteropHelper(window).Handle),
                close: window.Close,
                finish: model.Closing,
                shutdown: dispatcher.InvokeShutdown);
            dispatcher.UnhandledException += (_, e) =>
            {
                e.Handled = true;
                fault.Handle(e.Exception);
            };

            window.ShowDialog();
            fault.TellIfOwed();
            return fault.Happened ? Failed : 0;
        }

        private static int StartUninstall(bool quiet)
        {
            var log = FileLog.ForCurrentUser();
            try
            {
                if (!quiet
                    && Show(Text.Get("confirm_uninstall"), YesOrNo | QuestionIcon | SecondButtonIsDefault) != Yes)
                {
                    return Failed;
                }
            }
            catch (Exception e)
            {
                log.Error("Could not ask about uninstalling.", e);
                return Failed;
            }

            return HandOffUninstall(log, quiet) ? 0 : Failed;
        }

        // A running exe cannot delete itself, so a copy in the temporary folder does the work, once this
        // process has ended.
        private static bool HandOffUninstall(ILog log, bool quiet)
        {
            try
            {
                var temporary = Path.GetTempPath();
                var copy = Path.Combine(temporary, $"LightDarkToggle-uninstall-{Guid.NewGuid():N}.exe");
                File.Copy(RunningExe, copy);

                var arguments = $"--finish-uninstall {Process.GetCurrentProcess().Id}";
                using var started = Process.Start(new ProcessStartInfo(copy, quiet ? arguments + " --quiet" : arguments)
                {
                    UseShellExecute = false,
                    // Its working directory must not be the folder it is about to remove.
                    WorkingDirectory = temporary,
                });
                return true;
            }
            catch (Exception e)
            {
                log.Error("Could not start uninstalling.", e);
                if (!quiet)
                {
                    Show(Text.Get("error_uninstall_failed"), ErrorIcon);
                }

                return false;
            }
        }

        private static int FinishUninstall(int firstProcess, bool quiet)
        {
            var log = FileLog.ForCurrentUser();
            string problem;
            try
            {
                WaitForExit(firstProcess, log);
                var registry = new WindowsRegistry();
                var theme = new WindowsTheme(registry, new SettingsBroadcaster());
                var installer = NewInstaller(InstallPaths.ForCurrentUser(), registry, theme, log);
                var result = default(UninstallResult);
                var ran = InTurn(log, () => result = installer.Uninstall(), TurnWait);
                if (ran && result == UninstallResult.Finished)
                {
                    if (!quiet)
                    {
                        Show(Text.Get("message_uninstalled"), OkOnly | InformationIcon);
                    }

                    return 0;
                }

                problem = !ran ? "error_uninstall_failed"
                    : result == UninstallResult.AppRemains ? "error_uninstall_incomplete"
                    : "error_uninstall_colors";
            }
            catch (InstallException e)
            {
                log.Error("Could not uninstall.", e);
                problem = e.StringId;
            }
            catch (Exception e)
            {
                log.Error("Could not uninstall.", e);
                problem = "error_uninstall_failed";
            }

            if (!quiet)
            {
                Show(Text.Get(problem), ErrorIcon);
            }

            return Failed;
        }

        private static void WaitForExit(int processId, ILog log)
        {
            try
            {
                using var process = Process.GetProcessById(processId);
                process.WaitForExit((int)FirstProcessWait.TotalMilliseconds);
            }
            catch (ArgumentException)
            {
                // It has already exited.
            }
            catch (Exception e)
            {
                // Uninstalling checks for itself whether the exe is free.
                log.Error("Could not wait for the first process.", e);
            }
        }

        // Runs the action while no toggle, install or uninstall is running. False, without running it, if
        // one still was after the wait.
        private static bool InTurn(ILog log, Action action, TimeSpan wait)
        {
            using var mutex = new Mutex(false, ToggleMutex);
            try
            {
                if (!mutex.WaitOne(wait))
                {
                    log.Error("Light Dark Toggle was still busy, so this did nothing.");
                    return false;
                }
            }
            catch (AbandonedMutexException)
            {
                // The earlier process died; the mutex is now ours.
            }

            try
            {
                action();
                return true;
            }
            finally
            {
                mutex.ReleaseMutex();
            }
        }

        private static Installer NewInstaller(InstallPaths paths, IRegistry registry, WindowsTheme theme, ILog log) =>
            new Installer(paths, registry, new ShellShortcuts(), theme, WriteIcon, RunningVersion, log);

        // Drawing the icon loads WPF, which a toggle must not.
        [MethodImpl(MethodImplOptions.NoInlining)]
        private static void WriteIcon(string path, Rgb color) => IconWriter.Write(path, color);

        private static Version RunningVersion => typeof(Program).Assembly.GetName().Version;

        private static string RunningExe => typeof(Program).Assembly.Location;

        private static int Show(string text, uint style, IntPtr owner = default)
        {
            var title = typeof(Program).Assembly.GetCustomAttribute<AssemblyProductAttribute>().Product;
            return MessageBox(owner, text, title, style | SetForeground);
        }

        [DllImport("user32.dll", EntryPoint = "MessageBoxW", CharSet = CharSet.Unicode)]
        private static extern int MessageBox(IntPtr owner, string text, string caption, uint type);
    }
}
