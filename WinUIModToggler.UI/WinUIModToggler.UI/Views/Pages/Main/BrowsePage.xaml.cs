using CommunityToolkit.WinUI;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Controls.Primitives;
using Microsoft.UI.Xaml.Input;
using Microsoft.UI.Xaml.Media;
using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Linq;
using System.Reactive;
using System.Reactive.Disposables;
using System.Reactive.Disposables.Fluent;
using System.Reactive.Linq;
using System.Threading;
using System.Threading.Tasks;
using Windows.Foundation;
using Windows.System;
using WinUIModToggler.AppRuntime.Models;
using WinUIModToggler.UI.Extensions;
using WinUIModToggler.UI.Models.Scrolling;
using WinUIModToggler.UI.Services;
using WinUIModToggler.UI.Views.Controls.ModBrowsing;
using WinUIModToggler.UIPrimitives.Extensions;
using WinUIModToggler.ViewModels.Mods;

namespace WinUIModToggler.UI.Views.Pages.Main;

public sealed partial class BrowsePage : Page
{
    // ==========================================
    // 📐 Dynamic Layout Configuration
    // ==========================================
    private BrowseGridLayout _gridLayout = new(
        ItemWidth: 250,
        ItemHeight: 400,
        HorizontalSpacing: 16,
        VerticalSpacing: 16,
        TopMargin: 16);

    // ==========================================
    // ⚙️ State Tracking Fields
    // ==========================================
    private bool _isPointerOverSidebar;
    private bool _userScrolledSidebar;
    private bool _isProgrammaticSidebarScroll;

    // Tracks programmatic navigation to prevent sidebar section flicker during section jump animations
    private bool _isSectionNavigating;
    private SerialDisposable? _distantScrollSubscription;

    private const int DistantScrollJumpDelayMs = 150;
    private const double DistantScrollInitialViewportMultiplier = 4.0;
    private const double DistantScrollApproachViewportMultiplier = 4.0;
    private const double DistantScrollThresholdViewportMultiplier = 8.0;

    private const double FullRowCooldownMs = 500.0;

    // Tracks the active target offset across discrete key steps or section clicks
    private ScrollDirection? _keyboardScrollDirection;
    private double _targetScrollOffset;
    private DateTimeOffset _lastScrollStepTime = DateTimeOffset.MinValue;
    private TimeSpan _scrollStepCooldown = TimeSpan.Zero;

    private CompositeDisposable? _disposables;
    private CompositeDisposable? _sectionTrackingDisposables;

    // ==========================================
    // 🎨 Bindable Properties & Dependencies
    // ==========================================
    public BrowsePageViewModel ViewModel { get; }
    private readonly ModalService _modalService;
    private readonly ModCardExitOverlay _cardExits;

    // ==========================================
    // 🏗️ Constructor & Lifecycle Management
    // ==========================================
    public BrowsePage()
    {
        ViewModel = App.Services.GetRequiredService<BrowsePageViewModel>();
        _modalService = App.Services.GetRequiredService<ModalService>();

        InitializeComponent();

        _cardExits = new ModCardExitOverlay(ModsRepeater, ModCardExits);
        var transitionProvider = new ModCardTransitionProvider(
            animateResetRemovals: true, exitOverlay: _cardExits, scrollView: ModsScrollView);
        ModsRepeater.ItemTransitionProvider = transitionProvider;
        ModsRepeater.EffectiveViewportChanged += (_, args) => transitionProvider.Viewport = args.EffectiveViewport;
        ModsRepeater.ElementClearing += ModCard.OnRepeaterElementClearing;
        Loaded += OnPageLoaded;
        Unloaded += OnPageUnloaded;
    }

