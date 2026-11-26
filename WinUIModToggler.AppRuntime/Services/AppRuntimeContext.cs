using System.Collections.ObjectModel;
using System.Diagnostics;
using System.Reactive;
using System.Reactive.Linq;
using System.Reactive.Subjects;
using WinUIModToggler.AppRuntime.Models;
using WinUIModToggler.AppRuntime.Utilities;

namespace WinUIModToggler.AppRuntime.Services;

public sealed class AppRuntimeContext
{
    // ===========================================================================
    // 🛑 INFRASTRUCTURE & SUBSCRIPTIONS
    // ===========================================================================

    private IDisposable? _watcherSubscription;
    private readonly SemaphoreSlim _modOperationLock = new(1, 1);

    // ===========================================================================
    // 🧪 REACTIVE STATE (BehaviorSubjects cache latest state for sync checks)
    // ===========================================================================

    private readonly BehaviorSubject<bool> _isModifyingFiles = new(false);
    private readonly BehaviorSubject<GameProfile?> _selectedGameProfile = new(null);
    private readonly BehaviorSubject<(GameProfile? Profile, IReadOnlyList<ParsedMod> Mods)> _profileSelectionMods = new((null, []));
    private readonly BehaviorSubject<List<GameProfile>> _gameProfiles = new([]);
    private readonly BehaviorSubject<List<CardTheme>> _cardThemes = new([]);
    private readonly IObservable<List<GameProfile>> _enabledGameProfiles;
    private readonly BehaviorSubject<ObservableCollection<ParsedMod>> _parsedMods = new([]);
    private readonly BehaviorSubject<ObservableCollection<UnresolvedMod>> _unresolvedMods = new([]);
    private readonly BehaviorSubject<List<ModPreset>> _presets = new([]);
    private readonly BehaviorSubject<SelectionMixSnapshot> _mixSnapshot = new(SelectionMixSnapshot.Empty);
    private readonly Subject<Unit> _modStatesChanged = new();
    private readonly Subject<ModPreviewChange> _modPreviewsChanged = new();
    private GameProfileMixState _mixState = new();

    private static readonly TimeSpan FileWatcherGracePeriod = TimeSpan.FromMilliseconds(250);

    private readonly IObservable<bool> WatcherGate;
       

    // ===========================================================================
    // 📢 PUBLIC OBSERVABLE STREAMS
    // ===========================================================================

    public IObservable<GameProfile?> SelectedGameProfile => _selectedGameProfile;
    public GameProfile? CurrentGameProfile => _selectedGameProfile.Value;
    public IObservable<(GameProfile? Profile, IReadOnlyList<ParsedMod> Mods)> ProfileSelectionMods =>
        _profileSelectionMods.AsObservable();
    public IObservable<List<GameProfile>> GameProfiles => _gameProfiles;
    public IObservable<List<CardTheme>> CardThemes => _cardThemes;
    public IObservable<List<GameProfile>> EnabledGameProfiles =>
    _enabledGameProfiles;
    public IObservable<ObservableCollection<ParsedMod>> ParsedMods => _parsedMods;
    public IObservable<ObservableCollection<UnresolvedMod>> UnresolvedMods => _unresolvedMods;
    public IObservable<List<ModPreset>> Presets => _presets;
    public List<ModPreset> CurrentPresets => _presets.Value;
    public IObservable<SelectionMixSnapshot> MixSnapshot => _mixSnapshot;
    public SelectionMixSnapshot CurrentMixSnapshot => _mixSnapshot.Value;
    public IObservable<Unit> ModStatesChanged => _modStatesChanged;
    public IObservable<ModPreviewChange> ModPreviewsChanged => _modPreviewsChanged.AsObservable();

    // ===========================================================================
    // 
    // ===========================================================================

    public List<GameProfile> GetGameProfiles()
    {
        return _gameProfiles.Value;
    }

    private IReadOnlyDictionary<string, CardTheme>? _cardThemesCache;

    public IReadOnlyDictionary<string, CardTheme> GetCardThemes() => _cardThemesCache ??= CardThemeStorage.LoadAll();

    public void InvalidateCardThemesCache() => _cardThemesCache = null;

    private void PublishCardThemes()
    {
        _cardThemes.OnNext(GetCardThemes().Values.ToList());
    }

    public CardTheme LoadDefaultCardTheme()
    {
        var themes = GetCardThemes();
        if (themes.TryGetValue("default", out var defaultTheme))
            return defaultTheme;

        if (themes.Values.FirstOrDefault() is { } first)
            return first;

        return CardThemeStorage.LoadDefaultOrFirst();
    }

    public CardTheme LoadCardThemeForEditing(string? themeId)
    {
        var themes = GetCardThemes();
        var theme = !string.IsNullOrWhiteSpace(themeId) && themes.TryGetValue(themeId, out var matched)
            ? matched
            : LoadDefaultCardTheme();

        if (!string.IsNullOrWhiteSpace(theme.FolderPath) && Directory.Exists(theme.FolderPath))
        {
            return CardThemeStorage.LoadFromDirectory(theme.FolderPath);
        }

        return theme;
    }

    public CardTheme GetCurrentCardTheme()
    {
        var profile = CurrentGameProfile;
        var themeId = profile?.Settings.SelectedCardThemeId;
        var themes = GetCardThemes();
        if (!string.IsNullOrWhiteSpace(themeId) && themes.TryGetValue(themeId, out var theme))
        {
            return theme;
        }

        return LoadDefaultCardTheme();
    }

    public void SaveCardTheme(CardTheme theme)
    {
        var themes = GetCardThemes();
        if (themes.TryGetValue(theme.Id, out var latest) && !string.IsNullOrWhiteSpace(latest.DisplayName))
        {
            theme.DisplayName = latest.DisplayName;
        }

        CardThemeStorage.Save(theme);
        InvalidateCardThemesCache();
        PublishCardThemes();
    }

    public string SerializeCardThemeSnapshot(CardTheme theme) =>
        CardThemeStorage.SerializeComparisonSnapshot(theme);

    public CardTheme CreateCardTheme(string displayName)
    {
        var cleanedName = displayName.Trim();
        var existingThemes = GetCardThemes();

        var themeId = SlugHelper.GenerateSlug(
            cleanedName,
            proposedId => !existingThemes.ContainsKey(proposedId));

        var folderPath = BuildUniqueDirectoryPath(AppEnvironmentService.CardThemesFolderPath, cleanedName, "New Card Theme");
        var theme = CardThemeStorage.CreateDefaultTheme(folderPath);
        theme.Id = themeId;
        theme.DisplayName = cleanedName;

        CardThemeStorage.EnsureDefaultAssets(folderPath);
        CardThemeStorage.Save(theme);
        InvalidateCardThemesCache();
        PublishCardThemes();

        return theme;
    }

    public void RenameCardTheme(string themeId, string newDisplayName)
    {
        var themes = GetCardThemes();
        if (!themes.TryGetValue(themeId, out var theme))
            return;

        theme.DisplayName = newDisplayName.Trim();
        SaveCardTheme(theme);
    }

    public void DeleteCardTheme(string themeId)
    {
        if (string.Equals(themeId, "default", StringComparison.OrdinalIgnoreCase))
            return;

        var themes = GetCardThemes();
        if (!themes.TryGetValue(themeId, out var theme))
            return;

        if (!string.IsNullOrWhiteSpace(theme.FolderPath) && Directory.Exists(theme.FolderPath))
        {
            DeleteDirectoryWithRetry(theme.FolderPath);
        }

        bool profilesModified = false;
        foreach (var profile in _gameProfiles.Value)
        {
            if (string.Equals(profile.Settings.SelectedCardThemeId, themeId, StringComparison.OrdinalIgnoreCase))
            {
                profile.Settings.SelectedCardThemeId = "default";
                SaveProfileToDisk(profile);
                profilesModified = true;
            }
        }

        InvalidateCardThemesCache();
        PublishCardThemes();

        if (profilesModified)
        {
            _gameProfiles.OnNext(_gameProfiles.Value.ToList());
        }
    }

    public CardTheme DuplicateCardTheme(string sourceThemeId, string newDisplayName)
    {
        var themes = GetCardThemes();
        if (!themes.TryGetValue(sourceThemeId, out var sourceTheme)
            || string.IsNullOrWhiteSpace(sourceTheme.FolderPath)
            || !Directory.Exists(sourceTheme.FolderPath))
        {
            throw new DirectoryNotFoundException("The source card theme folder does not exist.");
        }

        var cleanedName = newDisplayName.Trim();
        var themeId = SlugHelper.GenerateSlug(
            cleanedName,
            proposedId => !themes.ContainsKey(proposedId));

        var targetFolderPath = BuildUniqueDirectoryPath(
            AppEnvironmentService.CardThemesFolderPath,
            cleanedName,
            "New Card Theme");

        try
        {
            CopyDirectoryRecursive(sourceTheme.FolderPath, targetFolderPath);
            Directory.CreateDirectory(Path.Combine(targetFolderPath, "Assets"));

            var duplicatedTheme = CardThemeStorage.LoadFromDirectory(targetFolderPath);
            duplicatedTheme.FolderPath = targetFolderPath;
            duplicatedTheme.Id = themeId;
            duplicatedTheme.DisplayName = cleanedName;

            CardThemeStorage.Save(duplicatedTheme);
            InvalidateCardThemesCache();
            PublishCardThemes();

            return duplicatedTheme;
        }
        catch
        {
            DeleteDirectoryWithRetry(targetFolderPath);
            throw;
        }
    }

