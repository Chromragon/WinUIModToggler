using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.IO;
using System.Numerics;
using System.Runtime.InteropServices;
using System.Runtime.InteropServices.WindowsRuntime;
using System.Threading.Tasks;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.UI;
using Microsoft.UI.Composition;
using Microsoft.UI.Text;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Hosting;
using Microsoft.UI.Xaml.Input;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Media.Imaging;
using Windows.Foundation;
using Windows.UI;
using Windows.UI.Text;
using WinUIModToggler.AppRuntime.Models;
using WinUIModToggler.AppRuntime.Services;
using WinUIModToggler.UI.Behaviors;
using WinUIModToggler.UI.Services;
using WinUIModToggler.UI.Views.Controls.Common;
using WinUIModToggler.Utilities;
using WinUIModToggler.ViewModels.Mods;

namespace WinUIModToggler.UI.Views.Controls.ModBrowsing;

public sealed partial class ModCard2 : UserControl
{
    private static readonly ConcurrentDictionary<string, WriteableBitmap> _patternBitmapCache = new();
    private static readonly ConcurrentDictionary<string, ImageSource> _imageSourceCache = new(StringComparer.OrdinalIgnoreCase);
    private CardStyle2? _currentStyle;
    private CompositionColorBrush? _compColorBrush;
    private ExpressionAnimation? _colorAnimation;
    private ShapeVisual? _borderVisual;
    private readonly List<(FrameworkElement Element, CardElementDefinition Def)> _conditionalElements = [];
    private readonly List<(TextBlock TextBlock, CardLabelElement Def)> _boundLabels = [];
    public bool IsPreviewMode { get; set; }
    private bool IsPreview => IsPreviewMode || (ViewModel?.IsPreviewSample ?? false);

    private CustomFlipView? _flipView;
    private CardSystemElement? _flipViewDef;
    private Button? _prevButton;
    private CardSystemElement? _prevButtonDef;
    private Button? _nextButton;
    private CardSystemElement? _nextButtonDef;
    private Border? _activeBorderElement;
    private CardSystemElement? _activeBorderDef;
    private float _activeBorderStrokeThickness = 2.0f;
    private ModCardViewModel? _subscribedVm;
    private bool _isVisualTreeBuilt;
    private bool _isPerformingPreviewOperation;
    private ModCardViewModel? ViewModel => DataContext as ModCardViewModel ?? _subscribedVm;

    public ModCard2()
    {
        this.InitializeComponent();
        Loaded += ModCard2_Loaded;
        Unloaded += ModCard2_Unloaded;
        DataContextChanged += ModCard2_DataContextChanged;
    }

    private void EnsureStyleLoaded(ModCardViewModel? vm)
    {
        if (vm?.CardStyle2 != null)
        {
            _currentStyle = vm.CardStyle2;
            return;
        }

        if (_currentStyle != null)
            return;

        try
        {
            var runtime = App.Services.GetService<AppRuntimeContext>();
            _currentStyle = runtime?.GetCurrentCardStyle2() ?? runtime?.LoadDefaultCardStyle2();
        }
        catch
        {
            // ignored
        }
    }

    private void ModCard2_Loaded(object sender, RoutedEventArgs e)
    {
        if (_subscribedVm == null && DataContext is ModCardViewModel vm)
        {
            _subscribedVm = vm;
            _subscribedVm.PropertyChanged += OnViewModelPropertyChanged;
        }

        EnsureStyleLoaded(_subscribedVm);

        var targetStyle = _subscribedVm?.CardStyle2 ?? _currentStyle;
        if (targetStyle != null)
        {
            bool styleChanged = _currentStyle != null &&
                               !string.Equals(_currentStyle.Id, targetStyle.Id, StringComparison.OrdinalIgnoreCase);

            if (!_isVisualTreeBuilt)
            {
                ApplyStyle(targetStyle);
            }
            else
            {
                _currentStyle = targetStyle;

                if (_borderVisual == null && _activeBorderElement != null)
                {
                    bool isEnveloping = _activeBorderDef?.IsEnveloping == true;
                    float gap = isEnveloping ? Math.Max(0f, (float)(_activeBorderDef?.OuterOffset ?? 0.0)) : 0f;
                    float stroke = Math.Max(1f, (float)(_activeBorderDef?.StrokeThickness ?? 3.0));
                    float rootRadius = (float)_currentStyle.Root.CornerRadius.TopLeft;
                    float borderRadius = isEnveloping
                        ? (rootRadius > 0f ? Math.Max(0f, rootRadius + gap + (stroke / 2f)) : 0f)
                        : Math.Max(0f, rootRadius);

                    SetupActiveBorderComposition(
                        _activeBorderElement,
                        _activeBorderStrokeThickness,
                        borderRadius);
                }

                UpdateBindingValues(_subscribedVm);
            }
        }
    }

