// Written by Claude (Claude Sonnet 5.6) on 29 Dec, 2026, for Alex Larkin.
// Copyright © 2026 SIL Global
// SPDX-License-Identifier: MIT

using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Linq;
using System.Runtime.CompilerServices;
using System.Threading;
using LightDarkToggle.Core;

namespace LightDarkToggle.UI
{
    /// <summary>
    /// What the setup window shows and does: the choices, "Try it", Install, Save or Update, and messages.
    /// Use it from one single-threaded apartment thread, the window's.
    /// <para>
    /// Install, Save and Update take seconds, so their work runs on a thread of its own. While
    /// <see cref="IsBusy"/>, the theme, the trial and the installer belong to that thread: nothing here
    /// uses them, except to hurry the installer and, once the thread is done, to put back what was tried.
    /// </para>
    /// </summary>
    public sealed class SetupViewModel : INotifyPropertyChanged
    {
        private const string ShiftName = "label_key_shift";

        // The colors Windows Settings offers, in its order.
        private const string WindowsColors =
            "FFB900 FF8C00 F7630C CA5010 DA3B01 EF6950 D13438 FF4343 E74856 E81123 EA005E C30052 E3008C BF0077 C239B3 9A0089 "
            + "0078D7 0063B1 8E8CD8 6B69D6 8764B8 744DA9 B146C2 881798 0099BC 2D7D9A 00B7C3 038387 00B294 018574 00CC6A 10893E "
            + "7A7574 5D5A58 68768A 515C6B 567C73 486860 498205 107C10 767676 4C4A48 69797E 4A5459 647C64 525E54 847545 7E735F";

        private static readonly IReadOnlyList<Rgb> AllSwatches = WindowsColors.Split(' ').Select(Parse).ToArray();

        private static readonly Rgb DefaultColor = new Rgb(0x00, 0x78, 0xD7);

        private readonly Installer installer;
        private readonly IHotKeyProbe probe;
        private readonly InstallPaths paths;
        private readonly WindowsTheme theme;
        private readonly AccentApplier applier;
        private readonly TrySession trial;
        private readonly string sourceExe;
        private readonly ILog log;
        private readonly Func<Action, bool> inTurn;
        private readonly Func<Action, bool> inTurnAtOnce;

        private readonly Action<Action> start;
        private readonly Action<Action> post;

        // Set unless the work of Install, Save or Update is running.
        private readonly ManualResetEventSlim workOver = new ManualResetEventSlim(true);

        // Until the window's thread has taken in how the work went, which is after workOver.
        private bool isBusy;
        private int? secondsLeft;
        private Action? whenIdle;

        private bool isInstalled;
        private bool isUpdate;
        private bool isExpanded;
        private bool showDetails;
        private bool useInDark;
        private bool useInLight;
        private Rgb? chosenColor;
        private Rgb windowsColor;
        private HotKey hotKey;
        private HotKey? installedHotKey;

        // Message is these three together, so that one does not hide another. A problem with the settings
        // file stays until the file is written again.
        private string? fileProblem;
        private string? notice;
        private string? keyProblem;
        private string? keyNote;
        private bool noticeIsReady;

