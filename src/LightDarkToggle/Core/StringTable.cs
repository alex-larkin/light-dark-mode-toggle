// Written by Claude (Claude Sonnet 5.6) on 28 Dec, 2026, for Alex Larkin.
// Copyright © 2026 SIL Global
// SPDX-License-Identifier: MIT

using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;

namespace LightDarkToggle.Core
{
    /// <summary>
    /// User-facing strings by ID and language, read from a strict subset of YAML (so the app needs no
    /// YAML library): two-space indentation, "key: value" lines, plain or double-quoted one-line values
    /// with \n, \" and \\ escapes, and # comments. Anything else is rejected with its line number.
    /// </summary>
    public sealed class StringTable
    {
        private const string English = "eng";

        // Characters that would make an unquoted value mean something else in real YAML.
        private const string ReservedFirstCharacters = "|>'[]{}&*!%@`,";

        private static readonly Regex KeyLine = new Regex(@"^([A-Za-z0-9_]+):(?: +(.*))?$");

        private readonly Dictionary<string, string> fallbacks = new Dictionary<string, string>();
        private readonly Dictionary<string, Dictionary<string, string>> strings =
            new Dictionary<string, Dictionary<string, string>>();

        private StringTable()
        {
        }

        public IEnumerable<string> Ids => strings.Keys;

        /// <summary>The text in the language, else along its fallback chain, else English.</summary>
        public string Get(string id, string language)
        {
            var visited = new HashSet<string>();
            var code = language;
            while (visited.Add(code))
            {
                var exact = GetWithoutFallback(id, code);
                if (exact.Length > 0)
                {
                    return exact;
                }

                if (!fallbacks.TryGetValue(code, out var next) || next.Length == 0)
                {
                    break;
                }

                code = next;
            }

            return strings[id][English];
        }

        /// <summary>The text written for this language itself, or "" if there is none.</summary>
        public string GetWithoutFallback(string id, string language)
        {
            if (!strings.TryGetValue(id, out var values))
            {
                throw new KeyNotFoundException($"Unknown string ID '{id}'.");
            }

            return values.TryGetValue(language, out var value) ? value : "";
        }

        /// <summary>The ISO 639-3 code the translations file uses for a Windows display language.</summary>
        public static string LanguageFor(CultureInfo culture)
        {
            // A three-letter culture name is already the ISO 639-3 code. .NET Framework's own property
            // reports a different Quechua language for some of them (quz-PE gives qup, quz-BO gives qub).
            var subtag = culture.Name.Split('-')[0];
            return subtag.Length == 3 ? subtag : culture.ThreeLetterISOLanguageName;
        }

        public static StringTable Parse(string yaml)
        {
            var table = new StringTable();
            var idLines = new Dictionary<string, int>();
            var sections = new Dictionary<string, string>();
            string? section = null;
            Dictionary<string, string>? entries = null; // receives the four-space lines
            var lines = yaml.Split('\n');

            for (var index = 0; index < lines.Length; index++)
            {
                var number = index + 1;
                var line = lines[index].TrimEnd();
                var content = line.TrimStart(' ');
                if (content.Length == 0 || content.TrimStart().StartsWith("#", StringComparison.Ordinal))
                {
                    continue;
                }

                var match = KeyLine.Match(content);
                if (!match.Success)
                {
                    throw Error(number, "expected 'key: value', indented with spaces");
                }

                var key = match.Groups[1].Value;
                var value = ParseValue(match.Groups[2].Value.TrimStart(), number);
                switch (line.Length - content.Length)
                {
                    case 0 when (key == "meta" || key == "strings") && value.Length == 0:
                        Add(sections, key, value, number);
                        section = key;
                        entries = null;
                        break;
                    case 2 when section == "meta" && key == "fallbacks" && value.Length == 0:
                        entries = table.fallbacks;
                        break;
                    case 2 when section == "strings" && value.Length == 0:
                        entries = new Dictionary<string, string>();
                        Add(table.strings, key, entries, number);
                        idLines[key] = number;
                        break;
                    case 4 when entries != null:
                        Add(entries, key, value, number);
                        break;
                    default:
                        throw Error(number, $"unexpected '{key}' at this indentation");
                }
            }

            foreach (var entry in table.strings)
            {
                if (!entry.Value.TryGetValue(English, out var english) || english.Length == 0)
                {
                    throw Error(idLines[entry.Key], $"string '{entry.Key}' has no English (eng) text");
                }
            }

            return table;
        }

        private static string ParseValue(string text, int line)
        {
            if (text.Length == 0 || text[0] == '#')
            {
                return "";
            }

            if (text[0] == '"')
            {
                return ParseQuoted(text, line);
            }

            var comment = text.IndexOf(" #", StringComparison.Ordinal);
            var plain = comment < 0 ? text : text.Substring(0, comment).TrimEnd();
            if (ReservedFirstCharacters.IndexOf(plain[0]) >= 0
                || plain == "-" || plain.StartsWith("- ", StringComparison.Ordinal)
                || plain.StartsWith("? ", StringComparison.Ordinal)
                || plain.Contains(": ") || plain.EndsWith(":", StringComparison.Ordinal))
            {
                throw Error(line, "this value must be in double quotes");
            }

            return plain;
        }

        private static string ParseQuoted(string text, int line)
        {
            var result = new StringBuilder();
            for (var i = 1; i < text.Length; i++)
            {
                if (text[i] == '"')
                {
                    var rest = text.Substring(i + 1);
                    if (rest.Length > 0 && !(rest[0] == ' ' && rest.TrimStart().StartsWith("#", StringComparison.Ordinal)))
                    {
                        throw Error(line, "unexpected text after the closing quote");
                    }

                    return result.ToString();
                }

                if (text[i] != '\\')
                {
                    result.Append(text[i]);
                    continue;
                }

                var escaped = ++i < text.Length ? text[i] : '\0';
                switch (escaped)
                {
                    case 'n':
                        result.Append('\n');
                        break;
                    case '"':
                    case '\\':
                        result.Append(escaped);
                        break;
                    default:
                        throw Error(line, "only \\n, \\\" and \\\\ escapes are supported");
                }
            }

            throw Error(line, "missing closing quote");
        }

        private static void Add<T>(Dictionary<string, T> target, string key, T value, int line)
        {
            if (target.ContainsKey(key))
            {
                throw Error(line, $"'{key}' appears twice");
            }

            target.Add(key, value);
        }

        private static FormatException Error(int line, string problem) =>
            new FormatException($"Line {line}: {problem}.");
    }
}
