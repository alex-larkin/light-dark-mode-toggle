// Written by Claude (Claude Sonnet 5.6) on 29 Dec, 2026, for Alex Larkin.
// Copyright © 2026 SIL Global
// SPDX-License-Identifier: MIT

using System;
using System.IO;
using LightDarkToggle.Core;

namespace LightDarkToggle.UI
{
    /// <summary>
    /// Writes one of the PDF guides built into the exe to a folder, then opens it. Nothing is written until
    /// a guide is asked for.
    /// </summary>
    public sealed class GuideOpener
    {
        private readonly string folder;
        private readonly Action<string> open;
        private readonly ILog? log;

        /// <param name="open">Opens a file in the app Windows uses for it.</param>
        public GuideOpener(string folder, Action<string> open, ILog? log = null)
        {
            this.folder = folder;
            this.open = open;
            this.log = log;
        }

        /// <summary>Where the guide for a language goes. Spanish has its own; the rest get English.</summary>
        public string PathFor(string language) => Path.Combine(folder, NameFor(language));

        /// <summary>
        /// Throws if there is no copy to open, or if opening fails. A copy that cannot be replaced, as when
        /// a viewer holds it, is opened as it is, and the failure is logged.
        /// </summary>
        public void Open(string language)
        {
            var path = PathFor(language);
            try
            {
                Write(NameFor(language), path);
            }
            catch (Exception e) when ((e is IOException || e is UnauthorizedAccessException) && File.Exists(path))
            {
                log?.Error("Could not write the guide, so the copy already there is opened.", e);
            }

            open(path);
        }

        private static string NameFor(string language) => language == "spa" ? "guide-spa.pdf" : "guide-eng.pdf";

        private void Write(string name, string path)
        {
            using var stream = typeof(GuideOpener).Assembly.GetManifestResourceStream(name)
                ?? throw new FileNotFoundException("The embedded guide is missing.", name);
            Directory.CreateDirectory(folder);
            // In one step, so that a failed write never leaves a damaged PDF to be opened.
            FileSwap.Replace(path, stream.CopyTo);
        }
    }
}
