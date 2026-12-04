using System.Diagnostics;
using WinUIModToggler.AppRuntime.Models;
using WinUIModToggler.AppRuntime.Utilities;

namespace WinUIModToggler.AppRuntime.Services;

public sealed partial class AppRuntimeContext
{
    private volatile bool _cachePreviewsOnDisk = true;

    public bool CachePreviewsOnDisk => _cachePreviewsOnDisk;

    public void SetCachePreviewsOnDisk(bool enabled)
    {
        UserWorkspaceStorage.SaveAppPreferences(new AppPreferences { CachePreviewsOnDisk = enabled });
        _cachePreviewsOnDisk = enabled;
    }

    private void LoadAppPreferences()
    {
        try
        {
            _cachePreviewsOnDisk = UserWorkspaceStorage.LoadAppPreferences().CachePreviewsOnDisk;
        }
        catch (Exception ex) when (ex is WorkspaceDataException or IOException or UnauthorizedAccessException)
        {
            Debug.WriteLine($"Couldn't load app settings: {ex.Message}");
        }
    }
}
