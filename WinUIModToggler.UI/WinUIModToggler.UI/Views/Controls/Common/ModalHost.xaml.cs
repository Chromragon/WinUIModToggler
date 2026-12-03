using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Media.Animation;
using System;
using System.Threading.Tasks;
using Windows.Foundation;
using Windows.System;

namespace WinUIModToggler.UI.Views.Controls.Common;

public sealed partial class ModalHost : UserControl
{
    private UIElement? _backgroundRoot;
    private UIElement? _previouslyFocusedElement;
    private Storyboard? _activeStoryboard;
    private TaskCompletionSource? _showCompletionSource;
    private TaskCompletionSource? _closeCompletionSource;
    private bool _isOpen;
    private bool _isClosing;
    private bool _closeOnBackdropClick = true;
    private bool _closeOnEscape = true;

    public bool IsOpen => _isOpen;

    public ModalHost()
    {
        InitializeComponent();

        var shadow = new ThemeShadow();
        shadow.Receivers.Add(BackdropBorder);
        DialogContainer.Shadow = shadow;

        KeyDown += OnModalKeyDown;
    }

    internal void AttachBackgroundRoot(UIElement backgroundRoot)
    {
        DetachBackgroundRoot();
        _backgroundRoot = backgroundRoot;
        _backgroundRoot.GettingFocus += OnBackgroundGettingFocus;
    }

    internal void DetachBackgroundRoot()
    {
        if (_backgroundRoot is not null)
        {
            _backgroundRoot.GettingFocus -= OnBackgroundGettingFocus;
            _backgroundRoot = null;
        }
    }

    public async Task ShowAsync(
        UIElement content,
        bool closeOnBackdropClick = true,
        bool closeOnEscape = true)
    {
        ArgumentNullException.ThrowIfNull(content);

        if (_isOpen)
        {
            await CloseAsync();
        }

        _previouslyFocusedElement = XamlRoot is not null
            ? FocusManager.GetFocusedElement(XamlRoot) as UIElement
            : null;

        _closeOnBackdropClick = closeOnBackdropClick;
        _closeOnEscape = closeOnEscape;
        _isOpen = true;
        _isClosing = false;
        _showCompletionSource = new TaskCompletionSource();
        _closeCompletionSource = null;

        DialogContentPresenter.Content = content;
        Visibility = Visibility.Visible;
        UpdateLayout();

        FocusInsideModal();
        DispatcherQueue?.TryEnqueue(() =>
        {
            if (_isOpen && !_isClosing && !IsFocusInsideModal())
            {
                FocusInsideModal();
            }
        });

        PlayOpenAnimation();

        await _showCompletionSource.Task;
    }

    public async Task CloseAsync()
    {
        if (!_isOpen)
            return;

        if (_isClosing)
        {
            if (_closeCompletionSource is not null)
            {
                await _closeCompletionSource.Task;
            }
            return;
        }

        _isClosing = true;
        _closeCompletionSource = new TaskCompletionSource();

        await PlayCloseAnimationAsync();

        _isOpen = false;
        _isClosing = false;

        Visibility = Visibility.Collapsed;
        DialogContentPresenter.Content = null;

        RestorePreviousFocus();

        _closeCompletionSource.TrySetResult();
        _showCompletionSource?.TrySetResult();
    }

    private void BackdropBorder_PointerPressed(object sender, PointerRoutedEventArgs e)
    {
        e.Handled = true;

        if (_closeOnBackdropClick)
        {
            _ = CloseAsync();
        }
        else if (!IsFocusInsideModal())
        {
            FocusInsideModal();
        }
    }

    private void OnModalKeyDown(object sender, KeyRoutedEventArgs e)
    {
        if (_isOpen && !_isClosing && _closeOnEscape && e.Key == VirtualKey.Escape)
        {
            e.Handled = true;
            _ = CloseAsync();
        }
    }

    private void OnBackgroundGettingFocus(UIElement sender, GettingFocusEventArgs args)
    {
        if (_isOpen)
        {
            args.TryCancel();
        }
    }

    private void FocusInsideModal()
    {
        if (!_isOpen || XamlRoot is null)
            return;

        var firstFocusable = FocusManager.FindFirstFocusableElement(DialogContentPresenter);
        if (firstFocusable is UIElement element)
        {
            element.Focus(FocusState.Programmatic);
        }
        else
        {
            DialogContainer.Focus(FocusState.Programmatic);
        }
    }

    private bool IsFocusInsideModal()
    {
        if (XamlRoot is null)
            return false;

        if (FocusManager.GetFocusedElement(XamlRoot) is not DependencyObject focused)
            return false;

        DependencyObject? current = focused;
        while (current is not null)
        {
            if (ReferenceEquals(current, DialogContainer))
                return true;

            current = VisualTreeHelper.GetParent(current);
        }

        return false;
    }

    private void RestorePreviousFocus()
    {
        var previous = _previouslyFocusedElement;
        _previouslyFocusedElement = null;

        if (previous is not null && XamlRoot is not null && previous.XamlRoot == XamlRoot)
        {
            previous.Focus(FocusState.Programmatic);
        }
    }

