using Microsoft.UI.Xaml.Media;
using System.Collections.Generic;
using System.Linq;
using Windows.UI;
using WinUIModToggler.AppRuntime.Models;

namespace WinUIModToggler.UI.Services;

internal static class BackgroundColorPresets
{
    internal const string DefaultName = "Default";

    private static readonly Dictionary<string, AppColorPreset> Presets =
        StarterColorPresets.All.ToDictionary(preset => preset.Name);

    internal static IEnumerable<string> Names => [DefaultName, .. Presets.Keys];

    internal static SolidColorBrush? CreateBrush(string? name, byte alpha = 0x32)
    {
        if (name is null || !Presets.TryGetValue(name, out var preset) ||
            AppColorPalette.Parse(preset.Tint) is not { } color)
            return null;

        return new SolidColorBrush(Color.FromArgb(alpha, color.R, color.G, color.B));
    }
}
