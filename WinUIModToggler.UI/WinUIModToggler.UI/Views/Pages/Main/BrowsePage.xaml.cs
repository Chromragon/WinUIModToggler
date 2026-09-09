using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Linq;
using System.Reactive;
using System.Reactive.Disposables;
using System.Reactive.Disposables.Fluent;
using System.Reactive.Linq;
using CommunityToolkit.WinUI;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;
using Windows.Foundation;
using Windows.System;
using WinUIModToggler.UI.Extensions;
using WinUIModToggler.UI.Models.Scrolling;
using WinUIModToggler.UIPrimitives.Extensions;
using WinUIModToggler.ViewModels.Mods;

namespace WinUIModToggler.UI.Views.Pages.Main;

public sealed partial class BrowsePage : Page
{
    // ==========================================
    // 📐 Constants & Static Configuration
    // ==========================================
    private static readonly BrowseGridLayout GridLayout = new(
        ItemWidth: 250,
        ItemHeight: 400,
        HorizontalSpacing: 16,
        VerticalSpacing: 16,
        TopMargin: 16);

    // ==========================================
    // ⚙️ State Tracking Fields
    // ==========================================
    private bool _isPointerOverSidebar;

    // Tracks programmatic navigation to prevent sidebar section flicker during section jump animations
    private bool _isSectionNavigating;

    // Tracks the active target offset across continuous key presses or section clicks
    private ScrollDirection? _keyboardScrollDirection;
    private double _targetScrollOffset;

    private bool _isKeyDown;
    private DateTimeOffset _lastScrollStepTime = DateTimeOffset.MinValue;

    private CompositeDisposable? _disposables;
    private CompositeDisposable? _sectionTrackingDisposables;

    // ==========================================
    // 🎨 Bindable Properties & Dependencies
    // ==========================================
    public BrowsePageViewModel ViewModel { get; }

    // ==========================================
    // 🏗️ Constructor & Lifecycle Management
    // ==========================================
    public BrowsePage()
    {
        ViewModel = App.Services.GetRequiredService<BrowsePageViewModel>();

        InitializeComponent();

        Loaded += OnPageLoaded;
        Unloaded += OnPageUnloaded;
    }

    private void OnPageLoaded(object sender, RoutedEventArgs e)
    {
        _disposables = new CompositeDisposable();
        _sectionTrackingDisposables = new CompositeDisposable();

        ModsScrollView.Focus(FocusState.Pointer);

        SectionSearchTextBox.AddHandler(
            UIElement.KeyDownEvent,
            new KeyEventHandler(SectionSearchBox_KeyDown),
            true);

        var sizeChanged = Observable.FromEventPattern<SizeChangedEventHandler, SizeChangedEventArgs>(
            h => ModsScrollView.SizeChanged += h,
            h => ModsScrollView.SizeChanged -= h);

        ViewModel
            .ObserveProperty(x => x.IsCharacterFocusMode)
            .ObserveOnWinUI()
            .Subscribe(isFocusMode =>
            {
                if (isFocusMode)
                {
                    _sectionTrackingDisposables.Dispose();
                    _sectionTrackingDisposables = new CompositeDisposable();
                    return;
                }

                UpdateSectionTracking();

                StartSectionTracking(sizeChanged)
                    .DisposeWith(_sectionTrackingDisposables);
            })
            .DisposeWith(_disposables);

        SetupKeyboardScrollObservable();
        SetupUIEventObservables();
    }

