using Microsoft.Extensions.DependencyInjection;
using Microsoft.UI.Xaml.Data;
using System;
using WinUIModToggler.UI.Services;

namespace WinUIModToggler.UI.Converters;

public sealed partial class SectionIconConverter : IValueConverter
{
    public object? Convert(
        object value,
        Type targetType,
        object? parameter,
        string language)
    {
        var iconService =
            App.Services.GetRequiredService<SectionIconCacheService>();

        return iconService.Get(value as string);
    }

    public object ConvertBack(
        object value,
        Type targetType,
        object? parameter,
        string language)
        => throw new NotSupportedException();
}