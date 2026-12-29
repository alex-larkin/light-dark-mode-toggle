// Written by Claude (Claude Sonnet 5.6) on 29 Dec, 2026, for Alex Larkin.
// Copyright © 2026 SIL Global
// SPDX-License-Identifier: MIT

using System;
using System.Threading;
using System.Windows;
using System.Windows.Interop;
using LightDarkToggle.Platform;
using Xunit;

namespace LightDarkToggle.Tests
{
    public class SingleWindowTests
    {
        private static string Unique() => "LightDarkToggle.Test." + Guid.NewGuid().ToString("N");

        [Fact]
        public void Only_one_can_claim_the_window_until_it_lets_go()
        {
            var name = @"Local\" + Unique();

            using (var first = SingleWindow.TryClaim(name))
            {
                Assert.NotNull(first);
                Assert.False(ClaimedElsewhere(name));
            }

            Assert.True(ClaimedElsewhere(name));
        }

        [Fact]
        public void A_marked_window_can_be_found() => TestSupport.OnStaThread(() =>
        {
            var marker = Unique();
            Assert.Equal(IntPtr.Zero, SingleWindow.Find(marker));

            // Never shown.
            var window = new Window();
            var handle = new WindowInteropHelper(window).EnsureHandle();
            SingleWindow.Mark(handle, marker);

            Assert.Equal(handle, SingleWindow.Find(marker));
            SingleWindow.Unmark(handle, marker);
            Assert.Equal(IntPtr.Zero, SingleWindow.Find(marker));
            window.Close();
        });

        [Fact]
        public void Bringing_forward_a_window_that_is_not_there_gives_up() =>
            Assert.False(SingleWindow.BringForward(Unique(), TimeSpan.FromMilliseconds(50)));

        // From another thread, because a thread may claim its own mutex again.
        private static bool ClaimedElsewhere(string name)
        {
            var claimed = false;
            var thread = new Thread(() =>
            {
                using var claim = SingleWindow.TryClaim(name);
                claimed = claim != null;
            });
            thread.Start();
            thread.Join();
            return claimed;
        }
    }
}
