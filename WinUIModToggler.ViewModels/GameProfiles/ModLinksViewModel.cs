using System.Collections.ObjectModel;
using System.Reactive;
using WinUIModToggler.AppRuntime.Services;
using WinUIModToggler.AppRuntime.Utilities;
using WinUIModToggler.UIPrimitives.Forms;

namespace WinUIModToggler.ViewModels.GameProfiles;

public sealed class ModLinksViewModel
{
    private readonly AppRuntimeContext _runtime;
    private readonly SemaphoreSlim _editLock;
    private string? _folderPath;

    public ObservableCollection<ModLinkViewModel> Links { get; } = [];
    public FormGroup<ModLinkFields, Unit> AddLinkForm { get; }

    public ModLinksViewModel(AppRuntimeContext runtime, string folderPath)
        : this(runtime, new SemaphoreSlim(1, 1))
    {
        _folderPath = folderPath;
        AddLoadedLinks(runtime.FindLinks(folderPath));
    }

    internal ModLinksViewModel(AppRuntimeContext runtime, SemaphoreSlim editLock)
    {
        _runtime = runtime;
        _editLock = editLock;

        AddLinkForm = FormGroup
            .Create(ModLinkFields.Create(string.Empty, string.Empty, () => Links.Select(link => link.DisplayName)))
            .OnSubmit(fields => AddLinkAsync(fields.DisplayName.Value, fields.Url.Value))
            .ResetOnSubmit()
            .Build();
    }

    internal async Task LoadAsync(string folderPath, CancellationToken cancellationToken)
    {
        await _editLock.WaitAsync(cancellationToken);
        try
        {
            cancellationToken.ThrowIfCancellationRequested();
            _folderPath = folderPath;
            Links.Clear();
            var links = await Task.Run(() => _runtime.FindLinks(folderPath), cancellationToken);
            cancellationToken.ThrowIfCancellationRequested();
            AddLoadedLinks(links);
        }
        finally
        {
            _editLock.Release();
        }
    }

    private void AddLoadedLinks(IEnumerable<ModLinkInfo> links)
    {
        foreach (var link in links)
            Links.Add(CreateLinkViewModel(link));
    }

    internal void UpdateFolderPath(string folderPath)
    {
        if (string.Equals(_folderPath, folderPath, StringComparison.Ordinal))
            return;

        _folderPath = folderPath;
        foreach (var link in Links)
        {
            string newPath = Path.Combine(folderPath, Path.GetFileName(link.Info.ShortcutPath));
            link.Info = link.Info with { ShortcutPath = newPath };
        }
    }

    private ModLinkViewModel CreateLinkViewModel(ModLinkInfo info) =>
        new(info, UpdateLinkAsync, DeleteLinkAsync, editingLink => Links
            .Where(link => !ReferenceEquals(link, editingLink))
            .Select(link => link.DisplayName));

    private async Task AddLinkAsync(string displayName, string url)
    {
        await _editLock.WaitAsync();
        try
        {
            string folderPath = _folderPath ?? throw new InvalidOperationException("No mod is open.");
            var created = await _runtime.AddModLinkAsync(folderPath, displayName, url);
            Links.Add(CreateLinkViewModel(created));
        }
        finally
        {
            _editLock.Release();
        }
    }

    private async Task UpdateLinkAsync(ModLinkViewModel link, string displayName, string url)
    {
        await _editLock.WaitAsync();
        try
        {
            if (!Links.Contains(link))
                throw new InvalidOperationException("This link was removed.");

            link.Info = await _runtime.UpdateModLinkAsync(link.Info.ShortcutPath, displayName, url);
        }
        finally
        {
            _editLock.Release();
        }
    }

    private async Task DeleteLinkAsync(ModLinkViewModel link)
    {
        await _editLock.WaitAsync();
        try
        {
            if (!Links.Contains(link))
                return;

            await _runtime.DeleteModLinkAsync(link.Info.ShortcutPath);
            Links.Remove(link);
        }
        finally
        {
            _editLock.Release();
        }
    }
}
