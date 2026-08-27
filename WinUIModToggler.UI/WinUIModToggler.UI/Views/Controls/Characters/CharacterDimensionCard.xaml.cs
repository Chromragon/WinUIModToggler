using CommunityToolkit.WinUI.Controls;
using Microsoft.UI.Xaml;
using WinUIModToggler.ViewModels.Characters;

namespace WinUIModToggler.UI.Views.Controls.Characters;

public sealed partial class CharacterDimensionCard : SettingsCard
{
    public static readonly DependencyProperty ViewModelProperty =
        DependencyProperty.Register(
            nameof(ViewModel),
            typeof(DimensionItemViewModel),
            typeof(CharacterDimensionCard),
            new PropertyMetadata(null));

    public CharacterDimensionCard()
    {
        this.InitializeComponent();
    }

    public DimensionItemViewModel? ViewModel
    {
        get => (DimensionItemViewModel?)GetValue(ViewModelProperty);
        set => SetValue(ViewModelProperty, value);
    }
}