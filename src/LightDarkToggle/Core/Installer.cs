// Written by Claude (Claude Sonnet 5.6) on 29 Dec, 2026, for Alex Larkin.
// Copyright © 2026 SIL Global
// SPDX-License-Identifier: MIT

using System;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Runtime.ExceptionServices;
using System.Text.RegularExpressions;
using System.Threading;
using Microsoft.Win32;

namespace LightDarkToggle.Core
{
    public enum InstallState
    {
        NotInstalled,
        SameVersion,
        RunningIsNewer,
        RunningIsOlder,
    }

    /// <summary>How far <see cref="Installer.Uninstall"/> got.</summary>
    public enum UninstallResult
    {
        Finished,

        /// <summary>The exe is still there, and so is the installed apps entry, so uninstalling can be run again.</summary>
        AppRemains,

        /// <summary>The app is gone, but the original colors could not be put back. Their backup is kept.</summary>
        ColorsNotRestored,

        /// <summary>The exe is gone, but the installed apps entry is still there.</summary>
        EntryRemains,
    }

    /// <summary>Something the user can put right; <see cref="StringId"/> says what.</summary>
    public sealed class InstallException : Exception
    {
        public InstallException(string stringId)
            : base(stringId) => StringId = stringId;

        public string StringId { get; }
    }

    /// <summary>
    /// Installs the app for one user, saves its settings, updates it and uninstalls it. It deletes only
    /// files the app creates, by exact name, and removes only the app's own folders, once empty. A failed
    /// install, save or update puts back what was there before.
    /// </summary>
    public sealed class Installer
    {
        private const string UninstallKey = @"Software\Microsoft\Windows\CurrentVersion\Uninstall\LightDarkToggle";
        private const string DisplayName = "DisplayName";
        private const string DisplayVersion = "DisplayVersion";
        private const string ToggleArgument = "--toggle";
        private const string SettingsArgument = "--settings";

        // In the app's own key while the Start menu entry is gone, in case the process ends before it is back.
        private const string PendingKeys = "PendingShortcutKeys";

        private static readonly Rgb DefaultIconColor = new Rgb(0x00, 0x78, 0xD7);

        // The names this app gives its icons, and the temporary file of one being written; anything else in the folder is someone else's.
        private static readonly Regex IconName = new Regex(@"^icon-[0-9A-F]{6}\.ico(\.tmp)?$", RegexOptions.IgnoreCase);

        private static readonly string[] Guides = { "guide-eng.pdf", "guide-spa.pdf" };

        private static readonly TimeSpan RetryPause = TimeSpan.FromMilliseconds(250);

        private readonly InstallPaths paths;
        private readonly IRegistry registry;
        private readonly IShortcuts shortcuts;
        private readonly IHotKeyProbe probe;
        private readonly WindowsTheme theme;
        private readonly OriginalThemeStore store;
        private readonly AccentApplier applier;
        private readonly Action<string, Rgb> writeIcon;
        private readonly Action<string> itemChanged;
        private readonly Version version;
        private readonly ILog log;

        // Since the Start menu entry was last deleted here (null if it was not), and the keys it had.
        private Stopwatch? sinceEntryDeleted;
        private HotKey? deletedKeys;

        /// <param name="probe">Asked only whether Windows has let go of a deleted entry's keys.</param>
        /// <param name="writeIcon">Saves the app's icon, in a color, to a path.</param>
        /// <param name="itemChanged">Tells Windows that what a path shows has changed.</param>
        /// <param name="version">The version of the running app.</param>
        public Installer(
            InstallPaths paths, IRegistry registry, IShortcuts shortcuts, IHotKeyProbe probe, WindowsTheme theme,
            Action<string, Rgb> writeIcon, Action<string> itemChanged, Version version, ILog log)
        {
            this.paths = paths;
            this.registry = registry;
            this.shortcuts = shortcuts;
            this.probe = probe;
            this.theme = theme;
            store = new OriginalThemeStore(registry);
            applier = new AccentApplier(theme, store);
            this.writeIcon = writeIcon;
            this.itemChanged = itemChanged;
            this.version = ThreeParts(version);
            this.log = log;
        }

