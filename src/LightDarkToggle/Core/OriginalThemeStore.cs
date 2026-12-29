// Written by Claude (Claude Sonnet 5.6) on 28 Dec, 2026, for Alex Larkin.
// Copyright © 2026 SIL Global
// SPDX-License-Identifier: MIT

using System.Linq;

namespace LightDarkToggle.Core
{
    /// <summary>
    /// The theme as it was before the app first changed it, and the accent the app last wrote. Both
    /// are kept under the app's own registry key.
    /// </summary>
    public sealed class OriginalThemeStore
    {
        private const string BackupKey = ThemeKeys.App + @"\Original";
        private const string Complete = "Complete";
        private const string LastWritten = "LastWrittenAccent";

        private readonly IRegistry registry;

        public OriginalThemeStore(IRegistry registry) => this.registry = registry;

        public Rgb? LastWrittenAccent
        {
            get => registry.Get(ThemeKeys.App, LastWritten)?.AsNumber() is uint number
                ? Rgb.FromAbgr(number)
                : (Rgb?)null;
            set
            {
                if (value is Rgb color)
                {
                    registry.Set(ThemeKeys.App, LastWritten, RegistryEntry.DWord(color.ToAbgr()));
                }
                else
                {
                    registry.DeleteValue(ThemeKeys.App, LastWritten);
                }
            }
        }

        /// <summary>An existing backup is never overwritten.</summary>
        public void SaveIfNone(ThemeSnapshot snapshot)
        {
            if (IsSaved)
            {
                return;
            }

            // A value that was missing is simply left out, so clear anything a cut-off save wrote.
            registry.DeleteKey(BackupKey);
            foreach (var value in ThemeKeys.All)
            {
                if (snapshot[value] is RegistryEntry entry)
                {
                    registry.Set(BackupKey, NameOf(value), entry);
                }
            }

            // Written last: without it the backup counts as absent.
            registry.Set(BackupKey, Complete, RegistryEntry.DWord(1));
        }

        /// <summary>Null if nothing was saved.</summary>
        public ThemeSnapshot? Load() => IsSaved
            ? new ThemeSnapshot(ThemeKeys.All.ToDictionary(value => value, value => registry.Get(BackupKey, NameOf(value))))
            : null;

        /// <summary>Removes the backup and the last written accent.</summary>
        public void Clear() => registry.DeleteKey(ThemeKeys.App);

        private bool IsSaved => registry.Get(BackupKey, Complete) != null;

        // Two theme values are both called ColorPrevalence, so the name includes the key.
        private static string NameOf(ThemeValue value) => value.Key + "\\" + value.Name;
    }
}