    public Task ExportCardThemeAsync(string themeId, string destinationFilePath)
    {
        var themes = GetCardThemes();
        if (!themes.TryGetValue(themeId, out var theme))
        {
            throw new KeyNotFoundException($"Card theme '{themeId}' was not found.");
        }

        return Task.Run(() => CardThemePackage.Export(theme.FolderPath, destinationFilePath));
    }

    public async Task<CardTheme> ImportCardThemeAsync(string packageFilePath)
    {
        var existingThemes = GetCardThemes();
        var existingThemeIds = existingThemes.Keys.ToList();
        var existingDisplayNames = existingThemes.Values.Select(t => t.DisplayName).ToList();

        var importedTheme = await Task.Run(() =>
        {
            var peekedManifest = CardThemePackage.PeekManifest(packageFilePath);
            var resolvedDisplayName = CardThemePackage.ResolveImportedDisplayName(
                peekedManifest.DisplayName,
                existingDisplayNames);
            var targetFolderPath = BuildUniqueDirectoryPath(
                AppEnvironmentService.CardThemesFolderPath,
                resolvedDisplayName,
                "Imported Card Theme");

            return CardThemePackage.Import(
                packageFilePath,
                targetFolderPath,
                existingThemeIds,
                existingDisplayNames);
        });

        InvalidateCardThemesCache();
        PublishCardThemes();

        return importedTheme;
    }

    private static void CopyDirectoryRecursive(string sourceDir, string destinationDir)
    {
        Directory.CreateDirectory(destinationDir);

        foreach (var filePath in Directory.EnumerateFiles(sourceDir))
        {
            var destFilePath = Path.Combine(destinationDir, Path.GetFileName(filePath));
            File.Copy(filePath, destFilePath, overwrite: true);
        }

        foreach (var subDirPath in Directory.EnumerateDirectories(sourceDir))
        {
            var destSubDirPath = Path.Combine(destinationDir, Path.GetFileName(subDirPath));
            CopyDirectoryRecursive(subDirPath, destSubDirPath);
        }
    }

    public void ImportCardThemeAsset(CardTheme theme, string sourceFilePath)
    {
        if (string.IsNullOrWhiteSpace(theme.FolderPath) || !File.Exists(sourceFilePath))
            return;

        string assetsDir = Path.Combine(theme.FolderPath, "Assets");
        Directory.CreateDirectory(assetsDir);

        string destPath = Path.Combine(assetsDir, Path.GetFileName(sourceFilePath));
        File.Copy(sourceFilePath, destPath, overwrite: true);
        CardThemeStorage.RefreshAssetsMetadata(theme);
        InvalidateCardThemesCache();
    }

    public void DeleteCardThemeAsset(CardTheme theme, string fileName)
    {
        if (string.IsNullOrWhiteSpace(theme.FolderPath) || string.IsNullOrWhiteSpace(fileName))
            return;

        string filePath = Path.Combine(theme.FolderPath, "Assets", fileName);
        if (File.Exists(filePath))
        {
            File.Delete(filePath);
        }
        CardThemeStorage.RefreshAssetsMetadata(theme);
        InvalidateCardThemesCache();
    }

    public GameProfile CreateGameProfile(string displayName)
    {
        var cleanedName = displayName.Trim();

        // 1. Generate unique profileId via SlugHelper
        var profileId = SlugHelper.GenerateSlug(
            cleanedName,
            proposedId => !_gameProfiles.Value.Any(p =>
                string.Equals(p.Settings.ProfileId, proposedId, StringComparison.OrdinalIgnoreCase)));

        // 2. Generate safe folder name
        var profileFolderPath = BuildUniqueDirectoryPath(UserWorkspaceStorage.GamesFolderPath, cleanedName, "New Game Profile");

        Directory.CreateDirectory(profileFolderPath);
        Directory.CreateDirectory(Path.Combine(profileFolderPath, "Assets"));
        Directory.CreateDirectory(Path.Combine(profileFolderPath, "Namespaces"));

        var settings = new GameProfileSettings
        {
            ProfileId = profileId,
            DisplayName = cleanedName,
            DisabledFolderPrefix = "DISABLED ",
            ModsFolderPath = string.Empty,
            IsProfileEnabled = false,
            SelectedCardThemeId = "default",
            PrimaryNamespaceRoutingKeyword = string.Empty
        };

        var profile = new GameProfile
        {
            ProfileFolderPath = profileFolderPath,
            Settings = settings,
            Namespaces = []
        };

        SaveProfileToDisk(profile);

        var updatedProfiles = _gameProfiles.Value.ToList();
        updatedProfiles.Add(profile);
        _gameProfiles.OnNext(updatedProfiles);

        return profile;
    }

    public void DeleteGameProfile(string profileId)
    {
        var targetProfile = _gameProfiles.Value.FirstOrDefault(p => p.Settings.ProfileId == profileId);
        if (targetProfile == null)
        {
            return;
        }

        var updatedProfiles = _gameProfiles.Value
            .Where(p => p.Settings.ProfileId != profileId)
            .ToList();

        if (_selectedGameProfile.Value?.Settings.ProfileId == profileId)
        {
            var nextProfile = updatedProfiles.FirstOrDefault(p => p.Settings.IsProfileEnabled);
            if (nextProfile != null)
            {
                SelectGameProfile(nextProfile);
            }
            else
            {
                ClearSelectedGame();
            }
        }

        if (Directory.Exists(targetProfile.ProfileFolderPath))
        {
            DeleteDirectoryWithRetry(targetProfile.ProfileFolderPath);
        }

        _gameProfiles.OnNext(updatedProfiles);
    }

    public Task ExportGameProfileAsync(string profileId, string destinationFilePath)
    {
        var profile = GetGameProfile(profileId);
        return Task.Run(() => GameProfilePackage.Export(profile.ProfileFolderPath, destinationFilePath));
    }

    public GameProfile ImportGameProfile(string packageFilePath)
    {
        var existingProfileIds = _gameProfiles.Value.Select(p => p.Settings.ProfileId).ToList();

        var peekedSettings = GameProfilePackage.PeekSettings(packageFilePath);
        var profileFolderPath = BuildUniqueDirectoryPath(UserWorkspaceStorage.GamesFolderPath, peekedSettings.DisplayName, "New Game Profile");

        GameProfilePackage.Import(packageFilePath, profileFolderPath, existingProfileIds);

        var profile = UserWorkspaceStorage.LoadGameConfigWorkspace(profileFolderPath);

        var updatedProfiles = _gameProfiles.Value.ToList();
        updatedProfiles.Add(profile);
        _gameProfiles.OnNext(updatedProfiles);

        return profile;
    }

    public Task<GameProfile> ImportGameProfileAsync(string packageFilePath)
    {
        return Task.Run(() => ImportGameProfile(packageFilePath));
    }

    private static void DeleteDirectoryWithRetry(string directoryPath)
    {
        const int maxAttempts = 3;
        for (int attempt = 1; attempt <= maxAttempts; attempt++)
        {
            try
            {
                if (Directory.Exists(directoryPath))
                {
                    Directory.Delete(directoryPath, recursive: true);
                }
                return;
            }
            catch (Exception ex) when ((ex is IOException || ex is UnauthorizedAccessException) && attempt < maxAttempts)
            {
                Thread.Sleep(100);
            }
        }
    }

    private static string BuildUniqueDirectoryPath(string parentDirectory, string displayName, string fallbackName)
    {
        var safeFolderName = ToSafeFolderName(displayName, fallbackName);
        var baseFolderPath = Path.Combine(parentDirectory, safeFolderName);
        var candidatePath = baseFolderPath;
        int folderCounter = 1;
        while (Directory.Exists(candidatePath))
        {
            candidatePath = $"{baseFolderPath}_{folderCounter++}";
        }

        return candidatePath;
    }

    private static string ToSafeFolderName(string name, string fallbackName = "New Game Profile")
    {
        var invalidChars = Path.GetInvalidFileNameChars();
        var sanitized = string.Concat(name.Select(c => invalidChars.Contains(c) ? ' ' : c));
        sanitized = System.Text.RegularExpressions.Regex.Replace(sanitized, @"\s+", " ").Trim();
        return string.IsNullOrWhiteSpace(sanitized) ? fallbackName : sanitized;
    }

    public GameProfile GetGameProfile(string profileId)
    {
        return _gameProfiles.Value.First(p => p.Settings.ProfileId == profileId);
    }