        /// <summary>
        /// The <see cref="LockedFileWait"/> for a run with no window to freeze. A shortcut press keeps the
        /// exe in use while it waits its turn (up to 10 s) and then announces (over 9 s on one PC), with
        /// nothing on screen to close.
        /// </summary>
        public static readonly TimeSpan UnattendedFileWait = TimeSpan.FromSeconds(20);

        /// <summary>How long to wait for a closing program or antivirus to let go of the exe.</summary>
        public TimeSpan LockedFileWait { get; set; } = TimeSpan.FromSeconds(5);

        /// <summary>
        /// How long at least after deleting the Start menu entry to create it again. Windows drops a
        /// shortcut's keys about a second after its file is deleted or changed, even if a new one has been
        /// saved by then.
        /// </summary>
        public TimeSpan ShortcutRenewalWait { get; set; } = TimeSpan.FromSeconds(3);

        /// <summary>
        /// The longest to wait, after a deletion, for Windows to let go of the deleted entry's keys. It takes
        /// longer than usual while Explorer is busy, and it would then drop the keys of a new entry too.
        /// Writing the accent keeps it busy for about 10 s, and longer just after "Try it" has done so.
        /// </summary>
        public TimeSpan KeysReleaseLimit { get; set; } = TimeSpan.FromSeconds(20);

        /// <summary>
        /// How long after creating the Start menu entry to change the theme, which keeps Explorer busy.
        /// </summary>
        public TimeSpan ShortcutSettleWait { get; set; } = TimeSpan.FromSeconds(2);

        /// <summary>Does all the waiting for the entry. Tests look around here, without waiting.</summary>
        public Action<TimeSpan> Pause { get; set; } = Thread.Sleep;

        /// <summary>
        /// Runs once the new exe is written beside the old one, with its path, before it is swapped in. Tests
        /// stand in for antivirus software here.
        /// </summary>
        public Action<string> ExeWritten { get; set; } = _ => { };

        /// <summary>The keys on the Start menu entry; null if there are none to read.</summary>
        public HotKey? InstalledHotKey => File.Exists(paths.ToggleShortcut)
            ? shortcuts.Read(paths.ToggleShortcut)?.HotKey
            : PendingHotKey();

        /// <summary>
        /// The keys on a Start menu entry left from an earlier installation; null unless it still points to
        /// the app.
        /// </summary>
        public HotKey? KeptHotKey =>
            !File.Exists(paths.ToggleShortcut) ? PendingHotKey()
            : shortcuts.Read(paths.ToggleShortcut) is Shortcut left
                && string.Equals(left.Target, paths.ExePath, StringComparison.OrdinalIgnoreCase)
                ? left.HotKey
                : null;

        /// <summary>The message for an uninstall that did not finish.</summary>
        public static string ProblemId(UninstallResult result) => result switch
        {
            UninstallResult.AppRemains => "error_uninstall_incomplete",
            UninstallResult.EntryRemains => "error_uninstall_entry",
            _ => "error_uninstall_colors",
        };

        public InstallState State(Version running)
        {
            // An exe with neither entry is left from a first install that was cut off.
            if (!File.Exists(paths.ExePath)
                || (!File.Exists(paths.ToggleShortcut) && !File.Exists(paths.SettingsShortcut) && !HasUninstallEntry()))
            {
                return InstallState.NotInstalled;
            }

            // Without a version to compare, offer an update, which repairs the entry.
            if (!Version.TryParse(InstalledVersionText(), out var installed))
            {
                return InstallState.RunningIsNewer;
            }

            var comparison = ThreeParts(running).CompareTo(ThreeParts(installed));
            return comparison == 0 ? InstallState.SameVersion
                : comparison > 0 ? InstallState.RunningIsNewer
                : InstallState.RunningIsOlder;
        }

