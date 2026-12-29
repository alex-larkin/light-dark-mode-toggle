// Written by Claude (Claude Sonnet 5.6) on 29 Dec, 2026, for Alex Larkin.
// Copyright © 2026 SIL Global
// SPDX-License-Identifier: MIT

using System;
using System.Runtime.InteropServices;

namespace LightDarkToggle.Platform
{
    internal static class ShellNotifier
    {
        private const int UpdateItem = 0x2000; // SHCNE_UPDATEITEM
        private const uint UnicodePath = 0x5; // SHCNF_PATHW

        // Only this one item is redrawn, and Windows is not waited for: SHCNF_FLUSH would wait, and
        // SHCNE_ASSOCCHANGED would redraw the whole desktop.
        public static void ItemChanged(string path) => SHChangeNotify(UpdateItem, UnicodePath, path, IntPtr.Zero);

        [DllImport("shell32.dll", CharSet = CharSet.Unicode)]
        private static extern void SHChangeNotify(int change, uint flags, string item, IntPtr unused);
    }
}