        /// <param name="running">The version of the running app.</param>
        /// <param name="sourceExe">The running exe, which Install and Update copy.</param>
        /// <param name="inTurn">
        /// Runs an action that changes the theme or the installation while nothing else does. It returns
        /// false, without running it, if something else still was. The default just runs it.
        /// </param>
        /// <param name="inTurnAtOnce">
        /// The same, for signing out, which must not be held up. The default is <paramref name="inTurn"/>.
        /// </param>
        /// <param name="start">
        /// Runs the work of Install, Save or Update, as <see cref="OnOwnThread"/> does. The default runs it
        /// at once.
        /// </param>
        /// <param name="post">
        /// Has the window's thread run an action later, without waiting for it. The default runs it at once.
        /// </param>
        public SetupViewModel(
            Installer installer, IHotKeyProbe probe, InstallPaths paths, WindowsTheme theme, OriginalThemeStore store,
            Version running, string sourceExe, ILog log, Func<Action, bool>? inTurn = null,
            Func<Action, bool>? inTurnAtOnce = null, Action<Action>? start = null, Action<Action>? post = null)
        {
            this.installer = installer;
            this.probe = probe;
            this.paths = paths;
            this.theme = theme;
            applier = new AccentApplier(theme, store);
            trial = new TrySession(theme, applier, store);
            this.sourceExe = sourceExe;
            VersionText = running.ToString(3);
            this.log = log;
            this.inTurn = inTurn ?? (action =>
            {
                action();
                return true;
            });
            this.inTurnAtOnce = inTurnAtOnce ?? this.inTurn;
            this.start = start ?? (action => action());
            this.post = post ?? (action => action());
            installer.Countdown = left => this.post(() => ShowTimeLeft(left));

            var state = installer.State(running);
            isInstalled = state != InstallState.NotInstalled;
            isUpdate = state == InstallState.RunningIsNewer;
            isExpanded = isInstalled;

            var settings = (isInstalled ? ReadSettings() : LeftoverSettings()) ?? Settings.FirstRun(theme);
            chosenColor = settings.AccentColor;
            useInDark = settings.DarkModeUseAccent;
            useInLight = settings.LightModeUseAccent;
            windowsColor = WindowsColor();

            installedHotKey = isInstalled ? installer.InstalledHotKey : installer.KeptHotKey;
            hotKey = installedHotKey ?? HotKey.Default;
            CheckKeys();
        }

        public event PropertyChangedEventHandler? PropertyChanged;

        public bool IsInstalled => isInstalled;

        /// <summary>The running app's version, such as 2.0.0.</summary>
        public string VersionText { get; }

        /// <summary>The Windows mode now, which the window follows.</summary>
        public bool IsWindowsDark => theme.IsDarkNow;

        /// <summary>True while Install, Save or Update is at work, when nothing else can be started.</summary>
        public bool IsBusy
        {
            get => isBusy;
            private set => Set(ref isBusy, value);
        }

        /// <summary>How much longer the shortcut keys can take to set up; null when not waiting for them.</summary>
        public string? Countdown => secondsLeft is int seconds ? Text.Get("message_setting_up_keys", seconds) : null;

        /// <summary>How long signing out waits for the work to end.</summary>
        public TimeSpan SignOutWorkWait { get; set; } = TimeSpan.FromSeconds(4);

        public string SettingsPath => paths.SettingsPath;

        public ILog Log => log;

        /// <summary>Before installing, the temporary folder, so that nothing is added to the user's folders.</summary>
        public string GuideFolder => isInstalled ? paths.DataFolder : paths.TemporaryFolder;

        /// <summary>Whether the full page shows.</summary>
        public bool IsExpanded
        {
            get => isExpanded;
            set => Set(ref isExpanded, value);
        }

        /// <summary>Whether the list of exactly what changes shows.</summary>
        public bool ShowDetails
        {
            get => showDetails;
            set => Set(ref showDetails, value);
        }

        /// <summary>Null for the Windows color.</summary>
        public Rgb? ChosenColor => chosenColor;

        /// <summary>The color to draw: the chosen one, or the one Windows would have.</summary>
        public Rgb ShownColor => chosenColor ?? windowsColor;

        public bool UseInDark
        {
            get => useInDark;
            set => Set(ref useInDark, value);
        }

        public bool UseInLight
        {
            get => useInLight;
            set => Set(ref useInLight, value);
        }

        public HotKey HotKey => hotKey;

        /// <summary>The keys as shown to people, in the display language.</summary>
        public string HotKeyText =>
            (hotKey.Ctrl ? "Ctrl + " : "")
            + (hotKey.Alt ? "Alt + " : "")
            + (hotKey.Shift ? Text.Get(ShiftName) + " + " : "")
            // The key itself is the last word of the English form.
            + hotKey.Display.Substring(hotKey.Display.LastIndexOf(' ') + 1);

        public string PrimaryButtonId => !isInstalled ? "button_install" : isUpdate ? "button_update" : "button_save";

