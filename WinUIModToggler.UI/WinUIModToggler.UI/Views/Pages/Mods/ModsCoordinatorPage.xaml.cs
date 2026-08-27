using Microsoft.Extensions.DependencyInjection;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Navigation;
using System;
using System.Collections.Generic;
using System.Linq;
using WinUIModToggler.UI.Models.Navigation;

namespace WinUIModToggler.UI.Views.Pages.Mods;

public sealed partial class ModsCoordinatorPage : Page
{
    private readonly Dictionary<ModsTab, Type> _tabPages = new()
    {
        { ModsTab.Character, typeof(CharacterModsPage) },
        { ModsTab.Other, typeof(OtherModsPage) },
        { ModsTab.Unresolved, typeof(UnresolvedModsPage) }
    };

    public ModsPageViewModel ViewModel { get; }

    public ModsCoordinatorPage()
    {
        ViewModel = App.Services.GetRequiredService<ModsPageViewModel>();

        InitializeComponent();

        Unloaded += ModsPage_Unloaded;
    }

    protected override void OnNavigatedTo(NavigationEventArgs e)
    {
        base.OnNavigatedTo(e);

        if (e.Parameter is not NavigationContext context)
            return;

        ViewModel.Initialize(context.GameProfileId);

        NavigateToTab(context.InitialModsTab);
    }

    private void ModsPage_Unloaded(object? sender, RoutedEventArgs e)
    {
        ViewModel.Dispose();
    }

    private void NavigationView_SelectionChanged(
        NavigationView sender,
        NavigationViewSelectionChangedEventArgs args)
    {
        if (args.SelectedItemContainer is not NavigationViewItem item)
            return;

        if (!Enum.TryParse<ModsTab>(item.Tag?.ToString(), out var tab))
            return;

        NavigateToTab(tab);
    }

    private void NavigateToTab(ModsTab tab)
    {
        var pageType = _tabPages[tab];

        if (ContentFrame.CurrentSourcePageType != pageType)
        {
            ContentFrame.Navigate(
                pageType,
                new NavigationContext
                {
                    GameProfileId = ViewModel.GameProfileId
                });
        }

        SelectNavigationItem(tab);
    }

    private void SelectNavigationItem(ModsTab tab)
    {
        foreach (var item in nvSample.MenuItems.OfType<NavigationViewItem>())
        {
            if (item.Tag?.ToString() == tab.ToString())
            {
                nvSample.SelectedItem = item;
                break;
            }
        }
    }
}