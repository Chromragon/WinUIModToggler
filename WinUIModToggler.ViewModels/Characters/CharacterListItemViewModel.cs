namespace WinUIModToggler.ViewModels.Characters;

public sealed class CharacterListItemViewModel
{
    // ==========================================
    // 🎨 UI Presentation & Bindable Properties
    // ==========================================
    public string CharacterKey { get; }
    public string DisplayName { get; }
    public string? IconPath { get; }

    // ==========================================
    // ⚡ Actions
    // ==========================================
    public Action DeleteCharacter { get; }

    // ==========================================
    // 🏗️ Lifecycle Constructor & Initialization
    // ==========================================
    public CharacterListItemViewModel(
        string characterKey,
        string displayName,
        string? iconPath,
        Action<string> deleteCharacter)
    {
        CharacterKey = characterKey;
        DisplayName = displayName;
        IconPath = iconPath;
        DeleteCharacter = () => deleteCharacter(CharacterKey);
    }
}