// Written by Claude (Claude Sonnet 5.6) on 29 Dec, 2026, for Alex Larkin.
// Copyright © 2026 SIL Global
// SPDX-License-Identifier: MIT

using System;
using System.IO;
using LightDarkToggle.Core;
using LightDarkToggle.Tests.Fakes;
using Xunit;

namespace LightDarkToggle.Tests
{
    public class AnnouncerTests
    {
        private readonly SlowBroadcaster windows = new SlowBroadcaster();
        private readonly FakeLog log = new FakeLog();

        [Fact]
        public void A_change_is_announced_only_once_it_is_sent()
        {
            var announcer = new Announcer(windows, log);
            windows.Allow();

            announcer.ThemeChanged();
            Assert.Equal(0, windows.Started);

            announcer.Send();
            windows.WaitForStart();
            windows.Finish();
            Assert.Equal(1, windows.Ended);
        }

        [Fact]
        public void Sending_with_nothing_changed_does_nothing()
        {
            var announcer = new Announcer(windows, log);
            windows.Allow();

            announcer.Send();

            windows.Finish();
            Assert.Equal(0, windows.Started);
        }

        [Fact]
        public void Sending_does_not_wait_and_the_process_does()
        {
            var announcer = new Announcer(windows, log);
            announcer.ThemeChanged();

            announcer.Send();

            Assert.Equal(0, windows.Ended);
            windows.WaitForStart();
            // Not a background thread, so ending Main does not cut the announcement short.
            Assert.False(windows.Threads[0].IsBackground);
            windows.Finish();
        }

        [Fact]
        public void Changes_during_an_announcement_give_exactly_one_more()
        {
            var announcer = new Announcer(windows, log);
            announcer.ThemeChanged();
            announcer.Send();
            windows.WaitForStart();

            for (var i = 0; i < 3; i++)
            {
                announcer.ThemeChanged();
                announcer.Send();
            }

            Assert.Equal(1, windows.Started);
            windows.Finish();
            Assert.Equal(2, windows.Ended);

            // And a later change is announced as the first was.
            announcer.ThemeChanged();
            announcer.Send();
            windows.WaitForStart();
            windows.WaitForStart();
            windows.Finish();
            Assert.Equal(3, windows.Ended);
        }

        [Fact]
        public void A_failed_announcement_is_logged_and_the_next_one_is_made()
        {
            var announcer = new Announcer(windows, log);
            windows.Allow();
            windows.Starting = () => throw new IOException("Fake failure");
            announcer.ThemeChanged();
            announcer.Send();
            windows.WaitForStart();
            windows.Finish();
            Assert.Contains("Fake failure", Assert.Single(log.Errors));

            windows.Starting = null;
            announcer.ThemeChanged();
            announcer.Send();
            windows.WaitForStart();
            windows.Finish();
            Assert.Equal(2, windows.Started);
        }
    }
}
