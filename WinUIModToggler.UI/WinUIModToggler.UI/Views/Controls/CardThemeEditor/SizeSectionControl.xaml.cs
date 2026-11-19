using CommunityToolkit.WinUI;
using Microsoft.UI.Xaml.Controls;
using WinUIModToggler.ViewModels.CardThemeEditor.Sections;

namespace WinUIModToggler.UI.Views.Controls.CardThemeEditor;

public sealed partial class SizeSectionControl : UserControl
{
    [GeneratedDependencyProperty]
    public partial SizeSectionViewModel? ViewModel { get; set; }

    public SizeSectionControl()
    {
        this.InitializeComponent();
    }
}
