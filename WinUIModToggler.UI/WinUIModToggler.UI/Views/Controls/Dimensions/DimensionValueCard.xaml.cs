using CommunityToolkit.WinUI.Controls;
using Microsoft.UI.Xaml;
using WinUIModToggler.ViewModels.Dimensions;

namespace WinUIModToggler.UI.Views.Controls.Dimensions;

public sealed partial class DimensionValueCard : SettingsCard
{
    private DimensionValueViewModel ViewModel => (DataContext as DimensionValueViewModel)!;

    public DimensionValueCard()
    {
        this.InitializeComponent();
    }

    private async void RenameValueConfirm_Click(object sender, RoutedEventArgs e)
    {
        EditFlyout.Hide();

        await ViewModel.EditForm.SubmitAsync();
    }

    private void RemoveValueConfirm_Click(object sender, RoutedEventArgs e)
    {
        DeleteConfirmationFlyout.Hide();

        ViewModel.Delete();
    }
}