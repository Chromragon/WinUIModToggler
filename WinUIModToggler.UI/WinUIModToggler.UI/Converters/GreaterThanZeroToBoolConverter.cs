using Microsoft.UI.Xaml.Data;
using System;

namespace WinUIModToggler.UI.Converters;

public sealed partial class GreaterThanZeroToBoolConverter : IValueConverter
{
    public object Convert(object value, Type targetType, object parameter, string language)
    {
        return value is IConvertible &&
               System.Convert.ToDouble(value) > 0;
    }

    public object ConvertBack(object value, Type targetType, object parameter, string language)
        => throw new NotSupportedException();
}