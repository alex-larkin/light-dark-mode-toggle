// Written by Claude (Claude Sonnet 5.6) on 29 Dec, 2026, for Alex Larkin.
// Copyright © 2026 SIL Global
// SPDX-License-Identifier: MIT

using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Automation.Peers;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Data;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using LightDarkToggle.Core;
using LightDarkToggle.Tests.Fakes;
using LightDarkToggle.UI;
using Xunit;
using static LightDarkToggle.Tests.WindowHarness;

namespace LightDarkToggle.Tests
{
    // One at a time: WPF can break for good when two threads first load the same XAML at once.
    [Collection("Setup window")]
    public class SetupWindowTests
    {
        private static readonly Rgb Yellow = new Rgb(0xFF, 0xB9, 0x00);

        [Theory]
        [InlineData(false, English)]
        [InlineData(true, English)]
        [InlineData(false, Spanish)]
        [InlineData(true, Spanish)]
        public void Loads_in_both_themes_and_languages(bool dark, string culture) => Run(culture, box =>
        {
            var ids = new HashSet<string>(TranslationIds());
            using var errors = new BindingErrors();
            Dark(box, dark);
            var window = Show(Model(box));

            foreach (var expanded in new[] { false, true })
            {
                var model = (SetupViewModel)window.DataContext;
                model.IsExpanded = expanded;
                model.ShowDetails = expanded;
                Pump();

                var texts = Descendants<TextBlock>(window).Where(t => t.IsVisible).Select(t => t.Text).ToList();
                Assert.NotEmpty(texts);
                Assert.DoesNotContain(texts, ids.Contains);
            }

            Assert.Equal(culture == Spanish ? "Instalar" : "Install", Part<Button>(window, "Primary").Content);
            Assert.Equal(dark ? Color.FromRgb(0x20, 0x20, 0x20) : Color.FromRgb(0xF3, 0xF3, 0xF3), Background(window));
            Assert.Empty(errors.Messages);
            window.Close();
        });

        [Theory]
        [InlineData(English)]
        [InlineData(Spanish)]
        public void Title_bar_shows_the_version(string culture) => Run(culture, box =>
        {
            var window = Show(Model(box));

            Assert.Equal("Light Dark Mode Toggle v2.0.0", window.Title);
            window.Close();
        });

        [Fact]
        public void A_broken_binding_would_be_noticed() => Run(English, box =>
        {
            using var errors = new BindingErrors();
            var window = Show(Model(box));

            Part<TextBlock>(window, "MessageText").SetBinding(TextBlock.TextProperty, new Binding("NoSuchProperty"));
            Pump();

            Assert.NotEmpty(errors.Messages);
            window.Close();
        });

        [Theory]
        [InlineData(English)]
        [InlineData(Spanish)]
        public void Notice_is_visible_before_install_in_both_views(string culture) => Run(culture, box =>
        {
            var model = Model(box);
            var window = Show(model);
            var notice = Part<TextBlock>(window, "Notice");

            foreach (var expanded in new[] { false, true })
            {
                model.IsExpanded = expanded;
                Pump();

                Assert.True(notice.IsVisible);
                Assert.Equal(Text.Get("label_changes_notice"), notice.Text);
                AssertDirectlyAboveTheButtons(window);
            }

            window.Close();
        });

        [Fact]
        public void Installed_view_has_save_links_and_no_show_less() => Run(English, box =>
        {
            Install(box, InstallSandbox.Blue);
            var window = Show(Model(box));

            Assert.Equal("Save", Part<Button>(window, "Primary").Content);
            Assert.True(Part<Button>(window, "OpenSettings").IsVisible);
            Assert.True(Part<Button>(window, "Uninstall").IsVisible);
            Assert.False(Part<Button>(window, "ShowLess").IsVisible);
            Assert.False(Part<Button>(window, "Customize").IsVisible);
            Assert.Contains("\"Save\"", Part<TextBlock>(window, "Notice").Text);
            Assert.DoesNotContain("Install", Part<TextBlock>(window, "Notice").Text);
            window.Close();
        });

