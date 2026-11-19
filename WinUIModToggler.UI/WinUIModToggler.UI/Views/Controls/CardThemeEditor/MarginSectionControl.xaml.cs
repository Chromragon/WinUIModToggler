using CommunityToolkit.WinUI;
using Microsoft.UI.Xaml.Controls;
using WinUIModToggler.ViewModels.CardThemeEditor.Sections;

namespace WinUIModToggler.UI.Views.Controls.CardThemeEditor;

public sealed partial class MarginSectionControl : UserControl
{
    [GeneratedDependencyProperty]
    public partial MarginSectionViewModel? ViewModel { get; set; }

    public MarginSectionControl()
    {
        this.InitializeComponent();
    }
}
