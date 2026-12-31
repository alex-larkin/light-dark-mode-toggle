// Written by Claude (Claude Sonnet 5.6) on 28 Dec, 2026, for Alex Larkin.
// Copyright © 2026 SIL Global
// SPDX-License-Identifier: MIT

using System;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using LightDarkToggle.UI;
using Xunit;
using static LightDarkToggle.Tests.TestSupport;

namespace LightDarkToggle.Tests
{
    public class IconWriterTests
    {
        private static readonly int[] Sizes = { 16, 20, 24, 32, 48, 64, 256 };

        // Points are in the 100 x 100 box of the design.
        [Theory]
        [InlineData(50, 4.5, "border")]
        [InlineData(50, 9.25, "ring")]
        [InlineData(18, 80, "black area")]
        [InlineData(54, 46, "upper right of the sun")]
        [InlineData(46, 54, "where the sun is cut out")]
        [InlineData(80, 20, "upper right triangle")]
        public void Draws_black_and_white_parts(double x, double y, string part) => OnStaThread(() =>
        {
            var white = part == "ring" || part == "where the sun is cut out" || part == "upper right triangle";
            Assert.Equal(white ? Colors.White : Colors.Black, PixelAt(IconWriter.Render(256), x, y));
        });

        // The corners of the box, outside the rounded border.
        [Theory]
        [InlineData(0, 0)]
        [InlineData(99, 0)]
        [InlineData(0, 99)]
        [InlineData(99, 99)]
        public void Leaves_only_the_corners_transparent(double x, double y) => OnStaThread(() =>
            Assert.Equal(0, PixelAt(IconWriter.Render(256), x, y).A));

        // Whole pixels, so that nothing is blurred. The sun has rays on both sides of the diagonal.
        [Theory]
        [InlineData(16, 4, 4)]
        [InlineData(20, 5, 4)]
        [InlineData(24, 6, 5)]
        public void Draws_small_sizes_on_whole_pixels(int size, int rayStart, int diagonal) => OnStaThread(() =>
        {
            var image = IconWriter.Render(size);
            var center = size / 2;
            Color At(int column, int row) => PixelAt(image, (column + 0.5) * 100 / size, (row + 0.5) * 100 / size);

            Assert.Equal(Colors.Black, At(center, 0)); // border
            Assert.Equal(Colors.White, At(center, 1)); // ring
            Assert.Equal(Colors.Black, At(center, center - rayStart - 1)); // top ray
            Assert.Equal(Colors.Black, At(center + diagonal, center - diagonal - 1)); // top right ray
            Assert.Equal(Colors.White, At(center, center + rayStart)); // bottom ray, cut out
            Assert.Equal(Colors.Black, At(center + 1, center + rayStart)); // beside it
            Assert.Equal(Colors.White, At(center - diagonal, center + diagonal)); // bottom left ray, cut out
        });

        // At 16 pixels the black area runs from pixel 2 to pixel 13. The bottom and left rays stop short of
        // its edge, so that they do not open into the ring.
        [Fact]
        public void The_cut_out_rays_stay_inside_the_area_at_16_pixels() => OnStaThread(() =>
        {
            var image = IconWriter.Render(16);
            Color At(int column, int row) => PixelAt(image, (column + 0.5) * 100 / 16, (row + 0.5) * 100 / 16);

            Assert.Equal(Colors.White, At(8, 12)); // the bottom ray
            Assert.Equal(Colors.Black, At(8, 13));
            Assert.Equal(Colors.White, At(3, 8)); // the left ray
            Assert.Equal(Colors.Black, At(2, 8));
        });

        [Fact]
        public void The_exe_is_described_by_the_app_name()
        {
            var exe = typeof(IconWriter).Assembly.Location;

            Assert.Equal("LightDarkModeToggle.exe", Path.GetFileName(exe));
            Assert.Equal("Light Dark Mode Toggle", FileVersionInfo.GetVersionInfo(exe).FileDescription);
        }

        [Fact]
        public void Writes_an_icon_with_a_png_image_of_each_size() => InTemporaryFolder(folder => OnStaThread(() =>
        {
            var path = Path.Combine(folder, "new", "app.ico");

            IconWriter.Write(path);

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

            IconWriter.Write(path);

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
                Assert.ThrowsAny<IOException>(() => IconWriter.Write(path));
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
    }
}
