using Microsoft.Extensions.DependencyInjection;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using System;
using System.Linq;
using WinUIModToggler.AppRuntime.Models;
using WinUIModToggler.AppRuntime.Services;
using WinUIModToggler.UI.Extensions;

namespace WinUIModToggler.UI.Views.Controls.Settings;

public sealed partial class LaunchGameProfileCard : UserControl
{
    private readonly AppRuntimeContext _runtime = App.Services.GetRequiredService<AppRuntimeContext>();
    private IDisposable? _profilesSubscription;

    public LaunchGameProfileCard()
    {
        InitializeComponent();
        UpdateLabel();
        LaunchProfileMode.SelectionChanged += (_, _) => UpdateFlyout();
        LaunchProfilePicker.SelectionChanged += (_, _) => UpdateFlyout();
        Loaded += (_, _) => _profilesSubscription ??= _runtime.GameProfiles.ObserveOnWinUI().Subscribe(_ => UpdateLabel());
        Unloaded += (_, _) =>
        {
            _profilesSubscription?.Dispose();
            _profilesSubscription = null;
        };
    }

    private void LaunchProfileFlyout_Opening(object sender, object e)
    {
        var (useSpecificProfile, profileId) = _runtime.LaunchGameProfile;
        var profiles = _runtime.GetGameProfiles();
        var enabledProfiles = profiles
            .Where(profile => profile.Settings.IsProfileEnabled)
            .OrderBy(profile => profile.Settings.DisplayName, StringComparer.CurrentCultureIgnoreCase)
            .ToArray();

        LaunchProfilePicker.ItemsSource = enabledProfiles;
        LaunchProfilePicker.SelectedItem = enabledProfiles.FirstOrDefault(profile => profile.Settings.ProfileId == profileId);
        LaunchProfileMode.SelectedIndex = useSpecificProfile &&
            profiles.Any(profile => profile.Settings.ProfileId == profileId) ? 1 : 0;
        UpdateFlyout();
    }

    private void LaunchProfileMode_SizeChanged(object sender, SizeChangedEventArgs e)
    {
        var border = LaunchProfileMode.BorderThickness;
        var padding = LaunchProfileMode.Padding;
        double available = e.NewSize.Width - border.Left - border.Right - padding.Left - padding.Right;
        if (available > 0)
            LastUsedMode.Width = SpecificProfileMode.Width = Math.Floor(available / 2);
    }

    private void UpdateFlyout()
    {
        bool specific = LaunchProfileMode.SelectedIndex == 1;
        LaunchProfilePicker.Visibility = specific ? Visibility.Visible : Visibility.Collapsed;
        SaveLaunchProfile.IsEnabled = !specific || LaunchProfilePicker.SelectedItem is GameProfile;
        LaunchProfileError.IsOpen = false;
    }

    private void SaveLaunchProfile_Click(object sender, RoutedEventArgs e)
    {
        if (!SaveLaunchProfile.IsEnabled)
            return;

        SaveLaunchProfile.IsEnabled = false;
        try
        {
            var profile = LaunchProfileMode.SelectedIndex == 1 ? (GameProfile)LaunchProfilePicker.SelectedItem : null;
            _runtime.SetLaunchGameProfile(profile?.Settings.ProfileId);
            UpdateLabel();
            LaunchProfileFlyout.Hide();
        }
        catch (Exception ex)
        {
            LaunchProfileError.Message = ex.Message;
            LaunchProfileError.IsOpen = true;
            SaveLaunchProfile.IsEnabled = true;
        }
    }

    private void UpdateLabel()
    {
        var (useSpecificProfile, profileId) = _runtime.LaunchGameProfile;
        var profile = useSpecificProfile
            ? _runtime.GetGameProfiles().FirstOrDefault(item => item.Settings.ProfileId == profileId)
            : null;
        LaunchProfileLabel.Text = profile is null ? "Last used"
            : profile.Settings.DisplayName + (profile.Settings.IsProfileEnabled ? "" : " (disabled)");
    }
}
