// Written by Claude (Claude Sonnet 5.6) on 29 Dec, 2026, for Alex Larkin.
// Copyright © 2026 SIL Global
// SPDX-License-Identifier: MIT

using System;
using LightDarkToggle.Core;

namespace LightDarkToggle.UI
{
    /// <summary>
    /// What happens after something unexpected in the window: it is said once, and the window is closed,
    /// so that a repeating fault cannot pile up message boxes.
    /// </summary>
    public sealed class WindowFault
    {
        private readonly ILog log;
        private readonly Action<Action> later;
        private readonly Action tell;
        private readonly Action close;
        private readonly Action finish;
        private readonly Action shutdown;
        private bool told;

        /// <param name="later">Runs an action once the current work has returned.</param>
        /// <param name="tell">Shows the message.</param>
        /// <param name="close">Closes the window.</param>
        /// <param name="finish">What closing does, for when the window cannot be closed.</param>
        /// <param name="shutdown">Ends the window's message loop.</param>
        public WindowFault(ILog log, Action<Action> later, Action tell, Action close, Action finish, Action shutdown)
        {
            this.log = log;
            this.later = later;
            this.tell = tell;
            this.close = close;
            this.finish = finish;
            this.shutdown = shutdown;
        }

        public bool Happened { get; private set; }

        public void Handle(Exception e)
        {
            log.Error("Unexpected problem in the window.", e);
            if (Happened)
            {
                return;
            }

            Happened = true;
            // Not now: the fault may have come from inside work that holds the toggle mutex.
            later(TellAndClose);
        }

        /// <summary>Says it now, if the window ended before it could be said.</summary>
        public void TellIfOwed()
        {
            if (Happened && !told)
            {
                told = true;
                tell();
            }
        }

        private void TellAndClose()
        {
            if (told)
            {
                return;
            }

            TellIfOwed();
            try
            {
                close();
            }
            catch (Exception closing)
            {
                log.Error("Could not close the window.", closing);
                finish();
                shutdown();
            }
        }
    }
}
