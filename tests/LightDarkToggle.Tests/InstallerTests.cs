// Written by Claude (Claude Sonnet 5.6) on 29 Dec, 2026, for Alex Larkin.
// Copyright © 2026 SIL Global
// SPDX-License-Identifier: MIT

using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using LightDarkToggle.Core;
using Xunit;
using LightDarkToggle.Tests.Fakes;
using static LightDarkToggle.Tests.InstallSandbox;

namespace LightDarkToggle.Tests
{
    public class InstallerTests
    {
        private static readonly HotKey Keys = HotKey.Default;
        private static readonly Rgb RedColor = InstallSandbox.Red;
        private static readonly Rgb BlueColor = InstallSandbox.Blue;
        private static readonly Rgb GreenColor = InstallSandbox.Green;

        [Fact]
        public void Install_creates_everything() => Run(box =>
        {
            box.Installer().Install(box.Source, Chosen(BlueColor), Keys);

            Assert.Equal("new exe", File.ReadAllText(box.Paths.ExePath));
            Assert.Equal(BlueColor, SettingsFile.Read(box.Paths.SettingsPath).Settings!.AccentColor);
            Assert.True(File.Exists(box.Icon(BlueColor)));
            var toggle = box.Shortcuts.Read(box.Paths.ToggleShortcut)!;
            var settings = box.Shortcuts.Read(box.Paths.SettingsShortcut)!;
            var desktop = box.Shortcuts.Read(box.Paths.DesktopShortcut)!;
            Assert.All(new[] { toggle, settings, desktop }, s =>
            {
                Assert.Equal(box.Paths.ExePath, s.Target);
            });
            Assert.Equal(box.Paths.ToggleIcon, toggle.IconPath);
            Assert.Equal(box.Icon(BlueColor), settings.IconPath);
            Assert.Equal(box.Icon(BlueColor), desktop.IconPath);
            Assert.Equal("--toggle", toggle.Arguments);
            Assert.Equal("--settings", settings.Arguments);
            Assert.Equal("--toggle", desktop.Arguments);
            Assert.Equal(Keys, toggle.HotKey);
            Assert.Null(settings.HotKey);
            Assert.Null(desktop.HotKey);
            Assert.Equal(Keys, box.Installer().InstalledHotKey);
            Assert.Equal(1, box.Windows.Broadcaster.Count);
        });

        [Fact]
        public void Install_applies_color_without_switching_mode() => Run(box =>
        {
            box.Installer().Install(box.Source, Chosen(BlueColor), Keys);

            Assert.Equal(FakeWindows.Blue, box.Windows.Registry.Value(FakeWindows.Dwm, "AccentColor"));
            Assert.Equal(1, box.Windows.Registry.Value(FakeWindows.Personalize, "AppsUseLightTheme"));
            Assert.Equal(1, box.Windows.Registry.Value(FakeWindows.Personalize, "SystemUsesLightTheme"));
        });

        [Fact]
        public void Icon_takes_the_windows_accent_or_the_default() => Run(box =>
        {
            box.Installer().Install(box.Source, Chosen(null), Keys);
            Assert.True(File.Exists(box.Icon(RedColor)));

            box.Windows.Registry.DeleteValue(FakeWindows.Dwm, "AccentColor");
            box.Installer().Save(Chosen(null), Keys);
            Assert.True(File.Exists(box.Icon(BlueColor)));
        });

        [Fact]
        public void Uninstall_entry_is_complete_and_quoted() => Run(box =>
        {
            box.Installer().Install(box.Source, Chosen(null), Keys);

            object? Value(string name) => box.Windows.Registry.Value(UninstallKey, name);
            var exe = box.Paths.ExePath;
            Assert.Equal("Light Dark Toggle", Value("DisplayName"));
            Assert.Equal("2.0.0", Value("DisplayVersion"));
            Assert.Equal(exe, Value("DisplayIcon"));
            Assert.Equal("SIL Global", Value("Publisher"));
            Assert.Equal(box.Paths.ProgramFolder, Value("InstallLocation"));
            Assert.Equal($"\"{exe}\" --uninstall", Value("UninstallString"));
            Assert.Equal($"\"{exe}\" --uninstall --quiet", Value("QuietUninstallString"));
            Assert.Equal(1, Value("NoModify"));
            Assert.Equal(1, Value("NoRepair"));
        });

        [Fact]
        public void Failed_install_leaves_nothing_behind() => Run(box =>
        {
            var disk = box.Disk();
            var registry = box.Windows.Registry.Dump();
            box.Shortcuts.Reset(failingWrite: 2);

            var error = Assert.Throws<IOException>(() => box.Installer().Install(box.Source, Chosen(BlueColor), Keys));

            Assert.StartsWith("Fake failure writing", error.Message);
            Assert.Equal(disk, box.Disk());
            Assert.Equal(registry, box.Windows.Registry.Dump());
        });

        [Fact]
        public void Failed_install_puts_back_files_of_the_same_name() => Run(box =>
        {
            File.WriteAllText(box.Paths.DesktopShortcut, "the user's own shortcut");
            Directory.CreateDirectory(box.Paths.SettingsFolder);
            File.WriteAllText(box.Paths.SettingsPath, "# the user's own settings");
            Directory.CreateDirectory(box.Paths.DataFolder);
            File.WriteAllText(box.Icon(BlueColor), "an older icon");
            var disk = box.Disk();
            var registry = box.Windows.Registry.Dump();
            box.Windows.Registry.Writing = FailOnce(FakeWindows.Accent, "AccentPalette");

            Assert.Throws<IOException>(() => box.Installer().Install(box.Source, Chosen(BlueColor), Keys));

            Assert.Equal(disk, box.Disk());
            Assert.Equal(registry, box.Windows.Registry.Dump());
        });

