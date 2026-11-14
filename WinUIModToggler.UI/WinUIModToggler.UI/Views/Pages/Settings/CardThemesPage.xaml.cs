using System;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Windows.Storage.Pickers;
using WinUIModToggler.AppRuntime.Utilities;
using WinUIModToggler.UI.Services;
using WinUIModToggler.UI.Views.Controls.Settings;
using WinUIModToggler.ViewModels.CardThemes;

namespace WinUIModToggler.UI.Views.Pages.Settings;

public sealed partial class CardThemesPage : Page
{
    public CardThemesPageViewModel ViewModel { get; }

    public CardThemesPage()
    {
        ViewModel = App.Services.GetRequiredService<CardThemesPageViewModel>();

        InitializeComponent();
    }

    private void CardThemeCard_Click(object sender, RoutedEventArgs e)
    {
        if (sender is CardThemeCard { ViewModel: { } themeVm })
        {
            App.Services.GetRequiredService<CardThemeEditorService>().OpenEditor(themeVm.ThemeId);
        }
    }

    private async void CreateThemeConfirm_Click(object sender, RoutedEventArgs e)
    {
        CreateThemeFlyout.Hide();
        await ViewModel.CreateCardThemeForm.SubmitAsync();
    }

    private async void ImportThemeButton_Click(object sender, RoutedEventArgs e)
    {
        var picker = new FileOpenPicker();
        var hWnd = WinRT.Interop.WindowNative.GetWindowHandle(App.MainWindow);
        WinRT.Interop.InitializeWithWindow.Initialize(picker, hWnd);

        picker.SuggestedStartLocation = PickerLocationId.Downloads;
        picker.FileTypeFilter.Add(CardThemePackage.PackageExtension);

        var file = await picker.PickSingleFileAsync();
        if (file is null)
        {
            return;
        }

        try
        {
            await ViewModel.ImportCardThemeAsync(file.Path);
        }
        catch (Exception ex)
        {
            ContentDialog dialog = new()
            {
                Title = "Import Failed",
                Content = $"Could not import the selected card theme.\n\n{ex.Message}",
                CloseButtonText = "OK",
                XamlRoot = XamlRoot
            };

            await dialog.ShowAsync();
        }
    }
}
