using Microsoft.Extensions.DependencyInjection;
using Microsoft.UI.Windowing;
using Microsoft.UI.Xaml;
using System;
using System.Reactive.Linq;
using System.Reactive.Subjects;
using System.Runtime.InteropServices;
using WinUIModToggler.AppRuntime.Models;
using WinUIModToggler.AppRuntime.Services;
using WinUIModToggler.UI.Services;
using WinUIModToggler.UI.Utilities;
using WinUIModToggler.UI.Views.Pages.Main;
using WinRT.Interop;

namespace WinUIModToggler.UI;

public sealed partial class MainWindow : Window
{
    private readonly BehaviorSubject<bool> _isActive = new(false);
    private readonly ModalService _modalService;
    private readonly WindowMaterialBackdrop _materialBackdrop = new();
    private bool _isClosed;
    private XamlRoot? _titleBarXamlRoot;

    [LibraryImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool SetForegroundWindow(nint windowHandle);

    public IObservable<bool> IsActive => _isActive.AsObservable();

    public MainWindow()
    {
        InitializeComponent();

        Activated += OnWindowActivated;
        Closed += OnWindowClosed;

        ExtendsContentIntoTitleBar = true;
        AppWindow.SetIcon(System.IO.Path.Combine(AppContext.BaseDirectory, "Assets", "AppIcon.ico"));
        WindowCaptionAppearance.Attach(this, WindowRoot);
        WindowPlacementHelper.Center(window: AppWindow, width: 1346, height: 952);

        _modalService = App.Services.GetRequiredService<ModalService>();
        _modalService.AttachHost(ModalHost, ContentPresenter);

        var runtime = App.Services.GetRequiredService<AppRuntimeContext>();
        runtime.SetCardThemeMode(ContentPresenter.ActualTheme == ElementTheme.Light);
        ContentPresenter.ActualThemeChanged += (element, _) =>
            runtime.SetCardThemeMode(element.ActualTheme == ElementTheme.Light);

        var page = new MainCoordinatorPage();
        ContentPresenter.Content = page;
        SetTitleBar(page.TitleBarDragRegion);
        AppWindow.TitleBar.PreferredHeightOption = TitleBarHeightOption.Tall;
        WindowRoot.Loaded += WindowRoot_Loaded;
    }

    internal ElementTheme AppearanceTheme => WindowRoot.RequestedTheme;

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

    internal void ApplyBackgroundColor(string? preset)
    {
        BackgroundTint.Background = BackgroundColorPresets.CreateBrush(preset);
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
        WindowRoot.Loaded -= WindowRoot_Loaded;
        if (_titleBarXamlRoot is { } root)
            root.Changed -= TitleBarXamlRoot_Changed;
        _modalService.DetachHost();

        _isActive.OnCompleted();
        _isActive.Dispose();
    }
}
