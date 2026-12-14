using CommunityToolkit.WinUI;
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

    [GeneratedDependencyProperty]
    public partial Selection<StringSelectionOption>? Selection { get; set; }

    public event EventHandler<StringSelectionOption?>? ProfileRequested;

    public GameProfileSelector()
    {
        InitializeComponent();
    }

    private void GameProfiles_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (e.AddedItems.Count > 0 && e.AddedItems[0] is StringSelectionOption option)
        {
            ProfileRequested?.Invoke(this, option);
        }
        else if (e.RemovedItems.Count > 0 && Selection is { SelectedOption: { } selected } selection
            && ReferenceEquals(e.RemovedItems[0], selected) && selection.Options.Contains(selected))
        {
            ProfileRequested?.Invoke(this, null);
        }
    }

    internal void SetWindowActive(bool active)
    {
        _windowActive = active;
        UpdateContentOpacity();
    }

    private void GameFlyout_Opened(object? sender, object e)
    {
        _flyoutOpen = true;
        UpdateContentOpacity();
    }

    private void GameFlyout_Closed(object? sender, object e)
    {
        _flyoutOpen = false;
        UpdateContentOpacity();
    }

    private void UpdateContentOpacity()
    {
        SelectedGameContent.Opacity = !_windowActive
            ? WindowCaptionAppearance.InactiveContentOpacity
            : _flyoutOpen ? OpenFlyoutContentOpacity : 1;
    }
}
