using WinUIModToggler.AppRuntime.Models;
using WinUIModToggler.AppRuntime.Services;

namespace WinUIModToggler.AppRuntime.Utilities;

internal static class CardStylesLoader
{
    public static IReadOnlyDictionary<string, CardStyle> Load()
    {
        // 1. Seed dictionary with built-in default fallbacks
        var styles = new Dictionary<string, CardStyle>(StringComparer.OrdinalIgnoreCase);

        // 2. Scan external user styles folder
        if (!Directory.Exists(AppEnvironmentService.CardStylesFolderPath))
            return styles;

        foreach (var directory in Directory.GetDirectories(AppEnvironmentService.CardStylesFolderPath))
        {
            try
            {
                var style = CardStyle.Load(directory);
                styles[style.Id] = style; // Overrides or adds custom themes
            }
            catch
            {
                // Silently skip corrupted or locked style directories
            }
        }

        return styles;
    }
}