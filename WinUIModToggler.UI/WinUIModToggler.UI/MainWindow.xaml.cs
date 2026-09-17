using Microsoft.UI.Windowing;
using Microsoft.UI.Xaml;
using WinUIModToggler.UI.Utilities;
using WinUIModToggler.UI.Views.Pages.Main;

namespace WinUIModToggler.UI;

public sealed partial class MainWindow : Window
{
    public MainWindow()
    {
        InitializeComponent();

        ExtendsContentIntoTitleBar = true;
        AppWindow.TitleBar.PreferredHeightOption = TitleBarHeightOption.Tall;
        WindowPlacementHelper.Center(window: AppWindow, width: 1346, height: 952);

        ContentPresenter.Content = new MainCoordinatorPage();
    }
}