        [Fact]
        public void Failed_install_keeps_the_backup_from_Try_it() => Run(box =>
        {
            box.Windows.Applier.Apply(Chosen(GreenColor), dark: false);
            var registry = box.Windows.Registry.Dump();
            box.Windows.Registry.Writing = FailOnce(FakeWindows.Accent, "AccentPalette");

            Assert.Throws<IOException>(() => box.Installer().Install(box.Source, Chosen(BlueColor), Keys));

            Assert.Equal(registry, box.Windows.Registry.Dump());
            Assert.NotNull(box.Windows.Store.Load());
        });

        [Fact]
        public void An_error_during_rollback_does_not_hide_the_first_one() => Run(box =>
        {
            var failures = 0;
            box.Windows.Registry.Writing = (key, name) =>
            {
                if (key == FakeWindows.Accent && name == "AccentPalette")
                {
                    throw new IOException("Failure " + ++failures);
                }
            };

            var error = Assert.Throws<IOException>(() => box.Installer().Install(box.Source, Chosen(GreenColor), Keys));

            Assert.Equal("Failure 1", error.Message);
            Assert.Contains(box.Log.Errors, e => e.Contains("Failure 2"));
            Assert.False(File.Exists(box.Paths.ExePath));
            // The theme could not be fully put back, so the backup is kept.
            Assert.NotNull(box.Windows.Store.Load());
        });

        [Theory]
        [InlineData(1)]
        [InlineData(2)]
        [InlineData(3)]
        public void Failed_update_leaves_the_installed_app_as_it_was(int failingWrite) => Run(box =>
        {
            Old(box);
            var disk = box.Disk();
            var registry = box.Windows.Registry.Dump();
            box.Shortcuts.Reset(failingWrite);

            // New keys, so that all three shortcuts are written.
            Assert.Throws<IOException>(() => box.Installer().Update(box.Source, Chosen(GreenColor), OtherKeys));

            Assert.Equal(disk, box.Disk());
            Assert.Equal(registry, box.Windows.Registry.Dump());
        });

        [Fact]
        public void Failed_save_leaves_the_installed_app_as_it_was() => Run(box =>
        {
            Old(box);
            var disk = box.Disk();
            var registry = box.Windows.Registry.Dump();
            box.Windows.Registry.Writing = FailOnce(FakeWindows.Accent, "StartColorMenu");

            Assert.Throws<IOException>(() => box.Installer().Save(Chosen(GreenColor), Keys));

            Assert.Equal(disk, box.Disk());
            Assert.Equal(registry, box.Windows.Registry.Dump());

            box.IconFails = true;
            Assert.Throws<IOException>(() => box.Installer().Save(Chosen(null), Keys));
            Assert.Equal(disk, box.Disk());
            Assert.Equal(registry, box.Windows.Registry.Dump());
        });

        [Fact]
        public void Install_from_the_installed_exe_does_not_copy_it() => Run(box =>
        {
            Old(box);

            // Held open the way a running exe is.
            using (new FileStream(box.Paths.ExePath, FileMode.Open, FileAccess.Read, FileShare.Read))
            {
                box.Installer().Install(box.Paths.ExePath.ToUpperInvariant(), Chosen(BlueColor), Keys);
            }

            Assert.Equal("new exe", File.ReadAllText(box.Paths.ExePath));
        });

        [Fact]
        public void Save_needs_an_installed_app() => Run(box =>
        {
            var disk = box.Disk();

            Assert.Throws<InvalidOperationException>(() => box.Installer().Save(Chosen(BlueColor), Keys));

            Assert.Equal(disk, box.Disk());
        });

        [Fact]
        public void Save_with_new_color_replaces_icon_file() => Run(box =>
        {
            Old(box);
            var stranger = Path.Combine(box.Paths.DataFolder, "icon-mine.ico");
            File.WriteAllText(stranger, "not ours");

            box.Installer().Save(Chosen(GreenColor), Keys);

            Assert.False(File.Exists(box.Icon(BlueColor)));
            Assert.True(File.Exists(stranger));
            Assert.All(
                new[] { box.Paths.SettingsShortcut, box.Paths.DesktopShortcut },
                path => Assert.Equal(box.Icon(GreenColor), box.Shortcuts.Read(path)!.IconPath));
        });

        [Fact]
        public void Save_choosing_windows_restores_original_accent() => Run(box =>
        {
            Old(box);

            box.Installer().Save(Chosen(null), Keys);

            Assert.Equal(FakeWindows.Red, box.Windows.Registry.Value(FakeWindows.Dwm, "AccentColor"));
            Assert.Equal(FakeWindows.WindowsPalette(), box.Windows.Registry.Value(FakeWindows.Accent, "AccentPalette"));
            // The PC is in light mode, where these settings do not show the accent.
            Assert.Equal(0, box.Windows.Registry.Value(FakeWindows.Dwm, "ColorPrevalence"));
            // The icon gets the restored color, not the one being replaced.
            Assert.True(File.Exists(box.Icon(RedColor)));
            Assert.False(File.Exists(box.Icon(BlueColor)));
        });

        [Fact]
        public void Install_choosing_windows_restores_a_tried_color() => Run(box =>
        {
            box.Windows.Applier.Apply(Chosen(GreenColor), dark: false);

            box.Installer().Install(box.Source, Chosen(null), Keys);

            Assert.Equal(FakeWindows.Red, box.Windows.Registry.Value(FakeWindows.Dwm, "AccentColor"));
            Assert.True(File.Exists(box.Icon(RedColor)));
        });

