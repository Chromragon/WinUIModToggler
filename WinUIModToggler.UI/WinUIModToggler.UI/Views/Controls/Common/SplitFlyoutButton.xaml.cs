using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Controls.Primitives;
using Microsoft.UI.Xaml.Input;
using Microsoft.UI.Xaml.Media;
using System;
using System.Reactive.Disposables;
using System.Reactive.Disposables.Fluent;
using System.Reactive.Linq;
using Windows.Foundation;
using WinUIModToggler.UI.Extensions;

namespace WinUIModToggler.UI.Views.Controls.Common
{
    public sealed partial class SplitFlyoutButton : UserControl
    {
        public static readonly DependencyProperty LeftContentProperty =
            DependencyProperty.Register(
                nameof(LeftContent),
                typeof(object),
                typeof(SplitFlyoutButton),
                new PropertyMetadata(null));

        public static readonly DependencyProperty FlyoutProperty =
            DependencyProperty.Register(
                nameof(Flyout),
                typeof(FlyoutBase),
                typeof(SplitFlyoutButton),
                new PropertyMetadata(null, OnFlyoutChanged));

        private bool _isFlyoutOpen;
        private bool _isPointerOverChevron;
        private bool _isPressed;

        private CompositeDisposable? _windowSubscriptions;

        public SplitFlyoutButton()
        {
            InitializeComponent();

            Loaded += OnLoaded;
            Unloaded += OnUnloaded;

            UpdateVisualState();
        }

        private void OnLoaded(object sender, RoutedEventArgs e)
        {
            _windowSubscriptions?.Dispose();
            _windowSubscriptions = new CompositeDisposable();

            var window = App.MainWindow; // Use your app's existing main-window reference.

            Observable.FromEventPattern<
                    TypedEventHandler<object, WindowActivatedEventArgs>,
                    WindowActivatedEventArgs>(
                    h => window.Activated += h,
                    h => window.Activated -= h)
                .Where(x =>
                    x.EventArgs.WindowActivationState !=
                    WindowActivationState.Deactivated)
                .ObserveOnWinUI()
                .Subscribe(_ => ResetTransientVisualState())
                .DisposeWith(_windowSubscriptions);
        }

        private void OnUnloaded(object sender, RoutedEventArgs e)
        {
            _windowSubscriptions?.Dispose();
            _windowSubscriptions = null;
        }

        public object? LeftContent
        {
            get => GetValue(LeftContentProperty);
            set => SetValue(LeftContentProperty, value);
        }

        public FlyoutBase? Flyout
        {
            get => (FlyoutBase?)GetValue(FlyoutProperty);
            set => SetValue(FlyoutProperty, value);
        }

        private static Brush ThemeBrush(string resourceKey) =>
            (Brush)Application.Current.Resources[resourceKey];

        private static void OnFlyoutChanged(
            DependencyObject dependencyObject,
            DependencyPropertyChangedEventArgs args)
        {
            var control = (SplitFlyoutButton)dependencyObject;

            if (args.OldValue is FlyoutBase oldFlyout)
            {
                oldFlyout.Opened -= control.Flyout_Opened;
                oldFlyout.Closed -= control.Flyout_Closed;
            }

            if (args.NewValue is FlyoutBase newFlyout)
            {
                newFlyout.Opened += control.Flyout_Opened;
                newFlyout.Closed += control.Flyout_Closed;
            }
        }

        private void ChevronButton_Click(
            object sender,
            RoutedEventArgs e)
        {
            if (Flyout is null)
            {
                return;
            }

            _isFlyoutOpen = true;
            UpdateVisualState();
            Flyout.ShowAt(this);
        }

        private void ChevronButton_PointerEntered(
            object sender,
            PointerRoutedEventArgs e)
        {
            _isPointerOverChevron = true;
            UpdateVisualState();
        }

        private void ChevronButton_PointerExited(
            object sender,
            PointerRoutedEventArgs e)
        {
            _isPointerOverChevron = false;
            _isPressed = false;
            ChevronReleasedStoryboard.Begin();
            UpdateVisualState();
        }

        private void ChevronButton_PointerPressed(
            object sender,
            PointerRoutedEventArgs e)
        {
            _isPressed = true;
            ChevronPressedStoryboard.Begin();
            UpdateVisualState();
        }

        private void ChevronButton_PointerReleased(
            object sender,
            PointerRoutedEventArgs e)
        {
            _isPressed = false;
            ChevronReleasedStoryboard.Begin();
            UpdateVisualState();
        }

        private void Flyout_Opened(object? sender, object e)
        {
            _isFlyoutOpen = true;
            UpdateVisualState();
        }

        private void Flyout_Closed(object? sender, object e)
        {
            _isFlyoutOpen = false;
            _isPressed = false;
            UpdateVisualState();
        }

        private void UpdateVisualState()
        {
            PrimaryBackgroundGrid.Background = ThemeBrush("SplitButtonBackground");
            SecondaryBackgroundGrid.Background = ThemeBrush("SplitButtonBackground");
            PrimaryButtonBorder.BorderBrush = ThemeBrush("SplitButtonBorderBrush");
            SecondaryButtonBorder.BorderBrush = ThemeBrush("SplitButtonBorderBrush");
            ChevronIcon.Foreground = ThemeBrush("SplitButtonForegroundSecondary");
            AnimatedIcon.SetState(ChevronIcon, "Normal");

            if (_isFlyoutOpen)
            {
                PrimaryBackgroundGrid.Background = ThemeBrush("SplitButtonBackgroundPressed");
                SecondaryBackgroundGrid.Background = ThemeBrush("SplitButtonBackgroundPressed");
                PrimaryButtonBorder.BorderBrush = ThemeBrush("SplitButtonBorderBrushPressed");
                SecondaryButtonBorder.BorderBrush = ThemeBrush("SplitButtonBorderBrushPressed");
                ChevronIcon.Foreground = ThemeBrush("SplitButtonForegroundSecondaryPressed");
                AnimatedIcon.SetState(ChevronIcon, "Pressed");
                return;
            }

            if (_isPressed)
            {
                SecondaryBackgroundGrid.Background = ThemeBrush("SplitButtonBackgroundPressed");
                SecondaryButtonBorder.BorderBrush = ThemeBrush("SplitButtonBorderBrushPressed");
                ChevronIcon.Foreground = ThemeBrush("SplitButtonForegroundSecondaryPressed");
                AnimatedIcon.SetState(ChevronIcon, "Pressed");
                return;
            }

            if (_isPointerOverChevron)
            {
                SecondaryBackgroundGrid.Background = ThemeBrush("SplitButtonBackgroundPointerOver");
                ChevronIcon.Foreground = ThemeBrush("SplitButtonForegroundPointerOver");
                AnimatedIcon.SetState(ChevronIcon, "PointerOver");
                return;
            }
        }

        public void ResetTransientVisualState()
        {
            //_isPointerOverChevron = false;
            //_isPressed = false;

            //ChevronReleasedStoryboard.Begin();
            //UpdateVisualState();
        }
    }
}
