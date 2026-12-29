// Written by Claude (Claude Sonnet 5.6) on 29 Dec, 2026, for Alex Larkin.
// Copyright © 2026 SIL Global
// SPDX-License-Identifier: MIT

using System;
using System.IO;
using LightDarkToggle.Core;
using LightDarkToggle.Tests.Fakes;
using Xunit;
using static LightDarkToggle.Tests.InstallSandbox;

namespace LightDarkToggle.Tests
{
    public class QuietInstallTests
    {
        private readonly FakeHotKeyProbe probe = new FakeHotKeyProbe();

        [Fact]
        public void Installs_with_first_run_settings() => InstallSandbox.Run(box =>
        {
            Assert.True(Quietly(box));

            var settings = SettingsFile.Read(box.Paths.SettingsPath).Settings!;
            Assert.Null(settings.AccentColor);
            Assert.False(settings.DarkModeUseAccent);
            Assert.False(settings.LightModeUseAccent);
            Assert.Equal(HotKey.Default, box.Installer().InstalledHotKey);
        });

        [Fact]
        public void Updates_keeping_settings_and_keys() => InstallSandbox.Run(box =>
        {
            Assert.True(HotKey.TryCreate(true, true, false, 'J', out var keys));
            box.Installer().Install(box.Source, Chosen(Green), keys);
            var settings = File.ReadAllText(box.Paths.SettingsPath);
            probe.UsedBy = "Something"; // only matters when the default keys would be used

            Assert.True(Quietly(box));

            Assert.Equal(settings, File.ReadAllText(box.Paths.SettingsPath));
            Assert.Equal(keys, box.Installer().InstalledHotKey);
        });

        [Fact]
        public void Keeps_the_settings_and_keys_left_from_an_earlier_installation() => InstallSandbox.Run(box =>
        {
            Assert.True(HotKey.TryCreate(true, true, false, 'J', out var keys));
            box.Installer().Install(box.Source, Chosen(Green), keys);
            // As when antivirus software removed it.
            File.Delete(box.Paths.ExePath);
            var settings = File.ReadAllText(box.Paths.SettingsPath);
            probe.UsedBy = "Something"; // only matters when the default keys would be used

            Assert.True(Quietly(box));

            Assert.Equal(settings, File.ReadAllText(box.Paths.SettingsPath));
            Assert.Equal(keys, box.Installer().InstalledHotKey);
            Assert.True(File.Exists(box.Icon(Green)));
        });

        [Fact]
        public void Takes_no_keys_from_a_shortcut_to_something_else() => InstallSandbox.Run(box =>
        {
            Assert.True(HotKey.TryCreate(true, true, false, 'J', out var keys));
            box.Shortcuts.Write(
                new Shortcut { Path = box.Paths.ToggleShortcut, Target = @"C:\other.exe", HotKey = keys });

            Assert.True(Quietly(box));

            Assert.Equal(HotKey.Default, box.Installer().InstalledHotKey);
        });

        // A shortcut press just before can keep the installed exe in use for many seconds.
        [Fact]
        public void Waits_longer_than_the_window_for_a_file_in_use() => InstallSandbox.Run(box =>
        {
            var installer = box.Installer();

            Assert.True(QuietInstall.Run(
                installer, probe, box.Paths, box.Windows.Theme, Running, box.Source, box.Log));

            Assert.Equal(TimeSpan.FromSeconds(20), installer.LockedFileWait);
        });

        [Fact]
        public void Refuses_taken_keys() => Refused(box => probe.UsedBy = "Mi Programa", "Mi Programa");

        [Fact]
        public void Refuses_a_bad_settings_file() => Refused(
            box =>
            {
                Directory.CreateDirectory(box.Paths.SettingsFolder);
                File.WriteAllText(box.Paths.SettingsPath, "nonsense");
            },
            "settings");

        [Fact]
        public void Refuses_to_replace_a_newer_version() => Refused(
            box => box.Installer(new System.Version(3, 0, 0)).Install(box.Source, Chosen(Green), HotKey.Default),
            "newer");

        private void Refused(System.Action<InstallSandbox> arrange, string reason) => InstallSandbox.Run(box =>
        {
            arrange(box);
            var disk = box.Disk();
            var registry = box.Windows.Registry.Dump();

            Assert.False(Quietly(box));

            Assert.Equal(disk, box.Disk());
            Assert.Equal(registry, box.Windows.Registry.Dump());
            Assert.Contains(reason, Assert.Single(box.Log.Errors));
        });

        private bool Quietly(InstallSandbox box) => QuietInstall.Run(
            box.Installer(), probe, box.Paths, box.Windows.Theme, Running, box.Source, box.Log);
    }
}
