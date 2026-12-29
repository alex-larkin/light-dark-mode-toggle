// Written by Claude (Claude Sonnet 5.6) on 29 Dec, 2026, for Alex Larkin.
// Copyright © 2026 SIL Global
// SPDX-License-Identifier: MIT

using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Security;
using LightDarkToggle.Core;

namespace LightDarkToggle.Platform
{
    /// <summary>
    /// ToUnicodeEx without changing the keyboard's dead-key state: the number of characters put in the
    /// buffer, -1 for a dead key, or 0 for nothing.
    /// </summary>
    public delegate int KeyTranslator(int virtualKey, byte[] keyState, char[] buffer, IntPtr layout);

    /// <summary>Call <see cref="ShortcutUsing"/> from a single-threaded apartment.</summary>
    public sealed class HotKeyProbe : IHotKeyProbe
    {
        // Far deeper than real menus go; it only stops a folder link that points back up.
        private const int DeepestFolder = 8;

        private const uint NameSurrogate = 0x20000000; // the bit IsReparseTagNameSurrogate tests

        private const uint AltModifier = 0x1; // MOD_ALT
        private const uint CtrlModifier = 0x2; // MOD_CONTROL
        private const uint ShiftModifier = 0x4; // MOD_SHIFT
        private const int AlreadyRegistered = 1409; // ERROR_HOTKEY_ALREADY_REGISTERED
        private const int ProbeId = 1;

        private const int ShiftKey = 0x10; // VK_SHIFT
        private const int CtrlKey = 0x11; // VK_CONTROL
        private const int AltKey = 0x12; // VK_MENU
        private const byte Pressed = 0x80;
        private const uint KeepKeyboardState = 0x4; // Windows 10 1607 and later

        private readonly IReadOnlyList<string> folders;
        private readonly Func<IntPtr[]> layouts;
        private readonly KeyTranslator translate;

        public HotKeyProbe(IEnumerable<string> folders)
            : this(folders, InstalledLayouts, Translate)
        {
        }

        /// <summary>
        /// Whether a reparse point leads somewhere else, as a junction or a symbolic link does. Others, such
        /// as OneDrive folders, are folders in their own right.
        /// </summary>
        public static bool IsLink(uint reparseTag) => (reparseTag & NameSurrogate) != 0;

        /// <summary>For tests, which must not depend on the keyboards of the PC they run on.</summary>
        public HotKeyProbe(IEnumerable<string> folders, Func<IntPtr[]> layouts, KeyTranslator translate)
        {
            this.folders = folders.ToArray();
            this.layouts = layouts;
            this.translate = translate;
        }

        /// <summary>Looks in the Desktop and Start menu folders, the user's and everyone's.</summary>
        public static HotKeyProbe ForCurrentUser() => new HotKeyProbe(new[]
        {
            Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory),
            Environment.GetFolderPath(Environment.SpecialFolder.CommonDesktopDirectory),
            Environment.GetFolderPath(Environment.SpecialFolder.StartMenu),
            Environment.GetFolderPath(Environment.SpecialFolder.CommonStartMenu),
        });

        public string? ShortcutUsing(HotKey key, IEnumerable<string> ignorePaths)
        {
            var ignored = new HashSet<string>(ignorePaths.Select(Path.GetFullPath), StringComparer.OrdinalIgnoreCase);
            var shortcuts = new ShellShortcuts();
            var wanted = key.ToShellValue();

            // An empty name is a folder Windows does not have.
            foreach (var folder in folders.Where(folder => folder.Length > 0))
            {
                foreach (var file in ShortcutsIn(folder, 0))
                {
                    if (!ignored.Contains(Path.GetFullPath(file)) && shortcuts.ReadShellHotKey(file) == wanted)
                    {
                        return Path.GetFileNameWithoutExtension(file);
                    }
                }
            }

            return null;
        }

        public bool IsRegisteredElsewhere(HotKey key)
        {
            var modifiers = (key.Alt ? AltModifier : 0)
                | (key.Ctrl ? CtrlModifier : 0)
                | (key.Shift ? ShiftModifier : 0);
            if (RegisterHotKey(IntPtr.Zero, ProbeId, modifiers, key.VirtualKey))
            {
                UnregisterHotKey(IntPtr.Zero, ProbeId);
                return false;
            }

            return Marshal.GetLastWin32Error() == AlreadyRegistered;
        }

