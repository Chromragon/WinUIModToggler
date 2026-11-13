using CommunityToolkit.Mvvm.ComponentModel;
using System.Collections.ObjectModel;
using System.Reactive;
using System.Reactive.Disposables;
using System.Reactive.Disposables.Fluent;
using System.Reactive.Linq;
using WinUIModToggler.AppRuntime.Models;
using WinUIModToggler.AppRuntime.Services;
using WinUIModToggler.UIPrimitives.Extensions;
using WinUIModToggler.UIPrimitives.Forms;
using WinUIModToggler.UIPrimitives.Models;

namespace WinUIModToggler.ViewModels.GameProfiles;

public sealed partial class DimensionsPageViewModel : ObservableObject, IDisposable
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
    public partial LoadingState LoadingState { get; set; } = LoadingState.Loading;

    public ObservableCollection<DimensionViewModel> Dimensions { get; } = [];

    // ==========================================
    // 🧪 Validation & Form Infrastructure
    // ==========================================
    public FormGroup<AddDimensionFields, Unit> AddDimensionForm { get; private set; } = null!;

    // ==========================================
    // 🏗️ Lifecycle Constructor & Initialization
    // ==========================================
    public DimensionsPageViewModel(AppRuntimeContext runtime, IUiScheduler uiScheduler)
    {
        _runtime = runtime;
        _uiScheduler = uiScheduler;
    }

    public void Initialize(string gameProfileId, string namespaceRoutingKeyword)
    {
        GameProfileId = gameProfileId;
        NamespaceRoutingKeyword = namespaceRoutingKeyword;

        _runtime.GameProfiles
            .Select(profiles => profiles.FirstOrDefault(p => p.Settings.ProfileId == GameProfileId))
            .WhereNotNull()
            .Select(profile => profile.Namespaces.FirstOrDefault(
                n => string.Equals(n.RoutingKeyword, NamespaceRoutingKeyword, StringComparison.OrdinalIgnoreCase)))
            .WhereNotNull()
            .ObserveOnUI(_uiScheduler)
            .Subscribe(SyncNamespaceDimensions)
            .DisposeWith(_disposables);

        var fields = new AddDimensionFields
        {
            DimensionName = new FormField<string>(
                string.Empty,
                Validators.Required("Dimension name cannot be blank."),
                Validators.NoLeadingOrTrailingSpaces(
                    "Dimension name cannot start or end with spaces."),
                Validators.Unique(
                    () => Dimensions.Select(d => d.DisplayName),
                    "A dimension with this name already exists."))
        };

        AddDimensionForm = FormGroup
            .Create(fields)
            .OnSubmit(f =>
            {
                AddDimension(f.DimensionName.Value);
                return Task.CompletedTask;
            })
            .ResetOnSubmit()
            .Build();
    }

    // ==========================================
    // 🔄 Reactive Synchronization Core
    // ==========================================
    private void SyncNamespaceDimensions(NamespaceDefinition ns)
    {
        var domainDimensions = ns.Dimensions ?? [];

        // 1. Remove dimensions no longer in domain
        for (int i = Dimensions.Count - 1; i >= 0; i--)
        {
            if (!domainDimensions.Any(d => string.Equals(d.Key, Dimensions[i].Key, StringComparison.OrdinalIgnoreCase)))
            {
                Dimensions.RemoveAt(i);
            }
        }

        // 2. Add or update dimensions differentially
        foreach (var dimDef in domainDimensions)
        {
            var existing = Dimensions.FirstOrDefault(
                d => string.Equals(d.Key, dimDef.Key, StringComparison.OrdinalIgnoreCase));

            if (existing is null)
            {
                var newDim = CreateDimensionViewModel(dimDef.Key, dimDef.DisplayName);
                if (dimDef.Values != null)
                {
                    foreach (var valDef in dimDef.Values)
                    {
                        newDim.Values.Add(CreateDimensionValueViewModel(valDef.Key, valDef.DisplayName, newDim));
                    }
                }
                Dimensions.Add(newDim);
            }
            else
            {
                if (existing.DisplayName != dimDef.DisplayName)
                {
                    existing.DisplayName = dimDef.DisplayName;
                }

                var domainValues = dimDef.Values ?? [];
                for (int v = existing.Values.Count - 1; v >= 0; v--)
                {
                    if (!domainValues.Any(val => string.Equals(val.Key, existing.Values[v].Key, StringComparison.OrdinalIgnoreCase)))
                    {
                        existing.Values.RemoveAt(v);
                    }
                }

                foreach (var valDef in domainValues)
                {
                    var existingVal = existing.Values.FirstOrDefault(
                        v => string.Equals(v.Key, valDef.Key, StringComparison.OrdinalIgnoreCase));

                    if (existingVal is null)
                    {
                        existing.Values.Add(CreateDimensionValueViewModel(valDef.Key, valDef.DisplayName, existing));
                    }
                    else if (existingVal.DisplayName != valDef.DisplayName)
                    {
                        existingVal.DisplayName = valDef.DisplayName;
                    }
                }
            }
        }

        LoadingState = LoadingState.Success;
    }

    // ==========================================
    // 🏗️ Child ViewModel Factories
    // ==========================================
    private DimensionViewModel CreateDimensionViewModel(string key, string displayName)
    {
        return new DimensionViewModel(
            key,
            displayName,
            addValue: valueName => AddValueToDimension(key, valueName),
            updateDisplayName: newName => UpdateDimensionName(key, newName),
            delete: () => RemoveDimension(key),
            getExistingDimensionNames: () => Dimensions
                .Where(d => d.Key != key)
                .Select(d => d.DisplayName)
        );
    }

    private DimensionValueViewModel CreateDimensionValueViewModel(
        string key,
        string displayName,
        DimensionViewModel parentDim)
    {
        return new DimensionValueViewModel(
            key,
            displayName,
            updateName: newName => UpdateDimensionValueName(parentDim, key, newName),
            delete: () => RemoveDimensionValue(parentDim, key),
            getExistingValueNames: () => parentDim.Values
                .Where(v => v.Key != key)
                .Select(v => v.DisplayName)
        );
    }

    // ==========================================
    // ⚡ Actions
    // ==========================================
    public void AddDimension(string displayName)
    {
        var cleanedName = displayName.Trim();
        string key = _runtime.AddDimension(GameProfileId, NamespaceRoutingKeyword, cleanedName);
        Dimensions.Add(CreateDimensionViewModel(key, cleanedName));
    }

    private void AddValueToDimension(string dimensionKey, string valueName)
    {
        var parentDim = Dimensions.FirstOrDefault(d => d.Key == dimensionKey);
        if (parentDim == null) return;

        var cleanedName = valueName.Trim();
        var key = _runtime.AddDimensionValue(GameProfileId, NamespaceRoutingKeyword, dimensionKey, cleanedName);
        parentDim.Values.Add(CreateDimensionValueViewModel(key, cleanedName, parentDim));
    }

    private void UpdateDimensionName(string dimensionKey, string newDisplayName)
    {
        var cleanedName = newDisplayName.Trim();
        var dimension = Dimensions.FirstOrDefault(d => d.Key == dimensionKey);
        if (dimension != null)
        {
            dimension.DisplayName = cleanedName;
        }

        _runtime.UpdateDimensionDisplayName(GameProfileId, NamespaceRoutingKeyword, dimensionKey, cleanedName);
    }

    private void RemoveDimension(string dimensionKey)
    {
        var dimension = Dimensions.FirstOrDefault(d => d.Key == dimensionKey);
        if (dimension != null)
        {
            Dimensions.Remove(dimension);
        }

        _runtime.DeleteDimension(GameProfileId, NamespaceRoutingKeyword, dimensionKey);
    }

    private void RemoveDimensionValue(DimensionViewModel parentDim, string valueKey)
    {
        var targetValue = parentDim.Values.FirstOrDefault(v => v.Key == valueKey);
        if (targetValue != null)
        {
            parentDim.Values.Remove(targetValue);
        }

        _runtime.DeleteDimensionValue(GameProfileId, NamespaceRoutingKeyword, parentDim.Key, valueKey);
    }

    private void UpdateDimensionValueName(DimensionViewModel parentDim, string valueKey, string newName)
    {
        var cleanName = newName.Trim();
        var targetValue = parentDim.Values.FirstOrDefault(v => v.Key == valueKey);
        if (targetValue != null)
        {
            targetValue.DisplayName = cleanName;
        }

        _runtime.UpdateDimensionValueDisplayName(GameProfileId, NamespaceRoutingKeyword, parentDim.Key, valueKey, cleanName);
    }
}

public sealed class AddDimensionFields
{
    public required FormField<string> DimensionName { get; init; }
}
