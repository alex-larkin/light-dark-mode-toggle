// Written by Claude (Claude Sonnet 5.6) on 28 Dec, 2026, for Alex Larkin.
// Copyright © 2026 SIL Global
// SPDX-License-Identifier: MIT

using System;
using LightDarkToggle.Core;
using Xunit;

namespace LightDarkToggle.Tests
{
    public class AccentShadesTests
    {
        [Fact]
        public void Shades_match_windows_blue_closely()
        {
            var windows = new[] { "A6D8FF", "76B9ED", "429CE3", "0078D7", "005A9E", "004275", "002642" };
            var p = AccentShades.PaletteFor(new Rgb(0x00, 0x78, 0xD7));

            Assert.Equal(32, p.Length);
            Assert.Equal("#0078D7", AccentShades.ShadeAt(p, 3).ToHex());
            for (var i = 0; i < windows.Length; i++)
            {
                Assert.True(Rgb.TryParse(windows[i], out var expected));
                var actual = AccentShades.ShadeAt(p, i);
                Assert.InRange(Math.Abs(actual.R - expected.R), 0, 16);
                Assert.InRange(Math.Abs(actual.G - expected.G), 0, 16);
                Assert.InRange(Math.Abs(actual.B - expected.B), 0, 16);
            }

            for (var i = 3; i < p.Length; i += 4)
            {
                Assert.Equal(0, p[i]);
            }
        }

        [Fact]
        public void Last_shade_is_the_fixed_orange() =>
            Assert.Equal("#F7630C", AccentShades.ShadeAt(AccentShades.PaletteFor(new Rgb(1, 2, 3)), 7).ToHex());
    }
}
