// Written by Claude (Claude Sonnet 5.6) on 28 Dec, 2026, for Alex Larkin.
// Copyright © 2026 SIL Global
// SPDX-License-Identifier: MIT

using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using LightDarkToggle.Core;
using Microsoft.Win32;

namespace LightDarkToggle.Tests.Fakes
{
    /// <summary>HKCU in memory. Like .NET, it rejects a value that does not suit its kind.</summary>
    public sealed class FakeRegistry : IRegistry
    {
        private readonly Dictionary<(string Key, string Name), RegistryEntry> values =
            new Dictionary<(string Key, string Name), RegistryEntry>();

        /// <summary>Any access to this key throws.</summary>
        public string? FailingKey { get; set; }

        /// <summary>Runs before each write or delete.</summary>
        public Action<string, string>? Writing { get; set; }

        /// <summary>
        /// Acts like Windows 11, which puts the old accent back for a moment after the accent is written:
        /// from then until <see cref="Settle"/>, reading it gives the value from before the write.
        /// </summary>
        public bool PutsOldAccentBack { get; set; }

        private bool unsettled;
        private RegistryEntry? old;

        /// <summary>The moment is over, as it is by the time a person does something next.</summary>
        public void Settle() => unsettled = false;

        public RegistryEntry? Get(string key, string name)
        {
            Check(key);
            if (unsettled && IsAccent(key, name))
            {
                return old;
            }

            return values.TryGetValue((key, name), out var entry) ? entry : null;
        }

        public void Set(string key, string name, RegistryEntry entry)
        {
            Check(key);
            var suits = entry.Kind switch
            {
                RegistryValueKind.DWord => entry.Value is int,
                RegistryValueKind.QWord => entry.Value is long,
                RegistryValueKind.Binary => entry.Value is byte[],
                RegistryValueKind.String => entry.Value is string,
                _ => false,
            };
            if (!suits)
            {
                throw new ArgumentException($"{entry.Value.GetType().Name} does not suit {entry.Kind}.");
            }

            Writing?.Invoke(key, name);
            Unsettle(key, name);
            values[(key, name)] = entry;
        }

        public void DeleteValue(string key, string name)
        {
            Check(key);
            Writing?.Invoke(key, name);
            Unsettle(key, name);
            values.Remove((key, name));
        }

        public void DeleteKey(string key)
        {
            Check(key);
            foreach (var pair in values.Keys.Where(k => k.Key == key || k.Key.StartsWith(key + "\\", StringComparison.Ordinal)).ToList())
            {
                values.Remove(pair);
            }
        }

        public object? Value(string key, string name) => Get(key, name)?.Value;

        /// <summary>Every value as text, sorted, to compare the whole registry at two moments.</summary>
        public IReadOnlyList<string> Dump() => values
            .Select(v => $"{v.Key.Key}\\{v.Key.Name} {v.Value.Kind} {Show(v.Value.Value)}")
            .OrderBy(line => line, StringComparer.Ordinal)
            .ToList();

        private static string Show(object value) =>
            value is byte[] bytes ? BitConverter.ToString(bytes) : value.ToString()!;

        private static bool IsAccent(string key, string name) => key == FakeWindows.Dwm && name == "AccentColor";

        private void Unsettle(string key, string name)
        {
            if (PutsOldAccentBack && IsAccent(key, name))
            {
                old = values.TryGetValue((key, name), out var before) ? before : null;
                unsettled = true;
            }
        }

        private void Check(string key)
        {
            if (key == FailingKey)
            {
                throw new IOException("Fake failure on " + key);
            }
        }
    }
}