    private void OnPageUnloaded(object sender, RoutedEventArgs e)
    {
        _disposables?.Dispose();
        _sectionTrackingDisposables?.Dispose();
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

        // 2. Main Scroll View Pointer Focus Capture
        Observable.FromEventPattern<PointerEventHandler, PointerRoutedEventArgs>(
                h => ModsScrollView.PointerMoved += h,
                h => ModsScrollView.PointerMoved -= h)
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
               // 1. Interaction / Inertia -> Touch panning, trackpad scroll, inertia
               // 2. Idle -> Scrollbar thumb drag (ViewChanged fires while State stays Idle)
               if (ModsScrollView.State is ScrollingInteractionState.Interaction
                                        or ScrollingInteractionState.Inertia
                                        or ScrollingInteractionState.Idle)
               {
                   _isSectionNavigating = false;
                   // Only reset if we aren't actively driving the animation from our key logic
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

        // 3. KeyDown Events for WASD Stepping
        Observable.FromEventPattern<KeyEventHandler, KeyRoutedEventArgs>(
                h => ModsScrollView.KeyDown += h,
                h => ModsScrollView.KeyDown -= h)
            .Where(_ => FocusManager.GetFocusedElement(XamlRoot) is not (TextBox or AutoSuggestBox))
            .Where(e => e.EventArgs.Key is VirtualKey.W or VirtualKey.S)
            .Select(e =>
            {
                e.EventArgs.Handled = true;
                return e.EventArgs.Key == VirtualKey.W ? ScrollDirection.Up : ScrollDirection.Down;
            })
            .ObserveOnWinUI()
            .Subscribe(ExecuteScrollStep)
            .DisposeWith(_disposables!);

        // 4. KeyUp Events (Flags physical key release)
        Observable.FromEventPattern<KeyEventHandler, KeyRoutedEventArgs>(
                h => ModsScrollView.KeyUp += h,
                h => ModsScrollView.KeyUp -= h)
            .Where(e => e.EventArgs.Key is VirtualKey.W or VirtualKey.S)
            .Subscribe(_ =>
            {
                // _isKeyDown = false;
            })
            .DisposeWith(_disposables!);
    }

    private IDisposable StartSectionTracking(
        IObservable<EventPattern<SizeChangedEventArgs>> sizeChanged)
    {
        // Sample native ViewChanged events to update sidebar selections smoothly
        var viewChangedTracking =
            Observable.FromEventPattern<TypedEventHandler<ScrollView, object>, object>(
                h => ModsScrollView.ViewChanged += h,
                h => ModsScrollView.ViewChanged -= h)
            .Sample(TimeSpan.FromMilliseconds(50))
            .ObserveOnWinUI()
            .Subscribe(_ => UpdateSectionTracking());

        var searchTracking =
            CreateSectionSearchTextStream()
                .Throttle(TimeSpan.FromMilliseconds(100))
                .ObserveOnWinUI()
                .Subscribe(_ =>
                    UpdateSectionTracking(
                        forceSidebarScroll: true,
                        disableAnimation: true));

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
        var target = ViewModel.GetFirstModForCharacter(section.Key);
        if (target is null)
            return;

        var targetOffset = CalculateScrollOffsetForMod(target);
        if (targetOffset is null)
            return;

        // Reset direction tracking before jumping
        _keyboardScrollDirection = null;
        _isSectionNavigating = true;

        ModsScrollView.Focus(FocusState.Pointer);
        ApplyScrollOffset(targetOffset.Value, ScrollingAnimationMode.Enabled);
    }

    private void UpdateSectionTracking(
        bool forceSidebarScroll = false,
        bool disableAnimation = false)
    {
        if (ViewModel.IsCharacterFocusMode || _isSectionNavigating)
            return;

        var mods = ViewModel.Mods
            .Cast<ModCardViewModel>()
            .ToList();

        var result = BrowseSectionTracker.Track(
            mods,
            ModsScrollView.ActualWidth,
            ModsScrollView.ActualHeight,
            ModsScrollView.VerticalOffset,
            GridLayout,
            ViewModel.GetVisibleSectionForCharacter);

        if (!result.HasVisibleSections)
        {
            if (SectionsList.SelectedItems.Count > 0)
                SectionsList.SelectedItems.Clear();
            return;
        }

        bool selectionChanged = UpdateSectionSelection(result.VisibleSections);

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

        SectionsList.SmoothScrollIntoViewWithItemAsync(
            section,
            ScrollItemPlacement.Center,
            disableAnimation: disableAnimation,
            scrollIfVisible: true);
    }

    // ==========================================
    // 📜 Scroll Calculations & Key Stepping
    // ==========================================
    private void ExecuteScrollStep(ScrollDirection direction)
    {
        double actualOffset = ModsScrollView.VerticalOffset;

        // Ignore keyboard step-scrolling while a section jump animation is active
        if (_isSectionNavigating)
        {
            return;
        }

        double baseOffset;
        if (_keyboardScrollDirection != direction)
        {
            _keyboardScrollDirection = direction;
            baseOffset = actualOffset;
        }
        else
        {
            baseOffset = _targetScrollOffset;
        }

        // --- ACCELERATION LIMITER ---
        double currentLeadDistance = Math.Abs(_targetScrollOffset - actualOffset);
        double maxAllowedLead = GridLayout.RowPitch * 1.2;

        if (_keyboardScrollDirection == direction && currentLeadDistance >= maxAllowedLead)
        {
            return;
        }

        double nextOffset = CalculateNextScrollOffset(direction, baseOffset);

        if (nextOffset == _targetScrollOffset)
        {
            return;
        }

        double distance = Math.Abs(nextOffset - baseOffset);
        TimeSpan requiredCooldown = CalculateCooldownForDistance(distance);

        DateTimeOffset now = DateTimeOffset.UtcNow;

        // Apply cooldown throttle ONLY during held OS key-repeats
        if (_isKeyDown && (now - _lastScrollStepTime < requiredCooldown))
        {
            return;
        }

        _isKeyDown = true;
        _lastScrollStepTime = now;
        _targetScrollOffset = nextOffset;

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
        _lastScrollStepTime = DateTimeOffset.MinValue;
        _isKeyDown = false; // Clear held-key status
    }

    private double? CalculateScrollOffsetForMod(ModCardViewModel target)
    {
        int index = ViewModel.Mods.IndexOf(target);
        if (index < 0 || ModsScrollView.ActualWidth <= 0)
            return null;

        int columns = GridLayout.CalculateColumns(ModsScrollView.ActualWidth);
        return GridLayout.GetOffsetForIndex(index, columns, ModsScrollView.ScrollableHeight);
    }

    private double CalculateNextScrollOffset(
        ScrollDirection direction,
        double currentBaseOffset)
    {
        return GridLayout.CalculateNextScrollOffset(
            direction,
            currentBaseOffset,
            ModsScrollView.ActualWidth,
            ModsScrollView.ActualHeight,
            ModsScrollView.ScrollableHeight,
            ViewModel.Mods.Count);
    }

    private static TimeSpan CalculateCooldownForDistance(double distance)
    {
        const double msPerPixel = 1.0;
        const double minMs = 1.0;
        const double maxMs = 500.0;

        double totalMs = distance * msPerPixel;
        double clampedMs = Math.Clamp(totalMs, minMs, maxMs);

        return TimeSpan.FromMilliseconds(clampedMs);
    }

    // ==========================================
    // 🛠️ Specialized Control Handlers
    // ==========================================
    private void SectionSearchBox_KeyDown(object sender, KeyRoutedEventArgs e)
    {
        if (e.Key is VirtualKey.Enter or VirtualKey.Escape)
        {
            ModsScrollView.Focus(FocusState.Pointer);
            e.Handled = true;
        }
    }
}