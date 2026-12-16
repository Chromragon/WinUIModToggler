using Microsoft.Extensions.DependencyInjection;
using Microsoft.UI.Windowing;
using Microsoft.UI.Xaml;
using System;
using System.Reactive;
using System.Reactive.Linq;
using System.Reactive.Subjects;
using System.Runtime.InteropServices;
using WinUIModToggler.AppRuntime.Models;
using WinUIModToggler.AppRuntime.Services;
using WinUIModToggler.UI.Extensions;
using WinUIModToggler.UI.Services;
using WinUIModToggler.UI.Utilities;
using WinUIModToggler.UI.Views.Pages.Main;
using WinRT.Interop;
using Windows.UI.ViewManagement;

namespace WinUIModToggler.UI;

public sealed partial class MainWindow : Window
{
    private readonly BehaviorSubject<bool> _isActive = new(false);
    private readonly ModalService _modalService;
    private readonly WindowMaterialBackdrop _materialBackdrop = new();
    private bool _isClosed;
    private XamlRoot? _titleBarXamlRoot;
    private LaunchWindowSize _restoredSize = LaunchWindowSize.Default;
    private readonly IDisposable _colorPresetSubscription;
    public AppColorPalette Palette { get; } = new();

    [LibraryImport("user32.dll")]
    private static partial uint GetDpiForWindow(nint windowHandle);

