using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media.Imaging;
using WinUIModToggler.AppRuntime.Models;

namespace WinUIModToggler.ViewModels;

public sealed class GameProfileListItemViewModel
{
    // ==========================================
    // 🎨 UI Presentation & Bindable Properties
    // ==========================================
    public string ProfileId { get; }
    public string DisplayName { get; }
    public IconElement? HeaderIcon { get; }
    public bool IsEnabled { get; }

    // ==========================================
    // 🏗️ Lifecycle Constructor & Initialization
    // ==========================================
    public GameProfileListItemViewModel(GameProfile profile)
    {
        ProfileId = profile.Settings.ProfileId;
        DisplayName = profile.Settings.GameDisplayName;
        HeaderIcon = CreateIconSource(profile);
        IsEnabled = profile.Settings.IsProfileEnabled;
    }

    // ==========================================
    // 🛠️ Asset Parsing Utilities
    // ==========================================
    private static IconElement? CreateIconSource(GameProfile profile)
    {
        string iconPath = Path.Combine(profile.ProfileFolderPath, "Assets", "GameIcon.png");
        if (!File.Exists(iconPath)) return null;

        return new ImageIcon
        {
            Source = new BitmapImage(new Uri(iconPath))
        };
    }
}