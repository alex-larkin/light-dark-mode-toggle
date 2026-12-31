// Written by Claude (Claude Sonnet 5.6) on 29 Dec, 2026, for Alex Larkin.
// Copyright © 2026 SIL Global
// SPDX-License-Identifier: MIT

using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using LightDarkToggle.Tests.Fakes;
using LightDarkToggle.UI;
using Xunit;
using static LightDarkToggle.Tests.TestSupport;

namespace LightDarkToggle.Tests
{
    /// <summary>The PDF viewer is never started: a list records what would have been opened.</summary>
    public class GuideOpenerTests
    {
        [Fact]
        public void Spanish_opens_the_spanish_guide() => InTemporaryFolder(folder =>
        {
            var opened = new List<string>();

            new GuideOpener(folder, opened.Add).Open("spa");

            Assert.Equal(Path.Combine(folder, "guide-spa.pdf"), Assert.Single(opened));
        });

        [Theory]
        [InlineData("eng")]
        [InlineData("quz")]
        [InlineData("fra")]
        public void Other_languages_open_the_english_guide(string language) => InTemporaryFolder(folder =>
        {
            var opened = new List<string>();

            new GuideOpener(folder, opened.Add).Open(language);

            Assert.Equal(Path.Combine(folder, "guide-eng.pdf"), Assert.Single(opened));
        });

        [Theory]
        [InlineData("eng")]
        [InlineData("spa")]
        public void Writes_the_embedded_pdf(string language) => InTemporaryFolder(temporary =>
        {
            // A folder that is not there yet.
            var folder = Path.Combine(temporary, "José Núñez", "LightDarkModeToggle");
            var opened = new List<string>();
            var opener = new GuideOpener(folder, opened.Add);
            Assert.False(Directory.Exists(folder));

            opener.Open(language);

            var written = File.ReadAllBytes(Assert.Single(opened));
            Assert.Equal("%PDF", Encoding.ASCII.GetString(written, 0, 4));
            Assert.Equal(Embedded($"guide-{language}.pdf"), written);
        });

        [Fact]
        public void The_two_guides_differ() => Assert.NotEqual(Embedded("guide-eng.pdf"), Embedded("guide-spa.pdf"));

        [Fact]
        public void An_older_copy_is_replaced() => InTemporaryFolder(folder =>
        {
            var path = Path.Combine(folder, "guide-eng.pdf");
            File.WriteAllText(path, "old");

            new GuideOpener(folder, _ => { }).Open("eng");

            Assert.Equal(Embedded("guide-eng.pdf"), File.ReadAllBytes(path));
        });

        [Fact]
        public void Opens_the_existing_copy_when_it_is_locked() => InTemporaryFolder(folder =>
        {
            var path = Path.Combine(folder, "guide-eng.pdf");
            File.WriteAllText(path, "open in a viewer");
            var opened = new List<string>();

            using (new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read))
            {
                new GuideOpener(folder, opened.Add).Open("eng");
            }

            Assert.Equal(path, Assert.Single(opened));
            Assert.Equal("open in a viewer", File.ReadAllText(path));
        });

        [Fact]
        public void A_failed_write_is_logged_and_leaves_the_older_copy_whole() => InTemporaryFolder(folder =>
        {
            var path = Path.Combine(folder, "guide-eng.pdf");
            File.WriteAllText(path, "older copy");
            // In the way of the temporary file the new copy is written to.
            Directory.CreateDirectory(path + ".tmp");
            var opened = new List<string>();
            var log = new FakeLog();

            new GuideOpener(folder, opened.Add, log).Open("eng");

            Assert.Equal(path, Assert.Single(opened));
            Assert.Equal("older copy", File.ReadAllText(path));
            Assert.Single(log.Errors);
        });

        [Fact]
        public void A_guide_that_cannot_be_written_is_not_opened() => InTemporaryFolder(temporary =>
        {
            // A file where the folder should be.
            var folder = Path.Combine(temporary, "blocked");
            File.WriteAllText(folder, "");
            var opened = new List<string>();

            Assert.ThrowsAny<IOException>(() => new GuideOpener(folder, opened.Add).Open("eng"));

            Assert.Empty(opened);
        });

        private static byte[] Embedded(string name)
        {
            using var stream = typeof(GuideOpener).Assembly.GetManifestResourceStream(name);
            Assert.NotNull(stream);
            using var copy = new MemoryStream();
            stream!.CopyTo(copy);
            return copy.ToArray();
        }
    }
}
