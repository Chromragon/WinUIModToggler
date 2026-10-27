using CommunityToolkit.WinUI;
using Microsoft.UI.Xaml.Controls;
using WinUIModToggler.ViewModels.CardStyleEditor.Sections;

namespace WinUIModToggler.UI.Views.Controls.CardStyleEditor;

public sealed partial class AlignmentSectionControl : UserControl
{
    [GeneratedDependencyProperty]
    public partial AlignmentSectionViewModel? ViewModel { get; set; }

    public AlignmentSectionControl()
    {
        this.InitializeComponent();
    }
}
