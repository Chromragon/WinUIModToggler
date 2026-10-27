using CommunityToolkit.WinUI;
using Microsoft.UI.Xaml.Controls;
using WinUIModToggler.ViewModels.CardStyleEditor.Sections;

namespace WinUIModToggler.UI.Views.Controls.CardStyleEditor;

public sealed partial class VisibilitySectionControl : UserControl
{
    [GeneratedDependencyProperty]
    public partial VisibilitySectionViewModel? ViewModel { get; set; }

    public VisibilitySectionControl()
    {
        this.InitializeComponent();
    }
}
