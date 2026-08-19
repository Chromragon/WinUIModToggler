using Microsoft.UI.Xaml.Media.Imaging;
using System;

namespace WinUIModToggler.UI.Models;

public sealed record ImageDecodeOptions(
    int? Width = null,
    int? Height = null);

public sealed class ImageResource
{
    public BitmapImage Image { get; }

    public bool IsLoaded { get; private set; }

    public event EventHandler? LoadCompleted;

    public ImageResource(
        Uri uri,
        ImageDecodeOptions? decodeOptions = null)
    {
        Image = new BitmapImage();

        if (decodeOptions?.Width is int width)
            Image.DecodePixelWidth = width;

        if (decodeOptions?.Height is int height)
            Image.DecodePixelHeight = height;

        Image.ImageOpened += (_, _) =>
        {
            if (IsLoaded)
                return;

            IsLoaded = true;
            LoadCompleted?.Invoke(this, EventArgs.Empty);
        };

        Image.UriSource = uri;
    }

    public void InvokeWhenLoaded(Action action)
    {
        if (IsLoaded)
        {
            action();
            return;
        }

        EventHandler? handler = null;

        handler = (_, _) =>
        {
            LoadCompleted -= handler;
            action();
        };

        LoadCompleted += handler;
    }
}
