namespace WinUIModToggler.UI.Models.Navigation;

public enum ModsTab
{
    Character,
    Other,
    Unresolved
}

public sealed class NavigationContext
{
    public string GameProfileId { get; init; } = string.Empty;
    public string GameDisplayName { get; init; } = string.Empty;
    public string NamespaceRoutingKeyword { get; init; } = string.Empty;
    public string SectionKey { get; init; } = string.Empty;
    public string SectionDisplayName { get; init; } = string.Empty;
    public string CharacterName { get; init; } = string.Empty;
    public string CharacterKey { get; init; } = string.Empty;
    public string ModFolderPath { get; init; } = string.Empty;
    public ModsTab InitialModsTab { get; init; } = ModsTab.Character;
    public NavigationContext() { }
}