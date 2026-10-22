using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Navigation;

namespace WinUIModToggler.UI.Views.Pages.Main.CardStyleVisualEditor;

public sealed partial class RootPropertiesPage : Page
{
    public RootElementModel Element { get; private set; } = null!;

    public RootPropertiesPage()
    {
        this.InitializeComponent();
    }

    protected override void OnNavigatedTo(NavigationEventArgs e)
    {
        base.OnNavigatedTo(e);
        if (e.Parameter is RootElementModel rootModel)
        {
            Element = rootModel;
        }
    }
}