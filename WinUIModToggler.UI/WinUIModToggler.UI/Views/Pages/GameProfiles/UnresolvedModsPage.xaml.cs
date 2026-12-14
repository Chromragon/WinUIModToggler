using CommunityToolkit.WinUI.Collections;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Navigation;
using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;
using System.Threading;
using WinUIModToggler.AppRuntime.Models;
using WinUIModToggler.AppRuntime.Services;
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
    private CancellationTokenSource? _load;
    private string _profileId = string.Empty;

    public UnresolvedModsPage()
    {
        InitializeComponent();
        _view = new AdvancedCollectionView(_folders);
        _view.Filter = item => item is UnresolvedMod folder &&
            (folder.FolderName.Contains(SearchBox.Text.Trim(), StringComparison.CurrentCultureIgnoreCase) ||
             folder.Reason.Contains(SearchBox.Text.Trim(), StringComparison.CurrentCultureIgnoreCase));
        FoldersList.ItemsSource = _view;
        Unloaded += (_, _) =>
        {
            _load?.Cancel();
            _load?.Dispose();
            _load = null;
        };
    }

    protected override async void OnNavigatedTo(NavigationEventArgs e)
    {
        base.OnNavigatedTo(e);
        if (e.Parameter is not NavigationContext context)
            return;

        _profileId = context.GameProfileId;
        _load = new CancellationTokenSource();
        var token = _load.Token;
        try
        {
            var (folders, inferredMods) = await _runtime.ScanUnresolvedModsAsync(_profileId, token);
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
        if (_load is not null)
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
                var resolved = await _runtime.ResolveModFolderAsync(_profileId, folder.FolderPath, change, name, author, version);
                if (!resolved.IsNamespaceManaged)
                    _inferredMods.Add(resolved.Mod);
                _folders.Remove(folder);
                UpdateEmptyMessage();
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
