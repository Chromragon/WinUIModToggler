using System;
using CommunityToolkit.WinUI.Controls;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Windows.Storage.Pickers;
using WinUIModToggler.AppRuntime.Utilities;
using WinUIModToggler.UI.Models.Navigation;
using WinUIModToggler.UI.Services;
using WinUIModToggler.UI.Views.Controls.GameProfiles;
using WinUIModToggler.ViewModels;

namespace WinUIModToggler.UI.Views.Pages.GameProfiles;

public sealed partial class GameProfilesPage : Page
{
    public GameProfilesPageViewModel ViewModel { get; }

    public GameProfilesPage()
    {
        ViewModel = App.Services.GetRequiredService<GameProfilesPageViewModel>();

        this.InitializeComponent();
    }

    protected override void OnNavigatedTo(Microsoft.UI.Xaml.Navigation.NavigationEventArgs e)
    {
        base.OnNavigatedTo(e);
        ScrollViewer.SetVerticalScrollBarVisibility(GameProfilesList, ScrollBarVisibility.Auto);
        ScrollViewer.SetHorizontalScrollBarVisibility(GameProfilesList, ScrollBarVisibility.Disabled);
    }

    private void GameProfileCard_Click(object sender, RoutedEventArgs e)
    {
        if (sender is GameProfileCard card && (card.ViewModel ?? card.DataContext as GameProfileListItemViewModel) is { } clickedProfile)
        {
            NavigateToProfile(clickedProfile);
        }
    }

    private async void CreateProfileConfirm_Click(object sender, RoutedEventArgs e)
    {
        CreateProfileFlyout.Hide();
        var created = await ViewModel.CreateGameProfileForm.SubmitAsync();
        if (created is not null)
        {
            NavigateToProfile(created);
        }
    }

    private async void ImportProfileButton_Click(object sender, RoutedEventArgs e)
    {
        var picker = new FileOpenPicker();
        var hWnd = WinRT.Interop.WindowNative.GetWindowHandle(App.MainWindow);
        WinRT.Interop.InitializeWithWindow.Initialize(picker, hWnd);

        picker.SuggestedStartLocation = PickerLocationId.Downloads;
        picker.FileTypeFilter.Add(GameProfilePackage.PackageExtension);
        picker.FileTypeFilter.Add(".zip");

        var file = await picker.PickSingleFileAsync();
        if (file is null)
        {
            return;
        }

        try
        {
            var imported = await ViewModel.ImportGameProfileAsync(file.Path);
            if (imported is not null)
            {
                NavigateToProfile(imported);
            }
        }
        catch (Exception ex)
        {
            ContentDialog dialog = new()
            {
                Title = "Import Failed",
                Content = $"Could not import the selected game profile.\n\n{ex.Message}",
                CloseButtonText = "OK",
                XamlRoot = XamlRoot
            };

            await dialog.ShowAsync();
        }
    }

    private void NavigateToProfile(GameProfileListItemViewModel profile)
    {
        // Kill the scrollbars completely so they don't render during transition
        ScrollViewer.SetVerticalScrollBarVisibility(GameProfilesList, ScrollBarVisibility.Hidden);
        ScrollViewer.SetHorizontalScrollBarVisibility(GameProfilesList, ScrollBarVisibility.Hidden);

        var navService = App.Services.GetRequiredService<AppNavigationService>();

        navService.UpdatePresentation(AppRoute.GameProfileDetails, p =>
        {
            p.Label = profile.DisplayName;
        });

        navService.NavigateTo(AppRoute.GameProfileDetails, new NavigationContext
        {
            GameProfileId = profile.ProfileId
        });
    }
}
