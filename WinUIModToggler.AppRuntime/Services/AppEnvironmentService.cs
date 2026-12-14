namespace WinUIModToggler.AppRuntime.Services;

internal static class AppEnvironmentService
{
    // Not used right now
    public static string CurrentGameName => "Genshin Impact";
    public static string ModTogglerDataPath => WorkspaceLocation.CurrentPath;

    public static string CardThemesFolderPath => Path.Combine(ModTogglerDataPath, "Card Themes");
}
