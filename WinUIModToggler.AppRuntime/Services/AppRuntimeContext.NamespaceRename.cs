using System.Diagnostics;
using WinUIModToggler.AppRuntime.Models;
using WinUIModToggler.AppRuntime.Utilities;

namespace WinUIModToggler.AppRuntime.Services;

public sealed partial class AppRuntimeContext
{
    public async Task RenameNamespaceAsync(string profileId, string currentKeyword, string newKeyword, bool updateModReferences)
    {
        if (string.IsNullOrWhiteSpace(newKeyword) || newKeyword != newKeyword.Trim() ||
            newKeyword.EndsWith('.') || newKeyword.IndexOfAny(Path.GetInvalidFileNameChars()) >= 0 ||
            newKeyword.IndexOfAny(['[', ']', '(', ')', '-']) >= 0)
        {
            throw new ArgumentException("Enter a valid routing keyword.", nameof(newKeyword));
        }

        await _modOperationLock.WaitAsync();
        GameProfile profile;
        try
        {
            profile = GetGameProfile(profileId);
            if (GetNamespaceKeywordConflict(profileId, newKeyword, currentKeyword) is { } error)
                throw new InvalidOperationException(error);

            var original = GetNamespace(profileId, currentKeyword);
            if (original.RoutingKeyword == newKeyword)
                return;

            await ExecuteFileOperationAsync(() =>
            {
                RenameNamespace(profile, original, newKeyword, updateModReferences);
                return Task.CompletedTask;
            });
        }
        finally
        {
            _modOperationLock.Release();
        }

        _gameProfiles.OnNext(_gameProfiles.Value.ToList());
        if (CurrentGameProfile?.Settings.ProfileId == profileId)
        {
            try
            {
                ReloadMods(profile);
            }
            catch (Exception ex) when (StartupProblem.IsDataFailure(ex))
            {
                Debug.WriteLine($"Couldn't refresh mods after renaming a namespace: {ex.Message}");
            }
        }
    }

    private static void RenameNamespace(GameProfile profile, NamespaceDefinition original, string newKeyword,
        bool updateModReferences)
    {
        var settings = profile.Settings;
        string profileId = settings.ProfileId;
        string oldKeyword = original.RoutingKeyword;
        string previousPrimary = settings.PrimaryNamespaceRoutingKeyword;
        var comparer = StringComparer.OrdinalIgnoreCase;
        string RenameTag(string name) => ModFolderParser.ReplaceNamespaceTag(name, oldKeyword, newKeyword);

        var moves = updateModReferences ? PlanNamespaceModFolderMoves(settings, RenameTag) : [];
        var presets = updateModReferences ? UserWorkspaceStorage.LoadPresets(profileId) : null;
        var mix = updateModReferences ? UserWorkspaceStorage.LoadMixState(profileId) : null;
        string destination = Path.Combine(Path.GetDirectoryName(original.NamespaceFolderPath)!, newKeyword);
        var renamed = new NamespaceDefinition
        {
            RoutingKeyword = newKeyword,
            NamespaceFolderPath = destination,
            Sections = original.Sections,
            Dimensions = original.Dimensions
        };
        int namespaceIndex = profile.Namespaces.IndexOf(original);

        var rollback = new Stack<Action>();
        try
        {
            ModFolderRenamer.MoveTo(original.NamespaceFolderPath, destination);
            rollback.Push(() => ModFolderRenamer.MoveTo(destination, original.NamespaceFolderPath));

            foreach (var (source, target) in moves)
            {
                ModFolderRenamer.MoveTo(source, target);
                rollback.Push(() => ModFolderRenamer.MoveTo(target, source));
            }

            if (presets is not null && mix is not null)
                UpdateModFolderReferences(profileId, presets, mix, RenameTag, rollback);

            if (comparer.Equals(previousPrimary, oldKeyword))
                settings.PrimaryNamespaceRoutingKeyword = newKeyword;
            UserWorkspaceStorage.SaveGameProfileSettings(profile);
            profile.Namespaces[namespaceIndex] = renamed;
        }
        catch (Exception failure)
        {
            settings.PrimaryNamespaceRoutingKeyword = previousPrimary;
            RollbackFolderReferenceChanges(rollback, failure, "The namespace rename failed and some changes could not be reverted.");
            throw;
        }
    }

    private static List<(string Source, string Target)> PlanNamespaceModFolderMoves(
        GameProfileSettings settings, Func<string, string> renameTag)
    {
        if (string.IsNullOrWhiteSpace(settings.ModsFolderPath))
            return [];

        string root = Path.GetFullPath(settings.ModsFolderPath);
        var folders = Directory.GetDirectories(root);
        string disabledPrefix = settings.DisabledFolderPrefix;
        var comparer = StringComparer.OrdinalIgnoreCase;
        var existingNames = folders.Select(path => ModFolderParser.StripDisabledPrefix(Path.GetFileName(path), disabledPrefix))
            .ToHashSet(comparer);
        var plannedNames = new HashSet<string>(comparer);
        var moves = new List<(string Source, string Target)>();

        foreach (string folder in folders)
        {
            string name = Path.GetFileName(folder);
            string normalized = ModFolderParser.StripDisabledPrefix(name, disabledPrefix);
            string updated = renameTag(normalized);
            if (updated == normalized)
                continue;

            string updatedName = name[..(name.Length - normalized.Length)] + updated;
            string destination = Path.Combine(root, updatedName);
            if (!comparer.Equals(normalized, updated) &&
                (existingNames.Contains(updated) || !plannedNames.Add(updated) || Path.Exists(destination)))
            {
                throw new IOException($"A mod folder named '{updatedName}' already exists or would be created twice.");
            }

            moves.Add((folder, destination));
        }

        return moves;
    }
}
