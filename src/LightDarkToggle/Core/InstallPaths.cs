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

        private InstallPaths(string local, string roaming, string startMenu, string desktop)
        {
            ProgramFolder = Path.Combine(local, "Programs", AppFolder);
            ExePath = Path.Combine(ProgramFolder, ExeName);
            SettingsFolder = Path.Combine(roaming, AppFolder);
            SettingsPath = Path.Combine(SettingsFolder, "settings.yaml");
            DataFolder = Path.Combine(local, AppFolder);
            LogPath = Path.Combine(DataFolder, "log.txt");
            ToggleShortcut = Path.Combine(startMenu, ToggleName);
            SettingsShortcut = Path.Combine(startMenu, SettingsName);
            DesktopShortcut = Path.Combine(desktop, ToggleName);
        }

        /// <summary>Holds only the installed exe.</summary>
        public string ProgramFolder { get; }

        public string ExePath { get; }

        public string SettingsFolder { get; }

        public string SettingsPath { get; }

        /// <summary>Icons, the log and the PDF guides.</summary>
        public string DataFolder { get; }

        public string LogPath { get; }

        /// <summary>In the Start menu; it owns the shortcut keys.</summary>
        public string ToggleShortcut { get; }

        public string SettingsShortcut { get; }

        public string DesktopShortcut { get; }

        public static InstallPaths ForCurrentUser() => new InstallPaths(
            Folder(Environment.SpecialFolder.LocalApplicationData),
            Folder(Environment.SpecialFolder.ApplicationData),
            Folder(Environment.SpecialFolder.Programs),
            Folder(Environment.SpecialFolder.DesktopDirectory));

        /// <summary>The same layout inside one folder, for tests.</summary>
        public static InstallPaths Under(string root) => new InstallPaths(
            Path.Combine(root, "LocalAppData"),
            Path.Combine(root, "AppData"),
            Path.Combine(root, "Start Menu", "Programs"),
            Path.Combine(root, "Desktop"));

        // An empty answer would turn every path built on it into a relative one.
        private static string Folder(Environment.SpecialFolder folder)
        {
            var path = Environment.GetFolderPath(folder, Environment.SpecialFolderOption.DoNotVerify);
            return path.Length > 0
                ? path
                : throw new DirectoryNotFoundException($"Windows did not say where the {folder} folder is.");
        }
    }
}
