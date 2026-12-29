// Written by Claude (Claude Sonnet 5.6) on 28 Dec, 2026, for Alex Larkin.
// Copyright © 2026 SIL Global
// SPDX-License-Identifier: MIT

using System.Linq;

namespace LightDarkToggle.Core
{
    /// <summary>The accent color rules. Changes are not announced; that is the caller's job.</summary>
    public sealed class AccentApplier
    {
        private readonly WindowsTheme theme;
        private readonly OriginalThemeStore store;

        public AccentApplier(WindowsTheme theme, OriginalThemeStore store)
        {
            this.theme = theme;
            this.store = store;
        }

        /// <summary>Applies the settings for a mode, backing up the original look first.</summary>
        public void Apply(Settings settings, bool dark)
        {
            store.SaveIfNone(theme.Capture());
            theme.SetAccentShown(settings.UseAccentIn(dark));
            if (!(settings.AccentColor is Rgb color))
            {
                return;
            }

            theme.TurnOffAutoColorization();

            // Recorded before writing, so a failure halfway can still be undone.
            store.LastWrittenAccent = color;
            if (theme.Accent == color && theme.MenuAccent == color && theme.HasPalette)
            {
                theme.WriteAccentKeepingShades(color);
            }
            else
            {
                theme.WriteAccent(color);
            }
        }

        /// <summary>
        /// Puts back the original accent and where it shows. A color the app never wrote, or one
        /// changed in Windows since, is left alone.
        /// </summary>
        public void RestoreOriginalAccent()
        {
            if (!(store.Load() is ThemeSnapshot original))
            {
                return;
            }

            var colorIsOurs = store.LastWrittenAccent is Rgb written && theme.Accent == written;
            theme.Restore(original, colorIsOurs ? ThemeKeys.Prevalence.Concat(ThemeKeys.Colors) : ThemeKeys.Prevalence);
            store.LastWrittenAccent = null;
        }
    }
}
