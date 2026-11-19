using System.Text.RegularExpressions;
using WinUIModToggler.AppRuntime.Models;

namespace WinUIModToggler.AppRuntime.Utilities;

public static class ModPreviewImages
{
    private const string PreviewPrefix = "card_preview";
    // Read existing order files until an edit saves the numbered preview slots.
    private const string PreviewOrderFileName = ".modtoggler-preview-order.txt";

    private static readonly HashSet<string> SupportedImageExtensions =
        new(StringComparer.OrdinalIgnoreCase)
        {
            ".png",
            ".jpg",
            ".jpeg",
            ".webp",
            ".bmp"
        };

    public static List<string> FindPreviewImages(string folderPath) =>
        FindPreviewImages(folderPath, allowOrderFallback: true);

    private static List<string> FindPreviewImages(string folderPath, bool allowOrderFallback)
    {
        if (!Directory.Exists(folderPath))
        {
            return [];
        }

        var previews = Directory
            .EnumerateFiles(folderPath)
            .Where(path =>
                SupportedImageExtensions.Contains(Path.GetExtension(path)) &&
                Path.GetFileNameWithoutExtension(path)
                    .StartsWith(PreviewPrefix, StringComparison.OrdinalIgnoreCase))
            .OrderBy(path => ExtractIndex(Path.GetFileNameWithoutExtension(path)))
            .ThenBy(path => path, StringComparer.OrdinalIgnoreCase)
            .ToList();

        string orderPath = Path.Combine(folderPath, PreviewOrderFileName);
        if (previews.Count < 2 || !File.Exists(orderPath))
            return previews;

        try
        {
            var remaining = previews.ToDictionary(path => Path.GetFileName(path), StringComparer.Ordinal);
            List<string> ordered = [];
            foreach (string fileName in File.ReadLines(orderPath))
            {
                if (remaining.Remove(fileName, out var path))
                    ordered.Add(path);
            }

            // Keep legacy filename order for previews added outside the app.
            ordered.AddRange(previews.Where(path => remaining.ContainsKey(Path.GetFileName(path))));
            return ordered;
        }
        catch (Exception ex) when (allowOrderFallback && (ex is IOException or UnauthorizedAccessException))
        {
            return previews;
        }
    }

    private static Result<List<string>> ReadPreviewsForEdit(string folderPath)
    {
        try
        {
            return Result<List<string>>.Success(FindPreviewImages(folderPath, allowOrderFallback: false));
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return Result<List<string>>.Fail("Couldn't read the preview list. The preview order file may be in use.");
        }
    }

    public static async Task<Result> SavePreviewImages(
        string folderPath,
        IReadOnlyList<string> sourceImagePaths)
    {
        if (!Directory.Exists(folderPath))
        {
            return Result.Fail("The mod folder no longer exists.");
        }

        foreach (string path in sourceImagePaths)
        {
            if (!File.Exists(path))
            {
                return Result.Fail(
                    $"Image '{Path.GetFileName(path)}' no longer exists.");
            }

            string extension = Path.GetExtension(path);

            if (!SupportedImageExtensions.Contains(extension))
            {
                return Result.Fail(
                    $"'{Path.GetFileName(path)}' is not a supported image.");
            }
        }

        string stagingDirectory = Path.Combine(folderPath, $".preview-edit-{Guid.NewGuid():N}");
        List<(string StagedPath, string FinalPath)> stagedFiles = [];
        List<(string BackupPath, string OriginalPath)> backups = [];
        int installedCount = 0;
        bool committed = false;

        try
        {
            Directory.CreateDirectory(stagingDirectory);

            for (int i = 0; i < sourceImagePaths.Count; i++)
            {
                string sourcePath = sourceImagePaths[i];
                string extension = Path.GetExtension(sourcePath).ToLowerInvariant();
                string stagedPath = Path.Combine(stagingDirectory, $"{i}.tmp");
                string finalPath = Path.Combine(folderPath, $"{PreviewPrefix}_{i + 1}{extension}");
                stagedFiles.Add((stagedPath, finalPath));

                using FileStream source = File.OpenRead(sourcePath);
                using FileStream destination = File.Create(stagedPath);
                await source.CopyToAsync(destination).ConfigureAwait(false);
            }

            var originalPaths = FindPreviewImages(folderPath, allowOrderFallback: false);
            string orderPath = Path.Combine(folderPath, PreviewOrderFileName);
            if (File.Exists(orderPath))
                originalPaths.Insert(0, orderPath);

            // The newly numbered slots encode the order. Back up the previous order alongside the images.
            foreach (string originalPath in originalPaths)
            {
                string backupPath = Path.Combine(stagingDirectory, Path.GetFileName(originalPath));
                await RetryFileOperationAsync(() => File.Move(originalPath, backupPath)).ConfigureAwait(false);
                backups.Add((backupPath, originalPath));
            }

            foreach (var (stagedPath, finalPath) in stagedFiles)
            {
                File.Move(stagedPath, finalPath);
                installedCount++;
            }

            committed = true;
            return Result.Success();
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            bool restored = true;
            for (int i = 0; i < installedCount; i++)
            {
                restored &= TryFileOperation(() => File.Delete(stagedFiles[i].FinalPath));
            }

            foreach (var (backupPath, originalPath) in backups)
            {
                restored &= TryFileOperation(() => File.Move(backupPath, originalPath));
            }

            if (!restored)
            {
                return Result.Fail($"Couldn't save preview images. Unrestored originals are in '{stagingDirectory}'.");
            }

            return Result.Fail(ex is UnauthorizedAccessException
                ? "The application doesn't have permission to write preview images."
                : "Couldn't write preview images. One or more files may be in use.");
        }
        finally
        {
            foreach (var (stagedPath, _) in stagedFiles)
            {
                TryFileOperation(() => File.Delete(stagedPath));
            }

            if (committed)
            {
                foreach (var (backupPath, _) in backups)
                {
                    TryFileOperation(() => File.Delete(backupPath));
                }
            }

            // A non-empty staging directory may contain originals that could not be restored.
            TryFileOperation(() => Directory.Delete(stagingDirectory));
        }
    }

