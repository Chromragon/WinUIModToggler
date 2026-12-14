using CommunityToolkit.Mvvm.ComponentModel;

namespace WinUIModToggler.ViewModels;

public sealed partial class GameProfileListItemViewModel : ObservableObject
{
    // ==========================================
    // 🎨 UI Presentation & Bindable Properties
    // ==========================================
    public string ProfileId { get; }
    [ObservableProperty] public partial string DisplayName { get; private set; }
    public string? IconPath { get; }
    [ObservableProperty] public partial bool IsEnabled { get; private set; }
    public string? ProfileFolderPath { get; }

    // ==========================================
    // ⚡ Actions
    // ==========================================
    public void SyncSettings(string displayName, bool isEnabled)
    {
        DisplayName = displayName;
        IsEnabled = isEnabled;
    }

    public Action DeleteProfile { get; }
    public Func<string, Task> ExportProfileAsync { get; }

    // ==========================================
    // 🏗️ Lifecycle Constructor & Initialization
    // ==========================================
    public GameProfileListItemViewModel(
        string profileId,
        string displayName,
        string? iconPath,
        bool isEnabled,
        string? profileFolderPath = null,
        Action<string>? deleteProfile = null,
        Func<string, string, Task>? exportProfile = null)
    {
        ProfileId = profileId;
        DisplayName = displayName;
        IconPath = iconPath;
        IsEnabled = isEnabled;
        ProfileFolderPath = profileFolderPath;
        DeleteProfile = () => deleteProfile?.Invoke(ProfileId);
        ExportProfileAsync = destinationPath => exportProfile != null
            ? exportProfile(ProfileId, destinationPath)
            : Task.CompletedTask;
    }
}