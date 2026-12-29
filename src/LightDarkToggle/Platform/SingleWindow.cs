// Written by Claude (Claude Sonnet 5.6) on 29 Dec, 2026, for Alex Larkin.
// Copyright © 2026 SIL Global
// SPDX-License-Identifier: MIT

using System;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Threading;

namespace LightDarkToggle.Platform
{
    /// <summary>
    /// One window at a time, for all copies of the exe: a mutex says whether there is one, and a mark on
    /// the window says which it is.
    /// </summary>
    public static class SingleWindow
    {
        private const int Restore = 9; // SW_RESTORE

        private static readonly TimeSpan Pause = TimeSpan.FromMilliseconds(100);

        /// <summary>
        /// Null if someone else holds the name. Otherwise dispose it, on the same thread, to let go.
        /// </summary>
        public static IDisposable? TryClaim(string name)
        {
            var mutex = new Mutex(false, name);
            try
            {
                if (!mutex.WaitOne(TimeSpan.Zero))
                {
                    mutex.Dispose();
                    return null;
                }
            }
            catch (AbandonedMutexException)
            {
                // The earlier process died; the mutex is now ours.
            }

            return new Claim(mutex);
        }

        public static void Mark(IntPtr window, string marker) => SetProp(window, marker, (IntPtr)1);

        /// <summary>Call before the window is destroyed.</summary>
        public static void Unmark(IntPtr window, string marker) => RemoveProp(window, marker);

        /// <summary>The marked window; zero if there is none.</summary>
        public static IntPtr Find(string marker)
        {
            var found = IntPtr.Zero;
            EnumWindows(
                (window, _) =>
                {
                    if (GetProp(window, marker) == IntPtr.Zero)
                    {
                        return true;
                    }

                    found = window;
                    return false;
                },
                IntPtr.Zero);
            return found;
        }

        /// <summary>
        /// Brings the marked window, or the dialog it is showing, to the front. Windows allows this to a
        /// program the user has just started. Waits for a window that is still opening.
        /// </summary>
        public static bool BringForward(string marker, TimeSpan wait)
        {
            var clock = Stopwatch.StartNew();
            IntPtr window;
            while ((window = Find(marker)) == IntPtr.Zero)
            {
                if (clock.Elapsed >= wait)
                {
                    return false;
                }

                Thread.Sleep(Pause);
            }

            if (IsIconic(window))
            {
                ShowWindow(window, Restore);
            }

            return SetForegroundWindow(GetLastActivePopup(window));
        }

        private delegate bool WindowFound(IntPtr window, IntPtr parameter);

        [DllImport("user32.dll")]
        private static extern bool EnumWindows(WindowFound found, IntPtr parameter);

        [DllImport("user32.dll", EntryPoint = "SetPropW", CharSet = CharSet.Unicode)]
        private static extern bool SetProp(IntPtr window, string name, IntPtr data);

        [DllImport("user32.dll", EntryPoint = "GetPropW", CharSet = CharSet.Unicode)]
        private static extern IntPtr GetProp(IntPtr window, string name);

        [DllImport("user32.dll", EntryPoint = "RemovePropW", CharSet = CharSet.Unicode)]
        private static extern IntPtr RemoveProp(IntPtr window, string name);

        [DllImport("user32.dll")]
        private static extern bool IsIconic(IntPtr window);

        [DllImport("user32.dll")]
        private static extern bool ShowWindow(IntPtr window, int command);

        [DllImport("user32.dll")]
        private static extern bool SetForegroundWindow(IntPtr window);

        [DllImport("user32.dll")]
        private static extern IntPtr GetLastActivePopup(IntPtr window);

        private sealed class Claim : IDisposable
        {
            private readonly Mutex mutex;

            public Claim(Mutex mutex) => this.mutex = mutex;

            public void Dispose()
            {
                mutex.ReleaseMutex();
                mutex.Dispose();
            }
        }
    }
}
