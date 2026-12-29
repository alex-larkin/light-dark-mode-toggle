// Written by Claude (Claude Sonnet 5.6) on 28 Dec, 2026, for Alex Larkin.
// Copyright © 2026 SIL Global
// SPDX-License-Identifier: MIT

namespace LightDarkToggle.Core
{
    public interface IBroadcaster
    {
        /// <summary>Tells running programs to reread the theme.</summary>
        void ThemeChanged();
    }
}
