using Microsoft.Extensions.DependencyInjection;
using Microsoft.UI.Dispatching;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using System;
using System.Linq;
using System.Reactive.Linq;
using System.Threading.Tasks;
using Windows.Storage.Pickers;
using WinUIModToggler.AppRuntime.Models;
using WinUIModToggler.AppRuntime.Services;
using WinUIModToggler.UI.Extensions;
using WinUIModToggler.UI.Services;
using WinUIModToggler.UI.Utilities;
using WinRT.Interop;
using WinUIModToggler.UI.Views.Controls.Settings;

namespace WinUIModToggler.UI.Views.Pages.Settings;

public sealed partial class AppSettingsPage : Page
{
    private readonly ImageDiskCacheService _diskCache = App.Services.GetRequiredService<ImageDiskCacheService>();
    private readonly AppRuntimeContext _runtime = App.Services.GetRequiredService<AppRuntimeContext>();
    private readonly ModalService _modal = App.Services.GetRequiredService<ModalService>();

    private IDisposable? _themeSubscription;
    private IDisposable? _colorPresetSubscription;
    private bool _syncingThemeSelectors;
    private bool _syncingColorPresets;

    private string AppVersion
    {
        get
        {
            var version = global::Windows.ApplicationModel.Package.Current.Id.Version;
            return $"Version {version.Major}.{version.Minor}.{version.Build}";
        }
    }

    public AppSettingsPage()
    {
        InitializeComponent();

        SelectOption(AppModeSelector, _runtime.AppMode.ToString());
        SelectOption(BackdropSelector, _runtime.AppBackdrop.ToString());
        AppModeSelector.SelectionChanged += (_, _) => QueueAppModeChange();
        AppModeSelector.DropDownClosed += (_, _) => QueueAppModeChange();
        BackdropSelector.SelectionChanged += Backdrop_SelectionChanged;

        SyncColorPresets();
        CachePreviewsToggle.IsOn = _diskCache.PreviewsEnabled;
        CachePreviewsToggle.Toggled += CachePreviewsToggle_Toggled;
        Loaded += (_, _) =>
        {
            _themeSubscription ??= _runtime.CardThemes.ObserveOnWinUI().Subscribe(_ => SyncCardThemeSelectors());
            _colorPresetSubscription ??= _runtime.ColorPresetsChanged.ObserveOnWinUI().Subscribe(_ => SyncColorPresets());
            SyncColorPresets();
        };
        Unloaded += (_, _) =>
        {
            _themeSubscription?.Dispose();
            _themeSubscription = null;
            _colorPresetSubscription?.Dispose();
            _colorPresetSubscription = null;
        };
    }

