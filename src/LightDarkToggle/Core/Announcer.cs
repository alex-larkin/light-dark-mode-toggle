// Written by Claude (Claude Sonnet 5.6) on 29 Dec, 2026, for Alex Larkin.
// Copyright © 2026 SIL Global
// SPDX-License-Identifier: MIT

using System;
using System.Threading;

namespace LightDarkToggle.Core
{
    /// <summary>
    /// Holds back announcements until <see cref="Send"/>, then makes them on a thread of its own, because
    /// each slow window of any program can take a second to answer. That thread keeps the process alive
    /// until it is done.
    /// </summary>
    public sealed class Announcer : IBroadcaster
    {
        private readonly IBroadcaster broadcaster;
        private readonly ILog log;
        private readonly object gate = new object();

        // Changed, but not yet sent.
        private bool changed;

        // Sent, but no announcement has started since.
        private bool waiting;

        // True while the thread runs.
        private bool sending;

        public Announcer(IBroadcaster broadcaster, ILog log)
        {
            this.broadcaster = broadcaster;
            this.log = log;
        }

        /// <summary>Only notes that there is something to announce.</summary>
        public void ThemeChanged()
        {
            lock (gate)
            {
                changed = true;
            }
        }

        /// <summary>
        /// Announces what has changed, without waiting. One announcement runs at a time, and however many
        /// changes are sent during it, one more follows. Never throws.
        /// </summary>
        public void Send()
        {
            lock (gate)
            {
                if (!changed)
                {
                    return;
                }

                changed = false;
                waiting = true;
                if (sending)
                {
                    return;
                }

                try
                {
                    new Thread(Run).Start();
                    sending = true;
                }
                catch (Exception e)
                {
                    log.Error("Could not announce the theme change.", e);
                }
            }
        }

        private void Run()
        {
            while (true)
            {
                lock (gate)
                {
                    if (!waiting)
                    {
                        sending = false;
                        return;
                    }

                    waiting = false;
                }

                try
                {
                    broadcaster.ThemeChanged();
                }
                catch (Exception e)
                {
                    log.Error("Could not announce the theme change.", e);
                }
            }
        }
    }
}
