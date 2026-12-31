// Written by Claude (Claude Sonnet 5.6) on 29 Dec, 2026, for Alex Larkin.
// Copyright © 2026 SIL Global
// SPDX-License-Identifier: MIT

using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Automation.Peers;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Threading;
using LightDarkToggle.Core;

namespace LightDarkToggle.UI
{
    /// <summary>
    /// The setup and settings window, over a <see cref="SetupViewModel"/>. Everything that would reach
    /// outside the window can be replaced, so that tests open no dialog and start nothing.
    /// </summary>
    public partial class SetupWindow : Window
    {
        private const int IconPixels = 64;
        private const int QueryEndSession = 0x0011; // WM_QUERYENDSESSION

        private readonly SetupViewModel model;
        private readonly Dictionary<Rgb, RadioButton> swatches = new Dictionary<Rgb, RadioButton>();
        private Rgb? drawnColor;
        private string? shownMessage;
        private string? shownKeyNote;
        private bool countdownSaid;

        // Asked to close during the work, so it closes once that has succeeded.
        private bool closeWhenDone;
        private double? workAreaHeight;

        // Whether the key box has recorded keys since it got the focus.
        private bool keysRecorded;

        // True while the choices are being set from the model, so that this is not taken for a click.
        private bool syncing;

        public SetupWindow(SetupViewModel model)
        {
            this.model = model;
            DataContext = model;
            InitializeComponent();
            Title += " v" + model.VersionText;
            WindowTheme.Follow(this, () => model.IsWindowsDark);
            AddSwatches();
            SummaryIcon.Source = IconWriter.Render(IconPixels);

            ConfirmUninstall = AskToUninstall;
            PickCustomColor = AskForColor;

            WindowsColor.Checked += (_, __) => Choose(null);
            CustomColor.Click += (_, __) => ChooseCustom();
            Keys.Recorded += (_, key) =>
            {
                KeyHint.Visibility = Visibility.Collapsed;
                keysRecorded = true;
                model.SetHotKey(key);
            };
            Keys.Refused += (_, __) => ShowKeyHint();
            Keys.LostKeyboardFocus += (_, __) => KeyHint.Visibility = Visibility.Collapsed;
            Keys.IsKeyboardFocusedChanged += (_, __) =>
            {
                keysRecorded = false;
                RefreshKeyPrompt();
            };
            Customize.Click += (_, __) => Expand(true, ShowLess);
            ShowLess.Click += (_, __) => Expand(false, Customize);
            SeeDetails.Click += (_, __) => ToggleDetails();
            TryButton.Click += (_, __) => model.TryIt();
            Primary.Click += (_, __) => RunPrimary();
            OpenSettings.Click += (_, __) => OpenSettingsFile();
            Uninstall.Click += (_, __) => UninstallApp();
            Guide.Click += (_, __) => OpenGuide();
            Scroller.ScrollChanged += (_, __) => TabStopWhenScrollable(Scroller);
            MessageScroller.ScrollChanged += (_, __) => TabStopWhenScrollable(MessageScroller);

            model.PropertyChanged += OnModelChanged;
            Closing += (_, e) =>
            {
                if (model.IsBusy)
                {
                    e.Cancel = true;
                    closeWhenDone = true;
                }
                else
                {
                    model.Closing();
                }
            };
            SourceInitialized += (_, __) =>
            {
                LimitHeight();
                HwndSource.FromHwnd(new WindowInteropHelper(this).Handle).AddHook(WatchForSignOut);
            };
            // The first size may come before the window has its place.
            Loaded += (_, __) => KeepOnScreen();
            LocationChanged += (_, __) => LimitHeight();
            DpiChanged += (_, __) => LimitHeight();
            SizeChanged += (_, __) => KeepOnScreen();

            Refresh();
        }

        /// <summary>Asks whether to uninstall.</summary>
        public Func<bool> ConfirmUninstall { get; set; }

        /// <summary>Starts uninstalling, which needs this process to end. False if it could not start.</summary>
        public Func<bool> StartUninstall { get; set; } = () => false;

        /// <summary>Shows the Windows color dialog, starting at a color; null if canceled.</summary>
        public Func<Rgb, Rgb?> PickCustomColor { get; set; }

        public Action<ProcessStartInfo> StartProgram { get; set; } = info => Process.Start(info)?.Dispose();

        /// <summary>
        /// The height to fit in, in device-independent units. Null, as in the app, means the work area of
        /// the monitor the window is on, and the window is then also kept inside it.
        /// </summary>
        public double? WorkAreaHeight
        {
            get => workAreaHeight;
            set
            {
                workAreaHeight = value;
                LimitHeight();
            }
        }

