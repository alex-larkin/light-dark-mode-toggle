// Written by Claude (Claude Sonnet 5.6) on 28 Dec, 2026, for Alex Larkin.
// Copyright © 2026 SIL Global
// SPDX-License-Identifier: MIT

using System;
using LightDarkToggle.Core;
using LightDarkToggle.Tests.Fakes;
using Microsoft.Win32;
using Xunit;
using static LightDarkToggle.Tests.Fakes.FakeWindows;

namespace LightDarkToggle.Tests
{
    public class WindowsThemeTests
    {
        private static readonly Rgb Blue0078D7 = new Rgb(0x00, 0x78, 0xD7);

        private readonly FakeWindows windows = new FakeWindows();

        [Fact]
        public void Missing_theme_value_means_light()
        {
            Assert.False(windows.Theme.IsDark);
            Assert.Null(windows.Theme.Accent);
            Assert.False(windows.Theme.AccentShown);
        }

        [Fact]
        public void SetDark_writes_both_mode_values()
        {
            windows.Theme.SetDark(true);

            Assert.True(windows.Theme.IsDark);
            Assert.Equal(0, windows.Registry.Value(Personalize, "AppsUseLightTheme"));
            Assert.Equal(0, windows.Registry.Value(Personalize, "SystemUsesLightTheme"));

            windows.Theme.SetDark(false);

            Assert.False(windows.Theme.IsDark);
            Assert.Equal(1, windows.Registry.Value(Personalize, "AppsUseLightTheme"));
            Assert.Equal(1, windows.Registry.Value(Personalize, "SystemUsesLightTheme"));
            Assert.Equal(0, windows.Broadcaster.Count);
        }

        [Fact]
        public void WriteAccent_writes_all_five_values()
        {
            windows.Theme.WriteAccent(Blue0078D7);

            Assert.Equal(Blue, windows.Registry.Value(Dwm, "AccentColor"));
            Assert.Equal(Blue, windows.Registry.Value(Dwm, "AccentColorInactive"));
            Assert.Equal(Blue, windows.Registry.Value(Accent, "AccentColorMenu"));
            var palette = windows.Registry.Get(Accent, "AccentPalette")!;
            Assert.Equal(RegistryValueKind.Binary, palette.Kind);
            Assert.Equal(AccentShades.PaletteFor(Blue0078D7), (byte[])palette.Value);
            Assert.Equal(32, ((byte[])palette.Value).Length);
            var start = AccentShades.ShadeAt((byte[])palette.Value, 4);
            Assert.Equal(unchecked((int)start.ToAbgr()), windows.Registry.Value(Accent, "StartColorMenu"));
            Assert.Equal(Blue0078D7, windows.Theme.Accent);
        }

        [Fact]
        public void Reads_a_color_stored_as_a_QWORD()
        {
            windows.Registry.Set(Dwm, "AccentColor", new RegistryEntry(0xFFD77800L, RegistryValueKind.QWord));

            Assert.Equal(Blue0078D7, windows.Theme.Accent);
        }

        [Theory]
        [InlineData(1, 1, true)]
        [InlineData(1, 0, true)]
        [InlineData(0, 1, true)]
        [InlineData(0, 0, false)]
        public void Accent_is_shown_if_either_ColorPrevalence_is_on(int start, int titleBars, bool shown)
        {
            windows.DWord(Personalize, "ColorPrevalence", start);
            windows.DWord(Dwm, "ColorPrevalence", titleBars);

            Assert.Equal(shown, windows.Theme.AccentShown);
        }

        [Fact]
        public void SetAccentShown_writes_both_ColorPrevalence_values()
        {
            windows.Theme.SetAccentShown(true);

            Assert.Equal(1, windows.Registry.Value(Personalize, "ColorPrevalence"));
            Assert.Equal(1, windows.Registry.Value(Dwm, "ColorPrevalence"));

            windows.Theme.SetAccentShown(false);

            Assert.Equal(0, windows.Registry.Value(Personalize, "ColorPrevalence"));
            Assert.Equal(0, windows.Registry.Value(Dwm, "ColorPrevalence"));
        }

