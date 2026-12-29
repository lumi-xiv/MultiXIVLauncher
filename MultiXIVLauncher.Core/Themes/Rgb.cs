using System;
using System.Globalization;

namespace MultiXIVLauncher.Core.Themes;

/// <summary>
/// An opaque colour.
/// </summary>
public readonly record struct Rgb(byte R, byte G, byte B)
{
	/// <summary>
	/// Reads "#RRGGBB" or "RRGGBB".
	/// </summary>
	public static bool TryParse(string? text, out Rgb color)
	{
		color = default;
		ReadOnlySpan<char> digits = text.AsSpan().Trim();
		if (digits.StartsWith("#"))
			digits = digits[1..];
		if (digits.Length != 6 || !uint.TryParse(digits, NumberStyles.AllowHexSpecifier, CultureInfo.InvariantCulture, out uint value))
			return false;

		color = new Rgb((byte)(value >> 16), (byte)(value >> 8), (byte)value);
		return true;
	}

	/// <summary>
	/// Makes a colour from three parts between 0 and 1. What is outside is brought back to the nearest limit.
	/// </summary>
	public static Rgb FromParts(double red, double green, double blue)
	{
		return new Rgb(ToByte(red * 255), ToByte(green * 255), ToByte(blue * 255));
	}

	/// <summary>
	/// Goes from this colour towards another one: 0 stays here, 1 is the other colour.
	/// </summary>
	public Rgb Mix(Rgb other, double share)
	{
		return new Rgb(Between(R, other.R), Between(G, other.G), Between(B, other.B));

		byte Between(byte from, byte to) => ToByte(from + (to - from) * share);
	}

	/// <summary>
	/// How well one colour is read on the other, as defined by WCAG 2: from 1, invisible, to 21.
	/// </summary>
	public static double Contrast(Rgb a, Rgb b)
	{
		double first = a.Luminance(), second = b.Luminance();
		return (Math.Max(first, second) + 0.05) / (Math.Min(first, second) + 0.05);
	}

	private double Luminance()
	{
		return 0.2126 * Linear(R) + 0.7152 * Linear(G) + 0.0722 * Linear(B);

		static double Linear(byte value)
		{
			double part = value / 255.0;
			return part <= 0.04045 ? part / 12.92 : Math.Pow((part + 0.055) / 1.055, 2.4);
		}
	}

	/// <summary>
	/// Returns the hue (0 to 360), the saturation and the lightness (0 to 1). A gray has a hue of 0.
	/// </summary>
	public (double Hue, double Saturation, double Lightness) ToHsl()
	{
		double red = R / 255.0, green = G / 255.0, blue = B / 255.0;
		double max = Math.Max(red, Math.Max(green, blue)), min = Math.Min(red, Math.Min(green, blue));
		double range = max - min, lightness = (max + min) / 2;
		if (range == 0)
			return (0, 0, lightness);

		double hue = max == red ? (green - blue) / range
			: max == green ? (blue - red) / range + 2
			: (red - green) / range + 4;
		return ((hue * 60 + 360) % 360, Math.Min(1, range / (1 - Math.Abs(2 * lightness - 1))), lightness);
	}

	public static Rgb FromHsl(double hue, double saturation, double lightness)
	{
		double strength = saturation * Math.Min(lightness, 1 - lightness);
		return FromParts(Part(0), Part(8), Part(4));

		double Part(int offset)
		{
			double step = (offset + hue / 30) % 12;
			return lightness - strength * Math.Clamp(Math.Min(step - 3, 9 - step), -1, 1);
		}
	}

	public override string ToString()
	{
		return $"#{R:X2}{G:X2}{B:X2}";
	}

	private static byte ToByte(double value)
	{
		return (byte)Math.Clamp(Math.Round(value, MidpointRounding.AwayFromZero), 0, 255);
	}
}
