using Microsoft.Extensions.DependencyInjection;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using System;
using System.Linq;
using System.Reactive.Linq;
using WinUIModToggler.AppRuntime.Models;
using WinUIModToggler.AppRuntime.Services;
using WinUIModToggler.UI.Extensions;
using WinUIModToggler.UI.Services;
using WinUIModToggler.UI.Views.Controls.Settings;

namespace WinUIModToggler.UI.Views.Pages.Settings;

public sealed partial class AppSettingsPage : Page
{
    private readonly PreviewDiskCacheService _diskCache = App.Services.GetRequiredService<PreviewDiskCacheService>();
    private readonly AppRuntimeContext _runtime = App.Services.GetRequiredService<AppRuntimeContext>();
    private readonly ModalService _modal = App.Services.GetRequiredService<ModalService>();

    private IDisposable? _themeSubscription;
    private bool _syncingThemeSelectors;

    public AppSettingsPage()
    {
        InitializeComponent();
        CachePreviewsToggle.IsOn = _diskCache.IsEnabled;
        CachePreviewsToggle.Toggled += CachePreviewsToggle_Toggled;
        Loaded += (_, _) => _themeSubscription ??= _runtime.CardThemes
            .ObserveOnWinUI()
            .Subscribe(_ => SyncCardThemeSelectors());
        Unloaded += (_, _) =>
        {
            _themeSubscription?.Dispose();
            _themeSubscription = null;
        };
    }

    private void SyncCardThemeSelectors()
    {
        _syncingThemeSelectors = true;
        try
        {
            var themes = _runtime.GetCardThemes().Values
                .OrderBy(theme => theme.DisplayName, StringComparer.CurrentCultureIgnoreCase)
                .ToArray();
            LightCardThemeSelector.ItemsSource = themes;
            DarkCardThemeSelector.ItemsSource = themes;
            LightCardThemeSelector.SelectedItem = _runtime.GetGlobalCardTheme(isLight: true);
            DarkCardThemeSelector.SelectedItem = _runtime.GetGlobalCardTheme(isLight: false);
        }
        finally
        {
            _syncingThemeSelectors = false;
        }
    }

    private void CardTheme_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_syncingThemeSelectors || sender is not ComboBox { SelectedItem: CardTheme theme })
            return;

        CardThemeSettingError.IsOpen = false;
        try
        {
            _runtime.SetGlobalCardTheme(ReferenceEquals(sender, LightCardThemeSelector), theme.Id);
        }
        catch (Exception ex)
        {
            SyncCardThemeSelectors();
            CardThemeSettingError.Message = ex.Message;
            CardThemeSettingError.IsOpen = true;
        }
    }

    private async void CachePreviewsToggle_Toggled(object sender, RoutedEventArgs e)
    {
        bool enabled = CachePreviewsToggle.IsOn;
        if (enabled == _diskCache.IsEnabled)
            return;

        CachePreviewsToggle.IsEnabled = false;
        CacheSettingError.IsOpen = false;

        try
        {
            await _diskCache.SetEnabledAsync(enabled);
        }
        catch (Exception ex)
        {
            CachePreviewsToggle.IsOn = _diskCache.IsEnabled;
            CacheSettingError.Message = ex.Message;
            CacheSettingError.IsOpen = true;
        }
        finally
        {
            CachePreviewsToggle.IsEnabled = true;
        }
    }

    private void ChooseProfiles_Click(object sender, RoutedEventArgs e)
    {
        _ = _modal.ShowAsync(new ClearPreviewCacheModal(_runtime.GetGameProfiles(), _diskCache, _modal.CloseAsync),
            closeOnBackdropClick: false, closeOnEscape: false);
    }
}
