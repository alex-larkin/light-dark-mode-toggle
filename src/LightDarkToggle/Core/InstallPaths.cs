// Written by Claude (Claude Sonnet 5.6) on 29 Dec, 2026, for Alex Larkin.
// Copyright © 2026 SIL Global
// SPDX-License-Identifier: MIT

using System;
using System.IO;

namespace LightDarkToggle.Core
{
    /// <summary>Every place the app puts a file. The installer touches nothing outside these.</summary>
    public sealed class InstallPaths
    {
        private const string AppFolder = "LightDarkToggle";
        private const string ExeName = "LightDarkToggle.exe";
        private const string ToggleName = "Light Dark Toggle.lnk";
        private const string SettingsName = "Light Dark Toggle Settings.lnk";

        private InstallPaths(string local, string roaming, string startMenu, string desktop, string temporary)
        {
            ProgramFolder = Path.Combine(local, "Programs", AppFolder);
            ExePath = Path.Combine(ProgramFolder, ExeName);
            SettingsFolder = SettingsFolderIn(roaming);
            SettingsPath = SettingsFileIn(SettingsFolder);
            DataFolder = DataFolderIn(local);
            LogPath = LogFileIn(DataFolder);
            ToggleIcon = Path.Combine(DataFolder, "icon.ico");
            ToggleShortcut = Path.Combine(startMenu, ToggleName);
            SettingsShortcut = Path.Combine(startMenu, SettingsName);
            DesktopShortcut = Path.Combine(desktop, ToggleName);
            TemporaryFolder = Path.Combine(temporary, AppFolder);
        }

        /// <summary>Holds only the installed exe.</summary>
        public string ProgramFolder { get; }

        public string ExePath { get; }

        public string SettingsFolder { get; }

        public string SettingsPath { get; }

        /// <summary>Icons, the log and the PDF guides.</summary>
        public string DataFolder { get; }

        public string LogPath { get; }

        /// <summary>
        /// The icon of the Start menu toggle entry. Its name never changes, so that a new color leaves the
        /// entry, and with it the shortcut keys, alone.
        /// </summary>
        public string ToggleIcon { get; }

        /// <summary>In the Start menu; it owns the shortcut keys.</summary>
        public string ToggleShortcut { get; }

        public string SettingsShortcut { get; }

        public string DesktopShortcut { get; }

        /// <summary>Holds a guide opened before the app is installed. Uninstalling leaves it.</summary>
        public string TemporaryFolder { get; }

        public static InstallPaths ForCurrentUser() => new InstallPaths(
            Folder(AskWindows, Environment.SpecialFolder.LocalApplicationData),
            Folder(AskWindows, Environment.SpecialFolder.ApplicationData),
            Folder(AskWindows, Environment.SpecialFolder.Programs),
            Folder(AskWindows, Environment.SpecialFolder.DesktopDirectory),
            Path.GetTempPath());

        /// <summary><see cref="LogPath"/> alone, so that no other folder can get in the way.</summary>
        public static string LogPathForCurrentUser() => LogPathFor(AskWindows);

        /// <summary><see cref="SettingsPath"/> alone, so that no other folder can get in the way.</summary>
        public static string SettingsPathForCurrentUser() => SettingsPathFor(AskWindows);

        /// <param name="ask">Says where a Windows folder is; empty if it cannot.</param>
        public static string LogPathFor(Func<Environment.SpecialFolder, string> ask) =>
            LogFileIn(DataFolderIn(Folder(ask, Environment.SpecialFolder.LocalApplicationData)));

        /// <param name="ask">Says where a Windows folder is; empty if it cannot.</param>
        public static string SettingsPathFor(Func<Environment.SpecialFolder, string> ask) =>
            SettingsFileIn(SettingsFolderIn(Folder(ask, Environment.SpecialFolder.ApplicationData)));

        /// <summary>The same layout inside one folder, for tests.</summary>
        public static InstallPaths Under(string root) => new InstallPaths(
            Path.Combine(root, "LocalAppData"),
            Path.Combine(root, "AppData"),
            Path.Combine(root, "Start Menu", "Programs"),
            Path.Combine(root, "Desktop"),
            Path.Combine(root, "Temp"));

        private static string DataFolderIn(string local) => Path.Combine(local, AppFolder);

        private static string LogFileIn(string dataFolder) => Path.Combine(dataFolder, "log.txt");

        private static string SettingsFolderIn(string roaming) => Path.Combine(roaming, AppFolder);

        private static string SettingsFileIn(string settingsFolder) => Path.Combine(settingsFolder, "settings.yaml");

        private static string AskWindows(Environment.SpecialFolder folder) =>
            Environment.GetFolderPath(folder, Environment.SpecialFolderOption.DoNotVerify);

        // An empty answer would turn every path built on it into a relative one.
        private static string Folder(Func<Environment.SpecialFolder, string> ask, Environment.SpecialFolder folder)
        {
            var path = ask(folder);
            return path.Length > 0
                ? path
                : throw new DirectoryNotFoundException($"Windows did not say where the {folder} folder is.");
        }
    }
}
