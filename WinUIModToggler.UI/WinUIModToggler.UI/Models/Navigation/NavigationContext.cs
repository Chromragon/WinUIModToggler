using WinUIModToggler.ViewModels.GameProfiles;

namespace WinUIModToggler.UI.Models.Navigation;

public sealed class NavigationContext
{
    public string GameProfileId { get; init; } = string.Empty;
    public string GameDisplayName { get; init; } = string.Empty;
    public string NamespaceRoutingKeyword { get; init; } = string.Empty;
    public string SectionKey { get; init; } = string.Empty;
    public string SectionDisplayName { get; init; } = string.Empty;
    public string CharacterName { get; init; } = string.Empty;
    public string CharacterKey { get; init; } = string.Empty;
    public ModListItemViewModel? Mod { get; init; }
    public string[] KnownModNamespaces { get; init; } = [];
    public ModsListState? ModsList { get; init; }
    public NavigationContext() { }
}

public sealed class ModsListState
{
    public string SearchText { get; set; } = string.Empty;
    public string? NamespaceKeyword { get; set; }
}