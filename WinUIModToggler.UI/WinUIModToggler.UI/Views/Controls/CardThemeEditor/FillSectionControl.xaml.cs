using CommunityToolkit.WinUI;
using Microsoft.UI.Xaml.Controls;
using WinUIModToggler.ViewModels.CardThemeEditor.Sections;

namespace WinUIModToggler.UI.Views.Controls.CardThemeEditor;

public sealed partial class FillSectionControl : UserControl
{
    [GeneratedDependencyProperty]
    public partial FillSectionViewModel? ViewModel { get; set; }

    public FillSectionControl()
    {
        this.InitializeComponent();
    }
}
