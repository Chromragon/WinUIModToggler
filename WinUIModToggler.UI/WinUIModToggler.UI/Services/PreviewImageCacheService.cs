using CommunityToolkit.WinUI;
using Microsoft.UI.Dispatching;
using Microsoft.UI.Xaml.Media.Imaging;
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using WinUIModToggler.AppRuntime.Models;
using WinUIModToggler.AppRuntime.Services;
using WinUIModToggler.AppRuntime.Utilities;
using WinUIModToggler.UI.Utilities;

namespace WinUIModToggler.UI.Services;

public sealed class PreviewImageCacheService
{
    private readonly AppRuntimeContext _runtime;
    private readonly SemaphoreSlim _previewResizeSlots = new(2);
    private readonly Dictionary<PreviewCacheKey, (BitmapImage Image, Task<bool> Load)> _cache = [];
    private int _activeLoads;
    private TaskCompletionSource? _loadsFinished;

    public PreviewImageCacheService(AppRuntimeContext runtime)
    {
        _runtime = runtime;
    }

    public BitmapImage? Get(
        string? imagePath,
        double? viewportWidth = null,
        double? viewportHeight = null) =>
        GetEntry(imagePath, viewportWidth, viewportHeight)?.Image;

    public async Task<BitmapImage?> GetLoadedAsync(string imagePath, double viewportWidth, double viewportHeight)
    {
        var entry = GetEntry(imagePath, viewportWidth, viewportHeight);
        return entry is { } preview && await preview.Load ? preview.Image : null;
    }

    internal Task WarmProfilePreviewsAsync(
        DispatcherQueue dispatcher, GameProfile profile, IReadOnlyList<ParsedMod> mods, CancellationToken cancellationToken)
    {
        if (!ReferenceEquals(_runtime.CurrentGameProfile, profile) || cancellationToken.IsCancellationRequested)
            return Task.CompletedTask;

        var folders = mods.Select(mod => mod.FolderPath).ToArray();
        var (width, height) = CardThemeLayoutHelper.ResolveFlipViewDimensions(_runtime.GetCurrentCardTheme());

        // Directory enumeration runs off the UI thread. Bitmap creation and cache access stay on it.
        return Task.Run(async () =>
        {
            foreach (string folder in folders)
            {
                cancellationToken.ThrowIfCancellationRequested();
                if (!ReferenceEquals(_runtime.CurrentGameProfile, profile))
                    return;

                string? path;
                try
                {
                    path = ModPreviewImages.FindPreviewImages(folder).FirstOrDefault();
                }
                catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
                {
                    Debug.WriteLine($"Couldn't find previews in '{folder}': {ex.Message}");
                    continue;
                }

                if (path is not null && !await WarmPreviewWhenIdleAsync(
                    dispatcher, profile, path, width, height, cancellationToken))
                {
                    return;
                }
            }
        }, cancellationToken);
    }

    private async Task<bool> WarmPreviewWhenIdleAsync(
        DispatcherQueue dispatcher, GameProfile profile, string path, double width, double height,
        CancellationToken cancellationToken)
    {
        while (true)
        {
            var (work, started) = await dispatcher.EnqueueAsync<(Task? Work, bool Started)>(() =>
            {
                if (cancellationToken.IsCancellationRequested || !ReferenceEquals(_runtime.CurrentGameProfile, profile))
                    return (null, false);

                // Let requests from realized cards finish before opening another speculative bitmap.
                if (_activeLoads > 0)
                    return ((_loadsFinished ??= new(TaskCreationOptions.RunContinuationsAsynchronously)).Task, false);

                return (WarmPreviewAsync(path, width, height), true);
            }, DispatcherQueuePriority.Low).WaitAsync(cancellationToken);

            if (work is null)
                return false;

            await work.WaitAsync(cancellationToken);
            if (started)
                return true;
        }
    }

    private async Task WarmPreviewAsync(string path, double width, double height)
    {
        var key = CreateKey(path, width, height);
        if (_cache.ContainsKey(key))
            return;

        var entry = GetOrCreateEntry(path, key);
        // A folder can move between discovery and decode. Let a later card retry its current path.
        if (!await entry.Load && _cache.TryGetValue(key, out var current) && ReferenceEquals(current.Image, entry.Image))
            _cache.Remove(key);
    }

    private (BitmapImage Image, Task<bool> Load)? GetEntry(
        string? imagePath,
        double? viewportWidth,
        double? viewportHeight)
    {
        if (string.IsNullOrWhiteSpace(imagePath))
            return null;

        return GetOrCreateEntry(imagePath, CreateKey(imagePath, viewportWidth, viewportHeight));
    }

