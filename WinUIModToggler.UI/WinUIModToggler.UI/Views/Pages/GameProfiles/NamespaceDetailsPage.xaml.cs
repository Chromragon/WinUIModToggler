using Microsoft.Extensions.DependencyInjection;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Navigation;
using WinUIModToggler.UI.Models.Navigation;
using WinUIModToggler.UI.Services;
using WinUIModToggler.UI.Views.Controls.GameProfiles;
using WinUIModToggler.ViewModels.GameProfiles;

namespace WinUIModToggler.UI.Views.Pages.GameProfiles;

public sealed partial class NamespaceDetailsPage : Page
{
    public NamespaceDetailsPageViewModel ViewModel { get; }
    private readonly AppNavigationService _navService;

    public NamespaceDetailsPage()
    {
        ViewModel = App.Services.GetRequiredService<NamespaceDetailsPageViewModel>();
        _navService = App.Services.GetRequiredService<AppNavigationService>();

        InitializeComponent();

        Unloaded += (_, _) => ViewModel.Dispose();
    }

    protected override void OnNavigatedTo(NavigationEventArgs e)
    {
        base.OnNavigatedTo(e);

        ScrollViewer.SetVerticalScrollBarVisibility(SectionsList, ScrollBarVisibility.Auto);
        ScrollViewer.SetHorizontalScrollBarVisibility(SectionsList, ScrollBarVisibility.Disabled);

        if (e.Parameter is NavigationContext context)
        {
            if (!string.IsNullOrEmpty(context.NamespaceRoutingKeyword))
            {
                _navService.UpdatePresentation(AppRoute.NamespaceDetails, p =>
                {
                    p.Label = $"Namespace: {context.NamespaceRoutingKeyword}";
                });
            }

            ViewModel.Initialize(context.GameProfileId, context.NamespaceRoutingKeyword);
        }
    }

    private void DimensionsSettingsCard_Click(object sender, RoutedEventArgs e)
    {
        // Kill the scrollbars completely so they don't render during transition
        ScrollViewer.SetVerticalScrollBarVisibility(SectionsList, ScrollBarVisibility.Hidden);
        ScrollViewer.SetHorizontalScrollBarVisibility(SectionsList, ScrollBarVisibility.Hidden);

        _navService.NavigateTo(AppRoute.Dimensions, new NavigationContext
        {
            GameProfileId = ViewModel.GameProfileId,
            NamespaceRoutingKeyword = ViewModel.NamespaceRoutingKeyword
        });
    }

    private void SectionCard_Click(object sender, RoutedEventArgs e)
    {
        if (sender is SectionCard card && (card.ViewModel ?? card.DataContext as SectionListItemViewModel) is { } clickedSection)
        {
            NavigateToSection(clickedSection);
        }
    }

    private async void CreateSectionConfirm_Click(object sender, RoutedEventArgs e)
    {
        AddSectionFlyout.Hide();
        var created = await ViewModel.AddSectionForm.SubmitAsync();
        if (created is not null)
        {
            NavigateToSection(created);
        }
    }

    private void NavigateToSection(SectionListItemViewModel sec)
    {
        // Kill the scrollbars completely so they don't render during transition
        ScrollViewer.SetVerticalScrollBarVisibility(SectionsList, ScrollBarVisibility.Hidden);
        ScrollViewer.SetHorizontalScrollBarVisibility(SectionsList, ScrollBarVisibility.Hidden);

        _navService.UpdatePresentation(AppRoute.SectionDetails, p =>
        {
            p.Label = sec.DisplayName;
        });

        _navService.NavigateTo(AppRoute.SectionDetails, new NavigationContext
        {
            GameProfileId = ViewModel.GameProfileId,
            NamespaceRoutingKeyword = ViewModel.NamespaceRoutingKeyword,
            SectionKey = sec.SectionKey,
            SectionDisplayName = sec.DisplayName
        });
    }
}