        [Fact]
        public void Save_and_update_do_not_recreate_a_deleted_desktop_icon() => Run(box =>
        {
            Old(box);
            File.Delete(box.Paths.DesktopShortcut);

            box.Installer().Save(Chosen(GreenColor), Keys);
            box.Installer().Update(box.Source, Chosen(GreenColor), Keys);

            Assert.False(File.Exists(box.Paths.DesktopShortcut));
        });

        [Fact]
        public void A_desktop_shortcut_of_the_same_name_to_something_else_is_left_alone() => Run(box =>
        {
            Old(box);
            box.Shortcuts.Write(new Shortcut { Path = box.Paths.DesktopShortcut, Target = @"C:\other.exe" });
            var theirs = File.ReadAllText(box.Paths.DesktopShortcut);

            box.Installer().Save(Chosen(GreenColor), Keys);
            box.Installer().Uninstall();

            Assert.Equal(theirs, File.ReadAllText(box.Paths.DesktopShortcut));
        });

        [Fact]
        public void Update_keeps_settings_keys_and_original_backup() => Run(box =>
        {
            Old(box);
            var settings = File.ReadAllText(box.Paths.SettingsPath);
            var backup = box.Windows.Store.Load()![ThemeKeys.AccentColor]!.Value;
            box.Windows.Registry.Set(UninstallKey, "DisplayVersion", Text("1.0.0"));
            var installer = box.Installer();

            installer.Update(box.Source, SettingsFile.Read(box.Paths.SettingsPath).Settings!, installer.InstalledHotKey!.Value);

            Assert.Equal("new exe", File.ReadAllText(box.Paths.ExePath));
            Assert.Equal("2.0.0", box.Windows.Registry.Value(UninstallKey, "DisplayVersion"));
            Assert.Equal(settings, File.ReadAllText(box.Paths.SettingsPath));
            Assert.Equal(Keys, installer.InstalledHotKey);
            Assert.Equal(backup, box.Windows.Store.Load()![ThemeKeys.AccentColor]!.Value);
        });

        [Fact]
        public void Update_keeping_the_windows_setting_leaves_the_accent_alone() => Run(box =>
        {
            Old(box);
            SettingsFile.Write(box.Paths.SettingsPath, Chosen(null)); // edited by hand

            box.Installer().Update(box.Source, Chosen(null), Keys);

            Assert.Equal(FakeWindows.Blue, box.Windows.Registry.Value(FakeWindows.Dwm, "AccentColor"));
            Assert.True(File.Exists(box.Icon(BlueColor)));
        });

        [Fact]
        public void Update_newly_choosing_windows_restores_original_accent() => Run(box =>
        {
            Old(box);

            box.Installer().Update(box.Source, Chosen(null), Keys);

            Assert.Equal(FakeWindows.Red, box.Windows.Registry.Value(FakeWindows.Dwm, "AccentColor"));
        });

        [Fact]
        public void Update_with_locked_exe_reports_and_keeps_old_version() => Run(box =>
        {
            Old(box);
            var newer = MakeExe(Path.Combine(box.Root, "..", "Newer"), "newer exe");
            var disk = box.Disk();
            var registry = box.Windows.Registry.Dump();

            using (new FileStream(box.Paths.ExePath, FileMode.Open, FileAccess.Read, FileShare.Read))
            {
                var error = Assert.Throws<InstallException>(
                    () => box.Installer().Update(newer, Chosen(GreenColor), Keys));
                Assert.Equal("error_app_is_open", error.StringId);
            }

            Assert.Equal(disk, box.Disk());
            Assert.Equal(registry, box.Windows.Registry.Dump());
        });

        [Fact]
        public void Uninstall_removes_only_its_own_files() => Run(box =>
        {
            var before = box.Disk();
            Old(box);
            foreach (var name in new[]
            {
                "log.txt", "guide-eng.pdf", "guide-spa.pdf", "guide-eng.pdf.tmp", "guide-spa.pdf.tmp",
            })
            {
                File.WriteAllText(Path.Combine(box.Paths.DataFolder, name), "ours");
            }

            File.WriteAllText(box.Paths.SettingsPath + ".tmp", "ours");
            File.WriteAllText(box.Paths.ToggleIcon + ".tmp", "ours");
            var stranger = Path.Combine(box.Paths.DataFolder, "icon-mine.ico");
            File.WriteAllText(stranger, "not ours");
            Assert.True(File.Exists(box.Paths.ToggleIcon));

            box.Installer().Uninstall();

            Assert.Equal(new[] { stranger }, box.Files());
            Assert.False(Directory.Exists(box.Paths.ProgramFolder));
            Assert.False(Directory.Exists(box.Paths.SettingsFolder));
            Assert.DoesNotContain(box.Windows.Registry.Dump(), line => line.Contains("LightDarkToggle"));
            Assert.Empty(box.Log.Errors);

            File.Delete(stranger);
            Directory.Delete(box.Paths.DataFolder);
            Assert.Equal(before, box.Disk());
        });

        [Fact]
        public void Uninstall_restores_accent_and_keeps_mode() => Run(box =>
        {
            var registry = box.Windows.Registry.Dump();
            Old(box);
            box.Windows.Theme.SetDark(true);
            var announced = box.Windows.Broadcaster.Count;

            box.Installer().Uninstall();

            Assert.True(box.Windows.Theme.IsDark);
            box.Windows.Theme.SetDark(false);
            Assert.Equal(registry, box.Windows.Registry.Dump());
            Assert.Equal(announced + 1, box.Windows.Broadcaster.Count);
        });

        [Fact]
        public void Uninstall_twice_is_harmless() => Run(box =>
        {
            Old(box);
            Assert.Equal(UninstallResult.Finished, box.Installer().Uninstall());
            var disk = box.Disk();
            var registry = box.Windows.Registry.Dump();

            Assert.Equal(UninstallResult.Finished, box.Installer().Uninstall());

            Assert.Equal(disk, box.Disk());
            Assert.Equal(registry, box.Windows.Registry.Dump());
            Assert.Empty(box.Log.Errors);
        });

