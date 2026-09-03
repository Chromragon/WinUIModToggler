using Microsoft.Extensions.DependencyInjection;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;
using System;
using System.ComponentModel;
using System.Threading.Tasks;
using WinUIModToggler.AppRuntime.Models;
using WinUIModToggler.UI.Services;
using WinUIModToggler.Utilities;

namespace WinUIModToggler.UI.Views.Controls.ModBrowsing;

public sealed partial class ModCard : UserControl
{
    private ModCardViewModel? ViewModel => DataContext as ModCardViewModel;
    private bool _cardStyleLoaded = false;

    public ModCard()
    {
        InitializeComponent();
        DataContextChanged += ModCard_DataContextChanged;
        PreviewFlipView.SelectedIndexChanged += PreviewFlipView_SelectedIndexChanged;
    }

    private void PreviewFlipView_SelectedIndexChanged(object? sender, EventArgs e)
    {
        UpdatePreviewNavigationButtons();
    }

    private void UpdatePreviewNavigationButtons()
    {
        bool hasPrevious = PreviewFlipView.SelectedIndex > 0;
        bool hasNext = PreviewFlipView.SelectedIndex >= 0 &&
                       PreviewFlipView.SelectedIndex < PreviewFlipView.Count - 1;

        PreviousButton.Visibility =
            hasPrevious ? Visibility.Visible : Visibility.Collapsed;

        NextButton.Visibility =
            hasNext ? Visibility.Visible : Visibility.Collapsed;
    }

    private void ModCard_DataContextChanged(
        FrameworkElement sender,
        DataContextChangedEventArgs args)
    {
        UpdateVisualState();

        UpdateActivationState(useTransitions: false);
    }

    private void UpdateVisualState()
    {
        if (ViewModel is null) return;

        // Direct UI configuration from presentation-ready ViewModel data
        bool hasPreview = ViewModel.PreviewImagePaths.Count > 0;

        PreviewFlipView.SetImages(ViewModel.PreviewImagePaths);

        PreviewFlipView.Visibility = hasPreview ? Visibility.Visible : Visibility.Collapsed;
        FallbackLayer.Visibility = hasPreview ? Visibility.Collapsed : Visibility.Visible;

        //ModNameLabel.Text = ViewModel.ModName;
        //AuthorLabel.Text = ViewModel.Author ?? "Unknown";
        //CharacterLabel.Text = ViewModel.CharacterDisplayName;
        //BadgeLabel.Text = ViewModel.IsDisabled ? "DISABLED" : "ENABLED";

        if (_cardStyleLoaded is false)
        {
            LoadCardStyle();
            _cardStyleLoaded = true;
        }

        OverlayLayer.DataContext = ViewModel;

 
        UpdatePreviewNavigationButtons();
    }

    private void LoadCardStyle()
    {
        var style = ViewModel?.DefaultCardStyle;
        if (style is null)
            return;

        var _styleService = App.Services.GetRequiredService<CardStyleService>();
        OverlayLayer.Content = _styleService.LoadLayer(style.OverlayPath, style);
        PlaceholderLayer.Content = _styleService.LoadLayer(style.PlaceholderPath, style);
    }

    // ==========================================
    // USER INPUT / INTERACTION
    // ==========================================
    private async void CardRoot_PointerPressed(object sender, PointerRoutedEventArgs e)
    {
        if (ViewModel is null) return;

        // Check for left click to toggle the mod
        if (e.GetCurrentPoint(CardRoot).Properties.IsLeftButtonPressed)
        {
            // Temporarily disable this control to prevent double-click race conditions
            IsHitTestVisible = false;
            try
            {
                // Route the command cleanly straight down into the ViewModel gateway
                await ViewModel.ToggleModStateAsync();

                UpdateActivationState(useTransitions: false);

                //UpdateVisualState();
            }
            finally
            {
                IsHitTestVisible = true;
            }
        }
    }

