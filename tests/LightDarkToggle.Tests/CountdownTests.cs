// Written by Claude (Claude Sonnet 5.6) on 29 Dec, 2026, for Alex Larkin.
// Copyright © 2026 SIL Global
// SPDX-License-Identifier: MIT

using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Threading;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;
using LightDarkToggle.Core;
using LightDarkToggle.UI;
using Xunit;
using static LightDarkToggle.Tests.InstallSandbox;
using static LightDarkToggle.Tests.WindowHarness;

namespace LightDarkToggle.Tests
{
    /// <summary>
    /// The waits for the Start menu entry: what the installer says is left, hurrying them, and the window
    /// while they run on a thread of their own. Nothing really waits for the length of a wait.
    /// </summary>
    [Collection("Setup window")]
    public class CountdownTests
    {
        // Only so that a broken test ends.
        private static readonly TimeSpan Patience = TimeSpan.FromSeconds(10);

        [Fact]
        public void A_renewal_counts_down_from_the_longest_it_can_take() => InstallSandbox.Run(box =>
        {
            Old(box);
            var said = new List<int?>();

            Counting(box, said).Save(Chosen(Blue), NewKeys);

            // The keys are let go at once, so it drops from the release wait to the settle wait.
            Assert.Equal(new int?[] { 22, 21, 20, 2, 1, null }, said);
        });

        [Theory]
        [InlineData(4, new[] { 22, 21, 20, 19, 2, 1 })]
        [InlineData(8, new[] { 22, 21, 20, 19, 18, 2, 1 })]
        public void Keys_let_go_late_count_down_until_they_are(int polls, int[] expected) => InstallSandbox.Run(box =>
        {
            Old(box);
            var asked = 0;
            box.Probe.Answer = _ => ++asked <= polls;
            var said = new List<int?>();

            Counting(box, said).Save(Chosen(Blue), NewKeys);

            Assert.Equal(expected.Cast<int?>().Append(null), said);
        });

        [Fact]
        public void Keys_never_let_go_count_down_to_the_end() => InstallSandbox.Run(box =>
        {
            Old(box);
            box.Probe.Registered = true;
            var said = new List<int?>();

            Counting(box, said).Save(Chosen(Blue), NewKeys);

            Assert.Equal(Enumerable.Range(1, 22).Reverse().Cast<int?>().Append(null), said);
        });

        [Fact]
        public void A_first_install_counts_down_the_settle_wait() => InstallSandbox.Run(box =>
        {
            var said = new List<int?>();

            Counting(box, said).Install(box.Source, Chosen(Blue), HotKey.Default);

            Assert.Equal(new int?[] { 2, 1, null }, said);
        });

        [Fact]
        public void A_rollback_counts_down_again() => InstallSandbox.Run(box =>
        {
            Old(box);
            var said = new List<int?>();
            box.Windows.Registry.Writing = FailOnce("StartColorMenu");

            Assert.Throws<IOException>(() => Counting(box, said).Save(Chosen(Green), NewKeys));

            Assert.Equal(new int?[] { 22, 21, 20, 2, 1, null, 22, 21, 20, 2, 1, null }, said);
        });

        [Fact]
        public void Nothing_is_counted_when_the_entry_stays() => InstallSandbox.Run(box =>
        {
            Old(box);
            var said = new List<int?>();

            Counting(box, said).Save(Chosen(Green), HotKey.Default);

            Assert.Empty(said);
        });

        [Fact]
        public void Hurrying_skips_the_rest_of_the_waits() => InstallSandbox.Run(box =>
        {
            Old(box);
            box.Probe.Registered = true;
            var said = new List<int?>();
            var installer = Counting(box, said);
            var pauses = 0;
            installer.Pause = _ =>
            {
                pauses++;
                installer.Hurry();
            };

            installer.Save(Chosen(Blue), NewKeys);

            Assert.Equal(1, pauses);
            Assert.Equal(new int?[] { 22, null }, said);
            Assert.Equal(NewKeys, box.Installer().InstalledHotKey);
            Assert.Empty(box.Log.Errors);
        });