    public NamespaceDefinition GetNamespace(string profileId, string routingKeyword)
    {
        return GetGameProfile(profileId)
            .Namespaces
            .First(c => string.Equals(c.RoutingKeyword, routingKeyword, StringComparison.OrdinalIgnoreCase));
    }

    public NamespaceDefinition CreateNamespace(string profileId, string routingKeyword)
    {
        var profile = GetGameProfile(profileId);
        var cleanedKeyword = routingKeyword.Trim();

        if (profile.Namespaces.Any(n => string.Equals(n.RoutingKeyword, cleanedKeyword, StringComparison.OrdinalIgnoreCase)))
        {
            throw new InvalidOperationException($"Namespace '{cleanedKeyword}' already exists in profile '{profile.Settings.DisplayName}'.");
        }

        var namespaceFolderPath = Path.Combine(profile.ProfileFolderPath, "Namespaces", cleanedKeyword);
        Directory.CreateDirectory(namespaceFolderPath);
        Directory.CreateDirectory(Path.Combine(namespaceFolderPath, "Assets"));

        var dimensionsPath = Path.Combine(namespaceFolderPath, "Dimensions.json");
        if (!File.Exists(dimensionsPath))
        {
            File.WriteAllText(dimensionsPath, "[]");
        }

        var sectionsPath = Path.Combine(namespaceFolderPath, "Sections.json");
        if (!File.Exists(sectionsPath))
        {
            File.WriteAllText(sectionsPath, "[]");
        }

        var namespaceDef = new NamespaceDefinition
        {
            RoutingKeyword = cleanedKeyword,
            NamespaceFolderPath = namespaceFolderPath,
            Dimensions = [],
            Sections = []
        };

        profile.Namespaces.Add(namespaceDef);

        if (string.IsNullOrEmpty(profile.Settings.PrimaryNamespaceRoutingKeyword))
        {
            profile.Settings.PrimaryNamespaceRoutingKeyword = cleanedKeyword;
        }

        SaveProfileToDisk(profile);
        _gameProfiles.OnNext(_gameProfiles.Value.ToList());

        return namespaceDef;
    }

    public void DeleteNamespace(string profileId, string routingKeyword)
    {
        var profile = GetGameProfile(profileId);
        var namespaceDef = profile.Namespaces.FirstOrDefault(
            n => string.Equals(n.RoutingKeyword, routingKeyword, StringComparison.OrdinalIgnoreCase));

        if (namespaceDef is null)
        {
            return;
        }

        if (Directory.Exists(namespaceDef.NamespaceFolderPath))
        {
            DeleteDirectoryWithRetry(namespaceDef.NamespaceFolderPath);
        }

        profile.Namespaces.Remove(namespaceDef);

        if (string.Equals(profile.Settings.PrimaryNamespaceRoutingKeyword, routingKeyword, StringComparison.OrdinalIgnoreCase))
        {
            profile.Settings.PrimaryNamespaceRoutingKeyword = profile.Namespaces.FirstOrDefault()?.RoutingKeyword ?? string.Empty;
        }

        SaveProfileToDisk(profile);
        _gameProfiles.OnNext(_gameProfiles.Value.ToList());
    }

    public void SetPrimaryNamespace(string profileId, string routingKeyword)
    {
        var profile = GetGameProfile(profileId);
        profile.Settings.PrimaryNamespaceRoutingKeyword = routingKeyword;
        SaveProfileToDisk(profile);
        _gameProfiles.OnNext(_gameProfiles.Value.ToList());
    }

    public SectionDefinition CreateSection(string profileId, string routingKeyword, string displayName)
    {
        var profile = GetGameProfile(profileId);
        var namespaceDef = GetNamespace(profileId, routingKeyword);
        var cleanedName = displayName.Trim();

        var key = SlugHelper.GenerateSlug(
            cleanedName,
            proposedKey => !namespaceDef.Sections.Any(s => string.Equals(s.Key, proposedKey, StringComparison.OrdinalIgnoreCase)));

        var section = new SectionDefinition
        {
            Key = key,
            DisplayName = cleanedName,
            DimensionValues = [],
            Targets =
            [
                new TargetDefinition
                {
                    Id = "default",
                    DisplayName = cleanedName,
                    Keywords = [cleanedName]
                }
            ]
        };

        namespaceDef.Sections.Add(section);
        SaveProfileToDisk(profile);
        _gameProfiles.OnNext(_gameProfiles.Value.ToList());

        return section;
    }

    public void DeleteSection(string profileId, string routingKeyword, string sectionKey)
    {
        var profile = GetGameProfile(profileId);
        var namespaceDef = GetNamespace(profileId, routingKeyword);
        var section = namespaceDef.Sections.FirstOrDefault(
            s => string.Equals(s.Key, sectionKey, StringComparison.OrdinalIgnoreCase));

        if (section is null)
        {
            return;
        }

        namespaceDef.Sections.Remove(section);
        SaveProfileToDisk(profile);
        _gameProfiles.OnNext(_gameProfiles.Value.ToList());
    }

    public void UpdateSectionDisplayName(string profileId, string routingKeyword, string sectionKey, string newDisplayName)
    {
        var profile = GetGameProfile(profileId);
        var namespaceDef = GetNamespace(profileId, routingKeyword);
        var section = namespaceDef.Sections.First(
            s => string.Equals(s.Key, sectionKey, StringComparison.OrdinalIgnoreCase));

        section.DisplayName = newDisplayName.Trim();
        SaveProfileToDisk(profile);
        _gameProfiles.OnNext(_gameProfiles.Value.ToList());
    }

    public void SaveSectionDimension(string profileId, string routingKeyword, string sectionKey, string dimensionKey, string? selectedValueId)
    {
        var profile = GetGameProfile(profileId);
        var namespaceDef = GetNamespace(profileId, routingKeyword);
        var section = namespaceDef.Sections.First(
            s => string.Equals(s.Key, sectionKey, StringComparison.OrdinalIgnoreCase));

        section.Dimensions ??= new Dictionary<string, string>();
        if (!string.IsNullOrEmpty(selectedValueId))
        {
            section.Dimensions[dimensionKey] = selectedValueId;
        }
        else
        {
            section.Dimensions.Remove(dimensionKey);
        }

        SaveProfileToDisk(profile);
    }

    public void UpdateSectionDimensionValues(string profileId, string routingKeyword, string sectionKey, Dictionary<string, string> dimensionValues)
    {
        var profile = GetGameProfile(profileId);
        var namespaceDef = GetNamespace(profileId, routingKeyword);
        var section = namespaceDef.Sections.First(
            s => string.Equals(s.Key, sectionKey, StringComparison.OrdinalIgnoreCase));

        section.Dimensions = dimensionValues;
        SaveProfileToDisk(profile);
    }

    public TargetDefinition AddTarget(string profileId, string routingKeyword, string sectionKey, string targetDisplayName)
    {
        var profile = GetGameProfile(profileId);
        var namespaceDef = GetNamespace(profileId, routingKeyword);
        var section = namespaceDef.Sections.First(
            s => string.Equals(s.Key, sectionKey, StringComparison.OrdinalIgnoreCase));

        var cleanedName = targetDisplayName.Trim();
        var targetId = SlugHelper.GenerateSlug(
            cleanedName,
            proposedId => !section.Targets.Any(t => string.Equals(t.Id, proposedId, StringComparison.OrdinalIgnoreCase)));

        var target = new TargetDefinition
        {
            Id = targetId,
            DisplayName = cleanedName,
            Keywords = [cleanedName]
        };

        section.Targets.Add(target);
        SaveProfileToDisk(profile);
        _gameProfiles.OnNext(_gameProfiles.Value.ToList());

        return target;
    }

    public void DeleteTarget(string profileId, string routingKeyword, string sectionKey, string targetId)
    {
        var profile = GetGameProfile(profileId);
        var namespaceDef = GetNamespace(profileId, routingKeyword);
        var section = namespaceDef.Sections.First(
            s => string.Equals(s.Key, sectionKey, StringComparison.OrdinalIgnoreCase));

        var target = section.Targets.FirstOrDefault(
            t => string.Equals(t.Id, targetId, StringComparison.OrdinalIgnoreCase));

        if (target is null)
        {
            return;
        }

        section.Targets.Remove(target);
        SaveProfileToDisk(profile);
        _gameProfiles.OnNext(_gameProfiles.Value.ToList());
    }

    public void UpdateTargetDisplayName(string profileId, string routingKeyword, string sectionKey, string targetId, string newDisplayName)
    {
        var profile = GetGameProfile(profileId);
        var namespaceDef = GetNamespace(profileId, routingKeyword);
        var section = namespaceDef.Sections.First(
            s => string.Equals(s.Key, sectionKey, StringComparison.OrdinalIgnoreCase));

        var target = section.Targets.First(
            t => string.Equals(t.Id, targetId, StringComparison.OrdinalIgnoreCase));

        target.DisplayName = newDisplayName.Trim();
        SaveProfileToDisk(profile);
        _gameProfiles.OnNext(_gameProfiles.Value.ToList());
    }

