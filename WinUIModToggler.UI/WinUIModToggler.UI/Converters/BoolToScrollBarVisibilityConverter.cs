using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Data;
using System;

namespace WinUIModToggler.UI.Converters;

public sealed partial class BoolToScrollBarVisibilityConverter : IValueConverter
{
    public object Convert(
        object value,
        Type targetType,
        object parameter,
        string language)
    {
        return value is true
            ? ScrollBarVisibility.Visible
            : ScrollBarVisibility.Hidden;
    }

    public object ConvertBack(
        object value,
        Type targetType,
        object parameter,
        string language)
    {
        return value is ScrollBarVisibility visibility &&
               visibility == ScrollBarVisibility.Visible;
    }
}