    private void OnPageLoaded(object sender, RoutedEventArgs e)
    {
        _disposables = new CompositeDisposable();
        _sectionTrackingDisposables = new CompositeDisposable();
        _distantScrollSubscription = new SerialDisposable().DisposeWith(_disposables);

        ModsScrollView.Focus(FocusState.Pointer);

        Observable.FromEventPattern<KeyEventHandler, KeyRoutedEventArgs>(
            h => SectionSearchTextBox.AddHandler(UIElement.KeyDownEvent, h, handledEventsToo: true),
            h => SectionSearchTextBox.RemoveHandler(UIElement.KeyDownEvent, h))
        .Where(x => x.EventArgs.Key is VirtualKey.Enter or VirtualKey.Escape)
        .Subscribe(x =>
        {
            ModsScrollView.Focus(FocusState.Pointer);
            x.EventArgs.Handled = true;
        })
        .DisposeWith(_disposables);

        // Observe CurrentCardTheme on the ViewModel
        ViewModel
            .ObserveProperty(x => x.CurrentCardTheme)
            .Where(theme => theme is not null)
            .Subscribe(ApplyCardThemeToLayout)
            .DisposeWith(_disposables);

        ViewModel.BrowseContentRefreshed
            .ObserveOnWinUI()
            .Subscribe(_ => HandleBrowseContentRefreshed())
            .DisposeWith(_disposables);

        ViewModel.BeforeNarrowingMods = ScrollToTopBeforeNarrowingAsync;

        ViewModel.ModFiltersApplying
            .Subscribe(_ => _cardExits.CaptureVisibleCards(ModsScrollView.VerticalOffset))
            .DisposeWith(_disposables);

        ViewModel.ModFiltersApplied
            .ObserveOnWinUI()
            .Subscribe(_ => HandleFiltersChanged())
            .DisposeWith(_disposables);

        ViewModel
            .ObserveProperty(x => x.BrowseMode)
            .ObserveOnWinUI()
            .Subscribe(mode =>
            {
                if (mode == BrowseMode.Focused)
                {
                    StopSectionTracking();
                    return;
                }

                StartSectionTracking()
                    .DisposeWith(_sectionTrackingDisposables);
            })
            .DisposeWith(_disposables);

        SetupKeyboardScrollObservable();
        SetupUIEventObservables();
    }

    private void StopSectionTracking()
    {
        SectionsList.SelectedItems.Clear();

        _sectionTrackingDisposables?.Dispose();
        _sectionTrackingDisposables = new CompositeDisposable();
    }

    private void HandleBrowseContentRefreshed()
    {
        if (ViewModel.BrowseMode == BrowseMode.Focused)
        {
            ResetModsScrollPosition();
            return;
        }      

        if (ViewModel.BrowseMode == BrowseMode.Tracking)
        {
            StopSectionTracking();

            ResetModsScrollPosition();

            UpdateSectionTracking(
                forceSidebarScroll: false,
                disableAnimation: true,
                disableScrolling: true);

            _sectionTrackingDisposables = new CompositeDisposable();

            StartSectionTracking()
                .DisposeWith(_sectionTrackingDisposables);
        }
    }

    private void HandleFiltersChanged()
    {
        CancelDistantSectionJump();
        _isSectionNavigating = false;
        UpdateSectionTracking(disableScrolling: true);
    }

    private async Task ScrollToTopBeforeNarrowingAsync(CancellationToken cancellationToken)
    {
        if (!IsLoaded || ModsScrollView.VerticalOffset <= 0.5)
            return;

        CancelDistantSectionJump();
        _isSectionNavigating = false;

        // ScrollTo queues a view change even with scrolling animation disabled.
        // Wait for a frame with the first card laid out in the top viewport.
        var atTop = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        CompositionTarget.Rendering += OnRendering;
        try
        {
            int scrollId = ModsScrollView.ScrollTo(0, 0,
                new ScrollingScrollOptions(ScrollingAnimationMode.Disabled, ScrollingSnapPointsMode.Ignore));
            if (scrollId >= 0)
                await atTop.Task.WaitAsync(TimeSpan.FromMilliseconds(250), cancellationToken);
        }
        catch (TimeoutException)
        {
            // Apply the filters even if the scroll request could not reach the top.
        }
        finally
        {
            CompositionTarget.Rendering -= OnRendering;
        }

        void OnRendering(object? sender, object args)
        {
            if (!IsLoaded || (ModsScrollView.VerticalOffset <= 0.5 &&
                ModsRepeater.TryGetElement(0) is ModCard firstCard &&
                ModsRepeater.ItemTransitionProvider is ModCardTransitionProvider { Viewport: { } viewport } &&
                ModCardTransitionProvider.Overlaps(viewport, LayoutInformation.GetLayoutSlot(firstCard))))
            {
                atTop.TrySetResult();
            }
        }
    }

