using System;
using System.Linq;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using WinUIModToggler.UI.Services;

namespace WinUIModToggler.UI.Views.Windows;

public sealed partial class PreviewTintPalette : UserControl
{
    private readonly Action _close;
    public string? AppliedPreset { get; private set; }

    internal PreviewTintPalette(string? currentPreset, Action<string> preview, Action close)
    {
        _close = close;
        InitializeComponent();

        var swatches = BackgroundColorPresets.Names
            .Where(name => name != BackgroundColorPresets.DefaultName)
            .OrderBy(name => name, StringComparer.CurrentCultureIgnoreCase)
            .Select(name => new PreviewTintSwatch(name, BackgroundColorPresets.CreateBrush(name, alpha: 255)!))
            .ToArray();

        PresetsGrid.ItemsSource = swatches;
        PresetsGrid.SelectedItem = swatches.FirstOrDefault(swatch => swatch.Name == currentPreset);
        ApplyButton.IsEnabled = PresetsGrid.SelectedItem is not null;
        if (!ApplyButton.IsEnabled)
            ApplyButton.Style = (Style)Application.Current.Resources["InitiallyDisabledAccentButtonStyle"];

        PresetsGrid.SelectionChanged += (_, _) =>
        {
            ApplyButton.IsEnabled = PresetsGrid.SelectedItem is PreviewTintSwatch;
            if (PresetsGrid.SelectedItem is PreviewTintSwatch swatch)
                preview(swatch.Name);
        };
    }

    private void Apply_Click(object sender, RoutedEventArgs e)
    {
        if (PresetsGrid.SelectedItem is PreviewTintSwatch swatch)
        {
            AppliedPreset = swatch.Name;
            _close();
        }
    }

    private void Cancel_Click(object sender, RoutedEventArgs e) => _close();
}

public sealed record PreviewTintSwatch(string Name, SolidColorBrush Brush);