        [Fact]
        public void Uninstall_continues_past_a_locked_guide() => Run(box =>
        {
            Old(box);
            var guide = Path.Combine(box.Paths.DataFolder, "guide-eng.pdf");
            File.WriteAllText(guide, "guide");

            using (new FileStream(guide, FileMode.Open, FileAccess.Read, FileShare.Read))
            {
                box.Installer().Uninstall();
            }

            Assert.Equal(new[] { guide }, box.Files());
            Assert.Null(box.Windows.Registry.Get(UninstallKey, "DisplayName"));
            Assert.Single(box.Log.Errors);
        });

        [Fact]
        public void Uninstall_with_locked_exe_removes_nothing() => Run(box =>
        {
            Old(box);
            var disk = box.Disk();
            var registry = box.Windows.Registry.Dump();

            using (new FileStream(box.Paths.ExePath, FileMode.Open, FileAccess.Read, FileShare.Read))
            {
                var error = Assert.Throws<InstallException>(() => box.Installer().Uninstall());
                Assert.Equal("error_app_is_open", error.StringId);
            }

            Assert.Equal(disk, box.Disk());
            Assert.Equal(registry, box.Windows.Registry.Dump());
        });

        [Fact]
        public void Uninstall_retries_a_failed_accent_restore() => Run(box =>
        {
            Old(box);
            box.Windows.Registry.Writing = FailOnce(FakeWindows.Accent, "AccentPalette");

            Assert.Equal(UninstallResult.Finished, box.Installer().Uninstall());

            Assert.Equal(FakeWindows.Red, box.Windows.Registry.Value(FakeWindows.Dwm, "AccentColor"));
            Assert.Equal(FakeWindows.WindowsPalette(), box.Windows.Registry.Value(FakeWindows.Accent, "AccentPalette"));
            Assert.Null(box.Windows.Store.Load());
            Assert.Single(box.Log.Errors);
        });

        [Fact]
        public void Uninstall_that_cannot_restore_the_accent_keeps_the_backup() => Run(box =>
        {
            Old(box);
            box.Windows.Registry.Writing = FailAlways(FakeWindows.Accent, "AccentPalette");

            Assert.Equal(UninstallResult.ColorsNotRestored, box.Installer().Uninstall());

            Assert.NotNull(box.Windows.Store.Load());
            Assert.False(File.Exists(box.Paths.ExePath));
            Assert.Null(box.Windows.Registry.Get(UninstallKey, "DisplayName"));
            Assert.Equal(2, box.Log.Errors.Count);

            box.Windows.Registry.Writing = null;
            Assert.Equal(UninstallResult.Finished, box.Installer().Uninstall());
            Assert.Null(box.Windows.Store.Load());
            Assert.Equal(FakeWindows.Red, box.Windows.Registry.Value(FakeWindows.Dwm, "AccentColor"));
        });

        // As when the shortcut key is pressed just after the check, and that toggle then waits its turn.
        [Theory]
        [InlineData(false)]
        [InlineData(true)]
        public void Uninstall_that_cannot_delete_the_exe_can_be_run_again(bool colorsFailToo) => Run(box =>
        {
            Old(box);
            FileStream? held = null;
            var alsoFail = FailAlways(FakeWindows.Accent, "AccentPalette");
            box.Windows.Registry.Writing = (key, name) =>
            {
                held ??= new FileStream(box.Paths.ExePath, FileMode.Open, FileAccess.Read, FileShare.Read);
                if (colorsFailToo)
                {
                    alsoFail(key, name);
                }
            };

            try
            {
                Assert.Equal(UninstallResult.AppRemains, box.Installer().Uninstall());
            }
            finally
            {
                held?.Dispose();
            }

            Assert.True(File.Exists(box.Paths.ExePath));
            Assert.NotNull(box.Windows.Registry.Get(UninstallKey, "DisplayName"));

            box.Windows.Registry.Writing = null;
            Assert.Equal(UninstallResult.Finished, box.Installer().Uninstall());
            Assert.False(File.Exists(box.Paths.ExePath));
            Assert.Null(box.Windows.Registry.Get(UninstallKey, "DisplayName"));
        });

        [Theory]
        [InlineData(false)]
        [InlineData(true)]
        public void Uninstall_that_removes_the_exe_but_not_the_entry_says_so(bool colorsFailToo) => Run(box =>
        {
            Old(box);
            box.Windows.Registry.FailingKey = UninstallKey;
            if (colorsFailToo)
            {
                box.Windows.Registry.Writing = FailAlways(FakeWindows.Accent, "AccentPalette");
            }

            Assert.Equal(UninstallResult.EntryRemains, box.Installer().Uninstall());

            Assert.False(File.Exists(box.Paths.ExePath));
        });

        [Theory]
        [InlineData(UninstallResult.AppRemains, "error_uninstall_incomplete")]
        [InlineData(UninstallResult.ColorsNotRestored, "error_uninstall_colors")]
        [InlineData(UninstallResult.EntryRemains, "error_uninstall_entry")]
        public void An_unfinished_uninstall_has_its_own_message(UninstallResult result, string id)
        {
            Assert.Equal(id, Installer.ProblemId(result));
            Assert.NotEqual(id, LightDarkToggle.UI.Text.Get(id));
        }

        [Fact]
        public void An_exe_without_an_entry_or_Start_menu_entry_is_not_installed() => Run(box =>
        {
            // As when a first install was killed just after copying.
            MakeExe(box.Paths.ProgramFolder, "half");

            Assert.Equal(InstallState.NotInstalled, box.Installer().State(Running));

            box.Installer().Install(box.Source, Chosen(null), Keys);
            Assert.True(File.Exists(box.Paths.DesktopShortcut));
        });

