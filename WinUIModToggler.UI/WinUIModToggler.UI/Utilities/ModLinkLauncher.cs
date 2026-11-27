using System;
using System.Threading.Tasks;
using Windows.System;

namespace WinUIModToggler.UI.Utilities;

internal static class ModLinkLauncher
{
    public static async Task OpenAsync(string url)
    {
        if (!Uri.TryCreate(url, UriKind.Absolute, out var uri)
            || (uri.Scheme != Uri.UriSchemeHttp && uri.Scheme != Uri.UriSchemeHttps)
            || !await Launcher.LaunchUriAsync(uri))
        {
            throw new InvalidOperationException("Couldn't open the link. Check that it points to a web address.");
        }
    }
}