        /// <summary>Has screen readers say an element's text.</summary>
        public Action<UIElement> Announce { get; set; } = AnnounceLiveRegion;

        /// <summary>Where the top of a window of a height goes, so that it is inside the work area.</summary>
        public static double TopOnScreen(double top, double height, double areaTop, double areaBottom) =>
            // The top wins, so that the title bar is never out of reach.
            Math.Max(areaTop, Math.Min(top, areaBottom - height));

        /// <summary>Black or white, whichever reads better on a color; one of them always reads well.</summary>
        public static Color InkOn(Rgb color)
        {
            static double Channel(byte value)
            {
                var c = value / 255.0;
                return c <= 0.04045 ? c / 12.92 : Math.Pow((c + 0.055) / 1.055, 2.4);
            }

            var luminance = (0.2126 * Channel(color.R)) + (0.7152 * Channel(color.G)) + (0.0722 * Channel(color.B));
            var withBlack = (luminance + 0.05) / 0.05;
            var withWhite = 1.05 / (luminance + 0.05);
            return withBlack >= withWhite ? Colors.Black : Colors.White;
        }

        /// <summary>Notepad, by its full path, on the settings file.</summary>
        private ProcessStartInfo Notepad() => new ProcessStartInfo(
            Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows), "notepad.exe"),
            "\"" + model.SettingsPath + "\"")
        {
            UseShellExecute = false,
        };

        private static SolidColorBrush Brush(Color color)
        {
            var brush = new SolidColorBrush(color);
            brush.Freeze();
            return brush;
        }

        private static SolidColorBrush Brush(Rgb color) => Brush(Color.FromRgb(color.R, color.G, color.B));

        private static void Show(UIElement element, bool shown) =>
            element.Visibility = shown ? Visibility.Visible : Visibility.Collapsed;

        // So that the keyboard can scroll text that has nothing else to focus.
        private static void TabStopWhenScrollable(ScrollViewer scroller) =>
            scroller.IsTabStop = scroller.ScrollableHeight > 0;

        private void AddSwatches()
        {
            var style = (Style)FindResource("Swatch");
            foreach (var color in model.Swatches)
            {
                var swatch = new RadioButton
                {
                    Style = style,
                    GroupName = "Accent",
                    Background = Brush(color),
                    Foreground = Brush(InkOn(color)),
                    ToolTip = color.ToHex(),
                };
                AutomationProperties.SetName(swatch, Text.Get("name_color_swatch", color.ToHex()));
                swatch.Checked += (_, __) => Choose(color);
                swatches[color] = swatch;
                Swatches.Children.Add(swatch);
            }
        }

        private void Choose(Rgb? color)
        {
            if (syncing)
            {
                return;
            }

            if (color is Rgb chosen)
            {
                model.PickColor(chosen);
            }
            else
            {
                model.UseWindowsColor();
            }
        }

        private void ChooseCustom()
        {
            if (PickCustomColor(model.ShownColor) is Rgb color)
            {
                model.PickColor(color);
            }
        }

        private void OnModelChanged(object sender, PropertyChangedEventArgs e) => Refresh();

        // Everything that is not simply bound.
        private void Refresh()
        {
            var installed = model.IsInstalled;
            var expanded = model.IsExpanded;
            Show(Tagline, !expanded);
            Show(CompactPanel, !expanded);
            Show(FullPanel, expanded);
            Show(Customize, !expanded);
            Show(ShowLess, expanded && !installed);
            Show(InstalledLinks, installed);
            Show(Details, model.ShowDetails);
            SeeDetails.Content = Text.Get(model.ShowDetails ? "link_details_close" : "link_details");

            var primary = Text.Get(model.PrimaryButtonId);
            Primary.Content = primary;
            Notice.Text = installed
                ? Text.Get("label_changes_notice_installed", primary)
                : Text.Get("label_changes_notice");

            RefreshColor();

            LightPreview.Accent = DarkPreview.Accent = model.ShownColor;
            LightPreview.Shown = model.UseInLight;
            DarkPreview.Shown = model.UseInDark;

            Keys.Content = model.HotKeyText;
            AutomationProperties.SetName(Keys, Text.Get("name_hotkey", model.HotKeyText));
            DetailsToggle.Text = Text.Get("details_shortcut_toggle", model.HotKeyText);
            RefreshKeyPrompt();
            Show(KeyNote, model.KeyNote != null);
            AnnounceKeyNote();

            RefreshMessage();
            RefreshWork();
        }

        // The box keeps taking keys while it has the focus, so the prompt says what can be done next.
        private void RefreshKeyPrompt() => KeyPrompt.Text =
            !Keys.IsKeyboardFocused ? Text.Get("hint_keys_press")
            : !keysRecorded ? Text.Get("hint_keys_waiting")
            : model.KeysAreTaken() ? Text.Get("hint_keys_press_others")
            : Text.Get("hint_keys_recorded", Text.Get(model.PrimaryButtonId));

        // While Install, Save or Update is at work, nothing that changes something can be used.
        private void RefreshWork()
        {
            var busy = model.IsBusy;
            FullPanel.IsEnabled = TryButton.IsEnabled = Primary.IsEnabled = !busy;
            // Over this window only, and also over its text boxes and links.
            Cursor = busy ? Cursors.Wait : null;
            ForceCursor = busy;

            var left = model.Countdown;
            Countdown.Text = left ?? "";
            Show(Countdown, left != null);
            if (!busy)
            {
                countdownSaid = false;
            }
            else if (left != null && !countdownSaid)
            {
                // Once, not every second.
                countdownSaid = true;
                Dispatcher.BeginInvoke(DispatcherPriority.Loaded, new Action(() => Announce(Countdown)));
            }
        }

        // Signing out or shutting down does not close the window, so what was tried is put back here. The
        // message is left unhandled, so Windows is told to go on.
        private IntPtr WatchForSignOut(IntPtr window, int message, IntPtr wParam, IntPtr lParam, ref bool handled)
        {
            if (message == QueryEndSession)
            {
                model.SigningOut();
            }

            return IntPtr.Zero;
        }

        private void AnnounceKeyNote()
        {
            var note = model.KeyNote;
            if (note == shownKeyNote)
            {
                return;
            }

            shownKeyNote = note;
            if (note != null)
            {
                // Once the binding has set the text and it is laid out.
                Dispatcher.BeginInvoke(DispatcherPriority.Loaded, new Action(() => Announce(KeyNote)));
            }
        }

        private void RefreshColor()
        {
            var chosen = model.ChosenColor;
            var shown = model.ShownColor;

            syncing = true;
            WindowsColor.IsChecked = chosen == null;
            foreach (var pair in swatches)
            {
                pair.Value.IsChecked = chosen == pair.Key;
            }

            syncing = false;

            var custom = chosen is Rgb color && !swatches.ContainsKey(color);
            Show(CustomMark, custom);
            AutomationProperties.SetName(
                CustomColor,
                custom ? Text.Get("name_custom_color", shown.ToHex()) : Text.Get("button_custom"));
            CustomSwatch.Background = Brush(shown);

            var name = chosen?.ToHex() ?? Text.Get("summary_windows_color");
            var where = model.UseInDark
                ? model.UseInLight ? "summary_in_both" : "summary_in_dark"
                : model.UseInLight ? "summary_in_light" : "summary_in_neither";
            SummaryColor.Text = Text.Get(where, name);
            SummarySwatch.Background = Brush(shown);

            if (drawnColor != shown)
            {
                drawnColor = shown;
                Primary.Background = Brush(shown);
                Primary.Foreground = Brush(InkOn(shown));
            }
        }

        private void RefreshMessage()
        {
            var message = model.Message;
            Show(MessageCard, message != null);
            if (message == shownMessage)
            {
                return;
            }

            shownMessage = message;
            MessageText.Text = message ?? "";
            MessageScroller.ScrollToTop();
            if (message != null)
            {
                // Once it is laid out, have screen readers say it.
                Dispatcher.BeginInvoke(DispatcherPriority.Loaded, new Action(() => Announce(MessageText)));
            }
        }

        private static void AnnounceLiveRegion(UIElement element) =>
            UIElementAutomationPeer.CreatePeerForElement(element)?.RaiseAutomationEvent(
                AutomationEvents.LiveRegionChanged);

        private void ShowKeyHint()
        {
            KeyHint.Visibility = Visibility.Visible;
            Dispatcher.BeginInvoke(DispatcherPriority.Loaded, new Action(() =>
            {
                KeyHint.BringIntoView();
                Announce(KeyHint);
            }));
        }

        private void RunPrimary()
        {
            // The button is disabled then, so only code can get here.
            if (model.IsBusy)
            {
                return;
            }

            var said = shownMessage;
            var focused = Keyboard.FocusedElement;
            model.Primary(done => PrimaryOver(done, said, focused));
        }

        private void PrimaryOver(bool done, string? said, IInputElement? focused)
        {
            var close = closeWhenDone;
            closeWhenDone = false;
            if (!done && model.KeysAreTaken())
            {
                ShowKeys(said);
            }
            else if (focused is UIElement { IsVisible: true } element)
            {
                // Disabling it moved the focus away.
                element.Focus();
            }

            if (close && done)
            {
                Close();
            }
        }

        // The message about the keys may be on screen already, so the button would seem to do nothing.
        private void ShowKeys(string? said)
        {
            model.IsExpanded = true;
            UpdateLayout();
            Keys.Focus();
            Keys.BringIntoView();

            // A message that changed is announced anyway.
            if (shownMessage == said)
            {
                Dispatcher.BeginInvoke(DispatcherPriority.Loaded, new Action(() => Announce(MessageText)));
            }
        }

        // The button that was pressed disappears, so focus goes to the one that takes its place.
        private void Expand(bool expanded, Button next)
        {
            var focused = Customize.IsKeyboardFocused || ShowLess.IsKeyboardFocused;
            model.IsExpanded = expanded;
            if (focused)
            {
                UpdateLayout();
                next.Focus();
            }
        }

        private void ToggleDetails()
        {
            model.ShowDetails = !model.ShowDetails;
            if (!model.ShowDetails)
            {
                return;
            }

            // The link is below the list, so scroll to where the list starts.
            UpdateLayout();
            Scroller.ScrollToVerticalOffset(Scroller.VerticalOffset + Details.TranslatePoint(new Point(), Scroller).Y);
        }

        private void OpenSettingsFile()
        {
            try
            {
                StartProgram(Notepad());
            }
            catch (Exception e)
            {
                model.ReportProblem("Could not open the settings file.", e);
            }
        }

        private void OpenGuide()
        {
            var language = StringTable.LanguageFor(CultureInfo.CurrentUICulture);
            var opener = new GuideOpener(
                model.GuideFolder, path => StartProgram(new ProcessStartInfo(path) { UseShellExecute = true }),
                model.Log);
            try
            {
                opener.Open(language);
            }
            catch (Exception e)
            {
                var path = opener.PathFor(language);
                if (File.Exists(path))
                {
                    model.ReportProblem("Could not open the guide.", e, "error_cannot_open_guide", path);
                }
                else
                {
                    // There is no file to point to.
                    model.ReportProblem("Could not write the guide.", e);
                }
            }
        }

        private void UninstallApp()
        {
            if (!ConfirmUninstall())
            {
                return;
            }

            // What was tried is put back before uninstalling puts back the original colors.
            model.Closing();
            if (StartUninstall())
            {
                // At once, or the exe stays in use.
                Close();
            }
        }

        private bool AskToUninstall() => MessageBox.Show(
            this, Text.Get("confirm_uninstall"), Title, MessageBoxButton.YesNo, MessageBoxImage.Question,
            MessageBoxResult.No) == MessageBoxResult.Yes;

        private Rgb? AskForColor(Rgb start)
        {
            using var dialog = new System.Windows.Forms.ColorDialog
            {
                FullOpen = true,
                Color = System.Drawing.Color.FromArgb(start.R, start.G, start.B),
            };
            var owner = new DialogOwner(new WindowInteropHelper(this).Handle);
            return dialog.ShowDialog(owner) == System.Windows.Forms.DialogResult.OK
                ? new Rgb(dialog.Color.R, dialog.Color.G, dialog.Color.B)
                : (Rgb?)null;
        }

        // The work area of the window's monitor; before there is a window, that of the main one.
        private Rect WorkArea()
        {
            var handle = new WindowInteropHelper(this).Handle;
            if (handle == IntPtr.Zero)
            {
                return SystemParameters.WorkArea;
            }

            var area = System.Windows.Forms.Screen.FromHandle(handle).WorkingArea;
            var scale = VisualTreeHelper.GetDpi(this);
            return new Rect(
                area.X / scale.DpiScaleX, area.Y / scale.DpiScaleY,
                area.Width / scale.DpiScaleX, area.Height / scale.DpiScaleY);
        }

        private void LimitHeight()
        {
            var height = WorkAreaHeight ?? WorkArea().Height;
            MaxHeight = height;

            // A long message scrolls, rather than pushing the choices out of a small screen.
            MessageScroller.MaxHeight = Math.Max(90, height * 0.22);
        }

        // The window grows downward when it expands.
        private void KeepOnScreen()
        {
            if (WorkAreaHeight != null || WindowState != WindowState.Normal)
            {
                return;
            }

            var area = WorkArea();
            var top = TopOnScreen(Top, ActualHeight, area.Top, area.Bottom);
            if (!double.IsNaN(top) && top != Top)
            {
                Top = top;
            }
        }

        private sealed class DialogOwner : System.Windows.Forms.IWin32Window
        {
            public DialogOwner(IntPtr handle) => Handle = handle;

            public IntPtr Handle { get; }
        }
    }
}
