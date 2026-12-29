// Written by Claude (Claude Sonnet 5.6) on 29 Dec, 2026, for Alex Larkin.
// Copyright © 2026 SIL Global
// SPDX-License-Identifier: MIT

using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using LightDarkToggle.Core;
using LightDarkToggle.Tests.Fakes;
using LightDarkToggle.UI;
using Xunit;
using static LightDarkToggle.Tests.InstallSandbox;

namespace LightDarkToggle.Tests
{
    public class SetupViewModelTests
    {
        private static readonly Rgb RedColor = InstallSandbox.Red;
        private static readonly Rgb BlueColor = InstallSandbox.Blue;
        private static readonly Rgb GreenColor = InstallSandbox.Green;
        private static readonly Rgb Purple = new Rgb(0x88, 0x17, 0x98);
        private static readonly Version Newer = new Version(2, 1, 0, 0);

        [Fact]
        public void First_run_uses_windows_color_and_ctrl_alt_d() => Run(box =>
        {
            var model = Model(box);

            Assert.False(model.IsInstalled);
            Assert.False(model.IsExpanded);
            Assert.False(model.ShowDetails);
            Assert.Null(model.ChosenColor);
            Assert.Equal(RedColor, model.ShownColor);
            Assert.Equal("Ctrl + Alt + D", model.HotKeyText);
            Assert.Equal("button_install", model.PrimaryButtonId);
            Assert.Null(model.Message);
            Assert.Null(model.KeyNote);
        });

        [Theory]
        [InlineData(0, 0, false)]
        [InlineData(1, 0, true)]
        [InlineData(0, 1, true)]
        [InlineData(1, 1, true)]
        public void First_run_boxes_follow_windows(int taskbar, int titleBars, bool dark) => Run(box =>
        {
            box.Windows.DWord(FakeWindows.Personalize, "ColorPrevalence", taskbar);
            box.Windows.DWord(FakeWindows.Dwm, "ColorPrevalence", titleBars);

            var model = Model(box);

            Assert.Equal(dark, model.UseInDark);
            Assert.False(model.UseInLight);
        });

        [Fact]
        public void Picking_a_color_with_no_box_ticked_ticks_dark() => Run(box =>
        {
            var model = Model(box);

            model.PickColor(BlueColor);

            Assert.Equal(BlueColor, model.ChosenColor);
            Assert.Equal(BlueColor, model.ShownColor);
            Assert.True(model.UseInDark);
            Assert.False(model.UseInLight);
        });

        [Fact]
        public void Picking_a_color_keeps_an_existing_tick() => Run(box =>
        {
            var model = Model(box);
            model.UseInLight = true;

            model.PickColor(BlueColor);

            Assert.False(model.UseInDark);
            Assert.True(model.UseInLight);
        });

        [Fact]
        public void Windows_color_shows_the_original_after_the_app_changed_it() => Run(box =>
        {
            Install(box, BlueColor);

            var model = Model(box);
            model.UseWindowsColor();

            Assert.Null(model.ChosenColor);
            Assert.Equal(RedColor, model.ShownColor);
        });

        [Fact]
        public void Windows_color_shows_one_chosen_in_Windows_even_while_trying_another() => Run(box =>
        {
            Install(box, GreenColor);
            box.Windows.Theme.WriteAccent(Purple);
            var model = Model(box);
            model.PickColor(BlueColor);
            model.TryIt();

            model.UseWindowsColor();

            Assert.Equal(Purple, model.ShownColor);
        });

        [Fact]
        public void Windows_color_has_a_default_when_Windows_stored_none() => Run(box =>
        {
            box.Windows.Registry.DeleteValue(FakeWindows.Dwm, "AccentColor");

            Assert.Equal(BlueColor, Model(box).ShownColor);
        });

        [Fact]
        public void Has_the_48_windows_colors() => Run(box =>
        {
            var swatches = Model(box).Swatches;

            Assert.Equal(48, swatches.Count);
            Assert.Equal("#FFB900", swatches[0].ToHex());
            Assert.Equal("#7E735F", swatches[47].ToHex());
            Assert.Equal(48, swatches.Distinct().Count());
        });

