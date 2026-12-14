using System.Collections.ObjectModel;
using WinUIModToggler.AppRuntime.Models;
using WinUIModToggler.AppRuntime.Utilities;

namespace WinUIModToggler.AppRuntime.Services;

public sealed partial class AppRuntimeContext
{
    public Task<ParsedMod> UpdateModMetadataAsync(
        string profileId, string folderPath, string name, string? author, string? version) =>
        UpdateModFolderAsync(profileId, folderPath, (_, original) =>
            (name.Trim(),
                string.IsNullOrWhiteSpace(author) ? null : author.Trim(),
                string.IsNullOrWhiteSpace(version) ? null : version.Trim(),
                original.TargetNamespace, original.Target),
            (_, _, updated) => updated,
            "Check the mod name and author. Use a version such as 1.2.");

    private async Task<TResult> UpdateModFolderAsync<TResult>(
        string profileId,
        string folderPath,
        Func<GameProfile, ModFolderParseResult,
            (string Name, string? Author, string? Version, string NamespaceTag, string Target)> edit,
        Func<GameProfile, ParsedMod, ParsedMod, TResult> validate,
        string validationError, bool allowUnparsed = false)
    {
        await _modOperationLock.WaitAsync();
        try
        {
            var profile = GetGameProfile(profileId);
            var settings = profile.Settings;
            string root = Path.TrimEndingDirectorySeparator(Path.GetFullPath(settings.ModsFolderPath));
            folderPath = Path.GetFullPath(folderPath);
            if (!string.Equals(Path.GetDirectoryName(folderPath), root, StringComparison.OrdinalIgnoreCase)
                || !Directory.Exists(folderPath))
            {
                throw new IOException("The mod folder is no longer in this profile.");
            }

            string folderName = Path.GetFileName(folderPath);
            string disabledPrefix = settings.DisabledFolderPrefix;
            if (!ModFolderParser.TryParse(folderName, disabledPrefix, out var original))
            {
                if (!allowUnparsed)
                    throw new ArgumentException("This folder name could not be interpreted as a mod.");

                bool disabled = ModFolderParser.IsDisabled(folderName, disabledPrefix);
                string normalizedName = disabled ? folderName[disabledPrefix.Length..] : folderName;
                original = new ModFolderParseResult(
                    folderName, normalizedName, disabled, string.Empty, string.Empty, null, normalizedName, null);
            }

            var (name, author, version, namespaceTag, target) = edit(profile, original);
            string newName = ModFolderNameBuilder.Build(
                name, author, namespaceTag, target, version, original.IsDisabled, disabledPrefix);
            if (name.Length == 0 || newName.IndexOfAny(Path.GetInvalidFileNameChars()) >= 0 || newName.EndsWith('.')
                || !ModFolderParser.TryParse(newName, disabledPrefix, out var renamed)
                || renamed.ModName != name || renamed.Author != author || renamed.Version != version
                || renamed.Target != target || renamed.TargetNamespace != namespaceTag
                || renamed.IsDisabled != original.IsDisabled)
            {
                throw new ArgumentException(validationError);
            }

            if (original.ModName == name && original.Author == author && original.Version == version
                && original.Target == target && original.TargetNamespace == namespaceTag)
            {
                newName = folderName;
            }

            string destination = Path.Combine(root, newName);
            var updated = CreateParsedMod(renamed, destination, settings);
            var result = validate(profile, CreateParsedMod(original, folderPath, settings), updated);
            if (destination == folderPath)
                return result;

            string oldKey = original.NormalizedFolderName;
            string newKey = renamed.NormalizedFolderName;
            if (!string.Equals(oldKey, newKey, StringComparison.OrdinalIgnoreCase)
                && (Directory.Exists(Path.Combine(root, newKey))
                    || Directory.Exists(Path.Combine(root, disabledPrefix + newKey))))
            {
                throw new IOException("A mod with that folder name already exists.");
            }

            var presets = UserWorkspaceStorage.LoadPresets(profileId);
            var mix = UserWorkspaceStorage.LoadMixState(profileId);

            bool routingChanged = original.Target != target || original.TargetNamespace != namespaceTag;
            await ExecuteFileOperationAsync(() =>
            {
                RenameModFolder(profile, folderPath, destination, oldKey, newKey, presets, mix, routingChanged);

                if (CurrentGameProfile is { } active && active.Settings.ProfileId == profileId)
                {
                    // A scan can preserve the path separators from the configured mods folder.
                    var renamedPaths = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { folderPath, destination };
                    var mods = _parsedMods.Value
                        .Where(mod => !renamedPaths.Contains(Path.GetFullPath(mod.FolderPath)))
                        .Append(updated)
                        .OrderBy(mod => mod.NamespaceRoutingKeyword, StringComparer.OrdinalIgnoreCase)
                        .ThenBy(mod => mod.Target, StringComparer.OrdinalIgnoreCase)
                        .ThenBy(mod => mod.IsDisabled)
                        .ThenBy(mod => mod.ModName, StringComparer.OrdinalIgnoreCase);
                    var snapshot = new ObservableCollection<ParsedMod>(mods);
                    _mixState = mix;
                    _presets.OnNext(presets);
                    _parsedMods.OnNext(snapshot);
                    if (_unresolvedMods.Value.Any(mod => renamedPaths.Contains(Path.GetFullPath(mod.FolderPath))))
                        _unresolvedMods.OnNext(new ObservableCollection<UnresolvedMod>(_unresolvedMods.Value
                            .Where(mod => !renamedPaths.Contains(Path.GetFullPath(mod.FolderPath)))));
                    var evaluation = EvaluateCurrentMix(active, ModResolver.Resolve(snapshot, active));
                    _mixSnapshot.OnNext(evaluation.Snapshot);
                }

                return Task.CompletedTask;
            });

            return result;
        }
        finally
        {
            _modOperationLock.Release();
        }
    }