    private void ResetModsScrollPosition()
    {
        CancelDistantSectionJump();
        _isSectionNavigating = false;

        ModsScrollView.ScrollTo(
            horizontalOffset: 0,
            verticalOffset: 0,
            options: new ScrollingScrollOptions(
                ScrollingAnimationMode.Disabled));
    }

    private void OnPageUnloaded(object sender, RoutedEventArgs e)
    {
        if (ViewModel.BeforeNarrowingMods == ScrollToTopBeforeNarrowingAsync)
            ViewModel.BeforeNarrowingMods = null;

        _cardExits.Reset();
        ModsRepeater.ItemsSource = null;
        CancelDistantSectionJump();
        _disposables?.Dispose();
        _sectionTrackingDisposables?.Dispose();
    }

    private void ApplyCardThemeToLayout(CardTheme style)
    {
        var root = style.Root;
        var margin = root.GridMargin ?? new CardSpacingThickness(16);
        double leftMargin = Math.Max(0, margin.Left);
        double topMargin = Math.Max(0, margin.Top);
        double rightMargin = Math.Max(0, margin.Right);
        double bottomMargin = Math.Max(0, margin.Bottom);

        double width = root.Width ?? 250;
        double height = root.Height ?? 400;
        double colSpacing = Math.Max(0, root.GridColumnSpacing);
        double rowSpacing = Math.Max(0, root.GridRowSpacing);

        // 1. Update internal Grid Layout specs used for scroll & index math
        _gridLayout = new BrowseGridLayout(
            ItemWidth: width,
            ItemHeight: height,
            HorizontalSpacing: colSpacing,
            VerticalSpacing: rowSpacing,
            TopMargin: topMargin,
            HorizontalMargin: leftMargin + rightMargin);

        ModsRepeater.Margin = new Thickness(leftMargin, topMargin, rightMargin, bottomMargin);

        // 2. Update ItemsRepeater's UniformGridLayout
        if (ModsRepeater.Layout is UniformGridLayout gridLayout)
        {
            gridLayout.MinItemWidth = width;
            gridLayout.MinItemHeight = height;
            gridLayout.MinColumnSpacing = colSpacing;
            gridLayout.MinRowSpacing = rowSpacing;
            gridLayout.ItemsJustification = root.GridItemsJustification switch
            {
                CardGridItemsJustification.Start => UniformGridLayoutItemsJustification.Start,
                CardGridItemsJustification.End => UniformGridLayoutItemsJustification.End,
                CardGridItemsJustification.SpaceAround => UniformGridLayoutItemsJustification.SpaceAround,
                CardGridItemsJustification.SpaceBetween => UniformGridLayoutItemsJustification.SpaceBetween,
                CardGridItemsJustification.SpaceEvenly => UniformGridLayoutItemsJustification.SpaceEvenly,
                _ => UniformGridLayoutItemsJustification.Center
            };
        }

        UpdateSectionTracking();
    }