    private async void OpenWorkspace_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            ExplorerLauncher.OpenFolder(WorkspaceLocation.CurrentPath);
        }
        catch (Exception ex)
        {
            await ShowWorkspaceProblemAsync("Couldn't open the workspace folder", ex.Message);
        }
    }

    private async void MoveWorkspace_Click(object sender, RoutedEventArgs e) => await PickWorkspaceAsync(move: true);

    private async void ChooseWorkspace_Click(object sender, RoutedEventArgs e) => await PickWorkspaceAsync(move: false);

    private async Task PickWorkspaceAsync(bool move)
    {

        WorkspaceMenu.IsEnabled = false;
        try
        {
            var picker = new FolderPicker
            {
                CommitButtonText = move ? "Move workspace into this folder" : "Use this workspace"
            };
            InitializeWithWindow.Initialize(picker, WindowNative.GetWindowHandle(App.MainWindow));
            picker.FileTypeFilter.Add("*");
            var folder = await picker.PickSingleFolderAsync();
            if (folder is null || !IsLoaded)
                return;

            if (string.Equals(folder.Path, WorkspaceLocation.CurrentPath, StringComparison.OrdinalIgnoreCase))
                return;

            string destination = await Task.Run(() => WorkspaceLocation.ResolveDestination(folder.Path, move));
            if (!IsLoaded || string.Equals(destination, WorkspaceLocation.CurrentPath, StringComparison.OrdinalIgnoreCase))
                return;

            var editors = App.Services.GetRequiredService<CardThemeEditorService>();
            if (editors.HasUnsavedChanges)
            {
                await ShowWorkspaceProblemAsync("Unsaved card theme edits", "Save or discard your card theme edits before changing workspaces.");
                return;
            }

            await ChangeWorkspaceAsync(destination, move, editors);
        }
        catch (Exception ex)
        {
            await ShowWorkspaceProblemAsync(move ? "Couldn't move the workspace" : "Couldn't use the selected workspace", ex.Message);
        }
        finally
        {
            WorkspaceMenu.IsEnabled = true;
        }
    }

    private async Task ChangeWorkspaceAsync(string destination, bool move, CardThemeEditorService editors)
    {
        var dialog = new WorkspaceReloadModal(destination, move);
        var window = App.MainWindow.AppWindow;
        window.Closing += PreventCloseDuringWorkspaceChange;
        Task dismissed = _modal.ShowAsync(dialog, closeOnBackdropClick: false, closeOnEscape: false);

        string? warning;
        try
        {
            editors.CloseOpenEditors();
            warning = await _runtime.PrepareWorkspaceChangeAsync(destination, move);
        }
        catch
        {
            await _modal.CloseAsync();
            throw;
        }
        finally
        {
            window.Closing -= PreventCloseDuringWorkspaceChange;
        }

        dialog.Complete(warning);
        await dismissed;
    }

    private static void PreventCloseDuringWorkspaceChange(
        Microsoft.UI.Windowing.AppWindow sender, Microsoft.UI.Windowing.AppWindowClosingEventArgs args) => args.Cancel = true;

    private async Task ShowWorkspaceProblemAsync(string title, string message)
    {
        if (!IsLoaded || XamlRoot is not { } root)
            return;

        var dialog = new ContentDialog
        {
            XamlRoot = root,
            RequestedTheme = ActualTheme,
            Title = title,
            Content = new TextBlock { Text = message, TextWrapping = TextWrapping.Wrap },
            CloseButtonText = "OK",
            DefaultButton = ContentDialogButton.Close
        };
        await dialog.ShowAsync();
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

    private void SyncColorPresets()
    {
        _syncingColorPresets = true;
        try
        {
            SyncSelector(LightColorPresetSelector, isLight: true);
            SyncSelector(DarkColorPresetSelector, isLight: false);
        }
        finally
        {
            _syncingColorPresets = false;
        }

        void SyncSelector(ComboBox selector, bool isLight)
        {
            var presets = _runtime.GetColorPresets(isLight).ToArray();
            if (selector.ItemsSource is not AppColorPreset[] current || !current.SequenceEqual(presets))
                selector.ItemsSource = presets;
            selector.SelectedItem = _runtime.GetColorPreset(isLight);
        }
    }

    private void ColorPreset_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_syncingColorPresets || sender is not ComboBox { SelectedItem: AppColorPreset preset })
            return;

        if (!TrySaveAppearanceSetting(() => _runtime.SetColorPreset(ReferenceEquals(sender, LightColorPresetSelector), preset.Id)))
            SyncColorPresets();
    }

    private void ManageColorPresets_Click(object sender, RoutedEventArgs e) =>
        App.Services.GetRequiredService<AppNavigationService>().NavigateTo(AppRoute.ColorPresets);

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
        if (enabled == _diskCache.PreviewsEnabled)
            return;

        CachePreviewsToggle.IsEnabled = false;
        CacheSettingError.IsOpen = false;

        try
        {
            await _diskCache.SetPreviewsEnabledAsync(enabled);
        }
        catch (Exception ex)
        {
            CachePreviewsToggle.IsOn = _diskCache.PreviewsEnabled;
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
        _ = _modal.ShowAsync(new ClearImageCacheModal(_runtime.GetGameProfiles(), _diskCache, _modal.CloseAsync),
            closeOnBackdropClick: false, closeOnEscape: false);
    }
}