        [Fact]
        public void Taken_keys_block_install_with_a_message() => Run(box =>
        {
            var probe = new FakeHotKeyProbe { UsedBy = "Paint" };
            var model = Model(box, probe);
            var disk = box.Disk();

            var expected = Text.Get("error_keys_taken", "Ctrl + Alt + D", "Paint");
            Assert.Contains("Paint", expected);
            Assert.Equal(expected, model.Message);
            Assert.False(model.Primary());
            Assert.Equal(expected, model.Message);
            Assert.Equal(disk, box.Disk());
            Assert.Equal(
                new[] { box.Paths.ToggleShortcut, box.Paths.SettingsShortcut, box.Paths.DesktopShortcut },
                probe.Ignored);
        });

        [Fact]
        public void Keys_another_program_uses_block_install_with_their_own_message() => Run(box =>
        {
            var probe = new FakeHotKeyProbe();
            var model = Model(box, probe);
            probe.Registered = true;

            model.SetHotKey(Keys(ctrl: true, alt: false, shift: true, 'J'));

            Assert.Equal(Text.Get("error_keys_in_use", model.HotKeyText), model.Message);
            Assert.False(model.Primary());
            Assert.False(model.IsInstalled);

            probe.Registered = false;
            model.SetHotKey(HotKey.Default);

            Assert.Null(model.Message);
        });

        [Fact]
        public void Keys_are_checked_again_when_installing() => Run(box =>
        {
            var probe = new FakeHotKeyProbe();
            var model = Model(box, probe);
            probe.UsedBy = "Paint";

            Assert.False(model.Primary());

            Assert.Equal(Text.Get("error_keys_taken", model.HotKeyText, "Paint"), model.Message);
            Assert.False(model.IsInstalled);
        });

        [Fact]
        public void A_probe_that_fails_is_logged_and_does_not_block() => Run(box =>
        {
            var model = Model(box, new FakeHotKeyProbe { Fails = true });

            Assert.True(model.Primary());
            Assert.NotEmpty(box.Log.Errors);
        });

        [Fact]
        public void Keys_that_type_a_character_only_show_a_note() => Run(box =>
        {
            var model = Model(box, new FakeHotKeyProbe { Character = '€' });

            Assert.Equal(Text.Get("note_keys_type_character", "Ctrl + Alt + D", '€'), model.KeyNote);
            Assert.Contains("€", model.KeyNote);
            Assert.Null(model.Message);
            Assert.True(model.Primary());
        });

        [Fact]
        public void Unchanged_installed_keys_are_not_checked() => Run(box =>
        {
            var keys = Keys(ctrl: true, alt: false, shift: true, 'J');
            box.Installer().Install(box.Source, Chosen(null), keys);
            var probe = new FakeHotKeyProbe { UsedBy = "Paint", Registered = true };
            var model = Model(box, probe);
            Assert.Equal(keys, model.HotKey);

            model.SetHotKey(keys);

            Assert.True(model.Primary());
            Assert.Equal(0, probe.TakenQuestions);
        });

        [Fact]
        public void The_keys_just_installed_are_not_checked_again() => Run(box =>
        {
            var probe = new FakeHotKeyProbe();
            var model = Model(box, probe);
            model.SetHotKey(Keys(ctrl: true, alt: false, shift: true, 'J'));
            Assert.True(model.Primary());
            probe.Registered = true;

            Assert.True(model.Primary());
        });

        [Fact]
        public void Shift_is_named_in_the_display_language() => Run(box =>
        {
            var previous = CultureInfo.CurrentUICulture;
            try
            {
                CultureInfo.CurrentUICulture = new CultureInfo("es-PE");
                var model = Model(box, new FakeHotKeyProbe { Character = '€' });
                model.SetHotKey(Keys(ctrl: true, alt: true, shift: true, (char)0x7A));

                Assert.Equal("Ctrl + Alt + Mayús + F11", model.HotKeyText);
                Assert.Contains("Mayús", model.KeyNote);
                Assert.True(model.Primary());
                Assert.Contains("Mayús", model.Message);
            }
            finally
            {
                CultureInfo.CurrentUICulture = previous;
            }
        });

        [Fact]
        public void Closing_after_try_restores() => Run(box =>
        {
            var before = box.Windows.Registry.Dump();
            var model = Model(box);
            model.PickColor(BlueColor);
            model.TryIt();
            Assert.True(box.Windows.Theme.IsDark);
            Assert.Equal(BlueColor, box.Windows.Theme.Accent);

            model.Closing();

            Assert.Equal(before, box.Windows.Registry.Dump());
        });