        public char? CharacterTypedBy(HotKey key)
        {
            // Ctrl+Alt is AltGr on many layouts; no other combination types a character.
            if (!key.Ctrl || !key.Alt)
            {
                return null;
            }

            var state = new byte[256];
            state[CtrlKey] = Pressed;
            state[AltKey] = Pressed;
            state[ShiftKey] = key.Shift ? Pressed : (byte)0;

            foreach (var layout in layouts())
            {
                var buffer = new char[8];
                // A dead key (-1) counts: the shortcut would take that away too.
                if (translate(key.VirtualKey, state, buffer, layout) != 0 && !char.IsControl(buffer[0]))
                {
                    return buffer[0];
                }
            }

            return null;
        }

        // A folder that cannot be listed is passed over, and the rest are still searched.
        private static IEnumerable<string> ShortcutsIn(string folder, int depth)
        {
            foreach (var file in List(() => Directory.GetFiles(folder, "*.lnk")))
            {
                // The pattern also matches longer extensions, such as .lnkx.
                if (file.EndsWith(".lnk", StringComparison.OrdinalIgnoreCase))
                {
                    yield return file;
                }
            }

            if (depth == DeepestFolder)
            {
                yield break;
            }

            // A link could lead to a very large folder, so that the search looks like a hang.
            foreach (var child in List(() => Directory.GetDirectories(folder)).Where(child => !IsLinkedFolder(child)))
            {
                foreach (var file in ShortcutsIn(child, depth + 1))
                {
                    yield return file;
                }
            }
        }

        // The tag of a reparse point is only given when the folder's parent is asked about it.
        private static bool IsLinkedFolder(string folder)
        {
            var search = FindFirstFile(folder, out var found);
            if (search == new IntPtr(-1)) // INVALID_HANDLE_VALUE
            {
                return false;
            }

            FindClose(search);
            return (found.Attributes & (uint)FileAttributes.ReparsePoint) != 0 && IsLink(found.ReparseTag);
        }

        private static string[] List(Func<string[]> list)
        {
            try
            {
                return list();
            }
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException || e is SecurityException)
            {
                return new string[0];
            }
        }

        private static IntPtr[] InstalledLayouts()
        {
            var installed = new IntPtr[GetKeyboardLayoutList(0, null)];
            var count = GetKeyboardLayoutList(installed.Length, installed);
            return installed.Take(count).ToArray();
        }

        private static int Translate(int virtualKey, byte[] keyState, char[] buffer, IntPtr layout)
        {
            var scanCode = MapVirtualKeyEx((uint)virtualKey, 0, layout); // MAPVK_VK_TO_VSC
            return ToUnicodeEx(
                (uint)virtualKey, scanCode, keyState, buffer, buffer.Length, KeepKeyboardState, layout);
        }

        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
        private struct FindData // WIN32_FIND_DATAW
        {
            public uint Attributes;
            public System.Runtime.InteropServices.ComTypes.FILETIME Created;
            public System.Runtime.InteropServices.ComTypes.FILETIME Accessed;
            public System.Runtime.InteropServices.ComTypes.FILETIME Written;
            public uint SizeHigh;
            public uint SizeLow;
            public uint ReparseTag;
            public uint Reserved;

            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 260)]
            public string Name;

            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 14)]
            public string ShortName;
        }

        [DllImport("kernel32.dll", EntryPoint = "FindFirstFileW", CharSet = CharSet.Unicode)]
        private static extern IntPtr FindFirstFile(string path, out FindData found);

        [DllImport("kernel32.dll")]
        private static extern bool FindClose(IntPtr search);

        [DllImport("user32.dll", SetLastError = true)]
        private static extern bool RegisterHotKey(IntPtr window, int id, uint modifiers, uint virtualKey);

        [DllImport("user32.dll")]
        private static extern bool UnregisterHotKey(IntPtr window, int id);

        [DllImport("user32.dll")]
        private static extern int GetKeyboardLayoutList(int length, [Out] IntPtr[]? layouts);

        [DllImport("user32.dll", EntryPoint = "MapVirtualKeyExW")]
        private static extern uint MapVirtualKeyEx(uint code, uint mapType, IntPtr layout);

        [DllImport("user32.dll", CharSet = CharSet.Unicode)]
        private static extern int ToUnicodeEx(
            uint virtualKey, uint scanCode, byte[] keyState, [Out] char[] buffer, int length, uint flags,
            IntPtr layout);
    }
}
