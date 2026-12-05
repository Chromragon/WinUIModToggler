namespace WinUIModToggler.AppRuntime.Models;

internal sealed record AppPreferences
{
    public bool CachePreviewsOnDisk { get; set; } = true;
    public string? LightCardThemeId { get; set; }
    public string? DarkCardThemeId { get; set; }
}
