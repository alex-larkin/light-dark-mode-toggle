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

        public void Toggle(Settings settings) => theme.AsOneChange(() => Switch(settings));

        /// <summary>
        /// Puts back the colors and where they show, but not the mode, and goes on trying. A color picked
        /// in Windows since the last try is left alone. Not announced.
        /// </summary>
        public void RestoreColors() => theme.AsOneChange(PutBackColors);

        /// <summary>Ends the trial and leaves everything as it is now.</summary>
        public void Keep() => start = null;

        public void Cancel() => theme.AsOneChange(PutBackEverything);

        private void Switch(Settings settings)
        {
            if (start == null)
            {
                start = new Start(theme.Capture(), theme.Accent, store.LastWrittenAccent, store.Load() != null);
            }
            else if (ChangedInWindows(start))
            {
                TakeColorsAsTheyAreNow(start);
            }

            start.Before = start.Written;
            var dark = !theme.IsDark;
            try
            {
                theme.SetDark(dark);
                if (settings.AccentColor == null)
                {
                    // Undo any tried color first, so a color chosen in Windows is what gets judged.
                    // Not PutBackColors: Before has moved on, so asking again could mistake the accent
                    // Windows is still putting back for a picked one.
                    PutBackStartColors(start);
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

        private void PutBackColors()
        {
            if (start == null)
            {
                return;
            }

            if (ChangedInWindows(start))
            {
                var ours = applier.ColorIsOurs;
                theme.Restore(start.Theme, ThemeKeys.Prevalence);
                PutBackRecord(start, keep: ours);
            }
            else
            {
                PutBackStartColors(start);
            }
        }

        private void PutBackStartColors(Start from)
        {
            theme.Restore(from.Theme, ThemeKeys.Prevalence.Concat(ThemeKeys.Colors));
            store.LastWrittenAccent = from.LastWrittenAccent;
        }

        private void PutBackEverything()
        {
            if (start == null)
            {
                return;
            }

            try
            {
                var changed = ChangedInWindows(start);
                // Asked before restoring, while the accent is still the one in question.
                var ours = changed && applier.ColorIsOurs;
                theme.Restore(start.Theme, changed ? ThemeKeys.Mode.Concat(ThemeKeys.Prevalence) : ThemeKeys.All);
                PutBackRecord(start, keep: ours);
                start = null;
            }
            finally
            {
                theme.Announce();
            }
        }

        // The accent is not one the last try left, so someone picked it in Windows, or the shortcut key
        // wrote it. Just after a try, Windows can still give the accent from before it, so that one does
        // not count either. The price: someone who picks exactly that color in Windows during a trial is
        // taken not to have picked one.
        private bool ChangedInWindows(Start from) => theme.Accent != from.Written && theme.Accent != from.Before;

        // The new colors become the ones to go back to. A backup made by this trial is from
        // before them, so it goes, and the next change saves a new one.
        private void TakeColorsAsTheyAreNow(Start from)
        {
            var now = theme.Capture();
            from.Theme = new ThemeSnapshot(ThemeKeys.All.ToDictionary(
                value => value, value => ThemeKeys.Colors.Contains(value) ? now[value] : from.Theme[value]));
            from.Written = theme.Accent;
            if (applier.ColorIsOurs)
            {
                from.LastWrittenAccent = store.LastWrittenAccent;
            }

            if (!from.HadBackup)
            {
                theme.Restore(from.Theme, ThemeKeys.Prevalence);
                store.Clear();
            }
        }

        // The app's record of what it wrote, as it was before the trial. It is kept as it is if the
        // shortcut key wrote the accent since, or uninstalling would take that color for one from Windows.
        private void PutBackRecord(Start from, bool keep)
        {
            if (!from.HadBackup)
            {
                store.Clear();
            }
            else if (!keep)
            {
                store.LastWrittenAccent = from.LastWrittenAccent;
            }
        }

        private sealed class Start
        {
            public Start(ThemeSnapshot theme, Rgb? accent, Rgb? lastWrittenAccent, bool hadBackup)
            {
                Theme = theme;
                Written = accent;
                Before = accent;
                LastWrittenAccent = lastWrittenAccent;
                HadBackup = hadBackup;
            }

            public ThemeSnapshot Theme { get; set; }

            /// <summary>The accent as the last try left it.</summary>
            public Rgb? Written { get; set; }

            /// <summary>The accent from before the last try.</summary>
            public Rgb? Before { get; set; }

            public Rgb? LastWrittenAccent { get; set; }

            public bool HadBackup { get; }
        }
    }
}
