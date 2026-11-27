using Microsoft.Extensions.DependencyInjection;
using Microsoft.UI.Windowing;
using Microsoft.UI.Xaml;
using System;
using System.Reactive.Linq;
using System.Reactive.Subjects;
using System.Runtime.InteropServices;
using WinUIModToggler.UI.Services;
using WinUIModToggler.UI.Utilities;
using WinUIModToggler.UI.Views.Pages.Main;
using WinRT.Interop;

namespace WinUIModToggler.UI;

public sealed partial class MainWindow : Window
{
    private readonly BehaviorSubject<bool> _isActive = new(false);
    private readonly ModalService _modalService;
    private bool _isClosed;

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
        AppWindow.TitleBar.PreferredHeightOption = TitleBarHeightOption.Tall;
        WindowPlacementHelper.Center(window: AppWindow, width: 1346, height: 952);

        _modalService = App.Services.GetRequiredService<ModalService>();
        _modalService.AttachHost(ModalHost, ContentPresenter);

        ContentPresenter.Content = new MainCoordinatorPage();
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
        _isActive.OnNext(
            e.WindowActivationState != WindowActivationState.Deactivated);
    }

    private void OnWindowClosed(object sender, WindowEventArgs e)
    {
        _isClosed = true;
        Activated -= OnWindowActivated;
        _modalService.DetachHost();

        _isActive.OnCompleted();
        _isActive.Dispose();
    }
}