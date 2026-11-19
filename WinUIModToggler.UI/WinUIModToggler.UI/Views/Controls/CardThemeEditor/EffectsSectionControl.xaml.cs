using CommunityToolkit.WinUI;
using Microsoft.UI.Xaml.Controls;
using WinUIModToggler.ViewModels.CardThemeEditor.Sections;

namespace WinUIModToggler.UI.Views.Controls.CardThemeEditor;

public sealed partial class EffectsSectionControl : UserControl
{
    [GeneratedDependencyProperty]
    public partial EffectsSectionViewModel? ViewModel { get; set; }

    public EffectsSectionControl()
    {
        this.InitializeComponent();
    }
}
