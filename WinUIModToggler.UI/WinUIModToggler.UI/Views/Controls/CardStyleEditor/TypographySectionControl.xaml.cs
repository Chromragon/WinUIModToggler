using CommunityToolkit.WinUI;
using Microsoft.UI.Xaml.Controls;
using WinUIModToggler.ViewModels.CardStyleEditor.Sections;

namespace WinUIModToggler.UI.Views.Controls.CardStyleEditor;

public sealed partial class TypographySectionControl : UserControl
{
    [GeneratedDependencyProperty]
    public partial TypographySectionViewModel? ViewModel { get; set; }

    public TypographySectionControl()
    {
        this.InitializeComponent();
    }
}
