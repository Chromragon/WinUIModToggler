using System;
using System.IO;
using System.Numerics;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.UI;
using Microsoft.UI.Composition;
using Microsoft.UI.Text;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Hosting;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Media.Imaging;
using Windows.Foundation;
using Windows.UI;
using Windows.UI.Text;
using WinUIModToggler.AppRuntime.Models;
using WinUIModToggler.UI.Services;
using WinUIModToggler.UI.Views.Controls.Common;
using WinUIModToggler.ViewModels.Mods;

namespace WinUIModToggler.UI.Views.Controls.ModBrowsing;

public sealed partial class ModCard2 : UserControl
{
    private CardStyle2? _currentStyle;
    private CompositionLinearGradientBrush? _compGradientBrush;
    private ExpressionAnimation? _opacityAnimation;
    private ShapeVisual? _borderVisual;

    public ModCard2()
    {
        this.InitializeComponent();
        Loaded += ModCard2_Loaded;
        Unloaded += ModCard2_Unloaded;
    }

    private void ModCard2_Loaded(object sender, RoutedEventArgs e)
    {
        if (CardThemeShadow != null && ShadowCastGrid != null && !CardThemeShadow.Receivers.Contains(ShadowCastGrid))
        {
            CardThemeShadow.Receivers.Add(ShadowCastGrid);
        }

        if (_currentStyle != null)
        {
            RebuildVisualTree(_currentStyle);
        }
    }

    private void ModCard2_Unloaded(object sender, RoutedEventArgs e)
    {
        DisposeCompositionResources();
    }

    private void DisposeCompositionResources()
    {
        _compGradientBrush?.Dispose();
        _borderVisual?.Dispose();
        _opacityAnimation?.Dispose();
        _compGradientBrush = null;
        _borderVisual = null;
        _opacityAnimation = null;
    }

    public void ApplyStyle(CardStyle2 style)
    {
        _currentStyle = style;
        RebuildVisualTree(style);
    }

    public void RebuildVisualTree(CardStyle2 style)
    {
        _currentStyle = style;
        DisposeCompositionResources();

        ContentRootGrid.Children.Clear();
        OverlayRootGrid.Children.Clear();

        var root = style.Root;
        double cardWidth = root.Width ?? 250;
        double cardHeight = root.Height ?? 400;

        CardRoot.Width = cardWidth;
        CardRoot.Height = cardHeight;

        ShadowRect.Width = cardWidth;
        ShadowRect.Height = cardHeight;
        ShadowRect.Visibility = root.ShadowEnabled ? Visibility.Visible : Visibility.Collapsed;

        CardContainer.Width = cardWidth;
        CardContainer.Height = cardHeight;
        CardContainer.Padding = ToThickness(root.Padding);
        CardContainer.Background = ResolveBrush(root.Background);
        CardContainer.BorderBrush = ResolveBrush(root.BorderBrush);
        CardContainer.BorderThickness = new Thickness(root.BorderThickness);

        CornerRadius outerRadius = ToCornerRadius(root.CornerRadius);
        CornerRadius innerRadius = new(
            Math.Max(0, root.CornerRadius.TopLeft - root.BorderThickness),
            Math.Max(0, root.CornerRadius.TopRight - root.BorderThickness),
            Math.Max(0, root.CornerRadius.BottomRight - root.BorderThickness),
            Math.Max(0, root.CornerRadius.BottomLeft - root.BorderThickness));

        CardContainer.CornerRadius = outerRadius;
        InnerClippingBorder.CornerRadius = innerRadius;
        ShadowRect.CornerRadius = outerRadius;

        if (root.ShadowEnabled && !string.IsNullOrWhiteSpace(root.ShadowTranslation))
        {
            var parts = root.ShadowTranslation.Split(',');
            if (parts.Length == 3 &&
                float.TryParse(parts[0].Trim(), System.Globalization.CultureInfo.InvariantCulture, out float tx) &&
                float.TryParse(parts[1].Trim(), System.Globalization.CultureInfo.InvariantCulture, out float ty) &&
                float.TryParse(parts[2].Trim(), System.Globalization.CultureInfo.InvariantCulture, out float tz))
            {
                ShadowRect.Translation = new Vector3(tx, ty, tz);
            }
        }

        ContentRootGrid.HorizontalAlignment = ToHorizontalAlignment(root.ContentHorizontalAlignment);
        ContentRootGrid.VerticalAlignment = ToVerticalAlignment(root.ContentVerticalAlignment);

        OverlayRootGrid.Width = cardWidth;
        OverlayRootGrid.Height = cardHeight;

        foreach (var child in root.Children)
        {
            if (!ShouldRenderElement(child))
                continue;

            var builtElement = BuildElement(child, style);
            if (builtElement is null)
                continue;

            if (child.ElementType == CardElementType.ActiveBorder)
            {
                OverlayRootGrid.Children.Add(builtElement);
            }
            else
            {
                ContentRootGrid.Children.Add(builtElement);
            }
        }
    }

