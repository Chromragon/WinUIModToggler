using CommunityToolkit.WinUI;
using Microsoft.UI.Xaml.Controls;
using WinUIModToggler.ViewModels.CardStyleEditor.Sections;

namespace WinUIModToggler.UI.Views.Controls.CardStyleEditor;

public sealed partial class AutoLayoutSectionControl : UserControl
{
    [GeneratedDependencyProperty]
    public partial AutoLayoutSectionViewModel? ViewModel { get; set; }

    public AutoLayoutSectionControl()
    {
        this.InitializeComponent();
    }
}