        [Theory]
        [InlineData(false)]
        [InlineData(true)]
        public void Every_control_has_an_accessible_name(bool installed) => Run(English, box =>
        {
            if (installed)
            {
                Install(box, InstallSandbox.Red);
            }

            var model = Model(box);
            var window = Show(model);
            var names = new List<string>();
            foreach (var expanded in new[] { false, true })
            {
                model.IsExpanded = expanded || installed;
                Pump();
                var controls = Descendants<Control>(window)
                    .Where(c => c.IsVisible && c.Focusable && !(c is ScrollViewer) && !(c.TemplatedParent is ScrollBar))
                    .ToList();
                Assert.NotEmpty(controls);
                foreach (var control in controls)
                {
                    var name = UIElementAutomationPeer.CreatePeerForElement(control)?.GetName();
                    Assert.False(string.IsNullOrWhiteSpace(name), $"{control.GetType().Name} {control.Name} has no name");
                    names.Add(name!);
                }
            }

            Assert.Contains("Color #E81123", names);
            Assert.Contains("Keyboard shortcut: Ctrl + Alt + D", names);
            window.Close();
        });

        [Fact]
        public void Previews_have_accessible_names_and_the_message_is_a_live_region() => Run(English, box =>
        {
            var window = Show(Model(box));

            Assert.Contains("Light mode", AutomationProperties.GetName(Part<ModePreview>(window, "LightPreview")));
            Assert.Contains("Dark mode", AutomationProperties.GetName(Part<ModePreview>(window, "DarkPreview")));
            Assert.NotEqual(
                AutomationLiveSetting.Off, AutomationProperties.GetLiveSetting(Part<TextBlock>(window, "MessageText")));
            window.Close();
        });

        [Fact]
        public void Choosing_a_swatch_picks_the_color_and_marks_it_with_more_than_color() => Run(English, box =>
        {
            var model = Model(box);
            var window = Show(model);
            model.IsExpanded = true;
            Pump();
            var swatch = Swatch(window, "Color #0078D7");
            Assert.True(Part<RadioButton>(window, "WindowsColor").IsChecked);

            swatch.IsChecked = true;
            Pump();

            Assert.Equal(InstallSandbox.Blue, model.ChosenColor);
            Assert.False(Part<RadioButton>(window, "WindowsColor").IsChecked);
            Assert.True(((FrameworkElement)swatch.Template.FindName("Mark", swatch)).IsVisible);
            var other = Swatch(window, "Color #E81123");
            Assert.False(((FrameworkElement)other.Template.FindName("Mark", other)).IsVisible);

            Part<RadioButton>(window, "WindowsColor").IsChecked = true;
            Pump();

            Assert.Null(model.ChosenColor);
            Assert.False(swatch.IsChecked);
            window.Close();
        });

        [Fact]
        public void A_custom_color_is_picked_and_shown_as_selected() => Run(English, box =>
        {
            var model = Model(box);
            var window = Show(model);
            model.IsExpanded = true;
            window.PickCustomColor = _ => new Rgb(1, 2, 3);
            Pump();

            Click(Part<Button>(window, "CustomColor"));

            Assert.Equal(new Rgb(1, 2, 3), model.ChosenColor);
            Assert.True(Part<FrameworkElement>(window, "CustomMark").IsVisible);
            Assert.Contains("#010203", AutomationProperties.GetName(Part<Button>(window, "CustomColor")));
            window.Close();
        });

        [Fact]
        public void Text_on_any_accent_is_readable()
        {
            Assert.Equal(Colors.Black, SetupWindow.InkOn(Yellow));
            Assert.Equal(Colors.White, SetupWindow.InkOn(new Rgb(0, 0x30, 0x80)));
            for (var r = 0; r < 256; r += 15)
            {
                for (var g = 0; g < 256; g += 15)
                {
                    for (var b = 0; b < 256; b += 15)
                    {
                        var accent = Color.FromRgb((byte)r, (byte)g, (byte)b);
                        var ink = SetupWindow.InkOn(new Rgb((byte)r, (byte)g, (byte)b));
                        Assert.True(Contrast(accent, ink) >= 4.5, $"{accent} with {ink}");
                    }
                }
            }
        }

        [Fact]
        public void Light_preview_colors_its_taskbar_when_ticked() => Run(English, box =>
        {
            var model = Model(box);
            var window = Show(model);
            var light = Part<ModePreview>(window, "LightPreview");
            var plain = light.TaskbarColor;

            model.UseInLight = true;
            Pump();

            var shade = AccentShades.ShadeAt(AccentShades.PaletteFor(InstallSandbox.Red), 5);
            Assert.NotEqual(plain, light.TaskbarColor);
            Assert.Equal(Color.FromRgb(shade.R, shade.G, shade.B), light.TaskbarColor);
            Assert.Equal("Light mode", Part<CheckBox>(window, "LightBox").Content);
            window.Close();
        });