    // ==========================================
    // ⚡ Rx Event Pipelines & Subscriptions
    // ==========================================
    private void SetupUIEventObservables()
    {
        // 1. Sidebar Pointer Tracking
        Observable.FromEventPattern<PointerEventHandler, PointerRoutedEventArgs>(
                h => SectionsList.PointerEntered += h,
                h => SectionsList.PointerEntered -= h)
            .Subscribe(_ =>
            {
                _isPointerOverSidebar = true;
                ScrollViewer.SetVerticalScrollBarVisibility(SectionsList, ScrollBarVisibility.Visible);
            })
            .DisposeWith(_disposables!);

        Observable.FromEventPattern<PointerEventHandler, PointerRoutedEventArgs>(
                h => SectionsList.PointerExited += h,
                h => SectionsList.PointerExited -= h)
            .Subscribe(_ => _isPointerOverSidebar = false)
            .DisposeWith(_disposables!);

        // Sidebar user scroll detection (mouse wheel & thumb drag)
        Observable.FromEventPattern<PointerEventHandler, PointerRoutedEventArgs>(
                h => Sidebar.AddHandler(UIElement.PointerWheelChangedEvent, h, handledEventsToo: true),
                h => Sidebar.RemoveHandler(UIElement.PointerWheelChangedEvent, h))
            .Subscribe(_ =>
            {
                _userScrolledSidebar = true;
            })
            .DisposeWith(_disposables!);

        Observable.FromEventPattern<RoutedEventHandler, RoutedEventArgs>(
                h => SectionsList.Loaded += h,
                h => SectionsList.Loaded -= h)
            .Select(_ => Unit.Default)
            .StartWith(Unit.Default)
            .Select(_ => FindDescendant<ScrollViewer>(SectionsList))
            .WhereNotNull()
            .DistinctUntilChanged()
            .Select(scrollViewer =>
                Observable.FromEventPattern<EventHandler<ScrollViewerViewChangedEventArgs>, ScrollViewerViewChangedEventArgs>(
                    h => scrollViewer.ViewChanged += h,
                    h => scrollViewer.ViewChanged -= h))
            .Switch()
            .Where(_ => !_isProgrammaticSidebarScroll)
            .Subscribe(_ =>
            {
                _userScrolledSidebar = true;
            })
            .DisposeWith(_disposables!);

        // 2. Main Scroll View Pointer Focus Capture
        // Only capture focus while the window is active; otherwise, pointer-driven
        // focus changes can interfere with title-bar appearance restoration.
        Observable.FromEventPattern<PointerEventHandler, PointerRoutedEventArgs>(
        h => ModsScrollView.PointerMoved += h,
        h => ModsScrollView.PointerMoved -= h)
            .WithLatestFrom(
                App.MainWindow.IsActive,
                (_, isWindowActive) => isWindowActive)
            .Where(isWindowActive => isWindowActive)
            .Where(_ => FocusManager.GetFocusedElement(XamlRoot) is not (TextBox or AutoSuggestBox))
            .Where(_ => ModsScrollView.FocusState == FocusState.Unfocused)
            .Subscribe(_ => ModsScrollView.Focus(FocusState.Pointer))
            .DisposeWith(_disposables!);

        // 3. Search Box Unfocus Clear
        Observable.FromEventPattern<EventHandler, EventArgs>(
                h => SectionSearchTextBox.ClearedWhileUnfocused += h,
                h => SectionSearchTextBox.ClearedWhileUnfocused -= h)
            .Subscribe(_ => ModsScrollView.Focus(FocusState.Pointer))
            .DisposeWith(_disposables!);

        // 4. Section List Item Click Jump Navigation
        Observable.FromEventPattern<ItemClickEventHandler, ItemClickEventArgs>(
                h => SectionsList.ItemClick += h,
                h => SectionsList.ItemClick -= h)
            .Select(e => e.EventArgs.ClickedItem as BrowseSectionViewModel)
            .WhereNotNull()
            .Subscribe(OnSectionClicked)
            .DisposeWith(_disposables!);

        // 5. Filters Button Modal Trigger
        Observable.FromEventPattern<RoutedEventHandler, RoutedEventArgs>(
                h => FiltersButton.Click += h,
                h => FiltersButton.Click -= h)
            .Subscribe(_ => OpenFiltersModal())
            .DisposeWith(_disposables!);
    }

    private void OpenFiltersModal()
    {
        if (!ViewModel.Filters.HasDimensionFilters)
            return;

        _ = _modalService.ShowAsync(
            new BrowseFiltersModalContent(ViewModel.Filters, _modalService.Close));
    }

