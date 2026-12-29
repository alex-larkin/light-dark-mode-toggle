// Written by Claude (Claude Sonnet 5.6) on 28 Dec, 2026, for Alex Larkin.
// Copyright © 2026 SIL Global
// SPDX-License-Identifier: MIT

using System;
using System.Linq;

namespace LightDarkToggle.Core
{
    /// <summary>What the shortcut key does: switch the mode, then apply the accent rules.</summary>
    public static class ToggleCommand
    {
        /// <summary>Throws only if the mode itself cannot be changed; other problems are logged.</summary>
        public static void Run(WindowsTheme theme, AccentApplier applier, string settingsPath, ILog log) =>
            theme.AsOneChange(() => Switch(theme, applier, settingsPath, log));

        private static void Switch(WindowsTheme theme, AccentApplier applier, string settingsPath, ILog log)
        {
            var dark = !theme.IsDark;
            theme.SetDark(dark);

            try
            {
                var result = SettingsFile.Read(settingsPath);
                if (result.Settings != null)
                {
                    applier.Apply(result.Settings, dark);
                }
                else if (result.FileMissing)
                {
                    log.Error($"No settings file, so the accent is unchanged: {settingsPath}");
                }
                else
                {
                    var problems = result.Problems.Select(p => $"line {p.Line} {p.StringId} \"{p.Value}\"");
                    log.Error($"Bad settings file, so the accent is unchanged: {string.Join("; ", problems)}");
                }
            }
            catch (Exception e)
            {
                log.Error("Could not apply the accent.", e);
            }

            theme.Announce();
        }
    }
}
