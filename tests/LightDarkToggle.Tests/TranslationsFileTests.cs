// Written by Claude (Claude Sonnet 5.6) on 28 Dec, 2026, for Alex Larkin.
// Copyright © 2026 SIL Global
// SPDX-License-Identifier: MIT

using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using LightDarkToggle.Core;
using LightDarkToggle.UI;
using Xunit;

namespace LightDarkToggle.Tests
{
    public class TranslationsFileTests
    {
        // Written ahead of the screens that show them. Remove once Task 9 uses them.
        private static readonly string[] NotYetUsed = { "label_changes_notice", "label_how_to_uninstall" };

        private static readonly string SourceFolder = FindSourceFolder();

        private static StringTable Load() => StringTable.Parse(
            File.ReadAllText(Path.Combine(SourceFolder, "LightDarkToggle_String_ID_Translations.yaml")));

        [Fact]
        public void Every_id_has_english_and_spanish()
        {
            var table = Load(); // throws, naming the line, if the file is malformed or lacks English
            Assert.NotEmpty(table.Ids);
            Assert.All(table.Ids, id =>
            {
                Assert.True(table.GetWithoutFallback(id, "eng").Length > 0, $"{id} has no eng");
                Assert.True(table.GetWithoutFallback(id, "spa").Length > 0, $"{id} has no spa");
            });
        }

        [Fact]
        public void Placeholders_match_between_languages()
        {
            var table = Load();
            Assert.All(table.Ids, id => Assert.True(
                Placeholders(table.GetWithoutFallback(id, "eng"))
                    .SequenceEqual(Placeholders(table.GetWithoutFallback(id, "spa"))),
                $"{id} has different placeholders in eng and spa"));
        }

        [Fact]
        public void Every_id_requested_by_the_source_exists()
        {
            var ids = new HashSet<string>(Load().Ids);
            Assert.DoesNotContain(SourceFiles().SelectMany(f => RequestedIds(File.ReadAllText(f))), id => !ids.Contains(id));
        }

        [Fact]
        public void Every_id_is_used_by_the_source()
        {
            var sources = SourceFiles().Select(File.ReadAllText).ToList();
            Assert.DoesNotContain(Load().Ids.Except(NotYetUsed), id => !sources.Any(s => Uses(s, id)));
        }

        [Fact]
        public void Source_scan_recognizes_both_ways_of_using_an_id()
        {
            Assert.Equal(new[] { "label_a" }, RequestedIds("Text.Get(\"label_a\", 1)"));
            Assert.Equal(new[] { "label_b" }, RequestedIds("<Button Content=\"{ui:Text label_b}\" />"));
            Assert.True(Uses("StringId = \"label_a\";", "label_a"));
            Assert.True(Uses("Content=\"{ui:Text label_a}\"", "label_a"));
            Assert.False(Uses("StringId = \"label_a_long\";", "label_a"));
        }

        [Theory]
        [InlineData("en-US", "To uninstall:")]
        [InlineData("es-PE", "Para desinstalar:")]
        [InlineData("fr-FR", "To uninstall:")]
        public void Embedded_strings_follow_the_display_language(string culture, string start)
        {
            var previous = CultureInfo.CurrentUICulture;
            try
            {
                CultureInfo.CurrentUICulture = new CultureInfo(culture);
                Assert.StartsWith(start, Text.Get("label_how_to_uninstall"));
            }
            finally
            {
                CultureInfo.CurrentUICulture = previous;
            }
        }

        private static IEnumerable<string> Placeholders(string text) =>
            Regex.Matches(text, @"\{\d+[^{}]*\}").Cast<Match>().Select(m => m.Value).OrderBy(v => v, StringComparer.Ordinal);

        private static IEnumerable<string> RequestedIds(string source) =>
            Regex.Matches(source, @"(?:\bText\.Get\(\s*""|\{ui:Text\s+)([A-Za-z0-9_]+)")
                .Cast<Match>().Select(m => m.Groups[1].Value);

        // Later code also passes IDs around as data, so any whole string literal counts.
        private static bool Uses(string source, string id) =>
            source.Contains($"\"{id}\"") || RequestedIds(source).Contains(id);

        private static IEnumerable<string> SourceFiles() =>
            Directory.EnumerateFiles(SourceFolder, "*.*", SearchOption.AllDirectories)
                .Where(f => f.EndsWith(".cs", StringComparison.Ordinal) || f.EndsWith(".xaml", StringComparison.Ordinal))
                .Where(f => !f.Substring(SourceFolder.Length).Split(Path.DirectorySeparatorChar).Any(p => p == "bin" || p == "obj"));

        private static string FindSourceFolder()
        {
            var folder = new DirectoryInfo(AppDomain.CurrentDomain.BaseDirectory);
            while (folder != null && !File.Exists(Path.Combine(folder.FullName, "LightDarkToggle.sln")))
            {
                folder = folder.Parent;
            }

            return Path.Combine(
                folder?.FullName ?? throw new DirectoryNotFoundException("LightDarkToggle.sln not found."),
                "src", "LightDarkToggle");
        }
    }
}
