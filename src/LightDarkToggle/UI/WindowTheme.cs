// Written by Claude (Claude Sonnet 5.6) on 29 Dec, 2026, for Alex Larkin.
// Copyright © 2026 SIL Global
// SPDX-License-Identifier: MIT

using System;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;

namespace LightDarkToggle.UI
{
    /// <summary>Keeps a window in the Windows light or dark mode, also while it is open.</summary>
    public static class WindowTheme
    {
        private const int SettingChange = 0x001A; // WM_SETTINGCHANGE
        private const int DarkTitleBar = 20; // DWMWA_USE_IMMERSIVE_DARK_MODE

        /// <param name="isDark">Asked now, and again whenever Windows says its colors changed.</param>
        public static void Follow(Window window, Func<bool> isDark)
        {
            void Apply()
            {
                var dark = isDark();
                var colors = (ResourceDictionary)Application.LoadComponent(new Uri(
                    $"/LightDarkModeToggle;component/UI/Theme.{(dark ? "Dark" : "Light")}.xaml", UriKind.Relative));
                var dictionaries = window.Resources.MergedDictionaries;
                dictionaries.Clear();
                dictionaries.Add(colors);

                var handle = new WindowInteropHelper(window).Handle;
                if (handle != IntPtr.Zero)
                {
                    var value = dark ? 1 : 0;
                    // Not fatal: the title bar then stays as it is.
                    DwmSetWindowAttribute(handle, DarkTitleBar, ref value, sizeof(int));
                }
            }

            Apply();
            window.SourceInitialized += (_, __) =>
            {
                Apply();
                HwndSource.FromHwnd(new WindowInteropHelper(window).Handle).AddHook(
                    (IntPtr handle, int message, IntPtr wParam, IntPtr lParam, ref bool handled) =>
                    {
                        if (message == SettingChange && lParam != IntPtr.Zero
                            && Marshal.PtrToStringUni(lParam) == "ImmersiveColorSet")
                        {
                            Apply();
                        }

                        return IntPtr.Zero;
                    });
            };
        }

        [DllImport("dwmapi.dll")]
        private static extern int DwmSetWindowAttribute(IntPtr window, int attribute, ref int value, int size);
    }
}
