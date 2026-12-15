using System.Reactive;
using System.Reactive.Concurrency;
using System.Reactive.Linq;
using WinUIModToggler.AppRuntime.Models;
using WinUIModToggler.AppRuntime.Utilities;

namespace WinUIModToggler.AppRuntime.Services;

public sealed partial class AppRuntimeContext
{
    public IObservable<Unit> ObserveProfileModFolderChanges(string profileId) =>
        GameProfiles.CombineLatest(SelectedGameProfile, (profiles, active) =>
                (Path: profiles.Find(profile => profile.Settings.ProfileId == profileId)?.Settings.ModsFolderPath,
                 IsActive: active?.Settings.ProfileId == profileId))
            .DistinctUntilChanged()
            .Select((source, index) =>
            {
                // The active profile already has a runtime watcher. Settings can also
                // display profiles that do not have an active watcher.
                IObservable<Unit> changes = source.IsActive
                    ? ParsedMods.Skip(1).Select(_ => Unit.Default)
                        .Merge(UnresolvedMods.Skip(1).Select(_ => Unit.Default))
                    : Observable.Defer(() => Directory.Exists(source.Path)
                            ? ModFolderWatcher.Watch(source.Path!).Select(_ => Unit.Default)
                            : Observable.Empty<Unit>())
                        .Catch<Unit, IOException>(_ => Observable.Empty<Unit>())
                        .Catch<Unit, UnauthorizedAccessException>(_ => Observable.Empty<Unit>())
                        .Catch<Unit, ArgumentException>(_ => Observable.Empty<Unit>())
                        .SubscribeOn(TaskPoolScheduler.Default);
                return index == 0 ? changes : changes.StartWith(Unit.Default);
            })
            .Switch()
            .Throttle(TimeSpan.FromMilliseconds(100));

    public async Task<(IReadOnlyList<UnresolvedMod> Folders, IReadOnlyList<ParsedMod> InferredMods)> ScanUnresolvedModsAsync(
        string profileId, CancellationToken cancellationToken)
    {
        var profile = GetGameProfile(profileId);
        return await Task.Run(() =>
        {
            cancellationToken.ThrowIfCancellationRequested();
            var scan = ModScanner.ScanMods(profile);

            var folders = scan.UnresolvedMods.Concat(ModResolver.FindUnresolvedMods(scan.ParsedMods, profile)
                .Select(item => new UnresolvedMod
                {
                    FolderPath = item.Mod.FolderPath,
                    FolderName = item.Mod.FolderName,
                    IsDisabled = item.Mod.IsDisabled,
                    ParsedMod = item.Mod,
                    Reason = item.Reason
                }))
                .OrderBy(mod => mod.FolderName, StringComparer.CurrentCultureIgnoreCase)
                .ToArray();

            var managedNames = profile.Namespaces.Select(ns => ns.RoutingKeyword).ToHashSet(StringComparer.OrdinalIgnoreCase);
            var inferredMods = scan.ParsedMods
                .Where(mod => mod.HasExplicitNamespace && !managedNames.Contains(mod.NamespaceRoutingKeyword))
                .ToArray();

            return (folders, inferredMods);
        }, cancellationToken);
    }
}
