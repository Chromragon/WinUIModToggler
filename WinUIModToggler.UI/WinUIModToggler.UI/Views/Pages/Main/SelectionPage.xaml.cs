using Microsoft.Extensions.DependencyInjection;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Media.Animation;
using Microsoft.UI.Xaml.Navigation;
using System;
using System.Reactive;
using System.Reactive.Disposables;
using System.Reactive.Disposables.Fluent;
using System.Reactive.Linq;
using Windows.Foundation;
using Windows.System;
using Windows.UI.ViewManagement;
using WinUIModToggler.AppRuntime.Models;
using WinUIModToggler.UI.Extensions;
using WinUIModToggler.UI.Models.Scrolling;
using WinUIModToggler.UI.Services;
using WinUIModToggler.UIPrimitives.Extensions;
using WinUIModToggler.UI.Views.Controls.ModBrowsing;
using WinUIModToggler.ViewModels.Mods;

namespace WinUIModToggler.UI.Views.Pages.Main;

public sealed partial class SelectionPage : Page
{
    private BrowseGridLayout _gridLayout = new(
        ItemWidth: 250,
        ItemHeight: 400,
        HorizontalSpacing: 16,
        VerticalSpacing: 16,
        TopMargin: 16);

    private const double FullRowCooldownMs = 500.0;

    private ScrollDirection? _keyboardScrollDirection;
    private double _targetScrollOffset;
    private DateTimeOffset _lastScrollStepTime = DateTimeOffset.MinValue;
    private TimeSpan _scrollStepCooldown = TimeSpan.Zero;

    private CompositeDisposable? _disposables;
    private readonly ModGridScrollNavigation _scrollNavigation;
    private readonly ModCardExitOverlay _cardExits;
    private readonly ModGridShadowVisibility _shadowVisibility;
    private readonly ModGridNarrowingTransition _narrowingTransition;
    private readonly ModGridContentTransition _contentTransition;
    private readonly Storyboard _emptySelectionEntrance;
    private EventHandler<object>? _emptySelectionRendering;
    private int _emptySelectionVersion;

    public SelectionPageViewModel ViewModel { get; }

    public SelectionPage()
    {
        ViewModel = App.Services.GetRequiredService<SelectionPageViewModel>();
        InitializeComponent();
        _emptySelectionEntrance = new Storyboard();
        _emptySelectionEntrance.Children.Add(
            ModGridContentTransition.CreateEntranceAnimation(EmptySelectionOffset, TimeSpan.FromMilliseconds(200)));

        _scrollNavigation = new ModGridScrollNavigation(ModsScrollView, ResetKeyboardScrollState);
        _cardExits = new ModCardExitOverlay(ModsRepeater, ModCardExits);
        var transitionProvider = new ModCardTransitionProvider(
            exitOverlay: _cardExits, scrollView: ModsScrollView, raiseArrivalsFromAbove: true);
        _narrowingTransition = new ModGridNarrowingTransition(
            ModsRepeater, ModsScrollView, ModCardExits, _cardExits, transitionProvider,
            animateRetainedCardsSeparately: true);
        _contentTransition = new ModGridContentTransition(
            ModsScrollView, _cardExits, transitionProvider,
            // The grid also shows the empty selection message.
            hasVisibleContent: () => true,
            prepareSwap: _narrowingTransition.Cancel);
        _shadowVisibility = new ModGridShadowVisibility(ModsRepeater, ModsScrollView);
        ModsRepeater.ItemTransitionProvider = transitionProvider;
        ModsRepeater.EffectiveViewportChanged += (_, args) =>
        {
            transitionProvider.Viewport = args.EffectiveViewport;
            _shadowVisibility.UpdateViewport(args.EffectiveViewport);
        };
        ModsRepeater.ElementClearing += ModCard.OnRepeaterElementClearing;
        Loaded += OnPageLoaded;
        Unloaded += OnPageUnloaded;
    }

    protected override void OnNavigatedTo(NavigationEventArgs e)
    {
        base.OnNavigatedTo(e);
        ViewModel.OnPageEntered();
    }

    private void OnPageLoaded(object sender, RoutedEventArgs e)
    {
        _disposables = new CompositeDisposable();
        ModsScrollView.Focus(FocusState.Pointer);

        Observable.FromEventPattern<KeyEventHandler, KeyRoutedEventArgs>(
                h => PresetSearchTextBox.AddHandler(UIElement.KeyDownEvent, h, handledEventsToo: true),
                h => PresetSearchTextBox.RemoveHandler(UIElement.KeyDownEvent, h))
            .Where(x => x.EventArgs.Key is VirtualKey.Enter or VirtualKey.Escape)
            .Subscribe(x =>
            {
                ModsScrollView.Focus(FocusState.Pointer);
                x.EventArgs.Handled = true;
            })
            .DisposeWith(_disposables);

        ViewModel
            .ObserveProperty(x => x.CurrentCardTheme)
            .Where(theme => theme is not null)
            .Subscribe(ApplyCardThemeToLayout)
            .DisposeWith(_disposables);

        ViewModel.ModsFilterRefreshing
            .Where(_ => !_contentTransition.IsApplying)
            .Subscribe(HandleModsFilterRefreshing)
            .DisposeWith(_disposables);

        ViewModel.ContentRefreshed
            .Where(_ => !_contentTransition.IsApplying)
            .ObserveOnWinUI()
            .Subscribe(_ => ResetModsScrollPosition())
            .DisposeWith(_disposables);

        SetupKeyboardScrollObservable();
    }

