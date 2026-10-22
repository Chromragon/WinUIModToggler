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
            App.Services.GetRequiredService<GameIconCacheService>();

        var imageResource = iconService.Get(value as string, GameIconSize.Selector);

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