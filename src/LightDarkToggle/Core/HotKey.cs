// Written by Claude (Claude Sonnet 5.6) on 29 Dec, 2026, for Alex Larkin.
// Copyright © 2026 SIL Global
// SPDX-License-Identifier: MIT

namespace LightDarkToggle.Core
{
    /// <summary>
    /// A shortcut key for a .lnk file: a letter, a digit or F1 to F11, with at least two of Ctrl, Alt and
    /// Shift. F12 is left out because Windows reserves it.
    /// </summary>
    public readonly struct HotKey
    {
        // The modifier bits in the high byte of a shell hotkey value.
        private const int ShellShift = 1;
        private const int ShellCtrl = 2;
        private const int ShellAlt = 4;

        private const int FirstFunctionKey = 0x70; // VK_F1
        private const int LastFunctionKey = 0x7A; // VK_F11

        private HotKey(bool ctrl, bool alt, bool shift, byte virtualKey)
        {
            Ctrl = ctrl;
            Alt = alt;
            Shift = shift;
            VirtualKey = virtualKey;
        }

        public bool Ctrl { get; }

        public bool Alt { get; }

        public bool Shift { get; }

        public byte VirtualKey { get; }

        public static HotKey Default => new HotKey(ctrl: true, alt: true, shift: false, (byte)'D');

        /// <summary>As shown to people, such as "Ctrl + Alt + D".</summary>
        public string Display =>
            (Ctrl ? "Ctrl + " : "")
            + (Alt ? "Alt + " : "")
            + (Shift ? "Shift + " : "")
            + (VirtualKey >= FirstFunctionKey
                ? "F" + (VirtualKey - FirstFunctionKey + 1)
                : ((char)VirtualKey).ToString());

        public static bool TryCreate(bool ctrl, bool alt, bool shift, int virtualKey, out HotKey key)
        {
            var allowed = (virtualKey >= 'A' && virtualKey <= 'Z')
                || (virtualKey >= '0' && virtualKey <= '9')
                || (virtualKey >= FirstFunctionKey && virtualKey <= LastFunctionKey);
            var modifiers = (ctrl ? 1 : 0) + (alt ? 1 : 0) + (shift ? 1 : 0);
            if (!allowed || modifiers < 2)
            {
                key = default;
                return false;
            }

            key = new HotKey(ctrl, alt, shift, (byte)virtualKey);
            return true;
        }

        /// <summary>The value a shell link stores: the virtual key in the low byte, the modifiers above it.</summary>
        public ushort ToShellValue()
        {
            var modifiers = (Shift ? ShellShift : 0) | (Ctrl ? ShellCtrl : 0) | (Alt ? ShellAlt : 0);
            return (ushort)((modifiers << 8) | VirtualKey);
        }

        /// <summary>Null for no key (0) and for any combination that <see cref="TryCreate"/> refuses.</summary>
        public static HotKey? FromShellValue(ushort value)
        {
            var modifiers = value >> 8;
            if ((modifiers & ~(ShellShift | ShellCtrl | ShellAlt)) != 0)
            {
                return null;
            }

            return TryCreate(
                (modifiers & ShellCtrl) != 0,
                (modifiers & ShellAlt) != 0,
                (modifiers & ShellShift) != 0,
                value & 0xFF,
                out var key)
                ? key
                : (HotKey?)null;
        }
    }
}