    private bool ShouldRenderElement(CardElementDefinition elementDef)
    {
        if (!elementDef.IsVisible)
            return false;

        bool hasPreviewImages = DataContext is ModCardViewModel vm && vm.PreviewImagePaths.Count > 0;

        return elementDef.VisibilityCondition switch
        {
            CardVisibilityCondition.NoCardPreview => !hasPreviewImages,
            _ => true
        };
    }

    private FrameworkElement? BuildElement(CardElementDefinition elementDef, CardStyle2 style)
    {
        if (!ShouldRenderElement(elementDef))
            return null;

        FrameworkElement? control = elementDef switch
        {
            CardSystemElement sys => BuildSystemElement(sys, style),
            CardStackElement stack => BuildStackElement(stack, style),
            CardLabelElement label => BuildLabelElement(label, style),
            CardImageElement image => BuildImageElement(image, style),
            CardIconElement icon => BuildIconElement(icon),
            _ => null
        };

        if (control is null)
            return null;

        ApplyCommonLayoutProperties(control, elementDef);
        return control;
    }

    private FrameworkElement? BuildSystemElement(CardSystemElement sys, CardStyle2 style)
    {
        switch (sys.ElementType)
        {
            case CardElementType.FlipView:
            {
                if (DataContext is ModCardViewModel vm && vm.PreviewImagePaths.Count > 0)
                {
                    var flipView = new CustomFlipView();
                    flipView.SetImages(vm.PreviewImagePaths);
                    return flipView;
                }

                return new Grid();
            }

            case CardElementType.PrevButton:
            case CardElementType.NextButton:
            {
                string defaultGlyph = sys.ElementType == CardElementType.PrevButton ? "\uEDD9" : "\uEDDA";
                var btn = new Button
                {
                    IsTabStop = false,
                    Content = new FontIcon
                    {
                        Glyph = string.IsNullOrWhiteSpace(sys.Glyph) ? defaultGlyph : sys.Glyph,
                        FontSize = sys.FontSize > 0 ? sys.FontSize : 8
                    }
                };

                if (Application.Current.Resources.TryGetValue("FlipViewNavButtonStyle", out object? styleObj) &&
                    styleObj is Style btnStyle)
                {
                    btn.Style = btnStyle;
                }

                return btn;
            }

            case CardElementType.ActiveBorder:
            {
                var activeBorder = new Border
                {
                    Width = style.Root.Width ?? 250,
                    Height = style.Root.Height ?? 400,
                    IsHitTestVisible = false
                };

                SetupActiveBorderComposition(
                    activeBorder,
                    (float)sys.StrokeThickness,
                    (float)style.Root.CornerRadius.TopLeft);

                return activeBorder;
            }

            default:
                return null;
        }
    }

    private FrameworkElement BuildStackElement(CardStackElement stackDef, CardStyle2 style)
    {
        FrameworkElement contentHost;
        if (stackDef.Orientation == CardStackOrientation.Frame)
        {
            var grid = new Grid
            {
                HorizontalAlignment = ToHorizontalAlignment(stackDef.ContentHorizontalAlignment),
                VerticalAlignment = ToVerticalAlignment(stackDef.ContentVerticalAlignment)
            };

            foreach (var child in stackDef.Children)
            {
                if (!ShouldRenderElement(child))
                    continue;

                var childControl = BuildElement(child, style);
                if (childControl != null)
                {
                    grid.Children.Add(childControl);
                }
            }

            contentHost = grid;
        }
        else
        {
            var stackPanel = new StackPanel
            {
                Orientation = stackDef.Orientation == CardStackOrientation.Horizontal
                    ? Orientation.Horizontal
                    : Orientation.Vertical,
                Spacing = stackDef.Spacing,
                HorizontalAlignment = ToHorizontalAlignment(stackDef.ContentHorizontalAlignment),
                VerticalAlignment = ToVerticalAlignment(stackDef.ContentVerticalAlignment)
            };

            foreach (var child in stackDef.Children)
            {
                if (!ShouldRenderElement(child))
                    continue;

                var childControl = BuildElement(child, style);
                if (childControl != null)
                {
                    stackPanel.Children.Add(childControl);
                }
            }

            contentHost = stackPanel;
        }

        var containerBorder = new Border
        {
            Padding = ToThickness(stackDef.Padding),
            Background = ResolveBrush(stackDef.Background),
            CornerRadius = ToCornerRadius(stackDef.CornerRadius),
            BorderThickness = new Thickness(stackDef.BorderThickness),
            BorderBrush = ResolveBrush(stackDef.BorderBrush),
            Child = contentHost
        };

        if (stackDef.ScaleToFit)
        {
            return new Viewbox
            {
                StretchDirection = StretchDirection.DownOnly,
                Stretch = Stretch.Uniform,
                Child = containerBorder
            };
        }

        return containerBorder;
    }

