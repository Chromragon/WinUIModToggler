using Microsoft.Extensions.DependencyInjection;
using Microsoft.UI;
using Microsoft.UI.Composition;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Hosting;
using Microsoft.UI.Xaml.Input;
using Microsoft.UI.Xaml.Media;
using System;
using System.Globalization;
using System.Threading.Tasks;
using Windows.UI;
using WinUIModToggler.AppRuntime.Models;
using WinUIModToggler.UI.Behaviors;
using WinUIModToggler.UI.Extensions;
using WinUIModToggler.UI.Services;
using WinUIModToggler.Utilities;
using WinUIModToggler.ViewModels.Mods;

namespace WinUIModToggler.UI.Views.Controls.ModBrowsing;

public sealed partial class ModCard : UserControl
{
    private ModCardViewModel? ViewModel => DataContext as ModCardViewModel;
    private CompositionColorBrush? _compColorBrush;
    private ExpressionAnimation? _colorAnimation;
    private ShapeVisual? _borderVisual;
    private IDisposable? _isEnabledSubscription;
    private bool _cardStyleLoaded = false;

    public ModCard()
    {
        InitializeComponent();

        DataContextChanged += ModCard_DataContextChanged;
        PreviewFlipView.SelectedIndexChanged += PreviewFlipView_SelectedIndexChanged;
        Loaded += ModCard_Loaded;
        Unloaded += ModCard_Unloaded;
    }

    private void ModCard_Loaded(object sender, RoutedEventArgs e)
    {
        SetupCompositionBrush();
        UpdateVisualState();
        SetupEnabledSubscription();
    }

    private void ModCard_Unloaded(object sender, RoutedEventArgs e)
    {
        _compColorBrush?.Dispose();
        _borderVisual?.Dispose();
        _colorAnimation?.Dispose();
        _isEnabledSubscription?.Dispose();
        _compColorBrush = null;
        _borderVisual = null;
        _colorAnimation = null;
        _isEnabledSubscription = null;
    }

    private void UpdateActivationState(bool isEnabled)
    {
        ActiveStateBorder.Visibility = isEnabled ? Visibility.Visible : Visibility.Collapsed;
    }

    private void SetupCompositionBrush()
    {
        // Re-create composition visual if it already exists or if CardStyle isn't loaded yet
        if (ViewModel?.CardStyle is not { } style)
            return;

        if (_borderVisual != null)
        {
            _compColorBrush?.Dispose();
            _colorAnimation?.Dispose();
            _borderVisual.Dispose();
            _compColorBrush = null;
            _colorAnimation = null;
            _borderVisual = null;
        }

        var syncService = App.Services.GetRequiredService<ModCardAnimationSyncService>();
        var compositor = syncService.Compositor;

        var borderElementVisual =
            ElementCompositionPreview.GetElementVisual(ActiveStateBorder);

        // ─────────────────────────────────────────────
        // Color Brush & Animation
        // ─────────────────────────────────────────────

        Color dimColor = Color.FromArgb(255, 0x8F, 0xBB, 0x00);
        Color brightColor = Color.FromArgb(255, 0xF9, 0xDA, 0x00);

        var colorBrush = compositor.CreateColorBrush();
        colorBrush.Color = dimColor;
        _compColorBrush = colorBrush;

        var colorAnimation = compositor.CreateExpressionAnimation("ColorLerp(brightColor, dimColor, shared.Progress)");
        colorAnimation.SetReferenceParameter("shared", syncService.SharedPropertySet);
        colorAnimation.SetColorParameter("brightColor", brightColor);
        colorAnimation.SetColorParameter("dimColor", dimColor);
        colorBrush.StartAnimation("Color", colorAnimation);
        _colorAnimation = colorAnimation;

        // ─────────────────────────────────────────────
        // Dynamic Rounded Border Geometry
        // ─────────────────────────────────────────────

        float strokeThickness = (float)style.Manifest.CardActiveBroderThickness;
        float cornerRadius = (float)style.Manifest.CardCornerRadius;

        var geometry = compositor.CreateRoundedRectangleGeometry();

        geometry.CornerRadius =
            new System.Numerics.Vector2(cornerRadius, cornerRadius);

        geometry.Offset =
            new System.Numerics.Vector2(
                strokeThickness / 2f,
                strokeThickness / 2f);

        var geometrySizeAnimation =
            compositor.CreateExpressionAnimation(
                "Vector2(" +
                "Max(0, visual.Size.X - stroke), " +
                "Max(0, visual.Size.Y - stroke)" +
                ")");

        geometrySizeAnimation.SetReferenceParameter(
            "visual",
            borderElementVisual);

        geometrySizeAnimation.SetScalarParameter(
            "stroke",
            strokeThickness);

        geometry.StartAnimation(
            "Size",
            geometrySizeAnimation);

        // ─────────────────────────────────────────────
        // Shape
        // ─────────────────────────────────────────────

        var shape = compositor.CreateSpriteShape(geometry);

        shape.StrokeBrush = colorBrush;
        shape.StrokeThickness = strokeThickness;

        var shapeVisual = compositor.CreateShapeVisual();
        shapeVisual.Opacity = 1.0f;

        shapeVisual.Shapes.Add(shape);

        // Match the XAML Border's actual size.
        var visualSizeAnimation =
            compositor.CreateExpressionAnimation("visual.Size");

        visualSizeAnimation.SetReferenceParameter(
            "visual",
            borderElementVisual);

        shapeVisual.StartAnimation(
            "Size",
            visualSizeAnimation);

        // ─────────────────────────────────────────────
        // Attach
        // ─────────────────────────────────────────────

        _borderVisual = shapeVisual;

        ElementCompositionPreview.SetElementChildVisual(
            ActiveStateBorder,
            shapeVisual);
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
        SetupEnabledSubscription();

        // Update state immediately for current DataContext value
        UpdateVisualState();
    }

