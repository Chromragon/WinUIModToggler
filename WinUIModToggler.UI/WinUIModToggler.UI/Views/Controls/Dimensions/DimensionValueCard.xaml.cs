using CommunityToolkit.WinUI.Controls;
using Microsoft.UI.Xaml;
using WinUIModToggler.ViewModels.Dimensions;

namespace WinUIModToggler.UI.Views.Controls.Dimensions;

public sealed partial class DimensionValueCard : SettingsCard
{
    public static readonly DependencyProperty ViewModelProperty =
        DependencyProperty.Register(
            nameof(ViewModel),
            typeof(DimensionValueViewModel),
            typeof(DimensionValueCard),
            new PropertyMetadata(null));

    public DimensionValueViewModel ViewModel
    {
        get => (DimensionValueViewModel)GetValue(ViewModelProperty);
        set => SetValue(ViewModelProperty, value);
    }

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