        [Fact]
        public void Closing_without_a_try_changes_nothing() => Run(box =>
        {
            var before = box.Windows.Registry.Dump();

            Model(box).Closing();

            Assert.Equal(before, box.Windows.Registry.Dump());
            Assert.Equal(0, box.Windows.Broadcaster.Count);
        });

        [Theory]
        [InlineData(false)]
        [InlineData(true)]
        public void Closing_after_install_does_not_restore(bool tried) => Run(box =>
        {
            var model = Model(box);
            model.PickColor(BlueColor);
            if (tried)
            {
                model.TryIt();
            }

            Assert.True(model.Primary());
            var after = box.Windows.Registry.Dump();

            model.Closing();

            Assert.Equal(after, box.Windows.Registry.Dump());
            Assert.Equal(tried, box.Windows.Theme.IsDark);
            Assert.Equal(BlueColor, box.Windows.Theme.Accent);
        });

        [Fact]
        public void Saving_the_Windows_color_after_a_try_keeps_one_chosen_in_Windows() => Run(box =>
        {
            Install(box, GreenColor);
            box.Windows.Theme.WriteAccent(Purple);
            var model = Model(box);
            model.PickColor(BlueColor);
            model.TryIt();
            model.UseWindowsColor();

            Assert.True(model.Primary());

            Assert.Equal(Purple, box.Windows.Theme.Accent);
            Assert.Equal(Purple, box.Windows.Theme.MenuAccent);
            Assert.Equal(Purple, model.ShownColor);
        });

        [Fact]
        public void A_failed_install_after_a_try_keeps_the_trial() => Run(box =>
        {
            var before = box.Windows.Registry.Dump();
            var model = Model(box);
            model.PickColor(BlueColor);
            model.TryIt();
            var announced = box.Windows.Broadcaster.Count;
            box.IconFails = true;

            Assert.False(model.Primary());

            // It failed before the tried color had to make way.
            Assert.Equal(BlueColor, box.Windows.Theme.Accent);
            Assert.True(box.Windows.Theme.IsDark);
            Assert.Equal(announced + 1, box.Windows.Broadcaster.Count);

            model.Closing();

            Assert.Equal(before, box.Windows.Registry.Dump());
        });

        [Theory]
        [InlineData(false)]
        [InlineData(true)]
        public void A_failed_save_or_update_after_a_try_keeps_the_trial(bool update) => Run(box =>
        {
            Install(box, BlueColor);
            var installed = box.Windows.Registry.Dump();
            var disk = box.Disk();
            var model = Model(box, version: update ? Newer : Running);
            model.PickColor(GreenColor);
            model.TryIt();
            box.IconFails = true;

            Assert.False(model.Primary());

            Assert.Equal(disk, box.Disk());
            Assert.True(box.Windows.Theme.IsDark);

            model.Closing();

            Assert.Equal(installed, box.Windows.Registry.Dump());
        });

        // Writing the theme keeps Explorer too busy to handle the entry being renewed.
        [Theory]
        [InlineData(false)]
        [InlineData(true)]
        public void After_a_try_no_theme_value_is_written_before_the_entry_has_settled(bool installed) => Run(box =>
        {
            if (installed)
            {
                Install(box, BlueColor);
            }

            var steps = new List<string>();
            var model = Model(box, installer: InstallerTests.Watched(box, steps));
            model.PickColor(GreenColor);
            model.TryIt();
            model.SetHotKey(Keys(ctrl: true, alt: true, shift: false, 'J'));
            steps.Clear();

            Assert.True(model.Primary());

            Assert.Equal(
                installed
                    ? new[] { "wait 60 without entry", "wait 2 with entry", "theme" }
                    : new[] { "wait 2 with entry", "theme" },
                steps);
            Assert.Equal(GreenColor, box.Windows.Theme.Accent);
        });

        [Fact]
        public void Installing_the_Windows_color_after_a_try_gives_the_icon_and_accent_the_original_one() => Run(box =>
        {
            var model = Model(box);
            model.PickColor(BlueColor);
            model.TryIt();
            model.UseWindowsColor();

            Assert.True(model.Primary());

            AssertColor(box, RedColor);
            Assert.Equal(FakeWindows.Red, box.Windows.Store.Load()?[ThemeKeys.AccentColor]?.Value);
        });