    private void ModCard2_Unloaded(object sender, RoutedEventArgs e)
    {
        if (_subscribedVm != null)
        {
            _subscribedVm.PropertyChanged -= OnViewModelPropertyChanged;
            _subscribedVm = null;
        }

        DisposeCompositionResources();
    }

    private void ModCard2_DataContextChanged(FrameworkElement sender, DataContextChangedEventArgs args)
    {
        if (_subscribedVm != null)
        {
            _subscribedVm.PropertyChanged -= OnViewModelPropertyChanged;
            _subscribedVm = null;
        }

        var vm = DataContext as ModCardViewModel;
        if (vm == null)
            return;

        _subscribedVm = vm;
        _subscribedVm.PropertyChanged += OnViewModelPropertyChanged;

        EnsureStyleLoaded(vm);

        var targetStyle = vm.CardStyle2 ?? _currentStyle;
        if (targetStyle != null)
        {
            bool styleChanged = _currentStyle != null &&
                               !string.Equals(_currentStyle.Id, targetStyle.Id, StringComparison.OrdinalIgnoreCase);

            if (!_isVisualTreeBuilt || styleChanged)
            {
                ApplyStyle(targetStyle);
            }
            else
            {
                _currentStyle = targetStyle;
                UpdateBindingValues(vm);
            }
        }
    }

    private void OnViewModelPropertyChanged(object? sender, System.ComponentModel.PropertyChangedEventArgs e)
    {
        if (_currentStyle == null || !_isVisualTreeBuilt)
            return;

        if (e.PropertyName == nameof(ModCardViewModel.PreviewImagePaths) && _isPerformingPreviewOperation)
            return;

        if (e.PropertyName == nameof(ModCardViewModel.IsEnabled) ||
            e.PropertyName == nameof(ModCardViewModel.IsDisabled) ||
            e.PropertyName == nameof(ModCardViewModel.PreviewImagePaths) ||
            e.PropertyName == nameof(ModCardViewModel.IsInBrowsePage))
        {
            UpdateBindingValues(_subscribedVm);
        }
    }

