// Written by Claude (Claude Sonnet 5.6) on 28 Dec, 2026, for Alex Larkin.
// Copyright © 2026 SIL Global
// SPDX-License-Identifier: MIT

using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace LightDarkToggle.UI
{
    /// <summary>
    /// Draws the app's icon, black and white, whatever the accent color: a black border with a white ring
    /// inside it. Lower left of the diagonal: a black area with the sun cut out of it. Upper right: a black
    /// sun on white. Only the outside of the rounded border is transparent.
    /// </summary>
    public static class IconWriter
    {
        private static readonly int[] Sizes = { 16, 20, 24, 32, 48, 64, 256 };

        public static BitmapSource Render(int size)
        {
            var design = size == 16 ? SmallDesign(16, disk: 3, rayStart: 4, rayEnd: 6, cutRayEnd: 5, diagonal: 4)
                : size == 20 ? SmallDesign(20, disk: 3.5, rayStart: 5, rayEnd: 7, cutRayEnd: 7, diagonal: 4)
                : size == 24 ? SmallDesign(24, disk: 4.5, rayStart: 6, rayEnd: 9, cutRayEnd: 9, diagonal: 5)
                : LargeDesign();
            var visual = new DrawingVisual();
            using (var drawing = visual.RenderOpen())
            {
                var box = design.Box;
                drawing.PushTransform(new ScaleTransform(size / box, size / box));
                design.Ring.Stroke(drawing, box, Brushes.White);
                // Behind the area and the sun, so that nothing inside the icon shows what is under it.
                drawing.DrawGeometry(Brushes.White, null, design.Ring.Outline(box));

                var lowerLeft = Triangle(new Point(0, box), box);
                var upperRight = Triangle(new Point(box, 0), box);
                var area = new CombinedGeometry(GeometryCombineMode.Exclude, design.Area.Outline(box), design.Sun);
                drawing.DrawGeometry(Brushes.Black, null, Intersect(area, lowerLeft));
                drawing.DrawGeometry(Brushes.Black, null, Intersect(design.Sun, upperRight));

                design.Border.Stroke(drawing, box, Brushes.Black);
            }

            var bitmap = new RenderTargetBitmap(size, size, 96, 96, PixelFormats.Pbgra32);
            bitmap.Render(visual);
            bitmap.Freeze();
            return bitmap;
        }

        /// <summary>
        /// Saves an .ico file holding a PNG image of each size. The file is replaced in one step, so a
        /// failed write cannot leave half an icon.
        /// </summary>
        public static void Write(string path)
        {
            var content = IconFile(Sizes.Select(size => Png(Render(size))).ToArray());

            Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(path)));
            var temporary = path + ".tmp";
            try
            {
                File.WriteAllBytes(temporary, content);
                if (File.Exists(path))
                {
                    File.Replace(temporary, path, null);
                }
                else
                {
                    File.Move(temporary, path);
                }
            }
            finally
            {
                File.Delete(temporary);
            }
        }

        // A directory of the images, then the images themselves. A width or height of 0 means 256.
        private static byte[] IconFile(byte[][] images)
        {
            using var stream = new MemoryStream();
            using var writer = new BinaryWriter(stream);
            writer.Write((ushort)0);
            writer.Write((ushort)1); // An icon, not a cursor.
            writer.Write((ushort)images.Length);

            var offset = 6 + 16 * images.Length;
            for (var i = 0; i < images.Length; i++)
            {
                writer.Write((byte)Sizes[i]);
                writer.Write((byte)Sizes[i]);
                writer.Write((ushort)0); // No palette.
                writer.Write((ushort)1); // Planes.
                writer.Write((ushort)32); // Bits per pixel.
                writer.Write(images[i].Length);
                writer.Write(offset);
                offset += images[i].Length;
            }

            foreach (var image in images)
            {
                writer.Write(image);
            }

            writer.Flush();
            return stream.ToArray();
        }

        private static byte[] Png(BitmapSource image)
        {
            var encoder = new PngBitmapEncoder();
            encoder.Frames.Add(BitmapFrame.Create(image));
            using var stream = new MemoryStream();
            encoder.Save(stream);
            return stream.ToArray();
        }

        // The design as approved, in a 100 x 100 box. Made anew for each image, because WPF geometry
        // belongs to the thread that made it.
        private static Design LargeDesign() => new Design(
            box: 100, border: new Frame(4.5, 5, 20), ring: new Frame(9, 5, 15), area: new Frame(11.5, 0, 12),
            sun: RoundSun());

        // Below 32 pixels the scaled-down design turns to mush, so these sizes are drawn in whole pixels:
        // a 1 pixel border and ring, a bigger sun, and straight rays that are 2 pixels wide. The two rays
        // that would lie on the diagonal are left out, which leaves three on each side of it. The bottom and
        // left rays, which are cut out of the accent area, end at cutRayEnd, so that they stay inside it.
        private static Design SmallDesign(
            int size, double disk, double rayStart, double rayEnd, double cutRayEnd, double diagonal)
        {
            var center = size / 2.0;
            Geometry sun = new EllipseGeometry(new Point(center, center), disk, disk);
            // Turned from the top one: top, right, bottom, left.
            for (var i = 0; i < 4; i++)
            {
                var end = i < 2 ? rayEnd : cutRayEnd;
                var ray = new RectangleGeometry(new Rect(center - 1, center - end, 2, end - rayStart))
                {
                    Transform = new RotateTransform(90 * i, center, center),
                };
                sun = Union(sun, ray);
            }

            // Top right and bottom left: squares, because a turned line would be blurred.
            foreach (var offset in new[] { diagonal, -diagonal })
            {
                sun = Union(sun, new RectangleGeometry(new Rect(center + offset - 1, center - offset - 1, 2, 2)));
            }

            return new Design(
                size,
                border: new Frame(0.5, 1, 0.2 * size),
                // A little wider than 1 pixel, so no seam shows between it and the border.
                ring: new Frame(1.45, 1.1, 0.15 * size),
                area: new Frame(2, 0, 0.12 * size),
                sun);
        }

        // Eight round-capped rays, turned so that the diagonal passes between them.
        private static Geometry RoundSun()
        {
            var pen = new Pen(Brushes.Black, 7) { StartLineCap = PenLineCap.Round, EndLineCap = PenLineCap.Round };
            var ray = new LineGeometry(new Point(50, 19), new Point(50, 29)).GetWidenedPathGeometry(pen);
            Geometry sun = new EllipseGeometry(new Point(50, 50), 16, 16);
            for (var i = 0; i < 8; i++)
            {
                var turned = ray.Clone();
                turned.Transform = new RotateTransform(22.5 + 45 * i, 50, 50);
                sun = Union(sun, turned);
            }

            return sun;
        }

        // The half of the box on one side of the diagonal from top left to bottom right.
        private static Geometry Triangle(Point corner, double box) => new PathGeometry(new[]
        {
            new PathFigure(
                new Point(0, 0),
                new[] { new LineSegment(corner, false), new LineSegment(new Point(box, box), false) },
                closed: true),
        });

        private static Geometry Union(Geometry first, Geometry second) =>
            new CombinedGeometry(GeometryCombineMode.Union, first, second);

        private static Geometry Intersect(Geometry first, Geometry second) =>
            new CombinedGeometry(GeometryCombineMode.Intersect, first, second);

        /// <summary>A rounded square: how far in its center line or edge is, its line width and corner radius.</summary>
        private readonly struct Frame
        {
            private readonly double inset;
            private readonly double width;
            private readonly double radius;

            public Frame(double inset, double width, double radius)
            {
                this.inset = inset;
                this.width = width;
                this.radius = radius;
            }

            public Geometry Outline(double box) =>
                new RectangleGeometry(new Rect(inset, inset, box - 2 * inset, box - 2 * inset), radius, radius);

            public void Stroke(DrawingContext drawing, double box, Brush brush) =>
                drawing.DrawGeometry(null, new Pen(brush, width), Outline(box));
        }

        /// <summary>The parts of one version of the icon, in a box that is <see cref="Box"/> units square.</summary>
        private sealed class Design
        {
            public Design(double box, Frame border, Frame ring, Frame area, Geometry sun)
            {
                Box = box;
                Border = border;
                Ring = ring;
                Area = area;
                Sun = sun;
            }

            public double Box { get; }

            public Frame Border { get; }

            public Frame Ring { get; }

            public Frame Area { get; }

            public Geometry Sun { get; }
        }
    }
}
