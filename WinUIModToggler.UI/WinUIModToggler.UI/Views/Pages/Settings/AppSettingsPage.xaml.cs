using Microsoft.Extensions.DependencyInjection;
using Microsoft.UI.Dispatching;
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
        SelectOption(AppModeSelector, _runtime.AppMode.ToString());
        SelectOption(BackdropSelector, _runtime.AppBackdrop.ToString());
        AppModeSelector.SelectionChanged += (_, _) => QueueAppModeChange();
        AppModeSelector.DropDownClosed += (_, _) => QueueAppModeChange();
        BackdropSelector.SelectionChanged += Backdrop_SelectionChanged;

        BackgroundColorSelector.ItemsSource = BackgroundColorPresets.Names;
        BackgroundColorSelector.SelectedItem = BackgroundColorPresets.ResolveName(_runtime.BackgroundColorPreset);
        BackgroundColorSelector.SelectionChanged += BackgroundColor_SelectionChanged;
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

    private static void SelectOption(ComboBox selector, string tag)
    {
        selector.SelectedItem = selector.Items.OfType<ComboBoxItem>().First(item => Equals(item.Tag, tag));
    }

    private void QueueAppModeChange()
    {
        if (!AppModeSelector.IsDropDownOpen)
        {
            // Let WinUI finish updating the ComboBox and its popup before retheming the window.
            DispatcherQueue.TryEnqueue(DispatcherQueuePriority.Low, ApplySelectedAppMode);
        }
    }

    private void ApplySelectedAppMode()
    {
        if (AppModeSelector.IsDropDownOpen ||
            AppModeSelector.SelectedItem is not ComboBoxItem { Tag: string tag } ||
            !Enum.TryParse<AppMode>(tag, out var mode) || mode == _runtime.AppMode)
            return;

        if (!TrySaveAppearanceSetting(() => _runtime.SetAppMode(mode)))
        {
            SelectOption(AppModeSelector, _runtime.AppMode.ToString());
            return;
        }

        App.MainWindow.ApplyAppMode(mode);
        App.Services.GetRequiredService<CardThemeEditorService>().ApplyAppMode(App.MainWindow.AppearanceTheme);
    }

    private void Backdrop_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (BackdropSelector.SelectedItem is not ComboBoxItem { Tag: string tag } ||
            !Enum.TryParse<AppBackdrop>(tag, out var backdrop) || backdrop == _runtime.AppBackdrop)
            return;

        if (!TrySaveAppearanceSetting(() => _runtime.SetAppBackdrop(backdrop)))
        {
            SelectOption(BackdropSelector, _runtime.AppBackdrop.ToString());
            return;
        }

        App.MainWindow.ApplyAppBackdrop(backdrop);
        App.Services.GetRequiredService<CardThemeEditorService>().RefreshInheritedPreviewAppearance();
    }

    private void BackgroundColor_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (BackgroundColorSelector.SelectedItem is not string name ||
            name == BackgroundColorPresets.ResolveName(_runtime.BackgroundColorPreset))
            return;

        string? preset = name == BackgroundColorPresets.DefaultName ? null : name;
        if (!TrySaveAppearanceSetting(() => _runtime.SetBackgroundColorPreset(preset)))
        {
            BackgroundColorSelector.SelectedItem = BackgroundColorPresets.ResolveName(_runtime.BackgroundColorPreset);
            return;
        }

        App.MainWindow.ApplyBackgroundColor(preset);
        App.Services.GetRequiredService<CardThemeEditorService>().RefreshInheritedPreviewAppearance();
    }

    private bool TrySaveAppearanceSetting(Action save)
    {
        WindowAppearanceSettingError.IsOpen = false;
        try
        {
            save();
            return true;
        }
        catch (Exception ex)
        {
            WindowAppearanceSettingError.Message = ex.Message;
            WindowAppearanceSettingError.IsOpen = true;
            return false;
        }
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
