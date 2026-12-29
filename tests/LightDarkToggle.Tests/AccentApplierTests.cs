// Written by Claude (Claude Sonnet 5.6) on 28 Dec, 2026, for Alex Larkin.
// Copyright © 2026 SIL Global
// SPDX-License-Identifier: MIT

using LightDarkToggle.Core;
using LightDarkToggle.Tests.Fakes;
using Xunit;
using static LightDarkToggle.Tests.Fakes.FakeWindows;

namespace LightDarkToggle.Tests
{
    public class AccentApplierTests
    {
        private static readonly Rgb RedColor = new Rgb(0xE8, 0x11, 0x23);
        private static readonly Rgb BlueColor = new Rgb(0x00, 0x78, 0xD7);

        private readonly FakeWindows windows = new FakeWindows().WithRedAccent();

        private static Settings Chosen(Rgb? color) => new Settings(color, darkModeUseAccent: true, lightModeUseAccent: false);

        [Fact]
        public void Windows_choice_writes_no_colors()
        {
            windows.Applier.Apply(Chosen(null), dark: true);

            Assert.Equal(1, windows.Registry.Value(Personalize, "ColorPrevalence"));
            Assert.Equal(1, windows.Registry.Value(Dwm, "ColorPrevalence"));
            Assert.Equal(Red, windows.Registry.Value(Dwm, "AccentColor"));
            Assert.Equal(0xFF2311E8L, windows.Registry.Value(Dwm, "AccentColorInactive"));
            Assert.Equal(WindowsPalette(), windows.Registry.Value(Accent, "AccentPalette"));
            Assert.Null(windows.Registry.Get(Desktop, "AutoColorization"));
            Assert.Null(windows.Store.LastWrittenAccent);
        }

        [Fact]
        public void Same_color_keeps_windows_palette()
        {
            windows.Applier.Apply(Chosen(RedColor), dark: true);

            Assert.Equal(WindowsPalette(), windows.Registry.Value(Accent, "AccentPalette"));
            Assert.Equal(0x00112233, windows.Registry.Value(Accent, "StartColorMenu"));
            Assert.Equal(Red, windows.Registry.Value(Dwm, "AccentColorInactive"));
            Assert.Equal(RedColor, windows.Store.LastWrittenAccent);
        }

        [Fact]
        public void Same_color_without_a_palette_generates_one()
        {
            windows.Registry.DeleteValue(Accent, "AccentPalette");

            windows.Applier.Apply(Chosen(RedColor), dark: true);

            Assert.Equal(AccentShades.PaletteFor(RedColor), windows.Registry.Value(Accent, "AccentPalette"));
        }

        [Fact]
        public void Title_bar_only_match_rewrites_palette()
        {
            windows.DWord(Dwm, "AccentColor", Blue);

            windows.Applier.Apply(Chosen(BlueColor), dark: true);

            Assert.Equal(AccentShades.PaletteFor(BlueColor), windows.Registry.Value(Accent, "AccentPalette"));
            Assert.Equal(Blue, windows.Registry.Value(Accent, "AccentColorMenu"));
        }

        [Fact]
        public void Specific_color_turns_off_AutoColorization()
        {
            windows.DWord(Desktop, "AutoColorization", 1);

            windows.Applier.Apply(Chosen(RedColor), dark: false);

            Assert.Equal(0, windows.Registry.Value(Desktop, "AutoColorization"));
            Assert.Equal(0, windows.Registry.Value(Dwm, "ColorPrevalence"));
        }

        [Fact]
        public void A_palette_that_failed_is_written_on_the_next_try()
        {
            var failed = false;
            windows.Registry.Writing = (key, name) =>
            {
                if (!failed && name == "AccentPalette")
                {
                    failed = true;
                    throw new System.IO.IOException("Fake failure");
                }
            };
            Assert.Throws<System.IO.IOException>(() => windows.Applier.Apply(Chosen(BlueColor), dark: true));

            windows.Applier.Apply(Chosen(BlueColor), dark: true);

            Assert.Equal(AccentShades.PaletteFor(BlueColor), windows.Registry.Value(Accent, "AccentPalette"));
            Assert.Equal(Blue, windows.Registry.Value(Accent, "AccentColorMenu"));
        }

        [Fact]
        public void The_color_is_recorded_before_anything_about_it_changes()
        {
            windows.Registry.Writing = (key, name) =>
            {
                if (name == "AutoColorization")
                {
                    throw new System.IO.IOException("Fake failure");
                }
            };

            Assert.Throws<System.IO.IOException>(() => windows.Applier.Apply(Chosen(BlueColor), dark: true));

            Assert.Equal(BlueColor, windows.Store.LastWrittenAccent);
        }

        [Fact]
        public void Backs_up_before_first_change()
        {
            var before = windows.Registry.Dump();

            windows.Applier.Apply(Chosen(BlueColor), dark: true);
            windows.Applier.Apply(Chosen(new Rgb(1, 2, 3)), dark: false);
            windows.Theme.Restore(windows.Store.Load()!, includeMode: false);
            windows.Store.Clear();

            Assert.Equal(before, windows.Registry.Dump());
        }