    private PreviewCacheKey CreateKey(string path, double? viewportWidth, double? viewportHeight)
    {
        var (width, height) = ResolveTargetDimensions(viewportWidth, viewportHeight);
        double scale = App.MainWindow?.Content?.XamlRoot?.RasterizationScale ?? 1.0;
        return new PreviewCacheKey(
            NormalizeKey(path),
            Math.Max(1, (int)Math.Ceiling(width * scale)),
            Math.Max(1, (int)Math.Ceiling(height * scale)));
    }

    private (BitmapImage Image, Task<bool> Load) GetOrCreateEntry(string imagePath, PreviewCacheKey key)
    {
        if (_cache.TryGetValue(key, out var entry))
            return entry;

        var image = new BitmapImage();

        // Temporarily let WinUI choose the decode size for the preview sharpness comparison.
        // var (decodeWidth, decodeHeight) = ResolveDecodeDimensions(imagePath, key.TargetWidth, key.TargetHeight);
        // if (decodeWidth is int width)
        //     image.DecodePixelWidth = width;
        // if (decodeHeight is int height)
        //     image.DecodePixelHeight = height;

        entry = (image, LoadFromFileAsync(image, imagePath, key));
        _cache[key] = entry;
        return entry;
    }

    private async Task<bool> LoadFromFileAsync(BitmapImage image, string imagePath, PreviewCacheKey key)
    {
        var dispatcher = image.DispatcherQueue;
        _activeLoads++;
        try
        {
            // Keep the original open across the resize so a rename cannot invalidate this load.
            using var file = File.Open(imagePath, FileMode.Open, FileAccess.Read, FileShare.Read | FileShare.Delete);
            using var resized = await Task.Run(() => ResizePreviewAsync(file, key)).ConfigureAwait(false);

            await dispatcher.EnqueueAsync(async () =>
            {
                file.Position = 0;
                using var stream = (resized as Stream ?? file).AsRandomAccessStream();
                await image.SetSourceAsync(stream);
            }).ConfigureAwait(false);
            return true;
        }
        catch (Exception ex)
        {
            Debug.WriteLine($"Couldn't decode preview '{imagePath}': {ex.Message}");
            return false;
        }
        finally
        {
            if (dispatcher.HasThreadAccess)
                CompletePreviewLoad();
            else
                dispatcher.TryEnqueue(CompletePreviewLoad);
        }
    }

    private void CompletePreviewLoad()
    {
        if (--_activeLoads == 0)
        {
            _loadsFinished?.TrySetResult();
            _loadsFinished = null;
        }
    }

    private async Task<MemoryStream?> ResizePreviewAsync(FileStream file, PreviewCacheKey key)
    {
        string executable = Path.Combine(AppContext.BaseDirectory, "Tools", "ImageMagick", "magick.exe");
        if (!File.Exists(executable))
            return null;

        await _previewResizeSlots.WaitAsync();
        try
        {
            string size = $"{key.TargetWidth}x{key.TargetHeight}";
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
                "-", "-colorspace", "RGB", "-filter", "Lanczos", "-resize", size + "^",
                "-gravity", "center", "-extent", size, "-colorspace", "sRGB", "png:-"
            })
            {
                startInfo.ArgumentList.Add(argument);
            }

            using var process = Process.Start(startInfo);
            if (process is null)
                return null;

