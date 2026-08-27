using Microsoft.Extensions.DependencyInjection;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Navigation;
using System;
using Windows.Storage.Pickers;
using WinRT.Interop;
using WinUIModToggler.UI.Models.Navigation;
using WinUIModToggler.UI.Services;
using WinUIModToggler.ViewModels.Characters;

namespace WinUIModToggler.UI.Views.Pages.GameProfiles;

public sealed partial class CharacterDetailsPage : Page
{
    public CharacterDetailsPageViewModel ViewModel { get; }
    private readonly AppNavigationService _navService;

    public CharacterDetailsPage()
    {
        ViewModel = App.Services.GetRequiredService<CharacterDetailsPageViewModel>();
        _navService = App.Services.GetRequiredService<AppNavigationService>();

        InitializeComponent();

        Unloaded += CharacterDetailsPage_Unloaded;
    }

    protected override void OnNavigatedTo(NavigationEventArgs e)
    {
        base.OnNavigatedTo(e);

        if (e.Parameter is not NavigationContext context)
        {
            throw new ArgumentException(
                $"Navigation to {nameof(CharacterDetailsPage)} requires a non-null {nameof(NavigationContext)} parameter.",
                nameof(e));
        }

        ViewModel.Initialize(context.GameProfileId, context.CharacterKey);
    }

    private void CharacterDetailsPage_Unloaded(object? sender, RoutedEventArgs e)
    {
        ViewModel.Dispose();
    }

    // ==========================================
    // ⚡ Event Handlers
    // ==========================================
    private async void EditDisplayNameConfirm_Click(object sender, RoutedEventArgs e)
    {
        EditDisplayNameFlyout.Hide();
        await ViewModel.EditDisplayNameForm.SubmitAsync();
        _navService.UpdatePresentation(AppRoute.CharacterDetails, p => p.Label = ViewModel.DisplayName);
    }

    private void RemoveIcon_Click(object sender, RoutedEventArgs e)
    {
        ViewModel.RemoveCharacterIcon();
    }

    private async void AddOutfitConfirm_Click(object sender, RoutedEventArgs e)
    {
        AddOutfitFlyout.Hide();
        await ViewModel.AddOutfitForm.SubmitAsync();
    }

    private async void SelectIcon_Click(object sender, RoutedEventArgs e)
    {
        var picker = new FileOpenPicker();

        // 🪟 Retrieve the window handle (HWND) for WinUI 3 Desktop Picker initialization
        var hwnd = WindowNative.GetWindowHandle(App.MainWindow);
        InitializeWithWindow.Initialize(picker, hwnd);

        picker.ViewMode = PickerViewMode.Thumbnail;
        //picker.SuggestedStartLocation = PickerLocationId.PicturesLibrary;

        picker.FileTypeFilter.Add(".png");
        picker.FileTypeFilter.Add(".webp");
        picker.FileTypeFilter.Add(".jpg");
        picker.FileTypeFilter.Add(".jpeg");

        var file = await picker.PickSingleFileAsync();
        if (file is not null)
        {
            // Pass the picked absolute disk path directly to the ViewModel action
            ViewModel.UpdateCharacterIconAsync(file.Path);
        }
    }
}