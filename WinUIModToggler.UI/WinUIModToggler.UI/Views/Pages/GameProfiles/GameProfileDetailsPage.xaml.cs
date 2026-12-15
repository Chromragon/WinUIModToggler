using Microsoft.Extensions.DependencyInjection;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Navigation;
using System;
using Windows.Storage.Pickers;
using WinUIModToggler.UI.Models.Navigation;
using WinUIModToggler.UI.Services;
using WinUIModToggler.UI.Utilities;
using WinUIModToggler.UI.Views.Controls.GameProfiles;
using WinUIModToggler.ViewModels;
using WinUIModToggler.ViewModels.GameProfiles;

namespace WinUIModToggler.UI.Views.Pages.GameProfiles;

public sealed partial class GameProfileDetailsPage : Page
{
    private readonly AppNavigationService _navService;
    public GameProfileDetailsPageViewModel ViewModel { get; }

    public GameProfileDetailsPage()
    {
        ViewModel = App.Services.GetRequiredService<GameProfileDetailsPageViewModel>();
        _navService = App.Services.GetRequiredService<AppNavigationService>();

        InitializeComponent();

        Unloaded += GameProfileDetailsPage_Unloaded;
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

    private void GameProfileDetailsPage_Unloaded(object? sender, RoutedEventArgs e)
    {
        ViewModel.Dispose();
    }

    private string GetPrimaryNamespacePlaceholder(bool hasOptions) =>
        hasOptions ? string.Empty : "None available";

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
            GameDisplayName = ViewModel.CurrentDisplayName,
            NamespaceRoutingKeyword = ns.RoutingKeyword
        });
    }

    private void EditProfileNameFlyout_Opening(object sender, object e)
    {
        NameSaveError.IsOpen = false;
        ViewModel.EditDisplayNameForm.Fields.DisplayName.Value = ViewModel.CurrentDisplayName;
        ViewModel.EditDisplayNameForm.AcceptChanges();
    }

    private async void SaveProfileName_Click(object sender, RoutedEventArgs e)
    {
        if (await SettingsFormFlyout.SubmitAsync(
            ViewModel.EditDisplayNameForm, EditProfileNameFlyout, (Button)sender, NameSaveError))
        {
            _navService.UpdatePresentation(AppRoute.GameProfileDetails,
                presentation => presentation.Label = ViewModel.EditDisplayNameForm.Fields.DisplayName.Value.Trim());
        }
    }

    private void OpenFolder_Click(object sender, RoutedEventArgs e) =>
        ExplorerLauncher.OpenFolder(ViewModel.CurrentModsFolderPath);

    private async void SelectProfileIcon_Click(object sender, RoutedEventArgs e)
    {
        ProfileIconCard.IsEnabled = false;
        ProfileIconError.IsOpen = false;

        try
        {
            var picker = new FileOpenPicker
            {
                ViewMode = PickerViewMode.Thumbnail,
                SuggestedStartLocation = PickerLocationId.PicturesLibrary
            };
            WinRT.Interop.InitializeWithWindow.Initialize(picker, WinRT.Interop.WindowNative.GetWindowHandle(App.MainWindow));
            foreach (var extension in new[] { ".png", ".jpg", ".jpeg", ".webp", ".bmp" })
                picker.FileTypeFilter.Add(extension);

            var file = await picker.PickSingleFileAsync();
            if (file is not null && IsLoaded)
                await ViewModel.UpdateIconAsync(file.Path);
        }
        catch (Exception ex)
        {
            ProfileIconError.Message = ex.Message;
            ProfileIconError.IsOpen = true;
        }
        finally
        {
            ProfileIconCard.IsEnabled = true;
        }
    }

    private void RemoveProfileIcon_Click(object sender, RoutedEventArgs e) =>
        ApplySetting(ProfileIconError, ViewModel.RemoveIcon);

    private async void ChooseFolder_Click(object sender, RoutedEventArgs e)
    {
        var picker = new FolderPicker();
        WinRT.Interop.InitializeWithWindow.Initialize(picker, WinRT.Interop.WindowNative.GetWindowHandle(App.MainWindow));
        picker.FileTypeFilter.Add("*");
        var folder = await picker.PickSingleFolderAsync();
        if (folder is not null && IsLoaded)
            ApplySetting(ProfileError, () => ViewModel.ChooseModsFolder(folder.Path));
    }

    private void ProfileStatusToggle_Toggled(object sender, RoutedEventArgs e)
    {
        if (sender is ToggleSwitch toggle && (!toggle.IsOn || ViewModel.CanEnableProfile) && toggle.IsOn != ViewModel.IsProfileEnabled)
        {
            ApplySetting(ProfileError, () => ViewModel.ToggleProfileStatus(toggle.IsOn));
            if (ProfileError.IsOpen)
                toggle.IsOn = ViewModel.IsProfileEnabled;
        }
    }

    private async void ChooseToggleFile_Click(object sender, RoutedEventArgs e)
    {
        var picker = new FileOpenPicker();
        WinRT.Interop.InitializeWithWindow.Initialize(picker, WinRT.Interop.WindowNative.GetWindowHandle(App.MainWindow));
        picker.FileTypeFilter.Add(".ini");
        var file = await picker.PickSingleFileAsync();
        if (file is not null && IsLoaded)
            ApplySetting(ToggleError, () => ViewModel.ChooseToggleFile(file.Path));
    }

    private void ToggleRetention_Toggled(object sender, RoutedEventArgs e)
    {
        if (sender is ToggleSwitch toggle && ViewModel.CanRetainModToggles && toggle.IsOn != ViewModel.RetainModToggles)
        {
            ApplySetting(ToggleError, () => ViewModel.SetToggleRetention(toggle.IsOn));
            if (ToggleError.IsOpen)
                toggle.IsOn = ViewModel.RetainModToggles;
        }
    }

    private static void ApplySetting(InfoBar feedback, Action update)
    {
        feedback.IsOpen = false;
        try
        {
            update();
        }
        catch (Exception ex)
        {
            feedback.Message = ex.Message;
            feedback.IsOpen = true;
        }
    }

    private void UnresolvedModsCard_Click(object sender, RoutedEventArgs e) =>
        _navService.NavigateTo(AppRoute.UnresolvedMods, new NavigationContext { GameProfileId = ViewModel.GameProfileId });

    private void ModsCard_Click(object sender, RoutedEventArgs e)
    {
        _navService.NavigateTo(AppRoute.Mods, new NavigationContext
        {
            GameProfileId = ViewModel.GameProfileId,
            ModsList = new ModsListState()
        });
    }
}
