using CommunityToolkit.WinUI.Controls;
using Microsoft.UI.Xaml;
using WinUIModToggler.ViewModels.GameProfiles;

namespace WinUIModToggler.UI.Views.Controls.GameProfiles;

public sealed partial class DimensionCard : SettingsExpander
{
    public static readonly DependencyProperty ViewModelProperty =
        DependencyProperty.Register(
            nameof(ViewModel),
            typeof(DimensionViewModel),
            typeof(DimensionCard),
            new PropertyMetadata(null));

    public DimensionViewModel? ViewModel
    {
        get => (DimensionViewModel?)GetValue(ViewModelProperty);
        set => SetValue(ViewModelProperty, value);
    }

    public DimensionCard()
    {
        InitializeComponent();
    }

    private void EditDisplayName_Click(object sender, RoutedEventArgs e)
    {
        if (ViewModel is not null)
        {
            ViewModel.EditDisplayNameForm.Fields.DisplayName.Value = ViewModel.DisplayName;
        }

        EditDisplayNameFlyout.ShowAt(OptionsButton);
    }

    private async void EditDisplayNameConfirm_Click(object sender, RoutedEventArgs e)
    {
        if (ViewModel is null) return;

        EditDisplayNameFlyout.Hide();
        await ViewModel.EditDisplayNameForm.SubmitAsync();
    }

    private void DeleteDimension_Click(object sender, RoutedEventArgs e)
    {
        DeleteConfirmationFlyout.ShowAt(OptionsButton);
    }

    private void ConfirmDeleteAction_Click(object sender, RoutedEventArgs e)
    {
        DeleteConfirmationFlyout.Hide();
        ViewModel?.Delete();
    }

    private async void AddValueConfirm_Click(object sender, RoutedEventArgs e)
    {
        if (ViewModel is null) return;

        AddValueFlyout.Hide();
        await ViewModel.AddValueForm.SubmitAsync();
    }
}
