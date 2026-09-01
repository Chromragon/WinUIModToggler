using CommunityToolkit.WinUI;
using CommunityToolkit.WinUI.Controls;
using Microsoft.UI.Xaml;
using WinUIModToggler.ViewModels.Characters;

namespace WinUIModToggler.UI.Views.Controls.Characters;

public sealed partial class CharacterOutfitCard : SettingsExpander
{
    [GeneratedDependencyProperty]
    public partial OutfitItemViewModel? ViewModel { get; set; }

    public CharacterOutfitCard()
    {
        this.InitializeComponent();
    }

    private async void AddKeywordConfirm_Click(object sender, RoutedEventArgs e)
    {
        AddKeywordFlyout.Hide();
        await ViewModel!.AddKeywordForm.SubmitAsync();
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
        await ViewModel!.EditOutfitNameForm.SubmitAsync();
    }

    private void ConfirmDeleteAction_Click(object sender, RoutedEventArgs e)
    {
        DeleteConfirmationFlyout.Hide();
        ViewModel!.Delete();
    }
}