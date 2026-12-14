using CommunityToolkit.WinUI;
using Microsoft.UI.Dispatching;
using Microsoft.UI.Xaml.Media.Imaging;
using System;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using WinUIModToggler.AppRuntime.Services;

namespace WinUIModToggler.UI.Services;

public sealed class ImageResizeService(AppRuntimeContext runtime, ImageDiskCacheService diskCache)
{
    private readonly SemaphoreSlim _resizeSlots = new(2);

    internal BitmapImage CreateIcon(string path, int size, bool decodeByHeight = false)
    {
        double scale = App.MainWindow?.Content?.XamlRoot?.RasterizationScale ?? 1.0;
        int pixelSize = Math.Max(1, (int)Math.Ceiling(size * scale));

        var image = new BitmapImage();
        _ = LoadIconAsync(image, path, pixelSize, decodeByHeight);
        return image;
    }

    private async Task LoadIconAsync(BitmapImage image, string path, int pixelSize, bool decodeByHeight)
    {
        var dispatcher = image.DispatcherQueue;
        try
        {
            var loaded = await Task.Run(async () =>
            {
                using var file = File.Open(path, FileMode.Open, FileAccess.Read, FileShare.Read | FileShare.Delete);
                var profileFolder = GetProfileFolder(path);
                var diskEntry = profileFolder is null ? null : diskCache.ResolveIconEntry(profileFolder, file, pixelSize);
                if (diskEntry is { } entry && await TryLoadCachedIconAsync(image, dispatcher, entry.FilePath))
                    return true;

                using var resized = await ResizeAsync(file, pixelSize, pixelSize, cropToFill: false);
                if (resized is null)
                    return false;

                // SetBitmapSourceAsync disposes its stream adapter, which also closes the source.
                var png = resized.GetBuffer().AsMemory(0, (int)resized.Length);
                await SetBitmapSourceAsync(image, dispatcher, resized);
                if (diskEntry is { } target)
                    diskCache.TryWrite(target, png.Span);
                return true;
            }).ConfigureAwait(false);

            if (loaded)
                return;
        }
        catch (Exception ex)
        {
            Debug.WriteLine($"Couldn't resize icon '{path}': {ex.Message}");
        }

        dispatcher.TryEnqueue(() =>
        {
            if (decodeByHeight)
                image.DecodePixelHeight = pixelSize;
            else
                image.DecodePixelWidth = pixelSize;

            image.UriSource = new Uri(path);
        });
    }

    private string? GetProfileFolder(string iconPath) =>
        runtime.GetGameProfiles()
            .Select(profile => profile.ProfileFolderPath)
            .FirstOrDefault(folder => iconPath.StartsWith(
                Path.TrimEndingDirectorySeparator(Path.GetFullPath(folder)) + Path.DirectorySeparatorChar,
                StringComparison.OrdinalIgnoreCase));

    private static async Task<bool> TryLoadCachedIconAsync(BitmapImage image, DispatcherQueue dispatcher, string cachePath)
    {
        if (!File.Exists(cachePath))
            return false;

        try
        {
            using var cached = File.Open(cachePath, FileMode.Open, FileAccess.Read, FileShare.Read | FileShare.Delete);
            await SetBitmapSourceAsync(image, dispatcher, cached);
            return true;
        }
        catch (Exception ex)
        {
            Debug.WriteLine($"Couldn't read cached icon '{cachePath}': {ex.Message}");
            return false;
        }
    }

    internal static Task SetBitmapSourceAsync(BitmapImage image, DispatcherQueue dispatcher, Stream source) =>
        dispatcher.EnqueueAsync(async () =>
        {
            using var stream = source.AsRandomAccessStream();
            await image.SetSourceAsync(stream);
        });

    internal async Task<MemoryStream?> ResizeAsync(Stream file, int width, int height, bool cropToFill)
    {
        string executable = Path.Combine(AppContext.BaseDirectory, "Tools", "ImageMagick", "magick.exe");
        if (!File.Exists(executable))
            return null;

        await _resizeSlots.WaitAsync();
        try
        {
            string size = $"{width}x{height}";
            var startInfo = new ProcessStartInfo(executable)
            {
                UseShellExecute = false,
                CreateNoWindow = true,
                RedirectStandardInput = true,
                RedirectStandardOutput = true,
                RedirectStandardError = true
            };
            foreach (string argument in new[]
            {
                "-", "-colorspace", "RGB", "-filter", "Lanczos", "-resize", size + (cropToFill ? "^" : ">")
            })
            {
                startInfo.ArgumentList.Add(argument);
            }

            if (cropToFill)
            {
                startInfo.ArgumentList.Add("-gravity");
                startInfo.ArgumentList.Add("center");
                startInfo.ArgumentList.Add("-extent");
                startInfo.ArgumentList.Add(size);
            }

            startInfo.ArgumentList.Add("-colorspace");
            startInfo.ArgumentList.Add("sRGB");
            startInfo.ArgumentList.Add("png:-");

            using var process = Process.Start(startInfo);
            if (process is null)
                return null;

            using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(15));
            var output = new MemoryStream();
            try
            {
                var errors = process.StandardError.ReadToEndAsync(timeout.Token);
                await Task.WhenAll(
                    WriteImageInputAsync(file, process, timeout.Token),
                    process.StandardOutput.BaseStream.CopyToAsync(output, timeout.Token),
                    process.WaitForExitAsync(timeout.Token),
                    errors);

                if (process.ExitCode != 0 || output.Length == 0)
                    throw new IOException(await errors);

                output.Position = 0;
                return output;
            }
            catch
            {
                output.Dispose();
                if (!process.HasExited)
                    process.Kill();
                throw;
            }
        }
        catch (Exception ex) when (ex is IOException or OperationCanceledException or InvalidOperationException or System.ComponentModel.Win32Exception)
        {
            Debug.WriteLine($"ImageMagick resize failed: {ex.Message}");
            return null;
        }
        finally
        {
            _resizeSlots.Release();
        }
    }

    private static async Task WriteImageInputAsync(Stream file, Process process, CancellationToken cancellationToken)
    {
        using var input = process.StandardInput.BaseStream;
        await file.CopyToAsync(input, cancellationToken);
    }
}
