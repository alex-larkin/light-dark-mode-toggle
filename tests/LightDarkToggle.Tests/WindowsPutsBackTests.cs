// Written by Claude (Claude Sonnet 5.6) on 29 Dec, 2026, for Alex Larkin.
// Copyright © 2026 SIL Global
// SPDX-License-Identifier: MIT

using System.IO;
using LightDarkToggle.Core;
using LightDarkToggle.Tests.Fakes;
using LightDarkToggle.UI;
using Xunit;
using static LightDarkToggle.Tests.Fakes.FakeWindows;
using static LightDarkToggle.Tests.InstallSandbox;

namespace LightDarkToggle.Tests
{
    /// <summary>
    /// A theme value read back just after the app wrote theme values may be the old one. The original
    /// color must survive that. Settle stands for the time between two things a person does.
    /// </summary>
    public class WindowsPutsBackTests
    {
        private static readonly Rgb RedColor = InstallSandbox.Red;
        private static readonly Rgb BlueColor = InstallSandbox.Blue;
        private static readonly Rgb GreenColor = InstallSandbox.Green;

        [Fact]
        public void Try_try_close() => Run(box =>
        {
            var model = Model(box);
            box.Windows.Registry.PutsOldAccentBack = true;
            model.PickColor(BlueColor);

            Then(box, model.TryIt);
            AssertBackupHoldsRed(box);
            Then(box, model.TryIt);
            AssertBackupHoldsRed(box);
            Then(box, model.Closing);

            AssertRed(box);
        });

        [Fact]
        public void Try_try_the_Windows_color_close() => Run(box =>
        {
            var model = Model(box);
            box.Windows.Registry.PutsOldAccentBack = true;
            model.PickColor(BlueColor);
            Then(box, model.TryIt);
            model.UseWindowsColor();

            Then(box, model.TryIt);

            AssertRed(box);
            Then(box, model.Closing);
            AssertRed(box);
        });

        [Fact]
        public void Try_install_uninstall() => Run(box =>
        {
            var model = Model(box);
            box.Windows.Registry.PutsOldAccentBack = true;
            model.PickColor(BlueColor);
            Then(box, model.TryIt);

            Then(box, () => Assert.True(model.Primary()));
            AssertBackupHoldsRed(box);
            Then(box, () => box.Installer().Uninstall());

            AssertRed(box);
        });

        [Fact]
        public void Try_save_the_Windows_color() => Run(box =>
        {
            Install(box, GreenColor);
            var model = Model(box);
            box.Windows.Registry.PutsOldAccentBack = true;
            model.PickColor(BlueColor);
            Then(box, model.TryIt);
            model.UseWindowsColor();

            Then(box, () => Assert.True(model.Primary()));

            AssertRed(box);
            AssertBackupHoldsRed(box);
            Assert.Equal(RedColor, model.ShownColor);
        });

        // The icon fails before the theme is touched, and the palette partway through changing it.
        [Theory]
        [InlineData(false)]
        [InlineData(true)]
        public void Try_failed_install_close(bool themeFails) => Run(box =>
        {
            var model = Model(box);
            box.Windows.Registry.PutsOldAccentBack = true;
            model.PickColor(BlueColor);
            Then(box, model.TryIt);
            box.Shortcuts.ReadFails = !themeFails;
            var menuColors = 0;
            box.Windows.Registry.Writing = (key, name) =>
            {
                // The first write puts the tried color back; the second is the install's own.
                if (themeFails && name == "AccentColorMenu" && ++menuColors == 2)
                {
                    throw new IOException("Fake failure");
                }
            };

            Then(box, () => Assert.False(model.Primary()));
            // A failure before the theme writes leaves the tried color for closing to put back.
            if (themeFails)
            {
                AssertRed(box);
            }

            AssertBackupHoldsRed(box);
            Then(box, model.Closing);

            AssertRed(box);
        });

