// Written by Claude (Claude Sonnet 5.6) on 28 Dec, 2026, for Alex Larkin.
// Copyright © 2026 SIL Global
// SPDX-License-Identifier: MIT

using LightDarkToggle.Core;
using Xunit;

namespace LightDarkToggle.Tests
{
    public class RgbTests
    {
        [Fact]
        public void Converts_windows_color_number()
        {
            Assert.Equal("#E81123", Rgb.FromAbgr(4280488424).ToHex());
            Assert.Equal(4280488424u, new Rgb(0xE8, 0x11, 0x23).ToAbgr());
        }

        [Theory]
        [InlineData("#E81123")]
        [InlineData("e81123")]
        [InlineData("4280488424")]
        public void Parses_accepted_color_forms(string s)
        {
            Assert.True(Rgb.TryParse(s, out var c));
            Assert.Equal("#E81123", c.ToHex());
        }

        [Fact]
        public void Six_digits_are_hex_not_a_color_number()
        {
            Assert.True(Rgb.TryParse("112233", out var c));
            Assert.Equal(new Rgb(0x11, 0x22, 0x33), c);
        }

        [Theory]
        [InlineData("#E8112")]
        [InlineData("#E811234")]
        [InlineData("#4280488424")]
        [InlineData("red")]
        [InlineData("0")]
        [InlineData("")]
        [InlineData("E8112G")]
        [InlineData(" E8112")]
        [InlineData("-4280488")]
        [InlineData("4294967296")]
        public void Rejects_bad_colors(string s) => Assert.False(Rgb.TryParse(s, out _));

        [Fact]
        public void Compares_by_value()
        {
            Assert.True(new Rgb(1, 2, 3) == new Rgb(1, 2, 3));
            Assert.True(new Rgb(1, 2, 3) != new Rgb(3, 2, 1));
            Assert.Equal(new Rgb(1, 2, 3).GetHashCode(), new Rgb(1, 2, 3).GetHashCode());
        }
    }
}
