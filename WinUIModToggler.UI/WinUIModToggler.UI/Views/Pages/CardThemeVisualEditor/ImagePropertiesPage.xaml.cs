using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Navigation;
using WinUIModToggler.AppRuntime.Models;
using WinUIModToggler.ViewModels.CardThemeEditor.Pages;

namespace WinUIModToggler.UI.Views.Pages.Main.CardThemeVisualEditor;

public sealed partial class ImagePropertiesPage : Page
{
    public ImagePropertiesPageViewModel ViewModel { get; private set; } = null!;

    public ImagePropertiesPage()
    {
        this.InitializeComponent();
    }

    protected override void OnNavigatedTo(NavigationEventArgs e)
    {
        base.OnNavigatedTo(e);
        if (e.Parameter is CardElementPropertiesNavigationArgs { Element: CardImageElement imageModel } args)
        {
            ViewModel = new ImagePropertiesPageViewModel(imageModel, args.Style, args.OnElementChanged);
            ViewModel.VisibilitySection.Configure = args.ConfigureVisibility;
            this.Bindings.Update();
        }
    }
}
