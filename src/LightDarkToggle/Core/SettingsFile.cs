// Written by Claude (Claude Sonnet 5.6) on 28 Dec, 2026, for Alex Larkin.
// Copyright © 2026 SIL Global
// SPDX-License-Identifier: MIT

using System;
using System.Collections.Generic;
using System.IO;

namespace LightDarkToggle.Core
{
    /// <summary>Something wrong in the settings file.</summary>
    public sealed class SettingsProblem
    {
        public SettingsProblem(int line, string stringId, string value)
        {
            Line = line;
            StringId = stringId;
            Value = value;
        }

        /// <summary>Counted from 1; 0 when no line is at fault, as for a missing setting.</summary>
        public int Line { get; }

        /// <summary>The message, which takes the line as {0} and the value as {1}.</summary>
        public string StringId { get; }

        /// <summary>The text or setting name at fault.</summary>
        public string Value { get; }
    }

    public sealed class SettingsReadResult
    {
        public SettingsReadResult(Settings? settings, IReadOnlyList<SettingsProblem> problems, bool fileMissing = false)
        {
            Settings = settings;
            Problems = problems;
            FileMissing = fileMissing;
        }

        /// <summary>Null if the file is missing or has any problem.</summary>
        public Settings? Settings { get; }

        public IReadOnlyList<SettingsProblem> Problems { get; }

        public bool FileMissing { get; }
    }

    /// <summary>
    /// The settings file, which people edit in Notepad: flat "key: value" lines and # comments, so the
    /// app needs no YAML library.
    /// </summary>
    public static class SettingsFile
    {
        private const string AccentColorKey = "accent_color";
        private const string DarkKey = "dark_mode_use_accent";
        private const string LightKey = "light_mode_use_accent";
        private const string KeepWindowsColor = "windows";

        public static SettingsReadResult Read(string path)
        {
            string text;
            try
            {
                text = File.ReadAllText(path);
            }
            catch (Exception e) when (e is FileNotFoundException || e is DirectoryNotFoundException)
            {
                return new SettingsReadResult(null, new SettingsProblem[0], fileMissing: true);
            }

            return Parse(text);
        }

        public static SettingsReadResult Parse(string text)
        {
            Rgb? accentColor = null;
            var dark = false;
            var light = false;
            var seen = new HashSet<string>();
            var problems = new List<SettingsProblem>();
            var lines = text.TrimStart('\uFEFF').Split('\n');

            for (var index = 0; index < lines.Length; index++)
            {
                var number = index + 1;
                var line = lines[index].Trim();
                if (line.Length == 0 || line[0] == '#')
                {
                    continue;
                }

                void Report(string stringId, string value) =>
                    problems.Add(new SettingsProblem(number, stringId, value));

                var colon = line.IndexOf(':');
                if (colon < 0)
                {
                    Report("error_settings_syntax", WithoutComment(line));
                    continue;
                }

                var key = line.Substring(0, colon).TrimEnd();
                if (key != AccentColorKey && key != DarkKey && key != LightKey)
                {
                    Report("error_settings_unknown_key", key);
                    continue;
                }

                if (!seen.Add(key))
                {
                    Report("error_settings_duplicate_key", key);
                    continue;
                }

                var value = ValueOf(line.Substring(colon + 1).Trim(), isColor: key == AccentColorKey);
                if (key == AccentColorKey)
                {
                    if (Rgb.TryParse(value, out var color))
                    {
                        accentColor = color;
                    }
                    else if (!value.Equals(KeepWindowsColor, StringComparison.OrdinalIgnoreCase))
                    {
                        Report("error_settings_color", value);
                    }
                }
                else if (!bool.TryParse(value, out var flag))
                {
                    Report("error_settings_boolean", value);
                }
                else if (key == DarkKey)
                {
                    dark = flag;
                }
                else
                {
                    light = flag;
                }
            }

            foreach (var key in new[] { AccentColorKey, DarkKey, LightKey })
            {
                if (!seen.Contains(key))
                {
                    problems.Add(new SettingsProblem(0, "error_settings_missing_key", key));
                }
            }

            return new SettingsReadResult(
                problems.Count == 0 ? new Settings(accentColor, dark, light) : null, problems);
        }

        /// <summary>Replaces the file in one step, so a failed save cannot leave half a file.</summary>
        public static void Write(string path, Settings settings)
        {
            var color = settings.AccentColor?.ToHex() ?? KeepWindowsColor;
            var content =
                $"{AccentColorKey}: \"{color}\"        # or \"{KeepWindowsColor}\" to keep the current Windows accent\r\n"
                + $"{DarkKey}: {YamlBool(settings.DarkModeUseAccent)}\r\n"
                + $"{LightKey}: {YamlBool(settings.LightModeUseAccent)}\r\n";

            Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(path)));
            var temporary = path + ".tmp";
            File.WriteAllText(temporary, content);
            if (File.Exists(path))
            {
                File.Replace(temporary, path, null);
            }
            else
            {
                File.Move(temporary, path);
            }
        }

        private static string YamlBool(bool value) => value ? "true" : "false";

        // A quoted value that is not closed properly is returned whole, so it is reported as typed.
        private static string ValueOf(string text, bool isColor)
        {
            if (text.Length > 0 && (text[0] == '"' || text[0] == '\''))
            {
                var close = text.IndexOf(text[0], 1);
                if (close < 0)
                {
                    return text;
                }

                var rest = text.Substring(close + 1);
                var onlyComment = rest.Length == 0
                    || (char.IsWhiteSpace(rest[0]) && rest.TrimStart().StartsWith("#", StringComparison.Ordinal));
                return onlyComment ? text.Substring(1, close - 1) : text;
            }

            // People type colors as #E81123 without quotes, so there a # stuck to text is not a comment.
            var startsWithColor = isColor && text.Length > 1 && text[0] == '#' && !char.IsWhiteSpace(text[1]);
            if (!startsWithColor && text.StartsWith("#", StringComparison.Ordinal))
            {
                return "";
            }

            return WithoutComment(text);
        }

        // A # starts a comment only after a space or tab.
        private static string WithoutComment(string text)
        {
            for (var i = 1; i < text.Length; i++)
            {
                if (text[i] == '#' && char.IsWhiteSpace(text[i - 1]))
                {
                    return text.Substring(0, i).TrimEnd();
                }
            }

            return text;
        }
    }
}