        /// <param name="beforeTheme">
        /// Runs once the Start menu entry has settled, directly before the first theme write here. A failure
        /// puts the theme back as this left it. For <see cref="Save"/> and <see cref="Update"/> too.
        /// </param>
        /// <param name="windowsColor">
        /// With the Windows color chosen, the color for the icon, which is worked out before
        /// <paramref name="beforeTheme"/> runs. Give it if the theme cannot tell yet; null to read the theme.
        /// </param>
        public void Install(
            string sourceExe, Settings settings, HotKey hotKey, Action? beforeTheme = null,
            Rgb? windowsColor = null) => Put(
            sourceExe, settings, hotKey, createDesktopIcon: true, restoreAccent: settings.AccentColor == null,
            beforeTheme, windowsColor);

        public void Save(Settings settings, HotKey hotKey, Action? beforeTheme = null, Rgb? windowsColor = null)
        {
            RequireInstalled();
            Put(
                null, settings, hotKey, createDesktopIcon: false, restoreAccent: settings.AccentColor == null,
                beforeTheme, windowsColor);
        }

        public void Update(
            string sourceExe, Settings settings, HotKey hotKey, Action? beforeTheme = null, Rgb? windowsColor = null)
        {
            RequireInstalled();

            // An update keeps the settings, so the original accent comes back only if "windows" is new.
            var newlyWindows = settings.AccentColor == null
                && SettingsFile.Read(paths.SettingsPath).Settings?.AccentColor != null;
            Put(
                sourceExe, settings, hotKey, createDesktopIcon: false, restoreAccent: newlyWindows, beforeTheme,
                windowsColor);
        }

        /// <summary>
        /// Removes the app and brings back the original accent, staying in the current mode. Throws, having
        /// removed nothing, if the exe is in use. After that it carries on past whatever fails, and says
        /// what is left. An app that remains is reported ahead of colors that were not restored.
        /// </summary>
        public UninstallResult Uninstall()
        {
            MakeWritable(paths.ExePath);
            if (!WaitUntilFree(paths.ExePath))
            {
                throw new InstallException("error_app_is_open");
            }

            // First, so that whatever fails from here on is in a new log that stays.
            Delete(paths.LogPath);
            var restored = RestoreTheme();

            Delete(paths.ToggleShortcut);
            Delete(paths.SettingsShortcut);
            BestEffort("remove the desktop icon", () =>
            {
                if (IsOurs(paths.DesktopShortcut))
                {
                    File.Delete(paths.DesktopShortcut);
                }
            });

            Delete(paths.SettingsPath);
            Delete(paths.SettingsPath + ".tmp");
            DeleteIcons(keep: null);
            Delete(paths.ToggleIcon);
            Delete(paths.ToggleIcon + ".tmp");
            foreach (var guide in Guides)
            {
                Delete(Path.Combine(paths.DataFolder, guide));
                Delete(Path.Combine(paths.DataFolder, guide + ".tmp"));
            }

            BestEffort("remove " + paths.ExePath, DeleteExe);
            Delete(paths.ExePath + ".tmp");

            RemoveIfEmpty(paths.ProgramFolder);
            RemoveIfEmpty(paths.DataFolder);
            RemoveIfEmpty(paths.SettingsFolder);

            // Last, and only once the exe is gone, so that an unfinished uninstall can be run again.
            if (File.Exists(paths.ExePath))
            {
                return UninstallResult.AppRemains;
            }

            if (!BestEffort("remove the installed apps entry", () => registry.DeleteKey(UninstallKey)))
            {
                return UninstallResult.EntryRemains;
            }

            return restored ? UninstallResult.Finished : UninstallResult.ColorsNotRestored;
        }

        private static Version ThreeParts(Version v) => new Version(v.Major, v.Minor, Math.Max(v.Build, 0));

        private static bool SamePath(string first, string second) => string.Equals(
            Path.GetFullPath(first), Path.GetFullPath(second), StringComparison.OrdinalIgnoreCase);

        private void RequireInstalled()
        {
            if (!File.Exists(paths.ExePath))
            {
                throw new InvalidOperationException("The app is not installed.");
            }
        }