    private FrameworkElement BuildLabelElement(CardLabelElement labelDef, CardStyle2 style)
    {
        return new TextBlock
        {
            Text = ResolveLabelText(labelDef),
            FontSize = labelDef.FontSize > 0 ? labelDef.FontSize : 14,
            Foreground = ResolveBrush(labelDef.Foreground),
            FontWeight = labelDef.IsBold ? FontWeights.Bold : FontWeights.Normal,
            FontStyle = labelDef.IsItalic ? FontStyle.Italic : FontStyle.Normal,
            TextTrimming = labelDef.EnableCharacterEllipsis ? TextTrimming.CharacterEllipsis : TextTrimming.None,
            TextWrapping = TextWrapping.NoWrap,
            TextLineBounds = labelDef.TextLineBounds switch
            {
                CardTextLineBounds.Full => TextLineBounds.Full,
                CardTextLineBounds.TrimToCapHeight => TextLineBounds.TrimToCapHeight,
                CardTextLineBounds.TrimToBaseline => TextLineBounds.TrimToBaseline,
                CardTextLineBounds.Tight => TextLineBounds.Tight,
                _ => TextLineBounds.Tight
            },
            FontFamily = ResolveFontFamily(labelDef.FontFamily, style)
        };
    }

    private FrameworkElement BuildImageElement(CardImageElement imageDef, CardStyle2 style)
    {
        var img = new Image
        {
            Stretch = Enum.TryParse<Stretch>(imageDef.Stretch, true, out var stretch)
                ? stretch
                : Stretch.UniformToFill
        };

        if (!string.IsNullOrWhiteSpace(imageDef.AssetFileName) && !string.IsNullOrWhiteSpace(style.FolderPath))
        {
            string fullPath = Path.Combine(style.FolderPath, "Assets", imageDef.AssetFileName);
            if (File.Exists(fullPath))
            {
                img.Source = new BitmapImage(new Uri(fullPath));
            }
        }

        if (imageDef.CornerRadius.TopLeft > 0 ||
            imageDef.CornerRadius.TopRight > 0 ||
            imageDef.CornerRadius.BottomRight > 0 ||
            imageDef.CornerRadius.BottomLeft > 0)
        {
            return new Border
            {
                CornerRadius = ToCornerRadius(imageDef.CornerRadius),
                Child = img
            };
        }

        return img;
    }

    private FrameworkElement BuildIconElement(CardIconElement iconDef)
    {
        return new FontIcon
        {
            Glyph = string.IsNullOrWhiteSpace(iconDef.Glyph) ? "\uE734" : iconDef.Glyph,
            FontSize = iconDef.FontSize > 0 ? iconDef.FontSize : 16,
            Foreground = ResolveBrush(iconDef.Foreground)
        };
    }

    private void ApplyCommonLayoutProperties(FrameworkElement element, CardElementDefinition def)
    {
        if (def.Width.HasValue && !double.IsNaN(def.Width.Value))
        {
            element.Width = def.Width.Value;
        }

        if (def.Height.HasValue && !double.IsNaN(def.Height.Value))
        {
            element.Height = def.Height.Value;
        }

        element.Margin = ToThickness(def.Margin);
        element.HorizontalAlignment = ToHorizontalAlignment(def.HorizontalAlignment);
        element.VerticalAlignment = ToVerticalAlignment(def.VerticalAlignment);
        element.Opacity = Math.Clamp(def.Opacity, 0.0, 1.0);
    }