    private void SetupEnabledSubscription()
    {
        // Clean up previous subscription when DataContext changes or is recycled
        _isEnabledSubscription?.Dispose();
        _isEnabledSubscription = null;

        if (ViewModel is not null)
        {
            // Subscribe to IsEnabled changes via ObserveProperty
            _isEnabledSubscription = ViewModel
                .ObserveProperty(x => x.IsEnabled)
                .Subscribe(x => UpdateActivationState(x));
        }
    }

    private void UpdateVisualState()
    {
        if (ViewModel is null) return;

        // Direct UI configuration from presentation-ready ViewModel data
        bool hasPreview = ViewModel.PreviewImagePaths.Count > 0;

        PreviewFlipView.SetImages(ViewModel.PreviewImagePaths);

        PreviewFlipView.Visibility = hasPreview ? Visibility.Visible : Visibility.Collapsed;
        PlaceholderLayer.Visibility = hasPreview ? Visibility.Collapsed : Visibility.Visible;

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
        var style = ViewModel?.CardStyle;
        if (style is null)
            return;

        var styleService = App.Services.GetRequiredService<CardStyleService>();

        // 1. Load Dynamic Layers
        OverlayLayer.Content = styleService.LoadLayer(style.OverlayPath, style);
        PlaceholderLayer.Content = styleService.LoadLayer(style.PlaceholderPath, style);

        // 2. Set Outer & Container Sizes
        CardRoot.Width = style.Manifest.CardWidth;
        CardRoot.Height = style.Manifest.CardHeight;

        double flipWidth = Math.Max(1, style.Manifest.CardWidth - (style.Manifest.CardBorderThickness * 2));
        double flipHeight = Math.Max(1, style.Manifest.CardHeight - (style.Manifest.CardBorderThickness * 2));
        PreviewFlipView.SetViewportSize(flipWidth, flipHeight);

        ShadowRect.Visibility = style.Manifest.CardShadowEnabled
            ? Visibility.Visible
            : Visibility.Collapsed;

        ShadowRect.Width = style.Manifest.CardWidth;
        ShadowRect.Height = style.Manifest.CardHeight;

        CardContainer.Width = style.Manifest.CardWidth;
        CardContainer.Height = style.Manifest.CardHeight;

        ActiveStateBorder.Width = style.Manifest.CardWidth;
        ActiveStateBorder.Height = style.Manifest.CardHeight;

        // Assign border brush from hex string "1e1e1e"
        var borderBrush = style.Manifest.BorderBrushSolidColor.ToSolidColorBrush();
        CardContainer.BorderBrush = borderBrush;

        // 3. Apply Radii & Stroke Widths
        CornerRadius outerRadius = new(style.Manifest.CardCornerRadius);
        CornerRadius innerRadius = new(Math.Max(0, style.Manifest.CardCornerRadius - style.Manifest.CardBorderThickness));

        CardContainer.CornerRadius = outerRadius;
        CardContainer.BorderThickness = new Thickness(style.Manifest.CardBorderThickness);
        InnerClippingBorder.CornerRadius = innerRadius;

        ShadowRect.CornerRadius = outerRadius;

        // 4. Update Shadow Depth Elevation
        //if (!string.IsNullOrWhiteSpace(style.Manifest.CardShadowTranslation))
        //{
        //    var parts = style.Manifest.CardShadowTranslation.Split(',');
        //    if (parts.Length == 3 &&
        //        float.TryParse(parts[0], System.Globalization.CultureInfo.InvariantCulture, out float x) &&
        //        float.TryParse(parts[1], System.Globalization.CultureInfo.InvariantCulture, out float y) &&
        //        float.TryParse(parts[2], System.Globalization.CultureInfo.InvariantCulture, out float z))
        //    {
        //        ShadowRect.Translation = new System.Numerics.Vector3(x, y, z);
        //    }
        //}

        //shadow.Receivers.Add(ShadowCastGrid);

        // 5. Re-synchronize Composition Active Border Visual
        SetupCompositionBrush();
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
            }
            finally
            {
                IsHitTestVisible = true;
            }
        }
    }

    private void Card_RightTapped(object sender, RightTappedRoutedEventArgs e)
    {
        MenuFlyout menu = BuildContextMenu();
        CursorFix.SetEnabled(menu, true);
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

    private void ShadowRect_Loaded(object sender, RoutedEventArgs e)
    {
        if (shadow != null && ShadowCastGrid != null)
        {
            // Registers the parent container as the surface receiving the shadow cast
            shadow.Receivers.Add(ShadowCastGrid);
        }
    }
}

