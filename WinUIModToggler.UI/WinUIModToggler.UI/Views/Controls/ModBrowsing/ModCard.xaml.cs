using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Numerics;
using System.Threading.Tasks;
using CommunityToolkit.WinUI.Media;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Graphics.Canvas.Geometry;
using Microsoft.UI;
using Microsoft.UI.Composition;
using Microsoft.UI.Text;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Hosting;
using Microsoft.UI.Xaml.Input;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Media.Animation;
using Windows.Foundation;
using Windows.UI;
using Windows.UI.Text;
using WinUIModToggler.AppRuntime.Models;
using WinUIModToggler.AppRuntime.Services;
using WinUIModToggler.AppRuntime.Utilities;
using WinUIModToggler.UI.Behaviors;
using WinUIModToggler.UI.Extensions;
using WinUIModToggler.UI.Models.Navigation;
using WinUIModToggler.UI.Services;
using WinUIModToggler.UI.Utilities;
using WinUIModToggler.UI.Views.Controls.Common;
using WinUIModToggler.Utilities;
using WinUIModToggler.ViewModels.GameProfiles;
using WinUIModToggler.ViewModels.Mods;

namespace WinUIModToggler.UI.Views.Controls.ModBrowsing;

public sealed partial class ModCard : UserControl
{
    private CardTheme? _currentStyle;
    private CompositionColorBrush? _compColorBrush;
    private ExpressionAnimation? _colorAnimation;
    private ShapeVisual? _borderVisual;
    private readonly List<(FrameworkElement Element, CardElementDefinition Def)> _conditionalElements = [];
    private readonly List<(TextBlock TextBlock, CardLabelElement Def)> _boundLabels = [];
    private readonly List<(ThemeShadow Shadow, UIElement Receiver, Border Caster)> _stackShadows = [];
    private readonly List<(FrameworkElement Target, Border ShadowRect)> _stackShadowLinks = [];
    private bool _needsShadowBoundsSync;
    private bool _isLayoutHooked;
    private bool? _isOutsideShadowViewport;
    private Storyboard? _shadowFade;
    public bool IsPreviewMode { get; set; }
    internal bool IsContextMenuEnabled { get; set; } = true;
    private bool IsPreview => IsPreviewMode || (ViewModel?.IsPreviewSample ?? false);

    private CustomFlipView? _flipView;
    private CardSystemElement? _flipViewDef;
    private Button? _prevButton;
    private CardSystemElement? _prevButtonDef;
    private Button? _nextButton;
    private CardSystemElement? _nextButtonDef;
    private Storyboard? _activeBorderFade;
    private bool? _activeBorderShown;
    private Border? _activeBorderElement;
    private CardSystemElement? _activeBorderDef;
    private float _activeBorderStrokeThickness = 2.0f;
    private ModCardViewModel? _subscribedVm;
    private bool _isVisualTreeBuilt;
    private ModCardViewModel? _previewOperationViewModel;
    private IReadOnlyList<string>? _boundPreviewPaths;
    private int _previewPresentationVersion;
    private bool _keepPreviewPlaceholder;
    private bool _isExitCopy;
    private List<(Grid Grid, UIElement Layer, int Index)>? _raisedPreviewLayers;
    private bool _resetCollectionTransitionOnRebind;
    private int? _zIndexBeforeTransition;

    internal int RecycleGeneration { get; private set; }
    internal int CurrentPreviewIndex => _flipView?.SelectedIndex ?? -1;
    private ModCardViewModel? ViewModel => DataContext as ModCardViewModel ?? _subscribedVm;

    public ModCard()
    {
        this.InitializeComponent();
        Loaded += ModCard_Loaded;
        Unloaded += ModCard_Unloaded;
        DataContextChanged += ModCard_DataContextChanged;
    }

    private CardTheme? ResolveStyle(ModCardViewModel? vm)
    {
        if (vm?.CardTheme is { } theme)
            return theme;

        if (_currentStyle is not null)
            return _currentStyle;

        try
        {
            return App.Services.GetService<AppRuntimeContext>()?.GetCurrentCardTheme();
        }
        catch
        {
            return null;
        }
    }

    private void ModCard_Loaded(object sender, RoutedEventArgs e)
    {
        if (!_isLayoutHooked)
        {
            CardRoot.LayoutUpdated += CardRoot_LayoutUpdated;
            _isLayoutHooked = true;
        }

        if (_subscribedVm == null && DataContext is ModCardViewModel vm)
        {
            _subscribedVm = vm;
            _subscribedVm.PropertyChanged += OnViewModelPropertyChanged;
        }

        var targetStyle = ResolveStyle(_subscribedVm);
        if (targetStyle != null)
        {
            bool styleChanged = !ReferenceEquals(_currentStyle, targetStyle);

            if (!_isVisualTreeBuilt || styleChanged)
            {
                ApplyStyle(targetStyle);
            }
            else
            {
                _currentStyle = targetStyle;

                if (_borderVisual == null && _activeBorderElement != null && _activeBorderDef?.ActiveBorder?.Style != ActiveBorderStyle.Static)
                {
                    float borderRadius = Math.Max(0f, (float)(_activeBorderDef?.CornerRadius ?? 0.0));

                    SetupActiveBorderComposition(
                        _activeBorderElement,
                        _activeBorderStrokeThickness,
                        borderRadius);
                }

                RestoreShadowReceivers(targetStyle);
                _needsShadowBoundsSync = _stackShadowLinks.Count > 0;
                UpdateBindingValues(_subscribedVm);
            }
        }
    }

    private void ModCard_Unloaded(object sender, RoutedEventArgs e)
    {
        // WinUI can deliver a queued Unloaded after the repeater has reused the card on another page.
        // Keep the border and view-model subscription for the card's current attachment.
        if (IsLoaded)
            return;

        ResetPreviewPresentation();

        if (_isLayoutHooked)
        {
            CardRoot.LayoutUpdated -= CardRoot_LayoutUpdated;
            _isLayoutHooked = false;
        }

        if (_subscribedVm != null)
        {
            _subscribedVm.PropertyChanged -= OnViewModelPropertyChanged;
            _subscribedVm = null;
        }

        _isOutsideShadowViewport = null;
        DisposeCompositionResources();
    }

