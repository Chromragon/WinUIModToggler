using CommunityToolkit.WinUI;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Navigation;
using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Linq;
using System.Reactive;
using System.Reactive.Disposables;
using System.Reactive.Disposables.Fluent;
using System.Reactive.Linq;
using System.Reactive.Subjects;
using Windows.Foundation;
using Windows.System;
using WinUIModToggler.UI.Extensions;
using WinUIModToggler.UI.Models.Scrolling;
using WinUIModToggler.UI.Services;
using WinUIModToggler.UIPrimitives.Extensions;
using WinUIModToggler.ViewModels.Mods;

namespace WinUIModToggler.UI.Views.Pages.Main;

public sealed partial class BrowsePage : Page
{
    private readonly AppNavigationService _navigationService;
    private bool _isPointerOverSidebar;

    private readonly Subject<ScrollDirection> _scrollIntentSubject = new();
    private readonly Subject<double> _sectionScrollIntentSubject = new();

    private CompositeDisposable _disposables;
    private CompositeDisposable _sectionTrackingDisposables;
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
        _navigationService = App.Services.GetRequiredService<AppNavigationService>();

        InitializeComponent();

        Loaded += BrowsePage_Loaded;
        Unloaded += BrowsePage_Unloaded;
    }

    protected override void OnNavigatedTo(NavigationEventArgs e)
    {
        base.OnNavigatedTo(e);
        _navigationService.NotifyPageReady(AppRoute.Browse);
    }

    private void BrowsePage_Loaded(object sender, RoutedEventArgs e)
    {
        _disposables = new();
        _sectionTrackingDisposables = new();

        ModsScrollView.IgnoredInputKinds = ScrollingInputKinds.All;
        ModsScrollView.Focus(FocusState.Pointer);

        SectionSearchTextBox.AddHandler(
            UIElement.KeyDownEvent,
            new KeyEventHandler(SectionSearchBox_KeyDown),
            true);

        var scrollInputs = CreateScrollInputStream();

        var scrollStates = scrollInputs
            .Scan(
                CustomScrollEngine.CreateInitialState(ModsScrollView.VerticalOffset),
                (state, input) => CustomScrollEngine.ProcessInput(
                    state,
                    input,
                    ModsScrollView.VerticalOffset,
                    ModsScrollView.ScrollableHeight,
                    CalculateNextScrollOffset))
            .Publish()
            .RefCount();

        scrollStates
            .Where(state => state.IsAnimating)
            .Select(state => CustomScrollEngine.GetAnimatedOffset(state, DateTime.UtcNow))
            .DistinctUntilChanged()
            .ObserveOnWinUI()
            .Subscribe(ApplyScrollOffset)
            .DisposeWith(_disposables);

        var isAnimating =
            scrollStates
                .Select(state => state.IsAnimating)
                .DistinctUntilChanged()
                .Replay(1)
                .RefCount();

        var sizeChanged =
            Observable.FromEventPattern<
                SizeChangedEventHandler,
                SizeChangedEventArgs>(
                h => ModsScrollView.SizeChanged += h,
                h => ModsScrollView.SizeChanged -= h);

        //CreateWheelScrollInputStream()
        //    .ObserveOnWinUI()
        //    .Subscribe(_ =>
        //    {
        //        ModsScrollView.Focus(FocusState.Pointer);
        //    })
        //    .DisposeWith(_disposables);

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

                StartSectionTracking(
                    scrollStates,
                    isAnimating,
                    sizeChanged)
                    .DisposeWith(_sectionTrackingDisposables);
            })
            .DisposeWith(_disposables);
    }

    private void BrowsePage_Unloaded(object sender, RoutedEventArgs e)
    {
        _disposables.Dispose();
        _sectionTrackingDisposables.Dispose();
    }

    private IDisposable StartSectionTracking(
        IObservable<ScrollAnimationState> scrollStates,
        IObservable<bool> isAnimating,
        IObservable<EventPattern<SizeChangedEventArgs>> sizeChanged)
    {
        var navigationScrollUpdates =
            scrollStates
                .Where(state =>
                    state.IsAnimating &&
                    state.Source is ScrollSource.Wheel or ScrollSource.Keyboard)
                .Sample(TimeSpan.FromMilliseconds(50));

        var navigationScrollBoundaries =
            scrollStates
                .Pairwise()
                .Where(pair =>
                    pair.Previous.Source is ScrollSource.Section &&
                    pair.Previous.IsAnimating &&
                    !pair.Current.IsAnimating)
                .Select(pair => pair.Current);

        var navigationTracking =
            navigationScrollUpdates
                .Merge(navigationScrollBoundaries)
                .ObserveOnWinUI()
                .Subscribe(_ => UpdateSectionTracking());

        var idleViewTracking =
            CreateIdleViewChangedStream(sizeChanged, isAnimating)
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
            navigationTracking,
            idleViewTracking,
            searchTracking,
            resizeTracking);
    }

    private IObservable<Unit> CreateIdleViewChangedStream(
        IObservable<EventPattern<SizeChangedEventArgs>> sizeChanged,
        IObservable<bool> isAnimating)
    {
        var viewChanged =
            Observable.FromEventPattern<
                TypedEventHandler<ScrollView, object>,
                object>(
                h => ModsScrollView.ViewChanged += h,
                h => ModsScrollView.ViewChanged -= h)
            .Sample(TimeSpan.FromMilliseconds(100));

        // Consider the scroll view resizing while SizeChanged keeps firing.
        // Once size changes stop for 200 ms, consider resizing finished.
        var isResizing =
            sizeChanged
                .Select(_ => true)
                .Merge(
                    sizeChanged
                        .Throttle(TimeSpan.FromMilliseconds(200))
                        .Select(_ => false))
                .StartWith(false)
                .DistinctUntilChanged();

        var isBusy =
            Observable.CombineLatest(
                isAnimating,
                isResizing,
                (animating, resizing) => animating || resizing);

        // Only listen to ViewChanged while the scroll view is idle.
        // ViewChanged events emitted during scrolling or resizing are ignored.
        var idleViewChanged =
            isBusy
                .DistinctUntilChanged()
                .Select(busy =>
                    busy
                        ? Observable.Empty<Unit>()
                        : viewChanged.Select(_ => Unit.Default))
                .Switch();

        return idleViewChanged;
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

    private IObservable<ScrollInput> CreateScrollInputStream()
    {
        var keyboardInputs = CreateKeyboardScrollInputStream();
        var wheelInputs = CreateWheelScrollInputStream();
        var sectionInputs = CreateSectionScrollInputStream();
        var renderingInputs = CreateRenderingInputStream();

        return keyboardInputs
            .Merge(wheelInputs)
            .Merge(sectionInputs)
            .Merge(renderingInputs);
    }

    private IObservable<ScrollInput> CreateKeyboardScrollInputStream()
    {
        return _scrollIntentSubject
            .Select(direction => new ScrollInput(
                Source: ScrollSource.Keyboard,
                Direction: direction));
    }

    private IObservable<ScrollInput> CreateWheelScrollInputStream()
    {
        var pointerWheelChangedEvent =
            Observable.FromEventPattern<
                PointerEventHandler,
                PointerRoutedEventArgs>(
                    h => ModsScrollView.AddHandler(
                        UIElement.PointerWheelChangedEvent,
                        h,
                        true),
                    h => ModsScrollView.RemoveHandler(
                        UIElement.PointerWheelChangedEvent,
                        h));

        return pointerWheelChangedEvent
            .Select(pattern =>
            {
                var e = pattern.EventArgs;

                var delta = e.GetCurrentPoint(ModsScrollView)
                    .Properties
                    .MouseWheelDelta;

                e.Handled = true;

                return delta;
            })
            .Where(delta => delta != 0)
            .Select(delta => new ScrollInput(
                Source: ScrollSource.Wheel,
                WheelDelta: delta));
    }

    private IObservable<ScrollInput> CreateSectionScrollInputStream()
    {
        return _sectionScrollIntentSubject
            .Select(targetOffset => new ScrollInput(
                Source: ScrollSource.Section,
                TargetOffset: targetOffset));
    }

    private static IObservable<ScrollInput> CreateRenderingInputStream()
    {
        return Observable.FromEventPattern<
                EventHandler<object>,
                object>(
                    h => CompositionTarget.Rendering += h,
                    h => CompositionTarget.Rendering -= h)
            .Select(_ => new ScrollInput(
                Source: null,
                IsRenderTick: true));
    }

    private void ApplyScrollOffset(double offset)
    {
        ModsScrollView.ScrollTo(
            0,
            offset,
            new ScrollingScrollOptions(
                ScrollingAnimationMode.Disabled,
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

        ModsScrollView.Focus(FocusState.Pointer);
        _sectionScrollIntentSubject.OnNext(targetOffset.Value);
    }

    private double? CalculateScrollOffsetForMod(ModCardViewModel target)
    {
        int index = ViewModel.Mods.IndexOf(target);
        if (index < 0 || ModsScrollView.ActualWidth <= 0)
            return null;

        int columns = GridLayout.CalculateColumns(ModsScrollView.ActualWidth);
        return GridLayout.GetOffsetForIndex(index, columns, ModsScrollView.ScrollableHeight);
    }

    private void UpdateSectionTracking(
        bool forceSidebarScroll = false,
        bool disableAnimation = false)
    {
        if (ViewModel.IsCharacterFocusMode)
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

    private double CalculateNextScrollOffset(
        ScrollDirection direction,
        double currentOffset)
    {
        return GridLayout.CalculateNextScrollOffset(
            direction,
            currentOffset,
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

    private void ModsScrollView_KeyDown(object sender, KeyRoutedEventArgs e)
    {
        if (FocusManager.GetFocusedElement(this.XamlRoot) is TextBox or AutoSuggestBox)
            return;

        ScrollDirection direction;

        if (e.Key == VirtualKey.W)
        {
            direction = ScrollDirection.Up;
        }
        else if (e.Key == VirtualKey.S)
        {
            direction = ScrollDirection.Down;
        }
        else
        {
            return;
        }

        e.Handled = true;
        _scrollIntentSubject.OnNext(direction);
    }
}