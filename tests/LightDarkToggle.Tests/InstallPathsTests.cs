// Written by Claude (Claude Sonnet 5.6) on 29 Dec, 2026, for Alex Larkin.
// Copyright © 2026 SIL Global
// SPDX-License-Identifier: MIT

using System;
using System.IO;
using LightDarkToggle.Core;
using Xunit;

namespace LightDarkToggle.Tests
{
    public class InstallPathsTests
    {
        [Fact]
        public void Desktop_comes_from_windows() => Assert.StartsWith(
            Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory),
            InstallPaths.ForCurrentUser().DesktopShortcut);

        // Only reads the paths as text.
        [Fact]
        public void Current_user_locations()
        {
            var paths = InstallPaths.ForCurrentUser();
            var local = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
            var roaming = Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData);
            var programs = Environment.GetFolderPath(Environment.SpecialFolder.Programs);

            Assert.Equal(Path.Combine(local, @"Programs\LightDarkModeToggle"), paths.ProgramFolder);
            Assert.Equal(Path.Combine(local, @"Programs\LightDarkModeToggle\LightDarkModeToggle.exe"), paths.ExePath);
            Assert.Equal(Path.Combine(roaming, @"LightDarkModeToggle\settings.yaml"), paths.SettingsPath);
            Assert.Equal(Path.Combine(local, "LightDarkModeToggle"), paths.DataFolder);
            Assert.Equal(Path.Combine(programs, "Light Dark Mode Toggle.lnk"), paths.ToggleShortcut);
            Assert.Equal(Path.Combine(programs, "Light Dark Mode Toggle Settings.lnk"), paths.SettingsShortcut);
        }

        // A missing Desktop or Start menu folder must not stop a toggle.
        [Fact]
        public void Log_and_settings_need_only_their_own_folder()
        {
            var root = Path.Combine(Path.GetTempPath(), "never created");
            var paths = InstallPaths.Under(root);

            Assert.Equal(
                paths.LogPath,
                InstallPaths.LogPathFor(Only(Environment.SpecialFolder.LocalApplicationData, root, "LocalAppData")));
            Assert.Equal(
                paths.SettingsPath,
                InstallPaths.SettingsPathFor(Only(Environment.SpecialFolder.ApplicationData, root, "AppData")));
        }

        // An empty folder would make a relative path.
        [Fact]
        public void An_empty_folder_is_refused()
        {
            Assert.Throws<DirectoryNotFoundException>(() => InstallPaths.LogPathFor(_ => string.Empty));
            Assert.Throws<DirectoryNotFoundException>(() => InstallPaths.SettingsPathFor(_ => string.Empty));
        }

        [Fact]
        public void Under_keeps_everything_inside_the_root()
        {
            var root = Path.Combine(Path.GetTempPath(), "never created");
            var paths = InstallPaths.Under(root);

            Assert.All(
                new[]
                {
                    paths.ProgramFolder, paths.ExePath, paths.SettingsFolder, paths.SettingsPath, paths.DataFolder,
                    paths.ToggleShortcut, paths.SettingsShortcut, paths.DesktopShortcut,
                },
                path => Assert.StartsWith(root + @"\", path));
        }

        private static Func<Environment.SpecialFolder, string> Only(
            Environment.SpecialFolder expected, string root, string name) => folder =>
        {
            Assert.Equal(expected, folder);
            return Path.Combine(root, name);
        };
    }
}