        [Fact]
        public void RestoreOriginalAccent_restores_colors()
        {
            var before = windows.Registry.Dump();
            windows.Applier.Apply(Chosen(BlueColor), dark: true);

            windows.Applier.RestoreOriginalAccent();

            Assert.Null(windows.Store.LastWrittenAccent);
            Assert.NotNull(windows.Store.Load());
            windows.Store.Clear();
            Assert.Equal(before, windows.Registry.Dump());
        }

        [Fact]
        public void RestoreOriginalAccent_leaves_a_color_changed_in_Windows_alone()
        {
            windows.Applier.Apply(Chosen(BlueColor), dark: true);
            const int green = unchecked((int)0xFF00FF00);
            windows.DWord(Dwm, "AccentColor", green);
            windows.DWord(Desktop, "AutoColorization", 1);

            windows.Applier.RestoreOriginalAccent();

            Assert.Equal(green, windows.Registry.Value(Dwm, "AccentColor"));
            Assert.Equal(Blue, windows.Registry.Value(Accent, "AccentColorMenu"));
            Assert.Equal(AccentShades.PaletteFor(BlueColor), windows.Registry.Value(Accent, "AccentPalette"));
            Assert.Equal(1, windows.Registry.Value(Desktop, "AutoColorization"));
            Assert.Equal(0, windows.Registry.Value(Dwm, "ColorPrevalence"));
            Assert.Equal(0, windows.Registry.Value(Personalize, "ColorPrevalence"));
        }

        [Fact]
        public void RestoreOriginalAccent_after_windows_mode_only_restores_ColorPrevalence()
        {
            windows.Applier.Apply(Chosen(null), dark: true);
            windows.DWord(Dwm, "AccentColor", Blue);
            windows.DWord(Desktop, "AutoColorization", 1);

            windows.Applier.RestoreOriginalAccent();

            Assert.Equal(0, windows.Registry.Value(Dwm, "ColorPrevalence"));
            Assert.Equal(0, windows.Registry.Value(Personalize, "ColorPrevalence"));
            Assert.Equal(Blue, windows.Registry.Value(Dwm, "AccentColor"));
            Assert.Equal(1, windows.Registry.Value(Desktop, "AutoColorization"));
        }

        [Fact]
        public void A_color_written_only_partly_can_still_be_restored()
        {
            var before = windows.Registry.Dump();
            windows.Registry.Writing = (key, name) =>
            {
                if (key == Accent)
                {
                    throw new System.IO.IOException("Fake failure");
                }
            };
            Assert.Throws<System.IO.IOException>(() => windows.Applier.Apply(Chosen(BlueColor), dark: true));
            windows.Registry.Writing = null;

            windows.Applier.RestoreOriginalAccent();
            windows.Store.Clear();

            Assert.Equal(before, windows.Registry.Dump());
        }

        [Theory]
        [InlineData("AccentColorInactive")]
        [InlineData("AccentPalette")]
        [InlineData("AccentColorMenu")]
        [InlineData("StartColorMenu")]
        [InlineData("AutoColorization")]
        [InlineData("AccentColor")]
        public void A_restore_that_fails_partway_can_be_run_again(string failing)
        {
            var before = windows.Registry.Dump();
            windows.Applier.Apply(Chosen(BlueColor), dark: true);
            windows.Registry.Writing = (key, name) =>
            {
                if (name == failing)
                {
                    throw new System.IO.IOException("Fake failure");
                }
            };
            Assert.Throws<System.IO.IOException>(() => windows.Applier.RestoreOriginalAccent());
            windows.Registry.Writing = null;

            windows.Applier.RestoreOriginalAccent();
            windows.Store.Clear();

            Assert.Equal(before, windows.Registry.Dump());
        }

        [Fact]
        public void AccentAfterRestore_tells_the_color_a_restore_would_leave()
        {
            Assert.Equal(RedColor, windows.Applier.AccentAfterRestore());
            windows.Applier.Apply(Chosen(BlueColor), dark: true);
            Assert.Equal(RedColor, windows.Applier.AccentAfterRestore());

            windows.DWord(Dwm, "AccentColor", unchecked((int)0xFF00FF00));
            Assert.Equal(new Rgb(0, 0xFF, 0), windows.Applier.AccentAfterRestore());
        }

        [Theory]
        [InlineData(1, 0, true)]
        [InlineData(0, 1, true)]
        [InlineData(0, 0, false)]
        public void First_run_settings_follow_what_windows_shows_now(int taskbar, int titleBars, bool dark)
        {
            windows.DWord(Personalize, "ColorPrevalence", taskbar);
            windows.DWord(Dwm, "ColorPrevalence", titleBars);

            var settings = Settings.FirstRun(windows.Theme);

            Assert.Null(settings.AccentColor);
            Assert.Equal(dark, settings.DarkModeUseAccent);
            Assert.False(settings.LightModeUseAccent);
        }

        [Fact]
        public void RestoreOriginalAccent_without_a_backup_changes_nothing()
        {
            var before = windows.Registry.Dump();

            windows.Applier.RestoreOriginalAccent();

            Assert.Equal(before, windows.Registry.Dump());
        }
    }
}
