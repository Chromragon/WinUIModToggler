using Microsoft.Extensions.DependencyInjection;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Navigation;
using WinUIModToggler.UI.Models.Navigation;
using WinUIModToggler.UI.Services;
using WinUIModToggler.ViewModels.ModManagement;

namespace WinUIModToggler.UI.Views.Pages.GameProfiles;

public sealed partial class CharacterModDetailsPage : Page
{
    public CharacterModDetailsPageViewModel ViewModel { get; }
    private readonly AppNavigationService _navService;

    public CharacterModDetailsPage()
    {
        ViewModel = App.Services.GetRequiredService<CharacterModDetailsPageViewModel>();
        _navService = App.Services.GetRequiredService<AppNavigationService>();

        InitializeComponent();

        Unloaded += CharacterModDetailsPage_Unloaded;
    }

    // ==========================================
    // 🗺️ Navigation Lifecycle
    // ==========================================
    protected override void OnNavigatedTo(NavigationEventArgs e)
    {
        base.OnNavigatedTo(e);

        if (e.Parameter is NavigationContext context)
        {
            ViewModel.Initialize(
                context.GameProfileId,
                context.ModFolderPath);
        }
    }

    private void CharacterModDetailsPage_Unloaded(object? sender, RoutedEventArgs e)
    {
        ViewModel.Dispose();
    }

    private void RenameMod_Click(object sender, RoutedEventArgs e)
    {
        ViewModel.RenameModForm.Reset();
        RenameModFlyout.ShowAt(ModNameOptionsButton);
    }

    private async void RenameModConfirm_Click(object sender, RoutedEventArgs e)
    {
        RenameModFlyout.Hide();
        await ViewModel.RenameModForm.SubmitAsync();

        // Update navigation label if applicable.
        _navService.UpdatePresentation(AppRoute.CharacterModDetails, p => p.Label = ViewModel.ModName);
    }

    private void EditAuthor_Click(object sender, RoutedEventArgs e)
    {
        ViewModel.EditAuthorForm.Reset();
        EditAuthorFlyout.ShowAt(AuthorOptionsButton);
    }

    private async void EditAuthorConfirm_Click(object sender, RoutedEventArgs e)
    {
        EditAuthorFlyout.Hide();
        await ViewModel.EditAuthorForm.SubmitAsync();
    }

    private async void RemoveAuthor_Click(object sender, RoutedEventArgs e)
    {
        await ViewModel.UpdateAuthor(string.Empty);
    }

    private void EditVersion_Click(object sender, RoutedEventArgs e)
    {
        ViewModel.EditVersionForm.Reset();
        EditVersionFlyout.ShowAt(VersionOptionsButton);
    }

    private async void EditVersionConfirm_Click(object sender, RoutedEventArgs e)
    {
        EditVersionFlyout.Hide();
        await ViewModel.EditVersionForm.SubmitAsync();
    }

    private async void RemoveVersion_Click(object sender, RoutedEventArgs e)
    {
        await ViewModel.RemoveVersion();
    }
}