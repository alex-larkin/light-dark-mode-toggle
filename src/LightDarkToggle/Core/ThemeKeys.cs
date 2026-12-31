// Written by Claude (Claude Sonnet 5.6) on 28 Dec, 2026, for Alex Larkin.
// Copyright © 2026 SIL Global
// SPDX-License-Identifier: MIT

using System.Collections.Generic;
using System.Linq;

namespace LightDarkToggle.Core
{
    /// <summary>Where one value lives under HKCU.</summary>
    public readonly struct ThemeValue
    {
        public ThemeValue(string key, string name)
        {
            Key = key;
            Name = name;
        }

        public string Key { get; }

        public string Name { get; }
    }

    /// <summary>The registry values that make up the Windows theme, and the app's own key.</summary>
    public static class ThemeKeys
    {
        private const string Personalize = @"SOFTWARE\Microsoft\Windows\CurrentVersion\Themes\Personalize";
        private const string Dwm = @"SOFTWARE\Microsoft\Windows\DWM";
        private const string ExplorerAccent = @"SOFTWARE\Microsoft\Windows\CurrentVersion\Explorer\Accent";
        private const string ControlPanelDesktop = @"Control Panel\Desktop";

        /// <summary>The app's own key: the backup of the original theme and the last color written.</summary>
        public const string App = @"Software\LightDarkModeToggle";

        public static readonly ThemeValue AppsUseLightTheme = new ThemeValue(Personalize, "AppsUseLightTheme");
        public static readonly ThemeValue SystemUsesLightTheme = new ThemeValue(Personalize, "SystemUsesLightTheme");

        /// <summary>The accent on Start and the taskbar.</summary>
        public static readonly ThemeValue TaskbarPrevalence = new ThemeValue(Personalize, "ColorPrevalence");

        /// <summary>The accent on title bars.</summary>
        public static readonly ThemeValue TitleBarPrevalence = new ThemeValue(Dwm, "ColorPrevalence");

        public static readonly ThemeValue AccentColor = new ThemeValue(Dwm, "AccentColor");
        public static readonly ThemeValue AccentColorInactive = new ThemeValue(Dwm, "AccentColorInactive");
        public static readonly ThemeValue AccentPalette = new ThemeValue(ExplorerAccent, "AccentPalette");
        public static readonly ThemeValue AccentColorMenu = new ThemeValue(ExplorerAccent, "AccentColorMenu");
        public static readonly ThemeValue StartColorMenu = new ThemeValue(ExplorerAccent, "StartColorMenu");

        /// <summary>Whether Windows picks the accent from the wallpaper.</summary>
        public static readonly ThemeValue AutoColorization = new ThemeValue(ControlPanelDesktop, "AutoColorization");

        public static readonly IReadOnlyList<ThemeValue> Mode = new[] { AppsUseLightTheme, SystemUsesLightTheme };

        public static readonly IReadOnlyList<ThemeValue> Prevalence = new[] { TaskbarPrevalence, TitleBarPrevalence };

        /// <summary>
        /// The color itself, including whether Windows chooses it. AccentColor is last, so that it is
        /// restored last: while it still holds the app's color, a restore that failed partway can be run
        /// again.
        /// </summary>
        public static readonly IReadOnlyList<ThemeValue> Colors = new[]
        {
            AccentColorInactive, AccentPalette, AccentColorMenu, StartColorMenu, AutoColorization, AccentColor,
        };

        public static readonly IReadOnlyList<ThemeValue> All = Mode.Concat(Prevalence).Concat(Colors).ToArray();
    }
}
