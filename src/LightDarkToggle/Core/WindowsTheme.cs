// Written by Claude (Claude Sonnet 5.6) on 28 Dec, 2026, for Alex Larkin.
// Copyright © 2026 SIL Global
// SPDX-License-Identifier: MIT

using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.Win32;

namespace LightDarkToggle.Core
{
    /// <summary>
    /// The Windows light or dark mode and accent color. The methods that change something only write
    /// values; call <see cref="Announce"/> once, after all of them. In the app that only notes the change,
    /// which is announced when its <see cref="Turn"/> is over.
    /// <para>
    /// Shortly after theme values are written, Windows can put an old accent back for a few milliseconds.
    /// So whatever writes the theme and may read it again does both inside one <see cref="AsOneChange"/>.
    /// </para>
    /// </summary>
    public sealed class WindowsTheme
    {
        private const int PaletteLength = 32;

        // The palette entry Windows uses for StartColorMenu.
        private const int StartShade = 4;

        private readonly IRegistry registry;
        private readonly IBroadcaster broadcaster;

        // What the change in progress has written, with null for a deleted value; null between changes.
        private Dictionary<ThemeValue, RegistryEntry?>? written;

        public WindowsTheme(IRegistry registry, IBroadcaster broadcaster)
        {
            this.registry = registry;
            this.broadcaster = broadcaster;
        }

        /// <summary>Follows the apps setting; a missing value means light.</summary>
        public bool IsDark => Number(ThemeKeys.AppsUseLightTheme) == 0;

        /// <summary>
        /// <see cref="IsDark"/> as the registry has it, whatever a change in progress has written. For the
        /// window's thread, which may ask while another thread changes the theme.
        /// </summary>
        public bool IsDarkNow => registry.Get(ThemeKeys.AppsUseLightTheme.Key, ThemeKeys.AppsUseLightTheme.Name)
            ?.AsNumber() == 0;

        /// <summary>The accent on title bars; null if Windows has not stored one.</summary>
        public Rgb? Accent => Color(ThemeKeys.AccentColor);

        /// <summary>The accent on the taskbar and Start, which the old script did not change.</summary>
        public Rgb? MenuAccent => Color(ThemeKeys.AccentColorMenu);

        public bool HasPalette =>
            Read(ThemeKeys.AccentPalette)?.Value is byte[] palette && palette.Length == PaletteLength;

        /// <summary>Whether title bars, or Start and the taskbar, show the accent.</summary>
        public bool AccentShown => ThemeKeys.Prevalence.Any(value => Number(value) == 1);

        /// <summary>
        /// Runs one operation on the theme. Within it, a value written or deleted here reads as it was
        /// left, not as the registry has it at that moment. Every other value, and every read between
        /// operations, comes from the registry. An operation inside another is part of it.
        /// </summary>
        public void AsOneChange(Action change)
        {
            if (written != null)
            {
                change();
                return;
            }

            written = new Dictionary<ThemeValue, RegistryEntry?>();
            try
            {
                change();
            }
            finally
            {
                written = null;
            }
        }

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
                    Delete(value);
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

        private RegistryEntry? Read(ThemeValue value) =>
            written != null && written.TryGetValue(value, out var entry) ? entry : registry.Get(value.Key, value.Name);

        // Remembered only once it has succeeded.
        private void Write(ThemeValue value, RegistryEntry entry)
        {
            registry.Set(value.Key, value.Name, entry);
            if (written != null)
            {
                written[value] = entry;
            }
        }

        private void Delete(ThemeValue value)
        {
            registry.DeleteValue(value.Key, value.Name);
            if (written != null)
            {
                written[value] = null;
            }
        }

        private uint? Number(ThemeValue value) => Read(value)?.AsNumber();

        private Rgb? Color(ThemeValue value) =>
            Number(value) is uint number ? Rgb.FromAbgr(number) : (Rgb?)null;
    }
}
