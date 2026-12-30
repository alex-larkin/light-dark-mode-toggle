// Written by Claude (Claude Sonnet 5.6) on 29 Dec, 2026, for Alex Larkin.
// Copyright © 2026 SIL Global
// SPDX-License-Identifier: MIT

using System;
using System.IO;
using System.Runtime.ExceptionServices;
using System.Threading;

namespace LightDarkToggle.Tests
{
    internal static class TestSupport
    {
        /// <summary>Runs the test in a new empty folder, which is deleted afterwards.</summary>
        public static void InTemporaryFolder(Action<string> test)
        {
            var folder = Path.Combine(Path.GetTempPath(), "LightDarkToggle-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(folder);
            try
            {
                test(folder);
            }
            finally
            {
                Directory.Delete(folder, recursive: true);
            }
        }

        // WPF drawing objects and shell links want a single-threaded apartment, and xunit's threads are not one.
        // A test that hangs fails, and so says which it is; the stuck thread does not keep the process alive.
        public static void OnStaThread(Action test, TimeSpan? patience = null)
        {
            ExceptionDispatchInfo? failure = null;
            var thread = new Thread(() =>
            {
                try
                {
                    test();
                }
                catch (Exception e)
                {
                    failure = ExceptionDispatchInfo.Capture(e);
                }
            });
            thread.SetApartmentState(ApartmentState.STA);
            thread.IsBackground = true;
            thread.Start();
            var limit = patience ?? TimeSpan.FromSeconds(60);
            if (!thread.Join(limit))
            {
                throw new TimeoutException(
                    $"The test did not end within {limit.TotalSeconds} s on its STA thread.");
            }

            failure?.Throw();
        }
    }
}