    public void UpdateTargetKeywords(string profileId, string routingKeyword, string sectionKey, string targetId, List<string> keywords)
    {
        var profile = GetGameProfile(profileId);
        var namespaceDef = GetNamespace(profileId, routingKeyword);
        var section = namespaceDef.Sections.First(
            s => string.Equals(s.Key, sectionKey, StringComparison.OrdinalIgnoreCase));

        var target = section.Targets.First(
            t => string.Equals(t.Id, targetId, StringComparison.OrdinalIgnoreCase));

        target.Keywords = keywords;
        SaveProfileToDisk(profile);
        _gameProfiles.OnNext(_gameProfiles.Value.ToList());
    }

    public void SaveSectionIcon(
        string profileId,
        string routingKeyword,
        string sectionKey,
        string sourceFilePath)
    {
        var profile = GetGameProfile(profileId);
        var namespaceDef = GetNamespace(profileId, routingKeyword);

        GameProfileAssets.SaveSectionIcon(
            namespaceDef.NamespaceFolderPath,
            sectionKey,
            sourceFilePath);

        _gameProfiles.OnNext(_gameProfiles.Value.ToList());
    }

    public void DeleteSectionIcon(
        string profileId,
        string routingKeyword,
        string sectionKey)
    {
        var profile = GetGameProfile(profileId);
        var namespaceDef = GetNamespace(profileId, routingKeyword);

        GameProfileAssets.DeleteSectionIcon(
            namespaceDef.NamespaceFolderPath,
            sectionKey);

        _gameProfiles.OnNext(_gameProfiles.Value.ToList());
    }

    // ===========================================================================
    // 🚀 INITIALIZATION & LIFECYCLE
    // ===========================================================================

    public AppRuntimeContext()
    {
        WatcherGate = _isModifyingFiles
           .Select(state =>
               state
                   ? Observable.Return(true)
                   : Observable.Return(false)
                       .Delay(FileWatcherGracePeriod))
           .Switch();

        _enabledGameProfiles = _gameProfiles
            .Select(profiles => profiles
                .Where(profile => profile.Settings.IsProfileEnabled)
                .ToList());
    }

    public void Initialize()
    {
        PublishCardThemes();

        var gameProfiles = UserWorkspaceStorage.LoadGameProfiles();

        _gameProfiles.OnNext(gameProfiles);

        var enabledGameProfiles = gameProfiles
            .Where(profile => profile.Settings.IsProfileEnabled)
            .ToList();

        if (enabledGameProfiles.Count > 0)
        {
            SelectGameProfile(enabledGameProfiles[0]);
        }
    }

    // ===========================================================================
    // 🕹️ PROFILE TRANSITIONS & ACTIVE SELECTION
    // ===========================================================================

    public void SelectGameProfile(string profileId)
    {
        var gameProfile = _gameProfiles.Value
            .Find(g => g.Settings.ProfileId == profileId);

        if (gameProfile == null)
        {
            throw new InvalidOperationException($"Game '{profileId}' not found in workspace.");
        }

        SelectGameProfile(gameProfile);
    }

    public void SelectGameProfile(GameProfile gameProfile)
    {
        _selectedGameProfile.OnNext(gameProfile);
        SetActiveWatcher(gameProfile);
        var mods = ReloadMods(gameProfile);
        _profileSelectionMods.OnNext((gameProfile, mods));
    }

    public void ClearSelectedGame()
    {
        _selectedGameProfile.OnNext(null);
        SetActiveWatcher(null);
        var mods = ReloadMods(null);
        _profileSelectionMods.OnNext((null, mods));
    }

    // ===========================================================================
    // 📂 MOD PROCESSING & DISK WATCHERS
    // ===========================================================================

    private IReadOnlyList<ParsedMod> ReloadMods(GameProfile? gameProfile)
    {
        _modOperationLock.Wait();
        try
        {
            if (gameProfile is null)
            {
                _mixState = new GameProfileMixState();
                _presets.OnNext([]);
                _parsedMods.OnNext([]);
                _unresolvedMods.OnNext([]);
                _mixSnapshot.OnNext(SelectionMixSnapshot.Empty);
                return [];
            }

            var result = ModScanner.ScanMods(gameProfile);
            var presets = UserWorkspaceStorage.LoadPresets(gameProfile.Settings.ProfileId);
            var mixState = UserWorkspaceStorage.LoadMixState(gameProfile.Settings.ProfileId);
            var resolvedMods = ModResolver.Resolve(result.ParsedMods, gameProfile);

            var eval = ReconcileMixWithDisk(gameProfile, result.ParsedMods, resolvedMods, presets, mixState);

            _presets.OnNext(presets);
            _mixState = mixState;
            _parsedMods.OnNext(result.ParsedMods);
            _unresolvedMods.OnNext(result.UnresolvedMods);
            _mixSnapshot.OnNext(eval.Snapshot);
            return result.ParsedMods;
        }
        finally
        {
            _modOperationLock.Release();
        }
    }

    private void SetActiveWatcher(GameProfile? gameProfile)
    {
        _watcherSubscription?.Dispose();

        if (gameProfile is null)
        {
            _parsedMods.OnNext([]);
            _unresolvedMods.OnNext([]);
            return;
        }

        _watcherSubscription = ModFolderWatcher.Watch(gameProfile.Settings.ModsFolderPath)
            .WithLatestFrom(
                WatcherGate,
                (change, isBusy) => (change, isBusy))
            .Where(x => !x.isBusy)
            .Throttle(TimeSpan.FromMilliseconds(250))
            .Subscribe(_ =>
            {
                ReloadMods(gameProfile);
            });
    }

    // ===========================================================================
    // ⚡ MOD EXECUTION & MIX OPERATIONS (Gated to prevent watcher collision)
    // ===========================================================================

    public string GetNormalizedFolderName(ParsedMod mod)
    {
        string prefix = CurrentGameProfile?.Settings.DisabledFolderPrefix ?? "DISABLED ";
        return SelectionMixEngine.GetNormalizedFolderName(mod, prefix);
    }

    public async Task ExecuteFileOperationAsync(Func<Task> fileAction)
    {
        _isModifyingFiles.OnNext(true);

        try
        {
            await fileAction();
        }
        finally
        {
            _isModifyingFiles.OnNext(false);
        }
    }

    public Task ToggleModAsync(ParsedMod mod)
    {
        return ExecuteFileOperationAsync(() =>
        {
            ModActivation.ToggleMod(mod, _selectedGameProfile.Value!.Settings);
            return Task.CompletedTask;
        });
    }

    public async Task ToggleModWithConflictsAsync(ParsedMod targetMod)
    {
        await _modOperationLock.WaitAsync();
        try
        {
            var profile = _selectedGameProfile.Value;
            if (profile is null)
                return;

            string disabledPrefix = profile.Settings.DisabledFolderPrefix;
            var allMods = _parsedMods.Value;
            var resolvedMods = ModResolver.Resolve(allMods, profile);
            var targetResolved = resolvedMods.FirstOrDefault(x => x.Mod == targetMod)
                ?? ModResolver.Resolve(targetMod, profile);

            var added = new List<string>();
            var removed = new List<string>();

            await ExecuteFileOperationAsync(() =>
            {
                bool turningOn = targetMod.IsDisabled;

                if (turningOn && targetResolved is not null)
                {
                    var conflictKey = SelectionMixEngine.GetConflictKey(targetResolved);
                    if (conflictKey is not null)
                    {
                        var siblings = resolvedMods
                            .Where(x => x.Mod != targetMod
                                        && !x.Mod.IsDisabled
                                        && SelectionMixEngine.TargetConflictKeyComparer.Instance.Equals(SelectionMixEngine.GetConflictKey(x), conflictKey))
                            .ToList();

                        foreach (var sibling in siblings)
                        {
                            if (ModActivation.SetModEnabled(sibling.Mod, profile.Settings, enabled: false))
                            {
                                removed.Add(SelectionMixEngine.GetNormalizedFolderName(sibling.Mod, disabledPrefix));
                            }
                        }
                    }
                }

                if (ModActivation.SetModEnabled(targetMod, profile.Settings, enabled: turningOn))
                {
                    string norm = SelectionMixEngine.GetNormalizedFolderName(targetMod, disabledPrefix);
                    if (turningOn)
                        added.Add(norm);
                    else
                        removed.Add(norm);
                }

                return Task.CompletedTask;
            });

            if (added.Count > 0 || removed.Count > 0)
            {
                var presetsById = _presets.Value.ToDictionary(p => p.Id, StringComparer.OrdinalIgnoreCase);
                SelectionMixEngine.RecordManualDelta(
                    _mixState.Layers, added, removed, resolvedMods, presetsById, disabledPrefix);
                var eval = SelectionMixEngine.Evaluate(_mixState.Layers, resolvedMods, presetsById, disabledPrefix);
                SaveMixState(profile.Settings.ProfileId, eval.ExpectedEnabledMods);
                _mixSnapshot.OnNext(eval.Snapshot);
            }

            _modStatesChanged.OnNext(Unit.Default);
        }
        finally
        {
            _modOperationLock.Release();
        }
    }

