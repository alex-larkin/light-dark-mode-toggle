// Written by Claude (Claude Sonnet 5.6) on 28 Dec, 2026, for Alex Larkin.
// Copyright © 2026 SIL Global
// SPDX-License-Identifier: MIT

using System;

namespace LightDarkToggle.Core
{
    /// <summary>
    /// The 8-color palette Windows keeps beside the accent color: three lighter shades, the accent,
    /// three darker shades and a fixed orange, each stored as R, G, B, 0.
    /// </summary>
    public static class AccentShades
    {
        private const int BytesPerShade = 4;

        // How far each shade moves from the accent: toward white, then toward black.
        private static readonly double[] TowardWhite = { 0.65, 0.46, 0.26 };
        private static readonly double[] KeptWhenDarkened = { 0.75, 0.55, 0.31 };

        private static readonly Rgb LastShade = new Rgb(0xF7, 0x63, 0x0C);

        public static byte[] PaletteFor(Rgb accent)
        {
            var shades = new[]
            {
                Lighten(accent, TowardWhite[0]),
                Lighten(accent, TowardWhite[1]),
                Lighten(accent, TowardWhite[2]),
                accent,
                Darken(accent, KeptWhenDarkened[0]),
                Darken(accent, KeptWhenDarkened[1]),
                Darken(accent, KeptWhenDarkened[2]),
                LastShade,
            };

            var palette = new byte[shades.Length * BytesPerShade];
            for (var i = 0; i < shades.Length; i++)
            {
                palette[i * BytesPerShade] = shades[i].R;
                palette[(i * BytesPerShade) + 1] = shades[i].G;
                palette[(i * BytesPerShade) + 2] = shades[i].B;
            }

            return palette;
        }

        public static Rgb ShadeAt(byte[] palette, int index)
        {
            var start = index * BytesPerShade;
            return new Rgb(palette[start], palette[start + 1], palette[start + 2]);
        }

        private static Rgb Lighten(Rgb color, double amount) => new Rgb(
            Round(color.R + ((255 - color.R) * amount)),
            Round(color.G + ((255 - color.G) * amount)),
            Round(color.B + ((255 - color.B) * amount)));

        private static Rgb Darken(Rgb color, double kept) =>
            new Rgb(Round(color.R * kept), Round(color.G * kept), Round(color.B * kept));

        private static byte Round(double channel) => (byte)Math.Round(channel);
    }
}
