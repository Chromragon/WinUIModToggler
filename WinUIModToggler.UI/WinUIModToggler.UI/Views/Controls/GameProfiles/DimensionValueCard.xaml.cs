using CommunityToolkit.WinUI.Controls;
using Microsoft.UI.Xaml;
using WinUIModToggler.ViewModels.GameProfiles;

namespace WinUIModToggler.UI.Views.Controls.GameProfiles;

public sealed partial class DimensionValueCard : SettingsCard
{
    public static readonly DependencyProperty ViewModelProperty =
        DependencyProperty.Register(
            nameof(ViewModel),
            typeof(DimensionValueViewModel),
            typeof(DimensionValueCard),
            new PropertyMetadata(null));

    public DimensionValueViewModel? ViewModel
    {
        get => (DimensionValueViewModel?)GetValue(ViewModelProperty);
        set => SetValue(ViewModelProperty, value);
    }

    public DimensionValueCard()
    {
        InitializeComponent();
    }

    private void EditFlyout_Opened(object sender, object e)
    {
        if (ViewModel is not null)
        {
            ViewModel.EditForm.Fields.ValueName.Value = ViewModel.DisplayName;
        }
    }

    private async void RenameValueConfirm_Click(object sender, RoutedEventArgs e)
    {
        if (ViewModel is null) return;

        EditFlyout.Hide();
        await ViewModel.EditForm.SubmitAsync();
    }

    private void RemoveValueConfirm_Click(object sender, RoutedEventArgs e)
    {
        DeleteConfirmationFlyout.Hide();
        ViewModel?.Delete();
    }
}
