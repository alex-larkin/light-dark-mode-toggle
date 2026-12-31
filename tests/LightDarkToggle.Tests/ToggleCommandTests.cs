// Written by Claude (Claude Sonnet 5.6) on 28 Dec, 2026, for Alex Larkin.
// Copyright © 2026 SIL Global
// SPDX-License-Identifier: MIT

using System;
using System.IO;
using System.Linq;
using LightDarkToggle.Core;
using LightDarkToggle.Tests.Fakes;
using LightDarkToggle.UI;
using Xunit;
using static LightDarkToggle.Tests.Fakes.FakeWindows;

namespace LightDarkToggle.Tests
{
    public sealed class ToggleCommandTests : IDisposable
    {
        private readonly string folder = Path.Combine(Path.GetTempPath(), "LightDarkToggleTests-" + Guid.NewGuid().ToString("N"));
        private readonly FakeWindows windows = new FakeWindows().WithRedAccent();
        private readonly FakeLog log = new FakeLog();

        public void Dispose()
        {
            if (Directory.Exists(folder))
            {
                Directory.Delete(folder, recursive: true);
            }
        }

        private string SettingsPath => Path.Combine(folder, "settings.yaml");

        private void Choose(bool dark = true, bool light = false) =>
            SettingsFile.Write(SettingsPath, new Settings(new Rgb(0x00, 0x78, 0xD7), dark, light));

        private void Run() => ToggleCommand.Run(windows.Theme, windows.Applier, SettingsPath, log);

        private void AssertSwitchedToDarkAndAnnouncedOnce()
        {
            Assert.Equal(0, windows.Registry.Value(Personalize, "AppsUseLightTheme"));
            Assert.Equal(0, windows.Registry.Value(Personalize, "SystemUsesLightTheme"));
            Assert.Equal(1, windows.Broadcaster.Count);
        }

        private void AssertAccentUntouched()
        {
            Assert.Equal(Red, windows.Registry.Value(Dwm, "AccentColor"));
            Assert.Equal(0, windows.Registry.Value(Dwm, "ColorPrevalence"));
            Assert.Equal(0, windows.Registry.Value(Personalize, "ColorPrevalence"));
            Assert.Null(windows.Store.Load());
        }

        [Fact]
        public void Switches_and_announces_once()
        {
            Choose();
            var writesAtAnnouncement = -1;
            var writes = 0;
            windows.Registry.Writing = (key, name) =>
            {
                writes++;
                writesAtAnnouncement = windows.Broadcaster.Count;
            };

            Run();

            AssertSwitchedToDarkAndAnnouncedOnce();
            Assert.Equal(Blue, windows.Registry.Value(Dwm, "AccentColor"));
            Assert.True(writes > 2);
            Assert.Equal(0, writesAtAnnouncement); // nothing was written after the announcement
            Assert.Empty(log.Errors);
        }

        [Fact]
        public void Mixed_mode_follows_the_apps_value()
        {
            windows.DWord(Personalize, "SystemUsesLightTheme", 0);
            Choose();

            Run();

            AssertSwitchedToDarkAndAnnouncedOnce();
        }

        [Theory]
        [InlineData("accent_color: reddish\n", "reddish")]
        [InlineData("", "accent_color")]
        public void Broken_settings_still_switch_and_leave_accent_alone(string text, string logged)
        {
            Directory.CreateDirectory(folder);
            File.WriteAllText(SettingsPath, text);

            Run();

            AssertSwitchedToDarkAndAnnouncedOnce();
            AssertAccentUntouched();
            Assert.Contains(logged, Assert.Single(log.Errors));
        }

        [Fact]
        public void Missing_settings_still_switch()
        {
            Run();

            AssertSwitchedToDarkAndAnnouncedOnce();
            AssertAccentUntouched();
            Assert.Contains(SettingsPath, Assert.Single(log.Errors));
        }

        [Fact]
        public void Locked_settings_still_switch()
        {
            Choose();
            using (new FileStream(SettingsPath, FileMode.Open, FileAccess.Read, FileShare.None))
            {
                Run();
            }

            AssertSwitchedToDarkAndAnnouncedOnce();
            AssertAccentUntouched();
            Assert.Single(log.Errors);
        }

        [Fact]
        public void Accent_failure_still_switches_and_logs()
        {
            Choose();
            windows.Registry.FailingKey = Accent;

            Run();

            AssertSwitchedToDarkAndAnnouncedOnce();
            Assert.Contains("Fake failure", Assert.Single(log.Errors));
        }

        [Fact]
        public void Mode_failure_is_thrown_to_the_caller()
        {
            Choose();
            windows.Registry.FailingKey = Personalize;

            Assert.Throws<IOException>(Run);
        }

        [Theory]
        [InlineData(true, false, 1)]
        [InlineData(false, true, 0)]
        public void Uses_the_checkbox_for_the_new_mode(bool darkBox, bool lightBox, int shown)
        {
            Choose(darkBox, lightBox);

            Run(); // to dark

            Assert.Equal(shown, windows.Registry.Value(Dwm, "ColorPrevalence"));
            Assert.Equal(shown, windows.Registry.Value(Personalize, "ColorPrevalence"));
        }

        [Fact]
        public void Does_not_load_WPF()
        {
            // The test runner may load from a shadow copy, so point at the build folder.
            var assembly = Path.Combine(
                AppDomain.CurrentDomain.BaseDirectory, Path.GetFileName(typeof(WpfProbe).Assembly.Location));
            var domain = AppDomain.CreateDomain(
                "toggle", null, new AppDomainSetup { ApplicationBase = AppDomain.CurrentDomain.BaseDirectory });
            try
            {
                var probe = (WpfProbe)domain.CreateInstanceFromAndUnwrap(assembly, typeof(WpfProbe).FullName);
                Choose();

                var loaded = probe.ToggleAndListAssemblies(SettingsPath);

                Assert.Contains("LightDarkModeToggle", loaded);
                Assert.DoesNotContain("PresentationFramework", loaded);
                Assert.DoesNotContain("PresentationCore", loaded);
                Assert.DoesNotContain("WindowsBase", loaded);
            }
            finally
            {
                AppDomain.Unload(domain);
            }
        }

        /// <summary>Runs inside its own AppDomain, on fakes only.</summary>
        public sealed class WpfProbe : MarshalByRefObject
        {
            public string[] ToggleAndListAssemblies(string settingsPath)
            {
                var windows = new FakeWindows();
                var log = new FakeLog();
                ToggleCommand.Run(windows.Theme, windows.Applier, settingsPath, log);
                Text.Get("error_toggle_failed"); // what --toggle shows if it fails
                if (log.Errors.Count > 0 || !windows.Theme.IsDark)
                {
                    throw new InvalidOperationException("The toggle did not run: " + string.Join("; ", log.Errors));
                }

                return AppDomain.CurrentDomain.GetAssemblies().Select(a => a.GetName().Name).ToArray();
            }
        }
    }
}
