using Microsoft.Extensions.DependencyInjection;
using Microsoft.UI.Windowing;
using Microsoft.UI.Xaml;
using System;
using System.Reactive.Linq;
using System.Reactive.Subjects;
using WinUIModToggler.UI.Services;
using WinUIModToggler.UI.Utilities;
using WinUIModToggler.UI.Views.Pages.Main;

namespace WinUIModToggler.UI;

public sealed partial class MainWindow : Window
{
    private readonly BehaviorSubject<bool> _isActive = new(false);
    private readonly ModalService _modalService;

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

    private void OnWindowActivated(
        object sender,
        WindowActivatedEventArgs e)
    {
        _isActive.OnNext(
            e.WindowActivationState != WindowActivationState.Deactivated);
    }

    private void OnWindowClosed(object sender, WindowEventArgs e)
    {
        Activated -= OnWindowActivated;
        _modalService.DetachHost();

        _isActive.OnCompleted();
        _isActive.Dispose();
    }
}