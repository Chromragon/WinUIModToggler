using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Navigation;
using WinUIModToggler.AppRuntime.Models;
using WinUIModToggler.ViewModels.CardThemeEditor.Pages;

namespace WinUIModToggler.UI.Views.Pages.Main.CardThemeVisualEditor;

public sealed partial class StackPropertiesPage : Page
{
    public StackPropertiesPageViewModel ViewModel { get; private set; } = null!;

    public StackPropertiesPage()
    {
        this.InitializeComponent();
    }

    protected override void OnNavigatedTo(NavigationEventArgs e)
    {
        base.OnNavigatedTo(e);
        if (e.Parameter is CardElementPropertiesNavigationArgs { Element: CardStackElement stackModel } args)
        {
            ViewModel = new StackPropertiesPageViewModel(stackModel, args.OnElementChanged);
            ViewModel.VisibilitySection.Configure = args.ConfigureVisibility;
        }
    }
}
