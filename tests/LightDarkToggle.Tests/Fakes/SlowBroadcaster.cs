// Written by Claude (Claude Sonnet 5.6) on 29 Dec, 2026, for Alex Larkin.
// Copyright © 2026 SIL Global
// SPDX-License-Identifier: MIT

using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using LightDarkToggle.Core;
using Xunit;

namespace LightDarkToggle.Tests.Fakes
{
    /// <summary>
    /// Announcing that takes until the test allows it, as with windows that are slow to answer. No call
    /// waits for ever, so a test of code that wrongly waits for it fails rather than hangs.
    /// </summary>
    public sealed class SlowBroadcaster : IBroadcaster
    {
        private static readonly TimeSpan Limit = TimeSpan.FromSeconds(10);

        private readonly List<Thread> threads = new List<Thread>();
        private readonly ManualResetEventSlim allowed = new ManualResetEventSlim();
        private readonly SemaphoreSlim started = new SemaphoreSlim(0);
        private int ended;

        /// <summary>Runs as each announcement starts, on its thread.</summary>
        public Action? Starting { get; set; }

        public int Started => Threads.Length;

        public int Ended => Volatile.Read(ref ended);

        /// <summary>The thread of each announcement, in order.</summary>
        public Thread[] Threads
        {
            get
            {
                lock (threads)
                {
                    return threads.ToArray();
                }
            }
        }

        public void ThemeChanged()
        {
            lock (threads)
            {
                threads.Add(Thread.CurrentThread);
            }

            try
            {
                Starting?.Invoke();
            }
            finally
            {
                // After Starting, so that a test that waited for this can rely on what that saw.
                started.Release();
            }

            allowed.Wait(Limit);
            Interlocked.Increment(ref ended);
        }

        public void WaitForStart() => Assert.True(started.Wait(Limit), "Nothing was announced.");

        public void Allow() => allowed.Set();

        /// <summary>Lets every announcement end, and waits for the threads that make them.</summary>
        public void Finish()
        {
            Allow();
            foreach (var thread in Threads.Where(t => t != Thread.CurrentThread))
            {
                Assert.True(thread.Join(Limit), "An announcement did not end.");
            }
        }
    }
}