        // What Install, Save and Update share, with the undoing. sourceExe is null for a save.
        private void Put(
            string? sourceExe, Settings settings, HotKey hotKey, bool createDesktopIcon, bool restoreAccent,
            Action? beforeTheme, Rgb? windowsColor) => theme.AsOneChange(() => Write(
                sourceExe, settings, hotKey, createDesktopIcon, restoreAccent, beforeTheme, windowsColor));

        private void Write(
            string? sourceExe, Settings settings, HotKey hotKey, bool createDesktopIcon, bool restoreAccent,
            Action? beforeTheme, Rgb? windowsColor)
        {
            var color = settings.AccentColor
                ?? windowsColor
                ?? (restoreAccent ? applier.AccentAfterRestore() : theme.Accent)
                ?? DefaultIconColor;
            var icon = Path.Combine(paths.DataFolder, $"icon-{color.ToHex().Substring(1)}.ico");
            var rollback = new Rollback(log);
            try
            {
                // The likeliest step to fail goes first, and the theme last, to leave little to undo.
                if (sourceExe != null)
                {
                    CopyExe(sourceExe, rollback);
                }

                rollback.CreateFolder(paths.SettingsFolder);
                rollback.KeepFile(paths.SettingsPath);
                rollback.KeepFile(paths.SettingsPath + ".tmp");
                SettingsFile.Write(paths.SettingsPath, settings);

                rollback.CreateFolder(paths.DataFolder);
                rollback.KeepFile(icon);
                writeIcon(icon, color);
                WriteToggleIcon(color, rollback);

                // The Start menu entry holds the keys. If it has to change, it is deleted here and created
                // again before the first theme write, beforeTheme's included: writing the theme keeps
                // Explorer too busy to handle the deletion in time. The other work is done during the wait.
                var entry = NewShortcut(paths.ToggleShortcut, ToggleArgument, paths.ToggleIcon, hotKey);
                var renew = !IsAlready(entry);
                if (renew)
                {
                    RemoveEntry(rollback, hotKey);
                }

                WriteShortcut(rollback, NewShortcut(paths.SettingsShortcut, SettingsArgument, icon, null));
                if (createDesktopIcon || IsOurs(paths.DesktopShortcut))
                {
                    WriteShortcut(rollback, NewShortcut(paths.DesktopShortcut, ToggleArgument, icon, null));
                }

                if (sourceExe != null)
                {
                    WriteUninstallEntry(rollback);
                }

                if (renew)
                {
                    CreateEntry(entry);
                }

                beforeTheme?.Invoke();
                rollback.KeepTheme(theme, store);
                if (restoreAccent)
                {
                    applier.RestoreOriginalAccent();
                }

                applier.Apply(settings, theme.IsDark);
                theme.Announce();
            }
            catch (Exception e)
            {
                log.Error("Could not finish, so the changes are being undone.", e);
                rollback.Undo();
                throw;
            }

            // Only now that nothing can bring an old shortcut back.
            DeleteIcons(keep: icon);
        }

        private void CopyExe(string sourceExe, Rollback rollback)
        {
            if (SamePath(sourceExe, paths.ExePath))
            {
                return;
            }

            MakeWritable(paths.ExePath);
            if (!WaitUntilFree(paths.ExePath))
            {
                throw new InstallException("error_app_is_open");
            }

            rollback.CreateFolder(paths.ProgramFolder);
            rollback.KeepFile(paths.ExePath);
            using var source = File.OpenRead(sourceExe);
            FileSwap.Replace(paths.ExePath, source.CopyTo, swap: step =>
            {
                ExeWritten(paths.ExePath + ".tmp");

                // Antivirus software may be scanning the new file.
                if (Retry(step) is Exception e)
                {
                    ExceptionDispatchInfo.Capture(e).Throw();
                }
            });
        }

