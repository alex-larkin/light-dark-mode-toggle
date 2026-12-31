// Written by Claude (Claude Sonnet 5.6) on 29 Dec, 2026, for Alex Larkin.
// Copyright © 2026 SIL Global
// SPDX-License-Identifier: MIT

using System;
using System.Diagnostics;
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
                Path = Path.Combine(folder, "Light Dark Mode Toggle.lnk"),
                Target = Path.Combine(folder, "Light Dark Mode Toggle ñ.exe"),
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

        // No file has been found that makes the shell say this here, so only the filter is tested.
        [Fact]
        public void An_invalid_argument_from_the_shell_means_only_that_the_file_cannot_be_read()
        {
            Assert.True(ShellShortcuts.IsUnreadable(new ArgumentException()));
            Assert.False(ShellShortcuts.IsUnreadable(new InvalidOperationException()));
        }

        [Theory]
        [InlineData(0xA0000003, true)]  // junction
        [InlineData(0xA000000C, true)]  // symbolic link
        [InlineData(0x9000001A, false)] // OneDrive
        [InlineData(0x9000701A, false)] // OneDrive
        public void Only_reparse_points_that_lead_elsewhere_are_links(uint tag, bool link) =>
            Assert.Equal(link, HotKeyProbe.IsLink(tag));

        [Fact]
        public void The_key_search_does_not_follow_a_junction() => InTemporaryFolder(folder => OnStaThread(() =>
        {
            var searched = Path.Combine(folder, "searched");
            var elsewhere = Path.Combine(folder, "elsewhere");
            Directory.CreateDirectory(searched);
            Directory.CreateDirectory(elsewhere);
            Save(Path.Combine(elsewhere, "Far away.lnk"), HotKey.Default);
            var junction = Path.Combine(searched, "junction");
            MakeJunction(junction, elsewhere);
            try
            {
                Assert.True(File.Exists(Path.Combine(junction, "Far away.lnk")), "no junction was made");

                Assert.Null(new HotKeyProbe(new[] { searched }).ShortcutUsing(HotKey.Default, Nothing));
            }
            finally
            {
                // The link only, before the temporary folder is deleted.
                Directory.Delete(junction);
            }
        }));

        // A junction, unlike a symbolic link, needs no special rights.
        private static void MakeJunction(string link, string target)
        {
            var start = new ProcessStartInfo(
                Path.Combine(Environment.SystemDirectory, "cmd.exe"), $"/d /c mklink /J \"{link}\" \"{target}\"")
            {
                UseShellExecute = false,
                CreateNoWindow = true,
            };
            using var process = Process.Start(start)!;
            process.WaitForExit();
            Assert.Equal(0, process.ExitCode);
        }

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
