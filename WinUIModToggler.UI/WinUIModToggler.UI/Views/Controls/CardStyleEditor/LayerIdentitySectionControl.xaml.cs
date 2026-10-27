using CommunityToolkit.WinUI;
using Microsoft.UI.Xaml.Controls;
using WinUIModToggler.ViewModels.CardStyleEditor.Sections;

namespace WinUIModToggler.UI.Views.Controls.CardStyleEditor;

public sealed partial class LayerIdentitySectionControl : UserControl
{
    [GeneratedDependencyProperty]
    public partial LayerIdentitySectionViewModel? ViewModel { get; set; }

    public LayerIdentitySectionControl()
    {
        this.InitializeComponent();
    }
}