        /// <summary>A problem or a confirmation; null if there is nothing to say.</summary>
        public string? Message
        {
            get
            {
                var parts = new[] { fileProblem, notice, keyProblem }.Where(part => part != null).ToList();
                return parts.Count == 0 ? null : string.Join("\n\n", parts);
            }
        }

        /// <summary>Whether the keys are taken, which stops Install, Save and Update.</summary>
        public bool KeysAreTaken() => keyProblem != null;

        /// <summary>Something to know about the keys that does not stop anything; null if nothing.</summary>
        public string? KeyNote => keyNote;

        public IReadOnlyList<Rgb> Swatches => AllSwatches;

        public void PickColor(Rgb color)
        {
            chosenColor = color;
            Raise(nameof(ChosenColor));
            Raise(nameof(ShownColor));

            // Otherwise the choice would not show anywhere.
            if (!useInDark && !useInLight)
            {
                UseInDark = true;
            }
        }

        public void UseWindowsColor()
        {
            chosenColor = null;
            Raise(nameof(ChosenColor));
            Raise(nameof(ShownColor));
        }

        public void SetHotKey(HotKey key)
        {
            if (isBusy)
            {
                return;
            }

            hotKey = key;
            Raise(nameof(HotKey));
            Raise(nameof(HotKeyText));

            // A confirmation names the old keys.
            if (noticeIsReady)
            {
                SetNotice(null);
            }

            CheckKeys();
        }

        /// <summary>Switches the mode for real, with the choices on screen. Never throws.</summary>
        public void TryIt()
        {
            if (isBusy)
            {
                return;
            }

            try
            {
                var ran = inTurn(() => trial.Toggle(Choices()));
                SetNotice(ran ? null : Text.Get("error_toggle_failed"));
            }
            catch (Exception e)
            {
                log.Error("Could not try the choices.", e);
                SetNotice(Text.Get("error_toggle_failed"));
            }
        }

        /// <summary>
        /// A thread for the work of Install, Save or Update: single-threaded apartment, for the shortcut
        /// objects, and not a background thread, so that the process does not end halfway through it.
        /// </summary>
        public static Thread OnOwnThread(Action work)
        {
            var thread = new Thread(() => work());
            thread.SetApartmentState(ApartmentState.STA);
            thread.Start();
            return thread;
        }

        /// <summary>
        /// Installs, saves or updates, as <see cref="PrimaryButtonId"/> says, without switching the mode.
        /// <paramref name="over"/> is told, on the window's thread, whether it did; if not, there is a
        /// <see cref="Message"/>. Does nothing while <see cref="IsBusy"/>. Never throws.
        /// </summary>
        public void Primary(Action<bool> over)
        {
            if (isBusy)
            {
                over(false);
                return;
            }

            SetNotice(null);
            if (!CheckKeys())
            {
                over(false);
                return;
            }

            // Everything the working thread needs from the choices, taken here.
            var choices = Choices();
            var keys = hotKey;
            var installed = isInstalled;
            var update = isUpdate;

            installer.Unhurry();
            workOver.Reset();
            try
            {
                IsBusy = true;
                start(() => Work(choices, keys, installed, update, over));
            }
            catch (Exception e)
            {
                workOver.Set();
                Done(ran: false, e, null, over);
            }
        }

        /// <summary>
        /// The same, for work that is done at once, as by default. True if it installed, saved or updated.
        /// </summary>
        public bool Primary()
        {
            var done = false;
            Primary(ok => done = ok);
            return done;
        }

        /// <summary>Runs an action now, or if <see cref="IsBusy"/>, once the work is over.</summary>
        public void WhenIdle(Action action)
        {
            if (isBusy)
            {
                whenIdle += action;
            }
            else
            {
                action();
            }
        }

        /// <summary>Logs something unexpected that stopped one action, and says so in <see cref="Message"/>.</summary>
        public void ReportProblem(
            string what, Exception e, string stringId = "error_window_failed", string? argument = null)
        {
            log.Error(what, e);
            SetNotice(argument == null ? Text.Get(stringId) : Text.Get(stringId, argument));
        }

