using Microsoft.Extensions.DependencyInjection;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Navigation;
using WinUIModToggler.UI.Models.Navigation;
using WinUIModToggler.UI.Services;
using WinUIModToggler.UI.Utilities;
using WinUIModToggler.UI.Views.Controls.ModManagement;
using WinUIModToggler.ViewModels.ModManagement;

namespace WinUIModToggler.UI.Views.Pages.Mods;

public sealed partial class CharacterModsPage : Page
{
    private readonly AppNavigationService _navService;

    public CharacterModsPageViewModel ViewModel { get; }

    public CharacterModsPage()
    {
        ViewModel = App.Services.GetRequiredService<CharacterModsPageViewModel>();
        _navService = App.Services.GetRequiredService<AppNavigationService>();

        InitializeComponent();

        Unloaded += CharacterModsPage_Unloaded;
    }

    protected override void OnNavigatedTo(NavigationEventArgs e)
    {
        base.OnNavigatedTo(e);

        if (e.Parameter is NavigationContext context)
        {
            ViewModel.Initialize(context.GameProfileId);
        }
    }

    private void CharacterModsPage_Unloaded(object? sender, RoutedEventArgs e)
    {
        ViewModel.Dispose();
    }

    private void ListView_ContainerContentChanging(
        ListViewBase sender,
        ContainerContentChangingEventArgs args)
    {
        ListViewVirtualizationHelper.ProcessPhasedUpdate<
            CharacterModListItemViewModel,
            CharacterModCard>(
            args,
            (card, vm, phase) => card.UpdateProperties(vm, phase));
    }

    private void CharacterModCard_Click(object sender, RoutedEventArgs e)
    {
        if (sender is FrameworkElement element &&
            element.DataContext is CharacterModListItemViewModel mod)
        {
            NavigateToCharacterMod(mod);
        }
    }

    private void NavigateToCharacterMod(CharacterModListItemViewModel mod)
    {
        ScrollViewer.SetVerticalScrollBarVisibility(ModsList, ScrollBarVisibility.Hidden);
        ScrollViewer.SetHorizontalScrollBarVisibility(ModsList, ScrollBarVisibility.Hidden);

        _navService.UpdatePresentation(
            AppRoute.CharacterModDetails,
            p => p.Label = mod.ModName);

        _navService.NavigateTo(
            AppRoute.CharacterModDetails,
            new NavigationContext
            {
                GameProfileId = ViewModel.GameProfileId,
                ModFolderPath = mod.FolderPath
            });
    }
}