        [Fact]
        public void Saving_after_a_try_gives_the_icon_a_color_picked_in_Windows_before_it() => Run(box =>
        {
            Install(box, GreenColor);
            box.Windows.Theme.WriteAccent(Purple);
            var model = Model(box);
            model.PickColor(BlueColor);
            model.TryIt();
            model.UseWindowsColor();

            Assert.True(model.Primary());

            AssertColor(box, Purple);
            Assert.Equal(FakeWindows.Red, box.Windows.Store.Load()?[ThemeKeys.AccentColor]?.Value);
        });

        [Fact]
        public void Updating_with_the_Windows_color_after_a_try_does_not_give_the_icon_the_tried_one() => Run(box =>
        {
            box.Installer().Install(box.Source, Chosen(null), HotKey.Default);
            var model = Model(box, version: Newer);
            model.PickColor(BlueColor);
            model.TryIt();
            model.UseWindowsColor();

            Assert.True(model.Primary());

            AssertColor(box, RedColor);
        });

        [Theory]
        [InlineData(false, false)]
        [InlineData(false, true)]
        [InlineData(true, false)]
        [InlineData(true, true)]
        public void Closing_after_a_failure_brings_the_original_back(bool installed, bool afterTheColors) => Run(box =>
        {
            if (installed)
            {
                Install(box, BlueColor);
            }

            var original = installed ? BlueColor : RedColor;
            var before = box.Windows.Registry.Dump();
            var model = Model(box);
            model.PickColor(GreenColor);
            model.TryIt();
            model.SetHotKey(Keys(ctrl: true, alt: true, shift: false, 'J'));
            if (afterTheColors)
            {
                // The second write of this value is the installer's own; the first puts the colors back.
                var writes = 0;
                box.Windows.Registry.Writing = (key, name) =>
                {
                    if (name == "StartColorMenu" && ++writes == 2)
                    {
                        throw new IOException("Fake failure on " + name);
                    }
                };
            }
            else
            {
                box.Shortcuts.Reset(failingWrite: 1);
            }

            Assert.False(model.Primary());

            Assert.Equal(afterTheColors ? original : GreenColor, box.Windows.Theme.Accent);

            model.Closing();

            Assert.Equal(before, box.Windows.Registry.Dump());
        });

        [Fact]
        public void Install_then_try_then_close_goes_back_to_the_installed_look() => Run(box =>
        {
            var model = Model(box);
            model.PickColor(BlueColor);
            Assert.True(model.Primary());
            var installed = box.Windows.Registry.Dump();
            model.PickColor(GreenColor);
            model.TryIt();

            model.Closing();

            Assert.Equal(installed, box.Windows.Registry.Dump());
            Assert.NotNull(box.Windows.Store.Load());
        });

        [Fact]
        public void Closing_while_another_run_is_busy_leaves_the_try_and_logs_it() => Run(box =>
        {
            var busy = false;
            var model = Model(box, inTurn: action =>
            {
                if (busy)
                {
                    return false;
                }

                action();
                return true;
            });
            model.TryIt();
            var tried = box.Windows.Registry.Dump();
            busy = true;

            model.Closing();

            Assert.Equal(tried, box.Windows.Registry.Dump());
            Assert.Single(box.Log.Errors);
        });

        [Theory]
        [InlineData(false)]
        [InlineData(true)]
        public void Closing_keeps_a_color_picked_in_Windows_during_a_try(bool installed) => Run(box =>
        {
            if (installed)
            {
                Install(box, GreenColor);
            }

            var theme = box.Windows.Theme;
            var dark = theme.IsDark;
            var shown = theme.AccentShown;
            var model = Model(box);
            model.PickColor(BlueColor);
            model.TryIt();
            theme.WriteAccent(Purple);

            model.Closing();

            Assert.Equal(Purple, theme.Accent);
            Assert.Equal(Purple, theme.MenuAccent);
            Assert.Equal(dark, theme.IsDark);
            Assert.Equal(shown, theme.AccentShown);
            Assert.Equal(installed, box.Windows.Store.Load() != null);
        });

        [Fact]
        public void Saving_the_Windows_color_keeps_one_picked_in_Windows_during_a_try() => Run(box =>
        {
            Install(box, GreenColor);
            var model = Model(box);
            model.PickColor(BlueColor);
            model.TryIt();
            box.Windows.Theme.WriteAccent(Purple);
            model.UseWindowsColor();

            Assert.True(model.Primary());

            Assert.Equal(Purple, box.Windows.Theme.Accent);
            Assert.Equal(Purple, box.Windows.Theme.MenuAccent);
        });

