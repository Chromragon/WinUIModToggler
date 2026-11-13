using CommunityToolkit.WinUI.Controls;
using Microsoft.UI.Xaml;
using WinUIModToggler.UI.Utilities;
using WinUIModToggler.ViewModels.CardThemes;

namespace WinUIModToggler.UI.Views.Controls.Settings;

public sealed partial class CardThemeCard : SettingsCard
{
    public static readonly DependencyProperty ViewModelProperty =
        DependencyProperty.Register(
            nameof(ViewModel),
            typeof(CardThemeListItemViewModel),
            typeof(CardThemeCard),
            new PropertyMetadata(null));

    public CardThemeListItemViewModel? ViewModel
    {
        get => (CardThemeListItemViewModel?)GetValue(ViewModelProperty);
        set => SetValue(ViewModelProperty, value);
    }

    public CardThemeCard()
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
        if (ViewModel is null)
            return;

        EditDisplayNameFlyout.Hide();
        await ViewModel.EditDisplayNameForm.SubmitAsync();
    }

    private void OpenFolder_Click(object sender, RoutedEventArgs e)
    {
        if (ViewModel is not null && !string.IsNullOrWhiteSpace(ViewModel.FolderPath))
        {
            ExplorerLauncher.OpenFolder(ViewModel.FolderPath);
        }
    }

    private void DeleteTheme_Click(object sender, RoutedEventArgs e)
    {
        if (ViewModel is null || !ViewModel.CanDelete)
            return;

        DeleteConfirmationFlyout.ShowAt(OptionsButton);
    }

    private void ConfirmDeleteAction_Click(object sender, RoutedEventArgs e)
    {
        DeleteConfirmationFlyout.Hide();
        ViewModel?.DeleteTheme();
    }
}
