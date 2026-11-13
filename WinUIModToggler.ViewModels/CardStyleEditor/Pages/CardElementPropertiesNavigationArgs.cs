using WinUIModToggler.AppRuntime.Models;

namespace WinUIModToggler.ViewModels.CardStyleEditor.Pages;

public sealed class CardElementPropertiesNavigationArgs
{
    public required CardElementDefinition Element { get; init; }
    public required CardTheme Style { get; init; }
    public required Action OnElementChanged { get; init; }
}