        [Fact]
        public void Uninstalling_brings_back_a_color_picked_in_Windows_during_a_try_before_installing() => Run(box =>
        {
            var model = Model(box);
            model.PickColor(BlueColor);
            model.TryIt();
            box.Windows.Theme.WriteAccent(Purple);
            Assert.True(model.Primary());
            Assert.Equal(BlueColor, box.Windows.Theme.Accent);

            box.Installer().Uninstall();

            Assert.Equal(Purple, box.Windows.Theme.Accent);
        });

        [Fact]
        public void A_color_picked_in_Windows_between_two_tries_is_the_one_kept() => Run(box =>
        {
            var model = Model(box);
            model.PickColor(BlueColor);
            model.TryIt();
            box.Windows.Theme.WriteAccent(Purple);
            model.TryIt();

            model.Closing();

            Assert.Equal(Purple, box.Windows.Theme.Accent);
            Assert.False(box.Windows.Theme.IsDark);
        });

        [Fact]
        public void Signing_out_does_not_wait_for_its_turn_as_long() => Run(box =>
        {
            var before = box.Windows.Registry.Dump();
            var atOnce = 0;
            var model = new SetupViewModel(
                box.Installer(), new FakeHotKeyProbe(), box.Paths, box.Windows.Theme, box.Windows.Store, Running,
                box.Source, box.Log, inTurnAtOnce: action =>
                {
                    atOnce++;
                    action();
                    return true;
                });
            model.TryIt();

            model.SigningOut();

            Assert.Equal(1, atOnce);
            Assert.Equal(before, box.Windows.Registry.Dump());
        });

        [Fact]
        public void Signing_out_during_an_install_leaves_the_install_alone() => Run(box =>
        {
            var model = Model(box);
            model.PickColor(BlueColor);
            model.TryIt();
            box.Windows.Registry.Writing = (key, name) =>
            {
                if (key == UninstallKey)
                {
                    model.SigningOut();
                }
            };

            Assert.True(model.Primary());

            Assert.Equal(BlueColor, box.Windows.Theme.Accent);
            Assert.True(box.Windows.Theme.IsDark);
        });

        [Fact]
        public void Settings_and_keys_left_from_an_earlier_installation_are_offered() => Run(box =>
        {
            var keys = Keys(ctrl: true, alt: false, shift: true, 'J');
            box.Installer().Install(box.Source, new Settings(BlueColor, false, true), keys);
            File.Delete(box.Paths.ExePath);
            // Windows still holds the keys for the app's own shortcut.
            var probe = new FakeHotKeyProbe { Registered = true };

            var model = Model(box, probe);

            Assert.False(model.IsInstalled);
            Assert.Equal(BlueColor, model.ChosenColor);
            Assert.False(model.UseInDark);
            Assert.True(model.UseInLight);
            Assert.Equal(keys, model.HotKey);
            Assert.Null(model.Message);
            Assert.True(model.Primary());
            Assert.Equal(keys, box.Installer().InstalledHotKey);
        });

        [Theory]
        [InlineData(false)]
        [InlineData(true)]
        public void A_leftover_settings_file_that_cannot_be_used_gives_the_first_run_choices(bool locked) => Run(box =>
        {
            Directory.CreateDirectory(box.Paths.SettingsFolder);
            File.WriteAllText(box.Paths.SettingsPath, "accent_color: bluish\n");
            using var held = locked
                ? new FileStream(box.Paths.SettingsPath, FileMode.Open, FileAccess.Read, FileShare.None)
                : null;

            var model = Model(box);

            Assert.Null(model.ChosenColor);
            Assert.False(model.UseInDark);
            Assert.Null(model.Message);
        });

        [Fact]
        public void Installed_opens_expanded_with_save() => Run(box =>
        {
            box.Installer().Install(
                box.Source, new Settings(BlueColor, false, true), Keys(ctrl: true, alt: false, shift: true, 'J'));

            var model = Model(box);

            Assert.True(model.IsInstalled);
            Assert.True(model.IsExpanded);
            Assert.Equal("button_save", model.PrimaryButtonId);
            Assert.Equal(BlueColor, model.ChosenColor);
            Assert.False(model.UseInDark);
            Assert.True(model.UseInLight);
            Assert.Equal("Ctrl + Shift + J", model.HotKeyText);
            Assert.Null(model.Message);
        });

