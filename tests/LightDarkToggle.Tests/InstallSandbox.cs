// Written by Claude (Claude Sonnet 5.6) on 29 Dec, 2026, for Alex Larkin.
// Copyright © 2026 SIL Global
// SPDX-License-Identifier: MIT

using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using LightDarkToggle.Core;
using LightDarkToggle.Tests.Fakes;
using static LightDarkToggle.Tests.TestSupport;

namespace LightDarkToggle.Tests
{
    /// <summary>An installer whose every folder is inside one temporary folder, over fakes.</summary>
    internal sealed class InstallSandbox
    {
        public static readonly Rgb Red = new Rgb(0xE8, 0x11, 0x23);
        public static readonly Rgb Blue = new Rgb(0x00, 0x78, 0xD7);
        public static readonly Rgb Green = new Rgb(0x10, 0x7C, 0x10);
        public static readonly Version Running = new Version(2, 0, 0, 0);

        public const string UninstallKey = @"Software\Microsoft\Windows\CurrentVersion\Uninstall\LightDarkToggle";

        private InstallSandbox(string temporary)
        {
            Root = Path.Combine(temporary, "José Núñez");
            Paths = InstallPaths.Under(Root);

            // Folders Windows already has, which the app must leave in place.
            Directory.CreateDirectory(Path.GetDirectoryName(Paths.DesktopShortcut)!);
            Directory.CreateDirectory(Path.GetDirectoryName(Paths.ToggleShortcut)!);
            Directory.CreateDirectory(Path.GetDirectoryName(Paths.ProgramFolder)!);
            Directory.CreateDirectory(Path.GetDirectoryName(Paths.SettingsFolder)!);

            Source = MakeExe(Path.Combine(temporary, "Downloads"), "new exe");
        }

        public string Root { get; }

        public InstallPaths Paths { get; }

        public string Source { get; }

        public FakeWindows Windows { get; } = new FakeWindows().WithRedAccent();

        public FakeShortcuts Shortcuts { get; } = new FakeShortcuts();

        public FakeLog Log { get; } = new FakeLog();

        public FakeHotKeyProbe Probe { get; } = new FakeHotKeyProbe();

        /// <summary>The paths Windows was told had changed, in order.</summary>
        public List<string> Told { get; } = new List<string>();

        public bool TellingFails { get; set; }

        public bool IconFails { get; set; }

        public static void Run(Action<InstallSandbox> test) =>
            InTemporaryFolder(folder => test(new InstallSandbox(folder)));

        public Installer Installer(Version? version = null, WindowsTheme? theme = null) => new Installer(
            Paths, Windows.Registry, Shortcuts, Probe, theme ?? Windows.Theme, WriteIcon, Tell,
            version ?? Running, Log)
        {
            LockedFileWait = TimeSpan.FromMilliseconds(50),
            ShortcutRenewalWait = TimeSpan.Zero,
            ShortcutSettleWait = TimeSpan.Zero,
            Pause = _ => { },
        };

        public static Settings Chosen(Rgb? color) =>
            new Settings(color, darkModeUseAccent: true, lightModeUseAccent: false);

        public static string MakeExe(string folder, string content)
        {
            Directory.CreateDirectory(folder);
            var path = Path.Combine(folder, "LightDarkToggle.exe");
            File.WriteAllText(path, content);
            return path;
        }

        public string Icon(Rgb color) => Path.Combine(Paths.DataFolder, $"icon-{color.ToHex().Substring(1)}.ico");

        /// <summary>Every folder, and every file with its text, to compare two moments.</summary>
        public string[] Disk() => Directory.EnumerateFileSystemEntries(Root, "*", SearchOption.AllDirectories)
            .Select(path => Directory.Exists(path)
                ? path.Substring(Root.Length)
                : path.Substring(Root.Length) + " = " + File.ReadAllText(path))
            .OrderBy(line => line, StringComparer.Ordinal)
            .ToArray();

        public string[] Files() => Directory.EnumerateFiles(Root, "*", SearchOption.AllDirectories).ToArray();

        private void Tell(string path)
        {
            if (TellingFails)
            {
                throw new IOException("Fake failure telling Windows");
            }

            Told.Add(path);
        }

        private void WriteIcon(string path, Rgb color)
        {
            if (IconFails)
            {
                throw new IOException("Fake icon failure");
            }

            Directory.CreateDirectory(Path.GetDirectoryName(path)!);
            File.WriteAllText(path, color.ToHex());
        }
    }
}
