// Written by Claude (Claude Sonnet 5.6) on 29 Dec, 2026, for Alex Larkin.
// Copyright © 2026 SIL Global
// SPDX-License-Identifier: MIT

using System;
using System.IO;
using LightDarkToggle.Platform;
using Xunit;
using static LightDarkToggle.Tests.TestSupport;

namespace LightDarkToggle.Tests
{
    public class FileLogTests
    {
        [Fact]
        public void Writes_to_the_location_it_is_given() => InTemporaryFolder(folder =>
        {
            var path = Path.Combine(folder, "data", "log.txt");

            FileLog.At(() => path).Error("something happened");

            Assert.Contains("something happened", File.ReadAllText(path));
        });

        [Fact]
        public void Without_a_location_it_does_nothing()
        {
            var log = FileLog.At(() => throw new DirectoryNotFoundException("no folder"));

            Assert.Null(Record.Exception(() => log.Error("lost", new InvalidOperationException())));
        }
    }
}
