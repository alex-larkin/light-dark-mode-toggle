// Written by Claude (Claude Sonnet 5.6) on 28 Dec, 2026, for Alex Larkin.
// Copyright © 2026 SIL Global
// SPDX-License-Identifier: MIT

using System;
using System.IO;
using LightDarkToggle.Core;

namespace LightDarkToggle.Platform
{
    /// <summary>A small log file that starts over when it grows past its cap.</summary>
    internal sealed class FileLog : ILog
    {
        private const long MaximumBytes = 256 * 1024;

        private readonly string path;

        public FileLog(string path) => this.path = path;

        public static FileLog ForCurrentUser() => new FileLog(Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "LightDarkToggle", "log.txt"));

        public void Error(string message, Exception? e = null)
        {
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
