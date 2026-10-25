using CommunityToolkit.WinUI.Controls;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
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

    private void NavigateToProfile(GameProfileListItemViewModel profile)
    {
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