        [Theory]
        [InlineData(true, false)]
        [InlineData(false, true)]
        public void An_entry_or_a_Start_menu_entry_alone_means_installed(bool entry, bool shortcut) => Run(box =>
        {
            Old(box);
            if (!entry)
            {
                box.Windows.Registry.DeleteKey(UninstallKey);
            }

            if (!shortcut)
            {
                File.Delete(box.Paths.ToggleShortcut);
                File.Delete(box.Paths.SettingsShortcut);
            }

            Assert.NotEqual(InstallState.NotInstalled, box.Installer().State(Running));
        });

        [Fact]
        public void Leftover_temporary_icons_are_removed_and_nothing_like_them() => Run(box =>
        {
            Old(box);
            var ours = box.Icon(GreenColor) + ".tmp";
            var strangers = new[] { "icon-mine.ico.tmp", "icon-107C10.ico.tmp.bak", "icon-107C1.ico.tmp" }
                .Select(name => Path.Combine(box.Paths.DataFolder, name))
                .ToArray();
            foreach (var file in strangers.Append(ours))
            {
                File.WriteAllText(file, "left over");
            }

            box.Installer().Save(Chosen(BlueColor), Keys);

            Assert.False(File.Exists(ours));
            Assert.All(strangers, file => Assert.True(File.Exists(file)));

            File.WriteAllText(ours, "left over");
            box.Installer().Uninstall();

            Assert.False(File.Exists(ours));
            Assert.All(strangers, file => Assert.True(File.Exists(file)));
        });

        // Update waits on the window's thread, so only runs with no window wait longer.
        [Fact]
        public void The_wait_for_a_file_in_use_is_short_unless_raised() => Run(box =>
        {
            var installer = new Installer(
                box.Paths, box.Windows.Registry, box.Shortcuts, box.Probe, box.Windows.Theme, (path, color) => { },
                path => { }, Running, box.Log);

            Assert.Equal(TimeSpan.FromSeconds(5), installer.LockedFileWait);
            Assert.Equal(TimeSpan.FromSeconds(20), Core.Installer.UnattendedFileWait);
            Assert.Equal(TimeSpan.FromSeconds(3), installer.ShortcutRenewalWait);
            Assert.Equal(TimeSpan.FromSeconds(20), installer.KeysReleaseLimit);
            Assert.Equal(TimeSpan.FromSeconds(2), installer.ShortcutSettleWait);
        });

        [Fact]
        public void The_exe_swap_waits_for_a_scanner_to_let_go() => Run(box =>
        {
            Old(box);
            var newer = MakeExe(Path.Combine(box.Root, "..", "Newer"), "newer exe");
            var installer = box.Installer();
            installer.LockedFileWait = TimeSpan.FromSeconds(10);
            Task? scan = null;
            installer.ExeWritten = temporary =>
            {
                var held = new FileStream(temporary, FileMode.Open, FileAccess.Read, FileShare.Read);
                scan = Task.Delay(600).ContinueWith(_ => held.Dispose());
            };

            installer.Update(newer, Chosen(BlueColor), Keys);

            scan!.Wait();
            Assert.Equal("newer exe", File.ReadAllText(box.Paths.ExePath));
            Assert.False(File.Exists(box.Paths.ExePath + ".tmp"));
        });

        [Fact]
        public void A_read_only_exe_of_ours_is_updated_and_uninstalled() => Run(box =>
        {
            Old(box);
            var newer = MakeExe(Path.Combine(box.Root, "..", "Newer"), "newer exe");
            try
            {
                File.SetAttributes(box.Paths.ExePath, FileAttributes.ReadOnly);
                box.Installer().Update(newer, Chosen(BlueColor), Keys);
                Assert.Equal("newer exe", File.ReadAllText(box.Paths.ExePath));

                File.SetAttributes(box.Paths.ExePath, FileAttributes.ReadOnly);
                Assert.Equal(UninstallResult.Finished, box.Installer().Uninstall());
                Assert.False(File.Exists(box.Paths.ExePath));
            }
            finally
            {
                if (File.Exists(box.Paths.ExePath))
                {
                    File.SetAttributes(box.Paths.ExePath, FileAttributes.Normal);
                }
            }
        });

        [Theory]
        [InlineData("1.9.9", InstallState.RunningIsNewer)]
        [InlineData("2.0.0", InstallState.SameVersion)]
        [InlineData("2.0.0.0", InstallState.SameVersion)]
        [InlineData("2.1.0", InstallState.RunningIsOlder)]
        [InlineData("10.0.0", InstallState.RunningIsOlder)]
        [InlineData("garbage", InstallState.RunningIsNewer)]
        [InlineData(null, InstallState.RunningIsNewer)]
        public void State_compares_versions(string? installed, InstallState expected) => Run(box =>
        {
            Assert.Equal(InstallState.NotInstalled, box.Installer().State(Running));
            Old(box);
            if (installed == null)
            {
                box.Windows.Registry.DeleteValue(UninstallKey, "DisplayVersion");
            }
            else
            {
                box.Windows.Registry.Set(UninstallKey, "DisplayVersion", Text(installed));
            }

            Assert.Equal(expected, box.Installer().State(Running));

            File.Delete(box.Paths.ExePath);
            Assert.Equal(InstallState.NotInstalled, box.Installer().State(Running));
        });

        [Fact]
        public void State_with_an_unreadable_version_lets_an_update_repair() => Run(box =>
        {
            Old(box);
            box.Windows.Registry.FailingKey = UninstallKey;

            Assert.Equal(InstallState.RunningIsNewer, box.Installer().State(Running));
        });

