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

    [ObservableProperty] public partial bool HasEnabledProfiles { get; private set; }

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

        _runtime.EnabledGameProfiles
            .ObserveOnUI(_uiScheduler)
            .Subscribe(SyncGameProfiles);

        _runtime.GameProfileIconChanged
            .ObserveOnUI(_uiScheduler)
            .Subscribe(change => GameProfileSelection.Options
                .FirstOrDefault(option => option.Value == change.ProfileId)
                ?.UpdateIcon(change.IconPath));

        _runtime.SelectedGameProfile
            .ObserveOnUI(_uiScheduler)
            .Subscribe(current =>
            {
                SyncSelectedGame(current);
                LoadingState = LoadingState.Success;
            });
    }

    // ==========================================
    // 🔄 Reactive Synchronization Core
    // ==========================================
    private void SyncGameProfiles(List<GameProfile> profiles)
    {
        for (int i = GameProfileSelection.Options.Count - 1; i >= 0; i--)
        {
            var existingOption = GameProfileSelection.Options[i];
            if (!profiles.Any(p => p.Settings.ProfileId == existingOption.Value))
            {
                GameProfileSelection.Options.RemoveAt(i);
            }
        }

        foreach (var profile in profiles)
        {
            var existing = GameProfileSelection.Options.FirstOrDefault(o => o.Value == profile.Settings.ProfileId);
            if (existing is null)
            {
                var iconPath = _runtime.GetGameProfileIconPath(profile.Settings.ProfileId);
                var option = new StringSelectionOption(
                    profile.Settings.ProfileId,
                    profile.Settings.DisplayName,
                    iconPath);

                GameProfileSelection.Options.Add(option);
            }
            else if (existing.Label != profile.Settings.DisplayName)
            {
                existing.Label = profile.Settings.DisplayName;
            }
        }

        HasEnabledProfiles = profiles.Count > 0;
        SyncSelectedGame(_runtime.CurrentGameProfile);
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