    private static ParsedMod CreateParsedMod(ModFolderParseResult parsed, string path, GameProfileSettings settings) =>
        new()
        {
            FolderName = Path.GetFileName(path),
            FolderPath = path,
            IsDisabled = parsed.IsDisabled,
            HasExplicitNamespace = parsed.TargetNamespace.Length > 0,
            NamespaceRoutingKeyword = parsed.TargetNamespace.Length == 0
                ? settings.PrimaryNamespaceRoutingKeyword : parsed.TargetNamespace,
            Target = parsed.Target,
            ModName = parsed.ModName,
            Author = parsed.Author,
            Version = parsed.Version
        };

    private static void RenameModFolder(
        GameProfile profile, string source, string destination, string oldKey, string newKey,
        List<ModPreset> presets, GameProfileMixState mix, bool routingChanged)
    {
        string profileId = profile.Settings.ProfileId;
        var originals = new List<(List<string> Entries, string[] Values)>();
        bool ReplaceName(IEnumerable<List<string>> lists)
        {
            bool changed = false;
            foreach (var entries in lists)
            {
                if (!entries.Contains(oldKey, StringComparer.OrdinalIgnoreCase))
                    continue;

                originals.Add((entries, entries.ToArray()));
                var updated = entries.Select(value => string.Equals(value, oldKey, StringComparison.OrdinalIgnoreCase)
                    ? newKey : value).Distinct(StringComparer.OrdinalIgnoreCase).ToList();
                entries.Clear();
                entries.AddRange(updated);
                changed = true;
            }

            return changed;
        }

        bool presetsChanged = ReplaceName(presets.Select(preset => preset.ModNormalizedFolderNames));
        bool mixChanged = ReplaceName(mix.Layers.SelectMany(layer => new[] { layer.AddedMods, layer.RemovedMods })
            .Append(mix.LastExpectedEnabledMods));

        ModFolderRenamer.MoveTo(source, destination);
        bool presetsSaved = false;
        try
        {
            if (routingChanged)
            {
                // A new conflict key can change what existing layers would enable.
                // Keep the layers consistent with the folder states the user already has on disk.
                var scan = ModScanner.ScanMods(profile);
                var resolved = ModResolver.Resolve(scan.ParsedMods, profile);
                ReconcileMixWithDisk(profile, scan.ParsedMods, resolved, presets, mix, out bool reconciled);
                mixChanged |= reconciled;
            }

            if (presetsChanged)
            {
                UserWorkspaceStorage.SavePresets(profileId, presets);
                presetsSaved = true;
            }

            if (mixChanged)
                UserWorkspaceStorage.SaveMixState(profileId, mix);
        }
        catch
        {
            ModFolderRenamer.MoveTo(destination, source);
            foreach (var (entries, values) in originals)
            {
                entries.Clear();
                entries.AddRange(values);
            }

            if (presetsSaved)
                UserWorkspaceStorage.SavePresets(profileId, presets);

            throw;
        }
    }
}
