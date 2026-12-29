// Written by Claude (Claude Sonnet 5.6) on 28 Dec, 2026, for Alex Larkin.
// Copyright © 2026 SIL Global
// SPDX-License-Identifier: MIT

namespace LightDarkToggle.Core
{
    /// <summary>What the user chose in the settings file.</summary>
    public sealed class Settings
    {
        public Settings(Rgb? accentColor, bool darkModeUseAccent, bool lightModeUseAccent)
        {
            AccentColor = accentColor;
            DarkModeUseAccent = darkModeUseAccent;
            LightModeUseAccent = lightModeUseAccent;
        }

        /// <summary>Null means "windows": keep the current Windows accent color.</summary>
        public Rgb? AccentColor { get; }

        public bool DarkModeUseAccent { get; }

        public bool LightModeUseAccent { get; }

        public bool UseAccentIn(bool dark) => dark ? DarkModeUseAccent : LightModeUseAccent;

        /// <summary>
        /// What is offered before anything is saved: the Windows color, shown in dark mode if it shows now.
        /// </summary>
        public static Settings FirstRun(WindowsTheme theme) =>
            new Settings(null, darkModeUseAccent: theme.AccentShown, lightModeUseAccent: false);
    }
}
