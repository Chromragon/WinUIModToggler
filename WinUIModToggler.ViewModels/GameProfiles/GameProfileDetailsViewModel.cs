using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.WinUI.Collections;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media.Imaging;
using System.Collections.ObjectModel;
using System.Reactive.Disposables;
using System.Reactive.Disposables.Fluent;
using System.Reactive.Linq;
using WinUIModToggler.AppRuntime.Models;
using WinUIModToggler.AppRuntime.Services;
using WinUIModToggler.UIPrimitives.Extensions;
using WinUIModToggler.UIPrimitives.Forms;
using WinUIModToggler.UIPrimitives.Models;
using WinUIModToggler.ViewModels.GameProfiles;

namespace WinUIModToggler.ViewModels;

public sealed partial class GameProfileDetailsPageViewModel : ObservableObject, IDisposable
{
    // ==========================================
    // 📥 Injected Runtime Dependencies
    // ==========================================
    private readonly AppRuntimeContext _runtime;
    private readonly IUiScheduler _uiScheduler;

    // ==========================================
    // 🧭 Navigation Context 
    // ==========================================
    public string GameProfileId { get; private set; } = string.Empty;

    // ==========================================
    // ♻️ Subscription Cleanup Pipeline
    // ==========================================
    private readonly CompositeDisposable _disposables = new();
    public void Dispose() => _disposables.Dispose();

    // ==========================================
    // 🎨 Observable UI State Properties
    // ==========================================
    [ObservableProperty] public partial bool IsProfileEnabled { get; set; }
    [ObservableProperty] public partial string CurrentDisplayName { get; set; } = "Loading...";
    [ObservableProperty] public partial string CurrentModsFolderPath { get; set; } = "No folder selected";
    [ObservableProperty] public partial string SelectedCardStyleId { get; set; } = string.Empty;
    [ObservableProperty] public partial IconElement? GameIcon { get; set; }

    // ==========================================
    // 🏷️ Namespace Interpretation State
    // ==========================================
    public Selection<StringSelectionOption> PrimaryNamespaceSelection { get; }

    private readonly ObservableCollection<NamespaceListItemViewModel> _allNamespaces = [];
    public AdvancedCollectionView Namespaces { get; }

    public FormGroup<AddNamespaceFields, NamespaceListItemViewModel> AddNamespaceForm { get; }

    // ==========================================
    // 🏗️ Lifecycle Constructor & Initialization
    // ==========================================
    public GameProfileDetailsPageViewModel(AppRuntimeContext runtime, IUiScheduler uiScheduler)
    {
        _runtime = runtime;
        _uiScheduler = uiScheduler;

        Namespaces = new AdvancedCollectionView(_allNamespaces);
        Namespaces.SortDescriptions.Add(
            new SortDescription(
                nameof(NamespaceListItemViewModel.RoutingKeyword),
                SortDirection.Ascending));

        PrimaryNamespaceSelection = new Selection<StringSelectionOption>(OnPrimaryNamespaceSelectionChanged);

        var fields = new AddNamespaceFields
        {
            RoutingKeyword = new FormField<string>(
                string.Empty,
                Validators.Required("Routing keyword cannot be blank."),
                Validators.NoLeadingOrTrailingSpaces("Routing keyword cannot start or end with spaces."),
                Validators.ValidRoutingKeyword(
                    "Routing keyword contains characters or names that cannot be used in folder names.",
                    "Routing keyword cannot contain '[', ']', '(', ')', or '-' (reserved for mod folder naming)."),
                Validators.Unique(
                    () => _allNamespaces.Select(n => n.RoutingKeyword),
                    "A namespace with this routing keyword already exists."))
        };

        AddNamespaceForm = FormGroup
            .Create(fields)
            .OnSubmit(f => Task.FromResult(CreateNamespace(f.RoutingKeyword.Value)))
            .ResetOnSubmit()
            .Build();
    }

    public void Initialize(string gameProfileId)
    {
        GameProfileId = gameProfileId;

        // Stream pipeline intercepts updates from the central runtime context
        _runtime.GameProfiles
            .Select(profiles => profiles.FirstOrDefault(p => p.Settings.ProfileId == GameProfileId))
            .Where(profile => profile != null)
            .ObserveOnUI(_uiScheduler)
            .Subscribe(profile => ApplyRuntimeState(profile!))
            .DisposeWith(_disposables);
    }

    // ==========================================
    // 🔄 Reactive Synchronization Core
    // ==========================================
    private void ApplyRuntimeState(GameProfile profile)
    {
        IsProfileEnabled = profile.Settings.IsProfileEnabled;
        CurrentDisplayName = profile.Settings.DisplayName;
        CurrentModsFolderPath = profile.Settings.ModsFolderPath;
        SelectedCardStyleId = profile.Settings.SelectedCardStyleId;
        GameIcon = CreateIconSource(profile);

        SyncNamespaces(profile);
    }

