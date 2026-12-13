using Microsoft.Extensions.DependencyInjection;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;
using System;
using System.Linq;
using System.Reactive;
using System.Reactive.Disposables;
using System.Reactive.Disposables.Fluent;
using System.Reactive.Linq;
using Windows.Foundation;
using Windows.System;
using WinUIModToggler.AppRuntime.Models;
using WinUIModToggler.UI.Extensions;
using WinUIModToggler.UI.Models.Scrolling;
using WinUIModToggler.UI.Services;
using WinUIModToggler.UI.Views.Controls.Common;
using WinUIModToggler.UI.Views.Controls.ModBrowsing;
using WinUIModToggler.UIPrimitives.Extensions;
using WinUIModToggler.ViewModels.Mods;

namespace WinUIModToggler.UI.Views.Pages.Main;

public sealed partial class PresetsPage : Page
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
    private readonly ModalService _modalService;
    private readonly ModGridScrollNavigation _scrollNavigation;
    private readonly ModCardExitOverlay _cardExits;
    private readonly ModGridShadowVisibility _shadowVisibility;
    private readonly ModGridContentTransition _contentTransition;
    private PresetListItemViewModel? _pendingPreset;

    public PresetsPageViewModel ViewModel { get; }

    public PresetsPage()
    {
        ViewModel = App.Services.GetRequiredService<PresetsPageViewModel>();
        _modalService = App.Services.GetRequiredService<ModalService>();
        InitializeComponent();

        _scrollNavigation = new ModGridScrollNavigation(ModsScrollView, ResetKeyboardScrollState);
        _cardExits = new ModCardExitOverlay(ModsRepeater, ModCardExits);
        var transitionProvider = new ModCardTransitionProvider(exitOverlay: _cardExits, scrollView: ModsScrollView);
        _contentTransition = new ModGridContentTransition(
            ModsScrollView, _cardExits, transitionProvider,
            () => ViewModel.HasMods || ViewModel.HasMissingMods || ViewModel.ShowEmptyModsMessage || ViewModel.HasNoPresets);
        _shadowVisibility = new ModGridShadowVisibility(ModsRepeater);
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

        ViewModel.ModsUpdating
            .Where(_ => !_contentTransition.IsApplying)
            .Subscribe(_ =>
            {
                CancelPresetSwitch();
                _scrollNavigation.Cancel();
                _cardExits.CaptureVisibleCards(ModsScrollView.VerticalOffset);
            })
            .DisposeWith(_disposables);

        ViewModel.PresetSwitched
            .Where(_ => !_contentTransition.IsApplying)
            .ObserveOnWinUI()
            .Subscribe(_ => ResetModsScrollPosition())
            .DisposeWith(_disposables);

        SetupKeyboardScrollObservable();
    }

    internal void AnimateGameProfileChange(Action apply)
    {
        CancelPresetSwitch();
        _scrollNavigation.Cancel();
        _contentTransition.StartProfileChange(apply, ResetModsScrollPosition);
    }

    private void OnPageUnloaded(object sender, RoutedEventArgs e)
    {
        CancelPresetSwitch();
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

    private void PresetsList_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (!IsLoaded || e.AddedItems.FirstOrDefault() is not PresetListItemViewModel selected)
            return;

        if (ReferenceEquals(ViewModel.SelectedPreset, selected))
        {
            if (_pendingPreset is not null)
                CancelPresetSwitch();

            return;
        }

        if (_contentTransition.IsProfileChangePending)
        {
            PresetsList.SelectedItem = ViewModel.SelectedPreset;
            return;
        }

        if (_contentTransition.IsApplying)
            return;

        bool alreadyPending = _pendingPreset is not null;
        _pendingPreset = selected;
        if (alreadyPending)
            return;

        _scrollNavigation.Cancel();
        _contentTransition.Start(ApplyPendingPreset);
    }

    private void ApplyPendingPreset()
    {
        if (_pendingPreset is not { } pending)
            return;

        _pendingPreset = null;
        var selected = ViewModel.Presets.FirstOrDefault(
            preset => string.Equals(preset.Id, pending.Id, StringComparison.OrdinalIgnoreCase));
        if (selected is null)
        {
            PresetsList.SelectedItem = ViewModel.SelectedPreset;
            return;
        }

        ViewModel.SelectedPreset = selected;
        ResetModsScrollPosition();
    }

    private void CancelPresetSwitch()
    {
        bool restoreSelection = _pendingPreset is not null;
        _pendingPreset = null;
        _contentTransition.Cancel();
        if (restoreSelection)
            PresetsList.SelectedItem = ViewModel.SelectedPreset;
    }

    private void NewPresetButton_Click(object sender, RoutedEventArgs e)
    {
        _ = _modalService.ShowAsync(
            new NameModalContent(
                title: "Create Preset",
                confirmText: "Create",
                initialValue: string.Empty,
                fieldLabel: "Preset name",
                placeholder: "e.g. Cozy Pack",
                onConfirm: ViewModel.CreatePreset,
                closeModal: _modalService.CloseAsync,
                validateName: name => ViewModel.GetPresetNameError(name)));
    }

    private void RenamePresetButton_Click(object sender, RoutedEventArgs e)
    {
        if (sender is not FrameworkElement { Tag: PresetListItemViewModel preset })
            return;

        _ = _modalService.ShowAsync(
            new NameModalContent(
                title: "Rename Preset",
                confirmText: "Save",
                initialValue: preset.Name,
                fieldLabel: "Preset name",
                placeholder: "e.g. Cozy Pack",
                onConfirm: name => ViewModel.RenamePreset(preset.Id, name),
                closeModal: _modalService.CloseAsync,
                validateName: name => ViewModel.GetPresetNameError(name, preset.Id)));
    }

    private void DeletePresetButton_Click(object sender, RoutedEventArgs e)
    {
        if (sender is not FrameworkElement { Tag: PresetListItemViewModel preset })
            return;

        _ = _modalService.ShowAsync(
            new ConfirmModalContent(
                title: "Delete Preset",
                message: $"Delete \"{preset.Name}\"? Your mod folders on disk won't be changed.",
                confirmText: "Delete",
                onConfirm: () => ViewModel.DeletePreset(preset.Id),
                closeModal: () => _modalService.Close()));
    }

    private void ReviewMissingModsButton_Click(object sender, RoutedEventArgs e)
    {
        if (ViewModel.SelectedPreset is null || ViewModel.MissingModNames.Count == 0)
            return;

        _ = _modalService.ShowAsync(
            new PresetMissingModsModalContent(
                missingModNames: ViewModel.MissingModNames.ToList(),
                onRemoveMissing: () => ViewModel.RemoveMissingModsFromSelectedPreset(),
                closeModal: () => _modalService.Close()));
    }

    private void ApplyCardThemeToLayout(CardTheme style)
    {
        var root = style.Root;
        _shadowVisibility.UpdateTheme(root);
        var margin = root.GridMargin ?? new CardSpacingThickness(16);
        double leftMargin = Math.Max(0, margin.Left);
        double topMargin = Math.Max(0, margin.Top);
        double rightMargin = Math.Max(0, margin.Right);
        double bottomMargin = Math.Max(0, margin.Bottom);

        double width = root.Width ?? 250;
        double height = root.Height ?? 400;
        double colSpacing = Math.Max(0, root.GridColumnSpacing);
        double rowSpacing = Math.Max(0, root.GridRowSpacing);

        _gridLayout = new BrowseGridLayout(
            ItemWidth: width,
            ItemHeight: height,
            HorizontalSpacing: colSpacing,
            VerticalSpacing: rowSpacing,
            TopMargin: topMargin,
            HorizontalMargin: leftMargin + rightMargin);

        ModsRepeater.Margin = new Thickness(leftMargin, topMargin, rightMargin, bottomMargin);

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
    }

    private void ResetModsScrollPosition()
    {
        _scrollNavigation.Cancel();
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