        // Redrawn in place under one name, so that the Start menu entry can stay as it is.
        private void WriteToggleIcon(Rgb color, Rollback rollback)
        {
            var path = paths.ToggleIcon;
            var before = File.Exists(path) ? File.ReadAllBytes(path) : null;
            var changed = false;

            // Pushed first, so that it runs once the old contents are back.
            rollback.OnUndo(() =>
            {
                if (changed)
                {
                    TellIconChanged();
                }
            });
            rollback.KeepFile(path);
            writeIcon(path, color);
            changed = before == null || !FileSwap.Holds(path, before);
            if (changed)
            {
                TellIconChanged();
            }
        }

        // Or Windows would go on showing the old picture. Only the looks, so a problem stops nothing.
        private void TellIconChanged()
        {
            foreach (var path in new[] { paths.ToggleIcon, paths.ToggleShortcut })
            {
                BestEffort("tell Windows about the new icon of " + path, () => itemChanged(path));
            }
        }

        private Shortcut NewShortcut(string path, string argument, string icon, HotKey? hotKey) => new Shortcut
        {
            Path = path,
            Target = paths.ExePath,
            Arguments = argument,
            IconPath = icon,
            HotKey = hotKey,
        };

        // A shortcut that would not change is not written: saving one over itself can lose its keys.
        private bool IsAlready(Shortcut wanted) =>
            shortcuts.Read(wanted.Path) is Shortcut found
            && string.Equals(found.Target, wanted.Target, StringComparison.OrdinalIgnoreCase)
            && found.Arguments == wanted.Arguments
            && string.Equals(found.IconPath, wanted.IconPath, StringComparison.OrdinalIgnoreCase)
            && found.Description == wanted.Description
            && found.HotKey?.ToShellValue() == wanted.HotKey?.ToShellValue();

        // For the shortcuts with no keys, which can be written in place.
        private void WriteShortcut(Rollback rollback, Shortcut shortcut)
        {
            if (IsAlready(shortcut))
            {
                return;
            }

            // The Desktop and Start menu belong to Windows, so they are not undone.
            Directory.CreateDirectory(Path.GetDirectoryName(shortcut.Path)!);
            rollback.KeepFile(shortcut.Path);
            shortcuts.Write(shortcut);
        }

        // Deletes the Start menu entry, if there is one, to be created again by CreateEntry.
        private void RemoveEntry(Rollback rollback, HotKey newKeys)
        {
            var path = paths.ToggleShortcut;
            if (!File.Exists(path))
            {
                rollback.OnUndo(DeleteEntry);
                return;
            }

            var before = shortcuts.Read(path);
            var bytes = File.ReadAllBytes(path);
            rollback.OnUndo(() => PutBackEntry(before, bytes));
            RememberKeys(newKeys);
            DeleteEntry();
        }

        private void CreateEntry(Shortcut entry)
        {
            WaitForWindows();
            Directory.CreateDirectory(Path.GetDirectoryName(entry.Path)!);
            shortcuts.Write(entry);
            RememberKeys(null);
            LetKeysSettle();
            ForgetDeletion();
        }

        // Its keys have to work again, so it is renewed the same way. The theme has been put back by now,
        // and is announced soon after this.
        private void PutBackEntry(Shortcut? before, byte[] bytes)
        {
            var path = paths.ToggleShortcut;
            if (FileSwap.Holds(path, bytes))
            {
                RememberKeys(null);
                return;
            }

            RememberKeys(before?.HotKey);
            DeleteEntry();
            WaitForWindows();
            if (before == null || !BestEffort("write the old Start menu entry", () => shortcuts.Write(before)))
            {
                FileSwap.Replace(path, stream => stream.Write(bytes, 0, bytes.Length));
            }

            RememberKeys(null);
            LetKeysSettle();
            ForgetDeletion();
        }

        private void DeleteEntry()
        {
            if (File.Exists(paths.ToggleShortcut))
            {
                var keys = shortcuts.Read(paths.ToggleShortcut)?.HotKey;
                File.Delete(paths.ToggleShortcut);
                sinceEntryDeleted = Stopwatch.StartNew();
                deletedKeys = keys;
            }
        }