        [Fact]
        public void Hurrying_skips_the_waits_of_a_rollback_that_is_running() => InstallSandbox.Run(box =>
        {
            Old(box);
            var disk = box.Disk();
            var installer = Counting(box, new List<int?>());
            var failed = false;
            var undoing = 0;
            var fail = FailOnce("StartColorMenu");
            box.Windows.Registry.Writing = (key, name) =>
            {
                try
                {
                    fail(key, name);
                }
                catch (IOException)
                {
                    failed = true;
                    throw;
                }
            };
            installer.Pause = _ =>
            {
                if (failed)
                {
                    undoing++;
                    installer.Hurry();
                }
            };

            Assert.Throws<IOException>(() => installer.Save(Chosen(Green), NewKeys));

            Assert.Equal(1, undoing);
            Assert.Equal(disk, box.Disk());
        });

        [Fact]
        public void The_waits_come_back_once_there_is_no_hurry() => InstallSandbox.Run(box =>
        {
            Old(box);
            var said = new List<int?>();
            var installer = Counting(box, said);
            installer.Hurry();
            installer.Unhurry();

            installer.Save(Chosen(Blue), NewKeys);

            Assert.Equal(new int?[] { 22, 21, 20, 2, 1, null }, said);
        });

        [Fact]
        public void A_pause_ends_at_once_when_hurried() => InstallSandbox.Run(box =>
        {
            var installer = RealPauses(box);
            var pausing = new Thread(() => installer.Pause(TimeSpan.FromHours(1))) { IsBackground = true };
            pausing.Start();

            installer.Hurry();

            Assert.True(pausing.Join(Patience));
        });

        [Fact]
        public void The_mode_for_the_window_is_read_from_Windows_during_a_change() => InstallSandbox.Run(box =>
            box.Windows.Theme.AsOneChange(() =>
            {
                box.Windows.Theme.SetDark(false);
                box.Windows.DWord(Fakes.FakeWindows.Personalize, "AppsUseLightTheme", 0);

                Assert.True(box.Windows.Theme.IsDarkNow);
                Assert.False(box.Windows.Theme.IsDark);
            }));

        [Theory]
        [InlineData(English, "Setting up the shortcut keys. Time left: up to 2 s.")]
        [InlineData(Spanish, "Configurando las teclas del atajo. Tiempo restante: 2 s como máximo.")]
        public void The_text_shows_counts_and_goes(string culture, string first) => Run(culture, box =>
        {
            var installer = box.Installer();
            installer.ShortcutSettleWait = TimeSpan.FromSeconds(2);
            var model = Model(box, installer);
            var texts = new List<string?>();
            model.PropertyChanged += (_, e) =>
            {
                if (e.PropertyName == nameof(SetupViewModel.Countdown))
                {
                    texts.Add(model.Countdown);
                }
            };

            Assert.True(model.Primary());

            Assert.Equal(new[] { first, first.Replace("2 s", "1 s"), null }, texts);
            Assert.Null(model.Countdown);
        });

        [Fact]
        public void The_work_runs_on_a_thread_of_its_own_and_nothing_else_can_start() => Threaded((box, work) =>
        {
            var testThread = Thread.CurrentThread;
            Thread? worker = null;
            var state = ApartmentState.Unknown;
            var background = true;
            var gate = work.Gate(box, () =>
            {
                worker = Thread.CurrentThread;
                state = worker.GetApartmentState();
                background = worker.IsBackground;
            });
            var model = work.Model(box, gate.Installer);
            bool? over = null;
            var idle = 0;

            model.Primary(done => over = done);
            gate.WaitUntilReached();

            Assert.True(model.IsBusy);
            Assert.NotSame(testThread, worker);
            Assert.Equal(ApartmentState.STA, state);
            Assert.False(background);

            var keys = model.HotKey;
            Assert.False(model.Primary());
            model.TryIt();
            model.SetHotKey(NewKeys);
            model.WhenIdle(() => idle++);

            Assert.Equal(1, work.Started);
            Assert.Equal(keys, model.HotKey);
            Assert.Equal(0, idle);
            Assert.Null(over);

            gate.Open();
            work.Finish();

            Assert.True(over);
            Assert.False(model.IsBusy);
            Assert.Null(model.Countdown);
            Assert.True(model.IsInstalled);
            Assert.Equal(1, idle);
            Assert.False(box.Windows.Theme.IsDark);
        });

