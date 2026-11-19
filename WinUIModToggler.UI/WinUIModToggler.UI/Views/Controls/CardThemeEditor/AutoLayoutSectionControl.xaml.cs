using CommunityToolkit.WinUI;
using Microsoft.UI.Xaml.Controls;
using WinUIModToggler.ViewModels.CardThemeEditor.Sections;

namespace WinUIModToggler.UI.Views.Controls.CardThemeEditor;

public sealed partial class AutoLayoutSectionControl : UserControl
{
    [GeneratedDependencyProperty]
    public partial AutoLayoutSectionViewModel? ViewModel { get; set; }

    public AutoLayoutSectionControl()
    {
        this.InitializeComponent();
    }
}
