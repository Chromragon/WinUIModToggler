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
    [ObservableProperty] private LoadingState _loadingState = LoadingState.Loading;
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
            var dimensionVm = DimensionViewModel.Create(
                dimension.Key,
                dimension.DisplayName,
                this
            );

            if (dimension.Values != null)
            {
                foreach (var val in dimension.Values)
                {
                    var dimensionValueVm = DimensionValueViewModel.Create(
                        val.Key,
                        val.DisplayName,
                        dimensionVm,
                        this
                    );

                    dimensionVm.Values.Add(dimensionValueVm);
                }
            }

            Dimensions.Add(dimensionVm);
        }

        LoadingState = LoadingState.Success;
    }

    // ==========================================
    // ⚡ Actions
    // ==========================================
    public void AddDimension(string displayName)
    {
        string key = _runtime.AddDimension(GameProfileId, displayName);

        var dimensionVm = DimensionViewModel.Create(
            key,
            displayName: displayName,
            this);

        Dimensions.Add(dimensionVm);
    }

    public void AddValueToDimension(DimensionViewModel dimensionVm, string valueName)
    {
        var key = _runtime.AddDimensionValue(
            GameProfileId,
            dimensionVm.Key,
            valueName);

        var valueVm = DimensionValueViewModel.Create(
            key,
            valueName,
            dimensionVm,
            this);

        dimensionVm.Values.Add(valueVm);
    }

    public void UpdateDimensionName(DimensionViewModel dimensionViewModel, string newDisplayName)
    {
        dimensionViewModel.DisplayName = newDisplayName;
        _runtime.UpdateDimension(GameProfileId, dimensionViewModel.Key, newDisplayName);
    }

    public void RemoveDimension(DimensionViewModel dimensionViewModel)
    {
        Dimensions.Remove(dimensionViewModel);
        _runtime.RemoveDimension(GameProfileId, dimensionViewModel.Key);
    }

    public void RemoveDimensionValue(DimensionViewModel parentDim, DimensionValueViewModel targetValue)
    {
        parentDim.Values.Remove(targetValue);
        _runtime.RemoveDimensionValue(GameProfileId, parentDim.Key, targetValue.Key);
    }

    public void UpdateDimensionValueName(DimensionViewModel parentDim, DimensionValueViewModel targetValue, string newName)
    {
        targetValue.DisplayName = newName.Trim();
        _runtime.UpdateDimensionValue(GameProfileId, parentDim.Key, targetValue.Key, targetValue.DisplayName);
    }
}

public sealed class AddDimensionFields
{
    public required FormField<string> DimensionName { get; init; }
}