// Written by Claude (Claude Sonnet 5.6) on 28 Dec, 2026, for Alex Larkin.
// Copyright © 2026 SIL Global
// SPDX-License-Identifier: MIT

using System;
using System.Runtime.InteropServices;
using LightDarkToggle.Core;

namespace LightDarkToggle.Platform
{
    internal sealed class SettingsBroadcaster : IBroadcaster
    {
        private static readonly IntPtr EveryWindow = new IntPtr(0xFFFF); // HWND_BROADCAST
        private const uint SettingChange = 0x001A; // WM_SETTINGCHANGE
        private const uint AbortIfHung = 0x0002; // SMTO_ABORTIFHUNG
        private const uint TimeoutMilliseconds = 1000;

        public void ThemeChanged() =>
            // A window that does not answer in time only misses the refresh, so the result is ignored.
            SendMessageTimeout(
                EveryWindow, SettingChange, UIntPtr.Zero, "ImmersiveColorSet", AbortIfHung, TimeoutMilliseconds, out _);

        [DllImport("user32.dll", EntryPoint = "SendMessageTimeoutW", CharSet = CharSet.Unicode)]
        private static extern IntPtr SendMessageTimeout(
            IntPtr window, uint message, UIntPtr wParam, string lParam, uint flags, uint timeout, out UIntPtr result);
    }
}
