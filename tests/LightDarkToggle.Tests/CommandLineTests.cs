// Written by Claude (Claude Sonnet 5.6) on 29 Dec, 2026, for Alex Larkin.
// Copyright © 2026 SIL Global
// SPDX-License-Identifier: MIT

using LightDarkToggle.Core;
using Xunit;

namespace LightDarkToggle.Tests
{
    public class CommandLineTests
    {
        [Theory]
        [InlineData("", CommandKind.Window, false, 0)]
        [InlineData("--settings", CommandKind.Window, false, 0)]
        [InlineData("--toggle", CommandKind.Toggle, false, 0)]
        [InlineData("--install --quiet", CommandKind.Install, true, 0)]
        [InlineData("--uninstall", CommandKind.Uninstall, false, 0)]
        [InlineData("--uninstall --quiet", CommandKind.Uninstall, true, 0)]
        [InlineData("--finish-uninstall 1234", CommandKind.FinishUninstall, false, 1234)]
        [InlineData("--finish-uninstall 1234 --quiet", CommandKind.FinishUninstall, true, 1234)]
        [InlineData("--install", CommandKind.Unknown, false, 0)]
        [InlineData("--finish-uninstall", CommandKind.Unknown, false, 0)]
        [InlineData("--finish-uninstall C:\\x", CommandKind.Unknown, false, 0)]
        [InlineData("--finish-uninstall -1", CommandKind.Unknown, false, 0)]
        [InlineData("--toggle --quiet", CommandKind.Unknown, false, 0)]
        [InlineData("--Uninstall", CommandKind.Unknown, false, 0)]
        [InlineData("--help", CommandKind.Unknown, false, 0)]
        public void Reads_the_arguments(string line, CommandKind kind, bool quiet, int processId)
        {
            var command = CommandLine.Parse(line.Length == 0 ? new string[0] : line.Split(' '));

            Assert.Equal(kind, command.Kind);
            Assert.Equal(quiet, command.Quiet);
            Assert.Equal(processId, command.ProcessId);
        }
    }
}
