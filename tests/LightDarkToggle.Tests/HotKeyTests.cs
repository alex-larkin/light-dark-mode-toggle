// Written by Claude (Claude Sonnet 5.6) on 29 Dec, 2026, for Alex Larkin.
// Copyright © 2026 SIL Global
// SPDX-License-Identifier: MIT

using LightDarkToggle.Core;
using Xunit;

namespace LightDarkToggle.Tests
{
    public class HotKeyTests
    {
        [Fact]
        public void Default_is_ctrl_alt_d()
        {
            Assert.Equal("Ctrl + Alt + D", HotKey.Default.Display);
            Assert.Equal(0x0644, HotKey.Default.ToShellValue());
        }

        [Theory]
        [InlineData(true, true, false, 0x44, true)] // Ctrl+Alt+D
        [InlineData(true, false, true, 0x31, true)] // Ctrl+Shift+1
        [InlineData(true, false, false, 0x44, false)] // one modifier is too few
        [InlineData(true, true, false, 0x7B, false)] // F12 is reserved by Windows
        [InlineData(true, true, false, 0x2E, false)] // Ctrl+Alt+Delete
        [InlineData(false, true, true, 0x41, true)] // A
        [InlineData(true, true, false, 0x5A, true)] // Z
        [InlineData(true, true, false, 0x30, true)] // 0
        [InlineData(true, true, false, 0x39, true)] // 9
        [InlineData(true, true, false, 0x70, true)] // F1
        [InlineData(true, true, false, 0x7A, true)] // F11
        [InlineData(true, true, false, 0x40, false)]
        [InlineData(true, true, false, 0x5B, false)] // the Windows key
        [InlineData(true, true, false, 0x144, false)] // not a byte
        [InlineData(false, false, false, 0x44, false)]
        public void Accepts_only_safe_keys(bool ctrl, bool alt, bool shift, int vk, bool ok) =>
            Assert.Equal(ok, HotKey.TryCreate(ctrl, alt, shift, vk, out _));

        [Theory]
        [InlineData(true, true, false, 0x44, 0x0644, "Ctrl + Alt + D")]
        [InlineData(true, false, true, 0x31, 0x0331, "Ctrl + Shift + 1")]
        [InlineData(false, true, true, 0x70, 0x0570, "Alt + Shift + F1")]
        [InlineData(true, true, true, 0x7A, 0x077A, "Ctrl + Alt + Shift + F11")]
        public void Converts_to_and_from_the_shell_value(
            bool ctrl, bool alt, bool shift, int vk, int shellValue, string display)
        {
            Assert.True(HotKey.TryCreate(ctrl, alt, shift, vk, out var key));
            Assert.Equal((ushort)shellValue, key.ToShellValue());
            Assert.Equal(display, key.Display);

            var read = HotKey.FromShellValue((ushort)shellValue)!.Value;

            Assert.Equal(ctrl, read.Ctrl);
            Assert.Equal(alt, read.Alt);
            Assert.Equal(shift, read.Shift);
            Assert.Equal((byte)vk, read.VirtualKey);
        }

        [Theory]
        [InlineData(0x0000)] // no key
        [InlineData(0x0244)] // Ctrl+D
        [InlineData(0x067B)] // Ctrl+Alt+F12
        [InlineData(0x0E44)] // the extended-key flag
        public void Ignores_shell_values_it_would_not_create(int shellValue) =>
            Assert.Null(HotKey.FromShellValue((ushort)shellValue));
    }
}
