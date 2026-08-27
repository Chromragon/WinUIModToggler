using Microsoft.Extensions.DependencyInjection;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Navigation;
using System;
using WinUIModToggler.UI.Models.Navigation;
using WinUIModToggler.UI.Services;
using WinUIModToggler.UI.Utilities;
using WinUIModToggler.UI.Views.Controls.Characters;
using WinUIModToggler.ViewModels.Characters;

namespace WinUIModToggler.UI.Views.Pages.GameProfiles;

public sealed partial class CharactersPage : Page
{
    private readonly AppNavigationService _navService;
    public CharactersPageViewModel ViewModel { get; }

    public CharactersPage()
    {
        ViewModel = App.Services.GetRequiredService<CharactersPageViewModel>();
        _navService = App.Services.GetRequiredService<AppNavigationService>();

        InitializeComponent();

        Unloaded += CharactersPage_Unloaded;
    }

    protected override void OnNavigatedTo(NavigationEventArgs e)
    {
        base.OnNavigatedTo(e);

        if (e.Parameter is NavigationContext context)
        {
            ViewModel.Initialize(context.GameProfileId);
        }
    }

    private void CharactersPage_Unloaded(object? sender, RoutedEventArgs e)
    {
        Unloaded -= CharactersPage_Unloaded;
        ViewModel.Dispose();
    }

    ~CharactersPage()
    {
        System.Diagnostics.Debug.WriteLine("[GC CHECK] *** CharactersPage FINALIZED ***");
    }

    private void ListView_ContainerContentChanging(ListViewBase sender, ContainerContentChangingEventArgs args)
    {
        ListViewVirtualizationHelper.ProcessPhasedUpdate<CharacterListItemViewModel, CharacterCard>(
            args,
            (card, vm, phase) => card.UpdateProperties(vm, phase)
        );
    }

    private async void AddCharacterConfirm_Click(object sender, RoutedEventArgs e)
    {
        AddCharacterFlyout.Hide();
        var created = await ViewModel.AddCharacterForm.SubmitAsync();
        NavigateToCharacter(created!);
    }

    private void CharacterCard_Click(object sender, RoutedEventArgs e)
    {
        if (sender is FrameworkElement element && element.DataContext is CharacterListItemViewModel character)
            NavigateToCharacter(character);
    }

    private void NavigateToCharacter(CharacterListItemViewModel character)
    {
        // 1. Kill the scrollbars completely so they don't render during transition
        ScrollViewer.SetVerticalScrollBarVisibility(CharactersList, ScrollBarVisibility.Hidden);
        ScrollViewer.SetHorizontalScrollBarVisibility(CharactersList, ScrollBarVisibility.Hidden);

        _navService.UpdatePresentation(
            AppRoute.CharacterDetails,
            p => p.Label = character.DisplayName);

        _navService.NavigateTo(
            AppRoute.CharacterDetails,
            new NavigationContext
            {
                GameProfileId = ViewModel.GameProfileId,
                CharacterKey = character.CharacterKey
            });
    }
}