    private void ViewModel_PropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        // Adjust "IsEnabled" to whatever property name your ViewModel uses for the active state
        if (e.PropertyName == "IsEnabled" || e.PropertyName == "IsActive")
        {
            UpdateActivationState(useTransitions: true);
        }
    }

    private void UpdateActivationState(bool useTransitions)
    {
        // Replace with your actual property reference or dynamic evaluation
        bool isEnabled = ViewModel.IsEnabled == true;

        string targetState = isEnabled ? "EnabledState" : "DisabledState";

        // Pass CardRoot (the Grid container holding the VisualStateManager)
        VisualStateManager.GoToState(this, targetState, useTransitions);
    }

    private void Card_RightTapped(object sender, RightTappedRoutedEventArgs e)
    {
        if (ViewModel is null)
            return;

        MenuFlyout menu = BuildContextMenu();

        //CursorFix.SetEnabled(menu, true);

        menu.ShowAt(CardRoot, e.GetPosition(CardRoot));

        e.Handled = true;
    }

    private MenuFlyout BuildContextMenu()
    {
        MenuFlyout menu = new();

        menu.Items.Add(BuildPreviewMenu());

        return menu;
    }

    private MenuFlyoutSubItem BuildPreviewMenu()
    {
        MenuFlyoutSubItem previewMenu = new()
        {
            Text = "Preview Image",
            Icon = new FontIcon
            {
                Glyph = "\uE91B" // image icon
            }
        };

        bool hasPreviews = ViewModel!.PreviewImagePaths.Count > 0;
        int currentIndex = PreviewFlipView.SelectedIndex;

        if (!hasPreviews)
        {
            previewMenu.Items.Add(CreateMenuItem(
                "Paste",
                PastePreview_Click));

            return previewMenu;
        }

        previewMenu.Items.Add(CreateMenuItem(
            "Paste and Replace",
            PasteAndReplacePreview_Click));

        previewMenu.Items.Add(CreateMenuItem(
            "Paste Before",
            PasteBeforePreview_Click));

        previewMenu.Items.Add(CreateMenuItem(
            "Paste After",
            PasteAfterPreview_Click));

        previewMenu.Items.Add(new MenuFlyoutSeparator());

        previewMenu.Items.Add(CreateMenuItem(
            "Delete Current",
            DeleteCurrentPreview_Click));

        return previewMenu;
    }

    private static MenuFlyoutItem CreateMenuItem(
        string text,
        RoutedEventHandler click)
    {
        MenuFlyoutItem item = new()
        {
            Text = text
        };

        item.Click += click;

        return item;
    }

    private async void PastePreview_Click(object sender, RoutedEventArgs e)
    {
        string? imagePath = await GetClipboardImagePathAsync();

        if (imagePath is null)
            return;

        Result result = await ViewModel!.InsertPreviewImageAsync(
            ViewModel.PreviewImagePaths.Count,
            imagePath);

        if (!result.IsSuccess)
        {
            await ShowPreviewImageErrorDialog(result.ErrorMessage!);
            return;
        }

        UpdateVisualState();
    }

    private async void DeleteCurrentPreview_Click(object sender, RoutedEventArgs e)
    {
        await ExecuteCurrentPreviewOperation(
            ViewModel!.DeletePreviewImageAsync,
            PreviewFlipView.RemoveCurrent);
    }

    private async void PasteAndReplacePreview_Click(object sender, RoutedEventArgs e)
    {
        string? imagePath = await GetClipboardImagePathAsync();

        if (imagePath is null)
            return;

        await ExecuteCurrentPreviewOperation(
            index => ViewModel!.ReplacePreviewImageAsync(index, imagePath),
            () => PreviewFlipView.ReplaceCurrent(imagePath));
    }

    private async void PasteBeforePreview_Click(object sender, RoutedEventArgs e)
    {
        string? imagePath = await GetClipboardImagePathAsync();

        if (imagePath is null)
            return;

        await ExecuteCurrentPreviewOperation(
            index => ViewModel!.InsertPreviewImageAsync(index, imagePath),
            () => PreviewFlipView.InsertBeforeCurrent(imagePath));
    }

    private async void PasteAfterPreview_Click(object sender, RoutedEventArgs e)
    {
        string? imagePath = await GetClipboardImagePathAsync();

        if (imagePath is null)
            return;

        await ExecuteCurrentPreviewOperation(
            index => ViewModel!.InsertPreviewImageAsync(index + 1, imagePath),
            () => PreviewFlipView.InsertAfterCurrent(imagePath));
    }

    private async Task<string?> GetClipboardImagePathAsync()
    {
        var clipboardResult = await ClipboardImageResolver.GetImagePathAsync();

        if (!clipboardResult.IsSuccess)
        {
            await ShowPreviewImageErrorDialog(clipboardResult.ErrorMessage!);
            return null;
        }

        return clipboardResult.Value;
    }

    private async Task ExecuteCurrentPreviewOperation(
    Func<int, Task<Result>> operation,
    Action onSuccess)
    {
        if (ViewModel is null)
            return;

        int index = PreviewFlipView.SelectedIndex;

        if (index < 0)
            return;

        Result result = await operation(index);

        if (!result.IsSuccess)
        {
            await ShowPreviewImageErrorDialog(result.ErrorMessage!);
            return;
        }

        onSuccess();
    }

    // ==========================================
    // HELPERS
    // ==========================================
    private async Task ShowPreviewImageErrorDialog(string message)
    {
        ContentDialog dialog = new()
        {
            Title = "Couldn't update preview images",
            Content = message,
            CloseButtonText = "OK",
            XamlRoot = XamlRoot
        };

        await dialog.ShowAsync();
    }

    private void PreviousButton_Click(object sender, RoutedEventArgs e)
    {
        PreviewFlipView.Previous();
        
    }

    private void NextButton_Click(object sender, RoutedEventArgs e)
    {
        PreviewFlipView.Next();
    }
}