        [Theory]
        [InlineData(false, "error_setup_failed")]
        [InlineData(true, "error_app_is_open")]
        public void An_exception_on_the_working_thread_is_the_usual_message(bool named, string id) => Threaded((box, work) =>
        {
            var model = work.Model(box, box.Installer());
            box.Shortcuts.ReadFails = !named;
            FileStream? held = null;
            if (named)
            {
                Directory.CreateDirectory(box.Paths.ProgramFolder);
                File.WriteAllText(box.Paths.ExePath, "running");
                held = new FileStream(box.Paths.ExePath, FileMode.Open, FileAccess.Read, FileShare.None);
            }

            bool? over = null;
            using (held)
            {
                model.Primary(done => over = done);
                work.Finish();
            }

            Assert.False(over);
            Assert.False(model.IsBusy);
            Assert.Equal(Text.Get(id), model.Message);
        });

        [Fact]
        public void A_thread_that_cannot_start_is_the_usual_message() => InstallSandbox.Run(box =>
        {
            var model = new SetupViewModel(
                box.Installer(), new Fakes.FakeHotKeyProbe(), box.Paths, box.Windows.Theme, box.Windows.Store,
                Running, box.Source, box.Log, start: _ => throw new OutOfMemoryException("Fake"));

            Assert.False(model.Primary());

            Assert.False(model.IsBusy);
            Assert.Equal(Text.Get("error_setup_failed"), model.Message);
        });

        // The posted actions are not run until it has returned, as the window's thread is busy signing out.
        [Theory]
        [InlineData(false)]
        [InlineData(true)]
        public void Signing_out_hurries_the_work_and_keeps_what_it_did(bool tried) => Threaded((box, work) =>
        {
            var installer = RealPauses(box);
            var model = work.Model(box, installer);
            model.PickColor(Green);
            if (tried)
            {
                model.TryIt();
            }

            model.Primary(_ => { });
            work.WaitForPost();
            var time = Stopwatch.StartNew();

            model.SigningOut();

            Assert.True(time.Elapsed < TimeSpan.FromSeconds(4));
            Assert.True(work.Ended);
            Assert.Equal(Green, box.Windows.Theme.Accent);
            Assert.Equal(HotKey.Default, box.Installer().InstalledHotKey);
            work.Finish();
            Assert.True(model.IsInstalled);
        });

        [Theory]
        [InlineData(false)]
        [InlineData(true)]
        public void Signing_out_during_work_that_fails_puts_back_what_was_tried(bool installed) => Threaded((box, work) =>
        {
            if (installed)
            {
                Old(box);
            }

            var before = box.Windows.Registry.Dump();
            var installer = RealPauses(box);
            installer.ShortcutRenewalWait = TimeSpan.Zero;
            var atOnce = 0;
            var model = work.Model(box, installer, inTurnAtOnce: action =>
            {
                Assert.True(work.Ended, "put back before the working thread had ended");
                atOnce++;
                action();
                return true;
            });
            model.PickColor(Green);
            model.TryIt();
            model.SetHotKey(NewKeys);
            // The first write puts the tried color back; the second is the install's own.
            var writes = 0;
            box.Windows.Registry.Writing = (key, name) =>
            {
                if (name == "StartColorMenu" && ++writes == 2)
                {
                    throw new IOException("Fake failure on " + name);
                }
            };

            model.Primary(_ => { });
            work.WaitForPost();
            model.SigningOut();

            Assert.True(work.Ended);
            Assert.Equal(1, atOnce);
            Assert.Equal(before, box.Windows.Registry.Dump());
            work.Finish();
            Assert.Equal(Text.Get("error_setup_failed"), model.Message);
        });