        [Fact]
        public void A_try_that_fails_halfway_then_try_close() => Run(box =>
        {
            var model = Model(box);
            box.Windows.Registry.PutsOldAccentBack = true;
            model.PickColor(BlueColor);
            box.Windows.Registry.Writing = (key, name) =>
            {
                if (name == "AccentPalette")
                {
                    throw new IOException("Fake failure");
                }
            };
            Then(box, model.TryIt);
            box.Windows.Registry.Writing = null;

            Then(box, model.TryIt);
            AssertBackupHoldsRed(box);
            Then(box, model.Closing);

            AssertRed(box);
        });

        [Fact]
        public void Toggle_then_uninstall() => Run(box =>
        {
            Install(box, BlueColor);
            box.Windows.Registry.PutsOldAccentBack = true;

            Then(box, () => ToggleCommand.Run(
                box.Windows.Theme, box.Windows.Applier, box.Paths.SettingsPath, box.Log));
            AssertBackupHoldsRed(box);
            Then(box, () => box.Installer().Uninstall());

            AssertRed(box);
        });

        // From here on, nothing settles between two actions, as after a double-click.
        [Fact]
        public void Quick_try_try_close() => Quick((box, model) =>
        {
            model.TryIt();
            model.TryIt();
            model.Closing();
        });

        [Fact]
        public void Quick_try_try_try_close() => Quick((box, model) =>
        {
            model.TryIt();
            model.TryIt();
            model.TryIt();
            model.Closing();
        });

        [Fact]
        public void Quick_try_close() => Quick((box, model) =>
        {
            model.TryIt();
            model.Closing();
        });

        [Fact]
        public void Quick_try_another_color_close() => Quick((box, model) =>
        {
            model.TryIt();
            model.PickColor(GreenColor);
            model.TryIt();
            model.Closing();
        });

        [Fact]
        public void Quick_try_the_Windows_color_close() => Quick((box, model) =>
        {
            model.TryIt();
            model.UseWindowsColor();
            model.TryIt();

            // Looked at before closing, which would put the colors back whatever this try had done.
            box.Windows.Registry.Settle();
            AssertRed(box);
            Assert.Equal(FakeWindows.Red, box.Windows.Store.Load()?[ThemeKeys.AccentColorMenu]?.Value);
            model.Closing();
        });

        // Uninstalling is another process, started long after.
        [Fact]
        public void Quick_try_install_then_uninstall() => Quick((box, model) =>
        {
            model.TryIt();
            Assert.True(model.Primary());
            AssertBackupHoldsRed(box);
            box.Windows.Registry.Settle();
            box.Installer().Uninstall();
        });

        private static void Quick(System.Action<InstallSandbox, SetupViewModel> actions) => Run(box =>
        {
            var model = Model(box);
            box.Windows.Registry.PutsOldAccentBack = true;
            model.PickColor(BlueColor);

            actions(box, model);

            box.Windows.Registry.Settle();
            AssertRed(box);
        });

        private static void Then(InstallSandbox box, System.Action action)
        {
            action();
            box.Windows.Registry.Settle();
        }

        private static void AssertRed(InstallSandbox box)
        {
            Assert.Equal(FakeWindows.Red, box.Windows.Registry.Value(Dwm, "AccentColor"));
            Assert.Equal(FakeWindows.Red, box.Windows.Registry.Value(Accent, "AccentColorMenu"));
            Assert.Equal(WindowsPalette(), box.Windows.Registry.Value(Accent, "AccentPalette"));
            Assert.Equal(0xFF2311E8L, box.Windows.Registry.Value(Dwm, "AccentColorInactive"));
            Assert.Equal(0x00112233, box.Windows.Registry.Value(Accent, "StartColorMenu"));
        }

        private static void AssertBackupHoldsRed(InstallSandbox box) =>
            Assert.Equal(FakeWindows.Red, box.Windows.Store.Load()?[ThemeKeys.AccentColor]?.Value);

        private static SetupViewModel Model(InstallSandbox box) => new SetupViewModel(
            box.Installer(), new FakeHotKeyProbe(), box.Paths, box.Windows.Theme, box.Windows.Store, Running,
            box.Source, box.Log);

        private static void Install(InstallSandbox box, Rgb color) =>
            box.Installer().Install(box.Source, Chosen(color), HotKey.Default);
    }
}
