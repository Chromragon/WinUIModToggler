using Microsoft.Extensions.DependencyInjection;
using Microsoft.UI.Xaml.Data;
using System;
using WinUIModToggler.UI.Services;

namespace WinUIModToggler.UI.Converters;

public sealed partial class GameIconConverter : IValueConverter
{
    public object? Convert(
        object value,
        Type targetType,
        object? parameter,
        string language)
    {
        var iconService =
            App.Services.GetRequiredService<GameIconService>();

        var imageResource = iconService.Get(value as string);

        if (imageResource is not null)
        {
            return imageResource.Image;
        }

        return null;
    }

    public object ConvertBack(
        object value,
        Type targetType,
        object? parameter,
        string language)
        => throw new NotSupportedException();
}