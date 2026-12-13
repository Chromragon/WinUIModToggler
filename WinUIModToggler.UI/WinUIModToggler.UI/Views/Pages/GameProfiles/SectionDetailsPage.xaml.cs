using Microsoft.Extensions.DependencyInjection;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Navigation;
using System;
using Windows.Storage.Pickers;
using WinUIModToggler.UI.Models.Navigation;
using WinUIModToggler.UI.Services;
using WinUIModToggler.ViewModels.GameProfiles;

namespace WinUIModToggler.UI.Views.Pages.GameProfiles;

public sealed partial class SectionDetailsPage : Page
{
    public SectionDetailsPageViewModel ViewModel { get; }
    private readonly AppNavigationService _navService;
    private readonly SectionIconCacheService _iconCache;

    public SectionDetailsPage()
    {
        ViewModel = App.Services.GetRequiredService<SectionDetailsPageViewModel>();
        _navService = App.Services.GetRequiredService<AppNavigationService>();
        _iconCache = App.Services.GetRequiredService<SectionIconCacheService>();

        InitializeComponent();

        Unloaded += (_, _) => ViewModel.Dispose();
    }

    protected override void OnNavigatedTo(NavigationEventArgs e)
    {
        base.OnNavigatedTo(e);

        ScrollViewer.SetVerticalScrollBarVisibility(TargetsList, ScrollBarVisibility.Auto);
        ScrollViewer.SetHorizontalScrollBarVisibility(TargetsList, ScrollBarVisibility.Disabled);

        if (e.Parameter is NavigationContext context)
        {
            ViewModel.Initialize(
                context.GameProfileId,
                context.NamespaceRoutingKeyword,
                context.SectionKey);
        }
    }

    private async void EditDisplayNameConfirm_Click(object sender, RoutedEventArgs e)
    {
        EditDisplayNameFlyout.Hide();
        await ViewModel.EditDisplayNameForm.SubmitAsync();

        _navService.UpdatePresentation(AppRoute.SectionDetails, p =>
        {
            p.Label = ViewModel.DisplayName;
        });
    }

    private async void SelectIcon_Click(object sender, RoutedEventArgs e)
    {
        var picker = new FileOpenPicker();
        var hwnd = WinRT.Interop.WindowNative.GetWindowHandle(App.MainWindow);
        WinRT.Interop.InitializeWithWindow.Initialize(picker, hwnd);

        picker.ViewMode = PickerViewMode.Thumbnail;
        picker.SuggestedStartLocation = PickerLocationId.PicturesLibrary;
        picker.FileTypeFilter.Add(".png");
        picker.FileTypeFilter.Add(".jpg");
        picker.FileTypeFilter.Add(".jpeg");
        picker.FileTypeFilter.Add(".webp");

        var file = await picker.PickSingleFileAsync();
        if (file is not null)
        {
            _iconCache.InvalidateSectionIcon(ViewModel.IconPath);
            ViewModel.UpdateSectionIconAsync(file.Path);
        }
    }

    private void RemoveIcon_Click(object sender, RoutedEventArgs e)
    {
        _iconCache.InvalidateSectionIcon(ViewModel.IconPath);
        ViewModel.RemoveSectionIcon();
    }

    private async void AddTargetConfirm_Click(object sender, RoutedEventArgs e)
    {
        AddTargetFlyout.Hide();
        await ViewModel.AddTargetForm.SubmitAsync();
    }
}