        [Fact]
        public void Installed_without_keys_or_settings_uses_the_first_run_ones() => Run(box =>
        {
            Install(box, BlueColor);
            File.Delete(box.Paths.ToggleShortcut);
            File.Delete(box.Paths.SettingsPath);

            var model = Model(box);

            Assert.Equal(HotKey.Default, model.HotKey);
            Assert.Null(model.ChosenColor);
            Assert.Null(model.Message);
        });

        [Fact]
        public void Saving_does_not_switch_the_mode_or_copy_the_exe() => Run(box =>
        {
            Install(box, BlueColor);
            File.WriteAllText(box.Source, "another exe");
            var model = Model(box);
            model.PickColor(GreenColor);

            Assert.True(model.Primary());

            Assert.False(box.Windows.Theme.IsDark);
            Assert.Equal(GreenColor, box.Windows.Theme.Accent);
            Assert.Equal("new exe", File.ReadAllText(box.Paths.ExePath));
        });

        [Fact]
        public void Installing_confirms_the_keys_and_how_to_uninstall() => Run(box =>
        {
            var model = Model(box);

            Assert.True(model.Primary());

            Assert.True(model.IsInstalled);
            Assert.True(model.IsExpanded);
            Assert.Equal("button_save", model.PrimaryButtonId);
            Assert.Equal(
                Text.Get("message_ready", "Ctrl + Alt + D") + "\n\n" + Text.Get("label_how_to_uninstall"),
                model.Message);
            Assert.True(File.Exists(box.Paths.ExePath));
        });

        [Fact]
        public void Newer_exe_offers_update() => Run(box =>
        {
            Install(box, BlueColor);
            File.WriteAllText(box.Source, "newer exe");
            var model = Model(box, version: Newer);
            Assert.Equal("button_update", model.PrimaryButtonId);
            Assert.Equal(BlueColor, model.ChosenColor);

            Assert.True(model.Primary());

            Assert.Equal("button_save", model.PrimaryButtonId);
            Assert.Equal("newer exe", File.ReadAllText(box.Paths.ExePath));
            Assert.Equal("2.1.0", box.Windows.Registry.Value(UninstallKey, "DisplayVersion"));
        });

        [Fact]
        public void Broken_settings_file_shows_the_line() => Run(box =>
        {
            Install(box, BlueColor);
            File.WriteAllText(box.Paths.SettingsPath, "# mine\naccent_color: bluish\n");

            var model = Model(box);

            Assert.Contains(Text.Get("error_settings_file"), model.Message);
            Assert.Contains(Text.Get("error_settings_color", 2, "bluish"), model.Message);
            Assert.Contains("dark_mode_use_accent", model.Message);
            Assert.Null(model.ChosenColor);
            Assert.False(model.UseInDark);
            Assert.False(model.UseInLight);
            Assert.Equal("button_save", model.PrimaryButtonId);
        });

        [Fact]
        public void A_settings_file_mistake_stays_shown_until_the_file_is_saved() => Run(box =>
        {
            Install(box, BlueColor);
            File.WriteAllText(box.Paths.SettingsPath, "accent_color: bluish\n");
            var model = Model(box);
            var mistake = model.Message!;

            model.TryIt();
            model.SetHotKey(Keys(ctrl: true, alt: false, shift: true, 'J'));

            Assert.Equal(mistake, model.Message);
            Assert.True(model.Primary());
            Assert.DoesNotContain("bluish", model.Message);
        });

        [Fact]
        public void Unreadable_settings_file_shows_a_message() => Run(box =>
        {
            Install(box, BlueColor);
            using var held = new FileStream(box.Paths.SettingsPath, FileMode.Open, FileAccess.Read, FileShare.None);

            var model = Model(box);

            Assert.Equal(Text.Get("error_settings_unreadable"), model.Message);
            Assert.Null(model.ChosenColor);
            Assert.NotEmpty(box.Log.Errors);
        });

        [Fact]
        public void Install_failure_shows_a_message_and_stays_open() => Run(box =>
        {
            box.IconFails = true;
            var model = Model(box);

            Assert.False(model.Primary());

            Assert.Equal(Text.Get("error_setup_failed"), model.Message);
            Assert.False(model.IsInstalled);
            Assert.Equal("button_install", model.PrimaryButtonId);
            Assert.NotEmpty(box.Log.Errors);
        });

