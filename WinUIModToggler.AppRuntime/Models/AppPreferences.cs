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

internal sealed record AppPreferences
{
    public bool CachePreviewsOnDisk { get; set; } = true;
    public AppMode AppMode { get; set; }
    public AppBackdrop AppBackdrop { get; set; }
    public string? BackgroundColorPreset { get; set; }
    public string? LightCardThemeId { get; set; }
    public string? DarkCardThemeId { get; set; }
}