    private static bool TryFileOperation(Action operation)
    {
        try
        {
            operation();
            return true;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return false;
        }
    }

    private static async Task RetryFileOperationAsync(Action operation)
    {
        const int attemptCount = 3;
        for (int attempt = 1; ; attempt++)
        {
            try
            {
                operation();
                return;
            }
            catch (Exception ex) when (
                (ex is IOException or UnauthorizedAccessException) && attempt < attemptCount)
            {
                await Task.Delay(75).ConfigureAwait(false);
            }
        }
    }

    private static int ExtractIndex(string fileNameWithoutExtension)
    {
        Match match = Regex.Match(
            fileNameWithoutExtension,
            @"card_preview_(\d+)",
            RegexOptions.IgnoreCase);

        return match.Success &&
               int.TryParse(match.Groups[1].Value, out int index)
            ? index
            : int.MaxValue;
    }

    public static async Task<Result> ReplacePreviewImage(
    string folderPath,
    int previewIndex,
    string sourceImagePath)
    {
        var previewList = ReadPreviewsForEdit(folderPath);
        if (previewList.Value is not { } previews)
            return Result.Fail(previewList.ErrorMessage!);

        if (previewIndex < 0 || previewIndex >= previews.Count)
        {
            return Result.Fail("The preview image no longer exists.");
        }

        previews[previewIndex] = sourceImagePath;

        return await SavePreviewImages(
            folderPath,
            previews).ConfigureAwait(false);
    }

    public static async Task<Result> InsertPreviewImage(
        string folderPath,
        int insertIndex,
        string sourceImagePath)
    {
        var previewList = ReadPreviewsForEdit(folderPath);
        if (previewList.Value is not { } previews)
            return Result.Fail(previewList.ErrorMessage!);

        if (insertIndex < 0 || insertIndex > previews.Count)
        {
            return Result.Fail("The insertion position is invalid.");
        }

        previews.Insert(
            insertIndex,
            sourceImagePath);

        return await SavePreviewImages(
            folderPath,
            previews).ConfigureAwait(false);
    }

    public static Task<Result> MovePreviewImage(
        string folderPath,
        int previewIndex,
        int destinationIndex)
    {
        var previewList = ReadPreviewsForEdit(folderPath);
        if (previewList.Value is not { } previews)
            return Task.FromResult(Result.Fail(previewList.ErrorMessage!));

        if (previewIndex < 0 || previewIndex >= previews.Count ||
            destinationIndex < 0 || destinationIndex >= previews.Count)
        {
            return Task.FromResult(Result.Fail("The preview image or its destination no longer exists."));
        }

        if (previewIndex == destinationIndex)
            return Task.FromResult(Result.Success());

        string previewPath = previews[previewIndex];
        previews.RemoveAt(previewIndex);
        previews.Insert(destinationIndex, previewPath);
        return SavePreviewImages(folderPath, previews);
    }

    public static async Task<Result> RemovePreviewImage(
        string folderPath,
        int previewIndex)
    {
        var previewList = ReadPreviewsForEdit(folderPath);
        if (previewList.Value is not { } previews)
            return Result.Fail(previewList.ErrorMessage!);

        if (previewIndex < 0 || previewIndex >= previews.Count)
        {
            return Result.Fail("The preview image no longer exists.");
        }

        string previewPath = previews[previewIndex];
        try
        {
            // Preserve the paths of the surviving previews so their cached bitmaps remain valid.
            await RetryFileOperationAsync(() => File.Delete(previewPath)).ConfigureAwait(false);
            return Result.Success();
        }
        catch (IOException)
        {
            return Result.Fail($"Couldn't delete '{Path.GetFileName(previewPath)}'. The file may be in use.");
        }
        catch (UnauthorizedAccessException)
        {
            return Result.Fail($"The application doesn't have permission to delete '{Path.GetFileName(previewPath)}'.");
        }
    }
}