        // Saving a shortcut over itself can lose its keys on a real PC.
        [Fact]
        public void Unchanged_shortcuts_are_not_written() => Run(box =>
        {
            Old(box);
            box.Shortcuts.Reset(failingWrite: 0);
            var pauses = new List<TimeSpan>();

            Waiting(box, pauses.Add).Save(Chosen(BlueColor), Keys);
            Waiting(box, pauses.Add).Update(box.Source, Chosen(BlueColor), Keys);

            Assert.Empty(box.Shortcuts.Written);
            Assert.Empty(pauses);
        });

        [Fact]
        public void A_new_color_leaves_the_Start_menu_entry_alone_and_redraws_its_icon() => Run(box =>
        {
            Old(box);
            var entry = File.ReadAllText(box.Paths.ToggleShortcut);
            box.Shortcuts.Reset(failingWrite: 0);
            box.Told.Clear();
            var pauses = new List<TimeSpan>();
            // Deleting it would fail while it is held open this way.
            using (new FileStream(box.Paths.ToggleShortcut, FileMode.Open, FileAccess.Read, FileShare.Read))
            {
                Waiting(box, pauses.Add).Save(Chosen(GreenColor), Keys);
            }

            Assert.Empty(pauses);
            Assert.Equal(entry, File.ReadAllText(box.Paths.ToggleShortcut));
            Assert.Equal(2, box.Shortcuts.Written.Count); // the Settings shortcut and the desktop icon
            Assert.Equal(GreenColor.ToHex(), File.ReadAllText(box.Paths.ToggleIcon));
            Assert.Equal(new[] { box.Paths.ToggleIcon, box.Paths.ToggleShortcut }, box.Told);
            Assert.Equal(box.Icon(GreenColor), box.Shortcuts.Read(box.Paths.SettingsShortcut)!.IconPath);
            Assert.Equal(box.Icon(GreenColor), box.Shortcuts.Read(box.Paths.DesktopShortcut)!.IconPath);
        });

        [Fact]
        public void An_unchanged_icon_is_not_announced() => Run(box =>
        {
            Old(box);
            box.Told.Clear();

            box.Installer().Save(Chosen(BlueColor), OtherKeys);

            Assert.Empty(box.Told);
        });

        [Fact]
        public void Failing_to_tell_Windows_does_not_fail_the_save() => Run(box =>
        {
            Old(box);
            box.TellingFails = true;

            box.Installer().Save(Chosen(GreenColor), Keys);

            Assert.Equal(GreenColor, box.Windows.Theme.Accent);
            Assert.Equal(GreenColor.ToHex(), File.ReadAllText(box.Paths.ToggleIcon));
            Assert.Equal(2, box.Log.Errors.Count); // the icon and the entry
        });

        [Theory]
        [InlineData(false)]
        [InlineData(true)]
        public void New_keys_renew_the_entry_before_the_first_theme_write(bool newColor) => Run(box =>
        {
            Old(box);
            var color = newColor ? GreenColor : BlueColor;
            box.Shortcuts.Reset(failingWrite: 0);
            var steps = new List<string>();
            var installer = Watched(box, steps);

            installer.Save(Chosen(color), OtherKeys);

            Assert.Equal(new[] { "wait 60 without entry", "wait 2 with entry", "theme" }, steps);
            Assert.Equal(OtherKeys, box.Installer().InstalledHotKey);
            Assert.Equal(box.Paths.ToggleIcon, box.Shortcuts.Read(box.Paths.ToggleShortcut)!.IconPath);
        });

        [Fact]
        public void A_first_install_creates_the_entry_and_waits_before_the_theme() => Run(box =>
        {
            var steps = new List<string>();

            Watched(box, steps).Install(box.Source, Chosen(GreenColor), Keys);

            Assert.Equal(new[] { "wait 2 with entry", "theme" }, steps);
        });

        [Fact]
        public void The_entry_is_created_only_once_Windows_lets_go_of_the_old_keys() => Run(box =>
        {
            Old(box);
            var pauses = new List<TimeSpan>();
            var asked = new List<HotKey>();
            box.Probe.Answer = keys =>
            {
                asked.Add(keys);
                Assert.False(File.Exists(box.Paths.ToggleShortcut));
                return asked.Count <= 4;
            };
            var installer = Timed(box, pauses.Add);

            installer.Save(Chosen(BlueColor), OtherKeys);

            Assert.Equal(Enumerable.Repeat(Keys, 5), asked);
            // The 3 s, four short waits, then the 2 s after creating it.
            Assert.Equal(6, pauses.Count);
            AssertNear(3, pauses[0]);
            Assert.All(pauses.Skip(1).Take(4), pause => Assert.Equal(TimeSpan.FromMilliseconds(250), pause));
            Assert.Equal(TimeSpan.FromSeconds(2), pauses[5]);
            Assert.Empty(box.Log.Errors);
        });

        [Fact]
        public void Keys_never_let_go_stop_the_wait_at_the_limit_and_are_logged() => Run(box =>
        {
            Old(box);
            var pauses = new List<TimeSpan>();
            box.Probe.Registered = true;

            Timed(box, pauses.Add).Save(Chosen(BlueColor), OtherKeys);

            Assert.InRange(pauses.Sum(pause => pause.TotalSeconds), 21.5, 22.5); // at most 20 s, then 2 s
            Assert.Equal(OtherKeys, box.Installer().InstalledHotKey);
            Assert.Contains("still", Assert.Single(box.Log.Errors));
        });

        [Fact]
        public void A_probe_that_fails_waits_to_the_limit_and_does_not_fail_the_save() => Run(box =>
        {
            Old(box);
            var pauses = new List<TimeSpan>();
            box.Probe.Fails = true;

            Timed(box, pauses.Add).Save(Chosen(BlueColor), OtherKeys);

            Assert.InRange(pauses.Sum(pause => pause.TotalSeconds), 21.5, 22.5);
            Assert.Equal(OtherKeys, box.Installer().InstalledHotKey);
            Assert.Single(box.Log.Errors);
        });

