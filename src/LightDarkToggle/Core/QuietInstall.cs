// Written by Claude (Claude Sonnet 5.6) on 29 Dec, 2026, for Alex Larkin.
// Copyright © 2026 SIL Global
// SPDX-License-Identifier: MIT

using System;

namespace LightDarkToggle.Core
{
    /// <summary>"--install --quiet": installs or updates with nobody to ask.</summary>
    public static class QuietInstall
    {
        /// <summary>False, having changed nothing and logged why, if a person would have to decide.</summary>
        public static bool Run(
            Installer installer, IHotKeyProbe probe, InstallPaths paths, WindowsTheme theme, Version running,
            string sourceExe, ILog log)
        {
            installer.LockedFileWait = Installer.UnattendedFileWait;
            var ran = false;
            theme.AsOneChange(() => ran = Put(installer, probe, paths, theme, running, sourceExe, log));
            return ran;
        }

        private static bool Put(
            Installer installer, IHotKeyProbe probe, InstallPaths paths, WindowsTheme theme, Version running,
            string sourceExe, ILog log)
        {
            var state = installer.State(running);
            if (state == InstallState.RunningIsOlder)
            {
                log.Error("Nothing was installed: a newer version is already installed.");
                return false;
            }

            var file = SettingsFile.Read(paths.SettingsPath);
            if (file.Settings == null && !file.FileMissing)
            {
                log.Error($"Nothing was installed: the settings file has a mistake: {paths.SettingsPath}");
                return false;
            }

            var installed = state != InstallState.NotInstalled;
            // Settings and keys left from an earlier installation are used too.
            var settings = file.Settings ?? Settings.FirstRun(theme);
            var keys = installed ? installer.InstalledHotKey : installer.KeptHotKey;
            if (keys == null)
            {
                keys = HotKey.Default;
                var ours = new[] { paths.ToggleShortcut, paths.SettingsShortcut, paths.DesktopShortcut };
                if (probe.ShortcutUsing(keys.Value, ours) is string other)
                {
                    log.Error($"Nothing was installed: {keys.Value.Display} is already used by \"{other}\".");
                    return false;
                }
            }

            if (installed)
            {
                installer.Update(sourceExe, settings, keys.Value);
            }
            else
            {
                installer.Install(sourceExe, settings, keys.Value);
            }

            return true;
        }
    }
}
