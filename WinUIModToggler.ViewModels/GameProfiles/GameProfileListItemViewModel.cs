namespace WinUIModToggler.ViewModels;

public sealed class GameProfileListItemViewModel
{
    // ==========================================
    // 🎨 UI Presentation & Bindable Properties
    // ==========================================
    public string ProfileId { get; }
    public string DisplayName { get; }
    public string? IconPath { get; }
    public bool IsEnabled { get; }

    // ==========================================
    // 🏗️ Lifecycle Constructor & Initialization
    // ==========================================
    public GameProfileListItemViewModel(
        string profileId,
        string displayName,
        string? iconPath,
        bool isEnabled)
    {
        ProfileId = profileId;
        DisplayName = displayName;
        IconPath = iconPath;
        IsEnabled = isEnabled;
    }
}