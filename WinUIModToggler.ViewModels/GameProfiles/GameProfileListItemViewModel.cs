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
    public string? ProfileFolderPath { get; }

    // ==========================================
    // ⚡ Actions
    // ==========================================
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