        [Theory]
        [InlineData(false)]
        [InlineData(true)]
        public void Signing_out_does_not_wait_for_ever_and_then_leaves_the_theme_alone(bool tried) => Threaded((box, work) =>
        {
            var gate = work.Gate(box);
            var atOnce = 0;
            var model = work.Model(box, gate.Installer, inTurnAtOnce: action =>
            {
                atOnce++;
                return true;
            });
            model.SignOutWorkWait = TimeSpan.FromMilliseconds(50);
            if (tried)
            {
                model.TryIt();
            }

            model.Primary(_ => { });
            gate.WaitUntilReached();

            model.SigningOut();

            Assert.Equal(0, atOnce);
            var error = Assert.Single(box.Log.Errors);
            Assert.Equal(tried, error.Contains("put back"));
            gate.Open();
            work.Finish();
        });

        [Theory]
        [InlineData(false)]
        [InlineData(true)]
        public void A_failure_in_hearing_that_the_work_is_over_loses_nothing(bool fromModel) => Threaded((box, work) =>
        {
            var model = work.Model(box, box.Installer());
            var over = 0;
            var idle = 0;
            model.PropertyChanged += (_, e) =>
            {
                if (fromModel && e.PropertyName == nameof(SetupViewModel.IsBusy) && !model.IsBusy)
                {
                    throw new InvalidOperationException("Fake");
                }
            };
            model.Primary(_ =>
            {
                over++;
                if (!fromModel)
                {
                    throw new InvalidOperationException("Fake");
                }
            });
            model.WhenIdle(() => idle++);

            Assert.Throws<InvalidOperationException>(work.Finish);

            Assert.False(model.IsBusy);
            Assert.Equal(1, over);
            Assert.Equal(1, idle);
        });

        // Else a test that fails halfway would leave a foreground thread waiting for an hour.
        [Fact]
        public void A_test_that_gives_up_leaves_no_thread_waiting() => Threaded((box, work) =>
        {
            var model = work.Model(box, RealPauses(box));
            model.Primary(_ => { });

            work.Dispose();

            Assert.True(work.Ended);
        });

        // As after a fault, when the window cannot be closed and the message loop is ended.
        [Fact]
        public void Closing_during_work_that_fails_waits_for_it_and_puts_back() => Threaded((box, work) =>
        {
            var before = box.Windows.Registry.Dump();
            var gate = work.Gate(box);
            var model = work.Model(box, gate.Installer);
            model.PickColor(Green);
            model.TryIt();
            var writes = 0;
            box.Windows.Registry.Writing = (key, name) =>
            {
                if (name == "StartColorMenu" && ++writes == 2)
                {
                    throw new IOException("Fake failure on " + name);
                }
            };
            model.Primary(_ => { });
            gate.WaitUntilReached();
            var opener = new Timer(_ => gate.Open(), null, 100, Timeout.Infinite);

            model.Closing();

            opener.Dispose();
            Assert.Equal(before, box.Windows.Registry.Dump());
            work.Finish();
        });

        [Theory]
        [InlineData(false, 2000)]
        [InlineData(true, 2000)]
        [InlineData(false, 500)]
        [InlineData(true, 500)]
        public void While_it_works_the_window_waits_and_the_countdown_is_in_view(bool expanded, double height) =>
            Windowed((box, work) =>
            {
                var gate = work.Gate(box);
                var model = work.Model(box, gate.Installer);
                var window = Show(model, height);
                model.IsExpanded = expanded;
                var text = Part<TextBlock>(window, "Countdown");
                var announced = 0;
                window.Announce = element => announced += element == text ? 1 : 0;
                var button = Part<Button>(window, "Primary");
                Assert.False(text.IsVisible);
                button.Focus();

                Click(button);
                gate.WaitUntilReached();
                Until(() => text.IsVisible);

                Assert.Equal("Setting up the shortcut keys. Time left: up to 2 s.", text.Text);
                Assert.True(text.TranslatePoint(new Point(), window).Y + text.ActualHeight <= window.ActualHeight);
                Assert.Equal(Cursors.Wait, window.Cursor);
                Assert.True(window.ForceCursor);
                Assert.Null(Mouse.OverrideCursor);
                Assert.False(button.IsEnabled);
                foreach (var name in new[] { "TryButton", "WindowsColor", "CustomColor", "DarkBox", "LightBox", "Keys", "OpenSettings", "Uninstall" })
                {
                    Assert.False(Part<Control>(window, name).IsEnabled, name);
                }

                Assert.False(Part<UniformGrid>(window, "Swatches").IsEnabled);
                // Disabled controls look it, once each, also inside a panel that is disabled as a whole.
                var dimmed = button.Opacity;
                Assert.InRange(dimmed, 0.1, 0.6);
                var looked = new[] { "Primary", "TryButton", "WindowsColor", "CustomColor", "DarkBox", "Keys", "Uninstall" }
                    .Select(name => Part<Control>(window, name))
                    .Append(Part<UniformGrid>(window, "Swatches").Children.OfType<Control>().First())
                    .ToList();
                Assert.All(looked, control => Assert.Equal(dimmed, Strength(control), 3));
                Assert.Equal(1, Strength(text));
                Click(button);
                Assert.Equal(1, work.Started);

                gate.Open();
                Until(() => !model.IsBusy);
                Pump();

                Assert.False(text.IsVisible);
                Assert.Equal(1, announced);
                Assert.True(button.IsEnabled);
                Assert.True(Part<Button>(window, "TryButton").IsEnabled);
                Assert.All(looked, control => Assert.Equal(1, Strength(control)));
                Assert.True(button.IsKeyboardFocused, "the focus did not come back");
                Assert.Null(window.Cursor);
                Assert.False(window.ForceCursor);
                window.Close();
            });

