using System.Collections.Concurrent;
using System.Collections.ObjectModel;
using System.Diagnostics;
using System.Reactive;
using System.Reactive.Linq;
using System.Reactive.Subjects;
using WinUIModToggler.AppRuntime.Models;
using WinUIModToggler.AppRuntime.Utilities;

namespace WinUIModToggler.AppRuntime.Services;

public sealed partial class AppRuntimeContext
{
    // ===========================================================================
    // 🛑 INFRASTRUCTURE & SUBSCRIPTIONS
    // ===========================================================================

    private IDisposable? _watcherSubscription;
    private readonly SemaphoreSlim _modOperationLock = new(1, 1);
    private bool _workspaceReloadRequired;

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
    private readonly Subject<IReadOnlySet<ParsedMod>> _modStatesChanged = new();
    private readonly Subject<ModPreviewChange> _modPreviewsChanged = new();
    private readonly Subject<(string ProfileId, string NamespaceKeyword, string SectionKey, string? IconPath)> _sectionIconChanged = new();
    private readonly Subject<(string ProfileId, string? IconPath)> _gameProfileIconChanged = new();
    private readonly ConcurrentDictionary<string, long> _iconRevisions = new(StringComparer.OrdinalIgnoreCase);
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
    public IReadOnlyList<ParsedMod> CurrentParsedMods => _parsedMods.Value;
    public IObservable<ObservableCollection<UnresolvedMod>> UnresolvedMods => _unresolvedMods;
    public IObservable<List<ModPreset>> Presets => _presets;
    public List<ModPreset> CurrentPresets => _presets.Value;
    public IObservable<SelectionMixSnapshot> MixSnapshot => _mixSnapshot;
    public SelectionMixSnapshot CurrentMixSnapshot => _mixSnapshot.Value;
    // Only successful manual changes (including displaced mods) animate on loaded cards.
    public IObservable<IReadOnlySet<ParsedMod>> ModStatesChanged => _modStatesChanged;
    public IObservable<ModPreviewChange> ModPreviewsChanged => _modPreviewsChanged.AsObservable();
    public IObservable<(string ProfileId, string NamespaceKeyword, string SectionKey, string? IconPath)> SectionIconChanged =>
        _sectionIconChanged.AsObservable();
    public IObservable<(string ProfileId, string? IconPath)> GameProfileIconChanged =>
        _gameProfileIconChanged.AsObservable();

    // ===========================================================================
    // 
    // ===========================================================================

    public List<GameProfile> GetGameProfiles()
    {
        return _gameProfiles.Value;
    }

    private readonly Subject<(string ThemeId, string FolderPath)> _cardThemeSaved = new();
    private readonly Subject<(string ThemeId, string AssetPath)> _cardThemeAssetChanged = new();
    private IReadOnlyDictionary<string, CardTheme>? _cardThemesCache;
    private readonly ConcurrentDictionary<string, byte> _failedCardThemes = new(StringComparer.OrdinalIgnoreCase);
    private volatile bool _builtInCardThemesOnly;

    public IObservable<(string ThemeId, string FolderPath)> CardThemeSaved => _cardThemeSaved.AsObservable();
    public IObservable<(string ThemeId, string AssetPath)> CardThemeAssetChanged => _cardThemeAssetChanged.AsObservable();

    public IReadOnlyDictionary<string, CardTheme> GetCardThemes() => _cardThemesCache ??= CardThemeStorage.LoadAll();

    public void InvalidateCardThemesCache() => _cardThemesCache = null;

    private void PublishCardThemes()
    {
        _cardThemes.OnNext(GetCardThemes().Values.ToList());
    }

    public CardTheme GetGlobalCardTheme(bool isLight)
    {
        if (_builtInCardThemesOnly)
            return GetBuiltInCardTheme(isLight);

        var themes = GetCardThemes();
        var preferences = _preferences;
        string? themeId = isLight ? preferences.LightCardThemeId : preferences.DarkCardThemeId;
        if (!string.IsNullOrWhiteSpace(themeId) && themes.TryGetValue(themeId, out var selected))
            return GetRenderableCardTheme(selected, isLight);

        // Keep the workspace's editable legacy default as the initial dark choice.
        if (!isLight && themeId is null && themes.TryGetValue(CardTheme.LegacyDefaultId, out var legacy))
            return GetRenderableCardTheme(legacy, isLight);

        return GetBuiltInCardTheme(isLight);
    }

