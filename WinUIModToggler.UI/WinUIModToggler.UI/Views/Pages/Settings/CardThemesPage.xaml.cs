using Microsoft.Extensions.DependencyInjection;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using WinUIModToggler.ViewModels.CardThemes;

namespace WinUIModToggler.UI.Views.Pages.Settings;

public sealed partial class CardThemesPage : Page
{
    public CardThemesPageViewModel ViewModel { get; }

    public CardThemesPage()
    {
        ViewModel = App.Services.GetRequiredService<CardThemesPageViewModel>();

        InitializeComponent();
    }

    private async void CreateThemeConfirm_Click(object sender, RoutedEventArgs e)
    {
        CreateThemeFlyout.Hide();
        await ViewModel.CreateCardThemeForm.SubmitAsync();
    }
}
