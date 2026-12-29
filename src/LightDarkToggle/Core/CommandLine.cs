// Written by Claude (Claude Sonnet 5.6) on 29 Dec, 2026, for Alex Larkin.
// Copyright © 2026 SIL Global
// SPDX-License-Identifier: MIT

using System.Globalization;

namespace LightDarkToggle.Core
{
    public enum CommandKind
    {
        Window,
        Toggle,
        Install,
        Uninstall,
        FinishUninstall,
        Unknown,
    }

    /// <summary>What the arguments ask for. Only the exact forms are accepted.</summary>
    public sealed class CommandLine
    {
        private CommandLine(CommandKind kind, bool quiet = false, int processId = 0)
        {
            Kind = kind;
            Quiet = quiet;
            ProcessId = processId;
        }

        public CommandKind Kind { get; }

        public bool Quiet { get; }

        /// <summary>The process to wait for before finishing an uninstall.</summary>
        public int ProcessId { get; }

        public static CommandLine Parse(string[] args)
        {
            switch (string.Join(" ", args))
            {
                case "":
                case "--settings":
                    return new CommandLine(CommandKind.Window);
                case "--toggle":
                    return new CommandLine(CommandKind.Toggle);
                case "--install --quiet":
                    return new CommandLine(CommandKind.Install, quiet: true);
                case "--uninstall":
                    return new CommandLine(CommandKind.Uninstall);
                case "--uninstall --quiet":
                    return new CommandLine(CommandKind.Uninstall, quiet: true);
            }

            var quiet = args.Length == 3 && args[2] == "--quiet";
            if ((args.Length == 2 || quiet)
                && args[0] == "--finish-uninstall"
                && int.TryParse(args[1], NumberStyles.None, CultureInfo.InvariantCulture, out var processId))
            {
                return new CommandLine(CommandKind.FinishUninstall, quiet, processId);
            }

            return new CommandLine(CommandKind.Unknown);
        }
    }
}
