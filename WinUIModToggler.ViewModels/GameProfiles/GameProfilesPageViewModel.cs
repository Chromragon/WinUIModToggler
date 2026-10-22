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
    public FormGroup<CreateGameProfileFields, Unit> CreateGameProfileForm { get; }

    // ==========================================
    // 🏗️ Lifecycle Constructor & Initialization
    // ==========================================
    public GameProfilesPageViewModel(
        AppRuntimeContext runtime,
        IUiScheduler uiScheduler)
    {
        _runtime = runtime;
        _uiScheduler = uiScheduler;

        GameProfiles = new AdvancedCollectionView(_allGameProfiles);

        GameProfiles.SortDescriptions.Add(
            new SortDescription(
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
            {
                CreateGameProfile(f.DisplayName.Value);
                return Task.CompletedTask;
            })
            .ResetOnSubmit()
            .Build();

        _runtime.GameProfiles
            .ObserveOnUI(_uiScheduler)
            .Subscribe(ProjectGameProfiles)
            .DisposeWith(_disposables);
    }

    // ==========================================
    // 🔄 Domain-to-ViewModel Projection
    // ==========================================
    private void ProjectGameProfiles(List<GameProfile> profiles)
    {
        _allGameProfiles.Clear();

        foreach (var profile in profiles)
        {
            _allGameProfiles.Add(new GameProfileListItemViewModel(
                profile.Settings.ProfileId,
                profile.Settings.DisplayName,
                _runtime.GetGameProfileIconPath(profile.Settings.ProfileId),
                profile.Settings.IsProfileEnabled));
        }

        LoadingState = LoadingState.Success;
    }

    // ==========================================
    // ⚡ Actions
    // ==========================================
    public void CreateGameProfile(string displayName)
    {
        // Placeholder: Game profile creation functionality is not yet implemented
    }
}

public sealed class CreateGameProfileFields
{
    public required FormField<string> DisplayName { get; init; }
}