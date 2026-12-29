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
            if (start == null)
            {
                start = new Start(theme.Capture(), theme.Accent, store.LastWrittenAccent, store.Load() != null);
            }
            else if (ChangedInWindows(start))
            {
                TakeColorsAsTheyAreNow(start);
            }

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
                try
                {
                    start.Written = theme.Accent;
                }
                finally
                {
                    theme.Announce();
                }
            }
        }

        /// <summary>
        /// Puts back the colors and where they show, but not the mode, and goes on trying. A color picked
        /// in Windows since the last try is left alone. Not announced.
        /// </summary>
        public void RestoreColors()
        {
            if (start == null)
            {
                return;
            }

            if (ChangedInWindows(start))
            {
                theme.Restore(start.Theme, ThemeKeys.Prevalence);
                PutBackRecord(start);
            }
            else
            {
                theme.Restore(start.Theme, ThemeKeys.Prevalence.Concat(ThemeKeys.Colors));
                store.LastWrittenAccent = start.LastWrittenAccent;
            }
        }

        /// <summary>Ends the trial and leaves everything as it is now.</summary>
        public void Keep() => start = null;

        public void Cancel()
        {
            if (start == null)
            {
                return;
            }

            try
            {
                var values = ChangedInWindows(start) ? ThemeKeys.Mode.Concat(ThemeKeys.Prevalence) : ThemeKeys.All;
                theme.Restore(start.Theme, values);
                PutBackRecord(start);
                start = null;
            }
            finally
            {
                theme.Announce();
            }
        }

        // The accent is no longer the one the last try left, so someone picked it in Windows.
        private bool ChangedInWindows(Start from) => theme.Accent != from.Written;

        // The colors picked in Windows become the ones to go back to. A backup made by this trial is from
        // before them, so it goes, and the next change saves a new one.
        private void TakeColorsAsTheyAreNow(Start from)
        {
            var now = theme.Capture();
            from.Theme = new ThemeSnapshot(ThemeKeys.All.ToDictionary(
                value => value, value => ThemeKeys.Colors.Contains(value) ? now[value] : from.Theme[value]));
            from.Written = theme.Accent;
            if (!from.HadBackup)
            {
                theme.Restore(from.Theme, ThemeKeys.Prevalence);
                store.Clear();
            }
        }

        // The app's record of what it wrote, as it was before the trial.
        private void PutBackRecord(Start from)
        {
            if (from.HadBackup)
            {
                store.LastWrittenAccent = from.LastWrittenAccent;
            }
            else
            {
                store.Clear();
            }
        }

        private sealed class Start
        {
            public Start(ThemeSnapshot theme, Rgb? accent, Rgb? lastWrittenAccent, bool hadBackup)
            {
                Theme = theme;
                Written = accent;
                LastWrittenAccent = lastWrittenAccent;
                HadBackup = hadBackup;
            }

            public ThemeSnapshot Theme { get; set; }

            /// <summary>The accent as the last try left it.</summary>
            public Rgb? Written { get; set; }

            public Rgb? LastWrittenAccent { get; }

            public bool HadBackup { get; }
        }
    }
}