        [Theory]
        [InlineData(false)]
        [InlineData(true)]
        public void Closing_the_window_during_the_work_waits_for_it(bool fails) => Windowed((box, work) =>
        {
            var gate = work.Gate(box);
            var model = work.Model(box, gate.Installer);
            var window = Show(model);
            var closed = false;
            window.Closed += (_, __) => closed = true;
            if (fails)
            {
                model.PickColor(Green);
                box.Windows.Registry.Writing = FailOnce("StartColorMenu");
            }

            Click(Part<Button>(window, "Primary"));
            gate.WaitUntilReached();
            window.Close();
            Pump();

            Assert.False(closed);
            Assert.True(window.IsVisible);

            gate.Open();
            Until(() => !model.IsBusy);
            Pump();

            Assert.Equal(!fails, closed);
            if (fails)
            {
                Assert.Equal(Text.Get("error_setup_failed"), Part<TextBlock>(window, "MessageText").Text);
                window.Close();
                Assert.True(closed);
            }
        });

        private static HotKey NewKeys =>
            HotKey.TryCreate(true, true, false, 'J', out var keys) ? keys : throw new InvalidOperationException();

        private static void Old(InstallSandbox box) =>
            box.Installer().Install(box.Source, Chosen(Blue), HotKey.Default);

        // The waits as they are on a real PC, with what is left of them recorded as the window would show it.
        private static Installer Counting(InstallSandbox box, List<int?> said)
        {
            var installer = box.Installer();
            installer.ShortcutRenewalWait = TimeSpan.FromSeconds(3);
            installer.ShortcutSettleWait = TimeSpan.FromSeconds(2);
            installer.Countdown = left =>
            {
                var seconds = left is TimeSpan time ? (int)Math.Ceiling(time.TotalSeconds) : (int?)null;
                if (said.Count == 0 || said[said.Count - 1] != seconds)
                {
                    said.Add(seconds);
                }
            };
            return installer;
        }

        // Waits for an hour unless hurried.
        private static Installer RealPauses(InstallSandbox box) => new Installer(
            box.Paths, box.Windows.Registry, box.Shortcuts, box.Probe, box.Windows.Theme, Running, box.Log)
        {
            ShortcutRenewalWait = TimeSpan.FromHours(1),
            ShortcutSettleWait = TimeSpan.FromHours(1),
        };

        private static Action<string, string> FailOnce(string failingName)
        {
            var failed = false;
            return (key, name) =>
            {
                if (name == failingName && !failed)
                {
                    failed = true;
                    throw new IOException("Fake failure on " + name);
                }
            };
        }

        private static SetupViewModel Model(InstallSandbox box, Installer installer) => new SetupViewModel(
            installer, new Fakes.FakeHotKeyProbe(), box.Paths, box.Windows.Theme, box.Windows.Store, Running,
            box.Source, box.Log);

