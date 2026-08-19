using CommunityToolkit.Mvvm.ComponentModel;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media.Imaging;
using System.Reactive.Concurrency;
using System.Reactive.Disposables;
using System.Reactive.Disposables.Fluent;
using System.Reactive.Linq;
using WinUIModToggler.AppRuntime.Models;
using WinUIModToggler.AppRuntime.Services;
using WinUIModToggler.UIPrimitives.Extensions;

namespace WinUIModToggler.ViewModels;

public sealed partial class GameProfileDetailsPageViewModel : ObservableObject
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
    // 🎨 Observable UI State Properties
    // ==========================================
    [ObservableProperty] private bool isProfileEnabled;
    [ObservableProperty] private string currentDisplayName = "Loading...";
    [ObservableProperty] private string currentModsFolderPath = "No folder selected";
    [ObservableProperty] private string selectedCardStyleId = string.Empty;
    [ObservableProperty] private IconElement? gameIcon;

    // ==========================================
    // 🏗️ Lifecycle Constructor & Initialization
    // ==========================================
    public GameProfileDetailsPageViewModel(AppRuntimeContext runtime, IUiScheduler uiScheduler)
    {
        _runtime = runtime;
        _uiScheduler = uiScheduler;
    }

    public void Initialize(string gameProfileId)
    {
        GameProfileId = gameProfileId;

        // Stream pipeline intercepts updates from the central runtime context
        _runtime.AvailableGameProfiles
            .Select(profiles => profiles.FirstOrDefault(p => p.Settings.ProfileId == GameProfileId))
            .Where(profile => profile != null)
            .ObserveOnUI(_uiScheduler)
            .Subscribe(profile => ApplyRuntimeState(profile!))
            .DisposeWith(_disposables);
    }

    // ==========================================
    // 🔄 Reactive Synchronization Core
    // ==========================================
    private void ApplyRuntimeState(GameProfile profile)
    {
        // Toolkit-generated setters internally verify equality before raising PropertyChanged.
        IsProfileEnabled = profile.Settings.IsProfileEnabled;
        CurrentDisplayName = profile.Settings.GameDisplayName;
        CurrentModsFolderPath = profile.Settings.ModsFolderPath;
        SelectedCardStyleId = profile.Settings.SelectedCardStyleId;
        GameIcon = CreateIconSource(profile);
    }

    private static IconElement? CreateIconSource(GameProfile profile)
    {
        string iconPath = Path.Combine(profile.ProfileFolderPath, "Assets", "GameIcon.png");
        if (!File.Exists(iconPath)) return null;

        return new ImageIcon { Source = new BitmapImage(new Uri(iconPath)) };
    }

    // ==========================================
    // ⚡ Actions
    // ==========================================
    public void ToggleProfileStatus(bool isEnabled)
    {
        // if (_profileId == null || IsProfileEnabled == isEnabled) return;
        // _runtime.UpdateProfileSetting(_profileId, p => p.Settings.IsProfileEnabled = isEnabled);
    }

    public void ChangeCardStyle(string cardStyleId)
    {
        // if (_profileId == null || SelectedCardStyleIndex == styleIndex) return;
        // _runtime.UpdateProfileSetting(_profileId, p => p.Settings.SelectedCardStyleIndex = styleIndex);
    }
}