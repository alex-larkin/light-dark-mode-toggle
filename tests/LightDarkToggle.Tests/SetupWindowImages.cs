// Written by Claude (Claude Sonnet 5.6) on 29 Dec, 2026, for Alex Larkin.
// Copyright © 2026 SIL Global
// SPDX-License-Identifier: MIT

using System;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using LightDarkToggle.Core;
using LightDarkToggle.Tests.Fakes;
using LightDarkToggle.UI;
using Xunit;
using static LightDarkToggle.Tests.WindowHarness;

namespace LightDarkToggle.Tests
{
    /// <summary>
    /// Pictures of the setup window, to look at. Written only when LIGHTDARKTOGGLE_IMAGES names a folder.
    /// They show the window's contents, without the title bar.
    /// </summary>
    [Collection("Setup window")]
    public class SetupWindowImages
    {
        private static readonly string[] Languages = { English, Spanish };

        private const string FolderVariable = "LIGHTDARKTOGGLE_IMAGES";

        /// <summary>A test that shows as skipped when there is nowhere to write the images.</summary>
        private sealed class ImagesFactAttribute : FactAttribute
        {
            public ImagesFactAttribute()
            {
                if (string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable(FolderVariable)))
                {
                    Skip = FolderVariable + " is not set.";
                }
            }
        }

        [ImagesFact]
        public void Write_images_when_asked()
        {
            var folder = Environment.GetEnvironmentVariable(FolderVariable)!;
            Directory.CreateDirectory(folder);
            foreach (var culture in Languages)
            {
                var language = culture == English ? "eng" : "spa";
                foreach (var dark in new[] { false, true })
                {
                    var theme = dark ? "dark" : "light";
                    Picture(folder, $"compact-{theme}-{language}", culture, dark);
                    Picture(
                        folder, $"keys-waiting-{theme}-{language}", culture, dark,
                        model => model.IsExpanded = true, waitForKeys: true);
                    Picture(
                        folder, $"keys-pressed-{theme}-{language}", culture, dark,
                        model => model.IsExpanded = true, waitForKeys: true, pressKeys: true);
                    Picture(folder, $"full-{theme}-{language}", culture, dark, model => model.IsExpanded = true);
                    Picture(
                        folder, $"details-{theme}-{language}", culture, dark, model => model.IsExpanded = true,
                        details: true);
                }

                Picture(folder, $"small-screen-full-{language}", culture, false, model => model.IsExpanded = true, height: 500);
                Picture(
                    folder, $"small-screen-message-{language}", culture, true,
                    model => model.IsExpanded = true, height: 500, install: true, after: model => model.Primary());
                Picture(
                    folder, $"installed-ready-{language}", culture, false, install: true, after: model => model.Primary());
            }

            Picture(folder, "yellow-accent-light-spa", Spanish, false, model =>
            {
                model.IsExpanded = true;
                model.PickColor(new Rgb(0xFF, 0xB9, 0x00));
                model.UseInLight = true;
            });
            Picture(folder, "custom-color-dark-eng", English, true, model =>
            {
                model.IsExpanded = true;
                model.PickColor(new Rgb(0x20, 0x20, 0x40));
            });
            Picture(folder, "key-problem-dark-spa", Spanish, true, model => model.IsExpanded = true, taken: true);
        }

        // Draws one state at 100% and at 200%.
        private static void Picture(
            string folder, string name, string culture, bool dark, Action<SetupViewModel>? before = null,
            double height = 2000, bool install = false, Action<SetupViewModel>? after = null, bool taken = false, bool details = false,
            bool waitForKeys = false, bool pressKeys = false) =>
            Run(culture, box =>
            {
                Dark(box, dark);
                // A PC that already shows its accent, so that the previews have it.
                box.Windows.DWord(FakeWindows.Personalize, "ColorPrevalence", 1);
                if (install)
                {
                    Install(box, InstallSandbox.Red);
                }

                var probe = new FakeHotKeyProbe { UsedBy = taken ? "Calculadora" : null, Character = taken ? '€' : (char?)null };
                var model = Model(box, probe);
                var window = Show(model, height);
                before?.Invoke(model);
                after?.Invoke(model);
                Pump();
                if (waitForKeys)
                {
                    Assert.True(Part<HotKeyBox>(window, "Keys").Focus());
                    Pump();
                }

                if (pressKeys)
                {
                    Assert.True(Part<HotKeyBox>(window, "Keys").Press(Key.J, ModifierKeys.Control | ModifierKeys.Alt));
                    Pump();
                }

                var root = (FrameworkElement)window.Content;
                if (details)
                {
                    // As the link leaves it, and then the whole list, which may not fit on a screen.
                    Part<Button>(window, "SeeDetails").RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent));
                    Pump();
                    Save(folder, name, root);
                    Save(folder, name + "-whole-list", Part<FrameworkElement>(window, "Details"));
                }
                else
                {
                    Save(folder, name, root);
                }

                window.Close();
            });

        // Through a brush, so that what is scrolled out of view is drawn too.
        private static void Save(string folder, string name, FrameworkElement element)
        {
            var size = new Size(element.ActualWidth, element.ActualHeight);
            var visual = new DrawingVisual();
            using (var drawing = visual.RenderOpen())
            {
                drawing.DrawRectangle(new VisualBrush(element), null, new Rect(size));
            }

            foreach (var scale in new[] { 1, 2 })
            {
                var bitmap = new RenderTargetBitmap(
                    (int)Math.Ceiling(size.Width * scale), (int)Math.Ceiling(size.Height * scale),
                    96 * scale, 96 * scale, PixelFormats.Pbgra32);
                bitmap.Render(name.EndsWith("-whole-list", StringComparison.Ordinal) ? visual : (Visual)element);
                var encoder = new PngBitmapEncoder();
                encoder.Frames.Add(BitmapFrame.Create(bitmap));
                using var file = File.Create(Path.Combine(folder, $"{name}-{scale * 100}.png"));
                encoder.Save(file);
            }
        }
    }
}
