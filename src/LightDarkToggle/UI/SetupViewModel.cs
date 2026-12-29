// Written by Claude (Claude Sonnet 5.6) on 29 Dec, 2026, for Alex Larkin.
// Copyright © 2026 SIL Global
// SPDX-License-Identifier: MIT

using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Linq;
using System.Runtime.CompilerServices;
using LightDarkToggle.Core;

namespace LightDarkToggle.UI
{
    /// <summary>
    /// What the setup window shows and does: the choices, "Try it", Install, Save or Update, and messages.
    /// Use it from one single-threaded apartment thread.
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

        // True while Install, Save or Update runs.
        private bool applying;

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
        public SetupViewModel(
            Installer installer, IHotKeyProbe probe, InstallPaths paths, WindowsTheme theme, OriginalThemeStore store,
            Version running, string sourceExe, ILog log, Func<Action, bool>? inTurn = null,
            Func<Action, bool>? inTurnAtOnce = null)
        {
            this.installer = installer;
            this.probe = probe;
            this.paths = paths;
            this.theme = theme;
            applier = new AccentApplier(theme, store);
            trial = new TrySession(theme, applier, store);
            this.sourceExe = sourceExe;
            this.log = log;
            this.inTurn = inTurn ?? (action =>
            {
                action();
                return true;
            });
            this.inTurnAtOnce = inTurnAtOnce ?? this.inTurn;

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

        /// <summary>The Windows mode now, which the window follows.</summary>
        public bool IsWindowsDark => theme.IsDark;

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
        /// Installs, saves or updates, as <see cref="PrimaryButtonId"/> says, without switching the mode.
        /// False, with a <see cref="Message"/>, if it did not. Never throws.
        /// </summary>
        public bool Primary()
        {
            SetNotice(null);
            if (!CheckKeys())
            {
                return false;
            }

            try
            {
                if (!inTurn(Apply))
                {
                    SetNotice(Text.Get("error_setup_failed"));
                    return false;
                }
            }
            catch (InstallException e)
            {
                log.Error("Could not finish setting up.", e);
                SetNotice(Text.Get(e.StringId));
                return false;
            }
            catch (Exception e)
            {
                log.Error("Could not finish setting up.", e);
                SetNotice(Text.Get("error_setup_failed"));
                return false;
            }

            ShowInstalled();
            return true;
        }

        /// <summary>Logs something unexpected that stopped one action, and says so in <see cref="Message"/>.</summary>
        public void ReportProblem(
            string what, Exception e, string stringId = "error_window_failed", string? argument = null)
        {
            log.Error(what, e);
            SetNotice(argument == null ? Text.Get(stringId) : Text.Get(stringId, argument));
        }

        /// <summary>Puts back what "Try it" changed, unless it has been installed or saved since. Never throws.</summary>
        public void Closing() => PutBack(inTurn);

        /// <summary>
        /// The same as <see cref="Closing"/>, for when Windows is signing out or shutting down. Never
        /// throws.
        /// </summary>
        public void SigningOut()
        {
            // What is being installed is kept; putting back what was tried would undo part of it.
            if (!applying)
            {
                PutBack(inTurnAtOnce);
            }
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

        // Install, Save or Update, run in turn.
        private void Apply() => theme.AsOneChange(SetUp);

        private void SetUp()
        {
            var tried = trial.IsActive;
            applying = true;
            try
            {
                // The installer puts the tried colors back just before its own theme writes, so that a tried
                // color is not taken for one chosen in Windows. No earlier: writing them keeps Explorer too
                // busy to renew the Start menu entry. The icon is made before then, so it is given the Windows
                // color, which the theme cannot tell while a color is being tried.
                var iconColor = tried ? windowsColor : (Rgb?)null;
                if (!isInstalled)
                {
                    installer.Install(sourceExe, Choices(), hotKey, trial.RestoreColors, iconColor);
                }
                else if (isUpdate)
                {
                    installer.Update(sourceExe, Choices(), hotKey, trial.RestoreColors, iconColor);
                }
                else
                {
                    installer.Save(Choices(), hotKey, trial.RestoreColors, iconColor);
                }

                // Read here, while what was just written can still be told apart from what Windows shows.
                ReadWindowsColor();
            }
            catch (Exception)
            {
                if (tried)
                {
                    theme.Announce();
                }

                applying = false;
                throw;
            }

            trial.Keep();
            applying = false;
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
        private void ReadWindowsColor()
        {
            try
            {
                windowsColor = WindowsColor();
            }
            catch (Exception e)
            {
                log.Error("Could not read the accent color.", e);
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
