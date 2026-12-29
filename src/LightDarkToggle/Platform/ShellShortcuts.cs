// Written by Claude (Claude Sonnet 5.6) on 29 Dec, 2026, for Alex Larkin.
// Copyright © 2026 SIL Global
// SPDX-License-Identifier: MIT

using System;
using System.IO;
using System.Runtime.InteropServices;
using System.Runtime.InteropServices.ComTypes;
using System.Text;
using LightDarkToggle.Core;

namespace LightDarkToggle.Platform
{
    /// <summary>
    /// .lnk files through the shell's own COM interfaces. Call from a single-threaded apartment. Reading
    /// only loads the file: the link is never resolved, so Windows neither repairs it nor shows a dialog.
    /// </summary>
    public sealed class ShellShortcuts : IShortcuts
    {
        private const int ReadDenyNone = 0x40; // STGM_READ | STGM_SHARE_DENY_NONE
        private const int LongestText = 32768;

        public void Write(Shortcut s)
        {
            var link = (IShellLinkW)new ShellLink();
            try
            {
                link.SetPath(s.Target);
                link.SetArguments(s.Arguments);
                link.SetDescription(s.Description);
                link.SetIconLocation(s.IconPath, 0);
                link.SetHotkey(s.HotKey?.ToShellValue() ?? 0);
                ((IPersistFile)link).Save(s.Path, true);
            }
            finally
            {
                // The IPersistFile cast is the same wrapper, so this releases both.
                Marshal.FinalReleaseComObject(link);
            }
        }

        public Shortcut? Read(string path) => Load(path, link =>
        {
            var target = new StringBuilder(LongestText);
            var arguments = new StringBuilder(LongestText);
            var description = new StringBuilder(LongestText);
            var icon = new StringBuilder(LongestText);
            link.GetPath(target, target.Capacity, IntPtr.Zero, 0);
            link.GetArguments(arguments, arguments.Capacity);
            link.GetDescription(description, description.Capacity);
            link.GetIconLocation(icon, icon.Capacity, out _);
            link.GetHotkey(out var hotKey);

            return new Shortcut
            {
                Path = path,
                Target = target.ToString(),
                Arguments = arguments.ToString(),
                IconPath = icon.ToString(),
                Description = description.ToString(),
                HotKey = HotKey.FromShellValue(hotKey),
            };
        });

        /// <summary>The key exactly as stored; null if the file is missing or cannot be read.</summary>
        internal ushort? ReadShellHotKey(string path) => Load<ushort?>(path, link =>
        {
            link.GetHotkey(out var hotKey);
            return hotKey;
        });

        /// <summary>
        /// Whether an exception from the shell means only that this one file cannot be read. An odd .lnk can
        /// give "invalid argument".
        /// </summary>
        public static bool IsUnreadable(Exception e) =>
            e is COMException || e is IOException || e is UnauthorizedAccessException || e is ArgumentException;

        // The default of T if the file cannot be read.
        private static T? Load<T>(string path, Func<IShellLinkW, T> read)
        {
            var link = (IShellLinkW)new ShellLink();
            try
            {
                ((IPersistFile)link).Load(path, ReadDenyNone);
                return read(link);
            }
            catch (Exception e) when (IsUnreadable(e))
            {
                return default;
            }
            finally
            {
                Marshal.FinalReleaseComObject(link);
            }
        }

        [ComImport]
        [Guid("00021401-0000-0000-C000-000000000046")]
        private class ShellLink
        {
        }

        // COM calls methods by their position, so all are listed in order. Those never called have no
        // parameters.
        [ComImport]
        [Guid("000214F9-0000-0000-C000-000000000046")]
        [InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        private interface IShellLinkW
        {
            void GetPath(
                [Out, MarshalAs(UnmanagedType.LPWStr)] StringBuilder path, int length, IntPtr findData, uint flags);

            void GetIDList();

            void SetIDList();

            void GetDescription([Out, MarshalAs(UnmanagedType.LPWStr)] StringBuilder text, int length);

            void SetDescription([MarshalAs(UnmanagedType.LPWStr)] string text);

            void GetWorkingDirectory();

            void SetWorkingDirectory();

            void GetArguments([Out, MarshalAs(UnmanagedType.LPWStr)] StringBuilder arguments, int length);

            void SetArguments([MarshalAs(UnmanagedType.LPWStr)] string arguments);

            void GetHotkey(out ushort hotKey);

            void SetHotkey(ushort hotKey);

            void GetShowCmd();

            void SetShowCmd();

            void GetIconLocation(
                [Out, MarshalAs(UnmanagedType.LPWStr)] StringBuilder path, int length, out int index);

            void SetIconLocation([MarshalAs(UnmanagedType.LPWStr)] string path, int index);

            void SetRelativePath();

            void Resolve();

            void SetPath([MarshalAs(UnmanagedType.LPWStr)] string path);
        }
    }
}
