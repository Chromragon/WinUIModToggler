using System;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Windows.Storage.Pickers;
using WinUIModToggler.AppRuntime.Utilities;
using WinUIModToggler.UI.Utilities;
using WinUIModToggler.ViewModels.CardThemes;

namespace WinUIModToggler.UI.Views.Controls.Settings;

public sealed partial class CardThemeCard : UserControl
{
    public event RoutedEventHandler? Click;

    private void Card_Click(object sender, RoutedEventArgs e) => Click?.Invoke(this, e);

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
        if (ViewModel is not { CanEdit: true } theme)
            return;

        theme.EditDisplayNameForm.Fields.DisplayName.Value = theme.DisplayName;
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

    private async void ExportTheme_Click(object sender, RoutedEventArgs e)
    {
        if (ViewModel is null)
            return;

        var savePicker = new FileSavePicker();
        var hWnd = WinRT.Interop.WindowNative.GetWindowHandle(App.MainWindow);
        WinRT.Interop.InitializeWithWindow.Initialize(savePicker, hWnd);

        savePicker.SuggestedStartLocation = PickerLocationId.Downloads;
        savePicker.FileTypeChoices.Add(CardThemePackage.PackageFilterName, [CardThemePackage.PackageExtension]);
        savePicker.SuggestedFileName = ViewModel.DisplayName;

        var file = await savePicker.PickSaveFileAsync();
        if (file is null)
        {
            return;
        }

        try
        {
            await ViewModel.ExportThemeAsync(file.Path);
        }
        catch (Exception ex)
        {
            ContentDialog dialog = new()
            {
                Title = "Export Failed",
                Content = $"Could not export the selected card theme.\n\n{ex.Message}",
                CloseButtonText = "OK",
                XamlRoot = XamlRoot
            };

            await dialog.ShowAsync();
        }
    }

    private void DuplicateTheme_Click(object sender, RoutedEventArgs e)
    {
        if (ViewModel is null)
            return;

        ViewModel.DuplicateThemeForm.Fields.DisplayName.Value = ViewModel.SuggestDuplicateDisplayName();
        DuplicateThemeFlyout.ShowAt(OptionsButton);
    }

    private async void DuplicateThemeConfirm_Click(object sender, RoutedEventArgs e)
    {
        if (ViewModel is null)
            return;

        DuplicateThemeFlyout.Hide();
        await ViewModel.DuplicateThemeForm.SubmitAsync();
    }

    private void DeleteTheme_Click(object sender, RoutedEventArgs e)
    {
        if (ViewModel is not { CanEdit: true })
            return;

        DeleteConfirmationFlyout.ShowAt(OptionsButton);
    }

    private void ConfirmDeleteAction_Click(object sender, RoutedEventArgs e)
    {
        if (ViewModel is not { CanEdit: true } theme)
            return;

        DeleteConfirmationFlyout.Closed += DeleteAfterFlyoutClosed;
        DeleteConfirmationFlyout.Hide();

        void DeleteAfterFlyoutClosed(object? sender, object args)
        {
            DeleteConfirmationFlyout.Closed -= DeleteAfterFlyoutClosed;
            theme.DeleteTheme();
        }
    }
}
