using CommunityToolkit.WinUI;
using Microsoft.UI.Xaml.Controls;
using WinUIModToggler.ViewModels.CardThemeEditor.Sections;

namespace WinUIModToggler.UI.Views.Controls.CardThemeEditor;

public sealed partial class TypographySectionControl : UserControl
{
    [GeneratedDependencyProperty]
    public partial TypographySectionViewModel? ViewModel { get; set; }

    public TypographySectionControl()
    {
        this.InitializeComponent();
    }
}