    public async Task<bool> ApplyPresetToMixAsync(string presetId, PresetMixMode mode)
    {
        await _modOperationLock.WaitAsync();
        try
        {
            var profile = _selectedGameProfile.Value;
            var preset = _presets.Value.FirstOrDefault(p => string.Equals(p.Id, presetId, StringComparison.OrdinalIgnoreCase));
            if (profile is null || preset is null)
                return false;

            SelectionMixEngine.ApplyPresetLayer(_mixState.Layers, preset, mode);

            var resolvedMods = ModResolver.Resolve(_parsedMods.Value, profile);
            var eval = EvaluateCurrentMix(profile, resolvedMods);
            return await ApplyExpectedModsToDiskAsync(profile, eval);
        }
        finally
        {
            _modOperationLock.Release();
        }
    }

    public async Task<bool> RemoveMixLayerAsync(Guid layerId)
    {
        await _modOperationLock.WaitAsync();
        try
        {
            var profile = _selectedGameProfile.Value;
            if (profile is null)
                return false;

            int layerIndex = _mixState.Layers.FindIndex(layer => layer.Id == layerId);
            if (!SelectionMixEngine.RemoveLayerAt(_mixState.Layers, layerIndex))
                return false;

            var resolvedMods = ModResolver.Resolve(_parsedMods.Value, profile);
            var eval = EvaluateCurrentMix(profile, resolvedMods);
            return await ApplyExpectedModsToDiskAsync(profile, eval);
        }
        finally
        {
            _modOperationLock.Release();
        }
    }

    public async Task<bool> ClearMixAndDisableAllAsync()
    {
        await _modOperationLock.WaitAsync();
        try
        {
            var profile = _selectedGameProfile.Value;
            if (profile is null)
                return false;

            _mixState.Layers.Clear();
            var resolvedMods = ModResolver.Resolve(_parsedMods.Value, profile);
            var eval = EvaluateCurrentMix(profile, resolvedMods);
            return await ApplyExpectedModsToDiskAsync(profile, eval);
        }
        finally
        {
            _modOperationLock.Release();
        }
    }

    public ModPreset CreatePreset(string name, IEnumerable<string>? initialNormalizedFolderNames = null)
    {
        _modOperationLock.Wait();
        try
        {
            var profile = _selectedGameProfile.Value
                ?? throw new InvalidOperationException("No active game profile is selected.");

            string cleanedName = name.Trim();
            if (string.IsNullOrWhiteSpace(cleanedName))
                throw new ArgumentException("Preset name cannot be empty.", nameof(name));

            var presets = _presets.Value.ToList();
            var existingIds = presets.Select(p => p.Id).ToHashSet(StringComparer.OrdinalIgnoreCase);
            string id = SlugHelper.GenerateSlug(cleanedName, proposed => !existingIds.Contains(proposed));

            var normalizedList = (initialNormalizedFolderNames ?? [])
                .Where(x => !string.IsNullOrWhiteSpace(x))
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .OrderBy(x => x, StringComparer.OrdinalIgnoreCase)
                .ToList();

            var preset = new ModPreset
            {
                Id = id,
                Name = cleanedName,
                ModNormalizedFolderNames = normalizedList
            };

            presets.Add(preset);
            UserWorkspaceStorage.SavePresets(profile.Settings.ProfileId, presets);
            _presets.OnNext(presets);
            return preset;
        }
        finally
        {
            _modOperationLock.Release();
        }
    }

    public void RenamePreset(string presetId, string newName)
    {
        _modOperationLock.Wait();
        try
        {
            var profile = _selectedGameProfile.Value;
            if (profile is null)
                return;

            string cleanedName = newName.Trim();
            if (string.IsNullOrWhiteSpace(cleanedName))
                return;

            var presets = _presets.Value.ToList();
            var preset = presets.FirstOrDefault(p => string.Equals(p.Id, presetId, StringComparison.OrdinalIgnoreCase));
            if (preset is null)
                return;

            preset.Name = cleanedName;
            UserWorkspaceStorage.SavePresets(profile.Settings.ProfileId, presets);
            _presets.OnNext(presets);

            bool mixUpdated = false;
            foreach (var layer in _mixState.Layers)
            {
                if (layer.Kind == MixLayerKind.Preset &&
                    string.Equals(layer.PresetId, presetId, StringComparison.OrdinalIgnoreCase))
                {
                    layer.PresetName = cleanedName;
                    mixUpdated = true;
                }
            }

            if (mixUpdated)
            {
                var resolvedMods = ModResolver.Resolve(_parsedMods.Value, profile);
                var eval = EvaluateCurrentMix(profile, resolvedMods);
                SaveMixState(profile.Settings.ProfileId, eval.ExpectedEnabledMods);
                _mixSnapshot.OnNext(eval.Snapshot);
            }
        }
        finally
        {
            _modOperationLock.Release();
        }
    }

    public void DeletePreset(string presetId)
    {
        _modOperationLock.Wait();
        try
        {
            var profile = _selectedGameProfile.Value;
            if (profile is null)
                return;

            var presets = _presets.Value.ToList();
            int removedCount = presets.RemoveAll(p => string.Equals(p.Id, presetId, StringComparison.OrdinalIgnoreCase));
            if (removedCount == 0)
                return;

            UserWorkspaceStorage.SavePresets(profile.Settings.ProfileId, presets);
            _presets.OnNext(presets);

            if (_mixState.Layers.Any(l =>
                    l.Kind == MixLayerKind.Preset &&
                    string.Equals(l.PresetId, presetId, StringComparison.OrdinalIgnoreCase)))
            {
                // Preserve currently enabled mods on disk as a clean manual baseline when deleting a referenced preset.
                string prefix = profile.Settings.DisabledFolderPrefix;
                var currentlyEnabled = _parsedMods.Value
                    .Where(m => !m.IsDisabled)
                    .Select(m => SelectionMixEngine.GetNormalizedFolderName(m, prefix))
                    .Distinct(StringComparer.OrdinalIgnoreCase)
                    .OrderBy(x => x, StringComparer.OrdinalIgnoreCase)
                    .ToList();

                _mixState.Layers.Clear();
                if (currentlyEnabled.Count > 0)
                    _mixState.Layers.Add(new SelectionMixLayer { AddedMods = currentlyEnabled });

                var resolvedMods = ModResolver.Resolve(_parsedMods.Value, profile);
                var eval = EvaluateCurrentMix(profile, resolvedMods);
                SaveMixState(profile.Settings.ProfileId, eval.ExpectedEnabledMods);
                _mixSnapshot.OnNext(eval.Snapshot);
            }
        }
        finally
        {
            _modOperationLock.Release();
        }
    }

    public void AddModToPreset(string presetId, string normalizedFolderName)
    {
        if (string.IsNullOrWhiteSpace(normalizedFolderName))
            return;

        UpdatePresetMods(presetId, list =>
        {
            if (list.Any(x => string.Equals(x, normalizedFolderName, StringComparison.OrdinalIgnoreCase)))
                return false;

            list.Add(normalizedFolderName);
            list.Sort(StringComparer.OrdinalIgnoreCase);
            return true;
        });
    }

    public void RemoveModFromPreset(string presetId, string normalizedFolderName)
    {
        if (string.IsNullOrWhiteSpace(normalizedFolderName))
            return;

        UpdatePresetMods(presetId, list =>
            list.RemoveAll(x => string.Equals(x, normalizedFolderName, StringComparison.OrdinalIgnoreCase)) > 0);
    }

    public void RemoveModsFromPreset(string presetId, IEnumerable<string> normalizedFolderNames)
    {
        var removeSet = normalizedFolderNames.ToHashSet(StringComparer.OrdinalIgnoreCase);
        if (removeSet.Count == 0)
            return;

        UpdatePresetMods(presetId, list =>
            list.RemoveAll(x => removeSet.Contains(x)) > 0);
    }

    public IReadOnlyList<ResolvedMod> FindPresetConflicts(string presetId, ResolvedMod targetMod)
    {
        var profile = _selectedGameProfile.Value;
        var preset = _presets.Value.FirstOrDefault(p => string.Equals(p.Id, presetId, StringComparison.OrdinalIgnoreCase));
        if (profile is null || preset is null)
            return [];

        return FindConflictingMods(profile, preset.ModNormalizedFolderNames, targetMod);
    }

