// Written by Claude (Claude Sonnet 5.6) on 29 Dec, 2026, for Alex Larkin.
// Copyright © 2026 SIL Global
// SPDX-License-Identifier: MIT

using System;
using System.Collections.Generic;
using LightDarkToggle.Tests.Fakes;
using LightDarkToggle.UI;
using Xunit;

namespace LightDarkToggle.Tests
{
    public class WindowFaultTests
    {
        private readonly List<string> done = new List<string>();
        private readonly List<Action> queued = new List<Action>();
        private readonly FakeLog log = new FakeLog();
        private bool closeFails;

        [Fact]
        public void Nothing_is_shown_until_the_current_work_has_returned()
        {
            var fault = Fault();

            fault.Handle(new InvalidOperationException("first"));
            fault.Handle(new InvalidOperationException("second"));

            Assert.Empty(done);
            Assert.True(fault.Happened);
            RunQueued();
            fault.TellIfOwed();
            Assert.Equal(new[] { "tell", "close" }, done);
            Assert.Equal(2, log.Errors.Count);
        }

        [Fact]
        public void A_window_that_cannot_close_is_still_finished_before_shutting_down()
        {
            closeFails = true;
            var fault = Fault();

            fault.Handle(new InvalidOperationException());
            RunQueued();

            Assert.Equal(new[] { "tell", "close", "finish", "shutdown" }, done);
        }

        [Fact]
        public void It_is_said_even_if_the_window_ends_first()
        {
            var fault = Fault();
            fault.Handle(new InvalidOperationException());

            fault.TellIfOwed();
            RunQueued();

            Assert.Equal(new[] { "tell" }, done);
        }

        [Fact]
        public void Nothing_is_said_without_a_fault()
        {
            Fault().TellIfOwed();

            Assert.Empty(done);
        }

        private WindowFault Fault() => new WindowFault(
            log, queued.Add, () => done.Add("tell"),
            () =>
            {
                done.Add("close");
                if (closeFails)
                {
                    throw new InvalidOperationException("Fake close failure");
                }
            },
            () => done.Add("finish"), () => done.Add("shutdown"));

        private void RunQueued()
        {
            foreach (var action in queued.ToArray())
            {
                action();
            }
        }
    }
}
