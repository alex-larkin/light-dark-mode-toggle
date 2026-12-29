// Written by Claude (Claude Sonnet 5.6) on 28 Dec, 2026, for Alex Larkin.
// Copyright © 2026 SIL Global
// SPDX-License-Identifier: MIT

using System.Globalization;
using System.IO;
using LightDarkToggle.Core;

namespace LightDarkToggle.UI
{
    /// <summary>The app's own strings, in the Windows display language.</summary>
    public static class Text
    {
        private const string ResourceName = "LightDarkToggle_String_ID_Translations.yaml";

        private static readonly StringTable Table = Load();

        public static string Get(string id, params object[] args)
        {
            var text = Table.Get(id, StringTable.LanguageFor(CultureInfo.CurrentUICulture));
            return args.Length == 0 ? text : string.Format(CultureInfo.CurrentCulture, text, args);
        }

        private static StringTable Load()
        {
            using var stream = typeof(Text).Assembly.GetManifestResourceStream(ResourceName)
                ?? throw new FileNotFoundException("Embedded translations are missing.", ResourceName);
            using var reader = new StreamReader(stream);
            return StringTable.Parse(reader.ReadToEnd());
        }
    }
}
