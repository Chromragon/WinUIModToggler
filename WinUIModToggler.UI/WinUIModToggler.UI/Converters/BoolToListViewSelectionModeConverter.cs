using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Data;
using System;

namespace WinUIModToggler.UI.Converters;

public sealed partial class BoolToListViewSelectionModeConverter : IValueConverter
{
    public object Convert(
        object value,
        Type targetType,
        object parameter,
        string language)
    {
        return value is true
            ? ListViewSelectionMode.Single
            : ListViewSelectionMode.None;
    }

    public object ConvertBack(
        object value,
        Type targetType,
        object parameter,
        string language)
    {
        return (ListViewSelectionMode)value == ListViewSelectionMode.Single;
    }
}