        // The new entry has settled, so a later save must not wait for the deletion before it.
        private void ForgetDeletion()
        {
            sinceEntryDeleted = null;
            deletedKeys = null;
        }

        // After a deletion: the shortest wait, then until Windows has let go of the old keys, which shows
        // that Explorer has handled the deletion, but no longer than the limit.
        private void WaitForWindows()
        {
            if (sinceEntryDeleted == null)
            {
                return;
            }

            var waited = sinceEntryDeleted.Elapsed;
            if (waited < ShortcutRenewalWait)
            {
                Pause(ShortcutRenewalWait - waited);
                waited = ShortcutRenewalWait;
            }

            if (deletedKeys is HotKey keys)
            {
                WaitUntilLetGo(keys, waited);
            }
        }

        private void WaitUntilLetGo(HotKey keys, TimeSpan waited)
        {
            try
            {
                while (probe.IsRegisteredElsewhere(keys))
                {
                    var left = KeysReleaseLimit - waited;
                    if (left <= TimeSpan.Zero)
                    {
                        log.Error("The old shortcut keys are still registered after the longest wait, so the "
                            + "Start menu entry is created anyway.");
                        return;
                    }

                    var step = left < RetryPause ? left : RetryPause;
                    Pause(step);

                    // Counted, so that the limit holds even where Pause does not really wait.
                    waited += step;
                    if (sinceEntryDeleted!.Elapsed > waited)
                    {
                        waited = sinceEntryDeleted.Elapsed;
                    }
                }
            }
            catch (Exception e)
            {
                // Waiting longer costs only time; creating the entry too soon can cost the keys.
                log.Error("Could not ask about the old shortcut keys.", e);
                if (KeysReleaseLimit > waited)
                {
                    Pause(KeysReleaseLimit - waited);
                }
            }
        }

        private void LetKeysSettle()
        {
            if (ShortcutSettleWait > TimeSpan.Zero)
            {
                Pause(ShortcutSettleWait);
            }
        }

        // Null forgets them. Only a safety net, so a problem here does not stop anything.
        private void RememberKeys(HotKey? keys) => BestEffort("record the shortcut keys", () =>
        {
            if (keys is HotKey known)
            {
                registry.Set(ThemeKeys.App, PendingKeys, RegistryEntry.DWord(known.ToShellValue()));
            }
            else
            {
                registry.DeleteValue(ThemeKeys.App, PendingKeys);
            }
        });

        private HotKey? PendingHotKey()
        {
            try
            {
                return registry.Get(ThemeKeys.App, PendingKeys)?.AsNumber() is uint value
                    ? HotKey.FromShellValue(unchecked((ushort)value))
                    : null;
            }
            catch (Exception e)
            {
                log.Error("Could not read the recorded shortcut keys.", e);
                return null;
            }
        }

        // False for a missing file, and for a shortcut someone made to something else under our name.
        private bool IsOurs(string shortcut)
        {
            if (!File.Exists(shortcut))
            {
                return false;
            }

            var read = shortcuts.Read(shortcut);
            return read == null || string.Equals(read.Target, paths.ExePath, StringComparison.OrdinalIgnoreCase);
        }

        private void WriteUninstallEntry(Rollback rollback)
        {
            RegistryEntry Text(string value) => new RegistryEntry(value, RegistryValueKind.String);

            var command = $"\"{paths.ExePath}\" --uninstall";
            var values = new[]
            {
                (Name: DisplayName, Entry: Text("Light Dark Toggle")),
                (Name: DisplayVersion, Entry: Text(version.ToString())),
                (Name: "DisplayIcon", Entry: Text(paths.ExePath)),
                (Name: "Publisher", Entry: Text("SIL Global")),
                (Name: "InstallLocation", Entry: Text(paths.ProgramFolder)),
                (Name: "UninstallString", Entry: Text(command)),
                (Name: "QuietUninstallString", Entry: Text(command + " --quiet")),
                (Name: "NoModify", Entry: RegistryEntry.DWord(1)),
                (Name: "NoRepair", Entry: RegistryEntry.DWord(1)),
            };

            rollback.KeepValues(registry, UninstallKey, values.Select(value => value.Name));
            foreach (var value in values)
            {
                registry.Set(UninstallKey, value.Name, value.Entry);
            }
        }