            using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(15));
            var output = new MemoryStream();
            try
            {
                var errors = process.StandardError.ReadToEndAsync(timeout.Token);
                await Task.WhenAll(
                    WritePreviewInputAsync(file, process, timeout.Token),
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
            Debug.WriteLine($"ImageMagick preview resize failed: {ex.Message}");
            return null;
        }
        finally
        {
            _previewResizeSlots.Release();
        }
    }

    private static async Task WritePreviewInputAsync(FileStream file, Process process, CancellationToken cancellationToken)
    {
        using var input = process.StandardInput.BaseStream;
        await file.CopyToAsync(input, cancellationToken);
    }

    public bool TryRemapMove(
        IReadOnlyList<string> previousPaths,
        IReadOnlyList<string> currentPaths,
        int fromIndex,
        int toIndex)
    {
        if (previousPaths.Count != currentPaths.Count ||
            fromIndex < 0 || fromIndex >= previousPaths.Count ||
            toIndex < 0 || toIndex >= currentPaths.Count)
        {
            return false;
        }

        var sources = previousPaths.Select(NormalizeKey).ToList();
        string movedPath = sources[fromIndex];
        sources.RemoveAt(fromIndex);
        sources.Insert(toIndex, movedPath);

        var destinations = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var pathMap = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        for (int index = 0; index < sources.Count; index++)
        {
            string destination = NormalizeKey(currentPaths[index]);
            if (!pathMap.TryAdd(sources[index], destination) || !destinations.Add(destination))
                return false;
        }

        var entries = _cache
            .Where(pair => pathMap.ContainsKey(pair.Key.Path) || destinations.Contains(pair.Key.Path))
            .ToArray();

        // Save all entries before changing any of the keys, which may overlap.
        foreach (var pair in entries)
            _cache.Remove(pair.Key);

        foreach (var pair in entries)
        {
            if (pathMap.TryGetValue(pair.Key.Path, out var destination))
                _cache[pair.Key with { Path = destination }] = pair.Value;
        }

        return true;
    }

    /// <summary>
    /// Removes all cached preview variants for a given image path.
    /// Call this after replacing or deleting a preview image.
    /// </summary>
    public void Invalidate(string? imagePath)
    {
        if (string.IsNullOrWhiteSpace(imagePath))
            return;

        string normalizedPath = NormalizeKey(imagePath);
        foreach (PreviewCacheKey key in _cache.Keys
            .Where(k => string.Equals(k.Path, normalizedPath, StringComparison.OrdinalIgnoreCase))
            .ToList())
        {
            _cache.Remove(key);
        }
    }

    public void Clear()
    {
        _cache.Clear();
    }

    private (int Width, int Height) ResolveTargetDimensions(
        double? viewportWidth,
        double? viewportHeight)
    {
        bool hasWidth = IsValidDimension(viewportWidth);
        bool hasHeight = IsValidDimension(viewportHeight);

        if (hasWidth && hasHeight)
        {
            return (
                Math.Max(1, (int)Math.Ceiling(viewportWidth!.Value)),
                Math.Max(1, (int)Math.Ceiling(viewportHeight!.Value)));
        }

        var currentStyle = _runtime.GetCurrentCardTheme();
        var (styleWidth, styleHeight) = CardThemeLayoutHelper.ResolveFlipViewDimensions(currentStyle);

        double resolvedWidth = hasWidth ? viewportWidth!.Value : styleWidth;
        double resolvedHeight = hasHeight ? viewportHeight!.Value : styleHeight;

        return (
            Math.Max(1, (int)Math.Ceiling(resolvedWidth)),
            Math.Max(1, (int)Math.Ceiling(resolvedHeight)));
    }

    private static (int? Width, int? Height) ResolveDecodeDimensions(
        string imagePath,
        int targetWidth,
        int targetHeight)
    {
        if (ImageHeaderReader.TryGetPixelSize(imagePath, out int srcWidth, out int srcHeight) &&
            srcWidth > 0 &&
            srcHeight > 0)
        {
            if (srcWidth <= targetWidth && srcHeight <= targetHeight)
                return (null, null);

            // Decode along the axis constraining Stretch.UniformToFill so the other
            // decoded axis still meets or exceeds target bounds without upscaling.
            if (srcWidth * (long)targetHeight >= targetWidth * (long)srcHeight)
                return srcHeight > targetHeight ? (null, targetHeight) : (null, null);

            return srcWidth > targetWidth ? (targetWidth, null) : (null, null);
        }

        return targetHeight >= targetWidth
            ? (null, targetHeight)
            : (targetWidth, null);
    }

    private static bool IsValidDimension(double? value) =>
        value is double d && !double.IsNaN(d) && !double.IsInfinity(d) && d > 0.0;

    private static string NormalizeKey(string path)
    {
        path = Path.GetFullPath(path);

        var directory = Path.GetDirectoryName(path)!;
        var fileName = Path.GetFileName(path);

        var parent = Path.GetDirectoryName(directory)!;
        var modFolder = Path.GetFileName(directory);

        const string disabledPrefix = "DISABLED ";

        if (modFolder.StartsWith(disabledPrefix, StringComparison.Ordinal))
            modFolder = modFolder[disabledPrefix.Length..];

        return Path.Combine(parent, modFolder, fileName);
    }

    private readonly record struct PreviewCacheKey(string Path, int TargetWidth, int TargetHeight)
    {
        public bool Equals(PreviewCacheKey other) =>
            TargetWidth == other.TargetWidth &&
            TargetHeight == other.TargetHeight &&
            string.Equals(Path, other.Path, StringComparison.OrdinalIgnoreCase);

        public override int GetHashCode() =>
            HashCode.Combine(
                StringComparer.OrdinalIgnoreCase.GetHashCode(Path),
                TargetWidth,
                TargetHeight);
    }
}