    [LibraryImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool SetForegroundWindow(nint windowHandle);

    public IObservable<bool> IsActive => _isActive.AsObservable();

    public MainWindow()
    {
        InitializeComponent();
        Palette.AttachAccentResources(WindowRoot.Resources);

        Activated += OnWindowActivated;
        Closed += OnWindowClosed;

        AppWindow.SetIcon(System.IO.Path.Combine(AppContext.BaseDirectory, "Assets", "AppIcon.ico"));
        AppWindow.Changed += OnWindowSizeChanged;

        _modalService = App.Services.GetRequiredService<ModalService>();
        _modalService.AttachHost(ModalHost, ContentPresenter);

        var runtime = App.Services.GetRequiredService<AppRuntimeContext>();
        runtime.SetCardThemeMode(ContentPresenter.ActualTheme == ElementTheme.Light);
        ContentPresenter.ActualThemeChanged += (element, _) =>
        {
            runtime.SetCardThemeMode(element.ActualTheme == ElementTheme.Light);
            ApplyColorPreset();
        };
        _colorPresetSubscription = runtime.ColorPresetsChanged
            .Merge(runtime.SelectedGameProfile.Skip(1).Select(_ => Unit.Default))
            .ObserveOnWinUI().Subscribe(_ =>
        {
            ApplyColorPreset();
            App.Services.GetRequiredService<CardThemeEditorService>().RefreshInheritedPreviewAppearance();
        });
        Palette.SystemColors.ColorValuesChanged += SystemColors_Changed;
        WindowRoot.Loaded += WindowRoot_Loaded;
    }

    internal void OpenMainContent(AppRoute? startupRoute)
    {
        ExtendsContentIntoTitleBar = true;
        WindowCaptionAppearance.Attach(this, WindowRoot);
        var page = new MainCoordinatorPage(startupRoute);
        ContentPresenter.Content = page;
        SetTitleBar(page.TitleBarDragRegion);
        AppWindow.TitleBar.PreferredHeightOption = TitleBarHeightOption.Tall;
        if (WindowRoot.XamlRoot is { } root)
            UpdateTitleBarInsets(root);
        page.SetTitleBarActive(_isActive.Value);
    }

    internal void ShowStartupNotice(string title, string message, bool retryThemes = false)
    {
        StartupNotice.Title = title;
        StartupNotice.Message = message;
        RetryThemesButton.Visibility = retryThemes ? Visibility.Visible : Visibility.Collapsed;
        StartupNotice.IsOpen = true;
    }

    private void RetryThemes_Click(object sender, RoutedEventArgs e)
    {
        StartupNotice.IsOpen = false;
        CardThemeRecovery.Retry();
    }

    internal ElementTheme AppearanceTheme => WindowRoot.RequestedTheme;

    internal double WindowScale
    {
        get
        {
            uint dpi = GetDpiForWindow(WindowNative.GetWindowHandle(this));
            return dpi > 0 ? dpi / 96.0 : 1;
        }
    }

    internal bool IsWindowRestored => AppWindow.Presenter is OverlappedPresenter { State: OverlappedPresenterState.Restored };

    internal LaunchWindowSize CurrentWindowSize => IsWindowRestored ? ReadWindowSize() : _restoredSize;

    internal void ApplyLaunchWindowSize(LaunchWindowSize size, bool atLaunch)
    {
        if (!atLaunch && AppWindow.Presenter is OverlappedPresenter presenter && !IsWindowRestored)
            presenter.Restore(activateWindow: false);

        WindowPlacementHelper.ApplySize(AppWindow, size, WindowScale, center: atLaunch);
        _restoredSize = ReadWindowSize();
    }

    internal (double Width, double Height)? GetWindowChromeSize()
    {
        if (ContentPresenter.Content is not MainCoordinatorPage page)
            return null;

        var viewport = page.PageViewportSize;
        if (viewport.Width <= 0 || viewport.Height <= 0)
            return null;

        double scale = WindowScale;
        return (Math.Max(0, AppWindow.Size.Width / scale - viewport.Width),
            Math.Max(0, AppWindow.Size.Height / scale - viewport.Height));
    }

    private LaunchWindowSize ReadWindowSize()
    {
        var size = AppWindow.Size;
        double scale = WindowScale;
        return new LaunchWindowSize((int)Math.Round(size.Width / scale), (int)Math.Round(size.Height / scale));
    }

    private void OnWindowSizeChanged(AppWindow sender, AppWindowChangedEventArgs args)
    {
        if (args.DidSizeChange && IsWindowRestored)
            _restoredSize = ReadWindowSize();
    }

    internal void ApplyAppMode(AppMode mode)
    {
        WindowRoot.RequestedTheme = mode switch
        {
            AppMode.Light => ElementTheme.Light,
            AppMode.Dark => ElementTheme.Dark,
            _ => ElementTheme.Default
        };
    }

    internal void ApplyAppBackdrop(AppBackdrop backdrop)
    {
        bool hasMaterial = _materialBackdrop.SetMaterial(backdrop);
        SolidBackdrop.Visibility = hasMaterial ? Visibility.Collapsed : Visibility.Visible;

        if (SystemBackdrop is null)
            SystemBackdrop = _materialBackdrop;
    }

    internal void ApplyColorPreset()
    {
        var runtime = App.Services.GetRequiredService<AppRuntimeContext>();
        bool light = WindowRoot.ActualTheme == ElementTheme.Light;
        var preset = runtime.GetEffectiveColorPreset(light);
        Palette.Apply(preset, light);
        BackgroundTint.Background = AppColorPalette.CreateTint(preset);
    }

    private void SystemColors_Changed(UISettings sender, object args)
    {
        DispatcherQueue.TryEnqueue(() =>
        {
            if (!_isClosed)
                ApplyColorPreset();
        });
    }

    internal void BringToForeground()
    {
        if (_isClosed)
            return;

        if (AppWindow.Presenter is OverlappedPresenter { State: OverlappedPresenterState.Minimized } presenter)
            presenter.Restore(activateWindow: false);
        else if (!AppWindow.IsVisible)
            return; // Initial startup will activate the window once it is ready.

        SetForegroundWindow(WindowNative.GetWindowHandle(this));
    }

    private void OnWindowActivated(
        object sender,
        WindowActivatedEventArgs e)
    {
        bool active = e.WindowActivationState != WindowActivationState.Deactivated;
        _isActive.OnNext(active);

        if (ContentPresenter.Content is MainCoordinatorPage page)
            page.SetTitleBarActive(active);
    }

    private void WindowRoot_Loaded(object sender, RoutedEventArgs e)
    {
        if (WindowRoot.XamlRoot is not { } root)
            return;

        WindowRoot.Loaded -= WindowRoot_Loaded;
        _titleBarXamlRoot = root;
        root.Changed += TitleBarXamlRoot_Changed;
        UpdateTitleBarInsets(root);
    }

    private void TitleBarXamlRoot_Changed(XamlRoot sender, XamlRootChangedEventArgs args) =>
        UpdateTitleBarInsets(sender);

    private void UpdateTitleBarInsets(XamlRoot root)
    {
        if (ContentPresenter.Content is MainCoordinatorPage page)
        {
            var caption = AppWindow.TitleBar;
            page.SetTitleBarInsets(caption.LeftInset / root.RasterizationScale, caption.RightInset / root.RasterizationScale);
        }
    }

    private void OnWindowClosed(object sender, WindowEventArgs e)
    {
        _isClosed = true;
        Activated -= OnWindowActivated;
        AppWindow.Changed -= OnWindowSizeChanged;
        WindowRoot.Loaded -= WindowRoot_Loaded;
        if (_titleBarXamlRoot is { } root)
            root.Changed -= TitleBarXamlRoot_Changed;
        _modalService.DetachHost();
        _colorPresetSubscription.Dispose();
        Palette.SystemColors.ColorValuesChanged -= SystemColors_Changed;

        _isActive.OnCompleted();
        _isActive.Dispose();
    }
}
