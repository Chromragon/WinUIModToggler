using CommunityToolkit.WinUI.Controls;
using Microsoft.UI.Xaml;
using WinUIModToggler.ViewModels.Dimensions;

namespace WinUIModToggler.UI.Views.Controls.Dimensions;

public sealed partial class DimensionCard : SettingsExpander
{
    public static readonly DependencyProperty ViewModelProperty =
        DependencyProperty.Register(
            nameof(ViewModel),
            typeof(DimensionViewModel),
            typeof(DimensionCard),
            new PropertyMetadata(null));

    public DimensionViewModel ViewModel
    {
        get => (DimensionViewModel)GetValue(ViewModelProperty);
        set => SetValue(ViewModelProperty, value);
    }

    public DimensionCard()
    {
        this.InitializeComponent();
    }

    private void EditDisplayName_Click(object sender, RoutedEventArgs e)
    {
        ViewModel.EditDisplayNameForm.Reset();
        EditDisplayNameFlyout.ShowAt(OptionsButton);
    }

    private async void EditDisplayNameConfirm_Click(object sender, RoutedEventArgs e)
    {
        EditDisplayNameFlyout.Hide();
        await ViewModel.EditDisplayNameForm.SubmitAsync();
    }

    private void DeleteGroup_Click(object sender, RoutedEventArgs e)
    {
        DeleteConfirmationFlyout.ShowAt(OptionsButton);
    }

    private void ConfirmDeleteAction_Click(object sender, RoutedEventArgs e)
    {
        ViewModel.Delete();
        DeleteConfirmationFlyout.Hide();
    }

    private async void AddValueConfirm_Click(object sender, RoutedEventArgs e)
    {
        AddValueFlyout.Hide();
        await ViewModel.AddValueForm.SubmitAsync();
    }
}