    private string ResolveLabelText(CardLabelElement labelDef)
    {
        var vm = DataContext as ModCardViewModel;

        return labelDef.BindingSource switch
        {
            CardLabelBindingSource.LiteralText => labelDef.LiteralText,
            CardLabelBindingSource.ModName => vm?.ModName ?? "Cyberpunk Neon Outfit",
            CardLabelBindingSource.ModNameTruncated => vm?.ModNameTruncated ?? "Cyberpunk Neon Outfit",
            CardLabelBindingSource.TargetDisplayName => vm?.TargetDisplayName ?? "Aether",
            CardLabelBindingSource.Author => vm?.Author ?? "Toria",
            CardLabelBindingSource.Namespace => vm?.Namespace ?? "Character",
            CardLabelBindingSource.Version => vm?.Version ?? "v1.0",
            _ => labelDef.LiteralText
        };
    }

    private static FontFamily ResolveFontFamily(string fontFamilyName, CardStyle2 style)
    {
        if (string.IsNullOrWhiteSpace(fontFamilyName))
            return new FontFamily("Segoe UI");

        if (style.Fonts.TryGetValue(fontFamilyName, out string? fontPath) &&
            !string.IsNullOrWhiteSpace(fontPath) &&
            File.Exists(fontPath))
        {
            try
            {
                var styleService = App.Services.GetRequiredService<CardStyleService>();
                return styleService.GetOrLoadFont(fontPath);
            }
            catch
            {
                // Fallback to system font
            }
        }

        return new FontFamily(fontFamilyName);
    }

    private static Brush ResolveBrush(CardBrushDefinition brushDef)
    {
        switch (brushDef.Type)
        {
            case CardBrushType.None:
                return new SolidColorBrush(Colors.Transparent);

            case CardBrushType.SolidColor:
            {
                var brush = brushDef.SolidColorHex.ToSolidColorBrush("#00000000");
                brush.Opacity = Math.Clamp(brushDef.Opacity, 0.0, 1.0);
                return brush;
            }

            case CardBrushType.LinearGradient:
            {
                var grad = new LinearGradientBrush
                {
                    StartPoint = new Point(brushDef.StartX, brushDef.StartY),
                    EndPoint = new Point(brushDef.EndX, brushDef.EndY),
                    Opacity = Math.Clamp(brushDef.Opacity, 0.0, 1.0)
                };

                foreach (var stop in brushDef.GradientStops)
                {
                    var solid = stop.ColorHex.ToSolidColorBrush("#FFFFFFFF");
                    grad.GradientStops.Add(new GradientStop
                    {
                        Color = solid.Color,
                        Offset = stop.Offset
                    });
                }

                return grad;
            }

            case CardBrushType.ThemeResource:
            {
                string? resourceKey = brushDef.ThemeKey switch
                {
                    CardThemeBrushKey.CardBackgroundDefault => "CardBackgroundFillColorDefaultBrush",
                    CardThemeBrushKey.CardBackgroundSecondary => "CardBackgroundFillColorSecondaryBrush",
                    CardThemeBrushKey.LayerFillDefault => "LayerFillColorDefaultBrush",
                    CardThemeBrushKey.CardStrokeDefault => "CardStrokeColorDefaultBrush",
                    CardThemeBrushKey.DividerStrokeDefault => "DividerStrokeColorDefaultBrush",
                    CardThemeBrushKey.TextPrimary => "TextFillColorPrimaryBrush",
                    CardThemeBrushKey.TextSecondary => "TextFillColorSecondaryBrush",
                    CardThemeBrushKey.TextDisabled => "TextFillColorDisabledBrush",
                    CardThemeBrushKey.AccentFillDefault => "AccentFillColorDefaultBrush",
                    CardThemeBrushKey.SolidBackgroundBase => "SolidBackgroundFillColorBaseBrush",
                    _ => null
                };

                if (resourceKey != null &&
                    Application.Current.Resources.TryGetValue(resourceKey, out object? res) &&
                    res is Brush themeBrush)
                {
                    return themeBrush;
                }

                return new SolidColorBrush(Colors.Transparent);
            }

            case CardBrushType.DiagonalStripes:
            {
                double spacing = Math.Clamp(brushDef.PatternStripeSpacing, 2.0, 100.0);
                Color bgColor = brushDef.PatternBackgroundColorHex.ToSolidColorBrush("#FF1B1B1B").Color;
                Color stripeColor = brushDef.PatternStripeColorHex.ToSolidColorBrush("#FF222222").Color;

                var stripeBrush = new LinearGradientBrush
                {
                    MappingMode = BrushMappingMode.Absolute,
                    SpreadMethod = GradientSpreadMethod.Repeat,
                    StartPoint = new Point(0, 0),
                    EndPoint = new Point(spacing, spacing),
                    Opacity = Math.Clamp(brushDef.Opacity, 0.0, 1.0)
                };

                stripeBrush.GradientStops.Add(new GradientStop { Color = bgColor, Offset = 0.0 });
                stripeBrush.GradientStops.Add(new GradientStop { Color = bgColor, Offset = 0.45 });
                stripeBrush.GradientStops.Add(new GradientStop { Color = stripeColor, Offset = 0.50 });
                stripeBrush.GradientStops.Add(new GradientStop { Color = stripeColor, Offset = 0.95 });
                stripeBrush.GradientStops.Add(new GradientStop { Color = bgColor, Offset = 1.0 });

                return stripeBrush;
            }

            default:
                return new SolidColorBrush(Colors.Transparent);
        }
    }

