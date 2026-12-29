// Written by Claude (Claude Sonnet 5.6) on 28 Dec, 2026, for Alex Larkin.
// Copyright © 2026 SIL Global
// SPDX-License-Identifier: MIT

using LightDarkToggle.Core;
using LightDarkToggle.Tests.Fakes;
using Microsoft.Win32;
using Xunit;
using static LightDarkToggle.Tests.Fakes.FakeWindows;

namespace LightDarkToggle.Tests
{
    public class OriginalThemeStoreTests
    {
        private readonly FakeWindows windows = new FakeWindows().WithRedAccent();

        [Fact]
        public void Second_save_does_not_overwrite_first()
        {
            windows.Store.SaveIfNone(windows.Theme.Capture());
            windows.Theme.WriteAccent(new Rgb(0x00, 0x78, 0xD7));

            windows.Store.SaveIfNone(windows.Theme.Capture());
            windows.Theme.Restore(windows.Store.Load()!, includeMode: false);

            Assert.Equal(Red, windows.Registry.Value(Dwm, "AccentColor"));
        }

        [Fact]
        public void Round_trips_missing_values_and_kinds()
        {
            windows.Registry.Set(Desktop, "AutoColorization", new RegistryEntry("1", RegistryValueKind.String));
            windows.Registry.DeleteValue(Accent, "AccentPalette");
            var before = windows.Registry.Dump();
            Assert.Null(windows.Store.Load());

            windows.Store.SaveIfNone(windows.Theme.Capture());
            windows.Theme.WriteAccent(new Rgb(0x00, 0x78, 0xD7));
            windows.Theme.TurnOffAutoColorization();
            // A new store, as in a later run of the app.
            var store = new OriginalThemeStore(windows.Registry);
            windows.Theme.Restore(store.Load()!, includeMode: true);
            store.Clear();

            Assert.Equal(before, windows.Registry.Dump());
        }

        [Fact]
        public void A_half_written_backup_is_not_used_and_is_replaced()
        {
            var writes = 0;
            windows.Registry.Writing = (key, name) =>
            {
                if (++writes == 3)
                {
                    throw new System.IO.IOException("interrupted");
                }
            };
            Assert.Throws<System.IO.IOException>(() => windows.Store.SaveIfNone(windows.Theme.Capture()));
            windows.Registry.Writing = null;
            Assert.Null(windows.Store.Load());

            windows.Registry.DeleteValue(Personalize, "AppsUseLightTheme");
            windows.Store.SaveIfNone(windows.Theme.Capture());
            windows.DWord(Personalize, "AppsUseLightTheme", 0);
            windows.Theme.Restore(windows.Store.Load()!, includeMode: true);

            Assert.Null(windows.Registry.Get(Personalize, "AppsUseLightTheme"));
        }

        [Fact]
        public void Last_written_accent_is_kept_and_can_be_removed()
        {
            var color = new Rgb(0x00, 0x78, 0xD7);
            Assert.Null(windows.Store.LastWrittenAccent);

            windows.Store.LastWrittenAccent = color;
            Assert.Equal(color, new OriginalThemeStore(windows.Registry).LastWrittenAccent);

            windows.Store.LastWrittenAccent = null;
            Assert.Null(windows.Store.LastWrittenAccent);
        }
    }
}
