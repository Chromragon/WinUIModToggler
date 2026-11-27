using Microsoft.Extensions.DependencyInjection;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Navigation;
using System.Linq;
using System.Threading;
using WinUIModToggler.UI.Models.Navigation;
using WinUIModToggler.UI.Services;
using WinUIModToggler.ViewModels.GameProfiles;

namespace WinUIModToggler.UI.Views.Pages.GameProfiles;

public sealed partial class ModsPage : Page
{
    private readonly AppNavigationService _navigation;
    private CancellationTokenSource? _loadCancellation;
    private ModsListState? _listState;
    private string _profileId = string.Empty;

    public ModsPageViewModel ViewModel { get; }

    public ModsPage()
    {
        ViewModel = App.Services.GetRequiredService<ModsPageViewModel>();
        _navigation = App.Services.GetRequiredService<AppNavigationService>();
        InitializeComponent();
    }

    protected override async void OnNavigatedTo(NavigationEventArgs e)
    {
        base.OnNavigatedTo(e);
        if (e.Parameter is not NavigationContext context)
            return;

        _profileId = context.GameProfileId;
        _listState = context.ModsList;
        _loadCancellation = new CancellationTokenSource();
        ViewModel.SearchText = _listState?.SearchText ?? string.Empty;
        await ViewModel.LoadAsync(_profileId, _listState?.NamespaceKeyword, _loadCancellation.Token);
    }

    protected override void OnNavigatedFrom(NavigationEventArgs e)
    {
        if (_listState is { } state)
        {
            state.SearchText = ViewModel.SearchText;
            state.NamespaceKeyword = ViewModel.NamespaceFilter.SelectedOption?.Value;
        }

        _loadCancellation?.Cancel();
        _loadCancellation?.Dispose();
        _loadCancellation = null;
        base.OnNavigatedFrom(e);
    }

    private void ModCard_Click(object sender, RoutedEventArgs e)
    {
        if (sender is not FrameworkElement { DataContext: ModListItemViewModel mod })
            return;

        _navigation.UpdatePresentation(AppRoute.ModDetails, presentation => presentation.Label = mod.Name);
        _navigation.NavigateTo(AppRoute.ModDetails, new NavigationContext
        {
            GameProfileId = _profileId,
            Mod = mod,
            KnownModNamespaces = ViewModel.NamespaceFilter.Options.Select(option => option.Value).ToArray()
        });
    }
}
