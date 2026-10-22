using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Navigation;

namespace WinUIModToggler.UI.Views.Pages.Main.CardStyleVisualEditor;

public sealed partial class StackPropertiesPage : Page
{
    public StackElementModel Element { get; private set; } = null!;

    public int SelectedOrientationIndex
    {
        get => Element?.Orientation == StackOrientation.Horizontal ? 1 : 0;
        set
        {
            if (Element != null)
            {
                Element.Orientation = value == 1 ? StackOrientation.Horizontal : StackOrientation.Vertical;
            }
        }
    }

    public StackPropertiesPage()
    {
        this.InitializeComponent();
    }

    protected override void OnNavigatedTo(NavigationEventArgs e)
    {
        base.OnNavigatedTo(e);
        if (e.Parameter is StackElementModel stackModel)
        {
            Element = stackModel;
        }
    }
}