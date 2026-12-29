// Written by Claude (Claude Sonnet 5.6) on 28 Dec, 2026, for Alex Larkin.
// Copyright © 2026 SIL Global
// SPDX-License-Identifier: MIT

using LightDarkToggle.Core;
using LightDarkToggle.Tests.Fakes;
using Xunit;
using static LightDarkToggle.Tests.Fakes.FakeWindows;

namespace LightDarkToggle.Tests
{
    public class TrySessionTests
    {
        private static readonly Settings Chosen =
            new Settings(new Rgb(0x00, 0x78, 0xD7), darkModeUseAccent: true, lightModeUseAccent: false);

        private static readonly Settings WindowsColor =
            new Settings(null, darkModeUseAccent: true, lightModeUseAccent: false);

        // A color an earlier install applied, and one the user then chose in Windows.
        private static readonly Rgb Installed = new Rgb(0x10, 0x7C, 0x10);
        private static readonly Rgb ChosenInWindows = new Rgb(0x88, 0x17, 0x98);

        private readonly FakeWindows windows = new FakeWindows().WithRedAccent();
        private readonly TrySession session;

        public TrySessionTests() => session = new TrySession(windows.Theme, windows.Applier, windows.Store);

        [Fact]
        public void Second_toggle_returns_to_first_mode()
        {
            session.Toggle(Chosen);
            Assert.True(windows.Theme.IsDark);
            Assert.True(session.IsActive);

            session.Toggle(Chosen);

            Assert.False(windows.Theme.IsDark);
            Assert.Equal(2, windows.Broadcaster.Count);
        }

        [Fact]
        public void Cancel_restores_mode_and_colors()
        {
            var before = windows.Registry.Dump();
            session.Toggle(Chosen);
            session.Toggle(Chosen);
            session.Toggle(Chosen);

            session.Cancel();

            Assert.Equal(before, windows.Registry.Dump());
            Assert.False(session.IsActive);
            Assert.Equal(4, windows.Broadcaster.Count);
        }

        [Fact]
        public void Cancel_clears_a_backup_it_created_but_keeps_an_existing_one()
        {
            session.Toggle(Chosen);
            Assert.NotNull(windows.Store.Load());
            session.Cancel();
            Assert.Null(windows.Store.Load());

            // An installed app: it has a backup and has written its own color.
            windows.Applier.Apply(Chosen, dark: false);
            var installed = windows.Registry.Dump();

            session.Toggle(new Settings(new Rgb(1, 2, 3), true, true));
            session.Cancel();

            // Including the last written color, or uninstalling would think Windows had changed it.
            Assert.Equal(installed, windows.Registry.Dump());
            Assert.NotNull(windows.Store.Load());
        }

        [Fact]
        public void Cancel_without_a_toggle_does_nothing()
        {
            var before = windows.Registry.Dump();

            session.Cancel();

            Assert.Equal(before, windows.Registry.Dump());
            Assert.Equal(0, windows.Broadcaster.Count);
        }

        [Fact]
        public void Trying_the_Windows_color_undoes_a_tried_color()
        {
            windows.DWord(Desktop, "AutoColorization", 1);
            var before = windows.Registry.Dump();
            session.Toggle(Chosen);

            session.Toggle(WindowsColor);

            Assert.Equal(Red, windows.Registry.Value(Dwm, "AccentColor"));
            Assert.Equal(0xFF2311E8L, windows.Registry.Value(Dwm, "AccentColorInactive"));
            Assert.Equal(Red, windows.Registry.Value(Accent, "AccentColorMenu"));
            Assert.Equal(0x00112233, windows.Registry.Value(Accent, "StartColorMenu"));
            Assert.Equal(WindowsPalette(), windows.Registry.Value(Accent, "AccentPalette"));
            Assert.Equal(1, windows.Registry.Value(Desktop, "AutoColorization"));

            session.Cancel();

            Assert.Equal(before, windows.Registry.Dump());
        }

        [Fact]
        public void Trying_the_Windows_color_keeps_a_color_chosen_in_Windows()
        {
            Install();
            windows.Theme.WriteAccent(ChosenInWindows);
            var before = windows.Registry.Dump();
            session.Toggle(Chosen);

            session.Toggle(WindowsColor);

            Assert.Equal(ChosenInWindows, windows.Theme.Accent);
            Assert.Equal(ChosenInWindows, windows.Theme.MenuAccent);

            session.Cancel();

            Assert.Equal(before, windows.Registry.Dump());
        }

        [Fact]
        public void Trying_the_Windows_color_brings_back_the_original_over_an_installed_one()
        {
            Install();
            var before = windows.Registry.Dump();

            session.Toggle(WindowsColor);

            Assert.Equal(Red, windows.Registry.Value(Dwm, "AccentColor"));
            Assert.Equal(Red, windows.Registry.Value(Accent, "AccentColorMenu"));
            Assert.Equal(WindowsPalette(), windows.Registry.Value(Accent, "AccentPalette"));

            session.Cancel();

            Assert.Equal(before, windows.Registry.Dump());
            Assert.Equal(Installed, windows.Store.LastWrittenAccent);
        }

        [Fact]
        public void A_failed_toggle_is_still_announced_and_can_be_cancelled()
        {
            var before = windows.Registry.Dump();
            windows.Registry.Writing = (key, name) =>
            {
                if (key == Accent)
                {
                    throw new System.IO.IOException("Fake failure");
                }
            };

            Assert.Throws<System.IO.IOException>(() => session.Toggle(Chosen));
            Assert.Equal(1, windows.Broadcaster.Count);
            windows.Registry.Writing = null;
            session.Cancel();

            Assert.Equal(before, windows.Registry.Dump());
        }

        [Fact]
        public void A_cancel_that_fails_partway_is_still_announced_and_can_be_run_again()
        {
            var before = windows.Registry.Dump();
            session.Toggle(Chosen);
            var announced = windows.Broadcaster.Count;
            windows.Registry.Writing = (key, name) =>
            {
                if (name == "AccentPalette")
                {
                    throw new System.IO.IOException("Fake failure");
                }
            };

            Assert.Throws<System.IO.IOException>(() => session.Cancel());

            Assert.Equal(announced + 1, windows.Broadcaster.Count);
            windows.Registry.Writing = null;
            session.Cancel();
            Assert.Equal(before, windows.Registry.Dump());
        }

        [Fact]
        public void Restoring_colors_keeps_the_mode_and_the_trial()
        {
            Install();
            windows.DWord(Desktop, "AutoColorization", 1);
            var before = windows.Registry.Dump();
            session.Toggle(Chosen);

            session.RestoreColors();

            Assert.True(windows.Theme.IsDark);
            Assert.True(session.IsActive);
            Assert.Equal(Installed, windows.Theme.Accent);
            Assert.Equal(Installed, windows.Store.LastWrittenAccent);
            Assert.False(windows.Theme.AccentShown);
            Assert.Equal(1, windows.Registry.Value(Desktop, "AutoColorization"));

            session.Cancel();

            Assert.Equal(before, windows.Registry.Dump());
        }

        [Fact]
        public void Keeping_ends_the_trial_and_changes_nothing()
        {
            session.Toggle(Chosen);
            var tried = windows.Registry.Dump();

            session.Keep();
            session.Cancel();

            Assert.False(session.IsActive);
            Assert.Equal(tried, windows.Registry.Dump());
            Assert.Equal(1, windows.Broadcaster.Count);
        }

        private void Install() => windows.Applier.Apply(new Settings(Installed, true, false), dark: false);
    }
}
