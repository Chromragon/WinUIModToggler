using Microsoft.UI.Windowing;
using Microsoft.UI.Xaml;
using WinUIModToggler.UI.Utilities;

namespace WinUIModToggler.UI;

public sealed partial class MainWindow : Window
{
    public MainWindow()
    {
        InitializeComponent();

        ExtendsContentIntoTitleBar = true;
        if (AppWindow.TitleBar.ExtendsContentIntoTitleBar)
        {
            AppWindow.TitleBar.PreferredHeightOption = TitleBarHeightOption.Tall;
        }

        WindowPlacementHelper.Center(AppWindow, 1346, 952);
    }
}
