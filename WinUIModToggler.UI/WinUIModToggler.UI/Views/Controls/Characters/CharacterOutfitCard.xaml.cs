using CommunityToolkit.WinUI.Controls;
using Microsoft.UI.Xaml;
using WinUIModToggler.ViewModels.Characters;

namespace WinUIModToggler.UI.Views.Controls.Characters;

public sealed partial class CharacterOutfitCard : SettingsExpander
{
    public static readonly DependencyProperty ViewModelProperty =
        DependencyProperty.Register(
            nameof(ViewModel),
            typeof(OutfitItemViewModel),
            typeof(CharacterOutfitCard),
            new PropertyMetadata(null));

    public OutfitItemViewModel? ViewModel
    {
        get => (OutfitItemViewModel?)GetValue(ViewModelProperty);
        set => SetValue(ViewModelProperty, value);
    }

    public CharacterOutfitCard()
    {
        this.InitializeComponent();

        // Keep DataContext synced to ViewModel DP if setting DataContext externally
        this.DataContextChanged += (s, e) =>
        {
            if (e.NewValue is OutfitItemViewModel vm)
            {
                ViewModel = vm;
            }
        };
    }

    private async void AddKeywordConfirm_Click(object sender, RoutedEventArgs e)
    {
        AddKeywordFlyout.Hide();
        if (ViewModel != null)
        {
            await ViewModel.AddKeywordForm.SubmitAsync();
        }
    }

    private void EditDisplayName_Click(object sender, RoutedEventArgs e)
    {
        EditDisplayNameFlyout.ShowAt(OptionsButton);
    }

    private void DeleteOutfit_Click(object sender, RoutedEventArgs e)
    {
        DeleteConfirmationFlyout.ShowAt(OptionsButton);
    }

    private async void EditDisplayNameConfirm_Click(object sender, RoutedEventArgs e)
    {
        EditDisplayNameFlyout.Hide();
        if (ViewModel != null)
        {
            await ViewModel.EditOutfitNameForm.SubmitAsync();
        }
    }

    private void ConfirmDeleteAction_Click(object sender, RoutedEventArgs e)
    {
        DeleteConfirmationFlyout.Hide();
        ViewModel?.Delete();
    }
}