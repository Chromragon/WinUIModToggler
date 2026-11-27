using CommunityToolkit.Mvvm.ComponentModel;
using System.Collections.ObjectModel;
using WinUIModToggler.AppRuntime.Services;
using WinUIModToggler.AppRuntime.Utilities;

namespace WinUIModToggler.ViewModels.GameProfiles;

public sealed partial class ModDetailsPageViewModel(AppRuntimeContext runtime) : ObservableObject
{
    private string _profileId = string.Empty;

    [ObservableProperty]
    public partial ModListItemViewModel? Mod { get; private set; }

    public ObservableCollection<ModLinkInfo> Links { get; } = [];

    public void Initialize(string profileId, ModListItemViewModel mod)
    {
        _profileId = profileId;
        Mod = mod;

        Links.Clear();
        foreach (var link in runtime.FindLinks(mod.FolderPath))
            Links.Add(link);
    }

    public async Task UpdateMetadataAsync(string name, string? author, string? version)
    {
        var mod = Mod ?? throw new InvalidOperationException("No mod is open.");
        var updated = await runtime.UpdateModMetadataAsync(_profileId, mod.FolderPath, name, author, version);
        Mod = mod with { Resolved = mod.Resolved with { Mod = updated } };

        for (int index = 0; index < Links.Count; index++)
        {
            var link = Links[index];
            string path = Path.Combine(updated.FolderPath, Path.GetFileName(link.ShortcutPath));
            if (path != link.ShortcutPath)
                Links[index] = link with { ShortcutPath = path };
        }
    }

    public async Task SaveLinkAsync(ModLinkInfo? existing, string displayName, string url)
    {
        var mod = Mod ?? throw new InvalidOperationException("No mod is open.");
        if (existing is null)
        {
            var link = await runtime.AddModLinkAsync(mod.FolderPath, displayName, url);
            Links.Add(link);
        }
        else
        {
            var updated = await runtime.UpdateModLinkAsync(existing.ShortcutPath, displayName, url);
            Links[Links.IndexOf(existing)] = updated;
        }
    }

    public async Task DeleteLinkAsync(ModLinkInfo link)
    {
        await runtime.DeleteModLinkAsync(link.ShortcutPath);
        Links.Remove(link);
    }
}
