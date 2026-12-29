// Written by Claude (Claude Sonnet 5.6) on 29 Dec, 2026, for Alex Larkin.
// Copyright © 2026 SIL Global
// SPDX-License-Identifier: MIT

using System;
using System.IO;
using System.Linq;

namespace LightDarkToggle.Core
{
    /// <summary>Replaces a file in one step, so that a failure never leaves half a file.</summary>
    internal static class FileSwap
    {
        /// <summary>Writes a temporary file beside the target, named by adding ".tmp", and swaps it in.</summary>
        public static void Replace(string path, Action<Stream> write)
        {
            var temporary = path + ".tmp";
            try
            {
                using (var stream = new FileStream(temporary, FileMode.Create, FileAccess.Write, FileShare.None))
                {
                    write(stream);
                }

                if (File.Exists(path))
                {
                    File.Replace(temporary, path, null);
                }
                else
                {
                    File.Move(temporary, path);
                }
            }
            finally
            {
                File.Delete(temporary);
            }
        }

        public static bool Holds(string path, byte[] content) =>
            File.Exists(path) && File.ReadAllBytes(path).SequenceEqual(content);
    }
}
