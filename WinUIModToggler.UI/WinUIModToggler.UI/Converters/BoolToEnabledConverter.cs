using Microsoft.UI.Xaml.Data;
using System;

namespace WinUIModToggler.UI.Converters;

public sealed partial class BoolToEnabledTextConverter : IValueConverter
{
    public object Convert(object value, Type targetType, object parameter, string language)
    {
        return value is bool isDisabled && isDisabled
            ? "DISABLED"
            : "ENABLED";
    }

    public object ConvertBack(object value, Type targetType, object parameter, string language)
        => throw new NotImplementedException();
}