    public CardTheme GetCardThemeForProfile(GameProfile? profile)
    {
        bool isLight = _isLightMode;
        if (_builtInCardThemesOnly)
            return GetBuiltInCardTheme(isLight);

        string? themeId = profile?.Settings.GetCardThemeOverride(isLight);
        if (!string.IsNullOrWhiteSpace(themeId))
        {
            return GetCardThemes().TryGetValue(themeId, out var theme)
                ? GetRenderableCardTheme(theme, isLight)
                : GetBuiltInCardTheme(isLight);
        }

        return GetGlobalCardTheme(isLight);
    }

    public CardTheme GetCurrentCardTheme() => GetCardThemeForProfile(CurrentGameProfile);

    private CardTheme GetBuiltInCardTheme(bool isLight) =>
        GetCardThemes()[isLight ? CardTheme.DefaultLightId : CardTheme.DefaultDarkId];

    public CardTheme GetRenderableCardTheme(CardTheme theme) => GetRenderableCardTheme(theme, _isLightMode);

    private CardTheme GetRenderableCardTheme(CardTheme theme, bool isLight) =>
        !theme.IsBuiltIn && (_builtInCardThemesOnly || _failedCardThemes.ContainsKey(theme.Id))
            ? GetBuiltInCardTheme(isLight)
            : theme;

    public bool RejectCardTheme(string themeId) => _failedCardThemes.TryAdd(themeId, 0);

    public void RefreshCardThemeSelection() => _cardThemeSelectionChanged.OnNext(Unit.Default);

    public void RetryCustomCardThemes()
    {
        _builtInCardThemesOnly = false;
        _failedCardThemes.Clear();
        RefreshCardThemeSelection();
    }

    public CardTheme LoadCardThemeForEditing(string themeId)
    {
        if (!GetCardThemes().TryGetValue(themeId, out var theme) || theme.IsBuiltIn)
            throw new InvalidOperationException("The selected card theme is unavailable for editing.");

        return CardThemeStorage.LoadFromDirectory(theme.FolderPath);
    }

    public void SaveCardTheme(CardTheme theme)
    {
        var themes = GetCardThemes();
        if (themes.TryGetValue(theme.Id, out var latest) && !string.IsNullOrWhiteSpace(latest.DisplayName))
        {
            theme.DisplayName = latest.DisplayName;
        }

        var saved = PersistCardTheme(theme);
        _cardThemeSaved.OnNext((saved.Id, saved.FolderPath));
        PublishCardThemes();
    }

    private CardTheme PersistCardTheme(CardTheme theme)
    {
        CardThemeStorage.Save(theme);

        // Publish a separate snapshot so subsequent editor changes can't affect live cards.
        var saved = CardThemeStorage.LoadFromDirectory(theme.FolderPath);
        _cardThemesCache = new Dictionary<string, CardTheme>(GetCardThemes(), StringComparer.OrdinalIgnoreCase)
        {
            [saved.Id] = saved
        };
        _failedCardThemes.TryRemove(saved.Id, out _);
        return saved;
    }

    public string SerializeCardThemeSnapshot(CardTheme theme) =>
        CardThemeStorage.SerializeComparisonSnapshot(theme);

    public void RenameCardTheme(string themeId, string newDisplayName)
    {
        var themes = GetCardThemes();
        if (!themes.TryGetValue(themeId, out var theme) || theme.IsBuiltIn)
            return;

        var edited = CardThemeStorage.LoadFromDirectory(theme.FolderPath);
        edited.DisplayName = newDisplayName.Trim();
        PersistCardTheme(edited);
        PublishCardThemes();
    }

