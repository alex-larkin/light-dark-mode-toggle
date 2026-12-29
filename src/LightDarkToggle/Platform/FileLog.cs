// Written by Claude (Claude Sonnet 5.6) on 28 Dec, 2026, for Alex Larkin.
// Copyright © 2026 SIL Global
// SPDX-License-Identifier: MIT

using System;
using System.IO;
using LightDarkToggle.Core;

namespace LightDarkToggle.Platform
{
    /// <summary>A small log file that starts over when it grows past its cap.</summary>
    public sealed class FileLog : ILog
    {
        private const long MaximumBytes = 256 * 1024;

        private readonly string? path;

        private FileLog(string? path) => this.path = path;

        public static FileLog ForCurrentUser() => At(InstallPaths.LogPathForCurrentUser);

        /// <summary>Never throws: if the location cannot be found, the log records nothing.</summary>
        public static FileLog At(Func<string> location)
        {
            try
            {
                return new FileLog(location());
            }
            catch (Exception)
            {
                // There is nowhere to report this, and it must not stop the command.
                return new FileLog(null);
            }
        }

        public void Error(string message, Exception? e = null)
        {
            if (path == null)
            {
                return;
            }

            try
            {
                Directory.CreateDirectory(Path.GetDirectoryName(path));
                var file = new FileInfo(path);
                if (file.Exists && file.Length > MaximumBytes)
                {
                    file.Delete();
                }

                File.AppendAllText(path, $"{DateTime.Now:yyyy-MM-dd HH:mm:ss} {message} {e}{Environment.NewLine}");
            }
            catch (Exception)
            {
                // Logging must never stop a toggle, and there is nowhere else to report this.
            }
        }
    }
}
