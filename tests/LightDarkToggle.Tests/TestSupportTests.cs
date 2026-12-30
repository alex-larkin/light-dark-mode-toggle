// Written by Claude (Claude Sonnet 5.6) on 29 Dec, 2026, for Alex Larkin.
// Copyright © 2026 SIL Global
// SPDX-License-Identifier: MIT

using System;
using System.Threading;
using Xunit;

namespace LightDarkToggle.Tests
{
    public class TestSupportTests
    {
        // So that a hang names its test, and does not keep the test process alive.
        [Fact]
        public void A_test_that_hangs_on_its_STA_thread_fails()
        {
            // Not disposed, as the thread is left waiting on it. The timer only ends a broken run.
            var release = new ManualResetEventSlim();
            using var timer = new Timer(_ => release.Set(), null, TimeSpan.FromSeconds(5), Timeout.InfiniteTimeSpan);
            Thread? stuck = null;

            var failure = Assert.Throws<TimeoutException>(() => TestSupport.OnStaThread(
                () =>
                {
                    stuck = Thread.CurrentThread;
                    release.Wait();
                },
                TimeSpan.FromMilliseconds(200)));

            Assert.Contains("did not end", failure.Message);
            Assert.True(stuck!.IsBackground);
            release.Set();
        }
    }
}
