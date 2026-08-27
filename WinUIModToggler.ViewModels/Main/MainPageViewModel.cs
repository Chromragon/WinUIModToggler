using CommunityToolkit.Mvvm.ComponentModel;
using System.Reactive.Linq;
using WinUIModToggler.AppRuntime.Models;
using WinUIModToggler.AppRuntime.Services;
using WinUIModToggler.UIPrimitives.Extensions;
using WinUIModToggler.UIPrimitives.Models;

namespace WinUIModToggler.ViewModels;

public sealed partial class MainPageViewModel : ObservableObject
{
    // ==========================================
    // 📥 Injected Runtime Dependencies
    // ==========================================
    private readonly AppRuntimeContext _runtime;
    private readonly IUiScheduler _uiScheduler;

    // ==========================================
    // 🎨 UI Presentation & Bindable Properties
    // ==========================================
    public Selection<StringSelectionOption> GameProfileSelection { get; }

    [ObservableProperty] public partial LoadingState LoadingState { get; set; } = LoadingState.Loading;

    // ==========================================
    // 🏗️ Lifecycle Constructor & Initialization
    // ==========================================
    public MainPageViewModel(
        AppRuntimeContext runtime,
        IUiScheduler uiScheduler)
    {
        _runtime = runtime;
        _uiScheduler = uiScheduler;

        GameProfileSelection = new Selection<StringSelectionOption>(SelectGameProfile);

        _runtime.AvailableGameProfiles
            .ObserveOnUI(_uiScheduler)
            .Subscribe(SyncGameProfiles);

        // Only triggers when CurrentGameProfile emits, passing both the current profile and latest profiles
        _runtime.CurrentGameProfile
            .WithLatestFrom(_runtime.AvailableGameProfiles, (current, profiles) => (current, profiles))
            .ObserveOnUI(_uiScheduler)
            .Subscribe(pair =>
            {
                // Guaranteed to have profiles available here
                SyncSelectedGame(pair.current);
                LoadingState = LoadingState.Success;
            });
    }

    // ==========================================
    // 🔄 Reactive Synchronization Core
    // ==========================================
    private void SyncGameProfiles(List<GameProfile> profiles)
    {
        GameProfileSelection.Options.Clear();

        foreach (var profile in profiles)
        {
            var iconPath = _runtime.GetGameProfileIconPath(
                profile.Settings.ProfileId);

            var option = new StringSelectionOption(
                profile.Settings.ProfileId,
                profile.Settings.GameDisplayName,
                iconPath);

            GameProfileSelection.Options.Add(option);
        }
    }

    private void SyncSelectedGame(GameProfile? activeProfile)
    {
        if (activeProfile is null)
        {
            GameProfileSelection.SetSelectedOption(null);
            return;
        }

        var option =
            GameProfileSelection.Options.FirstOrDefault(option =>
                option.Value == activeProfile.Settings.ProfileId);

        if (option != GameProfileSelection.SelectedOption) { 
            GameProfileSelection.SetSelectedOption(option);
        }
    }

    // ==========================================
    // ⚡ Actions
    // ==========================================
    public void SelectGameProfile(StringSelectionOption? option)
    {
        if (option is null)
        {
            _runtime.ClearSelectedGame();
            return;
        }

        _runtime.SelectGameProfile(option.Value);
    }
}