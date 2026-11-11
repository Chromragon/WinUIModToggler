using Microsoft.UI.Windowing;
using Microsoft.UI.Xaml;
using System;
using System.Reactive.Linq;
using System.Reactive.Subjects;
using WinUIModToggler.UI.Utilities;
using WinUIModToggler.UI.Views.Pages.Main;

namespace WinUIModToggler.UI;

public sealed partial class MainWindow : Window
{
    private readonly BehaviorSubject<bool> _isActive = new(false);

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

        _isActive.OnCompleted();
        _isActive.Dispose();
    }
}