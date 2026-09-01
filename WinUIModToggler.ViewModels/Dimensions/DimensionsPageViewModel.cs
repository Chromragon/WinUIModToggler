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

namespace WinUIModToggler.ViewModels.Dimensions;

public partial class DimensionsPageViewModel : ObservableObject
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

    public void Initialize(string gameProfileId)
    {
        GameProfileId = gameProfileId;

        _runtime.AvailableGameProfiles
            .Select(profiles => profiles.FirstOrDefault(p => p.Settings.ProfileId == GameProfileId))
            .WhereNotNull()
            .ObserveOnUI(_uiScheduler)
            .Subscribe(profile => SyncTargetProfileData(profile))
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
    private void SyncTargetProfileData(GameProfile profile)
    {
        var currentDimensions = profile.Dimensions ?? [];
        Dimensions.Clear();

        foreach (var dimension in currentDimensions)
        {
            var dimensionVm = CreateDimensionViewModel(dimension.Key, dimension.DisplayName);

            if (dimension.Values != null)
            {
                foreach (var val in dimension.Values)
                {
                    var valueVm = CreateDimensionValueViewModel(val.Key, val.DisplayName, dimensionVm);
                    dimensionVm.Values.Add(valueVm);
                }
            }

            Dimensions.Add(dimensionVm);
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
        string key = _runtime.AddDimension(GameProfileId, displayName);
        Dimensions.Add(CreateDimensionViewModel(key, displayName));
    }

    private void AddValueToDimension(string dimensionKey, string valueName)
    {
        var parentDim = Dimensions.FirstOrDefault(d => d.Key == dimensionKey);
        if (parentDim == null) return;

        var key = _runtime.AddDimensionValue(GameProfileId, dimensionKey, valueName);
        parentDim.Values.Add(CreateDimensionValueViewModel(key, valueName, parentDim));
    }

    private void UpdateDimensionName(string dimensionKey, string newDisplayName)
    {
        var dimension = Dimensions.FirstOrDefault(d => d.Key == dimensionKey);
        if (dimension != null)
        {
            dimension.DisplayName = newDisplayName;
        }

        _runtime.UpdateDimension(GameProfileId, dimensionKey, newDisplayName);
    }

    private void RemoveDimension(string dimensionKey)
    {
        var dimension = Dimensions.FirstOrDefault(d => d.Key == dimensionKey);
        if (dimension != null)
        {
            Dimensions.Remove(dimension);
        }

        _runtime.RemoveDimension(GameProfileId, dimensionKey);
    }

    private void RemoveDimensionValue(DimensionViewModel parentDim, string valueKey)
    {
        var targetValue = parentDim.Values.FirstOrDefault(v => v.Key == valueKey);
        if (targetValue != null)
        {
            parentDim.Values.Remove(targetValue);
        }

        _runtime.RemoveDimensionValue(GameProfileId, parentDim.Key, valueKey);
    }

    private void UpdateDimensionValueName(DimensionViewModel parentDim, string valueKey, string newName)
    {
        var cleanName = newName.Trim();
        var targetValue = parentDim.Values.FirstOrDefault(v => v.Key == valueKey);
        if (targetValue != null)
        {
            targetValue.DisplayName = cleanName;
        }

        _runtime.UpdateDimensionValue(GameProfileId, parentDim.Key, valueKey, cleanName);
    }
}

public sealed class AddDimensionFields
{
    public required FormField<string> DimensionName { get; init; }
}