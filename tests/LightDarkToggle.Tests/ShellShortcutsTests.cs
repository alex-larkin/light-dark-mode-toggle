// Written by Claude (Claude Sonnet 5.6) on 29 Dec, 2026, for Alex Larkin.
// Copyright © 2026 SIL Global
// SPDX-License-Identifier: MIT

using System;
using System.IO;
using LightDarkToggle.Core;
using LightDarkToggle.Platform;
using Xunit;
using static LightDarkToggle.Tests.TestSupport;

namespace LightDarkToggle.Tests
{
    public class ShellShortcutsTests
    {
        private static readonly string[] Nothing = new string[0];

        [Fact]
        public void Shortcut_round_trips_in_an_accented_folder() => InTemporaryFolder(temporary => OnStaThread(() =>
        {
            var folder = Path.Combine(temporary, "José Núñez ñ");
            Directory.CreateDirectory(folder);
            var written = new Shortcut
            {
                Path = Path.Combine(folder, "Light Dark Toggle.lnk"),
                Target = Path.Combine(folder, "Light Dark Toggle ñ.exe"),
                Arguments = "--toggle",
                IconPath = Path.Combine(folder, "icon-E81123.ico"),
                Description = "Cambiar entre claro y oscuro (José)",
                HotKey = HotKey.Default,
            };

            new ShellShortcuts().Write(written);
            var read = new ShellShortcuts().Read(written.Path)!;

            Assert.Equal(written.Path, read.Path);
            Assert.Equal(written.Target, read.Target);
            Assert.Equal(written.Arguments, read.Arguments);
            Assert.Equal(written.IconPath, read.IconPath);
            Assert.Equal(written.Description, read.Description);
            Assert.Equal(HotKey.Default, read.HotKey);
        }));

        [Fact]
        public void Writing_again_replaces_every_field() => InTemporaryFolder(folder => OnStaThread(() =>
        {
            var path = Path.Combine(folder, "a.lnk");
            Save(path, HotKey.Default, arguments: "--toggle");

            Save(path, null);
            var read = new ShellShortcuts().Read(path)!;

            Assert.Null(read.HotKey);
            Assert.Equal("", read.Arguments);
            Assert.Equal("", read.IconPath);
            Assert.Equal("", read.Description);
        }));

        [Fact]
        public void Reads_nothing_from_a_missing_or_broken_file() => InTemporaryFolder(folder => OnStaThread(() =>
        {
            var broken = Path.Combine(folder, "broken.lnk");
            File.WriteAllText(broken, "not a shortcut");

            Assert.Null(new ShellShortcuts().Read(Path.Combine(folder, "missing.lnk")));
            Assert.Null(new ShellShortcuts().Read(broken));
        }));

        [Fact]
        public void Finds_the_shortcut_using_the_keys_in_any_subfolder() => InTemporaryFolder(folder => OnStaThread(() =>
        {
            var other = Path.Combine(folder, "desktop");
            var startMenu = Path.Combine(folder, "start", "Programs", "Herramientas ñ");
            Directory.CreateDirectory(other);
            Directory.CreateDirectory(startMenu);
            Save(Path.Combine(other, "No keys.lnk"), null);
            Save(Path.Combine(other, "Other keys.lnk"), Key(0x45));
            Save(Path.Combine(startMenu, "Mi Programa.lnk"), HotKey.Default);
            var probe = new HotKeyProbe(new[] { other, Path.Combine(folder, "start") });

            Assert.Equal("Mi Programa", probe.ShortcutUsing(HotKey.Default, Nothing));
            Assert.Equal("Other keys", probe.ShortcutUsing(Key(0x45), Nothing));
            Assert.Null(probe.ShortcutUsing(Key(0x46), Nothing));
        }));

        [Fact]
        public void Skips_the_ignored_paths_whatever_their_case_or_form() => InTemporaryFolder(folder => OnStaThread(() =>
        {
            var path = Path.Combine(folder, "Mine.lnk");
            Save(path, HotKey.Default);
            var probe = new HotKeyProbe(new[] { folder });
            var sameFile = Path.Combine(folder.ToUpperInvariant(), ".", "MINE.LNK");

            Assert.Null(probe.ShortcutUsing(HotKey.Default, new[] { sameFile }));
        }));

        [Fact]
        public void Keeps_searching_past_what_it_cannot_read() => InTemporaryFolder(folder => OnStaThread(() =>
        {
            File.WriteAllText(Path.Combine(folder, "A broken.lnk"), "not a shortcut");
            var locked = Path.Combine(folder, "B locked.lnk");
            Save(locked, HotKey.Default);
            Save(Path.Combine(folder, "C good.lnk"), HotKey.Default);
            var probe = new HotKeyProbe(new[] { "", Path.Combine(folder, "missing"), folder });

            using (new FileStream(locked, FileMode.Open, FileAccess.Read, FileShare.None))
            {
                Assert.Equal("C good", probe.ShortcutUsing(HotKey.Default, Nothing));
            }
        }));

        // The keyboard is faked, so these do not depend on the layouts of the PC that runs them.
        [Theory]
        [InlineData(false, 1, '€', '€')]
        [InlineData(true, 1, 'É', 'É')]
        [InlineData(false, -1, '~', '~')] // a dead key
        [InlineData(false, 0, '\0', null)] // types nothing
        [InlineData(false, 1, '\u001b', null)] // a control character
        public void Tells_which_character_the_keys_type(bool shift, int result, char typed, char? expected)
        {
            var probe = Probe((virtualKey, state, buffer, layout) =>
            {
                Assert.Equal(0x45, virtualKey);
                Assert.Equal(0x80, state[0x11]); // Ctrl
                Assert.Equal(0x80, state[0x12]); // Alt
                Assert.Equal(shift ? 0x80 : 0, state[0x10]); // Shift
                buffer[0] = typed;
                return result;
            });

            Assert.True(HotKey.TryCreate(true, true, shift, 0x45, out var key));
            Assert.Equal(expected, probe.CharacterTypedBy(key));
        }

        [Fact]
        public void Checks_every_installed_layout()
        {
            var probe = Probe((virtualKey, state, buffer, layout) =>
            {
                buffer[0] = '€';
                return layout == new IntPtr(2) ? 1 : 0;
            });

            Assert.Equal('€', probe.CharacterTypedBy(HotKey.Default));
        }

        [Theory]
        [InlineData(true, false)]
        [InlineData(false, true)]
        public void Keys_without_ctrl_and_alt_type_nothing(bool ctrl, bool alt)
        {
            var probe = Probe((virtualKey, state, buffer, layout) => throw new InvalidOperationException());

            Assert.True(HotKey.TryCreate(ctrl, alt, true, 0x45, out var key));
            Assert.Null(probe.CharacterTypedBy(key));
        }

        private static HotKeyProbe Probe(KeyTranslator translate) =>
            new HotKeyProbe(Nothing, () => new[] { new IntPtr(1), new IntPtr(2) }, translate);

        private static HotKey Key(int virtualKey)
        {
            Assert.True(HotKey.TryCreate(true, true, false, virtualKey, out var key));
            return key;
        }

        private static void Save(string path, HotKey? key, string arguments = "") =>
            new ShellShortcuts().Write(new Shortcut
            {
                Path = path,
                Target = Path.Combine(Path.GetDirectoryName(path)!, "target.exe"),
                Arguments = arguments,
                HotKey = key,
            });
    }
}
