using Microsoft.UI.Xaml.Media;

namespace WinUIModToggler.ViewModels.Mods;

public sealed class BrowseSectionViewModel
{
    public string Key { get; }
    public string DisplayName { get; }
    public string? IconPath { get; }
    public IReadOnlyDictionary<string, string>? Dimensions { get; }
    public bool HasIcon => IconPath is not null;

    public BrowseSectionViewModel(
        string key,
        string displayName,
        string? iconPath,
        IReadOnlyDictionary<string, string>? dimensions = null)
    {
        Key = key;
        DisplayName = displayName;
        IconPath = iconPath;
        Dimensions = dimensions;
    }
}
