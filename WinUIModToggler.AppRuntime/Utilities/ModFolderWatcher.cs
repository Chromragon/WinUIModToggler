using System.Reactive.Linq;

namespace WinUIModToggler.AppRuntime.Utilities;

public sealed record FileSystemChange(
    WatcherChangeTypes ChangeType,
    string FullPath);

public static class ModFolderWatcher
{
    public static IObservable<FileSystemChange> Watch(string path)
    {
        return Observable.Using(
            () => CreateWatcher(path),
            watcher =>
            {
                var created =
                    Observable.FromEventPattern<FileSystemEventHandler, FileSystemEventArgs>(
                        h => watcher.Created += h,
                        h => watcher.Created -= h)
                    .Select(e => new FileSystemChange(
                        WatcherChangeTypes.Created,
                        e.EventArgs.FullPath));

                var deleted =
                    Observable.FromEventPattern<FileSystemEventHandler, FileSystemEventArgs>(
                        h => watcher.Deleted += h,
                        h => watcher.Deleted -= h)
                    .Select(e => new FileSystemChange(
                        WatcherChangeTypes.Deleted,
                        e.EventArgs.FullPath));

                var renamed =
                    Observable.FromEventPattern<RenamedEventHandler, RenamedEventArgs>(
                        h => watcher.Renamed += h,
                        h => watcher.Renamed -= h)
                    .Select(e => new FileSystemChange(
                        WatcherChangeTypes.Renamed,
                        e.EventArgs.FullPath));

                return Observable.Merge(
                    created,
                    deleted,
                    renamed);
            });
    }

    private static FileSystemWatcher CreateWatcher(string path)
    {
        return new FileSystemWatcher(path)
        {
            IncludeSubdirectories = false,
            EnableRaisingEvents = true,
            NotifyFilter =
                NotifyFilters.FileName |
                NotifyFilters.DirectoryName |
                NotifyFilters.LastWrite
        };
    }
}