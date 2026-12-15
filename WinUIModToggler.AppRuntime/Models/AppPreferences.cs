using System.Text.Json.Serialization;

namespace WinUIModToggler.AppRuntime.Models;

public enum AppMode
{
    System,
    Light,
    Dark
}

public enum AppBackdrop
{
    Mica,
    None,
    Acrylic,
    ThinAcrylic,
    MicaAlt
}

public readonly record struct LaunchWindowSize(int Width, int Height)
{
    public static LaunchWindowSize Default => new(1346, 952);
    [JsonIgnore]
    public bool IsValid => Width > 0 && Height > 0;
}

internal sealed record AppPreferences
{
    public LaunchWindowSize LaunchWindowSize { get; set; } = LaunchWindowSize.Default;
    public bool UseSpecificLaunchProfile { get; set; }
    public string? LaunchProfileId { get; set; }
    public string? LastUsedProfileId { get; set; }
    public bool CachePreviewsOnDisk { get; set; } = true;
    public AppMode AppMode { get; set; }
    public AppBackdrop AppBackdrop { get; set; }
    public AppColorPreset[] ColorPresets { get; set; } = [];
    public bool StarterColorPresetsAdded { get; set; }
    public string? LightColorPresetId { get; set; }
    public string? DarkColorPresetId { get; set; }
    public string? LightCardThemeId { get; set; }
    public string? DarkCardThemeId { get; set; }
}
