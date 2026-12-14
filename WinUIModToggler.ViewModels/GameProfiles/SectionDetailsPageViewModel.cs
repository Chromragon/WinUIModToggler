using CommunityToolkit.Mvvm.ComponentModel;
using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;
using System.Reactive;
using System.Reactive.Disposables;
using System.Reactive.Disposables.Fluent;
using System.Reactive.Linq;
using System.Threading.Tasks;
using WinUIModToggler.AppRuntime.Models;
using WinUIModToggler.AppRuntime.Services;
using WinUIModToggler.UIPrimitives.Extensions;
using WinUIModToggler.UIPrimitives.Forms;
using WinUIModToggler.UIPrimitives.Models;

namespace WinUIModToggler.ViewModels.GameProfiles;

public sealed partial class SectionDetailsPageViewModel : ObservableObject, IDisposable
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
    public string SectionKey { get; private set; } = string.Empty;

    // ==========================================
    // 📦 Domain Context
    // ==========================================
    private GameProfile? _currentGameProfile;
    private SectionDefinition? _currentSection;
    private NamespaceDefinition? _currentNamespace;

    // ==========================================
    // ♻️ Subscription Cleanup Pipeline
    // ==========================================
    private readonly CompositeDisposable _disposables = new();
    public void Dispose() => _disposables.Dispose();

    // ==========================================
    // 🎨 UI Presentation & Bindable Properties
    // ==========================================
    [ObservableProperty]
    public partial LoadingState LoadingState { get; set; } = LoadingState.Loading;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(AddTargetPlaceholder))]
    public partial string DisplayName { get; set; } = string.Empty;

    public string AddTargetPlaceholder
    {
        get
        {
            var compact = string.Concat(DisplayName.Where(c => !char.IsWhiteSpace(c)));
            return string.IsNullOrEmpty(compact) ? "e.g., DefaultAlt" : $"e.g., {compact}Alt";
        }
    }

    [ObservableProperty]
    public partial string? IconPath { get; set; }

    public ObservableCollection<DimensionItemViewModel> Dimensions { get; } = [];
    public ObservableCollection<TargetListItemViewModel> Targets { get; } = [];

    // ==========================================
    // 🧪 Validation & Form Infrastructure
    // ==========================================
    public FormGroup<EditSectionDisplayNameFields, Unit> EditDisplayNameForm { get; private set; } = null!;
    public FormGroup<AddTargetFields, Unit> AddTargetForm { get; private set; } = null!;

    // ==========================================
    // 🔍 UI Data Queries
    // ==========================================
    public IEnumerable<string> GetAvailableKeywords()
    {
        if (_currentGameProfile is null)
        {
            return [];
        }

        // Keywords from other sections in all namespaces
        var global = _currentGameProfile.Namespaces
            .SelectMany(n => n.Sections)
            .Where(s => s.Key != SectionKey)
            .SelectMany(s => s.Targets)
            .SelectMany(t => t.Keywords);

        // Keywords from targets currently in this section
        var local = Targets
            .SelectMany(t => t.Keywords)
            .Select(k => k.Keyword);

        return global.Concat(local).Distinct();
    }

    // ==========================================
    // 🏗️ Lifecycle Constructor & Initialization
    // ==========================================
    public SectionDetailsPageViewModel(
        AppRuntimeContext runtime,
        IUiScheduler uiScheduler)
    {
        _runtime = runtime;
        _uiScheduler = uiScheduler;
    }

    public void Initialize(string gameProfileId, string routingKeyword, string sectionKey)
    {
        GameProfileId = gameProfileId;
        NamespaceRoutingKeyword = routingKeyword;
        SectionKey = sectionKey;

        _runtime.SectionIconChanged
            .Where(change =>
                string.Equals(GameProfileId, change.ProfileId, StringComparison.OrdinalIgnoreCase) &&
                string.Equals(NamespaceRoutingKeyword, change.NamespaceKeyword, StringComparison.OrdinalIgnoreCase) &&
                string.Equals(SectionKey, change.SectionKey, StringComparison.OrdinalIgnoreCase))
            .ObserveOnUI(_uiScheduler)
            .Subscribe(change =>
            {
                if (IconPath == change.IconPath)
                    OnPropertyChanged(nameof(IconPath));
                else
                    IconPath = change.IconPath;
            })
            .DisposeWith(_disposables);

        _runtime.GameProfiles
            .ObserveOnUI(_uiScheduler)
            .Subscribe(profiles =>
            {
                var profile = profiles.FirstOrDefault(p => p.Settings.ProfileId == GameProfileId);
                RefreshSectionDetails(profile);
            })
            .DisposeWith(_disposables);
    }

    // ==========================================
    // 🔄 Domain-to-ViewModel Projection
    // ==========================================
    private void RefreshSectionDetails(GameProfile? profile)
    {
        _currentGameProfile = profile;
        if (profile is null) return;

        _currentNamespace = profile.Namespaces.FirstOrDefault(
            n => string.Equals(n.RoutingKeyword, NamespaceRoutingKeyword, StringComparison.OrdinalIgnoreCase));
        if (_currentNamespace is null) return;

        _currentSection = _currentNamespace.Sections.FirstOrDefault(
            s => string.Equals(s.Key, SectionKey, StringComparison.OrdinalIgnoreCase));
        if (_currentSection is null) return;

        DisplayName = _currentSection.DisplayName;
        IconPath = _runtime.GetSectionIconPath(GameProfileId, NamespaceRoutingKeyword, SectionKey);

        RebuildDimensions();
        SyncTargets();

        var displayNameFields = new EditSectionDisplayNameFields
        {
            DisplayName = new FormField<string>(
                DisplayName,
                Validators.Required("Display name cannot be blank."),
                Validators.NoLeadingOrTrailingSpaces("Display name cannot start or end with spaces."),
                Validators.Unique(
                    () => _currentNamespace.Sections
                        .Where(s => s.Key != SectionKey)
                        .Select(s => s.DisplayName),
                    "A section with this name already exists in this namespace."))
        };

        EditDisplayNameForm = FormGroup
            .Create(displayNameFields)
            .OnSubmit(f =>
            {
                UpdateDisplayName(f.DisplayName.Value);
                return Task.CompletedTask;
            })
            .AcceptChangesOnSubmit()
            .ResetOnSubmit()
            .Build();

        var addTargetFields = new AddTargetFields
        {
            TargetName = new FormField<string>(
                string.Empty,
                Validators.Required("Target name cannot be blank."),
                Validators.NoLeadingOrTrailingSpaces("Target name cannot start or end with spaces."),
                Validators.Unique(
                    () => Targets.Select(t => t.DisplayName),
                    "A target with this name already exists in this section."))
        };

        AddTargetForm = FormGroup
            .Create(addTargetFields)
            .OnSubmit(f =>
            {
                AddTarget(f.TargetName.Value);
                return Task.CompletedTask;
            })
            .ResetOnSubmit()
            .Build();

        LoadingState = LoadingState.Success;
    }

    private void RebuildDimensions()
    {
        var namespaceDef = _currentNamespace;
        var section = _currentSection;
        if (namespaceDef is null || section is null) return;

        Dimensions.Clear();

        foreach (var dimension in namespaceDef.Dimensions)
        {
            var item = new DimensionItemViewModel(
                dimension.Key,
                dimension.DisplayName,
                UpdateSectionDimensionSelection);

            if (dimension.Values is not null)
            {
                foreach (var value in dimension.Values)
                {
                    item.Selection.Options.Add(
                        new StringSelectionOption(
                            value: value.Key,
                            label: value.DisplayName));
                }
            }

            section.Dimensions.TryGetValue(dimension.Key, out var selectedValue);

            item.Selection.SetSelectedOption(
                item.Selection.Options.FirstOrDefault(option => option.Value == selectedValue));

            Dimensions.Add(item);
        }
    }

    private void SyncTargets()
    {
        if (_currentSection is not { } section)
            return;

        SyncItems(Targets, section.Targets, item => item.Id, target => target.Id, CreateTarget,
            (item, target) =>
            {
                item.DisplayName = target.DisplayName;
                SyncKeywords(item, target.Keywords);
            });
    }

    private TargetListItemViewModel CreateTarget(TargetDefinition target)
    {
        string targetId = target.Id;
        return new TargetListItemViewModel(
            targetId,
            target.DisplayName,
            GetAvailableKeywords,
            keyword => AddKeywordToTarget(targetId, keyword),
            name => UpdateTargetDisplayName(targetId, name),
            () => DeleteTarget(targetId),
            () => Targets.Select(item => item.DisplayName));
    }

    private void SyncKeywords(TargetListItemViewModel target, IReadOnlyList<string> keywords) =>
        SyncItems(target.Keywords, keywords, item => item.Keyword, keyword => keyword,
            keyword => new TargetKeywordItemViewModel(
                keyword,
                GetAvailableKeywords,
                (oldKeyword, newKeyword) => UpdateKeywordInTarget(target.Id, oldKeyword, newKeyword),
                removedKeyword => RemoveKeywordFromTarget(target.Id, removedKeyword)),
            (item, keyword) => item.Keyword = keyword);

    private static void SyncItems<TItem, TData>(
        ObservableCollection<TItem> items,
        IReadOnlyList<TData> data,
        Func<TItem, string> itemKey,
        Func<TData, string> dataKey,
        Func<TData, TItem> create,
        Action<TItem, TData> update)
        where TItem : class
    {
        var keys = data.Select(dataKey).ToHashSet(StringComparer.OrdinalIgnoreCase);
        for (int index = items.Count - 1; index >= 0; index--)
        {
            if (!keys.Contains(itemKey(items[index])))
                items.RemoveAt(index);
        }

        for (int index = 0; index < data.Count; index++)
        {
            var entry = data[index];
            string key = dataKey(entry);
            var item = items.Skip(index).FirstOrDefault(candidate =>
                string.Equals(itemKey(candidate), key, StringComparison.OrdinalIgnoreCase));
            if (item is null)
            {
                item = create(entry);
                items.Insert(index, item);
            }
            else
            {
                int currentIndex = items.IndexOf(item);
                if (currentIndex != index)
                    items.Move(currentIndex, index);
            }

            update(item, entry);
        }

        while (items.Count > data.Count)
            items.RemoveAt(items.Count - 1);
    }

    // ==========================================
    // ⚡ Actions
    // ==========================================
    public void UpdateDisplayName(string newDisplayName)
    {
        var cleanedName = newDisplayName.Trim();
        _runtime.UpdateSectionDisplayName(GameProfileId, NamespaceRoutingKeyword, SectionKey, cleanedName);
        DisplayName = cleanedName;
    }

    public void UpdateSectionDimensionSelection(string dimensionKey, StringSelectionOption newSelection)
    {
        var selectedValueId = newSelection?.Value;
        _runtime.SaveSectionDimension(GameProfileId, NamespaceRoutingKeyword, SectionKey, dimensionKey, selectedValueId);
    }

    public async void UpdateSectionIconAsync(string sourceFilePath)
    {
        await Task.Run(() => _runtime.SaveSectionIcon(GameProfileId, NamespaceRoutingKeyword, SectionKey, sourceFilePath));
    }

    public void RemoveSectionIcon()
    {
        _runtime.DeleteSectionIcon(GameProfileId, NamespaceRoutingKeyword, SectionKey);
    }

    public void AddTarget(string targetName)
    {
        _runtime.AddTarget(GameProfileId, NamespaceRoutingKeyword, SectionKey, targetName.Trim());
        SyncTargets();
    }

    public void DeleteTarget(string targetId)
    {
        _runtime.DeleteTarget(GameProfileId, NamespaceRoutingKeyword, SectionKey, targetId);
        SyncTargets();
    }

    public void UpdateTargetDisplayName(string targetId, string newDisplayName)
    {
        _runtime.UpdateTargetDisplayName(GameProfileId, NamespaceRoutingKeyword, SectionKey, targetId, newDisplayName.Trim());
        SyncTargets();
    }

    public void AddKeywordToTarget(string targetId, string newKeyword)
    {
        var targetVm = Targets.FirstOrDefault(t => t.Id == targetId);
        if (targetVm is null) return;

        var cleanedKeyword = newKeyword.Trim();
        var currentKeywords = targetVm.Keywords.Select(k => k.Keyword).ToList();
        if (currentKeywords.Contains(cleanedKeyword, StringComparer.OrdinalIgnoreCase)) return;

        currentKeywords.Add(cleanedKeyword);
        _runtime.UpdateTargetKeywords(GameProfileId, NamespaceRoutingKeyword, SectionKey, targetId, currentKeywords);

        SyncKeywords(targetVm, currentKeywords);
    }

    public void RemoveKeywordFromTarget(string targetId, string targetKeyword)
    {
        var targetVm = Targets.FirstOrDefault(t => t.Id == targetId);
        if (targetVm is null) return;

        var updatedKeywords = targetVm.Keywords
            .Where(k => !string.Equals(k.Keyword, targetKeyword, StringComparison.OrdinalIgnoreCase))
            .Select(k => k.Keyword)
            .ToList();

        _runtime.UpdateTargetKeywords(GameProfileId, NamespaceRoutingKeyword, SectionKey, targetId, updatedKeywords);

        SyncKeywords(targetVm, updatedKeywords);
    }

    public void UpdateKeywordInTarget(string targetId, string oldKeyword, string newKeyword)
    {
        var targetVm = Targets.FirstOrDefault(t => t.Id == targetId);
        if (targetVm is null) return;

        var updatedKeywords = targetVm.Keywords
            .Select(k => string.Equals(k.Keyword, oldKeyword, StringComparison.OrdinalIgnoreCase) ? newKeyword : k.Keyword)
            .ToList();

        _runtime.UpdateTargetKeywords(GameProfileId, NamespaceRoutingKeyword, SectionKey, targetId, updatedKeywords);
    }
}

public sealed class EditSectionDisplayNameFields
{
    public required FormField<string> DisplayName { get; init; }
}

public sealed class AddTargetFields
{
    public required FormField<string> TargetName { get; init; }
}
