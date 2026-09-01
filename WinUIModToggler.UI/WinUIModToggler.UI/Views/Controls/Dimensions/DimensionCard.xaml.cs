using CommunityToolkit.WinUI;
using CommunityToolkit.WinUI.Controls;
using Microsoft.UI.Xaml;
using WinUIModToggler.ViewModels.Dimensions;

namespace WinUIModToggler.UI.Views.Controls.Dimensions;

public sealed partial class DimensionCard : SettingsExpander
{
    [GeneratedDependencyProperty]
    public partial DimensionViewModel? ViewModel { get; set; }

    public DimensionCard()
    {
        this.InitializeComponent();
    }

    private void EditDisplayName_Click(object sender, RoutedEventArgs e)
    {
        ViewModel!.EditDisplayNameForm.Reset();
        EditDisplayNameFlyout.ShowAt(OptionsButton);
    }

    private async void EditDisplayNameConfirm_Click(object sender, RoutedEventArgs e)
    {
        EditDisplayNameFlyout.Hide();
        await ViewModel!.EditDisplayNameForm.SubmitAsync();
    }

    private void DeleteGroup_Click(object sender, RoutedEventArgs e)
    {
        DeleteConfirmationFlyout.ShowAt(OptionsButton);
    }

    private void ConfirmDeleteAction_Click(object sender, RoutedEventArgs e)
    {
        ViewModel!.Delete();
        DeleteConfirmationFlyout.Hide();
    }

    private async void AddValueConfirm_Click(object sender, RoutedEventArgs e)
    {
        AddValueFlyout.Hide();
        await ViewModel!.AddValueForm.SubmitAsync();
    }
}