        [Fact]
        public void Restore_puts_back_values_and_kinds()
        {
            windows.WithRedAccent();
            windows.Registry.Set(Desktop, "AutoColorization", new RegistryEntry("1", RegistryValueKind.String));
            var before = windows.Registry.Dump();
            var snapshot = windows.Theme.Capture();

            ChangeEverything();
            windows.Theme.Restore(snapshot, includeMode: true);

            Assert.Equal(before, windows.Registry.Dump());
        }

        [Fact]
        public void Restore_deletes_values_that_were_missing()
        {
            var snapshot = windows.Theme.Capture();

            ChangeEverything();
            Assert.NotEmpty(windows.Registry.Dump());
            windows.Theme.Restore(snapshot, includeMode: true);

            Assert.Empty(windows.Registry.Dump());
        }

        [Fact]
        public void Restore_without_mode_leaves_mode_alone()
        {
            windows.WithRedAccent();
            var snapshot = windows.Theme.Capture();

            ChangeEverything();
            windows.Theme.Restore(snapshot, includeMode: false);

            Assert.True(windows.Theme.IsDark);
            Assert.Equal(0, windows.Registry.Value(Personalize, "SystemUsesLightTheme"));
            Assert.Equal(Red, windows.Registry.Value(Dwm, "AccentColor"));
            Assert.Equal(0, windows.Registry.Value(Dwm, "ColorPrevalence"));
        }

        [Theory]
        [InlineData(null, RegistryValueKind.DWord, 0)]
        [InlineData("1", RegistryValueKind.String, "0")]
        public void Turning_off_AutoColorization_keeps_its_kind(string? before, RegistryValueKind kind, object after)
        {
            if (before != null)
            {
                windows.Registry.Set(Desktop, "AutoColorization", new RegistryEntry(before, RegistryValueKind.String));
            }

            windows.Theme.TurnOffAutoColorization();

            var entry = windows.Registry.Get(Desktop, "AutoColorization")!;
            Assert.Equal(kind, entry.Kind);
            Assert.Equal(after, entry.Value);
        }

        [Fact]
        public void Within_one_change_what_was_written_or_deleted_reads_as_it_was_left()
        {
            windows.WithRedAccent();
            var withoutAccent = new FakeWindows().Theme.Capture();
            windows.Registry.PutsOldAccentBack = true;

            windows.Theme.AsOneChange(() =>
            {
                windows.Theme.WriteAccent(Blue0078D7);
                Assert.Equal(Blue0078D7, windows.Theme.Accent);

                // An operation inside another does not end it.
                windows.Theme.AsOneChange(() => { });
                Assert.Equal(Blue0078D7, windows.Theme.Accent);

                windows.Theme.Restore(withoutAccent, new[] { ThemeKeys.AccentColor });
                Assert.Null(windows.Theme.Accent);
                Assert.Null(windows.Theme.Capture()[ThemeKeys.AccentColor]);
            });
        }

        [Fact]
        public void Between_changes_every_value_comes_from_the_registry()
        {
            windows.WithRedAccent();
            windows.Theme.AsOneChange(() => windows.Theme.WriteAccent(Blue0078D7));
            windows.DWord(Dwm, "AccentColor", Red);
            Assert.Equal(Rgb.FromAbgr(unchecked((uint)Red)), windows.Theme.Accent);

            // Also after a change that failed.
            Assert.Throws<InvalidOperationException>(() => windows.Theme.AsOneChange(() =>
            {
                windows.Theme.WriteAccent(Blue0078D7);
                throw new InvalidOperationException();
            }));
            windows.DWord(Dwm, "AccentColor", Red);
            Assert.Equal(Rgb.FromAbgr(unchecked((uint)Red)), windows.Theme.Accent);
        }

        [Fact]
        public void A_write_that_failed_is_not_remembered()
        {
            windows.WithRedAccent();

            windows.Theme.AsOneChange(() =>
            {
                windows.Registry.FailingKey = Dwm;
                Assert.Throws<System.IO.IOException>(() => windows.Theme.WriteAccent(Blue0078D7));
                windows.Registry.FailingKey = null;

                Assert.Equal(Rgb.FromAbgr(unchecked((uint)Red)), windows.Theme.Accent);
            });
        }

        private void ChangeEverything()
        {
            windows.Theme.SetDark(true);
            windows.Theme.SetAccentShown(true);
            windows.Theme.WriteAccent(Blue0078D7);
            windows.Theme.TurnOffAutoColorization();
        }
    }
}
