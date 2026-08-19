using System;
using System.Linq;
using System.Threading.Tasks;
using Windows.ApplicationModel.DataTransfer;
using Windows.Graphics.Imaging;
using Windows.Storage;
using Windows.Storage.Streams;
using WinUIModToggler.AppRuntime.Models;

namespace WinUIModToggler.Utilities;

public static class ClipboardImageResolver
{
    public static async Task<Result<string>> GetImagePathAsync()
    {
        try
        {
            DataPackageView data = Clipboard.GetContent();

            if (data.Contains(StandardDataFormats.StorageItems))
            {
                var items = await data.GetStorageItemsAsync();

                var file = items
                    .OfType<StorageFile>()
                    .FirstOrDefault();

                if (file is null)
                {
                    return Result<string>.Fail(
                        "Clipboard does not contain an image file.");
                }

                return Result<string>.Success(file.Path);
            }

            if (data.Contains(StandardDataFormats.Bitmap))
            {
                var bitmapReference = await data.GetBitmapAsync();

                using IRandomAccessStream bitmapStream =
                    await bitmapReference.OpenReadAsync();

                string tempPath = await SaveClipboardBitmapToTempFile(bitmapStream);

                return Result<string>.Success(tempPath);
            }

            return Result<string>.Fail(
                "Clipboard does not contain an image.");
        }
        catch (Exception ex)
        {
            return Result<string>.Fail(ex.Message);
        }
    }

    private static async Task<string> SaveClipboardBitmapToTempFile(
        IRandomAccessStream stream)
    {
        StorageFolder folder = ApplicationData.Current.TemporaryFolder;

        string fileName = $"{Guid.NewGuid()}.png";

        StorageFile file = await folder.CreateFileAsync(
            fileName,
            CreationCollisionOption.ReplaceExisting);

        using IRandomAccessStream fileStream =
            await file.OpenAsync(FileAccessMode.ReadWrite);

        stream.Seek(0);

        BitmapDecoder decoder =
            await BitmapDecoder.CreateAsync(stream);

        using SoftwareBitmap bitmap =
            await decoder.GetSoftwareBitmapAsync(
                BitmapPixelFormat.Bgra8,
                BitmapAlphaMode.Premultiplied);

        BitmapEncoder encoder =
            await BitmapEncoder.CreateAsync(
                BitmapEncoder.PngEncoderId,
                fileStream);

        encoder.SetSoftwareBitmap(bitmap);

        await encoder.FlushAsync();

        return file.Path;
    }
}