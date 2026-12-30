// Written by Claude (Claude Sonnet 5.6) on 29 Dec, 2026, for Alex Larkin.
// Copyright © 2026 SIL Global
// SPDX-License-Identifier: MIT

using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.Threading;
using System.Windows;
using System.Windows.Media;
using System.Windows.Threading;
using LightDarkToggle.Core;
using LightDarkToggle.Tests.Fakes;
using LightDarkToggle.UI;

namespace LightDarkToggle.Tests
{
    /// <summary>
    /// The setup window over fakes and a temporary folder, shown off every screen so that it never gets
    /// in anyone's way.
    /// </summary>
    internal static class WindowHarness
    {
        public const string English = "en-US";
        public const string Spanish = "es-PE";

        /// <summary>Runs on a single-threaded apartment thread, in a display language.</summary>
        public static void Run(string culture, Action<InstallSandbox> test) => TestSupport.OnStaThread(() =>
        {
            Thread.CurrentThread.CurrentUICulture = new CultureInfo(culture);
            try
            {
                InstallSandbox.Run(test);
            }
            finally
            {
                Dispatcher.CurrentDispatcher.InvokeShutdown();
            }
        });

        public static void Dark(InstallSandbox box, bool dark)
        {
            foreach (var name in new[] { "AppsUseLightTheme", "SystemUsesLightTheme" })
            {
                box.Windows.DWord(FakeWindows.Personalize, name, dark ? 0 : 1);
            }
        }

        public static SetupViewModel Model(InstallSandbox box, IHotKeyProbe? probe = null) => new SetupViewModel(
            box.Installer(), probe ?? new FakeHotKeyProbe(), box.Paths, box.Windows.Theme, box.Windows.Store,
            InstallSandbox.Running, box.Source, box.Log);

        public static void Install(InstallSandbox box, Rgb? color) =>
            box.Installer().Install(box.Source, InstallSandbox.Chosen(color), HotKey.Default);

        public static SetupWindow Show(SetupViewModel model, double workAreaHeight = 2000)
        {
            var window = new SetupWindow(model)
            {
                WorkAreaHeight = workAreaHeight,
                WindowStartupLocation = WindowStartupLocation.Manual,
                Left = -20000,
                Top = -20000,
                ShowInTaskbar = false,
                ShowActivated = false,
                // Nothing in a test may open a dialog or start a program.
                ConfirmUninstall = () => false,
                StartUninstall = () => false,
                PickCustomColor = _ => null,
                StartProgram = _ => { },
                // No real UI Automation events. A test about announcing sets its own.
                Announce = _ => { },
            };
            window.Show();
            Pump();
            return window;
        }

        /// <summary>Lets layout, bindings and everything queued happen.</summary>
        public static void Pump() =>
            Dispatcher.CurrentDispatcher.Invoke(() => { }, DispatcherPriority.ApplicationIdle);

        public static T Part<T>(SetupWindow window, string name)
            where T : FrameworkElement =>
            (T)(window.FindName(name) ?? throw new InvalidOperationException("No element named " + name));

        public static IEnumerable<T> Descendants<T>(DependencyObject parent)
            where T : DependencyObject
        {
            for (var i = 0; i < VisualTreeHelper.GetChildrenCount(parent); i++)
            {
                var child = VisualTreeHelper.GetChild(parent, i);
                if (child is T match)
                {
                    yield return match;
                }

                foreach (var deeper in Descendants<T>(child))
                {
                    yield return deeper;
                }
            }
        }

        public sealed class BindingErrors : TraceListener, IDisposable
        {
            private readonly SourceLevels previous;

            public BindingErrors()
            {
                PresentationTraceSources.Refresh();
                previous = PresentationTraceSources.DataBindingSource.Switch.Level;
                PresentationTraceSources.DataBindingSource.Listeners.Add(this);
                PresentationTraceSources.DataBindingSource.Switch.Level = SourceLevels.Warning;
            }

            public List<string> Messages { get; } = new List<string>();

            public override void Write(string message)
            {
            }

            public override void WriteLine(string message) => Messages.Add(message);

            void IDisposable.Dispose()
            {
                PresentationTraceSources.DataBindingSource.Listeners.Remove(this);
                PresentationTraceSources.DataBindingSource.Switch.Level = previous;
            }
        }
    }
}
