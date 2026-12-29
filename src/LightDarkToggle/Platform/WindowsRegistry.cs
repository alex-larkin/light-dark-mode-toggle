// Written by Claude (Claude Sonnet 5.6) on 28 Dec, 2026, for Alex Larkin.
// Copyright © 2026 SIL Global
// SPDX-License-Identifier: MIT

using LightDarkToggle.Core;
using Microsoft.Win32;

namespace LightDarkToggle.Platform
{
    /// <summary>HKEY_CURRENT_USER. Kept too thin to need a test against the real registry.</summary>
    internal sealed class WindowsRegistry : IRegistry
    {
        public RegistryEntry? Get(string key, string name)
        {
            using var opened = Registry.CurrentUser.OpenSubKey(key);
            var value = opened?.GetValue(name, null, RegistryValueOptions.DoNotExpandEnvironmentNames);
            return value == null ? null : new RegistryEntry(value, opened!.GetValueKind(name));
        }

        public void Set(string key, string name, RegistryEntry entry)
        {
            using var opened = Registry.CurrentUser.CreateSubKey(key);
            opened.SetValue(name, entry.Value, entry.Kind);
        }

        public void DeleteValue(string key, string name)
        {
            using var opened = Registry.CurrentUser.OpenSubKey(key, writable: true);
            opened?.DeleteValue(name, throwOnMissingValue: false);
        }

        public void DeleteKey(string key) =>
            Registry.CurrentUser.DeleteSubKeyTree(key, throwOnMissingSubKey: false);
    }
}
