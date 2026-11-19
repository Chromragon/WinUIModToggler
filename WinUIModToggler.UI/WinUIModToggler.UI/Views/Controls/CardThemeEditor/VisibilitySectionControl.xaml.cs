using CommunityToolkit.WinUI;
using Microsoft.UI.Xaml.Controls;
using WinUIModToggler.ViewModels.CardThemeEditor.Sections;

namespace WinUIModToggler.UI.Views.Controls.CardThemeEditor;

public sealed partial class VisibilitySectionControl : UserControl
{
    [GeneratedDependencyProperty]
    public partial VisibilitySectionViewModel? ViewModel { get; set; }

    public VisibilitySectionControl()
    {
        this.InitializeComponent();
    }
}