    public void ReplaceConflictingModsInPreset(string presetId, ResolvedMod targetMod)
    {
        UpdatePresetMods(presetId, (profile, list) =>
        {
            string prefix = profile.Settings.DisabledFolderPrefix;
            string targetNorm = SelectionMixEngine.GetNormalizedFolderName(targetMod.Mod, prefix);
            var conflicts = FindConflictingMods(profile, list, targetMod);

            if (conflicts.Count > 0)
            {
                var conflictingNorms = conflicts
                    .Select(c => SelectionMixEngine.GetNormalizedFolderName(c.Mod, prefix))
                    .ToHashSet(StringComparer.OrdinalIgnoreCase);

                list.RemoveAll(norm => conflictingNorms.Contains(norm));
            }

            if (!list.Any(x => string.Equals(x, targetNorm, StringComparison.OrdinalIgnoreCase)))
            {
                list.Add(targetNorm);
                list.Sort(StringComparer.OrdinalIgnoreCase);
            }

            return true;
        });
    }

    private void UpdatePresetMods(string presetId, Func<List<string>, bool> mutate) =>
        UpdatePresetMods(presetId, (_, list) => mutate(list));

    private void UpdatePresetMods(string presetId, Func<GameProfile, List<string>, bool> mutate)
    {
        _modOperationLock.Wait();
        try
        {
            var profile = _selectedGameProfile.Value;
            if (profile is null)
                return;

            var presets = _presets.Value.ToList();
            var preset = presets.FirstOrDefault(p => string.Equals(p.Id, presetId, StringComparison.OrdinalIgnoreCase));
            if (preset is null)
                return;

            if (!mutate(profile, preset.ModNormalizedFolderNames))
                return;

            UserWorkspaceStorage.SavePresets(profile.Settings.ProfileId, presets);
            _presets.OnNext(presets);

            if (_mixState.Layers.Any(l =>
                    l.Kind == MixLayerKind.Preset &&
                    string.Equals(l.PresetId, presetId, StringComparison.OrdinalIgnoreCase)))
            {
                var resolvedMods = ModResolver.Resolve(_parsedMods.Value, profile);
                var eval = EvaluateCurrentMix(profile, resolvedMods);
                _mixSnapshot.OnNext(eval.Snapshot);
            }
        }
        finally
        {
            _modOperationLock.Release();
        }
    }

    private List<ResolvedMod> FindConflictingMods(
        GameProfile profile,
        IEnumerable<string> presetNormalizedFolderNames,
        ResolvedMod targetMod)
    {
        var conflictKey = SelectionMixEngine.GetConflictKey(targetMod);
        if (conflictKey is null)
            return [];

        string prefix = profile.Settings.DisabledFolderPrefix;
        string targetNorm = SelectionMixEngine.GetNormalizedFolderName(targetMod.Mod, prefix);
        var resolvedMods = ModResolver.Resolve(_parsedMods.Value, profile);

        var byNorm = new Dictionary<string, ResolvedMod>(StringComparer.OrdinalIgnoreCase);
        foreach (var mod in resolvedMods)
        {
            byNorm.TryAdd(SelectionMixEngine.GetNormalizedFolderName(mod.Mod, prefix), mod);
        }

        var conflicts = new List<ResolvedMod>();
        foreach (string norm in presetNormalizedFolderNames)
        {
            if (string.Equals(norm, targetNorm, StringComparison.OrdinalIgnoreCase))
                continue;

            if (byNorm.TryGetValue(norm, out var existing) &&
                Equals(SelectionMixEngine.GetConflictKey(existing), conflictKey))
            {
                conflicts.Add(existing);
            }
        }

        return conflicts;
    }

    private SelectionMixEvaluationResult ReconcileMixWithDisk(
        GameProfile profile,
        IReadOnlyList<ParsedMod> parsedMods,
        IReadOnlyList<ResolvedMod> resolvedMods,
        List<ModPreset> presets,
        GameProfileMixState mixState)
    {
        string prefix = profile.Settings.DisabledFolderPrefix;
        var existingNorms = resolvedMods
            .Select(x => SelectionMixEngine.GetNormalizedFolderName(x.Mod, prefix))
            .ToHashSet(StringComparer.OrdinalIgnoreCase);

        var actualEnabledSet = parsedMods
            .Where(m => !m.IsDisabled)
            .Select(m => SelectionMixEngine.GetNormalizedFolderName(m, prefix))
            .ToHashSet(StringComparer.OrdinalIgnoreCase);

        // Older mix files lack layer IDs. Assign them once so reloads preserve row identity.
        bool mutated = false;
        foreach (var layer in mixState.Layers.Where(layer => layer.Id == Guid.Empty))
        {
            layer.Id = Guid.NewGuid();
            mutated = true;
        }

        int layerCountBefore = mixState.Layers.Count;
        SelectionMixEngine.PruneMissingFromManualLayers(mixState.Layers, existingNorms);

        var presetsById = presets.ToDictionary(p => p.Id, StringComparer.OrdinalIgnoreCase);
        var eval = SelectionMixEngine.Evaluate(mixState.Layers, resolvedMods, presetsById, prefix);

        var addedOnDisk = actualEnabledSet.Where(x => !eval.ExpectedEnabledMods.Contains(x)).ToList();
        var removedOnDisk = eval.ExpectedEnabledMods.Where(x => !actualEnabledSet.Contains(x)).ToList();

        mutated |= mixState.Layers.Count != layerCountBefore;
        if (addedOnDisk.Count > 0 || removedOnDisk.Count > 0)
        {
            mutated |= SelectionMixEngine.RecordManualDelta(
                mixState.Layers, addedOnDisk, removedOnDisk, resolvedMods, presetsById, prefix);
            eval = SelectionMixEngine.Evaluate(mixState.Layers, resolvedMods, presetsById, prefix);
        }

        if (mutated)
        {
            mixState.LastExpectedEnabledMods = eval.ExpectedEnabledMods.OrderBy(x => x, StringComparer.OrdinalIgnoreCase).ToList();
            UserWorkspaceStorage.SaveMixState(profile.Settings.ProfileId, mixState);
        }

        return eval;
    }

    private SelectionMixEvaluationResult EvaluateCurrentMix(
        GameProfile profile,
        IReadOnlyList<ResolvedMod> resolvedMods)
    {
        var presetsById = _presets.Value.ToDictionary(p => p.Id, StringComparer.OrdinalIgnoreCase);
        return SelectionMixEngine.Evaluate(
            _mixState.Layers,
            resolvedMods,
            presetsById,
            profile.Settings.DisabledFolderPrefix);
    }

    private async Task<bool> ApplyExpectedModsToDiskAsync(
        GameProfile profile,
        SelectionMixEvaluationResult eval)
    {
        var settings = profile.Settings;
        string prefix = settings.DisabledFolderPrefix;
        var parsedMods = _parsedMods.Value;
        bool disabledAnyMod = false;

        await ExecuteFileOperationAsync(() =>
        {
            foreach (var mod in parsedMods.Where(m => !m.IsDisabled))
            {
                string norm = SelectionMixEngine.GetNormalizedFolderName(mod, prefix);
                if (!eval.ExpectedEnabledMods.Contains(norm))
                {
                    ModActivation.SetModEnabled(mod, settings, enabled: false);
                    disabledAnyMod |= mod.IsDisabled;
                }
            }

            foreach (var mod in parsedMods.Where(m => m.IsDisabled))
            {
                string norm = SelectionMixEngine.GetNormalizedFolderName(mod, prefix);
                if (eval.ExpectedEnabledMods.Contains(norm))
                {
                    ModActivation.SetModEnabled(mod, settings, enabled: true);
                }
            }

            return Task.CompletedTask;
        });

        SaveMixState(settings.ProfileId, eval.ExpectedEnabledMods);
        _mixSnapshot.OnNext(eval.Snapshot);
        _modStatesChanged.OnNext(Unit.Default);
        return disabledAnyMod;
    }

    private void SaveMixState(string profileId, IEnumerable<string> expectedEnabledMods)
    {
        _mixState.LastExpectedEnabledMods = expectedEnabledMods
            .OrderBy(x => x, StringComparer.OrdinalIgnoreCase)
            .ToList();

        UserWorkspaceStorage.SaveMixState(profileId, _mixState);
    }

    public async Task<string> RenameModAsync(ParsedMod mod, string modName)
    {
        string newFolderPath = mod.FolderPath;

        await ExecuteFileOperationAsync(() =>
        {
            newFolderPath = ModFolderRenamer.Rename(
                mod.FolderPath,
                // should be profile containing mod
                disabledPrefix: _selectedGameProfile.Value!.Settings.DisabledFolderPrefix,
                modName: modName,
                author: mod.Author,
                version: mod.Version,
                targetNamespace: mod.NamespaceRoutingKeyword,
                target: mod.Target,
                isDisabled: mod.IsDisabled);

            mod.FolderPath = newFolderPath;
            mod.ModName = modName;

            return Task.CompletedTask;
        });

        return newFolderPath;
    }

    public async Task<string> UpdateModAuthorAsync(ParsedMod mod, string? author)
    {
        string newFolderPath = mod.FolderPath;

        await ExecuteFileOperationAsync(() =>
        {
            newFolderPath = ModFolderRenamer.Rename(
                mod.FolderPath,
                disabledPrefix: _selectedGameProfile.Value!.Settings.DisabledFolderPrefix,
                modName: mod.ModName,
                author: author,
                version: mod.Version,
                targetNamespace: mod.NamespaceRoutingKeyword,
                target: mod.Target,
                isDisabled: mod.IsDisabled);

            mod.FolderPath = newFolderPath;
            mod.Author = author;

            return Task.CompletedTask;
        });

        return newFolderPath;
    }

