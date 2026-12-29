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

            Assert.Equal(Path.Combine(local, @"Programs\LightDarkToggle"), paths.ProgramFolder);
            Assert.Equal(Path.Combine(local, @"Programs\LightDarkToggle\LightDarkToggle.exe"), paths.ExePath);
            Assert.Equal(Path.Combine(roaming, @"LightDarkToggle\settings.yaml"), paths.SettingsPath);
            Assert.Equal(Path.Combine(local, "LightDarkToggle"), paths.DataFolder);
            Assert.Equal(Path.Combine(programs, "Light Dark Toggle.lnk"), paths.ToggleShortcut);
            Assert.Equal(Path.Combine(programs, "Light Dark Toggle Settings.lnk"), paths.SettingsShortcut);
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
    }
}
