using CommunityToolkit.WinUI;
using Microsoft.UI.Xaml.Controls;
using WinUIModToggler.ViewModels.CardThemeEditor.Sections;

namespace WinUIModToggler.UI.Views.Controls.CardThemeEditor;

public sealed partial class SystemElementSectionControl : UserControl
{
    [GeneratedDependencyProperty]
    public partial SystemElementSectionViewModel? ViewModel { get; set; }

    public SystemElementSectionControl()
    {
        this.InitializeComponent();
    }
}
