using CommunityToolkit.WinUI.Controls;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using WinUIModToggler.UI.Models.Navigation;
using WinUIModToggler.UI.Services;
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
        if (sender is SettingsCard card && card.DataContext is GameProfileListItemViewModel clickedProfile)
        {
            var navService = App.Services.GetRequiredService<AppNavigationService>();

            navService.UpdatePresentation(AppRoute.GameProfileDetails, p =>
            {
                p.Label = clickedProfile.DisplayName;
            });

            navService.NavigateTo(AppRoute.GameProfileDetails, new NavigationContext
            {
                GameProfileId = clickedProfile.ProfileId
            });
        }
    }
}
