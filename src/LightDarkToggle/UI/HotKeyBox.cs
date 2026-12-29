// Written by Claude (Claude Sonnet 5.6) on 29 Dec, 2026, for Alex Larkin.
// Copyright © 2026 SIL Global
// SPDX-License-Identifier: MIT

using System;
using System.Windows.Controls;
using System.Windows.Input;
using LightDarkToggle.Core;

namespace LightDarkToggle.UI
{
    /// <summary>What a key press in a <see cref="HotKeyBox"/> amounts to.</summary>
    public enum HotKeyPress
    {
        /// <summary>Not a shortcut: it does what it would anywhere else.</summary>
        LeftAlone,
        Recorded,
        Refused,
    }

    /// <summary>Click it, or move to it with Tab, and press the keys for the shortcut.</summary>
    public sealed class HotKeyBox : Button
    {
        public event EventHandler<HotKey>? Recorded;

        public event EventHandler? Refused;

        /// <param name="key">The key itself, also when Windows reports it as a system key.</param>
        public static HotKeyPress Read(Key key, ModifierKeys modifiers, out HotKey? hotKey)
        {
            hotKey = null;
            var bare = modifiers == ModifierKeys.None || modifiers == ModifierKeys.Shift;
            switch (key)
            {
                case Key.LeftCtrl:
                case Key.RightCtrl:
                case Key.LeftAlt:
                case Key.RightAlt:
                case Key.LeftShift:
                case Key.RightShift:
                case Key.LWin:
                case Key.RWin:
                // So that keyboard users can move on, or close the window.
                case Key.Tab:
                case Key.Escape:
                case Key.Enter when bare:
                case Key.Space when bare:
                case Key.Left when bare:
                case Key.Right when bare:
                case Key.Up when bare:
                case Key.Down when bare:
                case Key.PageUp when bare:
                case Key.PageDown when bare:
                case Key.F4 when modifiers == ModifierKeys.Alt:
                    return HotKeyPress.LeftAlone;
            }

            if ((modifiers & ModifierKeys.Windows) == 0
                && HotKey.TryCreate(
                    (modifiers & ModifierKeys.Control) != 0,
                    (modifiers & ModifierKeys.Alt) != 0,
                    (modifiers & ModifierKeys.Shift) != 0,
                    KeyInterop.VirtualKeyFromKey(key),
                    out var created))
            {
                hotKey = created;
                return HotKeyPress.Recorded;
            }

            return HotKeyPress.Refused;
        }

        /// <summary>
        /// The key that was pressed: Alt combinations arrive as Key.System, and some keyboard layouts hide
        /// the key another way.
        /// </summary>
        public static Key Resolve(Key key, Key systemKey, Key deadCharKey, Key imeKey) =>
            key == Key.System ? systemKey
            : key == Key.DeadCharProcessed ? deadCharKey
            : key == Key.ImeProcessed ? imeKey
            : key;

        /// <summary>Takes a key press. False if it was left alone.</summary>
        public bool Press(Key key, ModifierKeys modifiers)
        {
            switch (Read(key, modifiers, out var hotKey))
            {
                case HotKeyPress.Recorded:
                    Recorded?.Invoke(this, hotKey!.Value);
                    return true;
                case HotKeyPress.Refused:
                    Refused?.Invoke(this, EventArgs.Empty);
                    return true;
                default:
                    return false;
            }
        }

        protected override void OnPreviewKeyDown(KeyEventArgs e)
        {
            var key = Resolve(e.Key, e.SystemKey, e.DeadCharProcessedKey, e.ImeProcessedKey);
            if (Press(key, Keyboard.Modifiers))
            {
                e.Handled = true;
            }
            else
            {
                base.OnPreviewKeyDown(e);
            }
        }
    }
}
