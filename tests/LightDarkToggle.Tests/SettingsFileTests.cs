// Written by Claude (Claude Sonnet 5.6) on 28 Dec, 2026, for Alex Larkin.
// Copyright © 2026 SIL Global
// SPDX-License-Identifier: MIT

using System;
using System.IO;
using System.Linq;
using LightDarkToggle.Core;
using Xunit;

namespace LightDarkToggle.Tests
{
    public sealed class SettingsFileTests : IDisposable
    {
        private const string Flags = "dark_mode_use_accent: true\nlight_mode_use_accent: false\n";

        private readonly string folder = Path.Combine(Path.GetTempPath(), "LightDarkToggleTests-" + Guid.NewGuid().ToString("N"));

        public void Dispose()
        {
            if (Directory.Exists(folder))
            {
                Directory.Delete(folder, recursive: true);
            }
        }

        [Fact]
        public void Reads_notepad_style_file()
        {
            var r = SettingsFile.Parse("\uFEFF# note\r\naccent_color: e81123   # mine\r\ndark_mode_use_accent: True\r\n\r\nlight_mode_use_accent: 'false'\r\n");

            Assert.Empty(r.Problems);
            Assert.Equal("#E81123", r.Settings!.AccentColor!.Value.ToHex());
            Assert.True(r.Settings.DarkModeUseAccent);
            Assert.False(r.Settings.LightModeUseAccent);
            Assert.True(r.Settings.UseAccentIn(dark: true));
            Assert.False(r.Settings.UseAccentIn(dark: false));
            Assert.False(r.FileMissing);
        }

        [Theory]
        [InlineData("accent_color: #E81123")]
        [InlineData("accent_color: #e81123   # mine")]
        [InlineData("accent_color: #E81123\t# mine")]
        [InlineData("accent_color:#E81123")]
        [InlineData("  accent_color : \"#E81123\" # mine")]
        [InlineData("accent_color: '#e81123'")]
        [InlineData("accent_color: 4280488424")]
        public void Reads_the_ways_people_type_a_color(string line)
        {
            var r = SettingsFile.Parse(line + "\r\n" + Flags);

            Assert.Empty(r.Problems);
            Assert.Equal("#E81123", r.Settings!.AccentColor!.Value.ToHex());
        }

        [Theory]
        [InlineData("windows")]
        [InlineData("\"Windows\"   # keep it")]
        public void Windows_keyword_means_no_color(string value)
        {
            var r = SettingsFile.Parse("accent_color: " + value + "\n" + Flags);

            Assert.Empty(r.Problems);
            Assert.Null(r.Settings!.AccentColor);
        }

        [Theory]
        [InlineData("reddish", "reddish")]
        [InlineData("#E8112", "#E8112")]
        [InlineData("#E8112 # mine", "#E8112")]
        [InlineData("# choose one", "")]
        [InlineData("", "")]
        [InlineData("\"#E81123", "\"#E81123")]
        [InlineData("\"#E81123\"x", "\"#E81123\"x")]
        [InlineData("\"#E81123\"# mine", "\"#E81123\"# mine")]
        public void Names_the_bad_line(string value, string reported)
        {
            var r = SettingsFile.Parse("# note\r\naccent_color: " + value + "\r\n" + Flags);

            Assert.Null(r.Settings);
            var problem = Assert.Single(r.Problems);
            Assert.Equal(2, problem.Line);
            Assert.Equal("error_settings_color", problem.StringId);
            Assert.Equal(reported, problem.Value);
        }

        [Theory]
        [InlineData("yes", "yes")]
        [InlineData("#true", "")]
        public void Rejects_anything_but_true_or_false(string value, string reported)
        {
            var r = SettingsFile.Parse("accent_color: windows\ndark_mode_use_accent: " + value + "\nlight_mode_use_accent: FALSE\n");

            Assert.Null(r.Settings);
            var problem = Assert.Single(r.Problems);
            Assert.Equal((2, "error_settings_boolean", reported), (problem.Line, problem.StringId, problem.Value));
        }

        [Fact]
        public void Missing_unknown_and_duplicate_keys_are_problems()
        {
            var r = SettingsFile.Parse("accent_color: windows\naccent: red\naccent_color: windows\ndark_mode_use_accent: true\njust words  # oops\n");

            Assert.Null(r.Settings);
            Assert.Equal(
                new[]
                {
                    (2, "error_settings_unknown_key", "accent"),
                    (3, "error_settings_duplicate_key", "accent_color"),
                    (5, "error_settings_syntax", "just words"),
                    (0, "error_settings_missing_key", "light_mode_use_accent"),
                },
                r.Problems.Select(p => (p.Line, p.StringId, p.Value)));
        }

        [Theory]
        [InlineData("settings.yaml")]
        [InlineData("no such folder\\settings.yaml")]
        public void Missing_file_is_reported_not_thrown(string name)
        {
            Directory.CreateDirectory(folder);

            var r = SettingsFile.Read(Path.Combine(folder, name));

            Assert.True(r.FileMissing);
            Assert.Null(r.Settings);
            Assert.Empty(r.Problems);
        }

        [Theory]
        [InlineData("#E81123", true, false)]
        [InlineData(null, false, true)]
        public void Written_file_reads_back_the_same(string? hex, bool dark, bool light)
        {
            var color = hex == null ? (Rgb?)null : new Rgb(0xE8, 0x11, 0x23);
            var path = Path.Combine(folder, "new", "settings.yaml");

            SettingsFile.Write(path, new Settings(color, dark, light));
            var r = SettingsFile.Read(path);

            Assert.Empty(r.Problems);
            Assert.Equal(color, r.Settings!.AccentColor);
            Assert.Equal(dark, r.Settings.DarkModeUseAccent);
            Assert.Equal(light, r.Settings.LightModeUseAccent);
        }

        [Fact]
        public void Write_replaces_the_old_file_and_leaves_nothing_else()
        {
            var path = Path.Combine(folder, "settings.yaml");
            Directory.CreateDirectory(folder);
            File.WriteAllText(path, "# old\n");

            SettingsFile.Write(path, new Settings(new Rgb(0xE8, 0x11, 0x23), true, false));

            Assert.Equal(
                "accent_color: \"#E81123\"        # or \"windows\" to keep the current Windows accent\r\n"
                    + "dark_mode_use_accent: true\r\nlight_mode_use_accent: false\r\n",
                File.ReadAllText(path));
            Assert.Equal(new[] { path }, Directory.GetFileSystemEntries(folder));
        }
    }
}
