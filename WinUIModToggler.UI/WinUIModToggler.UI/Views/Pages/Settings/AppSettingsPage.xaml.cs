using Microsoft.Extensions.DependencyInjection;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Navigation;
using WinUIModToggler.UI.Services;

namespace WinUIModToggler.UI.Views.Pages.Settings;

public sealed partial class AppSettingsPage : Page
{
    public AppSettingsPage()
    {
        InitializeComponent();
    }

    protected override void OnNavigatedTo(NavigationEventArgs e)
    {
        base.OnNavigatedTo(e);
        var NavService = App.Services.GetRequiredService<AppNavigationService>();
        NavService.NotifyPageReady(AppRoute.AppSettings);
    }
}
