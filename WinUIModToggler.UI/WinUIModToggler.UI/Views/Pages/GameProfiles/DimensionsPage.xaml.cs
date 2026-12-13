using Microsoft.Extensions.DependencyInjection;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Navigation;
using WinUIModToggler.UI.Models.Navigation;
using WinUIModToggler.ViewModels.GameProfiles;

namespace WinUIModToggler.UI.Views.Pages.GameProfiles;

public sealed partial class DimensionsPage : Page
{
    public DimensionsPageViewModel ViewModel { get; }

    public DimensionsPage()
    {
        ViewModel = App.Services.GetRequiredService<DimensionsPageViewModel>();

        InitializeComponent();

        Unloaded += DimensionsPage_Unloaded;
    }

    // ==========================================
    // 🗺️ Navigation Lifecycle
    // ==========================================
    protected override void OnNavigatedTo(NavigationEventArgs e)
    {
        base.OnNavigatedTo(e);

        ScrollViewer.SetVerticalScrollBarVisibility(DimensionsList, ScrollBarVisibility.Auto);
        ScrollViewer.SetHorizontalScrollBarVisibility(DimensionsList, ScrollBarVisibility.Disabled);

        if (e.Parameter is NavigationContext context)
        {
            ViewModel.Initialize(context.GameProfileId, context.NamespaceRoutingKeyword);
        }
    }

    private void DimensionsPage_Unloaded(object? sender, RoutedEventArgs e)
    {
        ViewModel.Dispose();
    }

    // ==========================================
    // ⚡ Event Handlers
    // ==========================================
    private async void AddDimensionConfirm_Click(object sender, RoutedEventArgs e)
    {
        AddDimensionFlyout.Hide();
        await ViewModel.AddDimensionForm.SubmitAsync();
    }
}
