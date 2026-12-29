// Written by Claude (Claude Sonnet 5.6) on 28 Dec, 2026, for Alex Larkin.
// Copyright © 2026 SIL Global
// SPDX-License-Identifier: MIT

using System;
using System.IO;
using System.Linq;
using System.Runtime.ExceptionServices;
using System.Threading;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using LightDarkToggle.Core;
using LightDarkToggle.UI;
using Xunit;

namespace LightDarkToggle.Tests
{
    public class IconWriterTests
    {
        private static readonly Rgb Accent = new Rgb(0xE8, 0x11, 0x23);
        private static readonly Color AccentPixel = Color.FromRgb(0xE8, 0x11, 0x23);
        private static readonly Color RingPixel = Color.FromRgb(0xEC, 0xEE, 0xF1);
        private static readonly int[] Sizes = { 16, 20, 24, 32, 48, 64, 256 };

        // Points are in the 100 x 100 box of the design.
        [Theory]
        [InlineData(50, 4.5, "border")]
        [InlineData(50, 9.25, "ring")]
        [InlineData(18, 80, "accent area")]
        [InlineData(54, 46, "upper right of the sun")]
        public void Draws_opaque_parts(double x, double y, string part) => OnStaThread(() =>
        {
            var expected = part == "ring" ? RingPixel : AccentPixel;
            Assert.Equal(expected, PixelAt(IconWriter.Render(Accent, 256), x, y));
        });

        [Theory]
        [InlineData(80, 20)]
        [InlineData(46, 54)]
        [InlineData(0, 0)]
        public void Leaves_the_rest_transparent(double x, double y) => OnStaThread(() =>
            Assert.Equal(0, PixelAt(IconWriter.Render(Accent, 256), x, y).A));

        // Whole pixels, so that nothing is blurred. The sun has rays on both sides of the diagonal.
        [Theory]
        [InlineData(16, 4, 4)]
        [InlineData(20, 5, 4)]
        [InlineData(24, 6, 5)]
        public void Draws_small_sizes_on_whole_pixels(int size, int rayStart, int diagonal) => OnStaThread(() =>
        {
            var image = IconWriter.Render(Accent, size);
            var center = size / 2;
            Color At(int column, int row) => PixelAt(image, (column + 0.5) * 100 / size, (row + 0.5) * 100 / size);

            Assert.Equal(AccentPixel, At(center, 0)); // border
            Assert.Equal(RingPixel, At(center, 1));
            Assert.Equal(AccentPixel, At(center, center - rayStart - 1)); // top ray
            Assert.Equal(AccentPixel, At(center + diagonal, center - diagonal - 1)); // top right ray
            Assert.Equal(0, At(center, center + rayStart).A); // bottom ray, cut out
            Assert.Equal(AccentPixel, At(center + 1, center + rayStart)); // beside it
            Assert.Equal(0, At(center - diagonal, center + diagonal).A); // bottom left ray, cut out
        });

        [Fact]
        public void Writes_an_icon_with_a_png_image_of_each_size() => InTemporaryFolder(folder => OnStaThread(() =>
        {
            var path = Path.Combine(folder, "new", "app.ico");

            IconWriter.Write(path, Accent);

            var bytes = File.ReadAllBytes(path);
            Assert.Equal(new byte[] { 0, 0, 1, 0, 7, 0 }, bytes.Take(6));
            for (var i = 0; i < Sizes.Length; i++)
            {
                var entry = 6 + 16 * i;
                var length = BitConverter.ToInt32(bytes, entry + 8);
                var offset = BitConverter.ToInt32(bytes, entry + 12);
                using var png = new MemoryStream(bytes, offset, length);
                var image = new PngBitmapDecoder(png, BitmapCreateOptions.None, BitmapCacheOption.OnLoad).Frames[0];

                Assert.Equal(Sizes[i] % 256, bytes[entry]);
                Assert.Equal(Sizes[i] % 256, bytes[entry + 1]);
                Assert.Equal(Sizes[i], image.PixelWidth);
                Assert.Equal(Sizes[i], image.PixelHeight);
            }
        }));

        [Fact]
        public void Replaces_an_existing_icon() => InTemporaryFolder(folder => OnStaThread(() =>
        {
            var path = Path.Combine(folder, "app.ico");
            File.WriteAllText(path, "old");

            IconWriter.Write(path, Accent);

            Assert.Equal(7, File.ReadAllBytes(path)[4]);
            Assert.Equal(new[] { path }, Directory.GetFiles(folder));
        }));

        [Fact]
        public void A_failed_write_keeps_the_old_file_and_leaves_nothing_behind() => InTemporaryFolder(folder => OnStaThread(() =>
        {
            var path = Path.Combine(folder, "app.ico");
            File.WriteAllText(path, "old");

            using (new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.None))
            {
                Assert.ThrowsAny<IOException>(() => IconWriter.Write(path, Accent));
            }

            Assert.Equal("old", File.ReadAllText(path));
            Assert.Equal(new[] { path }, Directory.GetFiles(folder));
        }));

        private static Color PixelAt(BitmapSource image, double x, double y)
        {
            var pixel = new byte[4];
            var straight = new FormatConvertedBitmap(image, PixelFormats.Bgra32, null, 0);
            var column = (int)(x * image.PixelWidth / 100);
            var row = (int)(y * image.PixelHeight / 100);
            straight.CopyPixels(new Int32Rect(column, row, 1, 1), pixel, 4, 0);
            return Color.FromArgb(pixel[3], pixel[2], pixel[1], pixel[0]);
        }

        private static void InTemporaryFolder(Action<string> test)
        {
            var folder = Path.Combine(Path.GetTempPath(), "LightDarkToggle-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(folder);
            try
            {
                test(folder);
            }
            finally
            {
                Directory.Delete(folder, recursive: true);
            }
        }

        // WPF drawing objects want a single-threaded apartment, and xunit's threads are not one.
        private static void OnStaThread(Action test)
        {
            ExceptionDispatchInfo? failure = null;
            var thread = new Thread(() =>
            {
                try
                {
                    test();
                }
                catch (Exception e)
                {
                    failure = ExceptionDispatchInfo.Capture(e);
                }
            });
            thread.SetApartmentState(ApartmentState.STA);
            thread.Start();
            thread.Join();
            failure?.Throw();
        }
    }
}
