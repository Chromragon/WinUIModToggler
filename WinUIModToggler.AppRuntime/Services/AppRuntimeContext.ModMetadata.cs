using System.Collections.ObjectModel;
using WinUIModToggler.AppRuntime.Models;
using WinUIModToggler.AppRuntime.Utilities;

namespace WinUIModToggler.AppRuntime.Services;

public sealed partial class AppRuntimeContext
{
    public async Task<ParsedMod> UpdateModMetadataAsync(
        string profileId, string folderPath, string name, string? author, string? version)
    {
        name = name.Trim();
        author = string.IsNullOrWhiteSpace(author) ? null : author.Trim();
        version = string.IsNullOrWhiteSpace(version) ? null : version.Trim();

        await _modOperationLock.WaitAsync();
        try
        {
            var settings = GetGameProfile(profileId).Settings;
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
                throw new ArgumentException("This folder name could not be interpreted as a mod.");

            string newName = ModFolderNameBuilder.Build(
                name, author, original.TargetNamespace, original.Target, version, original.IsDisabled, disabledPrefix);
            if (name.Length == 0 || newName.IndexOfAny(Path.GetInvalidFileNameChars()) >= 0 || newName.EndsWith('.')
                || !ModFolderParser.TryParse(newName, disabledPrefix, out var renamed)
                || renamed.ModName != name || renamed.Author != author || renamed.Version != version
                || renamed.Target != original.Target || renamed.TargetNamespace != original.TargetNamespace
                || renamed.IsDisabled != original.IsDisabled)
            {
                throw new ArgumentException(
                    "Enter a valid mod name and a version such as 1.2. Author is available for mods with a target.");
            }

            if (original.ModName == name && original.Author == author && original.Version == version)
                newName = folderName;

            string destination = Path.Combine(root, newName);
            var updated = new ParsedMod
            {
                FolderName = newName,
                FolderPath = destination,
                IsDisabled = renamed.IsDisabled,
                HasExplicitNamespace = renamed.TargetNamespace.Length > 0,
                NamespaceRoutingKeyword = string.IsNullOrEmpty(renamed.TargetNamespace)
                    ? settings.PrimaryNamespaceRoutingKeyword : renamed.TargetNamespace,
                Target = renamed.Target,
                ModName = name,
                Author = author,
                Version = version
            };

            if (destination == folderPath)
                return updated;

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

            await ExecuteFileOperationAsync(() =>
            {
                RenameModFolder(profileId, folderPath, destination, oldKey, newKey, presets, mix);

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
                    var evaluation = EvaluateCurrentMix(active, ModResolver.Resolve(snapshot, active));
                    _mixSnapshot.OnNext(evaluation.Snapshot);
                }

                return Task.CompletedTask;
            });

            return updated;
        }
        finally
        {
            _modOperationLock.Release();
        }
    }

    private static void RenameModFolder(
        string profileId, string source, string destination, string oldKey, string newKey,
        List<ModPreset> presets, GameProfileMixState mix)
    {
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
