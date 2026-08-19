using System.Text.RegularExpressions;
using WinUIModToggler.AppRuntime.Models;

namespace WinUIModToggler.AppRuntime.Utilities;

public static class ModPreviewImages
{
    private const string PreviewPrefix = "card_preview";

    private static readonly HashSet<string> SupportedImageExtensions =
        new(StringComparer.OrdinalIgnoreCase)
        {
            ".png",
            ".jpg",
            ".jpeg",
            ".webp",
            ".bmp"
        };

    public static List<string> FindPreviewImages(string folderPath)
    {
        if (!Directory.Exists(folderPath))
        {
            return [];
        }

        return Directory
            .EnumerateFiles(folderPath)
            .Where(path =>
                SupportedImageExtensions.Contains(Path.GetExtension(path)) &&
                Path.GetFileNameWithoutExtension(path)
                    .StartsWith(PreviewPrefix, StringComparison.OrdinalIgnoreCase))
            .OrderBy(path => ExtractIndex(Path.GetFileNameWithoutExtension(path)))
            .ThenBy(path => path, StringComparer.OrdinalIgnoreCase)
            .ToList();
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

        List<string> tempFiles = [];

        try
        {
            //
            // Stage 1
            // Copy every source into a temporary file first.
            //

            for (int i = 0; i < sourceImagePaths.Count; i++)
            {
                string extension = Path.GetExtension(sourceImagePaths[i]);

                string tempPath = Path.Combine(
                    folderPath,
                    $"{Guid.NewGuid()}{extension}.tmp");

                await using (FileStream source = new(
                    sourceImagePaths[i],
                    FileMode.Open,
                    FileAccess.Read,
                    FileShare.Read))
                await using (FileStream destination = new(
                    tempPath,
                    FileMode.Create,
                    FileAccess.Write,
                    FileShare.None))
                {
                    await source.CopyToAsync(destination);
                }

                tempFiles.Add(tempPath);
            }

            //
            // Stage 2
            // Replace existing previews only after staging succeeded.
            //

            Result deleteResult = await DeleteAllPreviewImages(folderPath);

            if (!deleteResult.IsSuccess)
            {
                return deleteResult;
            }

            //
            // Stage 3
            // Move staged files into final names.
            //

            for (int i = 0; i < tempFiles.Count; i++)
            {
                string extension = Path.GetExtension(sourceImagePaths[i]).ToLowerInvariant();

                string destinationPath = Path.Combine(
                    folderPath,
                    $"{PreviewPrefix}_{i + 1}{extension}");

                File.Move(tempFiles[i], destinationPath);

                tempFiles[i] = destinationPath;
            }

            return Result.Success();
        }
        catch (IOException)
        {
            return Result.Fail(
                "Failed to write preview images because one or more files are currently in use.");
        }
        catch (UnauthorizedAccessException)
        {
            return Result.Fail(
                "The application doesn't have permission to write preview images.");
        }
        finally
        {
            foreach (string path in tempFiles)
            {
                try
                {
                    if (File.Exists(path) &&
                        Path.GetExtension(path).Equals(".tmp", StringComparison.OrdinalIgnoreCase))
                    {
                        File.Delete(path);
                    }
                }
                catch
                {
                    // Ignore cleanup failures.
                }
            }
        }
    }

    public static async Task<Result> DeleteAllPreviewImages(string folderPath)
    {
        foreach (string path in FindPreviewImages(folderPath))
        {
            Result result = await DeleteFileWithRetry(path);

            if (!result.IsSuccess)
            {
                return result;
            }
        }

        return Result.Success();
    }

    private static async Task<Result> DeleteFileWithRetry(string path)
    {
        const int AttemptCount = 3;

        for (int attempt = 1; attempt <= AttemptCount; attempt++)
        {
            try
            {
                File.Delete(path);
                return Result.Success();
            }
            catch (Exception ex) when (
                (ex is IOException || ex is UnauthorizedAccessException) &&
                attempt < AttemptCount)
            {
                await Task.Delay(75);
            }
        }

        return Result.Fail(
            $"Couldn't delete '{Path.GetFileName(path)}' because it is currently being used by another application.");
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
        List<string> previews = FindPreviewImages(folderPath);

        if (previewIndex < 0 || previewIndex >= previews.Count)
        {
            return Result.Fail("The preview image no longer exists.");
        }

        previews[previewIndex] = sourceImagePath;

        return await SavePreviewImages(
            folderPath,
            previews);
    }

    public static async Task<Result> InsertPreviewImage(
        string folderPath,
        int insertIndex,
        string sourceImagePath)
    {
        List<string> previews = FindPreviewImages(folderPath);

        if (insertIndex < 0 || insertIndex > previews.Count)
        {
            return Result.Fail("The insertion position is invalid.");
        }

        previews.Insert(
            insertIndex,
            sourceImagePath);

        return await SavePreviewImages(
            folderPath,
            previews);
    }

    public static async Task<Result> RemovePreviewImage(
        string folderPath,
        int previewIndex)
    {
        List<string> previews = FindPreviewImages(folderPath);

        if (previewIndex < 0 || previewIndex >= previews.Count)
        {
            return Result.Fail("The preview image no longer exists.");
        }

        previews.RemoveAt(previewIndex);

        return await SavePreviewImages(
            folderPath,
            previews);
    }
}