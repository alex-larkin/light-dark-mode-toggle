// Written by Claude (Claude Sonnet 5.6) on 29 Dec, 2026, for Alex Larkin.
// Copyright © 2026 SIL Global
// SPDX-License-Identifier: MIT

using System;
using System.Threading;

namespace LightDarkToggle.Core
{
    /// <summary>
    /// Runs work on the theme or the installation one at a time, in all copies of the exe, and announces
    /// what it changed once others may go ahead, so that none of them waits for the announcement.
    /// </summary>
    public sealed class Turn
    {
        private readonly string name;
        private readonly Announcer announcer;
        private readonly ILog log;

        /// <param name="name">The name of the mutex that all copies share.</param>
        public Turn(string name, Announcer announcer, ILog log)
        {
            this.name = name;
            this.announcer = announcer;
            this.log = log;
        }

        /// <summary>False, without running the action, if another still was running after the wait.</summary>
        public bool Run(Action action, TimeSpan wait)
        {
            using var mutex = new Mutex(false, name);
            try
            {
                if (!mutex.WaitOne(wait))
                {
                    log.Error("Light Dark Mode Toggle was still busy, so this did nothing.");
                    return false;
                }
            }
            catch (AbandonedMutexException)
            {
                // The earlier process died; the mutex is now ours.
            }

            try
            {
                action();
                return true;
            }
            finally
            {
                mutex.ReleaseMutex();

                // Also after a failure, for what was changed before it.
                announcer.Send();
            }
        }
    }
}
