// Written by Claude (Claude Sonnet 5.6) on 28 Dec, 2026, for Alex Larkin.
// Copyright © 2026 SIL Global
// SPDX-License-Identifier: MIT

using System;
using System.Collections.Generic;
using LightDarkToggle.Core;
using Microsoft.Win32;

namespace LightDarkToggle.Tests.Fakes
{
    public sealed class FakeBroadcaster : IBroadcaster
    {
        public int Count { get; private set; }

        public void ThemeChanged() => Count++;
    }

    public sealed class FakeLog : ILog
    {
        public List<string> Errors { get; } = new List<string>();

        public void Error(string message, Exception? e = null) => Errors.Add($"{message} {e?.Message}");
    }

    /// <summary>A theme, its backup store and the accent rules over one fake registry.</summary>
    public sealed class FakeWindows
    {
        public const string Personalize = @"SOFTWARE\Microsoft\Windows\CurrentVersion\Themes\Personalize";
        public const string Dwm = @"SOFTWARE\Microsoft\Windows\DWM";
        public const string Accent = @"SOFTWARE\Microsoft\Windows\CurrentVersion\Explorer\Accent";
        public const string Desktop = @"Control Panel\Desktop";

        /// <summary>#E81123 as Windows stores it.</summary>
        public const int Red = unchecked((int)0xFF2311E8);

        /// <summary>#0078D7 as Windows stores it.</summary>
        public const int Blue = unchecked((int)0xFFD77800);

        public FakeWindows()
        {
            Theme = new WindowsTheme(Registry, Broadcaster);
            Store = new OriginalThemeStore(Registry);
            Applier = new AccentApplier(Theme, Store);
        }

        public FakeRegistry Registry { get; } = new FakeRegistry();

        public FakeBroadcaster Broadcaster { get; } = new FakeBroadcaster();

        public WindowsTheme Theme { get; }

        public OriginalThemeStore Store { get; }

        public AccentApplier Applier { get; }

        public void DWord(string key, string name, int value) =>
            Registry.Set(key, name, new RegistryEntry(value, RegistryValueKind.DWord));

        /// <summary>
        /// A light-mode PC with a red accent, as seen on a real one: AccentColorInactive is a QWORD
        /// and AutoColorization is missing.
        /// </summary>
        public FakeWindows WithRedAccent()
        {
            DWord(Personalize, "AppsUseLightTheme", 1);
            DWord(Personalize, "SystemUsesLightTheme", 1);
            DWord(Personalize, "ColorPrevalence", 0);
            DWord(Dwm, "ColorPrevalence", 0);
            DWord(Dwm, "AccentColor", Red);
            Registry.Set(Dwm, "AccentColorInactive", new RegistryEntry(0xFF2311E8L, RegistryValueKind.QWord));
            Registry.Set(Accent, "AccentPalette", new RegistryEntry(WindowsPalette(), RegistryValueKind.Binary));
            DWord(Accent, "AccentColorMenu", Red);
            DWord(Accent, "StartColorMenu", 0x00112233);
            return this;
        }

        /// <summary>Not what the app would generate, so a rewrite shows.</summary>
        public static byte[] WindowsPalette()
        {
            var palette = new byte[32];
            for (var i = 0; i < palette.Length; i++)
            {
                palette[i] = (byte)i;
            }

            return palette;
        }
    }
}
