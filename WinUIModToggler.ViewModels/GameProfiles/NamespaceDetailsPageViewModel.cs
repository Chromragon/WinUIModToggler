using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.WinUI.Collections;
using System.Collections.ObjectModel;
using System.Reactive.Disposables;
using System.Reactive.Disposables.Fluent;
using System.Reactive.Linq;
using WinUIModToggler.AppRuntime.Models;
using WinUIModToggler.AppRuntime.Services;
using WinUIModToggler.UIPrimitives.Extensions;
using WinUIModToggler.UIPrimitives.Forms;
using WinUIModToggler.UIPrimitives.Models;

namespace WinUIModToggler.ViewModels.GameProfiles;

public sealed partial class NamespaceDetailsPageViewModel : ObservableObject, IDisposable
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
    public string NamespaceRoutingKeyword { get; private set; } = string.Empty;

    // ==========================================
    // ♻️ Subscription Cleanup Pipeline
    // ==========================================
    private readonly CompositeDisposable _disposables = new();
    public void Dispose() => _disposables.Dispose();

    // ==========================================
    // 🎨 UI Presentation & Bindable Properties
    // ==========================================
    [ObservableProperty]
    public partial LoadingState LoadingState { get; private set; } = LoadingState.Loading;

    [ObservableProperty]
    public partial string ProfileDisplayName { get; private set; } = string.Empty;

    [ObservableProperty]
    public partial string SearchText { get; set; } = string.Empty;

    partial void OnSearchTextChanged(string value)
    {
        Sections.RefreshFilter();
    }

    private readonly ObservableCollection<SectionListItemViewModel> _allSections = [];
    public AdvancedCollectionView Sections { get; }

    // ==========================================
    // 🧪 Validation & Form Infrastructure
    // ==========================================
    public FormGroup<AddSectionFields, SectionListItemViewModel> AddSectionForm { get; }

    // ==========================================
    // 🏗️ Lifecycle Constructor & Initialization
    // ==========================================
    public NamespaceDetailsPageViewModel(
        AppRuntimeContext runtime,
        IUiScheduler uiScheduler)
    {
        _runtime = runtime;
        _uiScheduler = uiScheduler;

        Sections = new AdvancedCollectionView(_allSections);
        Sections.SortDescriptions.Add(
            new SortDescription<SectionListItemViewModel>(
                nameof(SectionListItemViewModel.DisplayName),
                SortDirection.Ascending));

        Sections.Filter = item =>
        {
            if (string.IsNullOrWhiteSpace(SearchText))
            {
                return true;
            }

            if (item is SectionListItemViewModel vm)
            {
                return vm.DisplayName.Contains(SearchText.Trim(), StringComparison.OrdinalIgnoreCase);
            }

            return true;
        };

        var fields = new AddSectionFields
        {
            DisplayName = new FormField<string>(
                string.Empty,
                Validators.Required("Section name cannot be blank."),
                Validators.NoLeadingOrTrailingSpaces("Section name cannot start or end with spaces."),
                Validators.Unique(
                    () => _allSections.Select(s => s.DisplayName),
                    "A section with this name already exists."))
        };

        AddSectionForm = FormGroup
            .Create(fields)
            .OnSubmit(f => Task.FromResult(CreateSection(f.DisplayName.Value)))
            .ResetOnSubmit()
            .Build();
    }

    public void Initialize(string gameProfileId, string routingKeyword)
    {
        GameProfileId = gameProfileId;
        NamespaceRoutingKeyword = routingKeyword;

        _runtime.GameProfiles
            .ObserveOnUI(_uiScheduler)
            .Subscribe(SyncSections)
            .DisposeWith(_disposables);
    }

    // ==========================================
    // 🔄 Domain-to-ViewModel Projection
    // ==========================================
    private void SyncSections(List<GameProfile> profiles)
    {
        var profile = profiles.FirstOrDefault(p => p.Settings.ProfileId == GameProfileId);
        if (profile is null)
        {
            return;
        }

        ProfileDisplayName = profile.Settings.DisplayName;

        var namespaceDef = profile.Namespaces.FirstOrDefault(
            n => string.Equals(n.RoutingKeyword, NamespaceRoutingKeyword, StringComparison.OrdinalIgnoreCase));

        if (namespaceDef is null)
        {
            return;
        }

        // Differential update for sections list
        for (int i = _allSections.Count - 1; i >= 0; i--)
        {
            if (!namespaceDef.Sections.Any(s => string.Equals(s.Key, _allSections[i].SectionKey, StringComparison.OrdinalIgnoreCase)))
            {
                _allSections.RemoveAt(i);
            }
        }

        foreach (var sec in namespaceDef.Sections)
        {
            var existingIndex = -1;
            for (int i = 0; i < _allSections.Count; i++)
            {
                if (string.Equals(_allSections[i].SectionKey, sec.Key, StringComparison.OrdinalIgnoreCase))
                {
                    existingIndex = i;
                    break;
                }
            }

            var iconPath = _runtime.GetSectionIconPath(GameProfileId, NamespaceRoutingKeyword, sec.Key);

            if (existingIndex == -1)
            {
                _allSections.Add(new SectionListItemViewModel(
                    sec.Key,
                    sec.DisplayName,
                    iconPath,
                    sec.Targets.Count,
                    DeleteSection));
            }
            else
            {
                var existing = _allSections[existingIndex];
                if (existing.DisplayName != sec.DisplayName
                    || existing.IconPath != iconPath
                    || existing.TargetsCount != sec.Targets.Count)
                {
                    _allSections[existingIndex] = new SectionListItemViewModel(
                        sec.Key,
                        sec.DisplayName,
                        iconPath,
                        sec.Targets.Count,
                        DeleteSection);
                }
            }
        }

        LoadingState = LoadingState.Success;
    }

    // ==========================================
    // ⚡ Actions
    // ==========================================
    public SectionListItemViewModel CreateSection(string displayName)
    {
        var cleanedName = displayName.Trim();
        var sec = _runtime.CreateSection(GameProfileId, NamespaceRoutingKeyword, cleanedName);
        var iconPath = _runtime.GetSectionIconPath(GameProfileId, NamespaceRoutingKeyword, sec.Key);

        var item = _allSections.FirstOrDefault(
            s => string.Equals(s.SectionKey, sec.Key, StringComparison.OrdinalIgnoreCase))
            ?? new SectionListItemViewModel(
                sec.Key,
                sec.DisplayName,
                iconPath,
                sec.Targets.Count,
                DeleteSection);

        return item;
    }

    public void DeleteSection(string sectionKey)
    {
        _runtime.DeleteSection(GameProfileId, NamespaceRoutingKeyword, sectionKey);

        var item = _allSections.FirstOrDefault(
            s => string.Equals(s.SectionKey, sectionKey, StringComparison.OrdinalIgnoreCase));

        if (item is not null)
        {
            _allSections.Remove(item);
        }
    }
}

public sealed class AddSectionFields
{
    public required FormField<string> DisplayName { get; init; }
}
