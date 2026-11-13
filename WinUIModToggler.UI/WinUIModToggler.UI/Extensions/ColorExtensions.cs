using System.Globalization;
using Microsoft.UI;
using Microsoft.UI.Xaml.Media;
using Windows.UI;

namespace WinUIModToggler.UI.Extensions;

public static class ColorExtensions
{
    public static SolidColorBrush ToSolidColorBrush(this string? hex, string fallbackHex = "#1E1E1E")
    {
        return new SolidColorBrush(ParseHexColor(hex) ?? ParseHexColor(fallbackHex) ?? Colors.Transparent);
    }

    public static Color ToColor(this string? hex, Color fallback)
    {
        return ParseHexColor(hex) ?? fallback;
    }

    private static Color? ParseHexColor(string? hex)
    {
        if (string.IsNullOrWhiteSpace(hex))
            return null;

        // Strip braces, spaces, and hash characters (e.g. "{#FF1E1E1E}" -> "FF1E1E1E")
        hex = hex.Replace("{", "")
                 .Replace("}", "")
                 .Replace("#", "")
                 .Trim();

        // ARGB (8 characters: e.g., "FF1E1E1E")
        if (hex.Length == 8 && uint.TryParse(hex, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out uint argb))
        {
            return Color.FromArgb(
                (byte)((argb >> 24) & 0xFF),
                (byte)((argb >> 16) & 0xFF),
                (byte)((argb >> 8) & 0xFF),
                (byte)(argb & 0xFF)
            );
        }

        // RGB (6 characters: e.g., "1E1E1E")
        if (hex.Length == 6 && uint.TryParse(hex, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out uint rgb))
        {
            return Color.FromArgb(
                255,
                (byte)((rgb >> 16) & 0xFF),
                (byte)((rgb >> 8) & 0xFF),
                (byte)(rgb & 0xFF)
            );
        }

        // RGB (3 characters: e.g., "FFF" -> "FFFFFF")
        if (hex.Length == 3 && uint.TryParse(hex, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out uint rgb3))
        {
            byte r = (byte)(((rgb3 >> 8) & 0xF) * 0x11);
            byte g = (byte)(((rgb3 >> 4) & 0xF) * 0x11);
            byte b = (byte)((rgb3 & 0xF) * 0x11);
            return Color.FromArgb(255, r, g, b);
        }

        return null;
    }
}