        [Fact]
        public void A_problem_the_user_can_fix_is_named() => Run(box =>
        {
            Install(box, BlueColor);
            var model = Model(box, version: Newer);
            using var held = new FileStream(box.Paths.ExePath, FileMode.Open, FileAccess.Read, FileShare.None);

            Assert.False(model.Primary());

            Assert.Equal(Text.Get("error_app_is_open"), model.Message);
            Assert.Equal("button_update", model.PrimaryButtonId);
        });

        [Fact]
        public void Failed_try_and_close_do_not_throw() => Run(box =>
        {
            var model = Model(box);
            box.Windows.Registry.Writing = (key, name) =>
            {
                if (key == FakeWindows.Accent)
                {
                    throw new IOException("Fake failure");
                }
            };

            model.TryIt();

            Assert.Equal(Text.Get("error_toggle_failed"), model.Message);
            var logged = box.Log.Errors.Count;
            Assert.True(logged > 0);

            model.Closing();

            Assert.True(box.Log.Errors.Count > logged);
        });

        [Fact]
        public void Theme_and_install_work_waits_its_turn() => Run(box =>
        {
            var turns = 0;
            var model = Model(box, inTurn: action =>
            {
                var before = box.Windows.Registry.Dump();
                action();
                turns++;
                Assert.NotEqual(before, box.Windows.Registry.Dump());
                return true;
            });

            model.TryIt();
            model.Closing();
            model.Primary();

            Assert.Equal(3, turns);
        });

        [Fact]
        public void Nothing_happens_while_another_run_is_busy() => Run(box =>
        {
            var before = box.Windows.Registry.Dump();
            var model = Model(box, inTurn: action => false);

            model.TryIt();
            Assert.Equal(Text.Get("error_toggle_failed"), model.Message);
            Assert.False(model.Primary());
            Assert.Equal(Text.Get("error_setup_failed"), model.Message);

            Assert.False(model.IsInstalled);
            Assert.Equal(before, box.Windows.Registry.Dump());
        });

        [Fact]
        public void Every_changed_property_is_announced() => Run(box =>
        {
            var probe = new FakeHotKeyProbe();
            var model = Model(box, probe);
            var raised = new HashSet<string>();
            model.PropertyChanged += (sender, e) => raised.Add(e.PropertyName!);

            void Check(Action action)
            {
                var properties = typeof(SetupViewModel).GetProperties();
                var before = properties.Select(p => p.GetValue(model)).ToList();
                raised.Clear();
                action();
                for (var i = 0; i < properties.Length; i++)
                {
                    if (!Equals(before[i], properties[i].GetValue(model)))
                    {
                        Assert.Contains(properties[i].Name, raised);
                    }
                }
            }

            Check(() => model.IsExpanded = true);
            Check(() => model.ShowDetails = true);
            Check(() => model.PickColor(BlueColor));
            Check(() => model.UseInLight = true);
            Check(() => model.UseInDark = false);
            Check(model.UseWindowsColor);
            probe.Character = '€';
            probe.UsedBy = "Paint";
            Check(() => model.SetHotKey(Keys(ctrl: true, alt: false, shift: true, 'J')));
            probe.UsedBy = null;
            Check(() => model.SetHotKey(HotKey.Default));
            model.IsExpanded = false;
            Check(() => model.Primary());
        });

        private static SetupViewModel Model(
            InstallSandbox box, FakeHotKeyProbe? probe = null, Version? version = null,
            Func<Action, bool>? inTurn = null, Installer? installer = null) => new SetupViewModel(
            installer ?? box.Installer(version), probe ?? new FakeHotKeyProbe(), box.Paths, box.Windows.Theme,
            box.Windows.Store, version ?? Running, box.Source, box.Log, inTurn);

        // The accent on screen, and the color of both kinds of icon.
        private static void AssertColor(InstallSandbox box, Rgb color)
        {
            Assert.Equal(color, box.Windows.Theme.Accent);
            Assert.Equal(color.ToHex(), File.ReadAllText(box.Paths.ToggleIcon));
            Assert.Equal(box.Icon(color), box.Shortcuts.Read(box.Paths.SettingsShortcut)!.IconPath);
        }

        private static void Install(InstallSandbox box, Rgb color) =>
            box.Installer().Install(box.Source, Chosen(color), HotKey.Default);

        private static HotKey Keys(bool ctrl, bool alt, bool shift, char key)
        {
            Assert.True(HotKey.TryCreate(ctrl, alt, shift, key, out var hotKey));
            return hotKey;
        }
    }
}