        [Theory]
        [InlineData(English)]
        [InlineData(Spanish)]
        public void Small_screen_scrolls_and_keeps_notice_and_buttons_in_view(string culture) => Run(culture, box =>
        {
            var model = Model(box);
            var window = Show(model, workAreaHeight: 500);
            model.IsExpanded = true;
            model.ShowDetails = true;
            Pump();

            Assert.True(window.ActualHeight <= 500);
            var scroller = Part<ScrollViewer>(window, "Scroller");
            Assert.True(scroller.ScrollableHeight > 0);
            Assert.True(scroller.ViewportHeight >= 150, $"only {scroller.ViewportHeight} left to scroll in");
            var root = (FrameworkElement)window.Content;
            foreach (var name in new[] { "Notice", "Primary", "TryButton" })
            {
                var element = Part<FrameworkElement>(window, name);
                var bottom = element.TranslatePoint(new Point(0, element.ActualHeight), root).Y;
                Assert.True(element.IsVisible && bottom <= root.ActualHeight + 0.5, name + " is out of view");
            }

            window.Close();
        });

        [Fact]
        public void The_details_link_shows_the_list_from_its_top_and_hides_it_again() => Run(English, box =>
        {
            var window = Show(Model(box), workAreaHeight: 500);
            var details = Part<FrameworkElement>(window, "Details");
            var scroller = Part<ScrollViewer>(window, "Scroller");
            Assert.False(details.IsVisible);
            Assert.Equal("See exactly what changes", Part<Button>(window, "SeeDetails").Content);

            Click(Part<Button>(window, "SeeDetails"));

            Assert.True(details.IsVisible);
            Assert.Equal("Close extra details", Part<Button>(window, "SeeDetails").Content);
            Assert.InRange(details.TranslatePoint(new Point(0, 0), scroller).Y, -1, 1);

            Click(Part<Button>(window, "SeeDetails"));

            Assert.False(details.IsVisible);
            Assert.Equal("See exactly what changes", Part<Button>(window, "SeeDetails").Content);
            window.Close();
        });

        [Fact]
        public void Theme_follows_windows_while_open() => Run(English, box =>
        {
            Dark(box, false);
            var window = Show(Model(box));
            Dark(box, true);

            // To this window only, not a broadcast.
            SendMessage(new WindowInteropHelper(window).Handle, 0x001A, IntPtr.Zero, "ImmersiveColorSet");
            Pump();

            Assert.Equal(Color.FromRgb(0x20, 0x20, 0x20), Background(window));
            window.Close();
        });

        [Fact]
        public void Closing_puts_back_what_was_tried() => Run(English, box =>
        {
            var before = box.Windows.Registry.Dump();
            var window = Show(Model(box));
            Click(Part<Button>(window, "TryButton"));
            Assert.NotEqual(before, box.Windows.Registry.Dump());

            window.Close();

            Assert.Equal(before, box.Windows.Registry.Dump());
        });

        [Fact]
        public void Saying_no_to_uninstall_changes_nothing() => Run(English, box =>
        {
            Install(box, InstallSandbox.Blue);
            var window = Show(Model(box));
            var asked = 0;
            var started = 0;
            window.ConfirmUninstall = () => { asked++; return false; };
            window.StartUninstall = () => { started++; return true; };
            Click(Part<Button>(window, "TryButton"));
            var tried = box.Windows.Registry.Dump();

            Click(Part<Button>(window, "Uninstall"));

            Assert.Equal(1, asked);
            Assert.Equal(0, started);
            Assert.True(window.IsVisible);
            Assert.Equal(tried, box.Windows.Registry.Dump());
            window.Close();
        });

        [Fact]
        public void Uninstall_puts_back_what_was_tried_then_hands_off_and_closes() => Run(English, box =>
        {
            Install(box, InstallSandbox.Blue);
            var before = box.Windows.Registry.Dump();
            var window = Show(Model(box));
            IReadOnlyList<string>? atHandoff = null;
            window.ConfirmUninstall = () => true;
            window.StartUninstall = () =>
            {
                atHandoff = box.Windows.Registry.Dump();
                return true;
            };
            Click(Part<Button>(window, "TryButton"));

            Click(Part<Button>(window, "Uninstall"));

            Assert.Equal(before, atHandoff);
            Assert.False(window.IsVisible);
        });

