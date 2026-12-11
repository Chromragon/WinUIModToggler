using WinUIModToggler.AppRuntime.Models;

namespace WinUIModToggler.ViewModels.CardThemeEditor.Pages;

public sealed class CardElementPropertiesNavigationArgs
{
    public required CardElementDefinition Element { get; init; }
    public required CardTheme Style { get; init; }
    public required Action<Sections.VisibilitySectionViewModel> ConfigureVisibility { get; init; }
    public required Action OnElementChanged { get; init; }
}