        private static void Click(Button button)
        {
            button.RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent));
            Pump();
        }

        // How strongly an element is drawn: its own opacity and that of everything around it.
        private static double Strength(DependencyObject? element)
        {
            var strength = 1.0;
            for (; element is UIElement part; element = VisualTreeHelper.GetParent(part))
            {
                strength *= part.Opacity;
            }

            return strength;
        }

        private static void Until(Func<bool> condition)
        {
            var time = Stopwatch.StartNew();
            while (!condition())
            {
                Assert.True(time.Elapsed < Patience, "it did not happen");
                Pump();
                Thread.Sleep(5);
            }
        }

        // With the posted actions run by the test, so that it decides when the window's thread gets to them.
        private static void Threaded(Action<InstallSandbox, Work> test) => InstallSandbox.Run(box =>
        {
            using var work = new Work();
            var posted = new ConcurrentQueue<Action>();
            work.Post = posted.Enqueue;
            work.WaitForPost = () => Assert.True(SpinWait.SpinUntil(() => !posted.IsEmpty, Patience));
            work.RunPosted = () =>
            {
                while (posted.TryDequeue(out var action))
                {
                    action();
                }
            };
            test(box, work);
        });

        // With the posted actions run by the window's dispatcher, as in the app.
        private static void Windowed(Action<InstallSandbox, Work> test) => Run(English, box =>
        {
            using var work = new Work();
            var dispatcher = Dispatcher.CurrentDispatcher;
            work.Post = action => dispatcher.BeginInvoke(action);
            test(box, work);
        });

        /// <summary>The working threads of one test, which ends only once they have.</summary>
        private sealed class Work : IDisposable
        {
            private readonly List<Thread> threads = new List<Thread>();
            private readonly List<WorkGate> gates = new List<WorkGate>();
            private readonly List<Installer> installers = new List<Installer>();

            public Action<Action> Post { get; set; } = _ => { };

            public Action WaitForPost { get; set; } = () => { };

            public Action RunPosted { get; set; } = () => { };

            public int Started => threads.Count;

            // The thread itself may still be on its way out after its work is done.
            public bool Ended => threads.All(thread => thread.Join(TimeSpan.FromSeconds(1)));

            public SetupViewModel Model(
                InstallSandbox box, Installer installer, Func<Action, bool>? inTurnAtOnce = null)
            {
                installers.Add(installer);
                return new SetupViewModel(
                    installer, new Fakes.FakeHotKeyProbe(), box.Paths, box.Windows.Theme, box.Windows.Store, Running,
                    box.Source, box.Log, inTurnAtOnce: inTurnAtOnce, start: action =>
                    {
                        threads.Add(SetupViewModel.OnOwnThread(action));
                    }, post: action => Post(action));
            }

            public WorkGate Gate(InstallSandbox box, Action? inside = null)
            {
                var gate = new WorkGate(box, inside);
                gates.Add(gate);
                return gate;
            }

            /// <summary>Waits for the work, then does what it left for the window's thread.</summary>
            public void Finish()
            {
                Assert.True(threads.All(thread => thread.Join(Patience)), "the work did not end");
                RunPosted();
            }

            public void Dispose()
            {
                gates.ForEach(gate => gate.Open());
                // A test that failed halfway may have left a wait of an hour.
                installers.ForEach(installer => installer.Hurry());
                threads.ForEach(thread => thread.Join(Patience));
            }
        }

        /// <summary>An installer whose waits for the entry stop until the test lets them go on.</summary>
        private sealed class WorkGate
        {
            private readonly ManualResetEventSlim reached = new ManualResetEventSlim();
            private readonly ManualResetEventSlim open = new ManualResetEventSlim();

            public WorkGate(InstallSandbox box, Action? inside)
            {
                Installer = box.Installer();
                Installer.ShortcutSettleWait = TimeSpan.FromSeconds(2);
                Installer.Pause = _ =>
                {
                    inside?.Invoke();
                    reached.Set();
                    open.Wait(Patience);
                };
            }

            public Installer Installer { get; }

            public void WaitUntilReached() => Assert.True(reached.Wait(Patience), "the work did not get to its wait");

            public void Open() => open.Set();
        }
    }
}
