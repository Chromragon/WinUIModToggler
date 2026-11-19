using CommunityToolkit.WinUI;
using Microsoft.UI.Xaml.Controls;
using WinUIModToggler.ViewModels.CardThemeEditor.Sections;

namespace WinUIModToggler.UI.Views.Controls.CardThemeEditor;

public sealed partial class GridLayoutSectionControl : UserControl
{
    [GeneratedDependencyProperty]
    public partial GridLayoutSectionViewModel? ViewModel { get; set; }

    public GridLayoutSectionControl()
    {
        this.InitializeComponent();
    }
}