    internal void AnimateGameProfileChange(Action apply)
    {
        CancelEmptySelectionEntrance();
        _scrollNavigation.Cancel();
        _contentTransition.StartProfileChange(apply, ResetModsScrollPosition);
    }

    private void OnPageUnloaded(object sender, RoutedEventArgs e)
    {
        CancelEmptySelectionEntrance();
        _contentTransition.Cancel();
        _narrowingTransition.Cancel();
        _cardExits.Reset();
        ModsRepeater.ItemsSource = null;
        _disposables?.Dispose();
    }

    private void SetupKeyboardScrollObservable()
    {
        Observable.FromEventPattern<PointerEventHandler, PointerRoutedEventArgs>(
                h => ModsScrollView.PointerMoved += h,
                h => ModsScrollView.PointerMoved -= h)
            .WithLatestFrom(App.MainWindow.IsActive, (_, isWindowActive) => isWindowActive)
            .Where(isWindowActive => isWindowActive)
            .Where(_ => FocusManager.GetFocusedElement(XamlRoot) is not (TextBox or AutoSuggestBox))
            .Where(_ => ModsScrollView.FocusState == FocusState.Unfocused)
            .Subscribe(_ => ModsScrollView.Focus(FocusState.Pointer))
            .DisposeWith(_disposables!);

        Observable.FromEventPattern<TypedEventHandler<ScrollView, object>, object>(
                h => ModsScrollView.ViewChanged += h,
                h => ModsScrollView.ViewChanged -= h)
            .ObserveOnWinUI()
            .Subscribe(_ =>
            {
                if (ModsScrollView.State is ScrollingInteractionState.Interaction or ScrollingInteractionState.Inertia or ScrollingInteractionState.Idle)
                {
                    ResetKeyboardScrollState();
                }
            })
            .DisposeWith(_disposables!);

        Observable.FromEventPattern<KeyEventHandler, KeyRoutedEventArgs>(
                h => ModsScrollView.KeyDown += h,
                h => ModsScrollView.KeyDown -= h)
            .Where(_ => FocusManager.GetFocusedElement(XamlRoot) is not (TextBox or AutoSuggestBox))
            .Where(e => e.EventArgs.Key is VirtualKey.W or VirtualKey.S)
            .Do(e => e.EventArgs.Handled = true)
            .Where(e => !e.EventArgs.KeyStatus.WasKeyDown)
            .Select(e => e.EventArgs.Key == VirtualKey.W ? ScrollDirection.Up : ScrollDirection.Down)
            .ObserveOnWinUI()
            .Subscribe(ExecuteScrollStep)
            .DisposeWith(_disposables!);
    }

    private async void ClearMixButton_Click(object sender, RoutedEventArgs e)
    {
        CancelEmptySelectionEntrance();
        int version = _emptySelectionVersion;
        bool animate = ViewModel.HasMods && new UISettings().AnimationsEnabled;
        if (animate)
        {
            // Hide the message before the collection change can make it visible.
            EmptySelectionMessage.Opacity = 0;
            EmptySelectionOffset.Y = ModGridContentTransition.EntranceSlideDistance;
        }

        try
        {
            await ViewModel.ClearMixAndDisableAllAsync();
        }
        catch
        {
            if (version == _emptySelectionVersion)
                CancelEmptySelectionEntrance();
            throw;
        }

        if (!animate || version != _emptySelectionVersion)
            return;

        if (!ViewModel.IsEmpty || !IsLoaded || _contentTransition.IsProfileChangePending || _contentTransition.IsReplacing)
        {
            CancelEmptySelectionEntrance();
            return;
        }

        WaitForEmptySelectionEntrance();
    }

