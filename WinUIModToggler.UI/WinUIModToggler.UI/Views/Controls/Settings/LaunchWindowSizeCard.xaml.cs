using Microsoft.Extensions.DependencyInjection;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using System;
using System.Linq;
using WinUIModToggler.AppRuntime.Models;
using WinUIModToggler.AppRuntime.Services;
using WinUIModToggler.UI.Models.Scrolling;
using WinUIModToggler.UI.Utilities;

namespace WinUIModToggler.UI.Views.Controls.Settings;

public sealed partial class LaunchWindowSizeCard : UserControl
{
    private enum LaunchSizeSource { FitCards, Custom }

    private readonly AppRuntimeContext _runtime = App.Services.GetRequiredService<AppRuntimeContext>();
    private bool _updatingLaunchSize;
    private LaunchWindowSize? _proposedLaunchSize;

    public LaunchWindowSizeCard()
    {
        InitializeComponent();
        LaunchWindowSizeLabel.Text = FormatSize(_runtime.LaunchWindowSize);
        LaunchSizeMode.SelectionChanged += (_, _) => UpdateLaunchSize();
        FitCardTheme.SelectionChanged += (_, _) => UpdateLaunchSize();
        FitColumns.ValueChanged += (_, _) => UpdateLaunchSize();
        FitRows.ValueChanged += (_, _) => UpdateLaunchSize();
        CustomWindowWidth.ValueChanged += (_, _) => UpdateLaunchSize();
        CustomWindowHeight.ValueChanged += (_, _) => UpdateLaunchSize();
        ExtraWindowWidth.ValueChanged += (_, _) => UpdateLaunchSize();
    }

    private void LaunchWindowSizeFlyout_Opening(object sender, object e)
    {
        _updatingLaunchSize = true;
        var current = App.MainWindow.CurrentWindowSize;
        CustomWindowWidth.Value = current.Width;
        CustomWindowHeight.Value = current.Height;
        FitColumns.Value = 4;
        FitRows.Value = 2;
        ExtraWindowWidth.Value = 0;
        ResizeWindowNow.IsChecked = false;
        FitCardTheme.ItemsSource = _runtime.GetCardThemes().Values
            .OrderBy(theme => theme.DisplayName, StringComparer.CurrentCultureIgnoreCase)
            .ToArray();
        FitCardTheme.SelectedItem = _runtime.GetCurrentCardTheme();
        LaunchSizeMode.SelectedIndex = (int)LaunchSizeSource.FitCards;
        _updatingLaunchSize = false;
        UpdateLaunchSize();
    }

    private void LaunchSizeMode_SizeChanged(object sender, SizeChangedEventArgs e)
    {
        if (e.NewSize.Width <= 0 || e.NewSize.Width == e.PreviousSize.Width)
            return;

        var border = LaunchSizeMode.BorderThickness;
        var padding = LaunchSizeMode.Padding;
        double width = Math.Floor(Math.Max(0, e.NewSize.Width - border.Left - border.Right - padding.Left - padding.Right) / 2);
        FitCardsMode.Width = width;
        CustomMode.Width = width;
    }

    private void UpdateLaunchSize()
    {
        if (_updatingLaunchSize)
            return;

        _updatingLaunchSize = true;
        var source = (LaunchSizeSource)LaunchSizeMode.SelectedIndex;
        FitCardsFields.Visibility = source == LaunchSizeSource.FitCards ? Visibility.Visible : Visibility.Collapsed;
        CustomSizeFields.Visibility = source == LaunchSizeSource.Custom ? Visibility.Visible : Visibility.Collapsed;
        LaunchWindowSizeFeedback.IsOpen = false;

        var window = App.MainWindow;
        _proposedLaunchSize = source switch
        {
            LaunchSizeSource.FitCards => CalculateFit(window),
            LaunchSizeSource.Custom => ReadDimensions(CustomWindowWidth, CustomWindowHeight),
            _ => null
        };

        SaveLaunchWindowSize.IsEnabled = _proposedLaunchSize is { IsValid: true };

        if (source == LaunchSizeSource.Custom && _proposedLaunchSize is null)
            ShowLaunchSizeFeedback("Enter a positive whole number for width and height.", InfoBarSeverity.Warning);

        if (_proposedLaunchSize is { IsValid: true } size)
        {
            var workArea = WindowPlacementHelper.GetWorkArea(window.AppWindow);
            if (Math.Round(size.Width * window.WindowScale) > workArea.Width ||
                Math.Round(size.Height * window.WindowScale) > workArea.Height)
            {
                ShowLaunchSizeFeedback("This size exceeds the current display’s usable area. The window will be sized to fit.",
                    InfoBarSeverity.Warning);
            }
        }
        _updatingLaunchSize = false;
    }

    private LaunchWindowSize? CalculateFit(MainWindow window)
    {
        ExtraWindowWidth.IsEnabled = false;
        if (FitCardTheme.SelectedItem is not CardTheme theme)
        {
            ShowLaunchSizeFeedback("Choose a card theme to fit its grid.", InfoBarSeverity.Informational);
            return null;
        }
        if (ReadDimensions(FitColumns, FitRows) is not { } grid)
        {
            ShowLaunchSizeFeedback("Enter a positive whole number for columns and rows.", InfoBarSeverity.Warning);
            return null;
        }

        var chrome = window.GetWindowChromeSize();
        if (chrome is null || ModGridMetrics.FitWindow(theme.Root, grid.Width, grid.Height,
            chrome.Value.Width, chrome.Value.Height, window.WindowScale) is not { } fit)
        {
            ShowLaunchSizeFeedback("A window size could not be calculated for this grid.", InfoBarSeverity.Warning);
            return null;
        }

        ExtraWindowWidth.Maximum = fit.MaxExtraWidth;
        ExtraWindowWidth.IsEnabled = fit.MaxExtraWidth > 0;
        int extra = (int)ExtraWindowWidth.Value;
        ExtraWindowWidth.Header = $"Extra horizontal space · {extra}";
        return new LaunchWindowSize(fit.Minimum.Width + extra, fit.Minimum.Height);
    }

    private void SaveLaunchWindowSize_Click(object sender, RoutedEventArgs e)
    {
        UpdateLaunchSize();
        if (_proposedLaunchSize is not { IsValid: true } size)
            return;

        try
        {
            _runtime.SetLaunchWindowSize(size);
            LaunchWindowSizeLabel.Text = FormatSize(size);
            if (ResizeWindowNow.IsChecked == true)
                App.MainWindow.ApplyLaunchWindowSize(size, atLaunch: false);
            LaunchWindowSizeFlyout.Hide();
        }
        catch (Exception ex)
        {
            ShowLaunchSizeFeedback(ex.Message, InfoBarSeverity.Error);
        }
    }

    private void ShowLaunchSizeFeedback(string message, InfoBarSeverity severity)
    {
        LaunchWindowSizeFeedback.Message = message;
        LaunchWindowSizeFeedback.Severity = severity;
        LaunchWindowSizeFeedback.IsOpen = true;
    }

    private static LaunchWindowSize? ReadDimensions(NumberBox width, NumberBox height)
    {
        double w = width.Value;
        double h = height.Value;
        if (w is not (>= 1 and <= int.MaxValue) || h is not (>= 1 and <= int.MaxValue) ||
            w != Math.Truncate(w) || h != Math.Truncate(h))
            return null;

        return new LaunchWindowSize((int)w, (int)h);
    }

    private static string FormatSize(LaunchWindowSize size) => $"{size.Width} × {size.Height}";
}
