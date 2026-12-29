// Written by Claude (Claude Sonnet 5.6) on 29 Dec, 2026, for Alex Larkin.
// Copyright © 2026 SIL Global
// SPDX-License-Identifier: MIT

using System.Collections.Generic;
using System.IO;
using LightDarkToggle.Core;

namespace LightDarkToggle.Tests.Fakes
{
    /// <summary>
    /// Shortcuts as small text files, so that they exist, can be deleted and can have their bytes put
    /// back like real ones.
    /// </summary>
    public sealed class FakeShortcuts : IShortcuts
    {
        private int writes;

        /// <summary>The write with this number, counted from 1 after <see cref="Reset"/>, throws.</summary>
        public int FailingWrite { get; set; }

        public void Reset(int failingWrite)
        {
            writes = 0;
            FailingWrite = failingWrite;
        }

        public void Write(Shortcut s)
        {
            if (++writes == FailingWrite)
            {
                throw new IOException("Fake failure writing " + s.Path);
            }

            File.WriteAllLines(s.Path, new[]
            {
                s.Target, s.Arguments, s.IconPath, s.Description, (s.HotKey?.ToShellValue() ?? 0).ToString(),
            });
        }

        public Shortcut? Read(string path)
        {
            if (!File.Exists(path))
            {
                return null;
            }

            var lines = File.ReadAllLines(path);
            if (lines.Length != 5 || !ushort.TryParse(lines[4], out var hotKey))
            {
                return null;
            }

            return new Shortcut
            {
                Path = path,
                Target = lines[0],
                Arguments = lines[1],
                IconPath = lines[2],
                Description = lines[3],
                HotKey = HotKey.FromShellValue(hotKey),
            };
        }
    }

    public sealed class FakeHotKeyProbe : IHotKeyProbe
    {
        public string? UsedBy { get; set; }

        public string? ShortcutUsing(HotKey key, IEnumerable<string> ignorePaths) => UsedBy;

        public bool IsRegisteredElsewhere(HotKey key) => false;

        public char? CharacterTypedBy(HotKey key) => null;
    }
}
