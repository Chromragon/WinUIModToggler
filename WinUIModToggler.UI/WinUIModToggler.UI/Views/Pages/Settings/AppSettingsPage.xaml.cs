using Microsoft.Extensions.DependencyInjection;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using System;
using WinUIModToggler.AppRuntime.Services;
using WinUIModToggler.UI.Services;
using WinUIModToggler.UI.Views.Controls.Settings;

namespace WinUIModToggler.UI.Views.Pages.Settings;

public sealed partial class AppSettingsPage : Page
{
    private readonly PreviewDiskCacheService _diskCache = App.Services.GetRequiredService<PreviewDiskCacheService>();
    private readonly AppRuntimeContext _runtime = App.Services.GetRequiredService<AppRuntimeContext>();
    private readonly ModalService _modal = App.Services.GetRequiredService<ModalService>();

    public AppSettingsPage()
    {
        InitializeComponent();
        CachePreviewsToggle.IsOn = _diskCache.IsEnabled;
        CachePreviewsToggle.Toggled += CachePreviewsToggle_Toggled;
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
