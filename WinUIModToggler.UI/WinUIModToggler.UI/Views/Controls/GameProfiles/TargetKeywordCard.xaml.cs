using CommunityToolkit.WinUI.Controls;
using Microsoft.UI.Xaml;
using WinUIModToggler.ViewModels.GameProfiles;

namespace WinUIModToggler.UI.Views.Controls.GameProfiles;

public sealed partial class TargetKeywordCard : SettingsCard
{
    public static readonly DependencyProperty ViewModelProperty =
        DependencyProperty.Register(
            nameof(ViewModel),
            typeof(TargetKeywordItemViewModel),
            typeof(TargetKeywordCard),
            new PropertyMetadata(null));

    public TargetKeywordItemViewModel? ViewModel
    {
        get => (TargetKeywordItemViewModel?)GetValue(ViewModelProperty);
        set => SetValue(ViewModelProperty, value);
    }

    public TargetKeywordCard()
    {
        InitializeComponent();
    }

    private void EditFlyout_Opened(object? sender, object e)
    {
        if (ViewModel is not null)
        {
            ViewModel.EditKeywordForm.Fields.Keyword.Value = ViewModel.Keyword;
        }
    }

    private async void RenameKeywordConfirm_Click(object sender, RoutedEventArgs e)
    {
        if (ViewModel is null) return;

        EditFlyout.Hide();
        await ViewModel.EditKeywordForm.SubmitAsync();
    }

    private void RemoveKeywordConfirm_Click(object sender, RoutedEventArgs e)
    {
        DeleteConfirmationFlyout.Hide();
        ViewModel?.Remove();
    }
}
