using Microsoft.UI.Xaml.Data;
using Microsoft.UI.Xaml.Controls;
using System;

namespace WinUIModToggler.UI.Converters;

public sealed partial class BoolToSeverityConverter : IValueConverter
{
    public object Convert(object value, Type targetType, object parameter, string language)
    {
        // If ShowErrorState is true, make it an Error. If false, it's a Success!
        if (value is bool showError && showError)
        {
            return InfoBarSeverity.Error;
        }
        return InfoBarSeverity.Success;
    }

    public object ConvertBack(object value, Type targetType, object parameter, string language)
    {
        throw new NotImplementedException();
    }
}