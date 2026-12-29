// Written by Claude (Claude Sonnet 5.6) on 28 Dec, 2026, for Alex Larkin.
// Copyright © 2026 SIL Global
// SPDX-License-Identifier: MIT

using System.Linq;

namespace LightDarkToggle.Core
{
    /// <summary>"Try it": switches the real theme and can put everything back as it was.</summary>
    public sealed class TrySession
    {
        private readonly WindowsTheme theme;
        private readonly AccentApplier applier;
        private readonly OriginalThemeStore store;

        // What to go back to; null when nothing is being tried.
        private Start? start;

        public TrySession(WindowsTheme theme, AccentApplier applier, OriginalThemeStore store)
        {
            this.theme = theme;
            this.applier = applier;
            this.store = store;
        }

        public bool IsActive => start != null;

        public void Toggle(Settings settings)
        {
            start ??= new Start(theme.Capture(), store.LastWrittenAccent, store.Load() != null);

            var dark = !theme.IsDark;
            try
            {
                theme.SetDark(dark);
                if (settings.AccentColor == null)
                {
                    // Undo any tried color first, so a color chosen in Windows is what gets judged.
                    RestoreColors();
                    applier.RestoreOriginalAccent();
                }

                applier.Apply(settings, dark);
            }
            finally
            {
                theme.Announce();
            }
        }

        /// <summary>
        /// Puts back the colors and where they show, but not the mode, and goes on trying. Not announced.
        /// </summary>
        public void RestoreColors()
        {
            if (start == null)
            {
                return;
            }

            theme.Restore(start.Theme, ThemeKeys.Prevalence.Concat(ThemeKeys.Colors));
            store.LastWrittenAccent = start.LastWrittenAccent;
        }

        /// <summary>Ends the trial and leaves everything as it is now.</summary>
        public void Keep() => start = null;

        public void Cancel()
        {
            if (start == null)
            {
                return;
            }

            theme.Restore(start.Theme, includeMode: true);
            if (start.HadBackup)
            {
                store.LastWrittenAccent = start.LastWrittenAccent;
            }
            else
            {
                store.Clear();
            }

            start = null;
            theme.Announce();
        }

        private sealed class Start
        {
            public Start(ThemeSnapshot theme, Rgb? lastWrittenAccent, bool hadBackup)
            {
                Theme = theme;
                LastWrittenAccent = lastWrittenAccent;
                HadBackup = hadBackup;
            }

            public ThemeSnapshot Theme { get; }

            public Rgb? LastWrittenAccent { get; }

            public bool HadBackup { get; }
        }
    }
}
