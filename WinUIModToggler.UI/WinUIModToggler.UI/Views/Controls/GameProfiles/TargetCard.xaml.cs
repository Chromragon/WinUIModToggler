using CommunityToolkit.WinUI.Controls;
using Microsoft.UI.Xaml;
using WinUIModToggler.ViewModels.GameProfiles;

namespace WinUIModToggler.UI.Views.Controls.GameProfiles;

public sealed partial class TargetCard : SettingsExpander
{
    public static readonly DependencyProperty ViewModelProperty =
        DependencyProperty.Register(
            nameof(ViewModel),
            typeof(TargetListItemViewModel),
            typeof(TargetCard),
            new PropertyMetadata(null));

    public TargetListItemViewModel? ViewModel
    {
        get => (TargetListItemViewModel?)GetValue(ViewModelProperty);
        set => SetValue(ViewModelProperty, value);
    }

    public TargetCard()
    {
        InitializeComponent();
    }

    private async void AddKeywordConfirm_Click(object sender, RoutedEventArgs e)
    {
        if (ViewModel is null) return;

        AddKeywordFlyout.Hide();
        await ViewModel.AddKeywordForm.SubmitAsync();
    }

    private void EditDisplayName_Click(object sender, RoutedEventArgs e)
    {
        if (ViewModel is not null)
        {
            ViewModel.EditTargetNameForm.Fields.TargetName.Value = ViewModel.DisplayName;
        }

        EditDisplayNameFlyout.ShowAt(OptionsButton);
    }

    private async void EditDisplayNameConfirm_Click(object sender, RoutedEventArgs e)
    {
        if (ViewModel is null) return;

        EditDisplayNameFlyout.Hide();
        await ViewModel.EditTargetNameForm.SubmitAsync();
    }

    private void DeleteTarget_Click(object sender, RoutedEventArgs e)
    {
        DeleteConfirmationFlyout.ShowAt(OptionsButton);
    }

    private void ConfirmDeleteAction_Click(object sender, RoutedEventArgs e)
    {
        DeleteConfirmationFlyout.Hide();
        ViewModel?.Delete();
    }
}
