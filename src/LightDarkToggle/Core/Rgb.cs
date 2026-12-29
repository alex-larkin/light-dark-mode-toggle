// Written by Claude (Claude Sonnet 5.6) on 28 Dec, 2026, for Alex Larkin.
// Copyright © 2026 SIL Global
// SPDX-License-Identifier: MIT

using System;
using System.Globalization;
using System.Linq;

namespace LightDarkToggle.Core
{
    /// <summary>An opaque color.</summary>
    public readonly struct Rgb : IEquatable<Rgb>
    {
        public Rgb(byte r, byte g, byte b)
        {
            R = r;
            G = g;
            B = b;
        }

        public byte R { get; }

        public byte G { get; }

        public byte B { get; }

        public string ToHex() => $"#{R:X2}{G:X2}{B:X2}";

        /// <summary>The number Windows stores: opaque, with blue in the high byte and red in the low one.</summary>
        public uint ToAbgr() => 0xFF000000u | ((uint)B << 16) | ((uint)G << 8) | R;

        public static Rgb FromAbgr(uint value) =>
            new Rgb((byte)value, (byte)(value >> 8), (byte)(value >> 16));

        /// <summary>
        /// Reads "#RRGGBB", "RRGGBB" or the Windows color number in decimal. Six characters are always
        /// hex, even if all digits, so a color number must be longer than that.
        /// </summary>
        public static bool TryParse(string text, out Rgb color)
        {
            color = default;
            var hex = text.StartsWith("#", StringComparison.Ordinal) ? text.Substring(1) : text;
            if (hex.Length == 6 && hex.All(Uri.IsHexDigit))
            {
                var value = int.Parse(hex, NumberStyles.HexNumber, CultureInfo.InvariantCulture);
                color = new Rgb((byte)(value >> 16), (byte)(value >> 8), (byte)value);
                return true;
            }

            if (text.Length > 6 && uint.TryParse(text, NumberStyles.None, CultureInfo.InvariantCulture, out var number))
            {
                color = FromAbgr(number);
                return true;
            }

            return false;
        }

        public bool Equals(Rgb other) => R == other.R && G == other.G && B == other.B;

        public override bool Equals(object? obj) => obj is Rgb other && Equals(other);

        public override int GetHashCode() => (R << 16) | (G << 8) | B;

        public override string ToString() => ToHex();

        public static bool operator ==(Rgb left, Rgb right) => left.Equals(right);

        public static bool operator !=(Rgb left, Rgb right) => !left.Equals(right);
    }
}