    private void SetupKeyboardScrollObservable()
    {
        // 1. Monitor ViewChanged for manual interaction / scrollbar thumb drags
        Observable.FromEventPattern<TypedEventHandler<ScrollView, object>, object>(
               h => ModsScrollView.ViewChanged += h,
               h => ModsScrollView.ViewChanged -= h)
           .ObserveOnWinUI()
           .Subscribe(_ =>
           {
               if (ModsScrollView.State is ScrollingInteractionState.Interaction
                                       or ScrollingInteractionState.Inertia)
               {
                   CancelDistantSectionJump();
                   _userScrolledSidebar = false;
                   _isSectionNavigating = false;
                   ResetKeyboardScrollState();
               }
               else if (ModsScrollView.State is ScrollingInteractionState.Idle)
               {
                   _isSectionNavigating = false;
                   ResetKeyboardScrollState();
               }
           })
           .DisposeWith(_disposables!);

        // 2. Monitor StateChanged for animation completions
        Observable.FromEventPattern<TypedEventHandler<ScrollView, object>, object>(
                h => ModsScrollView.StateChanged += h,
                h => ModsScrollView.StateChanged -= h)
            .ObserveOnWinUI()
            .Subscribe(_ =>
            {
                if (ModsScrollView.State == ScrollingInteractionState.Idle)
                {
                    if (_isSectionNavigating)
                    {
                        _isSectionNavigating = false;
                        UpdateSectionTracking();
                    }

                    ResetKeyboardScrollState();
                }
            })
            .DisposeWith(_disposables!);

        // 3. KeyDown Events for Discrete W/S Stepping (ignores OS key-repeat)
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

    private IDisposable StartSectionTracking()
    {
        var sizeChanged = Observable.FromEventPattern<SizeChangedEventHandler, SizeChangedEventArgs>(
            h => ModsScrollView.SizeChanged += h,
            h => ModsScrollView.SizeChanged -= h);

        var viewChangedTracking =
            Observable.FromEventPattern<TypedEventHandler<ScrollView, object>, object>(
                h => ModsScrollView.ViewChanged += h,
                h => ModsScrollView.ViewChanged -= h)
            .Sample(TimeSpan.FromMilliseconds(50))
            .ObserveOnWinUI()
            .Subscribe(_ => 
                UpdateSectionTracking());

        var searchTracking =
            CreateSectionSearchTextStream()
                .Throttle(TimeSpan.FromMilliseconds(100))
                .ObserveOnWinUI()
                .Subscribe(_ =>
                {
                    _userScrolledSidebar = false;
                    UpdateSectionTracking(
                        forceSidebarScroll: true,
                        disableAnimation: true);
                });

        var resizeTracking =
            sizeChanged
                .Throttle(TimeSpan.FromMilliseconds(100))
                .ObserveOnWinUI()
                .Subscribe(_ =>
                    UpdateSectionTracking(
                        forceSidebarScroll: true,
                        disableAnimation: false));

        return new CompositeDisposable(
            viewChangedTracking,
            searchTracking,
            resizeTracking);
    }

    private IObservable<string?> CreateSectionSearchTextStream()
    {
        return Observable
            .FromEventPattern<PropertyChangedEventHandler, PropertyChangedEventArgs>(
                handler => ViewModel.PropertyChanged += handler,
                handler => ViewModel.PropertyChanged -= handler)
            .Where(x => x.EventArgs.PropertyName == nameof(ViewModel.SectionSearchText))
            .Select(_ => ViewModel.SectionSearchText)
            .Pairwise()
            .Where(pair => pair.Current?.Length < pair.Previous?.Length)
            .Select(pair => pair.Current);
    }

    // ==========================================
    // 📌 Section Tracking & Sidebar Synchronization
    // ==========================================
    private void OnSectionClicked(BrowseSectionViewModel section)
    {
        if (ViewModel.BrowseMode == BrowseMode.Focused)
        {
            ViewModel.SetFocusedSection(section.Key);
            return;
        }

        var target = ViewModel.GetFirstModForSection(section.Key);
        if (target is null)
            return;

        var targetOffset = CalculateScrollOffsetForMod(target);
        if (targetOffset is null)
            return;

        CancelDistantSectionJump();

        _keyboardScrollDirection = null;
        _userScrolledSidebar = false;
        ModsScrollView.Focus(FocusState.Pointer);

        double currentOffset = ModsScrollView.VerticalOffset;
        double destinationOffset = targetOffset.Value;
        double distantThreshold = ModsScrollView.ActualHeight * DistantScrollThresholdViewportMultiplier;
        double distance = Math.Abs(destinationOffset - currentOffset);

        _isSectionNavigating = true;

        if (distance > distantThreshold)
        {
            StartDistantSectionScroll(destinationOffset);
        }
        else
        {
            ApplyScrollOffset(destinationOffset, ScrollingAnimationMode.Enabled);
        }
    }

    private void StartDistantSectionScroll(double targetOffset)
    {
        double startOffset = ModsScrollView.VerticalOffset;
        double viewportHeight = ModsScrollView.ActualHeight;
        double direction = Math.Sign(targetOffset - startOffset);

        double phase1TargetOffset = Math.Clamp(
            startOffset + direction * viewportHeight * DistantScrollInitialViewportMultiplier,
            0,
            ModsScrollView.ScrollableHeight);

        double jumpOffset = Math.Clamp(
            targetOffset - direction * viewportHeight * DistantScrollApproachViewportMultiplier,
            0,
            ModsScrollView.ScrollableHeight);

        // Phase 1: Start animated scroll a fixed number of viewports toward target
        ApplyScrollOffset(phase1TargetOffset, ScrollingAnimationMode.Enabled);

        if (_distantScrollSubscription is null)
            return;

        _distantScrollSubscription.Disposable = Observable
            .Timer(TimeSpan.FromMilliseconds(DistantScrollJumpDelayMs))
            .ObserveOnWinUI()
            .Where(_ => IsLoaded)
            .Subscribe(_ =>
            {
                // Phase 2 & 3: Snap closer without animation, then animate to target
                ApplyScrollOffset(jumpOffset, ScrollingAnimationMode.Disabled);
                ApplyScrollOffset(targetOffset, ScrollingAnimationMode.Enabled);
            });
    }

    private void CancelDistantSectionJump()
    {
        if (_distantScrollSubscription is not null)
        {
            _distantScrollSubscription.Disposable = null;
        }
    }

    private void UpdateSectionTracking(
        bool forceSidebarScroll = false,
        bool disableAnimation = false,
        bool disableScrolling = false)
    {
        if (ViewModel.BrowseMode == BrowseMode.Focused || _isSectionNavigating)
            return;

        var mods = ViewModel.Mods
            .Cast<ModCardViewModel>()
            .ToList();

        var result = BrowseSectionTracker.Track(
            mods,
            ModsScrollView.ActualWidth,
            ModsScrollView.ActualHeight,
            ModsScrollView.VerticalOffset,
            _gridLayout,
            ViewModel.GetVisibleSectionByKey);

        if (!result.HasVisibleSections)
        {
            if (SectionsList.SelectedItems.Count > 0)
                SectionsList.SelectedItems.Clear();
            return;
        }

        bool selectionChanged = UpdateSectionSelection(result.VisibleSections);

        if (disableScrolling || _userScrolledSidebar)
        {
            return;
        }

        if ((selectionChanged || forceSidebarScroll) && result.FirstVisibleSection is not null)
        {
            ScrollTrackedSectionIntoView(
                result.FirstVisibleSection,
                disableAnimation);
        }
    }

    private bool UpdateSectionSelection(IReadOnlySet<BrowseSectionViewModel> visibleSections)
    {
        bool changed = SectionsList.SelectedItems.Count != visibleSections.Count ||
                       SectionsList.SelectedItems
                           .Cast<BrowseSectionViewModel>()
                           .Any(section => !visibleSections.Contains(section));

        if (!changed)
            return false;

        SectionsList.SelectedItems.Clear();
        foreach (var section in visibleSections)
        {
            SectionsList.SelectedItems.Add(section);
        }

        return true;
    }

    private void ScrollTrackedSectionIntoView(
        BrowseSectionViewModel section,
        bool disableAnimation)
    {
        if (!_isPointerOverSidebar)
        {
            ScrollViewer.SetVerticalScrollBarVisibility(
                SectionsList,
                ScrollBarVisibility.Hidden);
        }

        _isProgrammaticSidebarScroll = true;
        var scrollTask = SectionsList.SmoothScrollIntoViewWithItemAsync(
            section,
            ScrollItemPlacement.Center,
            disableAnimation: disableAnimation,
            scrollIfVisible: true);

        if (scrollTask != null)
        {
            scrollTask.ContinueWith(_ =>
            {
                DispatcherQueue.TryEnqueue(() =>
                {
                    _isProgrammaticSidebarScroll = false;
                });
            });
        }
        else
        {
            _isProgrammaticSidebarScroll = false;
        }
    }

    // ==========================================
    // 📜 Scroll Calculations & Key Stepping
    // ==========================================
    private void ExecuteScrollStep(ScrollDirection direction)
    {
        if (_isSectionNavigating)
        {
            return;
        }

        DateTimeOffset now = DateTimeOffset.UtcNow;
        if (now - _lastScrollStepTime < _scrollStepCooldown)
        {
            return;
        }

        _userScrolledSidebar = false;
        double actualOffset = ModsScrollView.VerticalOffset;
        double baseOffset = _keyboardScrollDirection == direction
            ? _targetScrollOffset
            : actualOffset;

        double nextOffset = CalculateNextScrollOffset(direction, baseOffset);
        double distance = Math.Abs(nextOffset - baseOffset);
        if (distance < 0.5)
        {
            return;
        }

        _keyboardScrollDirection = direction;
        _lastScrollStepTime = now;
        _scrollStepCooldown = CalculateCooldownForDistance(distance);

        ApplyScrollOffset(nextOffset, ScrollingAnimationMode.Enabled);
    }

    private void ApplyScrollOffset(double offset, ScrollingAnimationMode animationMode = ScrollingAnimationMode.Enabled)
    {
        _targetScrollOffset = offset;

        ModsScrollView.ScrollTo(
            0,
            offset,
            new ScrollingScrollOptions(
                animationMode,
                ScrollingSnapPointsMode.Ignore));
    }

    private void ResetKeyboardScrollState()
    {
        _keyboardScrollDirection = null;
        _targetScrollOffset = ModsScrollView.VerticalOffset;
    }

    private double? CalculateScrollOffsetForMod(ModCardViewModel target)
    {
        int index = ViewModel.Mods.IndexOf(target);
        if (index < 0 || ModsScrollView.ActualWidth <= 0)
            return null;

        int columns = _gridLayout.CalculateColumns(ModsScrollView.ActualWidth);
        return _gridLayout.GetOffsetForIndex(index, columns, ModsScrollView.ScrollableHeight);
    }

    private double CalculateNextScrollOffset(
        ScrollDirection direction,
        double currentBaseOffset)
    {
        return _gridLayout.CalculateNextScrollOffset(
            direction,
            currentBaseOffset,
            ModsScrollView.ActualWidth,
            ModsScrollView.ActualHeight,
            ModsScrollView.ScrollableHeight,
            ViewModel.Mods.Count);
    }

    private TimeSpan CalculateCooldownForDistance(double distance)
    {
        const double minMs = 50.0;

        double rowPitch = _gridLayout.RowPitch;
        double ratio = rowPitch > 0 ? distance / rowPitch : 1.0;
        double clampedMs = Math.Clamp(ratio * FullRowCooldownMs, minMs, FullRowCooldownMs);

        return TimeSpan.FromMilliseconds(clampedMs);
    }

    // ==========================================
    // 🛠️ Visual Tree Helpers
    // ==========================================
    private static T? FindDescendant<T>(DependencyObject parent) where T : DependencyObject
    {
        int count = VisualTreeHelper.GetChildrenCount(parent);
        for (int i = 0; i < count; i++)
        {
            var child = VisualTreeHelper.GetChild(parent, i);
            if (child is T typed) return typed;
            var found = FindDescendant<T>(child);
            if (found != null) return found;
        }
        return null;
    }
}
