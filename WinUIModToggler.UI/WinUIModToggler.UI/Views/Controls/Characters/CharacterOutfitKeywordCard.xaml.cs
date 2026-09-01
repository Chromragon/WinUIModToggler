using CommunityToolkit.WinUI;
using CommunityToolkit.WinUI.Controls;
using Microsoft.UI.Xaml;
using WinUIModToggler.ViewModels.Characters;

namespace WinUIModToggler.UI.Views.Controls.Characters;

public sealed partial class CharacterOutfitKeywordCard : SettingsCard
{
    [GeneratedDependencyProperty]
    public partial OutfitKeywordViewModel? ViewModel { get; set; }

    public CharacterOutfitKeywordCard()
    {
        this.InitializeComponent();
    }

    private void EditFlyout_Opened(object sender, object e)
    {
        ViewModel!.EditKeywordForm.Reset();
    }

    private async void RenameKeywordConfirm_Click(object sender, RoutedEventArgs e)
    {
        EditFlyout.Hide();
        await ViewModel!.EditKeywordForm.SubmitAsync();
    }

    private void RemoveKeywordConfirm_Click(object sender, RoutedEventArgs e)
    {
        DeleteConfirmationFlyout.Hide();
        ViewModel!.Remove();
    }
}