        private string? InstalledVersionText()
        {
            try
            {
                return registry.Get(UninstallKey, DisplayVersion)?.Value as string;
            }
            catch (Exception e)
            {
                log.Error("Could not read the installed version.", e);
                return null;
            }
        }

        // True when it cannot be told, so that an installation is not taken for none.
        private bool HasUninstallEntry()
        {
            try
            {
                return registry.Get(UninstallKey, DisplayName) != null
                    || registry.Get(UninstallKey, DisplayVersion) != null;
            }
            catch (Exception e)
            {
                log.Error("Could not read the installed apps entry.", e);
                return true;
            }
        }

        // A read-only mark would keep the app's own exe from being replaced or removed.
        private void MakeWritable(string path) => BestEffort("clear the read-only mark on " + path, () =>
        {
            if (File.Exists(path))
            {
                var attributes = File.GetAttributes(path);
                if ((attributes & FileAttributes.ReadOnly) != 0)
                {
                    File.SetAttributes(path, attributes & ~FileAttributes.ReadOnly);
                }
            }
        });

        // False if the original accent could not be put back.
        private bool RestoreTheme()
        {
            // Tried twice. A failed restore keeps the backup, so that it can still be finished later.
            var restored = false;
            theme.AsOneChange(() => restored = BestEffort("restore the accent color", applier.RestoreOriginalAccent)
                || BestEffort("restore the accent color on a second try", applier.RestoreOriginalAccent));
            BestEffort("announce the theme", theme.Announce);
            if (restored)
            {
                BestEffort("remove the app's registry key", store.Clear);
            }

            return restored;
        }

        // True if there is no file there, or nothing has it open.
        private bool WaitUntilFree(string path) => Retry(() =>
        {
            if (File.Exists(path))
            {
                using (new FileStream(path, FileMode.Open, FileAccess.ReadWrite, FileShare.None))
                {
                }
            }
        }) == null;

        private void DeleteExe()
        {
            if (Retry(() => File.Delete(paths.ExePath)) is Exception e && File.Exists(paths.ExePath))
            {
                throw e;
            }
        }

        // Runs the action until it gets past a file in use, or time is up. Null, or the last failure.
        private Exception? Retry(Action action)
        {
            var until = DateTime.UtcNow + LockedFileWait;
            while (true)
            {
                try
                {
                    action();
                    return null;
                }
                catch (Exception e) when (e is IOException || e is UnauthorizedAccessException)
                {
                    if (DateTime.UtcNow >= until)
                    {
                        return e;
                    }

                    Thread.Sleep(RetryPause);
                }
            }
        }

        private void DeleteIcons(string? keep) => BestEffort("remove old icons", () =>
        {
            if (!Directory.Exists(paths.DataFolder))
            {
                return;
            }

            foreach (var file in Directory.GetFiles(paths.DataFolder, "icon-*"))
            {
                if (IconName.IsMatch(Path.GetFileName(file)) && (keep == null || !SamePath(file, keep)))
                {
                    Delete(file);
                }
            }
        });

        private void Delete(string path) => BestEffort("remove " + path, () =>
        {
            if (File.Exists(path))
            {
                File.Delete(path);
            }
        });

        private void RemoveIfEmpty(string folder) => BestEffort("remove " + folder, () =>
        {
            if (Directory.Exists(folder) && !Directory.EnumerateFileSystemEntries(folder).Any())
            {
                Directory.Delete(folder);
            }
        });

        // False if the action failed, which is logged.
        private bool BestEffort(string what, Action action)
        {
            try
            {
                action();
                return true;
            }
            catch (Exception e)
            {
                log.Error($"Could not {what}.", e);
                return false;
            }
        }
    }
}
