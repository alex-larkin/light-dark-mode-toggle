// Written by Claude (Claude Sonnet 5.6) on 28 Dec, 2026, for Alex Larkin.
// Copyright © 2026 SIL Global
// SPDX-License-Identifier: MIT

using System;

namespace LightDarkToggle.Core
{
    public interface ILog
    {
        /// <summary>Records a problem. Never throws.</summary>
        void Error(string message, Exception? e = null);
    }
}
