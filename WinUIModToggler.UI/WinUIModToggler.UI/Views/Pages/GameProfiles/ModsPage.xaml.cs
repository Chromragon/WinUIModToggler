using Microsoft.Extensions.DependencyInjection;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Navigation;
using System;
using System.Linq;
using System.Reactive;
using System.Reactive.Linq;
using WinUIModToggler.AppRuntime.Services;
using WinUIModToggler.UI.Extensions;
using WinUIModToggler.UI.Models.Navigation;
using WinUIModToggler.UI.Services;
using WinUIModToggler.UI.Utilities;
using WinUIModToggler.UIPrimitives.Models;
using WinUIModToggler.ViewModels.GameProfiles;

namespace WinUIModToggler.UI.Views.Pages.GameProfiles;

public sealed partial class ModsPage : Page
{
    private readonly AppNavigationService _navigation;
    private readonly AppRuntimeContext _runtime = App.Services.GetRequiredService<AppRuntimeContext>();
    private IDisposable? _reloadSubscription;
    private ModsListState? _listState;
    private string _profileId = string.Empty;

    public ModsPageViewModel ViewModel { get; }

    public ModsPage()
    {
        ViewModel = App.Services.GetRequiredService<ModsPageViewModel>();
        _navigation = App.Services.GetRequiredService<AppNavigationService>();
        InitializeComponent();
    }

    protected override void OnNavigatedTo(NavigationEventArgs e)
    {
        base.OnNavigatedTo(e);
        if (e.Parameter is not NavigationContext context)
            return;

        _profileId = context.GameProfileId;
        _listState = context.ModsList;
        ViewModel.SearchText = _listState?.SearchText ?? string.Empty;
        _reloadSubscription = _runtime.ObserveProfileModFolderChanges(_profileId)
            .StartWith(Unit.Default)
            .ObserveOnWinUI()
            .Select((_, index) => Observable.FromAsync(token => ViewModel.LoadAsync(context.GameProfileId,
                index == 0 || ViewModel.LoadingState != LoadingState.Success
                    ? _listState?.NamespaceKeyword
                    : ViewModel.NamespaceFilter.SelectedOption?.Value, token)))
            .Switch()
            .Subscribe();
    }

    protected override void OnNavigatedFrom(NavigationEventArgs e)
    {
        if (_listState is { } state)
        {
            state.SearchText = ViewModel.SearchText;
            state.NamespaceKeyword = ViewModel.NamespaceFilter.SelectedOption?.Value;
        }

        _reloadSubscription?.Dispose();
        _reloadSubscription = null;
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

    private void OpenFolder_Click(object sender, RoutedEventArgs e)
    {
        if (sender is not Button { Tag: ModListItemViewModel mod })
            return;

        OpenFolderError.IsOpen = false;
        try
        {
            ExplorerLauncher.OpenFolder(mod.FolderPath);
        }
        catch (Exception ex)
        {
            OpenFolderError.Message = $"Couldn't open the mod folder in File Explorer. {ex.Message}";
            OpenFolderError.IsOpen = true;
        }
    }
}
