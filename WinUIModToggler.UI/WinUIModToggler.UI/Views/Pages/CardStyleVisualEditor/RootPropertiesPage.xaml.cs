using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Navigation;
using WinUIModToggler.AppRuntime.Models;
using WinUIModToggler.ViewModels.CardStyleEditor.Pages;

namespace WinUIModToggler.UI.Views.Pages.Main.CardStyleVisualEditor;

public sealed partial class RootPropertiesPage : Page
{
    public RootPropertiesPageViewModel ViewModel { get; private set; } = null!;

    public RootPropertiesPage()
    {
        this.InitializeComponent();
    }

    protected override void OnNavigatedTo(NavigationEventArgs e)
    {
        base.OnNavigatedTo(e);
        if (e.Parameter is CardElementPropertiesNavigationArgs { Element: CardRootElement rootModel } args)
        {
            ViewModel = new RootPropertiesPageViewModel(rootModel, args.OnElementChanged);
        }
    }
}