public static class ColorExtensions
{
    public static SolidColorBrush ToSolidColorBrush(this string? hex, string fallbackHex = "#1E1E1E")
    {
        return new SolidColorBrush(ParseHexColor(hex) ?? ParseHexColor(fallbackHex) ?? Colors.Transparent);
    }

    public static Color ToColor(this string? hex, Color fallback)
    {
        return ParseHexColor(hex) ?? fallback;
    }

    private static Color? ParseHexColor(string? hex)
    {
        if (string.IsNullOrWhiteSpace(hex))
            return null;

        // Strip braces, spaces, and hash characters (e.g. "{#FF1E1E1E}" -> "FF1E1E1E")
        hex = hex.Replace("{", "")
                 .Replace("}", "")
                 .Replace("#", "")
                 .Trim();

        // ARGB (8 characters: e.g., "FF1E1E1E")
        if (hex.Length == 8 && uint.TryParse(hex, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out uint argb))
        {
            return Color.FromArgb(
                (byte)((argb >> 24) & 0xFF),
                (byte)((argb >> 16) & 0xFF),
                (byte)((argb >> 8) & 0xFF),
                (byte)(argb & 0xFF)
            );
        }

        // RGB (6 characters: e.g., "1E1E1E")
        if (hex.Length == 6 && uint.TryParse(hex, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out uint rgb))
        {
            return Color.FromArgb(
                255,
                (byte)((rgb >> 16) & 0xFF),
                (byte)((rgb >> 8) & 0xFF),
                (byte)(rgb & 0xFF)
            );
        }

        // RGB (3 characters: e.g., "FFF" -> "FFFFFF")
        if (hex.Length == 3 && uint.TryParse(hex, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out uint rgb3))
        {
            byte r = (byte)(((rgb3 >> 8) & 0xF) * 0x11);
            byte g = (byte)(((rgb3 >> 4) & 0xF) * 0x11);
            byte b = (byte)((rgb3 & 0xF) * 0x11);
            return Color.FromArgb(255, r, g, b);
        }

        return null;
    }
}