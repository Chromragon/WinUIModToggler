using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Navigation;
using WinUIModToggler.AppRuntime.Models;
using WinUIModToggler.ViewModels.CardStyleEditor.Pages;

namespace WinUIModToggler.UI.Views.Pages.Main.CardStyleVisualEditor;

public sealed partial class SystemPropertiesPage : Page
{
    public SystemPropertiesPageViewModel ViewModel { get; private set; } = null!;

    public SystemPropertiesPage()
    {
        this.InitializeComponent();
    }

    protected override void OnNavigatedTo(NavigationEventArgs e)
    {
        base.OnNavigatedTo(e);
        if (e.Parameter is CardElementPropertiesNavigationArgs { Element: CardSystemElement systemModel } args)
        {
            ViewModel = new SystemPropertiesPageViewModel(systemModel, args.OnElementChanged);
        }
    }
}