    private void SetupActiveBorderComposition(Border targetBorder, float strokeThickness, float cornerRadius)
    {
        if (strokeThickness <= 0)
            return;

        try
        {
            var syncService = App.Services.GetRequiredService<ModCardAnimationSyncService>();
            var compositor = syncService.Compositor;
            var borderElementVisual = ElementCompositionPreview.GetElementVisual(targetBorder);

            var gradient = compositor.CreateLinearGradientBrush();
            gradient.StartPoint = new Vector2(0, 0);
            gradient.EndPoint = new Vector2(1, 1);

            gradient.ColorStops.Add(compositor.CreateColorGradientStop(0.0f, Color.FromArgb(255, 0xB4, 0xC5, 0x00)));
            gradient.ColorStops.Add(compositor.CreateColorGradientStop(0.3f, Color.FromArgb(255, 0xFF, 0xFF, 0x7A)));
            gradient.ColorStops.Add(compositor.CreateColorGradientStop(0.6f, Color.FromArgb(255, 0x68, 0x73, 0x00)));
            gradient.ColorStops.Add(compositor.CreateColorGradientStop(1.0f, Color.FromArgb(255, 0xB4, 0xC5, 0x00)));

            _compGradientBrush = gradient;

            var geometry = compositor.CreateRoundedRectangleGeometry();
            geometry.CornerRadius = new Vector2(cornerRadius, cornerRadius);
            geometry.Offset = new Vector2(strokeThickness / 2f, strokeThickness / 2f);

            var geometrySizeAnimation = compositor.CreateExpressionAnimation(
                "Vector2(Max(0, visual.Size.X - stroke), Max(0, visual.Size.Y - stroke))");
            geometrySizeAnimation.SetReferenceParameter("visual", borderElementVisual);
            geometrySizeAnimation.SetScalarParameter("stroke", strokeThickness);
            geometry.StartAnimation("Size", geometrySizeAnimation);

            var shape = compositor.CreateSpriteShape(geometry);
            shape.StrokeBrush = gradient;
            shape.StrokeThickness = strokeThickness;

            var shapeVisual = compositor.CreateShapeVisual();
            shapeVisual.Shapes.Add(shape);

            var visualSizeAnimation = compositor.CreateExpressionAnimation("visual.Size");
            visualSizeAnimation.SetReferenceParameter("visual", borderElementVisual);
            shapeVisual.StartAnimation("Size", visualSizeAnimation);

            _opacityAnimation = compositor.CreateExpressionAnimation("0.6 + (shared.Progress * 0.4)");
            _opacityAnimation.SetReferenceParameter("shared", syncService.SharedPropertySet);
            shapeVisual.StartAnimation("Opacity", _opacityAnimation);

            _borderVisual = shapeVisual;
            ElementCompositionPreview.SetElementChildVisual(targetBorder, shapeVisual);
        }
        catch
        {
            // Ignore composition initialization issues when detached
        }
    }

    private static Thickness ToThickness(CardSpacingThickness t) => new(t.Left, t.Top, t.Right, t.Bottom);
    private static CornerRadius ToCornerRadius(CardCornerRadius r) => new(r.TopLeft, r.TopRight, r.BottomRight, r.BottomLeft);

    private static HorizontalAlignment ToHorizontalAlignment(CardHorizontalAlignment a) => a switch
    {
        CardHorizontalAlignment.Left => HorizontalAlignment.Left,
        CardHorizontalAlignment.Center => HorizontalAlignment.Center,
        CardHorizontalAlignment.Right => HorizontalAlignment.Right,
        _ => HorizontalAlignment.Stretch
    };

    private static VerticalAlignment ToVerticalAlignment(CardVerticalAlignment a) => a switch
    {
        CardVerticalAlignment.Top => VerticalAlignment.Top,
        CardVerticalAlignment.Center => VerticalAlignment.Center,
        CardVerticalAlignment.Bottom => VerticalAlignment.Bottom,
        _ => VerticalAlignment.Stretch
    };
}
