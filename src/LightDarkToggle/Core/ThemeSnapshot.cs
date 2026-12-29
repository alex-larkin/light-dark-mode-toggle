// Written by Claude (Claude Sonnet 5.6) on 28 Dec, 2026, for Alex Larkin.
// Copyright © 2026 SIL Global
// SPDX-License-Identifier: MIT

using System.Collections.Generic;

namespace LightDarkToggle.Core
{
    /// <summary>Every theme value at one moment; null for a value that was missing.</summary>
    public sealed class ThemeSnapshot
    {
        private readonly IReadOnlyDictionary<ThemeValue, RegistryEntry?> entries;

        public ThemeSnapshot(IReadOnlyDictionary<ThemeValue, RegistryEntry?> entries) => this.entries = entries;

        public RegistryEntry? this[ThemeValue value] => entries[value];
    }
}
