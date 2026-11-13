using Microsoft.Extensions.DependencyInjection;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Navigation;
using WinUIModToggler.UI.Models.Navigation;
using WinUIModToggler.UI.Services;
using WinUIModToggler.UI.Utilities;
using WinUIModToggler.UI.Views.Controls.GameProfiles;
using WinUIModToggler.ViewModels;
using WinUIModToggler.ViewModels.GameProfiles;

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

        ScrollViewer.SetVerticalScrollBarVisibility(PageScrollViewer, ScrollBarVisibility.Auto);

        if (e.Parameter is NavigationContext context)
        {
            ViewModel.Initialize(context.GameProfileId);
        }
    }

    private void GameProfileDetailsPage_Unloaded(object? sender, RoutedEventArgs e)
    {
        ViewModel.Dispose();
    }

    private void NamespaceCard_Click(object sender, RoutedEventArgs e)
    {
        if (sender is NamespaceCard card && (card.ViewModel ?? card.DataContext as NamespaceListItemViewModel) is { } clickedNamespace)
        {
            NavigateToNamespace(clickedNamespace);
        }
    }

    private async void CreateNamespaceConfirm_Click(object sender, RoutedEventArgs e)
    {
        AddNamespaceFlyout.Hide();
        var created = await ViewModel.AddNamespaceForm.SubmitAsync();
        if (created is not null)
        {
            NavigateToNamespace(created);
        }
    }

    private void NavigateToNamespace(NamespaceListItemViewModel ns)
    {
        // Kill the scrollbars completely so they don't render during transition
        ScrollViewer.SetVerticalScrollBarVisibility(PageScrollViewer, ScrollBarVisibility.Hidden);
        ScrollViewer.SetHorizontalScrollBarVisibility(PageScrollViewer, ScrollBarVisibility.Hidden);

        _navService.UpdatePresentation(AppRoute.NamespaceDetails, p =>
        {
            p.Label = $"Namespace: {ns.RoutingKeyword}";
        });

        _navService.NavigateTo(AppRoute.NamespaceDetails, new NavigationContext
        {
            GameProfileId = ViewModel.GameProfileId,
            GameDisplayName = ViewModel.CurrentDisplayName,
            NamespaceRoutingKeyword = ns.RoutingKeyword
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
        ScrollViewer.SetVerticalScrollBarVisibility(PageScrollViewer, ScrollBarVisibility.Hidden);
        ScrollViewer.SetHorizontalScrollBarVisibility(PageScrollViewer, ScrollBarVisibility.Hidden);

        _navService.NavigateTo(AppRoute.CharacterMods, new NavigationContext
        {
            GameProfileId = ViewModel.GameProfileId
        });
    }

    private void OtherMods_Click(object sender, RoutedEventArgs e)
    {
        ScrollViewer.SetVerticalScrollBarVisibility(PageScrollViewer, ScrollBarVisibility.Hidden);
        ScrollViewer.SetHorizontalScrollBarVisibility(PageScrollViewer, ScrollBarVisibility.Hidden);

        _navService.NavigateTo(AppRoute.OtherMods, new NavigationContext
        {
            GameProfileId = ViewModel.GameProfileId
        });
    }

    private void UnresolvedMods_Click(object sender, RoutedEventArgs e)
    {
        ScrollViewer.SetVerticalScrollBarVisibility(PageScrollViewer, ScrollBarVisibility.Hidden);
        ScrollViewer.SetHorizontalScrollBarVisibility(PageScrollViewer, ScrollBarVisibility.Hidden);

        _navService.NavigateTo(AppRoute.UnresolvedMods, new NavigationContext
        {
            GameProfileId = ViewModel.GameProfileId
        });
    }
}