        [Fact]
        public void An_entry_that_cannot_be_read_waits_without_asking_about_keys() => Run(box =>
        {
            Old(box);
            File.WriteAllText(box.Paths.ToggleShortcut, "not readable");
            var pauses = new List<TimeSpan>();
            box.Probe.Registered = true;

            Timed(box, pauses.Add).Save(Chosen(BlueColor), Keys);

            Assert.Equal(2, pauses.Count);
            AssertNear(3, pauses[0]);
            Assert.Equal(0, box.Probe.TakenQuestions);
        });

        [Fact]
        public void An_entry_with_the_old_icon_path_is_renewed_once() => Run(box =>
        {
            Old(box);
            var entry = box.Shortcuts.Read(box.Paths.ToggleShortcut)!;
            entry.IconPath = box.Icon(BlueColor); // as an earlier build left it
            box.Shortcuts.Write(entry);
            box.Shortcuts.Reset(failingWrite: 0);
            var steps = new List<string>();

            Watched(box, steps).Save(Chosen(BlueColor), Keys);

            Assert.Equal(new[] { "wait 60 without entry", "wait 2 with entry" }, steps.Take(2));
            Assert.Equal(box.Paths.ToggleIcon, box.Shortcuts.Read(box.Paths.ToggleShortcut)!.IconPath);

            box.Shortcuts.Reset(failingWrite: 0);
            steps.Clear();
            Watched(box, steps).Save(Chosen(BlueColor), Keys);

            Assert.Empty(box.Shortcuts.Written);
            Assert.DoesNotContain(steps, step => step.StartsWith("wait", StringComparison.Ordinal));
        });

        [Theory]
        [InlineData(true)]
        [InlineData(false)]
        public void A_failure_writing_the_theme_brings_back_the_entry_and_its_icon(bool newKeys) => Run(box =>
        {
            Old(box);
            var disk = box.Disk();
            var registry = box.Windows.Registry.Dump();
            var steps = new List<string>();
            var installer = Watched(box, steps);
            var watch = box.Windows.Registry.Writing!;
            var fail = FailOnce(FakeWindows.Accent, "StartColorMenu");
            box.Windows.Registry.Writing = (key, name) =>
            {
                watch(key, name);
                try
                {
                    fail(key, name);
                }
                catch (IOException)
                {
                    steps.Add("failed"); // so that the writes that undo count as a run of their own
                    throw;
                }
            };
            var asked = Asked(box);
            box.Told.Clear();

            Assert.Throws<IOException>(() => installer.Save(Chosen(GreenColor), newKeys ? OtherKeys : Keys));

            Assert.Equal(disk, box.Disk());
            Assert.Equal(registry, box.Windows.Registry.Dump());
            Assert.Equal(box.Paths.ToggleIcon, box.Told.Last(path => path != box.Paths.ToggleShortcut));
            Assert.Equal(box.Paths.ToggleShortcut, box.Told.Last());
            Assert.Equal(4, box.Told.Count); // the new icon, then the old one again
            // The theme goes back first, then the entry, with the same waits.
            Assert.Equal(
                newKeys
                    ? new[]
                    {
                        "wait 60 without entry", "wait 2 with entry", "theme", "failed", "theme",
                        "wait 60 without entry", "wait 2 with entry",
                    }
                    : new[] { "theme", "failed", "theme" },
                steps);
            // The keys of the entry deleted to renew it, then those of the one deleted to undo that.
            Assert.Equal(newKeys ? new[] { Keys, OtherKeys } : new HotKey[0], asked);
        });

        // As when the process is ended during the wait, and the app is run again.
        [Fact]
        public void The_keys_are_known_while_the_entry_is_gone_and_forgotten_afterwards() => Run(box =>
        {
            var registry = new string[0];
            Old(box);
            var before = box.Windows.Registry.Dump();

            Waiting(box, _ =>
            {
                Assert.Equal(OtherKeys, box.Installer().InstalledHotKey);
                Assert.Equal(OtherKeys, box.Installer().KeptHotKey);
                Assert.Equal(InstallState.SameVersion, box.Installer().State(Running));
                registry = box.Windows.Registry.Dump().ToArray();
            }).Save(Chosen(BlueColor), OtherKeys);

            Assert.NotEmpty(registry);
            Assert.NotEqual(before, registry);
            Assert.Equal(before, box.Windows.Registry.Dump());
        });

        [Theory]
        [InlineData(1)] // the Settings shortcut
        [InlineData(3)] // the new entry itself
        public void A_failure_after_the_deletion_brings_the_old_entry_back_after_the_wait(int failingWrite) =>
            Run(box =>
            {
                Old(box);
                var disk = box.Disk();
                var registry = box.Windows.Registry.Dump();
                box.Shortcuts.Reset(failingWrite);
                var pauses = new List<TimeSpan>();
                var installer = Waiting(box, pause =>
                {
                    pauses.Add(pause);
                    Assert.False(File.Exists(box.Paths.ToggleShortcut));
                });
                var asked = Asked(box);

                Assert.Throws<IOException>(() => installer.Save(Chosen(GreenColor), OtherKeys));

                Assert.NotEmpty(asked);
                Assert.All(asked, keys => Assert.Equal(Keys, keys));
                Assert.Equal(Keys, box.Installer().InstalledHotKey);

                AssertAlmostTheWholeWait(pauses.Last()); // the settle wait is zero in the sandbox
                Assert.Equal(Path.GetFileName(box.Paths.ToggleShortcut), box.Shortcuts.Written.Last());
                Assert.Equal(disk, box.Disk());
                Assert.Equal(registry, box.Windows.Registry.Dump());
            });

