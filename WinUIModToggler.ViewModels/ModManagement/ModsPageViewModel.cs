using CommunityToolkit.Mvvm.ComponentModel;
using System.Reactive.Concurrency;
using System.Reactive.Disposables;
using System.Reactive.Disposables.Fluent;
using System.Reactive.Linq;
using WinUIModToggler.AppRuntime.Models;
using WinUIModToggler.AppRuntime.Services;
using WinUIModToggler.UIPrimitives.Extensions;
using WinUIModToggler.UIPrimitives.Models;

public sealed partial class ModsPageViewModel : ObservableObject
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

    [ObservableProperty]
    public partial int CharacterModsCount { get; set; }

    [ObservableProperty]
    public partial int OtherModsCount { get; set; }

    [ObservableProperty]
    public partial int UnresolvedModsCount { get; set; }

    // ==========================================
    // 🏗️ Lifecycle Constructor & Initialization
    // ==========================================
    public ModsPageViewModel(AppRuntimeContext runtime, IUiScheduler uiScheduler)
    {
        _runtime = runtime;
        _uiScheduler = uiScheduler;
    }

    public void Initialize(string gameProfileId)
    {
        GameProfileId = gameProfileId;

        _runtime.ParsedMods
            .CombineLatest(
                _runtime.UnresolvedMods,
                _runtime.AvailableGameProfiles,
                (mods, unresolvedMods, profiles) => (
                    Mods: mods,
                    UnresolvedMods: unresolvedMods,
                    Profile: profiles.First(p => p.Settings.ProfileId == GameProfileId)))
            .ObserveOnUI(_uiScheduler)
            .Subscribe(x => RefreshCounts(
                x.Mods,
                x.UnresolvedMods,
                x.Profile))
            .DisposeWith(_disposables);
    }

    // ==========================================
    // 📊 Domain-to-ViewModel Projection
    // ==========================================
    private void RefreshCounts(
    IReadOnlyCollection<Mod> mods,
    IReadOnlyCollection<UnresolvedMod> unresolvedMods,
    GameProfile profile)
    {
        CharacterModsCount = 0;
        OtherModsCount = 0;
        UnresolvedModsCount = unresolvedMods.Count;

        foreach (var mod in mods)
        {
            if (string.Equals(
                    mod.TargetNamespace,
                    "Character",
                    StringComparison.OrdinalIgnoreCase))
            {
                if (_runtime.ResolveMod(mod, profile) is not null)
                {
                    CharacterModsCount++;
                }
            }
            else
            {
                OtherModsCount++;
            }
        }

        LoadingState = LoadingState.Success;
    }
}