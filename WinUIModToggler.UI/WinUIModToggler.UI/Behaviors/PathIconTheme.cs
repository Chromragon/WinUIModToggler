using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;

namespace WinUIModToggler.UI.Behaviors;

public static class PathIconTheme
{
    public static readonly DependencyProperty DarkDataProperty = DependencyProperty.RegisterAttached(
        "DarkData", typeof(Geometry), typeof(PathIconTheme), new PropertyMetadata(null, OnDarkDataChanged));

    public static readonly DependencyProperty LightDataProperty = DependencyProperty.RegisterAttached(
        "LightData", typeof(Geometry), typeof(PathIconTheme), new PropertyMetadata(null, OnLightDataChanged));

    public static Geometry? GetDarkData(DependencyObject icon) => (Geometry?)icon.GetValue(DarkDataProperty);
    public static void SetDarkData(DependencyObject icon, Geometry? value) => icon.SetValue(DarkDataProperty, value);
    public static Geometry? GetLightData(DependencyObject icon) => (Geometry?)icon.GetValue(LightDataProperty);
    public static void SetLightData(DependencyObject icon, Geometry? value) => icon.SetValue(LightDataProperty, value);

    private static void OnDarkDataChanged(DependencyObject sender, DependencyPropertyChangedEventArgs args)
    {
        if (sender is PathIcon icon)
            ApplyData(icon);
    }

    private static void OnLightDataChanged(DependencyObject sender, DependencyPropertyChangedEventArgs args)
    {
        if (sender is not PathIcon icon)
            return;

        icon.Loaded -= OnIconLoaded;
        icon.ActualThemeChanged -= OnIconThemeChanged;
        if (args.NewValue is Geometry)
        {
            icon.Loaded += OnIconLoaded;
            icon.ActualThemeChanged += OnIconThemeChanged;
        }

        ApplyData(icon);
    }

    private static void OnIconLoaded(object sender, RoutedEventArgs args) => ApplyData((PathIcon)sender);
    private static void OnIconThemeChanged(FrameworkElement sender, object args) => ApplyData((PathIcon)sender);

    private static void ApplyData(PathIcon icon)
    {
        Geometry? darkData = GetDarkData(icon);
        icon.Data = icon.ActualTheme == ElementTheme.Light ? GetLightData(icon) ?? darkData : darkData;
    }
}
