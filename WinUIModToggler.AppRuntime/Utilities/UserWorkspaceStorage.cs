using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Serialization;
using WinUIModToggler.AppRuntime.Models;
using WinUIModToggler.AppRuntime.Services;

namespace WinUIModToggler.AppRuntime.Utilities;

[JsonSourceGenerationOptions(
    WriteIndented = true,
    PropertyNamingPolicy = JsonKnownNamingPolicy.CamelCase,
    PropertyNameCaseInsensitive = true)]
[JsonSerializable(typeof(GameProfileSettings))]
[JsonSerializable(typeof(List<CharacterDefinition>))]
[JsonSerializable(typeof(List<DimensionDefinition>))]
internal partial class AppJsonContext : JsonSerializerContext
{
}

internal static class UserWorkspaceStorage
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        // 💡 Encoder Note: We use 'UnsafeRelaxedJsonEscaping' to allow raw non-ASCII text 
        // (e.g., Cyrillic 'Элемент', Chinese '元素') to save directly to disk instead of 
        // encoding into unreadable hex strings like '\u042D'. Because this is a local desktop 
        // application that doesn't render HTML string payloads inside a web browser environment, 
        // the default web-specific XSS security risks do not apply here.
        Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
        PropertyNameCaseInsensitive = true,
        WriteIndented = true,
        // 🎯 Enforces lowercase keys (e.g., "key", "displayName") to match your target format
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        // 🔑 Fix: Tell System.Text.Json where to find compile-time type metadata
        TypeInfoResolver = AppJsonContext.Default
    };

    public static string GamesFolderPath => 
        Path.Combine(AppEnvironmentService.ModTogglerDataPath, "Game Profiles");

    public static List<GameProfile> LoadGameProfiles()
    {
        EnsureGamesFolderExists();

        List<GameProfile> profiles = [];

        foreach (string gameFolderPath in Directory.GetDirectories(GamesFolderPath))
        {
            profiles.Add(
                LoadGameConfigWorkspace(gameFolderPath));
        }

        return profiles;
    }

    public static GameProfile LoadGameConfigWorkspace(
        string gameProfileFolderPath)
    {
        GameProfileSettings config = LoadJson<GameProfileSettings>(
            Path.Combine(gameProfileFolderPath, "GameProfileSettings.json"));

        List<CharacterDefinition> characters =
            LoadJson<List<CharacterDefinition>>(
                Path.Combine(
                    gameProfileFolderPath,
                    "Characters.json"));

        List<DimensionDefinition> dimensions =
            LoadJson<List<DimensionDefinition>>(
                Path.Combine(
                    gameProfileFolderPath,
                    "Dimensions.json"));

        return new GameProfile
        {
            ProfileFolderPath = gameProfileFolderPath,
            Settings = config,
            Characters = characters,
            Dimensions = dimensions
        };
    }

    public static void SaveGameConfigWorkspace(
        GameProfile profile)
    {
        string folder = profile.ProfileFolderPath;

        SaveJson(
            Path.Combine(folder, "GameProfileSettings.json"),
            profile.Settings);

        SaveJson(
            Path.Combine(folder, "Characters.json"),
            profile.Characters);

        SaveJson(
            Path.Combine(folder, "Dimensions.json"),
            profile.Dimensions);
    }

    private static T LoadJson<T>(string path)
    {
        if (!File.Exists(path))
        {
            throw new WorkspaceDataException(
                "Required ModTogglerData file was not found.",
                path);
        }

        string json = File.ReadAllText(path);

        try
        {
            T? result = JsonSerializer.Deserialize<T>(
                json,
                JsonOptions);

            return result
                ?? throw new WorkspaceDataException(
                    "ModTogglerData file is empty or contains null JSON.",
                    path);
        }
        catch (JsonException ex)
        {
            throw new WorkspaceDataException(
                "ModTogglerData file contains invalid JSON.",
                path,
                CreateJsonErrorDetail(ex),
                ex);
        }
    }

    private static void SaveJson<T>(
        string path,
        T data)
    {
        string json = JsonSerializer.Serialize(
            data,
            JsonOptions);

        File.WriteAllText(path, json);
    }

    private static void EnsureGamesFolderExists()
    {
        if (!Directory.Exists(GamesFolderPath))
        {
            throw new WorkspaceDataException(
                "Games folder was not found.",
                GamesFolderPath);
        }
    }

    private static string CreateJsonErrorDetail(
        JsonException exception)
    {
        string location =
            exception.LineNumber is not null
                ? $"Line {exception.LineNumber}, byte {exception.BytePositionInLine}."
                : "Location is unavailable.";

        return $"{location}\n{exception.Message}";
    }
}

internal sealed class WorkspaceDataException : Exception
{
    public WorkspaceDataException(
        string message,
        string path,
        string? detail = null,
        Exception? innerException = null)
        : base(message, innerException)
    {
        Path = path;
        Detail = detail;
    }

    public string Path { get; }

    public string? Detail { get; }
}