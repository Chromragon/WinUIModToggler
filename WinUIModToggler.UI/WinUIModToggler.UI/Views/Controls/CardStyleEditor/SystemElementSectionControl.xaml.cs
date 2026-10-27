using CommunityToolkit.WinUI;
using Microsoft.UI.Xaml.Controls;
using WinUIModToggler.ViewModels.CardStyleEditor.Sections;

namespace WinUIModToggler.UI.Views.Controls.CardStyleEditor;

public sealed partial class SystemElementSectionControl : UserControl
{
    [GeneratedDependencyProperty]
    public partial SystemElementSectionViewModel? ViewModel { get; set; }

    public SystemElementSectionControl()
    {
        this.InitializeComponent();
    }
}