        [Fact]
        public void An_entry_that_cannot_be_read_comes_back_byte_for_byte() => Run(box =>
        {
            Old(box);
            File.WriteAllText(box.Paths.ToggleShortcut, "not readable");
            var disk = box.Disk();
            box.Windows.Registry.Writing = FailOnce(FakeWindows.Accent, "StartColorMenu");

            Assert.Throws<IOException>(() => box.Installer().Save(Chosen(GreenColor), Keys));

            Assert.Equal(disk, box.Disk());
        });

        [Fact]
        public void A_first_install_has_no_deletion_to_wait_for() => Run(box =>
        {
            var pauses = new List<TimeSpan>();

            Waiting(box, pauses.Add).Install(box.Source, Chosen(BlueColor), Keys);

            Assert.Empty(pauses);
            Assert.Equal(Keys, box.Installer().InstalledHotKey);
        });

        // A retry right after a failed one must not create the entry that was just taken away.
        [Fact]
        public void An_entry_deleted_a_moment_ago_is_not_created_at_once() => Run(box =>
        {
            var pauses = new List<TimeSpan>();
            var installer = Waiting(box, pauses.Add);
            box.Windows.Registry.Writing = FailOnce(FakeWindows.Accent, "StartColorMenu");
            Assert.Throws<IOException>(() => installer.Install(box.Source, Chosen(BlueColor), Keys));
            Assert.False(File.Exists(box.Paths.ToggleShortcut));
            pauses.Clear();
            var asked = Asked(box);

            installer.Install(box.Source, Chosen(BlueColor), Keys);

            AssertAlmostTheWholeWait(Assert.Single(pauses));
            Assert.Equal(new[] { Keys }, asked);
        });

        // Or a later save in the same window would wait for a deletion that is long over.
        [Theory]
        [InlineData(false)] // the new entry
        [InlineData(true)] // the old one, put back
        public void A_deletion_is_forgotten_once_an_entry_has_settled(bool failed) => Run(box =>
        {
            Old(box);
            var pauses = new List<TimeSpan>();
            var installer = Waiting(box, pauses.Add);
            if (failed)
            {
                box.Windows.Registry.Writing = FailOnce(FakeWindows.Accent, "StartColorMenu");
                Assert.Throws<IOException>(() => installer.Save(Chosen(GreenColor), OtherKeys));
            }
            else
            {
                installer.Save(Chosen(GreenColor), OtherKeys);
            }

            File.Delete(box.Paths.ToggleShortcut); // as by hand, long after
            pauses.Clear();

            installer.Save(Chosen(BlueColor), Keys);

            Assert.Empty(pauses); // the settle wait is zero in the sandbox
        });

        private static HotKey OtherKeys =>
            HotKey.TryCreate(true, true, false, 'J', out var keys) ? keys : throw new InvalidOperationException();

        // An hour, so that the time the test itself takes does not matter. Nothing really waits.
        private static Installer Waiting(InstallSandbox box, Action<TimeSpan> pause)
        {
            var installer = box.Installer();
            installer.ShortcutRenewalWait = TimeSpan.FromHours(1);
            installer.Pause = pause;
            return installer;
        }

        private static void AssertAlmostTheWholeWait(TimeSpan pause) =>
            Assert.InRange(pause, TimeSpan.FromMinutes(59), TimeSpan.FromHours(1));

        // The waits as they are on a real PC. Nothing really waits.
        private static Installer Timed(InstallSandbox box, Action<TimeSpan> pause)
        {
            var installer = box.Installer();
            installer.ShortcutRenewalWait = TimeSpan.FromSeconds(3);
            installer.ShortcutSettleWait = TimeSpan.FromSeconds(2);
            installer.Pause = pause;
            return installer;
        }

        // The keys Windows is asked about, in order. It has let go of them all.
        private static List<HotKey> Asked(InstallSandbox box)
        {
            var asked = new List<HotKey>();
            box.Probe.Answer = keys =>
            {
                asked.Add(keys);
                return false;
            };
            return asked;
        }

        // Records each wait, in whole seconds, and each run of theme writes.
        internal static Installer Watched(InstallSandbox box, List<string> steps)
        {
            var installer = Timed(box, pause => steps.Add(
                $"wait {Math.Round(pause.TotalSeconds)} " +
                (File.Exists(box.Paths.ToggleShortcut) ? "with entry" : "without entry")));
            installer.ShortcutRenewalWait = TimeSpan.FromMinutes(1);
            box.Windows.Registry.Writing = (key, name) =>
            {
                if (key != ThemeKeys.App && key != UninstallKey && steps.LastOrDefault() != "theme")
                {
                    steps.Add("theme");
                }
            };
            return installer;
        }

        private static void AssertNear(double seconds, TimeSpan pause) =>
            Assert.InRange(pause.TotalSeconds, seconds - 0.5, seconds);

        // Installed with blue, and with the announcement count at one.
        private static void Old(InstallSandbox box) =>
            box.Installer().Install(box.Source, Chosen(BlueColor), Keys);

        private static RegistryEntry Text(string value) =>
            new RegistryEntry(value, Microsoft.Win32.RegistryValueKind.String);

        private static Action<string, string> FailAlways(string failingKey, string failingName) => (key, name) =>
        {
            if (key == failingKey && name == failingName)
            {
                throw new IOException("Fake failure on " + name);
            }
        };

        private static Action<string, string> FailOnce(string failingKey, string failingName)
        {
            var failed = false;
            return (key, name) =>
            {
                if (!failed && key == failingKey && name == failingName)
                {
                    failed = true;
                    throw new IOException("Fake failure on " + name);
                }
            };
        }
    }
}
