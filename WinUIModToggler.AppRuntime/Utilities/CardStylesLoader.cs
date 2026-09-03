using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using WinUIModToggler.AppRuntime.Models;
using WinUIModToggler.AppRuntime.Services;

namespace WinUIModToggler.AppRuntime.Utilities;

internal static class CardStylesLoader
{
    public static IReadOnlyDictionary<string, CardStyle> Load()
    {
        var styles = new Dictionary<string, CardStyle>();

        if (!Directory.Exists(AppEnvironmentService.CardStylesFolderPath))
            return styles;

        foreach (var directory in Directory.GetDirectories(
            AppEnvironmentService.CardStylesFolderPath))
        {
            var style = CardStyle.Load(directory);
            styles[style.Name] = style;
        }

        return styles;
    }
}

