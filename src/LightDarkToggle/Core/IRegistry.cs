// Written by Claude (Claude Sonnet 5.6) on 28 Dec, 2026, for Alex Larkin.
// Copyright © 2026 SIL Global
// SPDX-License-Identifier: MIT

using Microsoft.Win32;

namespace LightDarkToggle.Core
{
    /// <summary>One registry value with its kind: an int, long, string, byte[] and so on.</summary>
    public sealed class RegistryEntry
    {
        public RegistryEntry(object value, RegistryValueKind kind)
        {
            Value = value;
            Kind = kind;
        }

        public object Value { get; }

        public RegistryValueKind Kind { get; }

        /// <summary>A DWORD from all 32 bits; .NET wants them as a signed number.</summary>
        public static RegistryEntry DWord(uint value) =>
            new RegistryEntry(unchecked((int)value), RegistryValueKind.DWord);

        /// <summary>The bits of a DWORD or QWORD color or flag; null for any other kind.</summary>
        public uint? AsNumber() => Value switch
        {
            int number => unchecked((uint)number),
            long number => unchecked((uint)number),
            _ => null,
        };
    }

    /// <summary>The current user's registry. Keys are relative to HKCU.</summary>
    public interface IRegistry
    {
        /// <summary>Null if the key or the value is missing.</summary>
        RegistryEntry? Get(string key, string name);

        /// <summary>Creates the key if needed.</summary>
        void Set(string key, string name, RegistryEntry entry);

        /// <summary>Does nothing if the value is missing.</summary>
        void DeleteValue(string key, string name);

        /// <summary>Deletes the key and its subkeys. Does nothing if it is missing.</summary>
        void DeleteKey(string key);
    }
}
