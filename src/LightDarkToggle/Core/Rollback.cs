// Written by Claude (Claude Sonnet 5.6) on 29 Dec, 2026, for Alex Larkin.
// Copyright © 2026 SIL Global
// SPDX-License-Identifier: MIT

using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace LightDarkToggle.Core
{
    /// <summary>
    /// Remembers how things were before each change, so that a failed install or save can put them back.
    /// Ask it to keep something before changing it.
    /// </summary>
    internal sealed class Rollback
    {
        private readonly Stack<Action> steps = new Stack<Action>();
        private readonly ILog log;

        public Rollback(ILog log) => this.log = log;

        /// <summary>Undoing removes the folder if it is new and empty. Never a folder above it.</summary>
        public void CreateFolder(string path)
        {
            if (!Directory.Exists(path))
            {
                steps.Push(() =>
                {
                    if (Directory.Exists(path) && !Directory.EnumerateFileSystemEntries(path).Any())
                    {
                        Directory.Delete(path);
                    }
                });
            }

            Directory.CreateDirectory(path);
        }

        /// <summary>Undoing puts back the earlier bytes, or deletes a file that was not there.</summary>
        public void KeepFile(string path)
        {
            var before = File.Exists(path) ? File.ReadAllBytes(path) : null;
            steps.Push(() =>
            {
                if (before == null)
                {
                    File.Delete(path);
                }
                else if (!FileSwap.Holds(path, before))
                {
                    FileSwap.Replace(path, stream => stream.Write(before, 0, before.Length));
                }
            });
        }

        /// <summary>For what the other methods here cannot undo.</summary>
        public void OnUndo(Action step) => steps.Push(step);

        /// <summary>For values in a key of the app's own, which is removed if it held none of them.</summary>
        public void KeepValues(IRegistry registry, string key, IEnumerable<string> names)
        {
            var before = names.Select(name => (Name: name, Entry: registry.Get(key, name))).ToList();
            if (before.All(value => value.Entry == null))
            {
                steps.Push(() => registry.DeleteKey(key));
                return;
            }

            foreach (var value in before)
            {
                steps.Push(() =>
                {
                    if (value.Entry == null)
                    {
                        registry.DeleteValue(key, value.Name);
                    }
                    else
                    {
                        registry.Set(key, value.Name, value.Entry);
                    }
                });
            }
        }

        /// <summary>The accent and where it shows, with the app's own record of them. Not the mode.</summary>
        public void KeepTheme(WindowsTheme theme, OriginalThemeStore store)
        {
            var before = theme.Capture();
            var written = store.LastWrittenAccent;
            var hadBackup = store.Load() != null;
            var restored = true;

            // The steps run last first: each value in the order of ThemeKeys, then the record, then the
            // announcement.
            steps.Push(theme.Announce);
            steps.Push(() =>
            {
                // A backup made by this run is still needed if the theme could not be put back.
                if (!hadBackup && restored)
                {
                    store.Clear();
                }

                store.LastWrittenAccent = written;
            });
            foreach (var value in ThemeKeys.All.Except(ThemeKeys.Mode).Reverse())
            {
                steps.Push(() =>
                {
                    try
                    {
                        theme.Restore(before, new[] { value });
                    }
                    catch (Exception)
                    {
                        restored = false;
                        throw;
                    }
                });
            }
        }

        /// <summary>Puts everything back. A step that fails is logged and the rest still run.</summary>
        public void Undo()
        {
            while (steps.Count > 0)
            {
                try
                {
                    steps.Pop()();
                }
                catch (Exception e)
                {
                    log.Error("Could not undo a change.", e);
                }
            }
        }
    }
}