        /// <summary>
        /// Puts back what "Try it" changed, unless it has been installed or saved since. While
        /// <see cref="IsBusy"/>, it first waits for the work to end. Never throws.
        /// </summary>
        public void Closing()
        {
            // The window stays open during the work, so this is for when it cannot be kept.
            workOver.Wait();
            PutBack(inTurn);
        }

        /// <summary>
        /// The same as <see cref="Closing"/>, for when Windows is signing out or shutting down, which waits
        /// for this. Work under way is hurried, and waited for only so long. Never throws.
        /// </summary>
        public void SigningOut()
        {
            if (isBusy)
            {
                // Not rolled back. The working thread never waits for this one, so this cannot deadlock.
                installer.Hurry();
                if (!workOver.Wait(SignOutWorkWait))
                {
                    log.Error(trial.IsActive
                        ? "The work did not end in time, so what was tried was not put back."
                        : "The work did not end in time.");
                    return;
                }
            }

            // If the work succeeded, it has ended the trial, and this does nothing.
            PutBack(inTurnAtOnce);
        }

        private void PutBack(Func<Action, bool> turn)
        {
            if (!trial.IsActive)
            {
                return;
            }

            try
            {
                if (!turn(trial.Cancel))
                {
                    log.Error("Still busy, so what was tried was not put back.");
                }
            }
            catch (Exception e)
            {
                log.Error("Could not put back what was tried.", e);
            }
        }

        private static Rgb Parse(string hex) =>
            Rgb.TryParse(hex, out var color) ? color : throw new FormatException(hex);

        private Settings Choices() => new Settings(chosenColor, useInDark, useInLight);

        // On the working thread. It only posts to the window's thread, which may be waiting for it.
        private void Work(Settings choices, HotKey keys, bool installed, bool update, Action<bool> over)
        {
            var ran = false;
            Exception? failure = null;
            Rgb? color = null;
            try
            {
                ran = inTurn(() => theme.AsOneChange(() => color = SetUp(choices, keys, installed, update)));
            }
            catch (Exception e)
            {
                failure = e;
            }
            finally
            {
                workOver.Set();
            }

            post(() => Done(ran, failure, color, over));
        }

        // Returns the Windows color afterwards, or null if it could not be read.
        private Rgb? SetUp(Settings choices, HotKey keys, bool installed, bool update)
        {
            var tried = trial.IsActive;
            Rgb? color;
            try
            {
                // The installer puts the tried colors back just before its own theme writes, so that a tried
                // color is not taken for one chosen in Windows. No earlier: writing them keeps Explorer too
                // busy to renew the Start menu entry.
                if (!installed)
                {
                    installer.Install(sourceExe, choices, keys, trial.RestoreColors);
                }
                else if (update)
                {
                    installer.Update(sourceExe, choices, keys, trial.RestoreColors);
                }
                else
                {
                    installer.Save(choices, keys, trial.RestoreColors);
                }

                // Read here, while what was just written can still be told apart from what Windows shows.
                color = ReadWindowsColor();
            }
            catch (Exception)
            {
                if (tried)
                {
                    theme.Announce();
                }

                throw;
            }

            trial.Keep();
            return color;
        }

        // Back on the window's thread.
        private void Done(bool ran, Exception? failure, Rgb? color, Action<bool> over)
        {
            var done = failure == null && ran;
            try
            {
                ShowTimeLeft(null);
                if (done)
                {
                    windowsColor = color ?? windowsColor;
                    ShowInstalled();
                }
                else
                {
                    if (failure != null)
                    {
                        log.Error("Could not finish setting up.", failure);
                    }

                    SetNotice(Text.Get((failure as InstallException)?.StringId ?? "error_setup_failed"));
                }
            }
            finally
            {
                // Whatever goes wrong above or in hearing of it, or the window could never be used or closed
                // again, and a fault message or a close that was asked for would be lost.
                try
                {
                    IsBusy = false;
                }
                finally
                {
                    try
                    {
                        over(done);
                    }
                    finally
                    {
                        var waiting = whenIdle;
                        whenIdle = null;
                        waiting?.Invoke();
                    }
                }
            }
        }