    private void DisposeCompositionResources()
    {
        if (_activeBorderElement != null)
        {
            try
            {
                ElementCompositionPreview.SetElementChildVisual(_activeBorderElement, null);
            }
            catch
            {
                // Ignore detachment errors when element is already unloaded
            }
        }

        shadow?.Receivers.Clear();

        _compColorBrush?.Dispose();
        _borderVisual?.Dispose();
        _colorAnimation?.Dispose();
        _compColorBrush = null;
        _borderVisual = null;
        _colorAnimation = null;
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
        _conditionalElements.Clear();
        _boundLabels.Clear();
        _flipView = null;
        _flipViewDef = null;
        _prevButton = null;
        _prevButtonDef = null;
        _nextButton = null;
        _nextButtonDef = null;
        _activeBorderElement = null;
        _activeBorderDef = null;
        ContentRootGrid.Children.Clear();
        OverlayRootGrid.Children.Clear();

        var root = style.Root;
        double cardWidth = root.Width ?? 250;
        double cardHeight = root.Height ?? 400;

        CornerRadius outerRadius = ToCornerRadius(root.CornerRadius);
        CornerRadius innerRadius = new(
            Math.Max(0, root.CornerRadius.TopLeft - root.BorderThickness),
            Math.Max(0, root.CornerRadius.TopRight - root.BorderThickness),
            Math.Max(0, root.CornerRadius.BottomRight - root.BorderThickness),
            Math.Max(0, root.CornerRadius.BottomLeft - root.BorderThickness));

        CardSystemElement? activeBorderDef = null;
        for (int i = 0; i < root.Children.Count; i++)
        {
            if (root.Children[i] is CardSystemElement sys && sys.ElementType == CardElementType.ActiveBorder)
            {
                activeBorderDef = sys;
                break;
            }
        }
        bool isEnveloping = activeBorderDef?.IsEnveloping == true;
        float gap = isEnveloping ? Math.Max(0f, (float)(activeBorderDef?.OuterOffset ?? 0.0)) : 0f;
        float stroke = Math.Max(1f, (float)(activeBorderDef?.StrokeThickness ?? 3.0));
        float totalOuterOffset = isEnveloping ? (gap + stroke) : 0f;

        CardRoot.Width = cardWidth + (totalOuterOffset * 2);
        CardRoot.Height = cardHeight + (totalOuterOffset * 2);

        CardContainer.Width = cardWidth;
        CardContainer.Height = cardHeight;
        CardContainer.HorizontalAlignment = HorizontalAlignment.Center;
        CardContainer.VerticalAlignment = VerticalAlignment.Center;
        CardContainer.Padding = ToThickness(root.Padding);
        CardContainer.Background = ResolveBrush(root.Background);
        CardContainer.BorderBrush = ResolveBrush(root.BorderBrush);
        CardContainer.BorderThickness = new Thickness(root.BorderThickness);
        CardContainer.Opacity = Math.Clamp(root.Opacity, 0.0, 1.0);
        CardContainer.CornerRadius = outerRadius;
        InnerClippingBorder.CornerRadius = innerRadius;
        ApplyRoundedClip(CardContainer, (float)outerRadius.TopLeft, cardWidth, cardHeight);
        ApplyRoundedClip(InnerClippingBorder, (float)innerRadius.TopLeft, cardWidth - (root.BorderThickness * 2), cardHeight - (root.BorderThickness * 2));

        ContentRootGrid.HorizontalAlignment = ToHorizontalAlignment(root.ContentHorizontalAlignment);
        ContentRootGrid.VerticalAlignment = ToVerticalAlignment(root.ContentVerticalAlignment);

        OverlayRootGrid.Width = cardWidth + (totalOuterOffset * 2);
        OverlayRootGrid.Height = cardHeight + (totalOuterOffset * 2);
        OverlayRootGrid.HorizontalAlignment = HorizontalAlignment.Center;
        OverlayRootGrid.VerticalAlignment = VerticalAlignment.Center;
        OverlayRootGrid.CornerRadius = new CornerRadius(Math.Max(0, outerRadius.TopLeft + totalOuterOffset));

        foreach (var child in root.Children)
        {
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
        _isVisualTreeBuilt = true;

        CardContainer.Visibility = Visibility.Visible;

        // Shadow configuration
        if (root.ShadowEnabled)
        {
            ShadowRect.Visibility = Visibility.Visible;
            ShadowCastGrid.Visibility = Visibility.Visible;

            ShadowRect.Width = cardWidth;
            ShadowRect.Height = cardHeight;
            ShadowRect.HorizontalAlignment = HorizontalAlignment.Center;
            ShadowRect.VerticalAlignment = VerticalAlignment.Center;
            ShadowRect.CornerRadius = outerRadius;

            ShadowCastGrid.Width = cardWidth;
            ShadowCastGrid.Height = cardHeight;
            ShadowCastGrid.HorizontalAlignment = HorizontalAlignment.Center;
            ShadowCastGrid.VerticalAlignment = VerticalAlignment.Center;

            Vector3 translation = new(0, 0, 32);
            if (!string.IsNullOrWhiteSpace(root.ShadowTranslation))
            {
                var parts = root.ShadowTranslation.Split(',');
                if (parts.Length == 3 &&
                    float.TryParse(parts[0].Trim(), System.Globalization.CultureInfo.InvariantCulture, out float tx) &&
                    float.TryParse(parts[1].Trim(), System.Globalization.CultureInfo.InvariantCulture, out float ty) &&
                    float.TryParse(parts[2].Trim(), System.Globalization.CultureInfo.InvariantCulture, out float tz))
                {
                    translation = new Vector3(tx, ty, tz);
                }
            }
            ShadowRect.Translation = translation;

            if (shadow != null && ShadowCastGrid != null && !shadow.Receivers.Contains(ShadowCastGrid))
            {
                shadow.Receivers.Add(ShadowCastGrid);
            }
        }
        else
        {
            ShadowRect.Visibility = Visibility.Collapsed;
            ShadowCastGrid.Visibility = Visibility.Collapsed;
            shadow?.Receivers.Clear();
        }

        UpdateBindingValues(ViewModel);
    }

    private static bool ShouldRenderElement(CardElementDefinition elementDef, ModCardViewModel? vm)
    {
        if (!elementDef.IsVisible)
            return false;

        bool hasPreviewImages = vm != null && vm.HasPreviews;
        bool hasTarget = vm != null ? vm.HasTarget : true;
        bool hasAuthor = vm != null ? vm.HasAuthor : true;
        bool hasVersion = vm != null ? vm.HasVersion : true;
        bool isEnabled = vm?.IsEnabled ?? true;
        bool isInBrowsePage = vm?.IsInBrowsePage ?? false;

        return elementDef.VisibilityCondition switch
        {
            CardVisibilityCondition.NoCardPreview => !hasPreviewImages,
            CardVisibilityCondition.HasCardPreview => hasPreviewImages,
            CardVisibilityCondition.HasTarget => hasTarget,
            CardVisibilityCondition.NoTarget => !hasTarget,
            CardVisibilityCondition.HasAuthor => hasAuthor,
            CardVisibilityCondition.NoAuthor => !hasAuthor,
            CardVisibilityCondition.HasVersion => hasVersion,
            CardVisibilityCondition.NoVersion => !hasVersion,
            CardVisibilityCondition.IsEnabled => isEnabled,
            CardVisibilityCondition.IsDisabled => !isEnabled,
            CardVisibilityCondition.InBrowsePage => isInBrowsePage,
            CardVisibilityCondition.NotInBrowsePage => !isInBrowsePage,
            _ => true
        };
    }

    private FrameworkElement? BuildElement(CardElementDefinition elementDef, CardStyle2 style)
    {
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

        if (elementDef.ElementType != CardElementType.ActiveBorder)
        {
            ApplyCommonLayoutProperties(control, elementDef);
        }

        if (elementDef.VisibilityCondition != CardVisibilityCondition.AlwaysShow || !elementDef.IsVisible)
        {
            _conditionalElements.Add((control, elementDef));
        }

        return control;
    }

    private FrameworkElement? BuildSystemElement(CardSystemElement sys, CardStyle2 style)
    {
        switch (sys.ElementType)
        {
            case CardElementType.FlipView:
            {
                var flipView = new CustomFlipView();
                flipView.SelectedIndexChanged += (s, e) => UpdatePreviewNavigationButtons();
                _flipView = flipView;
                _flipViewDef = sys;
                return flipView;
            }

            case CardElementType.PrevButton:
            {
                string defaultGlyph = "\uEDD9";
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
                btn.Click += (s, e) => _flipView?.Previous();
                _prevButton = btn;
                _prevButtonDef = sys;
                return btn;
            }

            case CardElementType.NextButton:
            {
                string defaultGlyph = "\uEDDA";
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
                btn.Click += (s, e) => _flipView?.Next();
                _nextButton = btn;
                _nextButtonDef = sys;
                return btn;
            }

            case CardElementType.ActiveBorder:
            {
                bool isBorderEnveloping = sys.IsEnveloping;
                float borderGap = isBorderEnveloping ? Math.Max(0f, (float)sys.OuterOffset) : 0f;
                float borderStroke = Math.Max(1f, (float)sys.StrokeThickness);
                float borderOuterOffset = isBorderEnveloping ? (borderGap + borderStroke) : 0f;

                double cardW = style.Root.Width ?? 250;
                double cardH = style.Root.Height ?? 400;
                float rootRadius = (float)style.Root.CornerRadius.TopLeft;
                float borderRadius = isBorderEnveloping
                    ? (rootRadius > 0f ? Math.Max(0f, rootRadius + borderGap + (borderStroke / 2f)) : 0f)
                    : Math.Max(0f, rootRadius);

                var activeBorder = new Border
                {
                    Width = cardW + (borderOuterOffset * 2),
                    Height = cardH + (borderOuterOffset * 2),
                    HorizontalAlignment = HorizontalAlignment.Center,
                    VerticalAlignment = VerticalAlignment.Center,
                    CornerRadius = new CornerRadius(borderRadius),
                    IsHitTestVisible = false
                };
                _activeBorderStrokeThickness = borderStroke;
                _activeBorderDef = sys;
                SetupActiveBorderComposition(
                    activeBorder,
                    _activeBorderStrokeThickness,
                    borderRadius);
                _activeBorderElement = activeBorder;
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
        var tb = new TextBlock
        {
            Text = ResolveLabelText(labelDef, ViewModel),
            FontSize = labelDef.FontSize > 0 ? labelDef.FontSize : 14,
            Foreground = ResolveLabelForegroundBrush(labelDef.Foreground),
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

        if (labelDef.BindingSource != CardLabelBindingSource.LiteralText)
        {
            _boundLabels.Add((tb, labelDef));
        }

        return tb;
    }

    private static Brush ResolveLabelForegroundBrush(CardBrushDefinition brushDef)
    {
        var brush = ResolveBrush(brushDef);
        if (brush is SolidColorBrush scb)
        {
            var grad = new LinearGradientBrush
            {
                StartPoint = new Point(0, 0),
                EndPoint = new Point(0, 1),
                Opacity = scb.Opacity
            };
            grad.GradientStops.Add(new GradientStop { Color = scb.Color, Offset = 0.0 });
            grad.GradientStops.Add(new GradientStop { Color = scb.Color, Offset = 1.0 });
            return grad;
        }

        return brush;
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
                img.Source = GetOrCreateImageSource(fullPath);
            }
        }

        if (imageDef.CornerRadius.TopLeft > 0 ||
            imageDef.CornerRadius.TopRight > 0 ||
            imageDef.CornerRadius.BottomRight > 0 ||
            imageDef.CornerRadius.BottomLeft > 0)
        {
            var imgBorder = new Border
            {
                CornerRadius = ToCornerRadius(imageDef.CornerRadius),
                Child = img
            };
            ApplyRoundedClip(imgBorder, (float)imageDef.CornerRadius.TopLeft, imageDef.Width, imageDef.Height);
            return imgBorder;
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

    private static string ResolveLabelText(CardLabelElement labelDef, ModCardViewModel? vm = null)
    {
        string fallback(string placeholder) =>
            !string.IsNullOrWhiteSpace(labelDef.LiteralText) ? labelDef.LiteralText : placeholder;

        return labelDef.BindingSource switch
        {
            CardLabelBindingSource.LiteralText => !string.IsNullOrEmpty(labelDef.LiteralText) ? labelDef.LiteralText : "Label",
            CardLabelBindingSource.ModName => !string.IsNullOrWhiteSpace(vm?.ModName) ? vm.ModName : fallback("Mod Name"),
            CardLabelBindingSource.ModNameTruncated => !string.IsNullOrWhiteSpace(vm?.ModNameTruncated) ? vm.ModNameTruncated : fallback("Mod Name"),
            CardLabelBindingSource.TargetDisplayName => !string.IsNullOrWhiteSpace(vm?.TargetDisplayName) ? vm.TargetDisplayName : fallback("Target"),
            CardLabelBindingSource.Author => !string.IsNullOrWhiteSpace(vm?.Author) ? vm.Author : fallback("Author"),
            CardLabelBindingSource.Namespace => !string.IsNullOrWhiteSpace(vm?.Namespace) ? vm.Namespace : fallback("Namespace"),
            CardLabelBindingSource.Version => !string.IsNullOrWhiteSpace(vm?.Version) ? vm.Version : fallback("v1.0.0"),
            _ => !string.IsNullOrEmpty(labelDef.LiteralText) ? labelDef.LiteralText : "Label"
        };
    }

    private void UpdateBindingValues(ModCardViewModel? vm)
    {
        UpdateConditionalElementsAndLabels(vm);

        bool hasPreviewImages = vm?.HasPreviews ?? false;

        if (_flipView != null)
        {
            _flipView.SetImages(vm?.PreviewImagePaths ?? []);
            bool isFlipViewVisible = (_flipViewDef?.IsVisible ?? true) && hasPreviewImages;
            var targetFlipVisibility = isFlipViewVisible ? Visibility.Visible : Visibility.Collapsed;
            if (_flipView.Visibility != targetFlipVisibility)
            {
                _flipView.Visibility = targetFlipVisibility;
            }
        }

        UpdatePreviewNavigationButtons();

        if (_activeBorderElement != null)
        {
            bool isBorderVisible = _activeBorderDef?.IsVisible ?? true;
            bool isEnabled = vm?.IsEnabled ?? true;
            var targetActiveBorderVisibility = (isBorderVisible && isEnabled) ? Visibility.Visible : Visibility.Collapsed;
            if (_activeBorderElement.Visibility != targetActiveBorderVisibility)
            {
                _activeBorderElement.Visibility = targetActiveBorderVisibility;
            }
        }
    }

    private void UpdateConditionalElementsAndLabels(ModCardViewModel? vm)
    {
        bool hasPreviewImages = vm?.HasPreviews ?? false;
        bool hasTarget = vm?.HasTarget ?? true;
        bool hasAuthor = vm?.HasAuthor ?? true;
        bool hasVersion = vm?.HasVersion ?? true;
        bool isEnabled = vm?.IsEnabled ?? true;
        bool isInBrowsePage = vm?.IsInBrowsePage ?? false;

        for (int i = 0; i < _conditionalElements.Count; i++)
        {
            var (element, def) = _conditionalElements[i];
            if (!def.IsVisible)
            {
                if (element.Visibility != Visibility.Collapsed)
                    element.Visibility = Visibility.Collapsed;
                continue;
            }

            bool shouldShow = def.VisibilityCondition switch
            {
                CardVisibilityCondition.NoCardPreview => !hasPreviewImages,
                CardVisibilityCondition.HasCardPreview => hasPreviewImages,
                CardVisibilityCondition.HasTarget => hasTarget,
                CardVisibilityCondition.NoTarget => !hasTarget,
                CardVisibilityCondition.HasAuthor => hasAuthor,
                CardVisibilityCondition.NoAuthor => !hasAuthor,
                CardVisibilityCondition.HasVersion => hasVersion,
                CardVisibilityCondition.NoVersion => !hasVersion,
                CardVisibilityCondition.IsEnabled => isEnabled,
                CardVisibilityCondition.IsDisabled => !isEnabled,
                CardVisibilityCondition.InBrowsePage => isInBrowsePage,
                CardVisibilityCondition.NotInBrowsePage => !isInBrowsePage,
                _ => true
            };

            var targetVisibility = shouldShow ? Visibility.Visible : Visibility.Collapsed;
            if (element.Visibility != targetVisibility)
            {
                element.Visibility = targetVisibility;
            }
        }

        for (int i = 0; i < _boundLabels.Count; i++)
        {
            var (tb, def) = _boundLabels[i];
            string text = ResolveLabelText(def, vm);
            if (tb.Text != text)
            {
                tb.Text = text;
            }
        }
    }

    private void UpdatePreviewNavigationButtons()
    {
        if (IsPreview)
        {
            if (_prevButton != null)
            {
                bool isVisible = _prevButtonDef?.IsVisible ?? true;
                var targetPrev = isVisible ? Visibility.Visible : Visibility.Collapsed;
                if (_prevButton.Visibility != targetPrev)
                    _prevButton.Visibility = targetPrev;
            }

            if (_nextButton != null)
            {
                bool isVisible = _nextButtonDef?.IsVisible ?? true;
                var targetNext = isVisible ? Visibility.Visible : Visibility.Collapsed;
                if (_nextButton.Visibility != targetNext)
                    _nextButton.Visibility = targetNext;
            }
            return;
        }

        if (_flipView == null)
            return;

        bool hasPrevious = _flipView.SelectedIndex > 0;
        bool hasNext = _flipView.SelectedIndex >= 0 &&
                       _flipView.SelectedIndex < _flipView.Count - 1;

        if (_prevButton != null)
        {
            bool isVisible = (_prevButtonDef?.IsVisible ?? true) && hasPrevious;
            var targetPrev = isVisible ? Visibility.Visible : Visibility.Collapsed;
            if (_prevButton.Visibility != targetPrev)
                _prevButton.Visibility = targetPrev;
        }

        if (_nextButton != null)
        {
            bool isVisible = (_nextButtonDef?.IsVisible ?? true) && hasNext;
            var targetNext = isVisible ? Visibility.Visible : Visibility.Collapsed;
            if (_nextButton.Visibility != targetNext)
                _nextButton.Visibility = targetNext;
        }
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
                    var solid = stop.ColorHex.ToSolidColorBrush("#FFFFFF");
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
                Color bgColor = brushDef.PatternBackgroundColorHex.ToSolidColorBrush("#1B1B1B").Color;
                Color stripeColor = brushDef.PatternStripeColorHex.ToSolidColorBrush("#222222").Color;
                var stripeBitmap = GetOrCreateStripeBitmap(spacing, bgColor, stripeColor);
                return new ImageBrush
                {
                    ImageSource = stripeBitmap,
                    Stretch = Stretch.None,
                    AlignmentX = AlignmentX.Left,
                    AlignmentY = AlignmentY.Top,
                    Opacity = Math.Clamp(brushDef.Opacity, 0.0, 1.0)
                };
            }
            default:
                return new SolidColorBrush(Colors.Transparent);
        }
    }

    private static ImageSource GetOrCreateImageSource(string fullPath)
    {
        return _imageSourceCache.GetOrAdd(fullPath, path =>
        {
            var uri = new Uri(path);
            if (path.EndsWith(".svg", StringComparison.OrdinalIgnoreCase))
            {
                return new SvgImageSource(uri);
            }
            return new BitmapImage(uri);
        });
    }

    public static void InvalidateImageCache(string? fullPath = null)
    {
        if (string.IsNullOrWhiteSpace(fullPath))
        {
            _imageSourceCache.Clear();
        }
        else
        {
            _imageSourceCache.TryRemove(fullPath, out _);
        }
    }

    private static WriteableBitmap GetOrCreateStripeBitmap(
        double spacing,
        Color bgColor,
        Color stripeColor,
        int width = 1024,
        int height = 1024)
    {
        int period = (int)Math.Round(spacing * 2.0);
        if (period < 4) period = 4;

        string cacheKey = $"{period}_{bgColor.A:X2}{bgColor.R:X2}{bgColor.G:X2}{bgColor.B:X2}_{stripeColor.A:X2}{stripeColor.R:X2}{stripeColor.G:X2}{stripeColor.B:X2}_{width}_{height}";

        if (_patternBitmapCache.TryGetValue(cacheKey, out var existing))
        {
            return existing;
        }

        uint[] lut = new uint[period];
        double periodD = period;
        for (int i = 0; i < period; i++)
        {
            double u = i / periodD;
            byte r, g, b, a;
            if (u <= 0.45)
            {
                r = bgColor.R;
                g = bgColor.G;
                b = bgColor.B;
                a = bgColor.A;
            }
            else if (u < 0.50)
            {
                double t = (u - 0.45) / 0.05;
                r = (byte)Math.Clamp(Math.Round(bgColor.R + (stripeColor.R - bgColor.R) * t), 0, 255);
                g = (byte)Math.Clamp(Math.Round(bgColor.G + (stripeColor.G - bgColor.G) * t), 0, 255);
                b = (byte)Math.Clamp(Math.Round(bgColor.B + (stripeColor.B - bgColor.B) * t), 0, 255);
                a = (byte)Math.Clamp(Math.Round(bgColor.A + (stripeColor.A - bgColor.A) * t), 0, 255);
            }
            else if (u <= 0.95)
            {
                r = stripeColor.R;
                g = stripeColor.G;
                b = stripeColor.B;
                a = stripeColor.A;
            }
            else
            {
                double t = (u - 0.95) / 0.05;
                r = (byte)Math.Clamp(Math.Round(stripeColor.R + (bgColor.R - stripeColor.R) * t), 0, 255);
                g = (byte)Math.Clamp(Math.Round(stripeColor.G + (bgColor.G - stripeColor.G) * t), 0, 255);
                b = (byte)Math.Clamp(Math.Round(stripeColor.B + (bgColor.B - stripeColor.B) * t), 0, 255);
                a = (byte)Math.Clamp(Math.Round(stripeColor.A + (bgColor.A - stripeColor.A) * t), 0, 255);
            }

            lut[i] = (uint)((a << 24) | (r << 16) | (g << 8) | b);
        }

        byte[] pixelBytes = new byte[width * height * 4];
        Span<uint> pixelSpan = MemoryMarshal.Cast<byte, uint>(pixelBytes.AsSpan());
        int dstIdx = 0;
        for (int y = 0; y < height; y++)
        {
            int idx = y % period;
            for (int x = 0; x < width; x++)
            {
                pixelSpan[dstIdx++] = lut[idx];
                if (++idx == period) idx = 0;
            }
        }

        var wb = new WriteableBitmap(width, height);
        using (var stream = wb.PixelBuffer.AsStream())
        {
            stream.Write(pixelBytes, 0, pixelBytes.Length);
        }
        wb.Invalidate();

        _patternBitmapCache[cacheKey] = wb;
        return wb;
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

            Color dimColor = Color.FromArgb(255, 0x56, 0x61, 0x12);
            Color brightColor = Color.FromArgb(255, 0xF7, 0xD9, 0x05);

            var colorBrush = compositor.CreateColorBrush();
            colorBrush.Color = dimColor;
            _compColorBrush = colorBrush;

            var colorAnimation = compositor.CreateExpressionAnimation("ColorLerp(brightColor, dimColor, shared.Progress)");
            colorAnimation.SetReferenceParameter("shared", syncService.SharedPropertySet);
            colorAnimation.SetColorParameter("brightColor", brightColor);
            colorAnimation.SetColorParameter("dimColor", dimColor);
            colorBrush.StartAnimation("Color", colorAnimation);
            _colorAnimation = colorAnimation;

            var geometry = compositor.CreateRoundedRectangleGeometry();
            geometry.CornerRadius = new Vector2(cornerRadius, cornerRadius);
            geometry.Offset = new Vector2(strokeThickness / 2f, strokeThickness / 2f);
            var geometrySizeAnimation = compositor.CreateExpressionAnimation(
                "Vector2(Max(0, visual.Size.X - stroke), Max(0, visual.Size.Y - stroke))");
            geometrySizeAnimation.SetReferenceParameter("visual", borderElementVisual);
            geometrySizeAnimation.SetScalarParameter("stroke", strokeThickness);
            geometry.StartAnimation("Size", geometrySizeAnimation);

            var shape = compositor.CreateSpriteShape(geometry);
            shape.StrokeBrush = colorBrush;
            shape.StrokeThickness = strokeThickness;

            var shapeVisual = compositor.CreateShapeVisual();
            shapeVisual.Opacity = 1.0f;
            shapeVisual.Shapes.Add(shape);
            var visualSizeAnimation = compositor.CreateExpressionAnimation("visual.Size");
            visualSizeAnimation.SetReferenceParameter("visual", borderElementVisual);
            shapeVisual.StartAnimation("Size", visualSizeAnimation);
            _borderVisual = shapeVisual;
            _activeBorderElement = targetBorder;

            ElementCompositionPreview.SetElementChildVisual(targetBorder, shapeVisual);
        }
        catch
        {
            // Ignore composition initialization issues when detached
        }
    }

    private static void ApplyRoundedClip(UIElement element, float cornerRadius, double? width = null, double? height = null)
    {
        try
        {
            var visual = ElementCompositionPreview.GetElementVisual(element);
            if (cornerRadius <= 0)
            {
                visual.Clip = null;
                return;
            }

            var compositor = visual.Compositor;

            var geometry = compositor.CreateRoundedRectangleGeometry();
            geometry.CornerRadius = new Vector2(cornerRadius, cornerRadius);

            if (width.HasValue && height.HasValue && width.Value > 0 && height.Value > 0)
            {
                geometry.Size = new Vector2((float)width.Value, (float)height.Value);
                visual.Clip = compositor.CreateGeometricClip(geometry);
            }
            else if (element is FrameworkElement fe)
            {
                fe.SizeChanged += (s, e) =>
                {
                    if (e.NewSize.Width > 0 && e.NewSize.Height > 0)
                    {
                        geometry.Size = new Vector2((float)e.NewSize.Width, (float)e.NewSize.Height);
                        visual.Clip = compositor.CreateGeometricClip(geometry);
                    }
                };
                if (fe.ActualWidth > 0 && fe.ActualHeight > 0)
                {
                    geometry.Size = new Vector2((float)fe.ActualWidth, (float)fe.ActualHeight);
                    visual.Clip = compositor.CreateGeometricClip(geometry);
                }
            }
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

    // ==========================================
    // USER INPUT / INTERACTION
    // ==========================================
    private async void CardRoot_PointerPressed(object sender, PointerRoutedEventArgs e)
    {
        var vm = ViewModel;
        if (vm is null) return;

        // If pointer press originated from an interactive button (e.g. Prev/Next button), don't toggle mod
        if (e.OriginalSource is DependencyObject dep)
        {
            var current = dep;
            while (current != null && current != CardRoot)
            {
                if (current is Button)
                    return;
                current = VisualTreeHelper.GetParent(current);
            }
        }

        // Check for left click to toggle the mod
        if (e.GetCurrentPoint(CardRoot).Properties.IsLeftButtonPressed)
        {
            // Temporarily disable this control to prevent double-click race conditions
            IsHitTestVisible = false;
            try
            {
                // Route the command cleanly straight down into the ViewModel gateway
                await vm.ToggleModStateAsync();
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

        bool hasPreviews = ViewModel != null && ViewModel.PreviewImagePaths.Count > 0;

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
        var vm = ViewModel;
        if (vm is null)
            return;

        string? imagePath = await GetClipboardImagePathAsync();
        if (imagePath is null)
            return;

        Result result = await vm.InsertPreviewImageAsync(
            vm.PreviewImagePaths.Count,
            imagePath);

        if (!result.IsSuccess)
        {
            await ShowPreviewImageErrorDialog(result.ErrorMessage!);
            return;
        }

        UpdateBindingValues(vm);
    }

    private async void DeleteCurrentPreview_Click(object sender, RoutedEventArgs e)
    {
        if (ViewModel is null || _flipView is null) return;

        await ExecuteCurrentPreviewOperation(
            ViewModel.DeletePreviewImageAsync,
            _flipView.RemoveCurrent);
    }

    private async void PasteAndReplacePreview_Click(object sender, RoutedEventArgs e)
    {
        if (ViewModel is null || _flipView is null) return;

        string? imagePath = await GetClipboardImagePathAsync();
        if (imagePath is null)
            return;

        await ExecuteCurrentPreviewOperation(
            index => ViewModel.ReplacePreviewImageAsync(index, imagePath),
            () => _flipView.ReplaceCurrent(imagePath));
    }

    private async void PasteBeforePreview_Click(object sender, RoutedEventArgs e)
    {
        if (ViewModel is null || _flipView is null) return;

        string? imagePath = await GetClipboardImagePathAsync();
        if (imagePath is null)
            return;

        await ExecuteCurrentPreviewOperation(
            index => ViewModel.InsertPreviewImageAsync(index, imagePath),
            () => _flipView.InsertBeforeCurrent(imagePath));
    }

    private async void PasteAfterPreview_Click(object sender, RoutedEventArgs e)
    {
        if (ViewModel is null || _flipView is null) return;

        string? imagePath = await GetClipboardImagePathAsync();
        if (imagePath is null)
            return;

        await ExecuteCurrentPreviewOperation(
            index => ViewModel.InsertPreviewImageAsync(index + 1, imagePath),
            () => _flipView.InsertAfterCurrent(imagePath));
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
        var vm = ViewModel;
        if (vm is null || _flipView is null)
            return;

        int index = _flipView.SelectedIndex;
        if (index < 0)
            return;

        try
        {
            _isPerformingPreviewOperation = true;
            Result result = await operation(index);
            if (!result.IsSuccess)
            {
                await ShowPreviewImageErrorDialog(result.ErrorMessage!);
                return;
            }

            onSuccess();
            UpdateConditionalElementsAndLabels(vm);
            UpdatePreviewNavigationButtons();

            if (vm.PreviewImagePaths.Count == 0)
            {
                _flipView.Visibility = Visibility.Collapsed;
            }
        }
        finally
        {
            _isPerformingPreviewOperation = false;
        }
    }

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
}
