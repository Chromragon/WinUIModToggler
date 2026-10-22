using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Navigation;

namespace WinUIModToggler.UI.Views.Pages.Main.CardStyleVisualEditor;

public sealed partial class LabelPropertiesPage : Page
{
    public LabelElementModel Element { get; private set; } = null!;

    public LabelPropertiesPage()
    {
        this.InitializeComponent();
    }

    protected override void OnNavigatedTo(NavigationEventArgs e)
    {
        base.OnNavigatedTo(e);
        if (e.Parameter is LabelElementModel labelModel)
        {
            Element = labelModel;
        }
    }
}