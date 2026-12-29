// Written by Claude (Claude Sonnet 5.6) on 29 Dec, 2026, for Alex Larkin.
// Copyright © 2026 SIL Global
// SPDX-License-Identifier: MIT

using System.Collections.Generic;

namespace LightDarkToggle.Core
{
    /// <summary>What a .lnk file holds.</summary>
    public sealed class Shortcut
    {
        /// <summary>The .lnk file itself.</summary>
        public string Path { get; set; } = "";

        public string Target { get; set; } = "";

        public string Arguments { get; set; } = "";

        public string IconPath { get; set; } = "";

        public string Description { get; set; } = "";

        /// <summary>Null for no shortcut key, or for one this app would not set.</summary>
        public HotKey? HotKey { get; set; }
    }

    public interface IShortcuts
    {
        /// <summary>Creates or replaces the file at <see cref="Shortcut.Path"/>. Its folder must exist.</summary>
        void Write(Shortcut s);

        /// <summary>Null if the file is missing or cannot be read.</summary>
        Shortcut? Read(string path);
    }

    /// <summary>Finds out whether shortcut keys are free to use.</summary>
    public interface IHotKeyProbe
    {
        /// <summary>
        /// The name of a Desktop or Start menu shortcut that has these keys, or null. The paths given are
        /// not looked at.
        /// </summary>
        string? ShortcutUsing(HotKey key, IEnumerable<string> ignorePaths);

        /// <summary>True if Windows says a program has already taken these keys.</summary>
        bool IsRegisteredElsewhere(HotKey key);

        /// <summary>The character these keys type on one of the installed keyboard layouts, or null.</summary>
        char? CharacterTypedBy(HotKey key);
    }
}
