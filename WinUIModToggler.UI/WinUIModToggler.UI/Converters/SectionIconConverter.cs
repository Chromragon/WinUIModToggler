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

        var imageResource = iconService.Get(value as string);

        return imageResource?.Image;
    }

    public object ConvertBack(
        object value,
        Type targetType,
        object? parameter,
        string language)
        => throw new NotSupportedException();
}