    public async Task<string> UpdateModVersionAsync(ParsedMod mod, string? version)
    {
        string newFolderPath = mod.FolderPath;

        await ExecuteFileOperationAsync(() =>
        {
            newFolderPath = ModFolderRenamer.Rename(
                mod.FolderPath,
                disabledPrefix: _selectedGameProfile.Value!.Settings.DisabledFolderPrefix,
                modName: mod.ModName,
                author: mod.Author,
                version: version,
                targetNamespace: mod.NamespaceRoutingKeyword,
                target: mod.Target,
                isDisabled: mod.IsDisabled);

            mod.FolderPath = newFolderPath;
            mod.Version = version;

            return Task.CompletedTask;
        });

        return newFolderPath;
    }

    // ===========================================================================
    // 🧬 DIMENSION DOMAIN MUTATIONS (Mutates local tree, skips heavy full Rx broadcasts)
    // ===========================================================================
    //public string CreateCharacter(string gameProfileId, string displayName)
    //{
    //    var profile = GetGameProfile(gameProfileId);

    //    var key = SlugHelper.GenerateSlug(
    //        displayName,
    //        proposedKey => !profile.Characters.Any(c =>
    //            string.Equals(c.Key, proposedKey, StringComparison.OrdinalIgnoreCase)));

    //    var character = new CharacterDefinition
    //    {
    //        Key = key,
    //        DisplayName = displayName,
    //        OutfitVariants = [],
    //        Dimensions = []
    //    };

    //    profile.Characters.Add(character);

    //    SaveProfileToDisk(profile);

    //    return key;
    //}

    //public void DeleteCharacter(string gameProfileId, string characterKey)
    //{
    //    var profile = GetGameProfile(gameProfileId);

    //    var character = profile.Characters.FirstOrDefault(c => c.Key == characterKey);
    //    if (character is null)
    //    {
    //        return;
    //    }

    //    var iconPath = GameProfileAssets.GetCharacterIconPath(profile.ProfileFolderPath, characterKey);

    //    if (!string.IsNullOrEmpty(iconPath) && File.Exists(iconPath))
    //    {
    //        File.Delete(iconPath);
    //    }

    //    profile.Characters.Remove(character);

    //    SaveProfileToDisk(profile);
    //}

    public string AddDimension(string profileId, string routingKeyword, string dimensionName)
    {
        var profile = GetGameProfile(profileId);
        var namespaceDef = GetNamespace(profileId, routingKeyword);
        var cleanedName = dimensionName.Trim();

        var key = SlugHelper.GenerateSlug(
            cleanedName,
            proposedKey => !namespaceDef.Dimensions.Any(d =>
                string.Equals(d.Key, proposedKey, StringComparison.OrdinalIgnoreCase)));

        namespaceDef.Dimensions.Add(new DimensionDefinition
        {
            Key = key,
            DisplayName = cleanedName,
            Values = []
        });

        SaveProfileToDisk(profile);
        _gameProfiles.OnNext(_gameProfiles.Value.ToList());

        return key;
    }

    public void DeleteDimension(string profileId, string routingKeyword, string dimensionKey)
    {
        var profile = GetGameProfile(profileId);
        var namespaceDef = GetNamespace(profileId, routingKeyword);
        var dimension = namespaceDef.Dimensions.FirstOrDefault(
            d => string.Equals(d.Key, dimensionKey, StringComparison.OrdinalIgnoreCase));

        if (dimension is null) return;

        namespaceDef.Dimensions.Remove(dimension);

        foreach (var section in namespaceDef.Sections)
        {
            section.Dimensions?.Remove(dimensionKey);
        }

        SaveProfileToDisk(profile);
        _gameProfiles.OnNext(_gameProfiles.Value.ToList());
    }

    public void UpdateDimensionDisplayName(string profileId, string routingKeyword, string dimensionKey, string newDisplayName)
    {
        var profile = GetGameProfile(profileId);
        var namespaceDef = GetNamespace(profileId, routingKeyword);
        var dimension = namespaceDef.Dimensions.FirstOrDefault(
            d => string.Equals(d.Key, dimensionKey, StringComparison.OrdinalIgnoreCase));

        if (dimension is null) return;

        dimension.DisplayName = newDisplayName.Trim();
        SaveProfileToDisk(profile);
        _gameProfiles.OnNext(_gameProfiles.Value.ToList());
    }

    public string AddDimensionValue(string profileId, string routingKeyword, string dimensionKey, string displayName)
    {
        var profile = GetGameProfile(profileId);
        var namespaceDef = GetNamespace(profileId, routingKeyword);
        var dimension = namespaceDef.Dimensions.First(
            d => string.Equals(d.Key, dimensionKey, StringComparison.OrdinalIgnoreCase));
        var cleanedName = displayName.Trim();

        var key = SlugHelper.GenerateSlug(
            cleanedName,
            proposedKey => !dimension.Values.Any(v =>
                string.Equals(v.Key, proposedKey, StringComparison.OrdinalIgnoreCase)));

        dimension.Values.Add(new DimensionValueDefinition
        {
            Key = key,
            DisplayName = cleanedName
        });

        SaveProfileToDisk(profile);
        _gameProfiles.OnNext(_gameProfiles.Value.ToList());

        return key;
    }

    public void DeleteDimensionValue(string profileId, string routingKeyword, string dimensionKey, string valueKey)
    {
        var profile = GetGameProfile(profileId);
        var namespaceDef = GetNamespace(profileId, routingKeyword);
        var dimension = namespaceDef.Dimensions.FirstOrDefault(
            d => string.Equals(d.Key, dimensionKey, StringComparison.OrdinalIgnoreCase));

        if (dimension is null) return;

        var value = dimension.Values.FirstOrDefault(
            v => string.Equals(v.Key, valueKey, StringComparison.OrdinalIgnoreCase));

        if (value is null) return;

        dimension.Values.Remove(value);

        foreach (var section in namespaceDef.Sections)
        {
            if (section.Dimensions != null &&
                section.Dimensions.TryGetValue(dimensionKey, out var assignedValue) &&
                string.Equals(assignedValue, valueKey, StringComparison.OrdinalIgnoreCase))
            {
                section.Dimensions.Remove(dimensionKey);
            }
        }

        SaveProfileToDisk(profile);
        _gameProfiles.OnNext(_gameProfiles.Value.ToList());
    }

    public void UpdateDimensionValueDisplayName(string profileId, string routingKeyword, string dimensionKey, string valueKey, string newDisplayName)
    {
        var profile = GetGameProfile(profileId);
        var namespaceDef = GetNamespace(profileId, routingKeyword);
        var dimension = namespaceDef.Dimensions.FirstOrDefault(
            d => string.Equals(d.Key, dimensionKey, StringComparison.OrdinalIgnoreCase));

        if (dimension is null) return;

        var value = dimension.Values.FirstOrDefault(
            v => string.Equals(v.Key, valueKey, StringComparison.OrdinalIgnoreCase));

        if (value is null) return;

        value.DisplayName = newDisplayName.Trim();
        SaveProfileToDisk(profile);
        _gameProfiles.OnNext(_gameProfiles.Value.ToList());
    }

    //public void SaveCharacterBaseOutfit(string profileId, string characterKey, string? outfitId)
    //{
    //    var target = _gameProfiles.Value.FirstOrDefault(p => p.Settings?.ProfileId == profileId)!;
    //    var character = target.Characters?.FirstOrDefault(c => c.Key == characterKey)!;

    //    character.SelectedBaseOutfitId = outfitId;

    //    SaveProfileToDisk(target);
    //}

    //public void SaveCharacterDimension(string profileId, string characterKey, string dimensionKey, string selectedValueId)
    //{
    //    var target = _gameProfiles.Value.FirstOrDefault(p => p.Settings?.ProfileId == profileId)!;
    //    var character = target.Characters?.FirstOrDefault(c => c.Key == characterKey)!;
       
    //    // Update or initialize the dimensions dictionary
    //    character.Dimensions ??= new Dictionary<string, string>();
    //    character.Dimensions[dimensionKey] = selectedValueId;

    //    // Flush the updated structure back to the user's workspace configuration file
    //    SaveProfileToDisk(target);
    //}

    //public void SaveCharacterDisplayName(string profileId, string characterKey, string newDisplayName)
    //{
    //    var target = _gameProfiles.Value.FirstOrDefault(p => p.Settings?.ProfileId == profileId)!;
    //    var character = target.Characters?.FirstOrDefault(c => c.Key == characterKey)!;

    //    character.DisplayName = newDisplayName;

    //    SaveProfileToDisk(target);
    //}

