using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.WinUI.Collections;
using System.Collections.ObjectModel;
using WinUIModToggler.AppRuntime.Models;
using WinUIModToggler.AppRuntime.Services;
using WinUIModToggler.AppRuntime.Utilities;
using WinUIModToggler.UIPrimitives.Models;

namespace WinUIModToggler.ViewModels.GameProfiles;

public sealed partial class ModsPageViewModel : ObservableObject
{
    private readonly AppRuntimeContext _runtime;
    private readonly ObservableCollection<ModListItemViewModel> _allMods = [];

    public AdvancedCollectionView Mods { get; }
    public Selection<StringSelectionOption> NamespaceFilter { get; }

    [ObservableProperty]
    public partial string SearchText { get; set; } = string.Empty;

    [ObservableProperty]
    public partial LoadingState LoadingState { get; private set; } = LoadingState.Loading;

    [ObservableProperty]
    public partial string? LoadError { get; private set; }

    [ObservableProperty]
    public partial string? EmptyMessage { get; private set; }

    public ModsPageViewModel(AppRuntimeContext runtime)
    {
        _runtime = runtime;
        Mods = new AdvancedCollectionView(_allMods) { Filter = MatchesFilter };
        NamespaceFilter = new Selection<StringSelectionOption>(option =>
        {
            if (option is null)
                NamespaceFilter.SetSelectedOption(NamespaceFilter.Options.FirstOrDefault());

            RefreshFilter();
        });

        NamespaceFilter.Options.Add(new StringSelectionOption(string.Empty, "All"));
        NamespaceFilter.SetSelectedOption(NamespaceFilter.Options[0]);
    }

    public async Task LoadAsync(string profileId, string? selectedNamespace, CancellationToken cancellationToken)
    {
        if (LoadingState != LoadingState.Success)
            LoadingState = LoadingState.Loading;
        LoadError = null;

        try
        {
            var profile = _runtime.GetGameProfile(profileId);
            var rows = await Task.Run(() => ReadMods(profile, cancellationToken), cancellationToken);
            cancellationToken.ThrowIfCancellationRequested();

            var namespaces = profile.Namespaces.Select(value => value.RoutingKeyword)
                .Concat(rows.Select(row => row.Namespace))
                .Where(name => !string.IsNullOrWhiteSpace(name))
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .Order(StringComparer.OrdinalIgnoreCase);

            using (Mods.DeferRefresh())
            {
                while (NamespaceFilter.Options.Count > 1)
                    NamespaceFilter.Options.RemoveAt(NamespaceFilter.Options.Count - 1);
                foreach (string name in namespaces)
                    NamespaceFilter.Options.Add(new StringSelectionOption(name, name));

                var selectedOption = NamespaceFilter.Options.FirstOrDefault(option =>
                    string.Equals(option.Value, selectedNamespace, StringComparison.OrdinalIgnoreCase));
                NamespaceFilter.SetSelectedOption(selectedOption ?? NamespaceFilter.Options[0]);

                _allMods.Clear();
                foreach (var row in rows)
                    _allMods.Add(row);
            }

            UpdateEmptyMessage();
            LoadingState = LoadingState.Success;
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or InvalidOperationException)
        {
            if (!cancellationToken.IsCancellationRequested)
            {
                LoadError = $"Couldn't load mods. {ex.Message}";
                LoadingState = LoadingState.Error;
            }
        }
    }

    private static List<ModListItemViewModel> ReadMods(GameProfile profile, CancellationToken cancellationToken)
    {
        var scan = ModScanner.ScanMods(profile);
        var resolvedMods = ModResolver.Resolve(scan.ParsedMods, profile);
        var icons = new Dictionary<(NamespaceDefinition, SectionDefinition), string?>();
        var rows = new List<ModListItemViewModel>(resolvedMods.Count);

        foreach (var resolved in resolvedMods)
        {
            cancellationToken.ThrowIfCancellationRequested();
            string? icon = null;
            if (resolved is { NamespaceDefinition: { } ns, SectionDefinition: { } section }
                && !icons.TryGetValue((ns, section), out icon))
            {
                icon = GameProfileAssets.GetSectionIconPath(ns.NamespaceFolderPath, section.Key);
                icons.Add((ns, section), icon);
            }

            rows.Add(new ModListItemViewModel(resolved, icon));
        }

        return rows.OrderBy(row => row.Name, StringComparer.OrdinalIgnoreCase)
            .ThenBy(row => row.FolderName, StringComparer.OrdinalIgnoreCase)
            .ToList();
    }

    partial void OnSearchTextChanged(string value) => RefreshFilter();

    private void RefreshFilter()
    {
        Mods.RefreshFilter();
        if (LoadingState == LoadingState.Success)
            UpdateEmptyMessage();
    }

    private void UpdateEmptyMessage()
    {
        EmptyMessage = Mods.Count != 0 ? null
            : _allMods.Count == 0 ? "No interpreted mods found in this profile."
            : "No mods match your filters.";
    }

    private bool MatchesFilter(object item)
    {
        var mod = (ModListItemViewModel)item;
        string? selectedNamespace = NamespaceFilter.SelectedOption?.Value;
        if (!string.IsNullOrEmpty(selectedNamespace)
            && !string.Equals(mod.Namespace, selectedNamespace, StringComparison.OrdinalIgnoreCase))
        {
            return false;
        }

        string search = SearchText.Trim();
        return search.Length == 0
            || mod.FolderName.Contains(search, StringComparison.OrdinalIgnoreCase)
            || mod.Description.Contains(search, StringComparison.OrdinalIgnoreCase)
            || mod.TargetName.Contains(search, StringComparison.OrdinalIgnoreCase);
    }
}
