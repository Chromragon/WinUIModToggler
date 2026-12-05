using Microsoft.UI.Xaml.Media;
using System.Collections.Generic;
using Windows.UI;

namespace WinUIModToggler.UI.Services;

internal static class BackgroundColorPresets
{
    internal const string DefaultName = "Default";

    // Preset colors and opacity from Files v4.3's AppThemeResourcesFactory.
    private static readonly Dictionary<string, uint> Colors = new()
    {
        [DefaultName] = 0,
        ["Yellow Gold"] = 0xFFB900,
        ["Orange Bright"] = 0xF7630C,
        ["Brick Red"] = 0xD13438,
        ["Mod Red"] = 0xFF4343,
        ["Red"] = 0xEA005E,
        ["Rose Bright"] = 0xEA005E,
        ["Blue"] = 0x0078D7,
        ["Iris Pastel"] = 0x8764B8,
        ["Violet Red Light"] = 0xB146C2,
        ["Cool Blue Bright"] = 0x0099BC,
        ["Seafoam"] = 0x00B7C3,
        ["Mint Light"] = 0x00B294,
        ["Gray"] = 0x7A7574,
        ["Green"] = 0x107C10,
        ["Overcast"] = 0x767676,
        ["Storm"] = 0x4C4A48,
        ["Blue Gray"] = 0x69797E,
        ["Gray Dark"] = 0x4A5459,
        ["Camouflage"] = 0x7E735F
    };

    internal static IEnumerable<string> Names => Colors.Keys;

    internal static string ResolveName(string? name) =>
        name is not null && Colors.ContainsKey(name) ? name : DefaultName;

    internal static SolidColorBrush? CreateBrush(string? name)
    {
        if (name is null || name == DefaultName || !Colors.TryGetValue(name, out uint rgb))
            return null;

        const byte tintAlpha = 0x32;
        return new SolidColorBrush(Color.FromArgb(tintAlpha, (byte)(rgb >> 16), (byte)(rgb >> 8), (byte)rgb));
    }
}
