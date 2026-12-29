// Written by Claude (Claude Sonnet 5.6) on 29 Dec, 2026, for Alex Larkin.
// Copyright © 2026 SIL Global
// SPDX-License-Identifier: MIT

using System;
using System.IO;
using System.Threading;
using LightDarkToggle.Core;
using LightDarkToggle.Tests.Fakes;
using LightDarkToggle.UI;
using Xunit;
using static LightDarkToggle.Tests.InstallSandbox;

namespace LightDarkToggle.Tests
{
    public class TurnTests
    {
        private static readonly TimeSpan Wait = TimeSpan.FromSeconds(5);

        // Its own name, so that no other test, and no installed app, is in the way.
        private readonly string name = @"Local\LightDarkToggle.Tests." + Guid.NewGuid().ToString("N");
        private readonly SlowBroadcaster windows = new SlowBroadcaster();

        [Theory]
        [InlineData("toggle")]
        [InlineData("try")]
        [InlineData("close")]
        [InlineData("install")]
        [InlineData("failed save after a try")]
        [InlineData("quiet install")]
        [InlineData("uninstall")]
        public void Nothing_is_announced_while_the_turn_is_held(string operation) => Run(box =>
        {
            var announcer = new Announcer(windows, box.Log);
            var theme = new WindowsTheme(box.Windows.Registry, announcer);
            var turn = new Turn(name, announcer, box.Log);
            var installer = box.Installer(theme: theme);
            var applier = new AccentApplier(theme, box.Windows.Store);
            var trial = new TrySession(theme, applier, box.Windows.Store);
            var settings = Chosen(InstallSandbox.Blue);
            void Turned(Action action) => Assert.True(turn.Run(
                () =>
                {
                    var before = windows.Started;
                    action();
                    Assert.Equal(before, windows.Started);
                },
                Wait));

            var busy = 0;
            windows.Starting = () =>
            {
                if (!IsFree())
                {
                    Interlocked.Increment(ref busy);
                }
            };
            windows.Allow();

            switch (operation)
            {
                case "toggle":
                    Turned(() => ToggleCommand.Run(theme, applier, box.Paths.SettingsPath, box.Log));
                    break;
                case "try":
                    Turned(() => trial.Toggle(settings));
                    break;
                case "close":
                    Turned(() => trial.Toggle(settings));
                    windows.WaitForStart();
                    Turned(trial.Cancel);
                    break;
                case "install":
                    Turned(() => installer.Install(box.Source, settings, HotKey.Default));
                    break;
                case "failed save after a try":
                    var model = new SetupViewModel(
                        installer, new FakeHotKeyProbe(), box.Paths, theme, box.Windows.Store, Running, box.Source,
                        box.Log, TurnedIn);
                    model.PickColor(InstallSandbox.Blue);
                    model.TryIt();
                    windows.WaitForStart();
                    box.Shortcuts.ReadFails = true;
                    Assert.False(model.Primary());
                    break;
                case "quiet install":
                    Turned(() => Assert.True(QuietInstall.Run(
                        installer, new FakeHotKeyProbe(), box.Paths, theme, Running, box.Source, box.Log)));
                    break;
                default:
                    // Installed over a theme that announces to nobody.
                    box.Installer().Install(box.Source, settings, HotKey.Default);
                    Turned(() => installer.Uninstall());
                    break;
            }

            windows.WaitForStart();
            windows.Finish();
            Assert.Equal(0, busy);

            bool TurnedIn(Action action)
            {
                Turned(action);
                return true;
            }
        });

        [Fact]
        public void A_change_that_failed_halfway_is_still_announced() => Run(box =>
        {
            var announcer = new Announcer(windows, box.Log);
            var theme = new WindowsTheme(box.Windows.Registry, announcer);
            windows.Allow();

            Assert.Throws<IOException>(() => new Turn(name, announcer, box.Log).Run(
                () =>
                {
                    theme.SetDark(true);
                    theme.Announce();
                    throw new IOException("Fake failure");
                },
                Wait));

            windows.WaitForStart();
            windows.Finish();
        });

        [Fact]
        public void A_busy_turn_does_nothing_and_says_so() => Run(box =>
        {
            using var held = new ManualResetEventSlim();
            using var done = new ManualResetEventSlim();
            var other = new Thread(() =>
            {
                using var mutex = new Mutex(false, name);
                mutex.WaitOne();
                held.Set();
                done.Wait(Wait);
                mutex.ReleaseMutex();
            });
            other.Start();
            Assert.True(held.Wait(Wait));

            var ran = false;
            Assert.False(new Turn(name, new Announcer(windows, box.Log), box.Log).Run(() => ran = true, TimeSpan.Zero));

            done.Set();
            Assert.True(other.Join(Wait));
            Assert.False(ran);
            Assert.Single(box.Log.Errors);
        });

        [Fact]
        public void TryIt_returns_while_the_announcement_is_still_under_way() => Run(box =>
        {
            var announcer = new Announcer(windows, box.Log);
            var theme = new WindowsTheme(box.Windows.Registry, announcer);
            var turn = new Turn(name, announcer, box.Log);
            var model = new SetupViewModel(
                box.Installer(theme: theme), new FakeHotKeyProbe(), box.Paths, theme, box.Windows.Store, Running,
                box.Source, box.Log, action => turn.Run(action, Wait));

            model.TryIt();

            Assert.Equal(0, windows.Ended);
            windows.WaitForStart();
            Assert.True(IsFree());
            windows.Finish();
        });

        // Asked from another thread: a mutex lets the thread that holds it take it again.
        private bool IsFree()
        {
            var free = false;
            var asking = new Thread(() =>
            {
                using var mutex = new Mutex(false, name);
                if (mutex.WaitOne(TimeSpan.Zero))
                {
                    free = true;
                    mutex.ReleaseMutex();
                }
            });
            asking.Start();
            asking.Join();
            return free;
        }
    }
}
