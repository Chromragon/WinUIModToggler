using CommunityToolkit.WinUI;
using Microsoft.UI.Xaml.Controls;
using WinUIModToggler.ViewModels.CardStyleEditor.Sections;

namespace WinUIModToggler.UI.Views.Controls.CardStyleEditor;

public sealed partial class MarginSectionControl : UserControl
{
    [GeneratedDependencyProperty]
    public partial MarginSectionViewModel? ViewModel { get; set; }

    public MarginSectionControl()
    {
        this.InitializeComponent();
    }
}
