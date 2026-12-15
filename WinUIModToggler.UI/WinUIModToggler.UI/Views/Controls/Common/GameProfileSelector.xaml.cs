using CommunityToolkit.WinUI;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using System;
using WinUIModToggler.UI.Utilities;
using WinUIModToggler.UIPrimitives.Models;

namespace WinUIModToggler.UI.Views.Controls.Common;

public sealed partial class GameProfileSelector : DropDownButton
{
    private const double OpenFlyoutContentOpacity = 0.65;
    private bool _windowActive = true;
    private bool _flyoutOpen;
    private Action? _pendingProfileRequest;

    [GeneratedDependencyProperty]
    public partial Selection<StringSelectionOption>? Selection { get; set; }

    public event EventHandler<StringSelectionOption?>? ProfileRequested;

    public GameProfileSelector()
    {
        InitializeComponent();
        RegisterPropertyChangedCallback(IsPointerOverProperty, (_, _) => UpdateSurfaceState());
        IsEnabledChanged += (_, _) => UpdateSurfaceState();
    }

    protected override void OnApplyTemplate()
    {
        base.OnApplyTemplate();
        UpdateSurfaceState();
    }

    private void GameProfiles_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (e.AddedItems.Count > 0 && e.AddedItems[0] is StringSelectionOption option)
        {
            RequestProfile(option);
        }
        else if (e.RemovedItems.Count > 0 && Selection is { SelectedOption: { } selected } selection
            && ReferenceEquals(e.RemovedItems[0], selected) && selection.Options.Contains(selected))
        {
            RequestProfile(null);
        }
    }

    private void RequestProfile(StringSelectionOption? option)
    {
        if (Flyout is not { } flyout || !_flyoutOpen)
        {
            ProfileRequested?.Invoke(this, option);
            return;
        }

        if (_pendingProfileRequest is not null || ReferenceEquals(Selection?.SelectedOption, option))
            return;

        // The new profile can change the tint underneath the acrylic flyout.
        _pendingProfileRequest = () => ProfileRequested?.Invoke(this, option);
        flyout.Hide();
    }

    internal void SetWindowActive(bool active)
    {
        _windowActive = active;
        UpdateContentOpacity();
    }

    private void GameFlyout_Opening(object? sender, object e)
    {
        _flyoutOpen = true;
        UpdateSurfaceState();
        UpdateContentOpacity();
    }

    private void GameFlyout_Closed(object? sender, object e)
    {
        _flyoutOpen = false;
        UpdateSurfaceState();
        UpdateContentOpacity();

        var request = _pendingProfileRequest;
        _pendingProfileRequest = null;
        request?.Invoke();
    }

    private void UpdateSurfaceState()
    {
        string state = !IsEnabled ? "SurfaceDisabled"
            : _flyoutOpen || IsPointerOver ? "SurfaceHighlighted"
            : "SurfaceNormal";
        VisualStateManager.GoToState(this, state, useTransitions: false);
    }

    private void UpdateContentOpacity()
    {
        SelectedGameContent.Opacity = !_windowActive
            ? WindowCaptionAppearance.InactiveContentOpacity
            : _flyoutOpen ? OpenFlyoutContentOpacity : 1;
    }
}
