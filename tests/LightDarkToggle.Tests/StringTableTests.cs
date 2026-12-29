// Written by Claude (Claude Sonnet 5.6) on 28 Dec, 2026, for Alex Larkin.
// Copyright © 2026 SIL Global
// SPDX-License-Identifier: MIT

using System;
using System.Collections.Generic;
using System.Globalization;
using LightDarkToggle.Core;
using Xunit;

namespace LightDarkToggle.Tests
{
    public class StringTableTests
    {
        private const string Sample = "meta:\n  fallbacks:\n    eng:\n    spa: eng\nstrings:\n  label_a:\n    context: Note.\n    eng: Color\n    spa: \"Color: \\\"uno\\\"\\ndos\"\n  label_b:\n    eng: Only English\n    spa: \"\"\n";

        [Fact]
        public void Reads_plain_and_quoted_values()
        {
            var t = StringTable.Parse(Sample);
            Assert.Equal("Color", t.Get("label_a", "eng"));
            Assert.Equal("Color: \"uno\"\ndos", t.Get("label_a", "spa"));
        }

        [Fact]
        public void Empty_translation_falls_back() =>
            Assert.Equal("Only English", StringTable.Parse(Sample).Get("label_b", "spa"));

        [Fact]
        public void Unknown_language_uses_english() =>
            Assert.Equal("Color", StringTable.Parse(Sample).Get("label_a", "qvh"));

        [Fact]
        public void Unknown_id_throws() =>
            Assert.Throws<KeyNotFoundException>(() => StringTable.Parse(Sample).Get("nope", "eng"));

        [Fact]
        public void Language_follows_its_declared_fallback_before_english()
        {
            var t = StringTable.Parse("meta:\n  fallbacks:\n    eng:\n    spa: eng\n    quz: spa\nstrings:\n  label_a:\n    eng: Color\n    spa: Colorido\n");
            Assert.Equal("Colorido", t.Get("label_a", "quz"));
        }

        [Fact]
        public void Comments_blank_lines_and_windows_line_endings_are_ignored()
        {
            var t = StringTable.Parse("# top\r\n\r\nstrings:\r\n  # about label_a\r\n  label_a:   # trailing\r\n    eng: Color # trailing\r\n    spa: \"Número #1\" # trailing\r\n");
            Assert.Equal("Color", t.Get("label_a", "eng"));
            Assert.Equal("Número #1", t.Get("label_a", "spa"));
        }

        [Theory]
        [InlineData("    eng: |")]
        [InlineData("\teng: x")]
        [InlineData("    eng: \"open")]
        [InlineData("    eng: >")]
        [InlineData("    eng: 'single'")]
        [InlineData("    eng: [a, b]")]
        [InlineData("    eng: one: two")]
        [InlineData("    eng: ends with:")]
        [InlineData("    eng: \"a\" b")]
        [InlineData("    eng: \"a\\tb\"")]
        [InlineData("    eng:x")]
        [InlineData("   eng: x")]
        [InlineData("      eng: x")]
        [InlineData("    - x")]
        public void Unsupported_yaml_names_the_line(string badLine)
        {
            var e = Assert.Throws<FormatException>(() => StringTable.Parse(Sample + "  label_c:\n" + badLine + "\n"));
            Assert.Contains("14", e.Message);
        }

        [Theory]
        [InlineData("  label_a:\n    eng: Again\n")]
        [InlineData("  label_c:\n    eng: x\n    eng: y\n")]
        public void Duplicates_are_rejected(string extra) =>
            Assert.Throws<FormatException>(() => StringTable.Parse(Sample + extra));

        [Theory]
        [InlineData("    spa: Hola\n")]
        [InlineData("    eng:\n    spa: Hola\n")]
        [InlineData("    eng: \"\"\n")]
        public void Missing_english_names_the_id_and_line(string body)
        {
            var e = Assert.Throws<FormatException>(() => StringTable.Parse(Sample + "  label_c:\n" + body));
            Assert.Contains("label_c", e.Message);
            Assert.Contains("13", e.Message);
        }

        [Theory]
        [InlineData("es-PE", "spa")]
        [InlineData("es-ES", "spa")]
        [InlineData("en-US", "eng")]
        [InlineData("fr-FR", "fra")]
        [InlineData("quz-PE", "quz")]
        [InlineData("quz-BO", "quz")]
        public void Maps_windows_language(string culture, string code) =>
            Assert.Equal(code, StringTable.LanguageFor(new CultureInfo(culture)));
    }
}