    public void DeleteCardTheme(string themeId)
    {
        var themes = GetCardThemes();
        if (!themes.TryGetValue(themeId, out var theme) || theme.IsBuiltIn)
            return;

        if (!string.IsNullOrWhiteSpace(theme.FolderPath) && Directory.Exists(theme.FolderPath))
        {
            DeleteDirectoryWithRetry(theme.FolderPath);
        }

        bool profilesModified = false;
        foreach (var profile in _gameProfiles.Value)
        {
            var settings = profile.Settings;
            bool lightMatches = string.Equals(settings.GetCardThemeOverride(isLight: true), themeId, StringComparison.OrdinalIgnoreCase);
            bool darkMatches = string.Equals(settings.GetCardThemeOverride(isLight: false), themeId, StringComparison.OrdinalIgnoreCase);
            if (lightMatches)
                settings.LightCardThemeId = string.Empty;
            if (darkMatches)
                settings.DarkCardThemeId = string.Empty;

            if (string.Equals(settings.SelectedCardThemeId, themeId, StringComparison.OrdinalIgnoreCase))
                settings.SelectedCardThemeId = string.Empty;
            else if (!lightMatches && !darkMatches)
                continue;

            SaveProfileToDisk(profile);
            profilesModified = true;
        }

        InvalidateCardThemesCache();
        PublishCardThemes();
        _cardThemeSelectionChanged.OnNext(Unit.Default);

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
            proposedId => !string.Equals(proposedId, CardTheme.LegacyDefaultId, StringComparison.OrdinalIgnoreCase)
                && !themes.ContainsKey(proposedId));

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
            _cardThemeSelectionChanged.OnNext(Unit.Default);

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
        var existingThemeIds = existingThemes.Keys.Append(CardTheme.LegacyDefaultId).ToList();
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
        _cardThemeSelectionChanged.OnNext(Unit.Default);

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
        _cardThemeAssetChanged.OnNext((theme.Id, destPath));
    }

    public void DeleteCardThemeAsset(CardTheme theme, string fileName)
    {
        if (string.IsNullOrWhiteSpace(theme.FolderPath) || string.IsNullOrWhiteSpace(fileName))
            return;

        string filePath = Path.Combine(theme.FolderPath, "Assets", fileName);
        if (File.Exists(filePath))
            File.Delete(filePath);

        CardThemeStorage.RefreshAssetsMetadata(theme);
        InvalidateCardThemesCache();
        _cardThemeAssetChanged.OnNext((theme.Id, filePath));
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

        ClearLaunchProfileReferences(profileId);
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

    public string? GetNamespaceKeywordConflict(string profileId, string keyword, string? currentKeyword = null)
    {
        var profile = _gameProfiles.Value.FirstOrDefault(p => p.Settings.ProfileId == profileId);
        if (profile is null)
            return null;

        var comparer = StringComparer.OrdinalIgnoreCase;
        keyword = keyword.Trim();

        return profile.Namespaces.Any(ns => comparer.Equals(ns.RoutingKeyword, keyword) &&
            !comparer.Equals(ns.RoutingKeyword, currentKeyword))
            ? "A namespace with this routing keyword already exists."
            : null;
    }

    public NamespaceDefinition CreateNamespace(string profileId, string routingKeyword)
    {
        var profile = GetGameProfile(profileId);
        var cleanedKeyword = routingKeyword.Trim();

        if (GetNamespaceKeywordConflict(profileId, cleanedKeyword) is { } error)
            throw new InvalidOperationException(error);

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
        if (profile.Settings.PrimaryNamespaceRoutingKeyword == routingKeyword)
            return;

        profile.Settings.PrimaryNamespaceRoutingKeyword = routingKeyword;
        SaveProfileToDisk(profile);
        _gameProfiles.OnNext(_gameProfiles.Value.ToList());
        RefreshActiveProfileMods(profile);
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
        var namespaceDef = GetNamespace(profileId, routingKeyword);
        if (!File.Exists(sourceFilePath))
            return;

        string? previousPath = GameProfileAssets.GetSectionIconPath(namespaceDef.NamespaceFolderPath, sectionKey);
        GameProfileAssets.SaveSectionIcon(namespaceDef.NamespaceFolderPath, sectionKey, sourceFilePath);
        string? iconPath = GameProfileAssets.GetSectionIconPath(namespaceDef.NamespaceFolderPath, sectionKey);
        PublishSectionIconChange(profileId, routingKeyword, sectionKey, previousPath, iconPath);
        _gameProfiles.OnNext(_gameProfiles.Value.ToList());
    }

    public void DeleteSectionIcon(
        string profileId,
        string routingKeyword,
        string sectionKey)
    {
        var namespaceDef = GetNamespace(profileId, routingKeyword);
        string? previousPath = GameProfileAssets.GetSectionIconPath(namespaceDef.NamespaceFolderPath, sectionKey);
        if (previousPath is null)
            return;

        GameProfileAssets.DeleteSectionIcon(namespaceDef.NamespaceFolderPath, sectionKey);
        PublishSectionIconChange(profileId, routingKeyword, sectionKey, previousPath, iconPath: null);
        _gameProfiles.OnNext(_gameProfiles.Value.ToList());
    }

    public long GetIconRevision(string iconPath) =>
        _iconRevisions.GetValueOrDefault(Path.GetFullPath(iconPath));

    private void PublishSectionIconChange(
        string profileId, string routingKeyword, string sectionKey, string? previousPath, string? iconPath)
    {
        AdvanceIconRevisions(previousPath, iconPath);
        _sectionIconChanged.OnNext((profileId, routingKeyword, sectionKey, iconPath));
    }

    private void AdvanceIconRevisions(string? previousPath, string? iconPath)
    {
        if (previousPath is not null)
            AdvanceIconRevision(previousPath);
        if (iconPath is not null && !string.Equals(iconPath, previousPath, StringComparison.OrdinalIgnoreCase))
            AdvanceIconRevision(iconPath);
    }

    private void AdvanceIconRevision(string iconPath) =>
        _iconRevisions.AddOrUpdate(Path.GetFullPath(iconPath), 1, static (_, revision) => revision + 1);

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

    public IReadOnlyList<StartupProblem> Initialize(StartupWorkspace workspace, bool builtInCardThemesOnly)
    {
        if (workspace.SettingsProblem is not null)
            throw new InvalidOperationException("Resolve the app settings error before starting the workspace.");

        _preferences = workspace.Preferences;
        _cardThemesCache = workspace.Themes;
        _builtInCardThemesOnly = builtInCardThemesOnly;
        PublishCardThemes();

        var gameProfiles = workspace.Profiles.ToList();

        _gameProfiles.OnNext(gameProfiles);

        var enabledGameProfiles = gameProfiles
            .Where(profile => profile.Settings.IsProfileEnabled)
            .ToList();

        var preferences = _preferences;
        var launchProfile = preferences.UseSpecificLaunchProfile
            ? enabledGameProfiles.Find(profile => profile.Settings.ProfileId == preferences.LaunchProfileId)
            : null;
        launchProfile ??= enabledGameProfiles.Find(profile => profile.Settings.ProfileId == preferences.LastUsedProfileId);
        launchProfile ??= enabledGameProfiles.FirstOrDefault();
        var problems = new List<StartupProblem>();
        while (launchProfile is not null)
        {
            try
            {
                SelectGameProfile(launchProfile, remember: !workspace.HasIgnoredProfiles && workspace.ProfileProblems.Count == 0 && problems.Count == 0);
                break;
            }
            catch (Exception ex) when (StartupProblem.IsDataFailure(ex))
            {
                problems.Add(StartupProblem.FromException(
                    launchProfile.Settings.DisplayName, launchProfile.ProfileFolderPath, ex));
                ClearSelectedGame();
                gameProfiles.Remove(launchProfile);
                enabledGameProfiles.Remove(launchProfile);
                _gameProfiles.OnNext(gameProfiles.ToList());
                launchProfile = enabledGameProfiles.FirstOrDefault();
            }
        }

        return problems;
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

    public void SelectGameProfile(GameProfile gameProfile) => SelectGameProfile(gameProfile, remember: true);

    private void SelectGameProfile(GameProfile gameProfile, bool remember)
    {
        _selectedGameProfile.OnNext(gameProfile);
        SetActiveWatcher(gameProfile);
        var mods = ReloadMods(gameProfile);
        if (remember)
            RememberGameProfile(gameProfile);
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

    private void RefreshActiveProfileMods(GameProfile profile)
    {
        if (!ReferenceEquals(CurrentGameProfile, profile))
            return;

        try
        {
            ReloadMods(profile);
        }
        catch (Exception ex) when (StartupProblem.IsDataFailure(ex))
        {
            Debug.WriteLine($"Couldn't refresh mods for '{profile.Settings.DisplayName}': {ex.Message}");
        }
    }

    private IReadOnlyList<ParsedMod> ReloadMods(GameProfile? gameProfile)
    {
        _modOperationLock.Wait();
        try
        {
            if (_workspaceReloadRequired)
                return _parsedMods.Value.ToArray();

            if (gameProfile is null)
            {
                _mixState = new GameProfileMixState();
                _presets.OnNext([]);
                _parsedMods.OnNext([]);
                _unresolvedMods.OnNext([]);
                _mixSnapshot.OnNext(SelectionMixSnapshot.Empty);
                return [];
            }

            var presets = UserWorkspaceStorage.LoadPresets(gameProfile.Settings.ProfileId);
            var mixState = UserWorkspaceStorage.LoadMixState(gameProfile.Settings.ProfileId);
            var result = ModScanner.ScanMods(gameProfile);
            if (!Directory.Exists(gameProfile.Settings.ModsFolderPath))
            {
                // A disconnected or unconfigured mods folder has no disk state to reconcile.
                _mixState = mixState;
                _presets.OnNext(presets);
                _parsedMods.OnNext([]);
                _unresolvedMods.OnNext([]);
                _mixSnapshot.OnNext(SelectionMixSnapshot.Empty);
                return [];
            }

            RepairPrimaryNamespaceReferences(gameProfile, result.ParsedMods, presets, mixState);
            var resolvedMods = ModResolver.Resolve(result.ParsedMods, gameProfile);

            var eval = ReconcileMixWithDisk(gameProfile, result.ParsedMods, resolvedMods, presets, mixState, out bool mixChanged);
            if (mixChanged)
                UserWorkspaceStorage.SaveMixState(gameProfile.Settings.ProfileId, mixState);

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

    public async Task<string?> PrepareWorkspaceChangeAsync(string destination, bool move)
    {
        await _modOperationLock.WaitAsync();
        try
        {
            if (_workspaceReloadRequired)
                throw new InvalidOperationException("Reload the app before changing workspaces again.");

            string? warning = await Task.Run(() => WorkspaceLocation.PrepareChange(destination, move));
            _workspaceReloadRequired = true;
            _watcherSubscription?.Dispose();
            _watcherSubscription = null;
            return warning;
        }
        finally
        {
            _modOperationLock.Release();
        }
    }

    private void SetActiveWatcher(GameProfile? gameProfile)
    {
        _watcherSubscription?.Dispose();
        _watcherSubscription = null;

        if (gameProfile is null)
        {
            _parsedMods.OnNext([]);
            _unresolvedMods.OnNext([]);
            return;
        }

        if (!Directory.Exists(gameProfile.Settings.ModsFolderPath))
            return;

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

    public async Task ToggleModAsync(ParsedMod mod)
    {
        await _modOperationLock.WaitAsync();
        try
        {
            if (_selectedGameProfile.Value is not { } profile)
                return;

            await ExecuteFileOperationAsync(() =>
            {
                ModActivation.ToggleMod(mod, profile.Settings);
                return Task.CompletedTask;
            });
        }
        finally
        {
            _modOperationLock.Release();
        }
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
            if (targetResolved is null)
                return;

            var manualChanges = new HashSet<ParsedMod>();
            var added = new List<string>();
            var removed = new List<string>();

            await ExecuteFileOperationAsync(() =>
            {
                bool turningOn = targetMod.IsDisabled;

                var outgoing = new List<ParsedMod>();
                var conflictKey = SelectionMixEngine.GetConflictKey(targetResolved);
                if (turningOn && conflictKey is not null)
                {
                    outgoing.AddRange(resolvedMods
                        .Where(x => x.Mod != targetMod
                                    && !x.Mod.IsDisabled
                                    && SelectionMixEngine.TargetConflictKeyComparer.Instance.Equals(SelectionMixEngine.GetConflictKey(x), conflictKey))
                        .Select(x => x.Mod));
                }
                else if (!turningOn)
                {
                    outgoing.Add(targetMod);
                }

                manualChanges.UnionWith(ModActivation.ApplyChanges(
                    profile.Settings, outgoing, turningOn ? [targetMod] : []));
                foreach (var mod in manualChanges)
                {
                    string norm = SelectionMixEngine.GetNormalizedFolderName(mod, disabledPrefix);
                    (mod.IsDisabled ? removed : added).Add(norm);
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

            _modStatesChanged.OnNext(manualChanges);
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
            return await ApplyExpectedModsToDiskAsync(profile, resolvedMods, eval);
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
            return await ApplyExpectedModsToDiskAsync(profile, resolvedMods, eval);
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
            return await ApplyExpectedModsToDiskAsync(profile, resolvedMods, eval);
        }
        finally
        {
            _modOperationLock.Release();
        }
    }

    public IReadOnlyList<ModPreset> GetContextMenuPresets() =>
        CurrentPresets
            .OrderByDescending(preset => preset.ContextMenuPromotedAtUtc)
            .ThenBy(preset => preset.Name, StringComparer.OrdinalIgnoreCase)
            .ThenBy(preset => preset.Id, StringComparer.OrdinalIgnoreCase)
            .Take(5)
            .ToArray();

    public string? GetPresetNameError(string name, string? existingPresetId = null)
    {
        string cleanedName = name.Trim();
        if (string.IsNullOrWhiteSpace(cleanedName))
            return "Preset name cannot be empty.";

        return _presets.Value.Any(preset =>
            !string.Equals(preset.Id, existingPresetId, StringComparison.OrdinalIgnoreCase) &&
            string.Equals(preset.Name.Trim(), cleanedName, StringComparison.OrdinalIgnoreCase))
            ? "A preset with this name already exists."
            : null;
    }

    public ModPreset CreatePreset(string name, IEnumerable<string>? initialNormalizedFolderNames = null)
    {
        _modOperationLock.Wait();
        try
        {
            var profile = _selectedGameProfile.Value
                ?? throw new InvalidOperationException("No active game profile is selected.");

            string cleanedName = name.Trim();
            if (GetPresetNameError(cleanedName) is { } error)
                throw new ArgumentException(error, nameof(name));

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
                ModNormalizedFolderNames = normalizedList,
                ContextMenuPromotedAtUtc = normalizedList.Count > 0 ? DateTimeOffset.UtcNow : null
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

            if (GetPresetNameError(cleanedName, presetId) is { } error)
                throw new ArgumentException(error, nameof(newName));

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
        if (!string.IsNullOrWhiteSpace(normalizedFolderName))
            UpdatePresetMods(presetId, (_, members) => AddPresetMember(members, normalizedFolderName));
    }

    public void RemoveModFromPreset(string presetId, string normalizedFolderName)
    {
        if (!string.IsNullOrWhiteSpace(normalizedFolderName))
            UpdatePresetMods(presetId, (_, members) => RemovePresetMember(members, normalizedFolderName));
    }

    public void RemoveModsFromPreset(string presetId, IEnumerable<string> normalizedFolderNames)
    {
        var removeSet = normalizedFolderNames.ToHashSet(StringComparer.OrdinalIgnoreCase);
        if (removeSet.Count == 0)
            return;
        UpdatePresetMods(presetId, (_, members) => members.RemoveAll(removeSet.Contains) > 0);
    }

    public IReadOnlyList<ResolvedMod> FindPresetConflicts(string presetId, ResolvedMod targetMod)
    {
        var profile = _selectedGameProfile.Value;
        var preset = _presets.Value.FirstOrDefault(p => string.Equals(p.Id, presetId, StringComparison.OrdinalIgnoreCase));
        if (profile is null || preset is null)
            return [];
        var conflicts = FindPresetConflictCandidates(profile, targetMod);
        return preset.ModNormalizedFolderNames.Where(conflicts.ContainsKey).Select(folder => conflicts[folder]).ToList();
    }

    public IReadOnlyDictionary<string, ResolvedMod> FindPresetConflictCandidates(ResolvedMod targetMod) =>
        _selectedGameProfile.Value is { } profile
            ? FindPresetConflictCandidates(profile, targetMod)
            : new Dictionary<string, ResolvedMod>(StringComparer.OrdinalIgnoreCase);

    public void ReplaceConflictingModsInPreset(string presetId, ResolvedMod targetMod)
    {
        UpdatePresetMods(presetId, (profile, members) =>
        {
            string prefix = profile.Settings.DisabledFolderPrefix;
            string targetNorm = SelectionMixEngine.GetNormalizedFolderName(targetMod.Mod, prefix);
            var conflicts = FindPresetConflictCandidates(profile, targetMod);
            bool removed = members.RemoveAll(conflicts.ContainsKey) > 0;
            return AddPresetMember(members, targetNorm) || removed;
        });
    }

    // Return the current replacements without saving if they differ from the displayed hints.
    public async Task<(bool Applied, IReadOnlyList<PresetMembershipReplacement> Replacements)> UpdatePresetMembershipsAsync(
        ResolvedMod targetMod,
        GameProfile? originalProfile,
        IReadOnlyList<ModPreset> originalPresets,
        IReadOnlyList<ModPresetMembershipChange> changes,
        IReadOnlyList<PresetMembershipReplacement> displayedReplacements)
    {
        if (changes.Count == 0)
            return (true, []);

        await _modOperationLock.WaitAsync();
        try
        {
            var profile = _selectedGameProfile.Value;
            var currentPresets = _presets.Value;
            bool presetsReloaded = !ReferenceEquals(currentPresets, originalPresets);
            if (profile is null || !ReferenceEquals(profile, originalProfile) ||
                (presetsReloaded && !HaveSamePresetContents(originalPresets, currentPresets)))
            {
                throw new InvalidOperationException("Presets changed while the picker was open. Close and reopen it to refresh the list.");
            }

            string prefix = profile.Settings.DisabledFolderPrefix;
            string targetNorm = SelectionMixEngine.GetNormalizedFolderName(targetMod.Mod, prefix);
            if (presetsReloaded && changes.Any(change => change.IncludeMod) && !_parsedMods.Value.Any(mod =>
                    string.Equals(SelectionMixEngine.GetNormalizedFolderName(mod, prefix), targetNorm, StringComparison.OrdinalIgnoreCase)))
            {
                throw new InvalidOperationException("This mod is no longer available to add to presets.");
            }

            var changesById = changes.ToDictionary(change => change.PresetId, StringComparer.OrdinalIgnoreCase);
            var shortlist = GetContextMenuPresets().ToHashSet();
            var promotedAt = DateTimeOffset.UtcNow;
            var presets = currentPresets.ToList();
            var changedIds = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            var replacements = new List<PresetMembershipReplacement>();
            Dictionary<string, ResolvedMod>? conflicts = null;

            for (int index = 0; index < presets.Count; index++)
            {
                var preset = presets[index];
                if (!changesById.TryGetValue(preset.Id, out var change))
                    continue;

                var members = preset.ModNormalizedFolderNames.ToList();
                if (change.IncludeMod)
                {
                    if (!AddPresetMember(members, targetNorm))
                        continue;

                    conflicts ??= FindPresetConflictCandidates(profile, targetMod);
                    foreach (string folder in preset.ModNormalizedFolderNames)
                    {
                        if (conflicts.TryGetValue(folder, out var conflict))
                        {
                            replacements.Add(new(preset.Id, folder, conflict.Mod.ModName));
                        }
                    }
                    members.RemoveAll(conflicts.ContainsKey);
                }
                else if (!RemovePresetMember(members, targetNorm))
                {
                    continue;
                }

                presets[index] = WithUpdatedPresetMembers(preset, members, shortlist.Contains(preset), promotedAt);
                changedIds.Add(preset.Id);
            }

            if (!replacements.ToHashSet().SetEquals(displayedReplacements))
                return (false, replacements);

            if (changedIds.Count > 0)
                SavePresetMembershipChanges(profile, presets, changedIds);

            return (true, []);
        }
        finally
        {
            _modOperationLock.Release();
        }
    }

    private static bool HaveSamePresetContents(IReadOnlyList<ModPreset> original, IReadOnlyList<ModPreset> current) =>
        original.Count == current.Count &&
        original.Zip(current).All(pair =>
            pair.First.Id == pair.Second.Id &&
            pair.First.Name == pair.Second.Name &&
            pair.First.ModNormalizedFolderNames.SequenceEqual(pair.Second.ModNormalizedFolderNames, StringComparer.OrdinalIgnoreCase));

    private static bool AddPresetMember(List<string> members, string normalizedFolderName)
    {
        if (members.Contains(normalizedFolderName, StringComparer.OrdinalIgnoreCase))
            return false;

        members.Add(normalizedFolderName);
        members.Sort(StringComparer.OrdinalIgnoreCase);
        return true;
    }

    private static bool RemovePresetMember(List<string> members, string normalizedFolderName) =>
        members.RemoveAll(name => string.Equals(name, normalizedFolderName, StringComparison.OrdinalIgnoreCase)) > 0;

    private void UpdatePresetMods(string presetId, Func<GameProfile, List<string>, bool> mutate)
    {
        _modOperationLock.Wait();
        try
        {
            var profile = _selectedGameProfile.Value;
            if (profile is null)
                return;

            var presets = _presets.Value.ToList();
            int index = presets.FindIndex(p => string.Equals(p.Id, presetId, StringComparison.OrdinalIgnoreCase));
            if (index < 0)
                return;

            var preset = presets[index];
            var members = preset.ModNormalizedFolderNames.ToList();
            if (!mutate(profile, members))
                return;

            presets[index] = WithUpdatedPresetMembers(
                preset, members, GetContextMenuPresets().Contains(preset), DateTimeOffset.UtcNow);
            SavePresetMembershipChanges(profile, presets, new HashSet<string>(StringComparer.OrdinalIgnoreCase) { preset.Id });
        }
        finally
        {
            _modOperationLock.Release();
        }
    }

    private static ModPreset WithUpdatedPresetMembers(
        ModPreset preset, List<string> members, bool alreadyInShortlist, DateTimeOffset promotedAt) =>
        new()
        {
            Id = preset.Id,
            Name = preset.Name,
            ModNormalizedFolderNames = members,
            // Existing menu rows keep their order. New entries move to the top.
            ContextMenuPromotedAtUtc = alreadyInShortlist ? preset.ContextMenuPromotedAtUtc : promotedAt
        };

    private void SavePresetMembershipChanges(GameProfile profile, List<ModPreset> presets, HashSet<string> changedIds)
    {
        UserWorkspaceStorage.SavePresets(profile.Settings.ProfileId, presets);
        _presets.OnNext(presets);

        if (_mixState.Layers.Any(layer => layer.Kind == MixLayerKind.Preset && changedIds.Contains(layer.PresetId)))
        {
            var resolvedMods = ModResolver.Resolve(_parsedMods.Value, profile);
            var eval = EvaluateCurrentMix(profile, resolvedMods);
            _mixSnapshot.OnNext(eval.Snapshot);
        }
    }

    private Dictionary<string, ResolvedMod> FindPresetConflictCandidates(GameProfile profile, ResolvedMod targetMod)
    {
        var conflicts = new Dictionary<string, ResolvedMod>(StringComparer.OrdinalIgnoreCase);
        var conflictKey = SelectionMixEngine.GetConflictKey(targetMod);
        if (conflictKey is null)
            return conflicts;

        string prefix = profile.Settings.DisabledFolderPrefix;
        string targetNorm = SelectionMixEngine.GetNormalizedFolderName(targetMod.Mod, prefix);
        foreach (var mod in ModResolver.Resolve(_parsedMods.Value, profile))
        {
            string folder = SelectionMixEngine.GetNormalizedFolderName(mod.Mod, prefix);
            if (!string.Equals(folder, targetNorm, StringComparison.OrdinalIgnoreCase) &&
                Equals(SelectionMixEngine.GetConflictKey(mod), conflictKey))
            {
                conflicts.TryAdd(folder, mod);
            }
        }

        return conflicts;
    }

    private static SelectionMixEvaluationResult ReconcileMixWithDisk(
        GameProfile profile,
        IReadOnlyList<ParsedMod> parsedMods,
        IReadOnlyList<ResolvedMod> resolvedMods,
        List<ModPreset> presets,
        GameProfileMixState mixState,
        out bool mutated)
    {
        string prefix = profile.Settings.DisabledFolderPrefix;
        var existingNorms = parsedMods
            .Select(mod => SelectionMixEngine.GetNormalizedFolderName(mod, prefix))
            .ToHashSet(StringComparer.OrdinalIgnoreCase);

        var actualEnabledSet = resolvedMods
            .Select(resolved => resolved.Mod)
            .Where(mod => !mod.IsDisabled)
            .Select(mod => SelectionMixEngine.GetNormalizedFolderName(mod, prefix))
            .ToHashSet(StringComparer.OrdinalIgnoreCase);

        // Older mix files lack layer IDs. Assign them once so reloads preserve row identity.
        mutated = false;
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
            mixState.LastExpectedEnabledMods = eval.ExpectedEnabledMods.OrderBy(x => x, StringComparer.OrdinalIgnoreCase).ToList();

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
        IReadOnlyList<ResolvedMod> resolvedMods,
        SelectionMixEvaluationResult eval)
    {
        var settings = profile.Settings;
        string prefix = settings.DisabledFolderPrefix;
        bool disabledAnyMod = false;

        await ExecuteFileOperationAsync(() =>
        {
            var outgoing = new List<ParsedMod>();
            var incoming = new List<ParsedMod>();
            foreach (var resolved in resolvedMods)
            {
                var mod = resolved.Mod;
                string norm = SelectionMixEngine.GetNormalizedFolderName(mod, prefix);
                bool shouldEnable = eval.ExpectedEnabledMods.Contains(norm);
                if (shouldEnable == !mod.IsDisabled)
                    continue;

                (shouldEnable ? incoming : outgoing).Add(mod);
            }

            disabledAnyMod = ModActivation.ApplyChanges(settings, outgoing, incoming)
                .Any(mod => mod.IsDisabled);

            return Task.CompletedTask;
        });

        SaveMixState(settings.ProfileId, eval.ExpectedEnabledMods);
        _mixSnapshot.OnNext(eval.Snapshot);
        _modStatesChanged.OnNext(new HashSet<ParsedMod>());
        return disabledAnyMod;
    }

    private void SaveMixState(string profileId, IEnumerable<string> expectedEnabledMods)
    {
        _mixState.LastExpectedEnabledMods = expectedEnabledMods
            .OrderBy(x => x, StringComparer.OrdinalIgnoreCase)
            .ToList();

        UserWorkspaceStorage.SaveMixState(profileId, _mixState);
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

    public async Task<ModLinkInfo> AddModLinkAsync(
        string folderPath,
        string displayName,
        string url)
    {
        await _modOperationLock.WaitAsync();
        try
        {
            return await ModLinkResolver.CreateLink(folderPath, displayName, url);
        }
        finally
        {
            _modOperationLock.Release();
        }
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

    public void SaveGameProfileIcon(string profileId, string sourceFilePath)
    {
        var profile = GetGameProfile(profileId);
        var previousPath = GameProfileAssets.GetGameProfileIconPath(profile.ProfileFolderPath);
        GameProfileAssets.SaveGameProfileIcon(profile.ProfileFolderPath, sourceFilePath);
        var iconPath = GameProfileAssets.GetGameProfileIconPath(profile.ProfileFolderPath);
        AdvanceIconRevisions(previousPath, iconPath);
        _gameProfileIconChanged.OnNext((profileId, iconPath));
    }

    public void DeleteGameProfileIcon(string profileId)
    {
        var profile = GetGameProfile(profileId);
        var previousPath = GameProfileAssets.GetGameProfileIconPath(profile.ProfileFolderPath);
        GameProfileAssets.DeleteGameProfileIcon(profile.ProfileFolderPath);
        AdvanceIconRevisions(previousPath, iconPath: null);
        _gameProfileIconChanged.OnNext((profileId, null));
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
