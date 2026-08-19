using Microsoft.UI.Xaml.Media;

namespace WinUIModToggler.ViewModels.Mods;

public sealed class BrowseSectionViewModel
{
    public string Key { get; }
    public string DisplayName { get; }
    public string? IconPath { get; }
    public bool HasIcon => IconPath is not null;

    public BrowseSectionViewModel(
        string key,
        string displayName,
        string? iconPath)
    {
        Key = key;
        DisplayName = displayName;
        IconPath = iconPath;
    }
}
