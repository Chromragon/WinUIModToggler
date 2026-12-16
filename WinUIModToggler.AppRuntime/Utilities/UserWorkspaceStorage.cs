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
[JsonSerializable(typeof(AppPreferences))]
[JsonSerializable(typeof(WorkspaceLocationSettings))]
[JsonSerializable(typeof(GameProfileSettings))]
[JsonSerializable(typeof(List<NamespaceDefinition>))]
[JsonSerializable(typeof(List<DimensionDefinition>))]
[JsonSerializable(typeof(List<SectionDefinition>))]
[JsonSerializable(typeof(CardTheme))]
[JsonSerializable(typeof(List<ModPreset>))]
[JsonSerializable(typeof(GameProfileMixState))]
internal partial class AppJsonContext : JsonSerializerContext
{
}

internal static class UserWorkspaceStorage
{
    internal static readonly JsonSerializerOptions JsonOptions = new()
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

    internal static string AppPreferencesPath(string? workspacePath = null) =>
        Path.Combine(workspacePath ?? AppEnvironmentService.ModTogglerDataPath, "AppSettings.json");

    public static AppPreferences? LoadAppPreferences(string? workspacePath = null)
    {
        string path = AppPreferencesPath(workspacePath);
        var preferences = LoadOptionalJson<AppPreferences>(path);
        if (preferences is null)
            return null;

        if (preferences.ColorPresets is null || preferences.ColorPresets.Any(preset =>
            preset is null || string.IsNullOrWhiteSpace(preset.Id) || string.IsNullOrWhiteSpace(preset.Name)))
        {
            throw new WorkspaceDataException("The color presets in app settings are invalid.", path);
        }
        return preferences;
    }

    public static void SaveAppPreferences(AppPreferences preferences) =>
        SaveJsonAtomically(AppPreferencesPath(), preferences);

    internal static void WriteDefaultAppPreferences(string workspacePath, bool overwrite = false) =>
        SaveJsonAtomically(AppPreferencesPath(workspacePath),
            new AppPreferences { ColorPresets = [.. StarterColorPresets.All] }, overwrite);

    public static List<GameProfile> LoadGameProfiles(string? workspacePath = null)
    {
        string gamesPath = workspacePath is null ? GamesFolderPath : Path.Combine(workspacePath, "Game Profiles");
        if (!Directory.Exists(gamesPath))
            throw new WorkspaceDataException("Games folder was not found.", gamesPath);

        List<GameProfile> profiles = [];

        foreach (string gameFolderPath in Directory.GetDirectories(gamesPath))
        {
            profiles.Add(
                LoadGameConfigWorkspace(gameFolderPath));
        }

        return profiles;
    }

    public static GameProfile LoadGameConfigWorkspace(
    string gameProfileFolderPath)
    {
        string profilePath = Path.Combine(gameProfileFolderPath, "GameProfile.json");
        GameProfileSettings settings = LoadJson<GameProfileSettings>(profilePath);
        if (string.IsNullOrWhiteSpace(settings.ProfileId) || settings.ProfileId is "." or ".." ||
            settings.ProfileId.IndexOfAny(Path.GetInvalidFileNameChars()) >= 0)
        {
            throw new WorkspaceDataException("The game profile ID is invalid.", profilePath);
        }
        if (settings.ModsFolderPath is null || settings.DisabledFolderPrefix is null ||
            settings.DisplayName is null || settings.PrimaryNamespaceRoutingKeyword is null)
        {
            throw new WorkspaceDataException("A required game profile setting is null.", profilePath);
        }

        string namespacesFolderPath = Path.Combine(
            gameProfileFolderPath,
            "Namespaces");

        if (!Directory.Exists(namespacesFolderPath))
        {
            throw new WorkspaceDataException(
                "Namespaces folder was not found.",
                namespacesFolderPath);
        }

        List<NamespaceDefinition> namespaces = [];

        foreach (string namespaceFolderPath in
                 Directory.GetDirectories(namespacesFolderPath))
        {
            string routingKeyword = Path.GetFileName(namespaceFolderPath);

            if (string.IsNullOrWhiteSpace(routingKeyword))
            {
                throw new WorkspaceDataException(
                    "Namespace folder name is invalid.",
                    namespaceFolderPath);
            }

            string dimensionsPath = Path.Combine(namespaceFolderPath, "Dimensions.json");
            List<DimensionDefinition> dimensions = LoadOptionalJson<List<DimensionDefinition>>(dimensionsPath) ?? [];
            if (dimensions.Any(dimension => dimension is null || dimension.Values is null ||
                dimension.Values.Any(value => value is null)))
            {
                throw new WorkspaceDataException("A dimension or its values are null.", dimensionsPath);
            }

            string sectionsPath = Path.Combine(namespaceFolderPath, "Sections.json");
            List<SectionDefinition> sections = LoadOptionalJson<List<SectionDefinition>>(sectionsPath) ?? [];
            if (sections.Any(section => section is null || section.Dimensions is null || section.Targets is null ||
                section.Targets.Any(target => target is null || target.Keywords is null)))
            {
                throw new WorkspaceDataException("A section or its targets are invalid.", sectionsPath);
            }

            namespaces.Add(new NamespaceDefinition
            {
                RoutingKeyword = routingKeyword,
                NamespaceFolderPath = namespaceFolderPath,
                Dimensions = dimensions,
                Sections = sections
            });
        }

        return new GameProfile
        {
            ProfileFolderPath = gameProfileFolderPath,
            Settings = settings,
            Namespaces = namespaces
        };
    }

