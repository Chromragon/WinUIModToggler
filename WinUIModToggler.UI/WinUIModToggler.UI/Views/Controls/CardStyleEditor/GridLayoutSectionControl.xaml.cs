using CommunityToolkit.WinUI;
using Microsoft.UI.Xaml.Controls;
using WinUIModToggler.ViewModels.CardStyleEditor.Sections;

namespace WinUIModToggler.UI.Views.Controls.CardStyleEditor;

public sealed partial class GridLayoutSectionControl : UserControl
{
    [GeneratedDependencyProperty]
    public partial GridLayoutSectionViewModel? ViewModel { get; set; }

    public GridLayoutSectionControl()
    {
        this.InitializeComponent();
    }
}
