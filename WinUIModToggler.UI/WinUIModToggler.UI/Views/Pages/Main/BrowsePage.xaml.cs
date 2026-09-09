using CommunityToolkit.WinUI;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;
using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Linq;
using System.Reactive;
using System.Reactive.Disposables;
using System.Reactive.Disposables.Fluent;
using System.Reactive.Linq;
using Windows.Foundation;
using Windows.System;
using WinUIModToggler.UI.Extensions;
using WinUIModToggler.UI.Models.Scrolling;
using WinUIModToggler.UIPrimitives.Extensions;
using WinUIModToggler.ViewModels.Mods;

namespace WinUIModToggler.UI.Views.Pages.Main;

public sealed partial class BrowsePage : Page
{
    private bool _isPointerOverSidebar;

    // Tracks programmatic navigation to prevent sidebar section flicker during section jump animations
    private bool _isSectionNavigating;

    // Tracks the active target offset across continuous key presses or section clicks
    private ScrollDirection? _keyboardScrollDirection;
    private double _targetScrollOffset;

    private CompositeDisposable? _disposables;
    private CompositeDisposable? _sectionTrackingDisposables;
    public BrowsePageViewModel ViewModel { get; }

    private static readonly BrowseGridLayout GridLayout = new(
        ItemWidth: 250,
        ItemHeight: 400,
        HorizontalSpacing: 16,
        VerticalSpacing: 16,
        TopMargin: 16);

    public BrowsePage()
    {
        ViewModel = App.Services.GetRequiredService<BrowsePageViewModel>();

        InitializeComponent();

        Loaded += BrowsePage_Loaded;
        Unloaded += BrowsePage_Unloaded;
    }

    private void BrowsePage_Loaded(object sender, RoutedEventArgs e)
    {
        _disposables = new();
        _sectionTrackingDisposables = new();

        ModsScrollView.Focus(FocusState.Pointer);

        SectionSearchTextBox.AddHandler(
            UIElement.KeyDownEvent,
            new KeyEventHandler(SectionSearchBox_KeyDown),
            true);

        var sizeChanged =
            Observable.FromEventPattern<
                SizeChangedEventHandler,
                SizeChangedEventArgs>(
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
    }

    private void ResetKeyboardScrollState()
    {
        _keyboardScrollDirection = null;
        _targetScrollOffset = ModsScrollView.VerticalOffset;
        _lastScrollStepTime = DateTimeOffset.MinValue;
        _isKeyDown = false; // Clear held-key status
    }

    private void BrowsePage_Unloaded(object sender, RoutedEventArgs e)
    {
        _disposables?.Dispose();
        _sectionTrackingDisposables?.Dispose();
    }

    private IDisposable StartSectionTracking(
        IObservable<EventPattern<SizeChangedEventArgs>> sizeChanged)
    {
        // Sample native ViewChanged events to update sidebar selections smoothly
        var viewChangedTracking =
            Observable.FromEventPattern<
                TypedEventHandler<ScrollView, object>,
                object>(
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
            .Where(pair =>
                pair.Current?.Length < pair.Previous?.Length)
            .Select(pair => pair.Current);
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

    private void SectionsList_ItemClick(object sender, ItemClickEventArgs e)
    {
        if (e.ClickedItem is not BrowseSectionViewModel section)
            return;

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

    private void SectionsList_PointerEntered(object sender, PointerRoutedEventArgs e)
    {
        _isPointerOverSidebar = true;
        ScrollViewer.SetVerticalScrollBarVisibility(SectionsList, ScrollBarVisibility.Visible);
    }

    private void SectionsList_PointerExited(object sender, PointerRoutedEventArgs e)
    {
        _isPointerOverSidebar = false;
    }

    private void SectionSearchTextBox_ClearedWhileUnfocused(object? sender, EventArgs e)
    {
        ModsScrollView.Focus(FocusState.Pointer);
    }

    private void SectionSearchBox_KeyDown(object sender, KeyRoutedEventArgs e)
    {
        if (e.Key is VirtualKey.Enter or VirtualKey.Escape)
        {
            ModsScrollView.Focus(FocusState.Pointer);
            e.Handled = true;
        }
    }

    private void ModsScrollView_PointerMoved(object sender, PointerRoutedEventArgs e)
    {
        if (FocusManager.GetFocusedElement(this.XamlRoot) is TextBox or AutoSuggestBox)
            return;

        if (ModsScrollView.FocusState == FocusState.Unfocused)
        {
            ModsScrollView.Focus(FocusState.Pointer);
        }
    }

    private void SetupKeyboardScrollObservable()
    {
        Observable.FromEventPattern<
                TypedEventHandler<ScrollView, object>,
                object>(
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

        Observable.FromEventPattern<
            TypedEventHandler<ScrollView, object>,
            object>(
            h => ModsScrollView.StateChanged += h,
            h => ModsScrollView.StateChanged -= h)
        .ObserveOnWinUI()
        .Subscribe(_ =>
        {
            if (ModsScrollView.State == ScrollingInteractionState.Idle)
            {
                // Animation finished completely: clear navigation lock and update sidebar tracking
                if (_isSectionNavigating)
                {
                    _isSectionNavigating = false;
                    UpdateSectionTracking();
                }

                ResetKeyboardScrollState();
            }
        })
        .DisposeWith(_disposables!);

        // 2. Stream KeyDown events (ThrottleFirst paces key holding while allowing discrete fast taps)
        Observable.FromEventPattern<KeyEventHandler, KeyRoutedEventArgs>(
            h => ModsScrollView.KeyDown += h,
            h => ModsScrollView.KeyDown -= h)
        .Where(_ => FocusManager.GetFocusedElement(this.XamlRoot) is not (TextBox or AutoSuggestBox))
        .Where(e => e.EventArgs.Key is VirtualKey.W or VirtualKey.S)
        .Select(e =>
        {
            e.EventArgs.Handled = true;
            return e.EventArgs.Key == VirtualKey.W ? ScrollDirection.Up : ScrollDirection.Down;
        })
        .ObserveOnWinUI()
        .Subscribe(direction => ExecuteScrollStep(direction)
        )
        .DisposeWith(_disposables!);

        // Handle KeyUp ONLY to flag that the physical key was released (enables immediate next tap)
        Observable.FromEventPattern<KeyEventHandler, KeyRoutedEventArgs>(
            h => ModsScrollView.KeyUp += h,
            h => ModsScrollView.KeyUp -= h)
        .Where(e => e.EventArgs.Key is VirtualKey.W or VirtualKey.S)
        .Subscribe(_ =>
        {
            //_isKeyDown = false;
        })
        .DisposeWith(_disposables!);
    }

    private bool _isKeyDown;
    private DateTimeOffset _lastScrollStepTime = DateTimeOffset.MinValue;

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

    private static TimeSpan CalculateCooldownForDistance(double distance)
    {
        const double msPerPixel = 1.0;
        const double minMs = 1.0;
        const double maxMs = 500.0;

        double totalMs = (distance * msPerPixel);
        double clampedMs = Math.Clamp(totalMs, minMs, maxMs);

        return TimeSpan.FromMilliseconds(clampedMs);
    }
}