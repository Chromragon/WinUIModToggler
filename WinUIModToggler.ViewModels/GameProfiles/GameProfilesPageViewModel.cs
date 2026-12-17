using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.WinUI.Collections;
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

namespace WinUIModToggler.ViewModels;

public sealed partial class GameProfilesPageViewModel : ObservableObject
{
    // ==========================================
    // 📥 Injected Runtime Dependencies
    // ==========================================
    private readonly AppRuntimeContext _runtime;
    private readonly IUiScheduler _uiScheduler;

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

    private readonly ObservableCollection<GameProfileListItemViewModel> _allGameProfiles = [];
    public AdvancedCollectionView GameProfiles { get; }

    // ==========================================
    // 🧪 Validation & Form Infrastructure
    // ==========================================
    public FormGroup<CreateGameProfileFields, GameProfileListItemViewModel> CreateGameProfileForm { get; }

    // ==========================================
    // 🏗️ Lifecycle Constructor & Initialization
    // ==========================================
    public GameProfilesPageViewModel(
        AppRuntimeContext runtime,
        IUiScheduler uiScheduler)
    {
        _runtime = runtime;
        _uiScheduler = uiScheduler;

        GameProfiles = new AdvancedCollectionView(_allGameProfiles, true);

        GameProfiles.SortDescriptions.Add(
            new SortDescription<GameProfileListItemViewModel>(
                nameof(GameProfileListItemViewModel.DisplayName),
                SortDirection.Ascending));

        var fields = new CreateGameProfileFields
        {
            DisplayName = new FormField<string>(
                string.Empty,
                Validators.Required("Profile name cannot be blank."),
                Validators.NoLeadingOrTrailingSpaces(
                    "Profile name cannot start or end with spaces."),
                Validators.Unique(
                    () => _allGameProfiles.Select(p => p.DisplayName),
                    "A profile with this name already exists."))
        };

        CreateGameProfileForm = FormGroup
            .Create(fields)
            .OnSubmit(f =>
                Task.FromResult(CreateGameProfile(f.DisplayName.Value)))
            .ResetOnSubmit()
            .Build();

        _runtime.GameProfiles
            .ObserveOnUI(_uiScheduler)
            .Subscribe(ProjectGameProfiles)
            .DisposeWith(_disposables);

        _runtime.GameProfileIconChanged
            .ObserveOnUI(_uiScheduler)
            .Subscribe(change => _allGameProfiles
                .FirstOrDefault(profile => profile.ProfileId == change.ProfileId)
                ?.UpdateIcon(change.IconPath))
            .DisposeWith(_disposables);
    }

    // ==========================================
    // 🔄 Domain-to-ViewModel Projection
    // ==========================================
    private void ProjectGameProfiles(List<GameProfile> profiles)
    {
        for (int i = _allGameProfiles.Count - 1; i >= 0; i--)
        {
            if (!profiles.Any(p => p.Settings.ProfileId == _allGameProfiles[i].ProfileId))
            {
                _allGameProfiles.RemoveAt(i);
            }
        }

        foreach (var profile in profiles)
        {
            if (_allGameProfiles.FirstOrDefault(p => p.ProfileId == profile.Settings.ProfileId) is { } existing)
            {
                existing.SyncSettings(profile.Settings.DisplayName, profile.Settings.IsProfileEnabled);
                continue;
            }

            _allGameProfiles.Add(new GameProfileListItemViewModel(
                profile.Settings.ProfileId,
                profile.Settings.DisplayName,
                _runtime.GetGameProfileIconPath(profile.Settings.ProfileId),
                profile.Settings.IsProfileEnabled,
                profile.ProfileFolderPath,
                DeleteGameProfile,
                ExportGameProfileAsync));
        }

        LoadingState = LoadingState.Success;
    }

    // ==========================================
    // ⚡ Actions
    // ==========================================
    public GameProfileListItemViewModel CreateGameProfile(string displayName)
    {
        var profile = _runtime.CreateGameProfile(displayName);

        var item = _allGameProfiles.FirstOrDefault(p => p.ProfileId == profile.Settings.ProfileId)
            ?? new GameProfileListItemViewModel(
                profile.Settings.ProfileId,
                profile.Settings.DisplayName,
                _runtime.GetGameProfileIconPath(profile.Settings.ProfileId),
                profile.Settings.IsProfileEnabled,
                profile.ProfileFolderPath,
                DeleteGameProfile,
                ExportGameProfileAsync);

        return item;
    }

    public void DeleteGameProfile(string profileId)
    {
        _runtime.DeleteGameProfile(profileId);

        var item = _allGameProfiles.FirstOrDefault(p => p.ProfileId == profileId);
        if (item is not null)
        {
            _allGameProfiles.Remove(item);
        }
    }

    public Task ExportGameProfileAsync(string profileId, string destinationFilePath)
    {
        return _runtime.ExportGameProfileAsync(profileId, destinationFilePath);
    }

    public async Task<GameProfileListItemViewModel?> ImportGameProfileAsync(string packageFilePath)
    {
        var profile = await _runtime.ImportGameProfileAsync(packageFilePath);

        var item = _allGameProfiles.FirstOrDefault(p => p.ProfileId == profile.Settings.ProfileId)
            ?? new GameProfileListItemViewModel(
                profile.Settings.ProfileId,
                profile.Settings.DisplayName,
                _runtime.GetGameProfileIconPath(profile.Settings.ProfileId),
                profile.Settings.IsProfileEnabled,
                profile.ProfileFolderPath,
                DeleteGameProfile,
                ExportGameProfileAsync);

        return item;
    }
}

public sealed class CreateGameProfileFields
{
    public required FormField<string> DisplayName { get; init; }
}