    //public void SaveCharacterIcon(string profileId, string characterKey, string sourceFilePath)
    //{
    //    var target = _gameProfiles.Value.FirstOrDefault(p => p.Settings?.ProfileId == profileId)!;
    //    string assetsFolder = Path.Combine(target.ProfileFolderPath, "Assets", "Characters");

    //    if (!Directory.Exists(assetsFolder))
    //    {
    //        Directory.CreateDirectory(assetsFolder);
    //    }

    //    // 1. Clear out any previous extensions for this character
    //    ClearExistingIconAssets(assetsFolder, characterKey);

    //    // 2. Write the new file directly to the convention target location
    //    string extension = Path.GetExtension(sourceFilePath).ToLowerInvariant();
    //    string destinationPath = Path.Combine(assetsFolder, $"{characterKey.ToLowerInvariant()}{extension}");

    //    File.Copy(sourceFilePath, destinationPath, overwrite: true);
    //}

    //public void DeleteCharacterIcon(string profileId, string characterKey)
    //{
    //    var target = _gameProfiles.Value.FirstOrDefault(p => p.Settings?.ProfileId == profileId)!;
    //    string assetsFolder = Path.Combine(target.ProfileFolderPath, "Assets", "Characters");

    //    // Just wipe the convention assets directly off the disk
    //    ClearExistingIconAssets(assetsFolder, characterKey);
    //}

    //private static void ClearExistingIconAssets(string assetsFolder, string characterKey)
    //{
    //    if (!Directory.Exists(assetsFolder)) return;

    //    string filePrefix = characterKey.ToLowerInvariant();
    //    string[] supportedExtensions = { ".png", ".webp", ".jpg", ".jpeg" };

    //    // Loop through known image extensions to confidently drop all target variations
    //    foreach (string ext in supportedExtensions)
    //    {
    //        string targetFile = Path.Combine(assetsFolder, filePrefix + ext);
    //        if (File.Exists(targetFile))
    //        {
    //            File.Delete(targetFile);
    //        }
    //    }
    //}

    //public void SaveOutfitKeywords(string profileId, string characterKey, string outfitId, string[] updatedKeywords)
    //{
    //    // 1. Locate the target profile from your active profiles collection
    //    var target = _gameProfiles.Value.FirstOrDefault(p => p.Settings?.ProfileId == profileId)!;

    //    // 2. Locate the specific character configuration block
    //    var character = target.Characters?.FirstOrDefault(c => c.Key == characterKey)!;

    //    // 3. Find the exact outfit variant matching the identifier
    //    var outfit = character.OutfitVariants?.FirstOrDefault(o => o.Id == outfitId);
    //    if (outfit is not null)
    //    {
    //        // 4. Update the keywords tracking collection list
    //        outfit.Keywords = updatedKeywords.ToList();

    //        // 5. Flush the updated structure back to the user's workspace configuration file
    //        SaveProfileToDisk(target);
    //    }
    //}

    //public string CreateCharacterOutfit(string profileId, string characterKey, string newOutfitName)
    //{
    //    // 1. Locate the target profile from your active profiles collection
    //    var target = _gameProfiles.Value.FirstOrDefault(p => p.Settings?.ProfileId == profileId)!;

    //    // 2. Locate the specific character configuration block
    //    var character = target.Characters?.FirstOrDefault(c => c.Key == characterKey)!;

    //    // 3. Generate a new outfit variant with a unique identifier
    //    var newOutfit = new OutfitVariantDefinition
    //    {
    //        Id = Guid.NewGuid().ToString(),
    //        DisplayName = newOutfitName,
    //        Keywords = []
    //    };

    //    character.OutfitVariants.Add(newOutfit);

    //    // 5. Flush the updated structure back to the user's workspace configuration file
    //    SaveProfileToDisk(target);
    //    return newOutfit.Id;
    //}

    //public void RemoveCharacterOutfit(string profileId, string characterKey, string outfitId)
    //{
    //    var target = _gameProfiles.Value.FirstOrDefault(p => p.Settings?.ProfileId == profileId)!;
    //    var character = target.Characters?.FirstOrDefault(c => c.Key == characterKey)!;

    //    var outfit = character.OutfitVariants
    //        .FirstOrDefault(o => o.Id == outfitId);

    //    if (outfit is null)
    //        return;

    //    character.OutfitVariants.Remove(outfit);

    //    SaveProfileToDisk(target);
    //}

    //public void UpdateCharacterOutfitDisplayName(
    //    string profileId,
    //    string characterKey,
    //    string outfitId,
    //    string newDisplayName)
    //{
    //    var target = _gameProfiles.Value.FirstOrDefault(p => p.Settings?.ProfileId == profileId)!;
    //    var character = target.Characters?.FirstOrDefault(c => c.Key == characterKey)!;

    //    var outfit = character.OutfitVariants
    //        .FirstOrDefault(o => o.Id == outfitId);

    //    if (outfit is null)
    //        return;

    //    outfit.DisplayName = newDisplayName;

    //    SaveProfileToDisk(target);
    //}

    public Task<ModLinkInfo> AddModLinkAsync(
        ParsedMod mod,
        string displayName,
        string url)
    {
        return ModLinkResolver.CreateLink(
            mod.FolderPath,
            displayName,
            url);
    }

    public Task<ModLinkInfo> UpdateModLinkAsync(
        string shortcutPath,
        string displayName,
        string url)
    {
        return ModLinkResolver.UpdateLink(
            shortcutPath,
            displayName,
            url);
    }

    public Task DeleteModLinkAsync(string shortcutPath)
    {
        return ModLinkResolver.DeleteLink(shortcutPath);
    }

    public List<string> FindPreviewImages(ParsedMod mod)
    {
        return ModPreviewImages.FindPreviewImages(mod.FolderPath);
    }

    public void NotifyModPreviewsChanged(ModPreviewChange change) => _modPreviewsChanged.OnNext(change);

    public Task<Result> ReplaceModPreviewImageAsync(
        ParsedMod mod,
        int previewIndex,
        string sourceImagePath) =>
        EditModPreviewsAsync(() => ModPreviewImages.ReplacePreviewImage(mod.FolderPath, previewIndex, sourceImagePath));

    public Task<Result> InsertModPreviewImageAsync(
        ParsedMod mod,
        int insertIndex,
        string sourceImagePath) =>
        EditModPreviewsAsync(() => ModPreviewImages.InsertPreviewImage(mod.FolderPath, insertIndex, sourceImagePath));

    public Task<Result> MoveModPreviewImageAsync(
        ParsedMod mod,
        int previewIndex,
        int destinationIndex) =>
        EditModPreviewsAsync(() => ModPreviewImages.MovePreviewImage(mod.FolderPath, previewIndex, destinationIndex));

    public Task<Result> DeleteModPreviewImageAsync(
        ParsedMod mod,
        int previewIndex) =>
        EditModPreviewsAsync(() => ModPreviewImages.RemovePreviewImage(mod.FolderPath, previewIndex));

    private async Task<Result> EditModPreviewsAsync(Func<Task<Result>> edit)
    {
        await _modOperationLock.WaitAsync().ConfigureAwait(false);
        try
        {
            return await edit().ConfigureAwait(false);
        }
        finally
        {
            _modOperationLock.Release();
        }
    }

    public ResolvedMod? ResolveMod(
        ParsedMod mod,
        GameProfile profile)
    {
        return ModResolver.Resolve(
            mod,
            profile);
    }

    public IReadOnlyList<ResolvedMod> ResolveMods(
        IEnumerable<ParsedMod> mods,
        GameProfile profile)
    {
        return ModResolver.Resolve(
            mods,
            profile);
    }

    public List<ModLinkInfo> FindLinks(string folderPath)
    {
        return ModLinkResolver.FindLinks(folderPath);
    }

    // ===========================================================================
    // 🖼️ ASSET HELPERS
    // ===========================================================================
    public string? GetSectionIconPath(
    string profileId,
    string namespaceRoutingKeyword,
    string sectionKey)
    {
        var profile = GetGameProfile(profileId);

        var namespaceDefinition = profile.Namespaces.FirstOrDefault(
            x => string.Equals(
                x.RoutingKeyword,
                namespaceRoutingKeyword,
                StringComparison.OrdinalIgnoreCase));

        if (namespaceDefinition is null)
            return null;

        return GameProfileAssets.GetSectionIconPath(
            namespaceDefinition.NamespaceFolderPath,
            sectionKey);
    }

    public string? GetGameProfileIconPath(string profileId)
    {
        var profile = GetGameProfile(profileId);

        return GameProfileAssets.GetGameProfileIconPath(profile.ProfileFolderPath);
    }

    // ===========================================================================
    // 💾 PERSISTENCE PIPELINE
    // ===========================================================================

    private void SaveProfileToDisk(GameProfile profile)
    {
        try
        {
            UserWorkspaceStorage.SaveGameConfigWorkspace(profile);
        }
        catch (Exception ex)
        {
            Debug.WriteLine($"Failed to auto-save profile workspace: {ex.Message}");
        }
    }
}