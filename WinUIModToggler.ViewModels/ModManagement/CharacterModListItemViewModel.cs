namespace WinUIModToggler.ViewModels.ModManagement;

public sealed class CharacterModListItemViewModel
{
    // ==========================================
    // 📦 Domain Identity
    // ==========================================
    public string FolderName { get; }
    public string FolderPath { get; }

    // ==========================================
    // 🎨 UI Presentation & Bindable Properties
    // ==========================================
    public string ModName { get; }
    public string CharacterName { get; }
    public string OutfitVariant { get; }
    public string Author { get; }
    public string? Version { get; }
    public string Description { get; }
    public string? IconPath { get; }

    // ==========================================
    // 🏗️ Lifecycle Constructor & Initialization
    // ==========================================
    public CharacterModListItemViewModel(
        string folderName,
        string folderPath,
        string modName,
        string characterName,
        string outfitVariant,
        string author,
        string? iconPath,
        string? version = null)
    {
        FolderName = folderName;
        FolderPath = folderPath;
        ModName = modName;
        CharacterName = characterName;
        OutfitVariant = outfitVariant;
        Author = author;
        Version = version;
        IconPath = iconPath;
        Description = $"{OutfitVariant} ({CharacterName}) • {Author}" +
            (string.IsNullOrWhiteSpace(Version) ? string.Empty : $" • v{Version}");
    }
}