    private void ModCard_DataContextChanged(FrameworkElement sender, DataContextChangedEventArgs args)
    {
        ResetActiveBorderFade();
        ResetPreviewPresentation();
        if (_subscribedVm != null)
        {
            _subscribedVm.PropertyChanged -= OnViewModelPropertyChanged;
            _subscribedVm = null;
        }

        var vm = DataContext as ModCardViewModel;
        if (vm == null)
            return;

        if (_resetCollectionTransitionOnRebind)
            ResetCollectionTransition();

        _subscribedVm = vm;
        _subscribedVm.PropertyChanged += OnViewModelPropertyChanged;

        var targetStyle = ResolveStyle(vm);
        if (targetStyle != null)
        {
            bool styleChanged = !ReferenceEquals(_currentStyle, targetStyle);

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

    internal static void OnRepeaterElementClearing(ItemsRepeater sender, ItemsRepeaterElementClearingEventArgs args)
    {
        if (args.Element is ModCard card)
        {
            card.RecycleGeneration++;
            card.StopShadowFade();
            card.ApplyShadowViewportVisibility();
            card._isOutsideShadowViewport = null;
            card.RestoreTransitionZIndex();
            card._resetCollectionTransitionOnRebind = true;
        }
    }

    internal static ModCard CreateExitCopy(ModCardViewModel mod, int previewIndex)
    {
        var copy = new ModCard { _isExitCopy = true, DataContext = mod, IsTabStop = false };
        if (copy._flipView is { } flipView && flipView.SelectedIndex != previewIndex)
            flipView.SetImages(mod.PreviewImagePaths, previewIndex);

        return copy;
    }

    internal void SetTransitionZIndex(int zIndex)
    {
        _zIndexBeforeTransition ??= Canvas.GetZIndex(this);
        Canvas.SetZIndex(this, zIndex);
    }

    internal void RestoreTransitionZIndex()
    {
        if (_zIndexBeforeTransition is not { } zIndex)
            return;

        Canvas.SetZIndex(this, zIndex);
        _zIndexBeforeTransition = null;
    }

    private void ResetCollectionTransition()
    {
        // Reset the root visual after it returns from an animated grid's recycle pool.
        var visual = ElementCompositionPreview.GetElementVisual(this);
        visual.StopAnimation(nameof(Visual.Opacity));
        visual.StopAnimation(nameof(Visual.Scale));
        visual.StopAnimation("TransformMatrix._41_42");
        visual.Opacity = 1;
        visual.Scale = Vector3.One;
        visual.CenterPoint = Vector3.Zero;
        visual.TransformMatrix = Matrix4x4.Identity;
        _resetCollectionTransitionOnRebind = false;
    }

    private void OnViewModelPropertyChanged(object? sender, System.ComponentModel.PropertyChangedEventArgs e)
    {
        if (_currentStyle == null || !_isVisualTreeBuilt)
            return;

        if (e.PropertyName == nameof(ModCardViewModel.CardTheme) &&
            _subscribedVm?.CardTheme is { } theme && !ReferenceEquals(_currentStyle, theme))
        {
            ApplyStyle(theme);
            return;
        }

        if (e.PropertyName == nameof(ModCardViewModel.PreviewImagePaths) &&
            ReferenceEquals(sender, _previewOperationViewModel))
            return;

        if (e.PropertyName == nameof(ModCardViewModel.Model))
        {
            UpdateBindingValues(_subscribedVm, refreshPreviewImages: false);
            return;
        }

        if (e.PropertyName == nameof(ModCardViewModel.IsEnabled) ||
            e.PropertyName == nameof(ModCardViewModel.IsDisabled) ||
            e.PropertyName == nameof(ModCardViewModel.PreviewImagePaths) ||
            e.PropertyName == nameof(ModCardViewModel.CardPage))
        {
            UpdateBindingValues(_subscribedVm);
        }
    }

    private void DisposeCompositionResources()
    {
        StopShadowFade();
        ResetActiveBorderFade();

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
        for (int i = 0; i < _stackShadows.Count; i++)
        {
            _stackShadows[i].Shadow.Receivers.Clear();
        }

        _compColorBrush?.Dispose();
        _borderVisual?.Dispose();
        _colorAnimation?.Dispose();
        _compColorBrush = null;
        _borderVisual = null;
        _colorAnimation = null;
    }

    public void ApplyStyle(CardTheme style)
    {
        if (IsPreview)
        {
            RebuildVisualTree(style);
            return;
        }

        CardThemeRecovery.Apply(style, selected =>
        {
            RebuildVisualTree(selected);
            return selected;
        }, isCard: true);
    }

    public void RebuildVisualTree(CardTheme style)
    {
        _currentStyle = style;
        DisposeCompositionResources();
        _conditionalElements.Clear();
        _boundLabels.Clear();
        _stackShadows.Clear();
        _stackShadowLinks.Clear();
        _needsShadowBoundsSync = false;
        ResetPreviewPresentation();
        _flipView = null;
        _flipViewDef = null;
        _prevButton = null;
        _prevButtonDef = null;
        _nextButton = null;
        _nextButtonDef = null;
        _activeBorderElement = null;
        _activeBorderDef = null;
        StackShadowHost.Children.Clear();
        ContentRootGrid.Children.Clear();
        OverlayRootGrid.Children.Clear();

        var root = style.Root;
        double cardWidth = root.Width ?? 250;
        double cardHeight = root.Height ?? 400;

        CornerRadius outerRadius = ToCornerRadius(root.CornerRadius);
        var stroke = CardThemeLayoutHelper.ResolveStroke(root);
        CornerRadius innerRadius = new(
            Math.Max(0, root.CornerRadius.TopLeft - Math.Max(stroke.Top, stroke.Left)),
            Math.Max(0, root.CornerRadius.TopRight - Math.Max(stroke.Top, stroke.Right)),
            Math.Max(0, root.CornerRadius.BottomRight - Math.Max(stroke.Bottom, stroke.Right)),
            Math.Max(0, root.CornerRadius.BottomLeft - Math.Max(stroke.Bottom, stroke.Left)));

        CardRoot.Width = cardWidth;
        CardRoot.Height = cardHeight;

        CardContainer.Width = cardWidth;
        CardContainer.Height = cardHeight;
        CardContainer.Padding = ToThickness(root.Padding);
        CardContainer.Background = ResolveBrush(root.Background);
        CardContainer.BorderBrush = ResolveBrush(root.BorderBrush);
        CardContainer.BorderThickness = ToThickness(stroke);
        CardContainer.Opacity = Math.Clamp(root.Opacity, 0.0, 1.0);
        CardContainer.CornerRadius = outerRadius;
        InnerClippingBorder.CornerRadius = innerRadius;
        ApplyRoundedClip(CardContainer, cardWidth, cardHeight);
        ApplyRoundedClip(
            InnerClippingBorder,
            cardWidth - stroke.Left - stroke.Right,
            cardHeight - stroke.Top - stroke.Bottom);

        ContentRootGrid.HorizontalAlignment = ToHorizontalAlignment(root.ContentHorizontalAlignment);
        ContentRootGrid.VerticalAlignment = ToVerticalAlignment(root.ContentVerticalAlignment);

        OverlayRootGrid.Width = cardWidth;
        OverlayRootGrid.Height = cardHeight;

        bool rootHasOpaqueBackground = root.Background.Type is not (CardBrushType.None or CardBrushType.BackdropBlur);
        foreach (var child in root.Children)
        {
            var builtElement = BuildElement(child, style, rootHasOpaqueBackground);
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
            ShadowRect.Width = cardWidth;
            ShadowRect.Height = cardHeight;
            ShadowRect.CornerRadius = outerRadius;
            ShadowRect.Translation = ParseShadowTranslation(root.ShadowTranslation, new Vector3(0, 0, 16));
        }
        else
        {
            ShadowRect.Visibility = Visibility.Collapsed;
            shadow?.Receivers.Clear();
        }

        RestoreShadowReceivers(style);
        _needsShadowBoundsSync = _stackShadowLinks.Count > 0;
        UpdateBindingValues(ViewModel);
        SyncStackShadowBounds();
    }

    private void CardRoot_LayoutUpdated(object? sender, object e)
    {
        if (!_needsShadowBoundsSync)
            return;

        SyncStackShadowBounds();
    }

    private void SyncStackShadowBounds()
    {
        if (_stackShadowLinks.Count == 0 || CardRoot.ActualWidth <= 0 || CardRoot.ActualHeight <= 0)
            return;

        bool keepSyncPending = false;

        for (int i = 0; i < _stackShadowLinks.Count; i++)
        {
            var (target, shadowRect) = _stackShadowLinks[i];
            if (!IsConnectedToCardRoot(target))
            {
                keepSyncPending = true;
                continue;
            }

            if (!IsEffectivelyVisible(target) || target.ActualWidth <= 0 || target.ActualHeight <= 0)
            {
                if (shadowRect.Visibility != Visibility.Collapsed)
                    shadowRect.Visibility = Visibility.Collapsed;
                continue;
            }

            try
            {
                var bounds = target.TransformToVisual(CardRoot)
                    .TransformBounds(new Rect(0, 0, target.ActualWidth, target.ActualHeight));

                if (bounds.Width <= 0 || bounds.Height <= 0)
                {
                    if (shadowRect.Visibility != Visibility.Collapsed)
                        shadowRect.Visibility = Visibility.Collapsed;
                    continue;
                }

                if (double.IsNaN(shadowRect.Width) || Math.Abs(shadowRect.Width - bounds.Width) > 0.1)
                    shadowRect.Width = bounds.Width;
                if (double.IsNaN(shadowRect.Height) || Math.Abs(shadowRect.Height - bounds.Height) > 0.1)
                    shadowRect.Height = bounds.Height;

                Thickness targetMargin = new(bounds.X, bounds.Y, 0, 0);
                if (!shadowRect.Margin.Equals(targetMargin))
                    shadowRect.Margin = targetMargin;

                if (shadowRect.Visibility != Visibility.Visible)
                    shadowRect.Visibility = Visibility.Visible;
            }
            catch
            {
                keepSyncPending = true;
            }
        }

        _needsShadowBoundsSync = keepSyncPending;
    }

    private bool IsConnectedToCardRoot(FrameworkElement element)
    {
        DependencyObject? current = element;
        while (current != null)
        {
            if (ReferenceEquals(current, CardRoot))
                return true;
            current = VisualTreeHelper.GetParent(current);
        }
        return false;
    }

    private bool IsEffectivelyVisible(FrameworkElement element)
    {
        DependencyObject? current = element;
        while (current != null)
        {
            if (current is UIElement ui && ui.Visibility != Visibility.Visible)
                return false;
            if (ReferenceEquals(current, CardRoot))
                return true;
            current = VisualTreeHelper.GetParent(current);
        }
        return false;
    }

    private void RestoreShadowReceivers(CardTheme style)
    {
        bool needsRootShadowCastGrid = style.Root.ShadowEnabled;

        if (style.Root.ShadowEnabled && shadow != null && ShadowCastGrid != null && !shadow.Receivers.Contains(ShadowCastGrid))
        {
            shadow.Receivers.Add(ShadowCastGrid);
        }

        for (int i = 0; i < _stackShadows.Count; i++)
        {
            var (stackShadow, receiver, _) = _stackShadows[i];
            if (!stackShadow.Receivers.Contains(receiver))
            {
                stackShadow.Receivers.Add(receiver);
            }

            if (ReferenceEquals(receiver, ShadowCastGrid))
            {
                needsRootShadowCastGrid = true;
            }
        }

        if (ShadowCastGrid != null)
        {
            ShadowCastGrid.Visibility = needsRootShadowCastGrid ? Visibility.Visible : Visibility.Collapsed;
        }

        ApplyShadowViewportVisibility();
    }

    internal void SetShadowsOutsideViewport(bool outside)
    {
        if (_isOutsideShadowViewport == outside)
            return;

        bool wasInViewport = _isOutsideShadowViewport == false;
        _isOutsideShadowViewport = outside;
        StopShadowFade();

        if (outside && wasInViewport && IsLoaded && TryFadeOutShadows())
            return;

        ApplyShadowViewportVisibility();
    }

    private bool TryFadeOutShadows()
    {
        var storyboard = new Storyboard();
        AddShadowFade(storyboard, ShadowRect);
        foreach (var (_, _, caster) in _stackShadows)
            AddShadowFade(storyboard, caster);

        if (storyboard.Children.Count == 0)
            return false;

        _shadowFade = storyboard;
        storyboard.Completed += (_, _) =>
        {
            if (!ReferenceEquals(_shadowFade, storyboard))
                return;

            ApplyShadowViewportVisibility();
            StopShadowFade();
        };
        storyboard.Begin();
        return true;
    }

    private static void AddShadowFade(Storyboard storyboard, Border caster)
    {
        if (caster.Shadow is null || caster.Visibility != Visibility.Visible)
            return;

        var fade = new DoubleAnimation
        {
            To = 0,
            Duration = TimeSpan.FromMilliseconds(100)
        };
        Storyboard.SetTarget(fade, caster);
        Storyboard.SetTargetProperty(fade, nameof(Opacity));
        storyboard.Children.Add(fade);
    }

    private void StopShadowFade()
    {
        var storyboard = _shadowFade;
        _shadowFade = null;
        storyboard?.Stop();
    }

    private void ApplyShadowViewportVisibility()
    {
        // Keep the casters and receivers laid out while their shadows are hidden.
        bool show = _isOutsideShadowViewport != true;
        ShadowRect.Shadow = show && _currentStyle?.Root.ShadowEnabled == true ? shadow : null;
        foreach (var (stackShadow, _, caster) in _stackShadows)
            caster.Shadow = show ? stackShadow : null;
    }

    private static Vector3 ParseShadowTranslation(string? translationStr, Vector3 fallback)
    {
        if (!string.IsNullOrWhiteSpace(translationStr))
        {
            var parts = translationStr.Split(',');
            if (parts.Length == 3 &&
                float.TryParse(parts[0].Trim(), System.Globalization.CultureInfo.InvariantCulture, out float tx) &&
                float.TryParse(parts[1].Trim(), System.Globalization.CultureInfo.InvariantCulture, out float ty) &&
                float.TryParse(parts[2].Trim(), System.Globalization.CultureInfo.InvariantCulture, out float tz))
            {
                return new Vector3(tx, ty, tz);
            }
        }

        return fallback;
    }

    private FrameworkElement? BuildElement(CardElementDefinition elementDef, CardTheme style, bool hasOpaqueAncestor = false)
    {
        FrameworkElement? control = elementDef switch
        {
            CardSystemElement sys => BuildSystemElement(sys, style),
            CardStackElement stack => BuildStackElement(stack, style, hasOpaqueAncestor),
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

        if (elementDef.ElementType == CardElementType.ActiveBorder || elementDef.VisibilityConditions.Count != 0 || !elementDef.IsVisible)
        {
            _conditionalElements.Add((control, elementDef));
        }

        return control;
    }

    private FrameworkElement? BuildSystemElement(CardSystemElement sys, CardTheme style)
    {
        switch (sys.ElementType)
        {
            case CardElementType.FlipView:
            {
                var (flipWidth, flipHeight) = CardThemeLayoutHelper.ResolveFlipViewDimensions(style);
                var flipView = new CustomFlipView();
                flipView.SetViewportSize(flipWidth, flipHeight);
                flipView.SelectedIndexChanged += OnPreviewIndexChanged;
                flipView.PreviewPresentationChanged += OnPreviewPresentationChanged;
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
                btn.Click += (_, _) =>
                {
                    if (_previewOperationViewModel is null)
                        _flipView?.Previous();
                };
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
                btn.Click += (_, _) =>
                {
                    if (_previewOperationViewModel is null)
                        _flipView?.Next();
                };
                _nextButton = btn;
                _nextButtonDef = sys;
                return btn;
            }

            case CardElementType.ActiveBorder:
            {
                float borderStroke = Math.Max(0f, (float)sys.StrokeThickness);
                float borderRadius = Math.Max(0f, (float)sys.CornerRadius);

                double cardW = style.Root.Width ?? 250;
                double cardH = style.Root.Height ?? 400;

                var activeBorder = new Border
                {
                    Width = cardW,
                    Height = cardH,
                    HorizontalAlignment = HorizontalAlignment.Stretch,
                    VerticalAlignment = VerticalAlignment.Stretch,
                    IsHitTestVisible = false
                };
                _activeBorderStrokeThickness = borderStroke;
                _activeBorderDef = sys;
                if (sys.ActiveBorder is { Style: ActiveBorderStyle.Static } settings)
                {
                    activeBorder.BorderThickness = new Thickness(borderStroke);
                    activeBorder.CornerRadius = new CornerRadius(borderRadius);
                    activeBorder.BorderBrush = ResolveBrush(settings.Fill);
                }
                else
                {
                    SetupActiveBorderComposition(activeBorder, borderStroke, borderRadius);
                }
                _activeBorderElement = activeBorder;
                return activeBorder;
            }
            default:
                return null;
        }
    }

    private FrameworkElement BuildStackElement(CardStackElement stackDef, CardTheme style, bool hasOpaqueAncestor)
    {
        bool childHasOpaqueAncestor = hasOpaqueAncestor ||
            stackDef.Background.Type is not (CardBrushType.None or CardBrushType.BackdropBlur);
        Panel panel = stackDef.Orientation == CardStackOrientation.Frame
            ? new Grid
            {
                HorizontalAlignment = ToHorizontalAlignment(stackDef.ContentHorizontalAlignment),
                VerticalAlignment = ToVerticalAlignment(stackDef.ContentVerticalAlignment)
            }
            : new StackPanel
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
            var childControl = BuildElement(child, style, childHasOpaqueAncestor);
            if (childControl != null)
            {
                panel.Children.Add(childControl);
            }
        }

        var containerBorder = new Border
        {
            Padding = ToThickness(stackDef.Padding),
            Background = ResolveBrush(stackDef.Background),
            CornerRadius = ToCornerRadius(stackDef.CornerRadius),
            BorderThickness = ToThickness(CardThemeLayoutHelper.ResolveStroke(stackDef)),
            BorderBrush = ResolveBrush(stackDef.BorderBrush),
            Child = panel
        };

        if (!containerBorder.CornerRadius.Equals(default(CornerRadius)))
            ApplyRoundedClip(containerBorder, stackDef.Width, stackDef.Height);

        FrameworkElement stackElement = containerBorder;

        if (stackDef.ShadowEnabled)
        {
            if (!hasOpaqueAncestor && StackShadowHost != null && ShadowCastGrid != null)
            {
                var shadowRect = new Border
                {
                    HorizontalAlignment = HorizontalAlignment.Left,
                    VerticalAlignment = VerticalAlignment.Top,
                    CornerRadius = ToCornerRadius(stackDef.CornerRadius),
                    Translation = ParseShadowTranslation(stackDef.ShadowTranslation, new Vector3(0, 0, 16)),
                    Opacity = Math.Clamp(stackDef.Opacity, 0.0, 1.0),
                    IsHitTestVisible = false,
                    Visibility = Visibility.Collapsed
                };

                var stackShadow = new ThemeShadow();
                stackShadow.Receivers.Add(ShadowCastGrid);
                _stackShadows.Add((stackShadow, ShadowCastGrid, shadowRect));
                _stackShadowLinks.Add((containerBorder, shadowRect));
                StackShadowHost.Children.Add(shadowRect);

                containerBorder.SizeChanged += (_, _) =>
                {
                    _needsShadowBoundsSync = true;
                    SyncStackShadowBounds();
                };
            }
            else
            {
                var shadowRect = new Border
                {
                    CornerRadius = ToCornerRadius(stackDef.CornerRadius),
                    Translation = ParseShadowTranslation(stackDef.ShadowTranslation, new Vector3(0, 0, 16)),
                    IsHitTestVisible = false
                };

                var localReceiver = new Grid { IsHitTestVisible = false };
                var stackShadow = new ThemeShadow();
                stackShadow.Receivers.Add(localReceiver);
                _stackShadows.Add((stackShadow, localReceiver, shadowRect));

                var wrapperGrid = new Grid();
                wrapperGrid.Children.Add(localReceiver);
                wrapperGrid.Children.Add(shadowRect);
                wrapperGrid.Children.Add(containerBorder);
                stackElement = wrapperGrid;
            }
        }

        if (stackDef.ScaleToFit)
        {
            return new Viewbox
            {
                StretchDirection = StretchDirection.DownOnly,
                Stretch = Stretch.Uniform,
                Child = stackElement
            };
        }

        return stackElement;
    }

    private FrameworkElement BuildLabelElement(CardLabelElement labelDef, CardTheme style)
    {
        var tb = new TextBlock
        {
            Text = ResolveLabelText(labelDef, ViewModel),
            FontSize = labelDef.FontSize > 0 ? labelDef.FontSize : 14,
            Foreground = ResolveLabelForegroundBrush(labelDef.Foreground),
            FontWeight = new FontWeight { Weight = (ushort)labelDef.EffectiveFontWeight },
            FontStyle = labelDef.IsItalic ? FontStyle.Italic : FontStyle.Normal,
            TextTrimming = labelDef.EffectiveTruncation == CardLabelTruncation.FitWidth ? TextTrimming.CharacterEllipsis : TextTrimming.None,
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
        // A flat gradient avoids the text dimming previously seen over repeating gradient fills.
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

    private FrameworkElement BuildImageElement(CardImageElement imageDef, CardTheme style)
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
                img.Source = App.Services.GetRequiredService<CardThemeResourcesService>().GetOrLoadImage(fullPath);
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
            ApplyRoundedClip(imgBorder, imageDef.Width, imageDef.Height);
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

        string text = labelDef.BindingSource switch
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
        return labelDef.ApplyCharacterLimit(text);
    }

    private void UpdateBindingValues(ModCardViewModel? vm, bool refreshPreviewImages = true)
    {
        var paths = vm?.PreviewImagePaths;
        if (_flipView is { } flipView && refreshPreviewImages && !ReferenceEquals(paths, _boundPreviewPaths))
        {
            ResetPreviewPresentation();
            flipView.SetImages(paths ?? [], fadeFirstPreviewOnLoad: !_isExitCopy && _flipViewDef?.IsVisible != false);
        }

        _boundPreviewPaths = paths;
        UpdateConditionalElementsAndLabels(vm);

        if (_flipView != null)
        {
            bool isFlipViewVisible = (_flipViewDef?.IsVisible ?? true) && vm?.HasPreviews == true &&
                (!_keepPreviewPlaceholder || _raisedPreviewLayers is not null);
            var targetFlipVisibility = isFlipViewVisible ? Visibility.Visible : Visibility.Collapsed;
            if (_flipView.Visibility != targetFlipVisibility)
            {
                _flipView.Visibility = targetFlipVisibility;
            }
        }

        UpdatePreviewNavigationButtons();

        if (_stackShadowLinks.Count > 0)
        {
            _needsShadowBoundsSync = true;
        }
    }

    private void ResetPreviewPresentation()
    {
        _previewPresentationVersion++;
        _boundPreviewPaths = null;
        _keepPreviewPlaceholder = false;
        RestorePreviewDrawingOrder();
    }

    private void CompletePreviewPresentation()
    {
        _keepPreviewPlaceholder = false;
        UpdateBindingValues(ViewModel, refreshPreviewImages: false);
        RestorePreviewDrawingOrder();
    }

    private void UpdateConditionalElementsAndLabels(ModCardViewModel? vm)
    {
        bool hasPreviewImages = vm?.HasPreviews == true;
        bool hasFullyVisiblePreview = hasPreviewImages && !_keepPreviewPlaceholder &&
            _flipViewDef?.IsVisible == true && _flipView?.HasFullyVisiblePreview == true;
        bool hasTarget = vm?.HasTarget ?? true;
        bool hasAuthor = vm?.HasAuthor ?? true;
        bool hasVersion = vm?.HasVersion ?? true;
        bool isEnabled = vm?.IsEnabled ?? true;
        var page = vm?.CardPage ?? ModCardPage.Selection;

        for (int i = 0; i < _conditionalElements.Count; i++)
        {
            var (element, def) = _conditionalElements[i];
            if (!def.IsVisible)
            {
                if (element.Visibility != Visibility.Collapsed)
                    element.Visibility = Visibility.Collapsed;
                continue;
            }

            bool shouldShow = true;
            foreach (var condition in def.VisibilityConditions)
            {
                bool matches = condition switch
                {
                    CardVisibilityCondition.NoCardPreview => !hasPreviewImages,
                    // Only a first-preview paste extends the placeholder through preload and fade.
                    // Existing files loading during navigation never enter this transition.
                    CardVisibilityCondition.NoFullyVisibleCardPreview => !hasPreviewImages || _keepPreviewPlaceholder,
                    CardVisibilityCondition.HasCardPreview => hasPreviewImages,
                    CardVisibilityCondition.PreviewNotReady => hasPreviewImages && !hasFullyVisiblePreview,
                    CardVisibilityCondition.PreviewAbsentOrVisible => !hasPreviewImages || hasFullyVisiblePreview,
                    CardVisibilityCondition.IsPrimaryNamespace => vm?.IsPrimaryNamespace == true,
                    CardVisibilityCondition.IsNotPrimaryNamespace => vm?.IsPrimaryNamespace != true,
                    CardVisibilityCondition.HasTarget => hasTarget,
                    CardVisibilityCondition.NoTarget => !hasTarget,
                    CardVisibilityCondition.HasAuthor => hasAuthor,
                    CardVisibilityCondition.NoAuthor => !hasAuthor,
                    CardVisibilityCondition.HasVersion => hasVersion,
                    CardVisibilityCondition.NoVersion => !hasVersion,
                    CardVisibilityCondition.IsEnabled => isEnabled,
                    CardVisibilityCondition.IsDisabled => !isEnabled,
                    CardVisibilityCondition.InBrowsePage => page == ModCardPage.Browse,
                    CardVisibilityCondition.NotInBrowsePage => page != ModCardPage.Browse,
                    CardVisibilityCondition.InSelectionPage => page == ModCardPage.Selection,
                    CardVisibilityCondition.NotInSelectionPage => page != ModCardPage.Selection,
                    CardVisibilityCondition.InPresetsPage => page == ModCardPage.Presets,
                    CardVisibilityCondition.NotInPresetsPage => page != ModCardPage.Presets,
                    CardVisibilityCondition.HasFullyVisibleCardPreview => hasFullyVisiblePreview,
                    _ => true
                };

                if (!matches)
                {
                    shouldShow = false;
                    break;
                }
            }

            if (ReferenceEquals(element, _activeBorderElement))
            {
                // Fade the host so the breathing brush stays on its shared color cycle.
                UpdateActiveBorderOpacity(element, shouldShow && isEnabled, vm?.IsManualActivationChange == true);
                continue;
            }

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

    private void OnPreviewIndexChanged(object? sender, EventArgs e)
    {
        OnPreviewPresentationChanged(sender, e);
        UpdatePreviewNavigationButtons();
    }

    private void OnPreviewPresentationChanged(object? sender, EventArgs e)
    {
        if (ReferenceEquals(sender, _flipView))
            UpdateConditionalElementsAndLabels(ViewModel);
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

    private static FontFamily ResolveFontFamily(string fontFamilyName, CardTheme style)
    {
        if (string.IsNullOrWhiteSpace(fontFamilyName))
            return new FontFamily("Segoe UI");
        if (style.Fonts.TryGetValue(fontFamilyName, out string? fontPath) &&
            !string.IsNullOrWhiteSpace(fontPath))
        {
            try
            {
                var resourcesService = App.Services.GetRequiredService<CardThemeResourcesService>();
                return resourcesService.GetOrLoadFont(fontPath);
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"Couldn't load card theme font '{fontPath}': {ex.Message}");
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
                foreach (var stop in brushDef.GradientStops.OrderBy(stop => stop.Offset))
                {
                    Color color = stop.ColorHex.ToColor(Colors.White);
                    color.A = (byte)Math.Round(color.A * Math.Clamp(stop.Opacity, 0.0, 1.0));
                    grad.GradientStops.Add(new GradientStop
                    {
                        Color = color,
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

            case CardBrushType.BackdropBlur:
                if (brushDef.BlurAmount <= 0 || brushDef.Opacity <= 0)
                    return new SolidColorBrush(Colors.Transparent);

                return new BackdropBlurBrush
                {
                    Amount = brushDef.BlurAmount,
                    FallbackColor = Colors.Transparent,
                    Opacity = Math.Clamp(brushDef.Opacity, 0.0, 1.0)
                };

            case CardBrushType.DiagonalStripes:
            case CardBrushType.Pattern:
            {
                var direction = brushDef.Type == CardBrushType.Pattern
                    ? brushDef.PatternStripeDirection
                    : CardStripeDirection.Diagonal;
                double spacing = Math.Clamp(brushDef.PatternStripeSpacing, 2.0, 100.0);
                Color bgColor = brushDef.PatternBackgroundColorHex.ToSolidColorBrush("#1B1B1B").Color;
                Color stripeColor = brushDef.PatternStripeColorHex.ToSolidColorBrush("#222222").Color;
                double backgroundOpacity = brushDef.EffectivePatternBackgroundOpacity;
                double stripeOpacity = brushDef.EffectivePatternStripeOpacity;
                double patternOpacity = Math.Max(backgroundOpacity, stripeOpacity);
                if (patternOpacity == 0)
                    return new SolidColorBrush(Colors.Transparent);

                // Keep shared opacity on the brush so legacy patterns reuse the same opaque bitmap.
                bgColor.A = (byte)Math.Round(255 * backgroundOpacity / patternOpacity);
                stripeColor.A = (byte)Math.Round(255 * stripeOpacity / patternOpacity);
                var stripeBitmap = App.Services.GetRequiredService<CardThemeResourcesService>()
                    .GetOrCreateStripeBitmap(spacing, bgColor, stripeColor, direction);
                return new ImageBrush
                {
                    ImageSource = stripeBitmap,
                    Stretch = Stretch.None,
                    AlignmentX = AlignmentX.Left,
                    AlignmentY = AlignmentY.Top,
                    Opacity = patternOpacity
                };
            }
            default:
                return new SolidColorBrush(Colors.Transparent);
        }
    }

    private void ResetActiveBorderFade()
    {
        _activeBorderFade?.Stop();
        _activeBorderFade = null;
        _activeBorderShown = null;
    }

    private void UpdateActiveBorderOpacity(FrameworkElement border, bool show, bool manualChange)
    {
        // Preview refreshes and IsDisabled notifications can follow the same toggle.
        if (_activeBorderShown == show)
            return;

        bool animate = manualChange && _activeBorderShown.HasValue && IsLoaded && !_isExitCopy && !IsPreview;
        double from = border.Opacity;
        ResetActiveBorderFade();
        _activeBorderShown = show;
        double to = show ? Math.Clamp(_activeBorderDef!.Opacity, 0, 1) : 0;
        border.Opacity = to;
        if (!animate || from == to)
            return;

        var fade = new DoubleAnimation
        {
            From = from,
            To = to,
            Duration = TimeSpan.FromMilliseconds(140),
            FillBehavior = FillBehavior.Stop
        };
        Storyboard.SetTarget(fade, border);
        Storyboard.SetTargetProperty(fade, "Opacity");
        _activeBorderFade = new Storyboard();
        _activeBorderFade.Children.Add(fade);
        _activeBorderFade.Begin();
    }

    private void SetupActiveBorderComposition(
        Border targetBorder,
        float strokeThickness,
        float cornerRadius)
    {
        if (strokeThickness <= 0)
            return;
        try
        {
            var syncService = App.Services.GetRequiredService<ModCardAnimationSyncService>();
            var compositor = syncService.Compositor;

            var borderElementVisual = ElementCompositionPreview.GetElementVisual(targetBorder);

            var settings = _activeBorderDef!.ActiveBorder;
            Color dimColor = (settings?.EndColorHex ?? "#8FBB00").ToColor(Color.FromArgb(255, 0x8F, 0xBB, 0x00));
            Color brightColor = (settings?.StartColorHex ?? "#F9DA00").ToColor(Color.FromArgb(255, 0xF9, 0xDA, 0x00));

            var colorBrush = compositor.CreateColorBrush();
            colorBrush.Color = dimColor;
            _compColorBrush = colorBrush;

            var colorAnimation = compositor.CreateExpressionAnimation("ColorLerp(brightColor, dimColor, shared.Progress)");
            colorAnimation.SetReferenceParameter("shared", syncService.GetLoop(_activeBorderDef));
            colorAnimation.SetColorParameter("brightColor", brightColor);
            colorAnimation.SetColorParameter("dimColor", dimColor);
            colorBrush.StartAnimation("Color", colorAnimation);
            _colorAnimation = colorAnimation;

            borderElementVisual.Clip = null;

            float borderW = !double.IsNaN(targetBorder.Width) && targetBorder.Width > 0 ? (float)targetBorder.Width : 250f;
            float borderH = !double.IsNaN(targetBorder.Height) && targetBorder.Height > 0 ? (float)targetBorder.Height : 400f;

            var geometry = compositor.CreateRoundedRectangleGeometry();
            geometry.CornerRadius = new Vector2(cornerRadius, cornerRadius);
            geometry.Offset = new Vector2(strokeThickness / 2f, strokeThickness / 2f);
            geometry.Size = new Vector2(Math.Max(0f, borderW - strokeThickness), Math.Max(0f, borderH - strokeThickness));

            var shape = compositor.CreateSpriteShape(geometry);
            shape.StrokeBrush = colorBrush;
            shape.StrokeThickness = strokeThickness;

            var shapeVisual = compositor.CreateShapeVisual();
            shapeVisual.Opacity = 1.0f;
            shapeVisual.Size = new Vector2(borderW, borderH);
            shapeVisual.Shapes.Add(shape);
            _borderVisual = shapeVisual;
            _activeBorderElement = targetBorder;

            ElementCompositionPreview.SetElementChildVisual(targetBorder, shapeVisual);
        }
        catch
        {
            // Ignore composition initialization issues when detached
        }
    }

    private static void ApplyRoundedClip(Border border, double? width, double? height)
    {
        border.SizeChanged -= OnRoundedClipSizeChanged;
        if (border.CornerRadius.Equals(default(CornerRadius)) || (width is > 0 && height is > 0))
        {
            UpdateRoundedClip(border, width ?? 0, height ?? 0);
            return;
        }

        border.SizeChanged += OnRoundedClipSizeChanged;
        UpdateRoundedClip(border, border.ActualWidth, border.ActualHeight);
    }

    private static void OnRoundedClipSizeChanged(object sender, SizeChangedEventArgs e) =>
        UpdateRoundedClip((Border)sender, e.NewSize.Width, e.NewSize.Height);

    private static void UpdateRoundedClip(Border border, double width, double height)
    {
        try
        {
            var visual = ElementCompositionPreview.GetElementVisual(border);
            var radii = border.CornerRadius;
            visual.Clip = null;
            if (width <= 0 || height <= 0 || radii.Equals(default(CornerRadius)))
                return;

            var compositor = visual.Compositor;
            if (radii.TopLeft == radii.TopRight && radii.TopLeft == radii.BottomRight && radii.TopLeft == radii.BottomLeft)
            {
                var rectangle = compositor.CreateRoundedRectangleGeometry();
                rectangle.Size = new Vector2((float)width, (float)height);
                rectangle.CornerRadius = new Vector2((float)radii.TopLeft);
                visual.Clip = compositor.CreateGeometricClip(rectangle);
                return;
            }

            var outline = CreateRoundedOutline(radii, (float)width, (float)height);
            var geometry = compositor.CreatePathGeometry(new CompositionPath(outline));
            visual.Clip = compositor.CreateGeometricClip(geometry);
        }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine($"Couldn't apply the rounded card clip: {ex.Message}");
        }
    }

    private static CanvasGeometry CreateRoundedOutline(CornerRadius radii, float width, float height)
    {
        // Scale oversized radii together so adjacent corners fit within every edge.
        double horizontalRadius = Math.Max(radii.TopLeft + radii.TopRight, radii.BottomLeft + radii.BottomRight);
        double verticalRadius = Math.Max(radii.TopLeft + radii.BottomLeft, radii.TopRight + radii.BottomRight);
        double scale = Math.Min(1, Math.Min(width / horizontalRadius, height / verticalRadius));
        float topLeft = (float)(radii.TopLeft * scale);
        float topRight = (float)(radii.TopRight * scale);
        float bottomRight = (float)(radii.BottomRight * scale);
        float bottomLeft = (float)(radii.BottomLeft * scale);

        using var path = new CanvasPathBuilder(null);
        path.BeginFigure(topLeft, 0);
        path.AddLine(width - topRight, 0);
        AddCorner(path, new Vector2(width, topRight), topRight);
        path.AddLine(width, height - bottomRight);
        AddCorner(path, new Vector2(width - bottomRight, height), bottomRight);
        path.AddLine(bottomLeft, height);
        AddCorner(path, new Vector2(0, height - bottomLeft), bottomLeft);
        path.AddLine(0, topLeft);
        AddCorner(path, new Vector2(topLeft, 0), topLeft);
        path.EndFigure(CanvasFigureLoop.Closed);
        return CanvasGeometry.CreatePath(path);
    }

    private static void AddCorner(CanvasPathBuilder path, Vector2 endPoint, float radius)
    {
        if (radius > 0)
            path.AddArc(endPoint, radius, radius, 0, CanvasSweepDirection.Clockwise, CanvasArcSize.Small);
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
        if (vm is null || !vm.CanToggle) return;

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
        if (!IsContextMenuEnabled)
            return;

        MenuFlyout menu = BuildContextMenu();
        CursorFix.SetEnabled(menu, true);
        menu.ShowAt(CardRoot, e.GetPosition(CardRoot));
        e.Handled = true;
    }

    private MenuFlyout BuildContextMenu()
    {
        MenuFlyout menu = new();
        menu.Items.Add(BuildPreviewMenu());

        var vm = ViewModel;
        if (vm is not null && vm.ShowAddToPresetMenu)
        {
            menu.Items.Add(BuildPresetsMenu(vm));
        }

        if (vm is not null && !IsPreview)
        {
            menu.Items.Add(BuildLinksMenu(vm));
            menu.Items.Add(new MenuFlyoutSeparator());

            var openFolderItem = new MenuFlyoutItem
            {
                Text = "Open folder",
                Icon = new FontIcon { Glyph = "\uE838" }
            };
            openFolderItem.Click += async (_, _) => await OpenModFolderAsync(vm.FolderPath);
            menu.Items.Add(openFolderItem);

            var openSettingsItem = new MenuFlyoutItem
            {
                Text = "Open in Settings",
                Icon = new FontIcon { Glyph = "\uE713" }
            };
            openSettingsItem.Click += (_, _) => OpenInSettings(vm);
            menu.Items.Add(openSettingsItem);
        }

        if (vm is not null && vm.CanRemoveFromPreset)
        {
            menu.Items.Add(new MenuFlyoutSeparator());

            var removeItem = new MenuFlyoutItem
            {
                Text = "Remove from Preset",
                Icon = new FontIcon { Glyph = "\uE74D" }
            };
            removeItem.Click += async (_, _) => await vm.RemoveFromPresetAsync();
            menu.Items.Add(removeItem);
        }

        return menu;
    }

    private MenuFlyoutSubItem BuildLinksMenu(ModCardViewModel card)
    {
        var runtime = App.Services.GetRequiredService<AppRuntimeContext>();
        var menu = new MenuFlyoutSubItem
        {
            Text = "Links",
            Icon = new FontIcon { Glyph = "\uE774" }
        };

        try
        {
            foreach (var link in runtime.FindLinks(card.FolderPath))
            {
                var item = new MenuFlyoutItem
                {
                    Text = link.DisplayName,
                    Icon = new FontIcon { Glyph = "\uE71B" }
                };
                item.Click += async (_, _) => await OpenLinkAsync(link.Url);
                menu.Items.Add(item);
            }
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            menu.Items.Add(new MenuFlyoutItem { Text = "Couldn't read links", IsEnabled = false });
        }

        if (menu.Items.Count > 0)
            menu.Items.Add(new MenuFlyoutSeparator());

        var createItem = new MenuFlyoutItem
        {
            Text = "Create link",
            Icon = new FontIcon { Glyph = "\uE710" }
        };
        createItem.Click += async (_, _) => await CreateLinkAsync(runtime, card.FolderPath);
        menu.Items.Add(createItem);
        return menu;
    }

    private async Task OpenLinkAsync(string url)
    {
        try
        {
            await ModLinkLauncher.OpenAsync(url);
        }
        catch (Exception ex)
        {
            await ShowContextMenuErrorAsync("Couldn't open link", ex.Message);
        }
    }

    private async Task CreateLinkAsync(AppRuntimeContext runtime, string folderPath)
    {
        if (XamlRoot is null)
            return;

        try
        {
            var links = new ModLinksViewModel(runtime, folderPath);
            var modalService = App.Services.GetRequiredService<ModalService>();
            await modalService.ShowAsync(new CreateModLinkModalContent(links.AddLinkForm, modalService.CloseAsync));
        }
        catch (Exception ex)
        {
            await ShowContextMenuErrorAsync("Couldn't create link", ex.Message);
        }
    }

    private async Task ShowContextMenuErrorAsync(string title, string message)
    {
        if (XamlRoot is not { } root)
            return;

        var dialog = new ContentDialog { Title = title, Content = message, CloseButtonText = "OK", XamlRoot = root };
        await dialog.ShowAsync();
    }

    private async Task OpenModFolderAsync(string path)
    {
        try
        {
            if (!Directory.Exists(path))
                throw new DirectoryNotFoundException("The mod folder is no longer available.");

            ExplorerLauncher.OpenFolder(path);
        }
        catch (Exception ex)
        {
            await ShowContextMenuErrorAsync("Couldn't open the mod folder", ex.Message);
        }
    }

    private static void OpenInSettings(ModCardViewModel card)
    {
        var runtime = App.Services.GetRequiredService<AppRuntimeContext>();
        if (runtime.CurrentGameProfile is not { } profile)
            return;

        var mods = runtime.CurrentParsedMods;
        ParsedMod? parsed = card.Model.Mod;
        if (!mods.Contains(parsed))
        {
            string path = Path.GetFullPath(parsed.FolderPath);
            parsed = mods.FirstOrDefault(mod =>
                string.Equals(Path.GetFullPath(mod.FolderPath), path, StringComparison.OrdinalIgnoreCase));
        }

        if (parsed is null || runtime.ResolveMod(parsed, profile) is not { } resolved)
            return;

        string? icon = resolved is { NamespaceDefinition: { } ns, SectionDefinition: { } section }
            ? GameProfileAssets.GetSectionIconPath(ns.NamespaceFolderPath, section.Key)
            : null;
        var mod = new ModListItemViewModel(resolved, icon);
        var navigation = App.Services.GetRequiredService<AppNavigationService>();
        navigation.UpdatePresentation(AppRoute.GameProfileDetails, presentation => presentation.Label = profile.Settings.DisplayName);
        navigation.UpdatePresentation(AppRoute.ModDetails, presentation => presentation.Label = mod.Name);
        navigation.NavigateTo(AppRoute.ModDetails, new NavigationContext
        {
            GameProfileId = profile.Settings.ProfileId,
            GameDisplayName = profile.Settings.DisplayName,
            Mod = mod,
            KnownModNamespaces = mods.Select(item => item.NamespaceRoutingKeyword)
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .ToArray(),
            ModsList = new ModsListState()
        });
    }

    private MenuFlyoutSubItem BuildPresetsMenu(ModCardViewModel vm)
    {
        MenuFlyoutSubItem presetsMenu = new()
        {
            Text = "Presets",
            Icon = (PathIcon)((DataTemplate)Resources["PresetsMenuIconTemplate"]).LoadContent()
        };

        var presets = vm.GetContextMenuPresets();
        foreach (var preset in presets)
        {
            var item = new MenuFlyoutItem { Text = preset.Name };
            if (vm.IsInPreset(preset))
            {
                item.Icon = new FontIcon { Glyph = "\uE73E" };
                AutomationProperties.SetItemStatus(item, "Contains this mod");
                AutomationProperties.SetHelpText(item, "Remove this mod from the preset");
            }
            else if (vm.GetPresetConflicts(preset).Count > 0)
            {
                item.Icon = new FontIcon { Glyph = "\uE8AB" };
                AutomationProperties.SetHelpText(item, "Replace conflicting mods in this preset");
            }

            item.Click += async (_, _) => await ChangePresetMembershipAsync(vm, preset.Id);
            presetsMenu.Items.Add(item);
        }

        if (presets.Count > 0)
            presetsMenu.Items.Add(new MenuFlyoutSeparator());

        if (vm.GetAvailablePresets().Count > presets.Count)
        {
            var morePresets = new MenuFlyoutItem
            {
                Text = "More presets…",
                Icon = new FontIcon { Glyph = "\uE721" }
            };
            morePresets.Click += async (_, _) => await OpenPresetPickerAsync(vm);
            presetsMenu.Items.Add(morePresets);
        }

        var createNewItem = new MenuFlyoutItem
        {
            Text = "New Preset...",
            Icon = new FontIcon { Glyph = "\uE710" }
        };
        createNewItem.Click += (_, _) =>
        {
            var modalService = App.Services.GetRequiredService<ModalService>();
            _ = modalService.ShowAsync(
                new NameModalContent(
                    title: "New Preset",
                    confirmText: "Create",
                    initialValue: string.Empty,
                    fieldLabel: "Preset name",
                    placeholder: "e.g. Cozy Pack",
                    onConfirm: vm.CreatePresetWithMod,
                    closeModal: modalService.CloseAsync,
                    validateName: vm.GetPresetNameError));
        };
        presetsMenu.Items.Add(createNewItem);

        return presetsMenu;
    }

    private async Task OpenPresetPickerAsync(ModCardViewModel card)
    {
        var modalService = App.Services.GetRequiredService<ModalService>();
        await modalService.ShowAsync(
            new PresetMembershipPicker(card, modalService.CloseAsync),
            closeOnBackdropClick: false,
            closeOnEscape: false);
    }

    private async Task ChangePresetMembershipAsync(ModCardViewModel card, string presetId)
    {
        var preset = card.GetAvailablePresets().FirstOrDefault(
            item => string.Equals(item.Id, presetId, StringComparison.OrdinalIgnoreCase));
        if (preset is null)
            return;

        try
        {
            var conflicts = card.IsInPreset(preset) ? [] : card.GetPresetConflicts(preset);
            if (conflicts.Count > 0)
                ShowReplacePresetConflictModal(card, preset, conflicts);
            else
                card.TogglePresetMembership(preset);
        }
        catch (Exception ex)
        {
            await ShowContextMenuErrorAsync("Couldn't update the preset", ex.Message);
        }
    }

    private static void ShowReplacePresetConflictModal(
        ModCardViewModel vm,
        ModPreset preset,
        IReadOnlyList<ResolvedMod> conflicts)
    {
        string message = conflicts.Count == 1
            ? $"\"{preset.Name}\" already contains \"{conflicts[0].Mod.ModName}\" for {vm.TargetDisplayName}. Replace it with \"{vm.ModName}\"?"
            : $"\"{preset.Name}\" already contains {conflicts.Count} conflicting mods for {vm.TargetDisplayName}. Replace them with \"{vm.ModName}\"?";

        var modalService = App.Services.GetRequiredService<ModalService>();
        _ = modalService.ShowAsync(
            new ConfirmModalContent(
                title: "Replace Conflict in Preset",
                message: message,
                confirmText: "Replace",
                onConfirm: () => vm.ReplaceConflictingModsInPreset(preset),
                closeModal: () => modalService.Close()));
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

        int previewCount = ViewModel?.PreviewImagePaths.Count ?? 0;
        int index = _flipView?.SelectedIndex ?? -1;
        bool canEdit = _previewOperationViewModel is null;
        bool hasCurrentPreview = canEdit && index >= 0 && index < previewCount;

        if (previewCount == 0)
        {
            previewMenu.Items.Add(CreateMenuItem("Paste", PastePreview_Click, canEdit));
            return previewMenu;
        }

        previewMenu.Items.Add(CreateMenuItem("Paste and Replace", PasteAndReplacePreview_Click, hasCurrentPreview));
        previewMenu.Items.Add(CreateMenuItem("Paste Before", PasteBeforePreview_Click, hasCurrentPreview));
        previewMenu.Items.Add(CreateMenuItem("Paste After", PasteAfterPreview_Click, hasCurrentPreview));

        previewMenu.Items.Add(new MenuFlyoutSeparator());
        previewMenu.Items.Add(CreateMenuItem("Move Backward", MovePreviewBackward_Click, hasCurrentPreview && index > 0));
        previewMenu.Items.Add(CreateMenuItem("Move Forward", MovePreviewForward_Click, hasCurrentPreview && index < previewCount - 1));

        previewMenu.Items.Add(new MenuFlyoutSeparator());
        previewMenu.Items.Add(CreateMenuItem("Delete Current", DeleteCurrentPreview_Click, hasCurrentPreview));

        return previewMenu;
    }

    private static MenuFlyoutItem CreateMenuItem(
        string text,
        RoutedEventHandler click,
        bool isEnabled)
    {
        MenuFlyoutItem item = new()
        {
            Text = text,
            IsEnabled = isEnabled
        };

        item.Click += click;

        return item;
    }

    private async void PastePreview_Click(object sender, RoutedEventArgs e)
    {
        var vm = ViewModel;
        string? imagePath = await GetClipboardImagePathAsync();
        if (imagePath is not null && ReferenceEquals(ViewModel, vm))
        {
            await ExecutePreviewOperationAsync(
                (card, _) => card.InsertPreviewImageAsync(card.PreviewImagePaths.Count, imagePath),
                (flipView, previousPaths, paths, _) => FadeInFirstPreviewAsync(flipView, previousPaths, paths),
                allowEmpty: true);
        }
    }

    private async Task FadeInFirstPreviewAsync(
        CustomFlipView flipView,
        IReadOnlyList<string> previousPaths,
        IReadOnlyList<string> imagePaths)
    {
        if (previousPaths.Count != 0 || imagePaths.Count != 1 || !IsLoaded || _flipViewDef?.IsVisible == false)
        {
            flipView.SetImages(imagePaths);
            return;
        }

        int version = _previewPresentationVersion;
        _keepPreviewPlaceholder = true;
        UpdateBindingValues(ViewModel, refreshPreviewImages: false);
        bool isReady = await flipView.PreloadPreviewAsync(imagePaths[0]);
        if (version != _previewPresentationVersion)
            return;

        if (!flipView.HasImages)
            flipView.SetImages(imagePaths);
        if (isReady && IsLoaded)
            await FadePreviewOverPlaceholderAsync(flipView, version);
        else
            CompletePreviewPresentation();
    }

    private async Task FadePreviewOverPlaceholderAsync(CustomFlipView flipView, int version)
    {
        _raisedPreviewLayers = RaisePreviewAbovePlaceholders(flipView);
        try
        {
            await flipView.FadeInSelectedPreviewAsync();
        }
        finally
        {
            if (version == _previewPresentationVersion)
                CompletePreviewPresentation();
        }
    }

    private void RestorePreviewDrawingOrder()
    {
        if (_raisedPreviewLayers is not { } layers)
            return;

        _raisedPreviewLayers = null;
        foreach (var (grid, layer, index) in layers)
        {
            int currentIndex = grid.Children.IndexOf(layer);
            if (currentIndex >= 0 && currentIndex != index)
                grid.Children.Move((uint)currentIndex, (uint)index);
        }
    }

    private List<(Grid Grid, UIElement Layer, int Index)> RaisePreviewAbovePlaceholders(CustomFlipView flipView)
    {
        List<(Grid Grid, UIElement Layer, int Index)> movedLayers = [];
        UIElement previewLayer = flipView;
        while (!ReferenceEquals(previewLayer, ContentRootGrid) &&
               VisualTreeHelper.GetParent(previewLayer) is UIElement parent)
        {
            if (parent is Grid grid)
            {
                int index = grid.Children.IndexOf(previewLayer);
                int top = index;
                foreach (var (element, def) in _conditionalElements)
                {
                    if (def.VisibilityConditions.Contains(CardVisibilityCondition.NoFullyVisibleCardPreview) &&
                        element.Visibility == Visibility.Visible)
                    {
                        top = Math.Max(top, FindGridLayerIndex(grid, element));
                    }
                }

                if (index >= 0 && top > index)
                {
                    grid.Children.Move((uint)index, (uint)top);
                    movedLayers.Add((grid, previewLayer, index));
                }
            }

            previewLayer = parent;
        }

        return movedLayers;
    }

    private static int FindGridLayerIndex(Grid grid, UIElement layer)
    {
        while (VisualTreeHelper.GetParent(layer) is UIElement parent)
        {
            if (ReferenceEquals(parent, grid))
                return grid.Children.IndexOf(layer);

            layer = parent;
        }

        return -1;
    }

    private async void DeleteCurrentPreview_Click(object sender, RoutedEventArgs e) =>
        await ExecutePreviewOperationAsync(
            (vm, index) => vm.DeletePreviewImageAsync(index),
            (flipView, _, paths, index) => flipView.RemoveCurrentAsync(paths, index),
            invalidateRemovedPathsOnly: true);

    private async void MovePreviewBackward_Click(object sender, RoutedEventArgs e) =>
        await MovePreviewAsync(-1);

    private async void MovePreviewForward_Click(object sender, RoutedEventArgs e) =>
        await MovePreviewAsync(1);

    private Task MovePreviewAsync(int offset) =>
        ExecutePreviewOperationAsync(
            (vm, index) => vm.MovePreviewImageAsync(index, index + offset),
            (flipView, previousPaths, paths, index) =>
            {
                flipView.MoveImage(previousPaths, paths, index, index + offset);
                return Task.CompletedTask;
            },
            moveOffset: offset);

    private async void PasteAndReplacePreview_Click(object sender, RoutedEventArgs e)
    {
        var vm = ViewModel;
        string? imagePath = await GetClipboardImagePathAsync();
        if (imagePath is not null && ReferenceEquals(ViewModel, vm))
        {
            await ExecutePreviewOperationAsync(
                (card, index) => card.ReplacePreviewImageAsync(index, imagePath),
                (flipView, previousPaths, paths, index) => flipView.ReplaceImageAsync(previousPaths, paths, index));
        }
    }

    private async void PasteBeforePreview_Click(object sender, RoutedEventArgs e) =>
        await InsertPreviewAsync(before: true);

    private async void PasteAfterPreview_Click(object sender, RoutedEventArgs e) =>
        await InsertPreviewAsync(before: false);

    private async Task InsertPreviewAsync(bool before)
    {
        var vm = ViewModel;
        string? imagePath = await GetClipboardImagePathAsync();
        if (imagePath is null || !ReferenceEquals(ViewModel, vm))
            return;

        await ExecutePreviewOperationAsync(
            (card, index) => card.InsertPreviewImageAsync(before ? index : index + 1, imagePath),
            (flipView, _, paths, index) => flipView.InsertImageAndSlideAsync(paths, before ? index : index + 1));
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

    private async Task ExecutePreviewOperationAsync(
        Func<ModCardViewModel, int, Task<Result>> operation,
        Func<CustomFlipView, IReadOnlyList<string>, IReadOnlyList<string>, int, Task>? present = null,
        bool allowEmpty = false,
        bool invalidateRemovedPathsOnly = false,
        int? moveOffset = null)
    {
        var vm = ViewModel;
        if (vm is null || _previewOperationViewModel is not null)
            return;

        var flipView = _flipView;
        int index = flipView?.SelectedIndex ?? -1;
        var previousPaths = vm.PreviewImagePaths;
        if (!allowEmpty && (index < 0 || index >= previousPaths.Count))
            return;

        var runtime = App.Services.GetRequiredService<AppRuntimeContext>();
        string? profileId = runtime.CurrentGameProfile?.Settings.ProfileId;
        var editedMod = vm.Model.Mod;
        _previewOperationViewModel = vm;
        try
        {
            Result result = await operation(vm, index);
            if (!result.IsSuccess)
            {
                if (ReferenceEquals(ViewModel, vm) && XamlRoot is not null)
                    await ShowPreviewImageErrorDialog(result.ErrorMessage!);
                return;
            }

            string folderPath = editedMod.FolderPath;
            var previewPaths = ModPreviewImages.FindPreviewImages(folderPath);
            var cache = App.Services.GetRequiredService<PreviewImageCacheService>();
            if (moveOffset is not int offset || !cache.TryRemapMove(previousPaths, previewPaths, index, index + offset))
            {
                var changedPaths = invalidateRemovedPathsOnly
                    ? previousPaths.Except(previewPaths, StringComparer.Ordinal)
                    : previousPaths.Concat(previewPaths).Distinct(StringComparer.OrdinalIgnoreCase);
                foreach (string path in changedPaths)
                    cache.Invalidate(path);
            }

            // Rebinding a card can immediately request the bitmap at the edited path.
            vm.UpdatePreviewImagePaths(previewPaths);
            if (profileId is not null)
                runtime.NotifyModPreviewsChanged(new ModPreviewChange(profileId, editedMod, folderPath, previewPaths));

            if (!ReferenceEquals(ViewModel, vm))
                return;

            ResetPreviewPresentation();
            if (present is null || flipView is null || !ReferenceEquals(_flipView, flipView))
            {
                UpdateBindingValues(vm);
                return;
            }

            _boundPreviewPaths = previewPaths;
            await present(flipView, previousPaths, previewPaths, index);

            if (ReferenceEquals(ViewModel, vm))
            {
                UpdateBindingValues(vm, refreshPreviewImages:
                    !ReferenceEquals(_flipView, flipView) || !ReferenceEquals(vm.PreviewImagePaths, previewPaths));
            }
        }
        finally
        {
            _previewOperationViewModel = null;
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
