using Microsoft.Extensions.DependencyInjection;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Navigation;
using WinUIModToggler.UI.Models.Navigation;
using WinUIModToggler.UI.Services;
using WinUIModToggler.UI.Views.Controls.GameProfiles;
using WinUIModToggler.ViewModels.GameProfiles;

namespace WinUIModToggler.UI.Views.Pages.GameProfiles;

public sealed partial class NamespacesPage : Page
{
    public NamespacesPageViewModel ViewModel { get; }
    private readonly AppNavigationService _navService;

    public NamespacesPage()
    {
        ViewModel = App.Services.GetRequiredService<NamespacesPageViewModel>();
        _navService = App.Services.GetRequiredService<AppNavigationService>();

        InitializeComponent();

        Unloaded += (_, _) => ViewModel.Dispose();
    }

    protected override void OnNavigatedTo(NavigationEventArgs e)
    {
        base.OnNavigatedTo(e);

        ScrollViewer.SetVerticalScrollBarVisibility(PageScrollViewer, ScrollBarVisibility.Auto);

        if (e.Parameter is NavigationContext context)
        {
            ViewModel.Initialize(context.GameProfileId);
        }
    }

    private void NamespaceCard_Click(object sender, RoutedEventArgs e)
    {
        if (sender is NamespaceCard card && (card.ViewModel ?? card.DataContext as NamespaceListItemViewModel) is { } clickedNamespace)
        {
            NavigateToNamespace(clickedNamespace);
        }
    }

    private async void CreateNamespaceConfirm_Click(object sender, RoutedEventArgs e)
    {
        AddNamespaceFlyout.Hide();
        var created = await ViewModel.AddNamespaceForm.SubmitAsync();
        if (created is not null)
        {
            NavigateToNamespace(created);
        }
    }

    private void NavigateToNamespace(NamespaceListItemViewModel ns)
    {
        // Kill the scrollbars completely so they don't render during transition
        ScrollViewer.SetVerticalScrollBarVisibility(PageScrollViewer, ScrollBarVisibility.Hidden);
        ScrollViewer.SetHorizontalScrollBarVisibility(PageScrollViewer, ScrollBarVisibility.Hidden);

        _navService.UpdatePresentation(AppRoute.NamespaceDetails, p =>
        {
            p.Label = $"Namespace: {ns.RoutingKeyword}";
        });

        _navService.NavigateTo(AppRoute.NamespaceDetails, new NavigationContext
        {
            GameProfileId = ViewModel.GameProfileId,
            NamespaceRoutingKeyword = ns.RoutingKeyword
        });
    }
}
