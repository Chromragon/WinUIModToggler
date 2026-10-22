using Microsoft.UI.Xaml.Data;
using System;
using WinUIModToggler.ViewModels.Mods;

namespace WinUIModToggler.UI.Converters;

public sealed partial class BrowseModeToSelectedIndexConverter : IValueConverter
{
    public object Convert(
        object value,
        Type targetType,
        object parameter,
        string language)
    {
        return value is BrowseMode mode ? (int)mode : 0;
    }

    public object ConvertBack(
        object value,
        Type targetType,
        object parameter,
        string language)
    {
        return value is int index &&
               Enum.IsDefined(typeof(BrowseMode), index)
            ? (BrowseMode)index
            : BrowseMode.Tracking;
    }
}