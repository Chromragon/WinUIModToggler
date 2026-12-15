using CommunityToolkit.WinUI.Collections;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Navigation;
using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;
using System.Reactive;
using System.Reactive.Linq;
using System.Reactive.Subjects;
using System.Threading;
using System.Threading.Tasks;
using WinUIModToggler.AppRuntime.Models;
using WinUIModToggler.AppRuntime.Services;
using WinUIModToggler.UI.Extensions;
using WinUIModToggler.UI.Models.Navigation;
using WinUIModToggler.UI.Services;
using WinUIModToggler.UI.Utilities;
using WinUIModToggler.UI.Views.Controls.GameProfiles;
using WinUIModToggler.ViewModels.GameProfiles;

namespace WinUIModToggler.UI.Views.Pages.GameProfiles;

public sealed partial class UnresolvedModsPage : Page
{
    private readonly AppRuntimeContext _runtime = App.Services.GetRequiredService<AppRuntimeContext>();
    private readonly ModalService _modal = App.Services.GetRequiredService<ModalService>();
    private readonly ObservableCollection<UnresolvedMod> _folders = [];
    private readonly List<ParsedMod> _inferredMods = [];
    private readonly AdvancedCollectionView _view;
    private readonly Subject<Unit> _foldersResolved = new();
    private IDisposable? _reloadSubscription;
    private string _profileId = string.Empty;

    public UnresolvedModsPage()
    {
        InitializeComponent();
        _view = new AdvancedCollectionView(_folders);
        _view.Filter = item => item is UnresolvedMod folder &&
            (folder.FolderName.Contains(SearchBox.Text.Trim(), StringComparison.CurrentCultureIgnoreCase) ||
             folder.Reason.Contains(SearchBox.Text.Trim(), StringComparison.CurrentCultureIgnoreCase));
        FoldersList.ItemsSource = _view;
    }

    protected override void OnNavigatedTo(NavigationEventArgs e)
    {
        base.OnNavigatedTo(e);
        if (e.Parameter is not NavigationContext context)
            return;

        _profileId = context.GameProfileId;
        _reloadSubscription = _runtime.ObserveProfileModFolderChanges(_profileId)
            .ObserveOnWinUI()
            .Merge(_foldersResolved)
            .StartWith(Unit.Default)
            .Select(_ => Observable.FromAsync(token => LoadAsync(context.GameProfileId, token)))
            .Switch()
            .Subscribe();
    }

    protected override void OnNavigatedFrom(NavigationEventArgs e)
    {
        _reloadSubscription?.Dispose();
        _reloadSubscription = null;
        base.OnNavigatedFrom(e);
    }

    private async Task LoadAsync(string profileId, CancellationToken token)
    {
        try
        {
            var (folders, inferredMods) = await _runtime.ScanUnresolvedModsAsync(profileId, token);
            if (token.IsCancellationRequested)
                return;

            _inferredMods.Clear();
            _inferredMods.AddRange(inferredMods);
            using (_view.DeferRefresh())
            {
                _folders.Clear();
                foreach (var folder in folders)
                    _folders.Add(folder);
            }

            LoadError.IsOpen = false;
            UpdateEmptyMessage();
        }
        catch (OperationCanceledException) when (token.IsCancellationRequested)
        {
        }
        catch (Exception ex)
        {
            if (!token.IsCancellationRequested)
                ShowError(ex.Message);
        }
    }

    private void SearchBox_TextChanged(AutoSuggestBox sender, AutoSuggestBoxTextChangedEventArgs e)
    {
        _view?.RefreshFilter();
        if (_reloadSubscription is not null)
            UpdateEmptyMessage();
    }

    private void OpenFolder_Click(object sender, RoutedEventArgs e)
    {
        if (sender is not Button { Tag: UnresolvedMod folder })
            return;

        try
        {
            ExplorerLauncher.OpenFolder(folder.FolderPath);
        }
        catch (Exception ex)
        {
            ShowError($"Couldn't open the mod folder in File Explorer. {ex.Message}");
        }
    }

    private async void Resolve_Click(object sender, RoutedEventArgs e)
    {
        if (sender is not Button { Tag: UnresolvedMod folder })
            return;

        try
        {
            var profile = _runtime.GetGameProfile(_profileId);
            var parsed = folder.ParsedMod ?? new ParsedMod
            {
                FolderName = folder.FolderName,
                FolderPath = folder.FolderPath,
                IsDisabled = folder.IsDisabled
            };
            var ns = profile.Namespaces.FirstOrDefault(item =>
                string.Equals(item.RoutingKeyword, parsed.NamespaceRoutingKeyword, StringComparison.OrdinalIgnoreCase));
            var original = new ResolvedMod(parsed, ns, null, null);
            var editor = new ModTargetEditorViewModel(profile, original, [], async (change, name, author, version) =>
            {
                await _runtime.ResolveModFolderAsync(profile.Settings.ProfileId, folder.FolderPath, change, name, author, version);
                _foldersResolved.OnNext(Unit.Default);
            }, isResolving: true, knownInferredMods: _inferredMods);

            await _modal.ShowAsync(new ModTargetEditor(editor, _modal.CloseAsync));
        }
        catch (Exception ex)
        {
            ShowError(ex.Message);
        }
    }

    private void UpdateEmptyMessage()
    {
        EmptyMessage.Text = _folders.Count == 0 ? "No unresolved mod folders." : "No folders match your search.";
        EmptyMessage.Visibility = _view.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
    }

    private void ShowError(string message)
    {
        LoadError.Message = message;
        LoadError.IsOpen = true;
    }
}