    private void SyncNamespaces(GameProfile profile)
    {
        // Differential update for namespaces list
        for (int i = _allNamespaces.Count - 1; i >= 0; i--)
        {
            if (!profile.Namespaces.Any(n => string.Equals(n.RoutingKeyword, _allNamespaces[i].RoutingKeyword, StringComparison.OrdinalIgnoreCase)))
            {
                _allNamespaces.RemoveAt(i);
            }
        }

        foreach (var ns in profile.Namespaces)
        {
            var existing = _allNamespaces.FirstOrDefault(
                n => string.Equals(n.RoutingKeyword, ns.RoutingKeyword, StringComparison.OrdinalIgnoreCase));

            if (existing is null)
            {
                _allNamespaces.Add(new NamespaceListItemViewModel(
                    ns.RoutingKeyword,
                    ns.Sections.Count,
                    ns.Dimensions.Count,
                    DeleteNamespace));
            }
            else if (existing.SectionsCount != ns.Sections.Count || existing.DimensionsCount != ns.Dimensions.Count)
            {
                int index = _allNamespaces.IndexOf(existing);
                _allNamespaces[index] = new NamespaceListItemViewModel(
                    ns.RoutingKeyword,
                    ns.Sections.Count,
                    ns.Dimensions.Count,
                    DeleteNamespace);
            }
        }

        // Differential update for primary namespace dropdown options
        for (int i = PrimaryNamespaceSelection.Options.Count - 1; i >= 0; i--)
        {
            var opt = PrimaryNamespaceSelection.Options[i];
            if (!profile.Namespaces.Any(n => string.Equals(n.RoutingKeyword, opt.Value, StringComparison.OrdinalIgnoreCase)))
            {
                PrimaryNamespaceSelection.Options.RemoveAt(i);
            }
        }

        foreach (var ns in profile.Namespaces)
        {
            if (!PrimaryNamespaceSelection.Options.Any(o => string.Equals(o.Value, ns.RoutingKeyword, StringComparison.OrdinalIgnoreCase)))
            {
                PrimaryNamespaceSelection.Options.Add(new StringSelectionOption(ns.RoutingKeyword, ns.RoutingKeyword));
            }
        }

        var currentPrimary = profile.Settings.PrimaryNamespaceRoutingKeyword;
        var selectedOpt = PrimaryNamespaceSelection.Options.FirstOrDefault(
            o => string.Equals(o.Value, currentPrimary, StringComparison.OrdinalIgnoreCase));

        if (selectedOpt != PrimaryNamespaceSelection.SelectedOption)
        {
            PrimaryNamespaceSelection.SetSelectedOption(selectedOpt);
        }
    }

    private void OnPrimaryNamespaceSelectionChanged(StringSelectionOption? option)
    {
        if (option is not null && !string.IsNullOrEmpty(GameProfileId))
        {
            _runtime.SetPrimaryNamespace(GameProfileId, option.Value);
        }
    }

    public NamespaceListItemViewModel CreateNamespace(string routingKeyword)
    {
        var cleanedKeyword = routingKeyword.Trim();
        var ns = _runtime.CreateNamespace(GameProfileId, cleanedKeyword);

        var item = _allNamespaces.FirstOrDefault(
            n => string.Equals(n.RoutingKeyword, ns.RoutingKeyword, StringComparison.OrdinalIgnoreCase))
            ?? new NamespaceListItemViewModel(
                ns.RoutingKeyword,
                ns.Sections.Count,
                ns.Dimensions.Count,
                DeleteNamespace);

        return item;
    }

    public void DeleteNamespace(string routingKeyword)
    {
        _runtime.DeleteNamespace(GameProfileId, routingKeyword);

        var item = _allNamespaces.FirstOrDefault(
            n => string.Equals(n.RoutingKeyword, routingKeyword, StringComparison.OrdinalIgnoreCase));

        if (item is not null)
        {
            _allNamespaces.Remove(item);
        }
    }

    private static IconElement? CreateIconSource(GameProfile profile)
    {
        string iconPath = Path.Combine(profile.ProfileFolderPath, "Assets", "GameIcon.png");
        if (!File.Exists(iconPath)) return null;

        return new ImageIcon { Source = new BitmapImage(new Uri(iconPath)) };
    }

    // ==========================================
    // ⚡ Actions
    // ==========================================
    public void ToggleProfileStatus(bool isEnabled)
    {
        // if (_profileId == null || IsProfileEnabled == isEnabled) return;
        // _runtime.UpdateProfileSetting(_profileId, p => p.Settings.IsProfileEnabled = isEnabled);
    }

    public void ChangeCardStyle(string cardStyleId)
    {
        // if (_profileId == null || SelectedCardStyleIndex == styleIndex) return;
        // _runtime.UpdateProfileSetting(_profileId, p => p.Settings.SelectedCardStyleIndex = styleIndex);
    }
}