using CommunityToolkit.WinUI;
using Microsoft.UI.Xaml.Controls;
using WinUIModToggler.ViewModels.CardThemeEditor.Sections;

namespace WinUIModToggler.UI.Views.Controls.CardThemeEditor;

public sealed partial class LayerIdentitySectionControl : UserControl
{
    [GeneratedDependencyProperty]
    public partial LayerIdentitySectionViewModel? ViewModel { get; set; }

    public LayerIdentitySectionControl()
    {
        this.InitializeComponent();
    }
}
