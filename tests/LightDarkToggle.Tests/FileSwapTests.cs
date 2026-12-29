// Written by Claude (Claude Sonnet 5.6) on 29 Dec, 2026, for Alex Larkin.
// Copyright © 2026 SIL Global
// SPDX-License-Identifier: MIT

using System;
using System.IO;
using LightDarkToggle.Core;
using Xunit;
using static LightDarkToggle.Tests.TestSupport;

namespace LightDarkToggle.Tests
{
    public class FileSwapTests
    {
        [Fact]
        public void A_temporary_file_that_cannot_be_deleted_does_not_hide_the_first_error() =>
            InTemporaryFolder(folder =>
            {
                var path = Path.Combine(folder, "a.txt");
                var temporary = path + ".tmp";
                try
                {
                    var error = Assert.Throws<InvalidOperationException>(() => FileSwap.Replace(
                        path, stream => stream.WriteByte(1), swap: _ =>
                        {
                            File.SetAttributes(temporary, FileAttributes.ReadOnly);
                            throw new InvalidOperationException("The first error");
                        }));

                    Assert.Equal("The first error", error.Message);
                }
                finally
                {
                    File.SetAttributes(temporary, FileAttributes.Normal);
                }
            });
    }
}
