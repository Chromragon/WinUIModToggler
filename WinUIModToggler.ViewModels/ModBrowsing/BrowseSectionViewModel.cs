using CommunityToolkit.Mvvm.ComponentModel;

namespace WinUIModToggler.ViewModels.Mods;

public sealed partial class BrowseSectionViewModel : ObservableObject
{
    public string Key { get; }
    public string DisplayName { get; }
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasIcon))]
    public partial string? IconPath { get; private set; }
    public IReadOnlyDictionary<string, string>? Dimensions { get; }
    public bool HasIcon => IconPath is not null;

    internal void UpdateIcon(string? iconPath)
    {
        if (string.Equals(IconPath, iconPath, StringComparison.Ordinal))
            OnPropertyChanged(nameof(IconPath));
        else
            IconPath = iconPath;
    }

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