        [Fact]
        public void Window_stays_open_when_uninstall_cannot_start() => Run(English, box =>
        {
            Install(box, InstallSandbox.Blue);
            var window = Show(Model(box));
            window.ConfirmUninstall = () => true;

            Click(Part<Button>(window, "Uninstall"));

            Assert.True(window.IsVisible);
            window.Close();
        });

        [Fact]
        public void Open_settings_file_starts_notepad_by_full_path() => Run(English, box =>
        {
            Install(box, InstallSandbox.Blue);
            var window = Show(Model(box));
            ProcessStartInfo? started = null;
            window.StartProgram = info => started = info;

            Click(Part<Button>(window, "OpenSettings"));

            Assert.Equal(
                Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows), "notepad.exe"),
                started!.FileName);
            Assert.Equal("\"" + box.Paths.SettingsPath + "\"", started.Arguments);
            Assert.False(started.UseShellExecute);
            window.Close();
        });

        [Fact]
        public void A_settings_file_that_cannot_be_opened_is_reported() => Run(English, box =>
        {
            Install(box, InstallSandbox.Blue);
            var window = Show(Model(box));
            window.StartProgram = _ => throw new InvalidOperationException("No Notepad.");

            Click(Part<Button>(window, "OpenSettings"));

            Assert.Equal(Text.Get("error_window_failed"), Part<TextBlock>(window, "MessageText").Text);
            Assert.Contains(box.Log.Errors, error => error.Contains("No Notepad."));
            window.Close();
        });

        [Theory]
        [InlineData(Key.D, Key.None, ModifierKeys.Control | ModifierKeys.Alt, HotKeyPress.Recorded, "Ctrl + Alt + D")]
        [InlineData(Key.System, Key.K, ModifierKeys.Alt | ModifierKeys.Shift, HotKeyPress.Recorded, "Alt + Shift + K")]
        [InlineData(Key.System, Key.F10, ModifierKeys.Control | ModifierKeys.Shift, HotKeyPress.Recorded, "Ctrl + Shift + F10")]
        [InlineData(Key.Tab, Key.None, ModifierKeys.None, HotKeyPress.LeftAlone, null)]
        [InlineData(Key.Tab, Key.None, ModifierKeys.Shift, HotKeyPress.LeftAlone, null)]
        [InlineData(Key.Escape, Key.None, ModifierKeys.None, HotKeyPress.LeftAlone, null)]
        [InlineData(Key.Enter, Key.None, ModifierKeys.None, HotKeyPress.LeftAlone, null)]
        [InlineData(Key.System, Key.F4, ModifierKeys.Alt, HotKeyPress.LeftAlone, null)]
        [InlineData(Key.LeftCtrl, Key.None, ModifierKeys.Control, HotKeyPress.LeftAlone, null)]
        [InlineData(Key.System, Key.LeftAlt, ModifierKeys.Alt, HotKeyPress.LeftAlone, null)]
        [InlineData(Key.D, Key.None, ModifierKeys.Control, HotKeyPress.Refused, null)]
        [InlineData(Key.D, Key.None, ModifierKeys.None, HotKeyPress.Refused, null)]
        [InlineData(Key.F12, Key.None, ModifierKeys.Control | ModifierKeys.Alt, HotKeyPress.Refused, null)]
        [InlineData(Key.D, Key.None, ModifierKeys.Control | ModifierKeys.Alt | ModifierKeys.Windows, HotKeyPress.Refused, null)]
        public void Key_presses_become_shortcut_keys_only_when_allowed(
            Key key, Key systemKey, ModifierKeys modifiers, HotKeyPress expected, string? display)
        {
            var resolved = HotKeyBox.Resolve(key, systemKey, Key.None, Key.None);
            var result = HotKeyBox.Read(resolved, modifiers, out var recorded);

            Assert.Equal(expected, result);
            Assert.Equal(display, recorded?.Display);
        }

        [Theory]
        [InlineData(Key.D, Key.D)]
        [InlineData(Key.System, Key.K)]
        [InlineData(Key.DeadCharProcessed, Key.OemTilde)]
        [InlineData(Key.ImeProcessed, Key.J)]
        public void The_pressed_key_is_found_however_Windows_reports_it(Key key, Key expected) =>
            Assert.Equal(expected, HotKeyBox.Resolve(key, Key.K, Key.OemTilde, Key.J));

        [Theory]
        [InlineData(English, "desktop icon", "Start menu")]
        [InlineData(Spanish, "icono del escritorio", "menú Inicio")]
        public void The_list_of_changes_names_every_way_to_switch_the_mode(string culture, string icon, string menu) =>
            Run(culture, box =>
            {
                var text = Text.Get("details_mode");

                Assert.Contains(icon, text);
                Assert.Contains(menu, text);
            });

        [Theory]
        [InlineData(false)]
        [InlineData(true)]
        public void The_key_box_shows_that_it_is_waiting_for_keys(bool dark) => Run(English, box =>
        {
            Dark(box, dark);
            var model = Model(box);
            var window = Show(model);
            model.IsExpanded = true;
            Pump();
            var keys = Part<HotKeyBox>(window, "Keys");
            var before = Descendants<TextBlock>(window).Count(t => t.Text == Text.Get("hint_keys_press"));
            Assert.Equal(1, before);

            keys.Focus();
            Pump();

            Assert.True(keys.IsKeyboardFocused, "the box did not take the focus");
            var mark = keys.Template.FindName("Waiting", keys) as FrameworkElement;
            Assert.True(mark?.IsVisible == true, "no waiting mark");
            Assert.Contains(Descendants<TextBlock>(window), t => t.Text == Text.Get("hint_keys_waiting"));

            Part<Button>(window, "TryButton").Focus();
            Pump();

            Assert.False(mark!.IsVisible);
            Assert.DoesNotContain(Descendants<TextBlock>(window), t => t.Text == Text.Get("hint_keys_waiting"));
            window.Close();
        });

        [Theory]
        [InlineData(false, "Install")]
        [InlineData(true, "Save")]
        public void Once_keys_are_pressed_the_prompt_says_what_to_do_next(bool installed, string button) => Run(English, box =>
        {
            if (installed)
            {
                Install(box, InstallSandbox.Blue);
            }

            var probe = new FakeHotKeyProbe();
            var model = Model(box, probe);
            var window = Show(model);
            model.IsExpanded = true;
            Pump();
            var keys = Part<HotKeyBox>(window, "Keys");
            var prompt = Part<TextBlock>(window, "KeyPrompt");
            var next = $"You can press different keys, or click \"{button}\".";
            keys.Focus();
            Pump();
            Assert.Equal(Text.Get("hint_keys_waiting"), prompt.Text);

            // Not a shortcut, so it is still waiting.
            Assert.True(keys.Press(Key.J, ModifierKeys.Control));
            Assert.Equal(Text.Get("hint_keys_waiting"), prompt.Text);

            Assert.True(keys.Press(Key.J, ModifierKeys.Control | ModifierKeys.Alt));
            Assert.Equal(next, prompt.Text);

            // Taken keys cannot be saved, so it must not suggest that.
            probe.UsedBy = "Mi Programa";
            Assert.True(keys.Press(Key.K, ModifierKeys.Control | ModifierKeys.Alt));
            Assert.Equal(Text.Get("hint_keys_press_others"), prompt.Text);

            probe.UsedBy = null;
            Assert.True(keys.Press(Key.L, ModifierKeys.Control | ModifierKeys.Alt));
            Assert.Equal(next, prompt.Text);

            Part<Button>(window, "TryButton").Focus();
            Pump();
            Assert.Equal(Text.Get("hint_keys_press"), prompt.Text);

            // Clicked again, it waits again.
            keys.Focus();
            Pump();
            Assert.Equal(Text.Get("hint_keys_waiting"), prompt.Text);
            window.Close();
        });

        [Fact]
        public void A_note_about_the_keys_is_announced_when_it_changes() => Run(English, box =>
        {
            var probe = new FakeHotKeyProbe();
            var model = Model(box, probe);
            var window = Show(model);
            model.IsExpanded = true;
            var note = Part<TextBlock>(window, "KeyNote");
            var announced = new List<string>();
            window.Announce = element =>
            {
                if (element == note)
                {
                    announced.Add(note.Text);
                }
            };
            probe.Character = '€';
            Assert.True(HotKey.TryCreate(true, true, false, 'E', out var keys));

            model.SetHotKey(keys);
            Pump();
            model.PickColor(InstallSandbox.Blue);
            Pump();

            Assert.Equal(model.KeyNote, Assert.Single(announced));
            window.Close();
        });

        [Fact]
        public void A_window_in_a_test_raises_no_real_screen_reader_events() => Run(English, box =>
        {
            var window = Show(Model(box));

            Assert.NotEqual(typeof(SetupWindow), window.Announce.Method.DeclaringType);
            window.Close();
        });

        // Renewing the Start menu entry, as for new keys, takes several seconds.
        [Theory]
        [InlineData(false)]
        [InlineData(true)]
        public void Saving_shows_the_wait_cursor_until_it_is_over(bool fails) => Run(English, box =>
        {
            Install(box, InstallSandbox.Blue);
            var installer = box.Installer();
            installer.ShortcutRenewalWait = TimeSpan.FromSeconds(3);
            Cursor? during = null;
            Window? opened = null;
            installer.Pause = _ => during = opened!.Cursor;
            var model = new SetupViewModel(
                installer, new FakeHotKeyProbe(), box.Paths, box.Windows.Theme, box.Windows.Store,
                InstallSandbox.Running, box.Source, box.Log);
            var window = Show(model);
            opened = window;
            Assert.True(HotKey.TryCreate(true, true, false, 'J', out var keys));
            model.SetHotKey(keys);
            box.Shortcuts.Reset(failingWrite: fails ? 1 : 0);

            Click(Part<Button>(window, "Primary"));

            Assert.Equal(Cursors.Wait, during);
            Assert.Null(window.Cursor);
            window.Close();
        });

        // The message is on screen from the start, so without this the button seems to do nothing.
        [Theory]
        [InlineData(false)]
        [InlineData(true)]
        public void A_button_stopped_by_the_keys_goes_to_the_key_box(bool expanded) => Run(English, box =>
        {
            var model = Model(box, new FakeHotKeyProbe { UsedBy = "Mi Programa" });
            var window = Show(model, workAreaHeight: 500);
            model.IsExpanded = expanded;
            Pump();
            var message = Part<TextBlock>(window, "MessageText");
            var announced = 0;
            window.Announce = element => announced += element == message ? 1 : 0;
            var disk = box.Disk();
            var registry = box.Windows.Registry.Dump();

            // Twice, as someone does who thinks the button is broken.
            foreach (var press in new[] { 1, 2 })
            {
                var button = Part<Button>(window, "Primary");
                button.Focus();
                Click(button);

                var keys = Part<HotKeyBox>(window, "Keys");
                Assert.True(model.IsExpanded);
                Assert.True(keys.IsKeyboardFocused, "the key box does not have the focus");
                Assert.True((keys.Template.FindName("Waiting", keys) as FrameworkElement)?.IsVisible == true);
                Assert.Equal(Text.Get("hint_keys_waiting"), Part<TextBlock>(window, "KeyPrompt").Text);
                AssertInView(Part<ScrollViewer>(window, "Scroller"), keys);
                Assert.Equal(press, announced);
            }

            Assert.False(model.IsInstalled);
            Assert.Equal(disk, box.Disk());
            Assert.Equal(registry, box.Windows.Registry.Dump());
            window.Close();
        });

        [Fact]
        public void A_button_stopped_for_another_reason_keeps_the_focus() => Run(English, box =>
        {
            box.Shortcuts.ReadFails = true;
            var model = Model(box);
            var window = Show(model);
            var button = Part<Button>(window, "Primary");
            button.Focus();

            Click(button);

            Assert.Equal(Text.Get("error_setup_failed"), model.Message);
            Assert.True(button.IsKeyboardFocused);
            Assert.False(model.IsExpanded);
            window.Close();
        });

        private static void AssertInView(ScrollViewer scroller, FrameworkElement element)
        {
            var top = element.TranslatePoint(new Point(), scroller).Y;
            Assert.InRange(top, 0, scroller.ViewportHeight - element.ActualHeight);
        }

        [Theory]
        [InlineData(100, 400, 0, 700, 100)]   // fits where it is
        [InlineData(500, 400, 0, 700, 300)]   // past the bottom
        [InlineData(-60, 400, 0, 700, 0)]     // above the top
        [InlineData(-10, 700, 0, 700, 0)]     // as tall as the area
        [InlineData(100, 900, 40, 700, 40)]   // taller than the area: the title bar wins
        [InlineData(0, 400, 40, 700, 40)]     // a taskbar at the top
        public void The_window_is_kept_inside_the_work_area(
            double top, double height, double areaTop, double areaBottom, double expected) =>
            Assert.Equal(expected, SetupWindow.TopOnScreen(top, height, areaTop, areaBottom));

        [Fact]
        public void Signing_out_puts_back_what_was_tried_and_does_not_block_it() => Run(English, box =>
        {
            var before = box.Windows.Registry.Dump();
            var window = Show(Model(box));
            Click(Part<Button>(window, "TryButton"));

            // WM_QUERYENDSESSION, to this window only.
            var answer = SendMessage(new WindowInteropHelper(window).Handle, 0x0011, IntPtr.Zero, IntPtr.Zero);

            Assert.NotEqual(IntPtr.Zero, answer);
            Assert.Equal(before, box.Windows.Registry.Dump());
            window.Close();
        });

        [Theory]
        [InlineData(Spanish, "Modo claro", "Modo oscuro")]
        [InlineData(English, "Light mode", "Dark mode")]
        public void A_preview_name_has_no_capital_in_mid_sentence(string culture, string light, string dark) =>
            Run(culture, box =>
            {
                var window = Show(Model(box));

                foreach (var (preview, mode) in new[] { ("LightPreview", light), ("DarkPreview", dark) })
                {
                    Assert.StartsWith(mode, AutomationProperties.GetName(Part<ModePreview>(window, preview)));
                }

                window.Close();
            });

        [Fact]
        public void A_recorded_key_reaches_the_model_and_a_refused_one_shows_a_hint() => Run(English, box =>
        {
            var model = Model(box);
            var window = Show(model);
            model.IsExpanded = true;
            Pump();
            var keys = Part<HotKeyBox>(window, "Keys");
            var hint = Part<TextBlock>(window, "KeyHint");

            keys.Press(Key.J, ModifierKeys.Control);
            Pump();
            Assert.True(hint.IsVisible);
            Assert.Equal("Ctrl + Alt + D", model.HotKeyText);

            keys.Press(Key.J, ModifierKeys.Control | ModifierKeys.Alt);
            Pump();
            Assert.False(hint.IsVisible);
            Assert.Equal("Ctrl + Alt + J", model.HotKeyText);
            Assert.Equal("Ctrl + Alt + J", keys.Content);
            window.Close();
        });

        [Theory]
        [InlineData(English, false, "Troubleshooting and README")]
        [InlineData(English, true, "Troubleshooting and README")]
        [InlineData(Spanish, false, "Solución de problemas y LÉAME")]
        [InlineData(Spanish, true, "Solución de problemas y LÉAME")]
        public void The_guide_button_is_in_both_views(string culture, bool installed, string label) => Run(culture, box =>
        {
            if (installed)
            {
                Install(box, InstallSandbox.Blue);
            }

            var model = Model(box);
            var window = Show(model);

            foreach (var expanded in new[] { false, true })
            {
                model.IsExpanded = expanded || installed;
                Pump();

                var button = Part<Button>(window, "Guide");
                Assert.True(button.IsVisible);
                Assert.Equal(label, button.Content);
                AssertBesideTheDetailsLink(window, button);
            }

            window.Close();
        });

        [Theory]
        [InlineData(English, "guide-eng.pdf")]
        [InlineData(Spanish, "guide-spa.pdf")]
        public void The_guide_is_written_on_click_and_opened_in_the_window_language(string culture, string name) =>
            Run(culture, box =>
            {
                var window = Show(Model(box));
                ProcessStartInfo? started = null;
                window.StartProgram = info => started = info;
                var path = Path.Combine(box.Paths.TemporaryFolder, name);
                Assert.False(File.Exists(path));

                Click(Part<Button>(window, "Guide"));

                Assert.Equal(path, started!.FileName);
                Assert.True(started.UseShellExecute);
                Assert.True(File.Exists(path));
                Assert.False(Directory.Exists(box.Paths.DataFolder));
                window.Close();
            });

        [Fact]
        public void Once_installed_the_guide_goes_in_the_data_folder() => Run(English, box =>
        {
            var model = Model(box);
            var window = Show(model);
            ProcessStartInfo? started = null;
            window.StartProgram = info => started = info;

            // Installed from this same window.
            Assert.True(model.Primary());
            Click(Part<Button>(window, "Guide"));

            Assert.Equal(Path.Combine(box.Paths.DataFolder, "guide-eng.pdf"), started!.FileName);
            window.Close();
        });

        [Fact]
        public void A_guide_that_cannot_be_opened_is_reported_with_its_path() => Run(English, box =>
        {
            var window = Show(Model(box));
            window.StartProgram = _ => throw new InvalidOperationException("No PDF app.");

            Click(Part<Button>(window, "Guide"));

            var path = Path.Combine(box.Paths.TemporaryFolder, "guide-eng.pdf");
            Assert.Equal(Text.Get("error_cannot_open_guide", path), Part<TextBlock>(window, "MessageText").Text);
            Assert.Contains(box.Log.Errors, error => error.Contains("No PDF app."));
            window.Close();
        });

        [Fact]
        public void A_guide_that_cannot_be_written_is_reported_without_a_path_to_it() => Run(English, box =>
        {
            var window = Show(Model(box));
            var opened = false;
            window.StartProgram = _ => opened = true;
            // A file where the guide's folder should be.
            Directory.CreateDirectory(Path.GetDirectoryName(box.Paths.TemporaryFolder));
            File.WriteAllText(box.Paths.TemporaryFolder, "");

            Click(Part<Button>(window, "Guide"));

            Assert.False(opened);
            Assert.Equal(Text.Get("error_window_failed"), Part<TextBlock>(window, "MessageText").Text);
            Assert.Contains(box.Log.Errors, error => error.Contains("guide"));
            window.Close();
        });

        [Theory]
        [InlineData(English, "guide-eng.pdf")]
        [InlineData(Spanish, "guide-spa.pdf")]
        public void The_list_of_changes_names_the_guide(string culture, string name) => Run(culture, box =>
        {
            var model = Model(box);
            var window = Show(model);
            model.ShowDetails = true;
            Pump();

            var texts = Descendants<TextBlock>(Part<Border>(window, "Details")).Select(t => t.Text).ToList();

            Assert.Contains(texts, text => text.Contains(name));
            Assert.Contains(texts, text => text.Contains(@"%TEMP%\LightDarkModeToggle"));
            window.Close();
        });

        private static void AssertBesideTheDetailsLink(SetupWindow window, Button button)
        {
            var root = (FrameworkElement)window.Content;
            var link = Part<Button>(window, "SeeDetails");
            var linkRight = link.TranslatePoint(new Point(link.ActualWidth, 0), root).X;
            var left = button.TranslatePoint(new Point(), root).X;
            var right = button.TranslatePoint(new Point(button.ActualWidth, 0), root).X;

            Assert.True(left >= linkRight, "the button covers the link");
            Assert.True(right <= root.ActualWidth, "the button is cut off");

            // All of its text on one line.
            button.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
            Assert.True(button.ActualWidth + button.Margin.Left + button.Margin.Right >= button.DesiredSize.Width - 0.5);
            button.InvalidateMeasure();
        }

        private static Color Background(SetupWindow window) =>
            ((SolidColorBrush)((Panel)window.Content).Background).Color;

        private static RadioButton Swatch(SetupWindow window, string name) =>
            Descendants<RadioButton>(window).Single(b => AutomationProperties.GetName(b) == name);

        private static void Click(Button button)
        {
            button.RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent));
            Pump();
        }

        private static void AssertDirectlyAboveTheButtons(SetupWindow window)
        {
            var footer = Part<Panel>(window, "Footer");
            var notice = Part<FrameworkElement>(window, "Notice");
            var buttons = Part<FrameworkElement>(window, "Buttons");
            Assert.Equal(footer.Children.IndexOf(notice) + 1, footer.Children.IndexOf(buttons));
        }

        private static double Contrast(Color first, Color second)
        {
            static double Channel(byte value)
            {
                var c = value / 255.0;
                return c <= 0.04045 ? c / 12.92 : Math.Pow((c + 0.055) / 1.055, 2.4);
            }

            static double Luminance(Color c) =>
                (0.2126 * Channel(c.R)) + (0.7152 * Channel(c.G)) + (0.0722 * Channel(c.B));

            var one = Luminance(first);
            var two = Luminance(second);
            return (Math.Max(one, two) + 0.05) / (Math.Min(one, two) + 0.05);
        }

        private static IEnumerable<string> TranslationIds()
        {
            using var stream = typeof(Text).Assembly.GetManifestResourceStream(
                "LightDarkToggle_String_ID_Translations.yaml");
            using var reader = new StreamReader(stream);
            return StringTable.Parse(reader.ReadToEnd()).Ids.ToList();
        }

        [DllImport("user32.dll", EntryPoint = "SendMessageW", CharSet = CharSet.Unicode)]
        private static extern IntPtr SendMessage(IntPtr window, int message, IntPtr wParam, string lParam);

        [DllImport("user32.dll", EntryPoint = "SendMessageW")]
        private static extern IntPtr SendMessage(IntPtr window, int message, IntPtr wParam, IntPtr lParam);
    }
}
