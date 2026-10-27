using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Navigation;
using WinUIModToggler.AppRuntime.Models;
using WinUIModToggler.ViewModels.CardStyleEditor.Pages;

namespace WinUIModToggler.UI.Views.Pages.Main.CardStyleVisualEditor;

public sealed partial class LabelPropertiesPage : Page
{
    public LabelPropertiesPageViewModel ViewModel { get; private set; } = null!;

    public LabelPropertiesPage()
    {
        this.InitializeComponent();
    }

    protected override void OnNavigatedTo(NavigationEventArgs e)
    {
        base.OnNavigatedTo(e);
        if (e.Parameter is CardElementPropertiesNavigationArgs { Element: CardLabelElement labelModel } args)
        {
            ViewModel = new LabelPropertiesPageViewModel(labelModel, args.Style, args.OnElementChanged);
        }
    }
}