    private void PlayOpenAnimation()
    {
        StopActiveAnimation();

        BackdropBorder.Opacity = 0;
        DialogContainer.Opacity = 0;
        DialogTransform.ScaleX = 1.05;
        DialogTransform.ScaleY = 1.05;

        var storyboard = new Storyboard();

        AddDoubleAnimation(
            storyboard,
            BackdropBorder,
            nameof(Opacity),
            to: 1.0,
            durationMs: 200,
            new CubicEase { EasingMode = EasingMode.EaseOut });

        AddDoubleAnimation(
            storyboard,
            DialogContainer,
            nameof(Opacity),
            to: 1.0,
            durationMs: 167,
            new CubicEase { EasingMode = EasingMode.EaseOut });

        AddSplineDoubleAnimation(
            storyboard,
            DialogTransform,
            nameof(CompositeTransform.ScaleX),
            to: 1.0,
            durationMs: 250,
            new KeySpline { ControlPoint1 = new Point(0, 0), ControlPoint2 = new Point(0, 1) });

        AddSplineDoubleAnimation(
            storyboard,
            DialogTransform,
            nameof(CompositeTransform.ScaleY),
            to: 1.0,
            durationMs: 250,
            new KeySpline { ControlPoint1 = new Point(0, 0), ControlPoint2 = new Point(0, 1) });

        _activeStoryboard = storyboard;
        storyboard.Begin();
    }

    private Task PlayCloseAnimationAsync()
    {
        // Stopping the entrance storyboard restores the hidden base values.
        // Keep the current appearance so the exit can start even during the entrance.
        double backdropOpacity = BackdropBorder.Opacity;
        double dialogOpacity = DialogContainer.Opacity;
        double scaleX = DialogTransform.ScaleX;
        double scaleY = DialogTransform.ScaleY;

        StopActiveAnimation();

        BackdropBorder.Opacity = backdropOpacity;
        DialogContainer.Opacity = dialogOpacity;
        DialogTransform.ScaleX = scaleX;
        DialogTransform.ScaleY = scaleY;

        var animationTcs = new TaskCompletionSource();
        var storyboard = new Storyboard();

        AddDoubleAnimation(
            storyboard,
            BackdropBorder,
            nameof(Opacity),
            to: 0.0,
            durationMs: 150,
            new CubicEase { EasingMode = EasingMode.EaseIn });

        AddDoubleAnimation(
            storyboard,
            DialogContainer,
            nameof(Opacity),
            to: 0.0,
            durationMs: 150,
            new CubicEase { EasingMode = EasingMode.EaseIn });

        AddSplineDoubleAnimation(
            storyboard,
            DialogTransform,
            nameof(CompositeTransform.ScaleX),
            to: 1.05,
            durationMs: 150,
            new KeySpline { ControlPoint1 = new Point(0.7, 0), ControlPoint2 = new Point(1, 1) });

        AddSplineDoubleAnimation(
            storyboard,
            DialogTransform,
            nameof(CompositeTransform.ScaleY),
            to: 1.05,
            durationMs: 150,
            new KeySpline { ControlPoint1 = new Point(0.7, 0), ControlPoint2 = new Point(1, 1) });

        storyboard.Completed += (_, _) =>
        {
            if (ReferenceEquals(_activeStoryboard, storyboard))
            {
                _activeStoryboard = null;
            }
            animationTcs.TrySetResult();
        };

        _activeStoryboard = storyboard;
        storyboard.Begin();

        return animationTcs.Task;
    }

    private void StopActiveAnimation()
    {
        if (_activeStoryboard is not null)
        {
            _activeStoryboard.Stop();
            _activeStoryboard = null;
        }
    }

    private static void AddDoubleAnimation(
        Storyboard storyboard,
        DependencyObject target,
        string propertyPath,
        double to,
        int durationMs,
        EasingFunctionBase easingFunction)
    {
        var animation = new DoubleAnimation
        {
            To = to,
            Duration = TimeSpan.FromMilliseconds(durationMs),
            EasingFunction = easingFunction
        };

        Storyboard.SetTarget(animation, target);
        Storyboard.SetTargetProperty(animation, propertyPath);
        storyboard.Children.Add(animation);
    }

    private static void AddSplineDoubleAnimation(
        Storyboard storyboard,
        DependencyObject target,
        string propertyPath,
        double to,
        int durationMs,
        KeySpline keySpline)
    {
        var animation = new DoubleAnimationUsingKeyFrames();
        animation.KeyFrames.Add(new SplineDoubleKeyFrame
        {
            KeyTime = KeyTime.FromTimeSpan(TimeSpan.FromMilliseconds(durationMs)),
            Value = to,
            KeySpline = keySpline
        });

        Storyboard.SetTarget(animation, target);
        Storyboard.SetTargetProperty(animation, propertyPath);
        storyboard.Children.Add(animation);
    }
}