        private void ShowTimeLeft(TimeSpan? left)
        {
            var seconds = left is TimeSpan time ? (int)Math.Ceiling(time.TotalSeconds) : (int?)null;
            if (secondsLeft != seconds)
            {
                secondsLeft = seconds;
                Raise(nameof(Countdown));
            }
        }

        private void ShowInstalled()
        {
            isInstalled = true;
            isUpdate = false;
            installedHotKey = hotKey;
            Set(ref fileProblem, null, nameof(Message));
            Raise(nameof(IsInstalled));
            Raise(nameof(PrimaryButtonId));
            Raise(nameof(GuideFolder));
            IsExpanded = true;
            Raise(nameof(ShownColor));
            SetNotice(Text.Get("message_ready", HotKeyText) + "\n\n" + Text.Get("label_how_to_uninstall"));
            noticeIsReady = true;
        }

        // The install has happened by now, so a problem here must not be reported as its failure.
        private Rgb? ReadWindowsColor()
        {
            try
            {
                return WindowsColor();
            }
            catch (Exception e)
            {
                log.Error("Could not read the accent color.", e);
                return null;
            }
        }

        // The accent there would be with the Windows color chosen. Read while nothing is being tried.
        private Rgb WindowsColor() => applier.AccentAfterRestore() ?? DefaultColor;

        // Null, with a message if something is wrong, when there are no saved settings to use.
        private Settings? ReadSettings()
        {
            try
            {
                var result = SettingsFile.Read(paths.SettingsPath);
                if (result.Problems.Count > 0)
                {
                    var lines = result.Problems.Select(p => Text.Get(p.StringId, p.Line, p.Value));
                    fileProblem = Text.Get("error_settings_file") + "\n" + string.Join("\n", lines);
                }

                return result.Settings;
            }
            catch (Exception e)
            {
                log.Error("Could not read the settings file.", e);
                fileProblem = Text.Get("error_settings_unreadable");
                return null;
            }
        }

        // Valid settings left from an earlier installation; null otherwise, without a message, as there is
        // nothing for the person to put right before installing.
        private Settings? LeftoverSettings()
        {
            try
            {
                return SettingsFile.Read(paths.SettingsPath).Settings;
            }
            catch (Exception e)
            {
                log.Error("Could not read the settings file.", e);
                return null;
            }
        }

        // Updates what is said about the keys. False if they are taken.
        private bool CheckKeys()
        {
            string? problem = null;
            string? note = null;
            try
            {
                // Windows itself may hold the keys on the app's own Start menu entry, so they are not checked.
                if (installedHotKey?.ToShellValue() != hotKey.ToShellValue())
                {
                    var ours = new[] { paths.ToggleShortcut, paths.SettingsShortcut, paths.DesktopShortcut };
                    if (probe.ShortcutUsing(hotKey, ours) is string other)
                    {
                        problem = Text.Get("error_keys_taken", HotKeyText, other);
                    }
                    else if (probe.IsRegisteredElsewhere(hotKey))
                    {
                        problem = Text.Get("error_keys_in_use", HotKeyText);
                    }
                }

                if (probe.CharacterTypedBy(hotKey) is char typed)
                {
                    note = Text.Get("note_keys_type_character", HotKeyText, typed);
                }
            }
            catch (Exception e)
            {
                // The check is best effort, so it does not block.
                log.Error("Could not check the shortcut keys.", e);
            }

            Set(ref keyNote, note, nameof(KeyNote));
            Set(ref keyProblem, problem, nameof(Message));
            return problem == null;
        }

        private void SetNotice(string? text)
        {
            noticeIsReady = false;
            Set(ref notice, text, nameof(Message));
        }

        private void Set<T>(ref T field, T value, [CallerMemberName] string? property = null)
        {
            if (!EqualityComparer<T>.Default.Equals(field, value))
            {
                field = value;
                Raise(property!);
            }
        }

        private void Raise(string property) =>
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(property));
    }
}
