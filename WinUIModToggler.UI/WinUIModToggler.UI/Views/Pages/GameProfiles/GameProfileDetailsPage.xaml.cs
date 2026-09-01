using Microsoft.Extensions.DependencyInjection;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Navigation;
using WinUIModToggler.UI.Models.Navigation;
using WinUIModToggler.UI.Services;
using WinUIModToggler.UI.Utilities;
using WinUIModToggler.ViewModels;

namespace WinUIModToggler.UI.Views.Pages.GameProfiles;

public sealed partial class GameProfileDetailsPage : Page
{
    private readonly AppNavigationService _navService;
    public GameProfileDetailsPageViewModel ViewModel { get; }

    public GameProfileDetailsPage()
    {
        ViewModel = App.Services.GetRequiredService<GameProfileDetailsPageViewModel>();
        _navService = App.Services.GetRequiredService<AppNavigationService>();

        InitializeComponent();

        Unloaded += GameProfileDetailsPage_Unloaded;
    }

    protected override void OnNavigatedTo(NavigationEventArgs e)
    {
        base.OnNavigatedTo(e);

        if (e.Parameter is NavigationContext context)
        {
            ViewModel.Initialize(context.GameProfileId);
        }
    }

    private void GameProfileDetailsPage_Unloaded(object? sender, RoutedEventArgs e)
    {
        ViewModel.Dispose();
    }

    private void DimensionsSettingsCard_Click(object sender, RoutedEventArgs e)
    {
        _navService.NavigateTo(AppRoute.Dimensions, new NavigationContext
        {
            GameProfileId = ViewModel.GameProfileId
        });
    }

    private void CharactersSettingsCard_Click(object sender, RoutedEventArgs e)
    {
        _navService.NavigateTo(AppRoute.Characters, new NavigationContext
        {
            GameProfileId = ViewModel.GameProfileId
        });
    }

    private void EditDisplayNameButton_Click(object sender, RoutedEventArgs e)
    {
        // TODO: Launch your ContentDialog container to update input text safely
    }

    private void OpenFolder_Click(object sender, RoutedEventArgs e)
    {
        ExplorerLauncher.OpenFolder(ViewModel.CurrentModsFolderPath);
    }

    private void ChooseFolder_Click(object sender, RoutedEventArgs e)
    {
        // Pick folder logic can trigger safely via view model command wrappers
        // ViewModel.SelectNewModsFolderAsync();
    }

    private void ProfileStatusToggle_Toggled(object sender, RoutedEventArgs e)
    {
        if (sender is ToggleSwitch toggle)
        {
            ViewModel.ToggleProfileStatus(toggle.IsOn);
        }
    }

    private void CardStyleComboBox_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (sender is ComboBox comboBox)
        {
            //ViewModel.ChangeCardStyle(comboBox.SelectedIndex);
        }
    }

    private void CharacterMods_Click(object sender, RoutedEventArgs e)
    {
        _navService.NavigateTo(AppRoute.CharacterMods, new NavigationContext
        {
            GameProfileId = ViewModel.GameProfileId
        });
    }

    private void OtherMods_Click(object sender, RoutedEventArgs e)
    {
        _navService.NavigateTo(AppRoute.OtherMods, new NavigationContext
        {
            GameProfileId = ViewModel.GameProfileId
        });
    }

    private void UnresolvedMods_Click(object sender, RoutedEventArgs e)
    {
        _navService.NavigateTo(AppRoute.UnresolvedMods, new NavigationContext
        {
            GameProfileId = ViewModel.GameProfileId
        });
    }
}
