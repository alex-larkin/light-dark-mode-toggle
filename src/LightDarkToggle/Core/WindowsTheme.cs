// Written by Claude (Claude Sonnet 5.6) on 28 Dec, 2026, for Alex Larkin.
// Copyright © 2026 SIL Global
// SPDX-License-Identifier: MIT

using System.Collections.Generic;
using System.Linq;
using Microsoft.Win32;

namespace LightDarkToggle.Core
{
    /// <summary>
    /// The Windows light or dark mode and accent color. The methods that change something only write
    /// values; call <see cref="Announce"/> once, after all of them.
    /// </summary>
    public sealed class WindowsTheme
    {
        private const int PaletteLength = 32;

        // The palette entry Windows uses for StartColorMenu.
        private const int StartShade = 4;

        private readonly IRegistry registry;
        private readonly IBroadcaster broadcaster;

        public WindowsTheme(IRegistry registry, IBroadcaster broadcaster)
        {
            this.registry = registry;
            this.broadcaster = broadcaster;
        }

        /// <summary>Follows the apps setting; a missing value means light.</summary>
        public bool IsDark => Number(ThemeKeys.AppsUseLightTheme) == 0;

        /// <summary>The accent on title bars; null if Windows has not stored one.</summary>
        public Rgb? Accent => Color(ThemeKeys.AccentColor);

        /// <summary>The accent on the taskbar and Start, which the old script did not change.</summary>
        public Rgb? MenuAccent => Color(ThemeKeys.AccentColorMenu);

        public bool HasPalette =>
            Read(ThemeKeys.AccentPalette)?.Value is byte[] palette && palette.Length == PaletteLength;

        /// <summary>Whether title bars, or Start and the taskbar, show the accent.</summary>
        public bool AccentShown => ThemeKeys.Prevalence.Any(value => Number(value) == 1);

        public void SetDark(bool dark)
        {
            foreach (var value in ThemeKeys.Mode)
            {
                Write(value, RegistryEntry.DWord(dark ? 0u : 1u));
            }
        }

        public void SetAccentShown(bool shown)
        {
            foreach (var value in ThemeKeys.Prevalence)
            {
                Write(value, RegistryEntry.DWord(shown ? 1u : 0u));
            }
        }

        /// <summary>Writes the color and shades generated from it.</summary>
        public void WriteAccent(Rgb color)
        {
            // AccentColor goes first: it is how a later restore recognizes the app's own color.
            WriteTitleBarAccent(color);
            var palette = AccentShades.PaletteFor(color);
            Write(ThemeKeys.AccentPalette, new RegistryEntry(palette, RegistryValueKind.Binary));
            Write(ThemeKeys.StartColorMenu, RegistryEntry.DWord(AccentShades.ShadeAt(palette, StartShade).ToAbgr()));

            // Last: while it differs, the palette is written again on the next try.
            WriteMenuAccent(color);
        }

        /// <summary>Writes the color but leaves the palette and the Start color as Windows made them.</summary>
        public void WriteAccentKeepingShades(Rgb color)
        {
            WriteTitleBarAccent(color);
            WriteMenuAccent(color);
        }

        /// <summary>Stops Windows from replacing the accent with one from the wallpaper.</summary>
        public void TurnOffAutoColorization()
        {
            // The value keeps whatever kind it already has.
            var off = Read(ThemeKeys.AutoColorization)?.Kind switch
            {
                RegistryValueKind.String => new RegistryEntry("0", RegistryValueKind.String),
                RegistryValueKind.QWord => new RegistryEntry(0L, RegistryValueKind.QWord),
                _ => RegistryEntry.DWord(0),
            };
            Write(ThemeKeys.AutoColorization, off);
        }

        public ThemeSnapshot Capture() => new ThemeSnapshot(ThemeKeys.All.ToDictionary(value => value, Read));

        public void Restore(ThemeSnapshot snapshot, bool includeMode) =>
            Restore(snapshot, includeMode ? ThemeKeys.All : ThemeKeys.All.Except(ThemeKeys.Mode));

        /// <summary>Puts back some values, deleting those that were missing.</summary>
        public void Restore(ThemeSnapshot snapshot, IEnumerable<ThemeValue> values)
        {
            foreach (var value in values)
            {
                var entry = snapshot[value];
                if (entry == null)
                {
                    registry.DeleteValue(value.Key, value.Name);
                }
                else
                {
                    Write(value, entry);
                }
            }
        }

        public void Announce() => broadcaster.ThemeChanged();

        private void WriteTitleBarAccent(Rgb color)
        {
            var entry = RegistryEntry.DWord(color.ToAbgr());
            Write(ThemeKeys.AccentColor, entry);
            Write(ThemeKeys.AccentColorInactive, entry);
        }

        private void WriteMenuAccent(Rgb color) =>
            Write(ThemeKeys.AccentColorMenu, RegistryEntry.DWord(color.ToAbgr()));

        private RegistryEntry? Read(ThemeValue value) => registry.Get(value.Key, value.Name);

        private void Write(ThemeValue value, RegistryEntry entry) => registry.Set(value.Key, value.Name, entry);

        private uint? Number(ThemeValue value) => Read(value)?.AsNumber();

        private Rgb? Color(ThemeValue value) =>
            Number(value) is uint number ? Rgb.FromAbgr(number) : (Rgb?)null;
    }
}