    public static void SaveGameConfigWorkspace(
        GameProfile profile)
    {
        string folder = profile.ProfileFolderPath;

        SaveJson(
            Path.Combine(folder, "GameProfile.json"),
            profile.Settings);

        string namespacesFolder = Path.Combine(folder, "Namespaces");
        Directory.CreateDirectory(namespacesFolder);

        foreach (NamespaceDefinition namespaceDefinition in profile.Namespaces)
        {
            string namespaceFolderPath = Path.Combine(
                namespacesFolder,
                namespaceDefinition.RoutingKeyword);

            Directory.CreateDirectory(namespaceFolderPath);
            Directory.CreateDirectory(Path.Combine(namespaceFolderPath, "Assets"));

            SaveJson(
                Path.Combine(namespaceFolderPath, "Dimensions.json"),
                namespaceDefinition.Dimensions);

            SaveJson(
                Path.Combine(namespaceFolderPath, "Sections.json"),
                namespaceDefinition.Sections);
        }
    }

    internal static void SaveGameProfileSettings(GameProfile profile) =>
        SaveJsonAtomically(Path.Combine(profile.ProfileFolderPath, "GameProfile.json"), profile.Settings);

    internal static T LoadJson<T>(string path)
    {
        try
        {
            return DeserializeJson<T>(path, File.ReadAllText(path));
        }
        catch (Exception ex) when (ex is FileNotFoundException or DirectoryNotFoundException)
        {
            throw new WorkspaceDataException(
                "Required ModTogglerData file was not found.",
                path, innerException: ex);
        }
    }

    internal static T? LoadOptionalJson<T>(string path) where T : class
    {
        try
        {
            return DeserializeJson<T>(path, File.ReadAllText(path));
        }
        catch (Exception ex) when (ex is FileNotFoundException or DirectoryNotFoundException)
        {
            return null;
        }
    }

    private static T DeserializeJson<T>(string path, string json)
    {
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
                $"{Path.GetFileName(path)} contains invalid JSON.",
                path,
                CreateJsonErrorDetail(ex),
                ex);
        }
    }

    internal static string SerializeJson<T>(T data)
    {
        return JsonSerializer.Serialize(
            data,
            JsonOptions);
    }

    internal static void SaveJson<T>(
        string path,
        T data)
    {
        string json = JsonSerializer.Serialize(
            data,
            JsonOptions);

        File.WriteAllText(path, json);
    }

    internal static void SaveJsonAtomically<T>(string path, T data, bool overwrite = true)
    {
        string temporaryPath = Path.Combine(Path.GetDirectoryName(path)!, Path.GetRandomFileName());
        try
        {
            SaveJson(temporaryPath, data);
            File.Move(temporaryPath, path, overwrite);
        }
        finally
        {
            File.Delete(temporaryPath);
        }
    }

    public static string GetProfilePresetsDirectory(string profileId, string? workspacePath = null) =>
        Path.Combine(workspacePath ?? AppEnvironmentService.ModTogglerDataPath, "Presets", profileId);

    public static List<ModPreset> LoadPresets(string profileId, string? workspacePath = null)
    {
        if (string.IsNullOrWhiteSpace(profileId))
            return [];

        string path = Path.Combine(GetProfilePresetsDirectory(profileId, workspacePath), "Presets.json");
        var presets = LoadOptionalJson<List<ModPreset>>(path) ?? [];
        if (presets.Any(preset => preset is null || string.IsNullOrWhiteSpace(preset.Id) ||
            preset.ModNormalizedFolderNames is null) ||
            presets.Select(preset => preset.Id).Distinct(StringComparer.OrdinalIgnoreCase).Count() != presets.Count)
        {
            throw new WorkspaceDataException("The presets file contains invalid presets or duplicate IDs.", path);
        }
        return presets;
    }

    public static void SavePresets(string profileId, List<ModPreset> presets)
    {
        if (string.IsNullOrWhiteSpace(profileId))
            return;

        string dir = GetProfilePresetsDirectory(profileId);
        Directory.CreateDirectory(dir);
        SaveJsonAtomically(Path.Combine(dir, "Presets.json"), presets);
    }

    public static GameProfileMixState LoadMixState(string profileId, string? workspacePath = null)
    {
        if (string.IsNullOrWhiteSpace(profileId))
            return new GameProfileMixState();

        string path = Path.Combine(GetProfilePresetsDirectory(profileId, workspacePath), "MixState.json");
        var mix = LoadOptionalJson<GameProfileMixState>(path) ?? new GameProfileMixState();
        if (mix.Layers is null || mix.LastExpectedEnabledMods is null ||
            mix.Layers.Any(layer => layer is null || layer.AddedMods is null || layer.RemovedMods is null))
        {
            throw new WorkspaceDataException("The selection state contains invalid layers.", path);
        }
        return mix;
    }

    public static void SaveMixState(string profileId, GameProfileMixState mixState)
    {
        if (string.IsNullOrWhiteSpace(profileId))
            return;

        string dir = GetProfilePresetsDirectory(profileId);
        Directory.CreateDirectory(dir);
        SaveJsonAtomically(Path.Combine(dir, "MixState.json"), mixState);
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
