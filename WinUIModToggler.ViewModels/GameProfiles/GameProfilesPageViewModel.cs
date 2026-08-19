using CommunityToolkit.Mvvm.ComponentModel;
using System.Collections.ObjectModel;
using System.Reactive.Disposables;
using System.Reactive.Disposables.Fluent;
using WinUIModToggler.AppRuntime.Models;
using WinUIModToggler.AppRuntime.Services;
using WinUIModToggler.UIPrimitives.Extensions;

namespace WinUIModToggler.ViewModels;

public sealed class GameProfilesPageViewModel : ObservableObject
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
    public ObservableCollection<GameProfileListItemViewModel> GameProfiles { get; } = [];

    // ==========================================
    // 🏗️ Lifecycle Constructor & Initialization
    // ==========================================
    public GameProfilesPageViewModel(AppRuntimeContext runtime, IUiScheduler uiScheduler)
    {
        _runtime = runtime;
        _uiScheduler = uiScheduler;

        _runtime.AvailableGameProfiles
            .ObserveOnUI(_uiScheduler)
            .Subscribe(profiles => SyncGameProfilesList(profiles))
            .DisposeWith(_disposables);
    }

    // ==========================================
    // 🔄 Reactive Synchronization Core
    // ==========================================
    private void SyncGameProfilesList(List<GameProfile> profiles)
    {
        GameProfiles.Clear();

        foreach (var profile in profiles)
        {
            GameProfiles.Add(new GameProfileListItemViewModel(profile));
        }
    }
}