    private void WaitForEmptySelectionEntrance()
    {
        bool hadLayoutFrame = false;
        bool showedStartingFrame = false;
        _emptySelectionRendering = (_, _) =>
        {
            if (!ViewModel.IsEmpty)
            {
                CancelEmptySelectionEntrance();
                return;
            }

            // The repeater starts its pending removal transitions during rendering.
            if (!hadLayoutFrame)
            {
                hadLayoutFrame = true;
                return;
            }

            if (_narrowingTransition.IsRunning ||
                ModsRepeater.ItemTransitionProvider is ModCardTransitionProvider { IsAnimating: true })
            {
                return;
            }

            // Show a frame at the full offset before the steep part of the easing curve.
            if (!showedStartingFrame)
            {
                EmptySelectionMessage.Opacity = 1;
                showedStartingFrame = true;
                return;
            }

            StopWaitingForEmptySelectionEntrance();
            _emptySelectionEntrance.Begin();
        };
        CompositionTarget.Rendering += _emptySelectionRendering;
    }

    private void CancelEmptySelectionEntrance()
    {
        _emptySelectionVersion++;
        StopWaitingForEmptySelectionEntrance();
        _emptySelectionEntrance.Stop();
        EmptySelectionMessage.Opacity = 1;
        EmptySelectionOffset.Y = 0;
    }

    private void StopWaitingForEmptySelectionEntrance()
    {
        if (_emptySelectionRendering is { } rendering)
        {
            CompositionTarget.Rendering -= rendering;
            _emptySelectionRendering = null;
        }
    }

    private async void RemoveMixLayerButton_Click(object sender, RoutedEventArgs e)
    {
        if (sender is FrameworkElement { Tag: SelectionMixLayerItemViewModel layer })
        {
            await ViewModel.RemoveMixLayerAsync(layer.LayerId);
        }
    }

    private async void MergeOverridePresetButton_Click(object sender, RoutedEventArgs e)
    {
        if (sender is FrameworkElement { Tag: SelectionPresetItemViewModel preset })
        {
            await ViewModel.ApplyPresetAsync(preset.Id, PresetMixMode.MergeOverride);
        }
    }

    private async void MergeFillPresetButton_Click(object sender, RoutedEventArgs e)
    {
        if (sender is FrameworkElement { Tag: SelectionPresetItemViewModel preset })
        {
            await ViewModel.ApplyPresetAsync(preset.Id, PresetMixMode.MergeFill);
        }
    }

    private void ApplyCardThemeToLayout(CardTheme style)
    {
        _gridLayout = CardThemeRecovery.Apply(style, selected =>
        {
            _shadowVisibility.UpdateTheme(selected.Root);
            return ModGridMetrics.Apply(ModsRepeater, selected.Root);
        });
    }

    private void HandleModsFilterRefreshing(bool animateNarrowing)
    {
        if (_contentTransition.IsReplacing)
            _contentTransition.Cancel();

        _scrollNavigation.Cancel();

        if (animateNarrowing && ModsScrollView.VerticalOffset > 0.5)
        {
            ResetKeyboardScrollState();
            if (_narrowingTransition.TryBegin())
                return;
        }

        _narrowingTransition.Cancel();
        _cardExits.CaptureVisibleCards(ModsScrollView.VerticalOffset);
    }

    private void ResetModsScrollPosition()
    {
        _scrollNavigation.Cancel();
        _narrowingTransition.Cancel();
        ResetKeyboardScrollState();
        ModsScrollView.ScrollTo(
            horizontalOffset: 0,
            verticalOffset: 0,
            options: new ScrollingScrollOptions(ScrollingAnimationMode.Disabled));
    }

    private void ExecuteScrollStep(ScrollDirection direction)
    {
        DateTimeOffset now = DateTimeOffset.UtcNow;
        if (now - _lastScrollStepTime < _scrollStepCooldown)
            return;

        double actualOffset = ModsScrollView.VerticalOffset;
        double baseOffset = _keyboardScrollDirection == direction
            ? _targetScrollOffset
            : actualOffset;

        double nextOffset = _gridLayout.CalculateNextScrollOffset(
            direction,
            baseOffset,
            ModsScrollView.ActualWidth,
            ModsScrollView.ActualHeight,
            ModsScrollView.ScrollableHeight,
            ViewModel.Mods.Count);

        double distance = Math.Abs(nextOffset - baseOffset);
        if (distance < 0.5)
            return;

        _keyboardScrollDirection = direction;
        _lastScrollStepTime = now;
        _scrollStepCooldown = CalculateCooldownForDistance(distance);
        _targetScrollOffset = nextOffset;

        _scrollNavigation.ScrollTo(nextOffset, ScrollingAnimationMode.Enabled);
    }

    private void ResetKeyboardScrollState()
    {
        _keyboardScrollDirection = null;
        _targetScrollOffset = ModsScrollView.VerticalOffset;
    }

    private TimeSpan CalculateCooldownForDistance(double distance)
    {
        const double minMs = 50.0;
        double rowPitch = _gridLayout.RowPitch;
        double ratio = rowPitch > 0 ? distance / rowPitch : 1.0;
        double clampedMs = Math.Clamp(ratio * FullRowCooldownMs, minMs, FullRowCooldownMs);
        return TimeSpan.FromMilliseconds(clampedMs);
    }
}
