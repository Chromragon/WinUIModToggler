using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Navigation;
using WinUIModToggler.AppRuntime.Models;
using WinUIModToggler.ViewModels.CardThemeEditor.Pages;

namespace WinUIModToggler.UI.Views.Pages.Main.CardThemeVisualEditor;

public sealed partial class IconPropertiesPage : Page
{
    public IconPropertiesPageViewModel ViewModel { get; private set; } = null!;

    public IconPropertiesPage()
    {
        this.InitializeComponent();
    }

    protected override void OnNavigatedTo(NavigationEventArgs e)
    {
        base.OnNavigatedTo(e);
        if (e.Parameter is CardElementPropertiesNavigationArgs { Element: CardIconElement iconModel } args)
        {
            ViewModel = new IconPropertiesPageViewModel(iconModel, args.OnElementChanged);
            ViewModel.VisibilitySection.Configure = args.ConfigureVisibility;
        }
    }
}
