using Microsoft.Extensions.DependencyInjection;
using Microsoft.UI.Xaml;
using Microsoft.Windows.AppLifecycle;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using WinUIModToggler.AppRuntime.Services;
using WinUIModToggler.UI.Services;
using WinUIModToggler.UIPrimitives.Extensions;
using WinUIModToggler.ViewModels;
using WinUIModToggler.ViewModels.CardThemeEditor;
using WinUIModToggler.ViewModels.CardThemes;
using WinUIModToggler.ViewModels.GameProfiles;
using WinUIModToggler.ViewModels.Mods;

namespace WinUIModToggler.UI
{
    public partial class App : Application
    {

        public static MainWindow MainWindow { get; private set; }
        public static IServiceProvider Services { get; private set; }

        public App()
        {
            InitializeComponent();
            
            ServiceCollection services = new();
            ConfigureServices(services);
            Services = services.BuildServiceProvider();
        }

        protected override async void OnLaunched(LaunchActivatedEventArgs args)
        {
            MainWindow = new MainWindow();
            var recovery = new StartupRecovery(MainWindow, Services.GetRequiredService<ModalService>());
            var workspace = await recovery.PrepareWorkspaceAsync();
            if (workspace is null)
            {
                MainWindow.Close();
                return;
            }

            string? interruptedTheme = await Task.Run(() => CardThemeRecovery.GetInterruptedTheme(workspace.Path));
            bool safeMode = interruptedTheme is not null ||
                Environment.GetCommandLineArgs().Contains("--safe-mode", StringComparer.OrdinalIgnoreCase) ||
                (args.Arguments ?? string.Empty).Split(' ', StringSplitOptions.RemoveEmptyEntries)
                    .Contains("--safe-mode", StringComparer.OrdinalIgnoreCase);
            await InitializeApplicationAsync(workspace, safeMode, interruptedTheme, recovery.HadProfileRecovery);
        }

        internal static void ReloadForWorkspace()
        {
            var failure = AppInstance.Restart(string.Empty);
            throw new InvalidOperationException($"Couldn't reload the app automatically ({failure}). Close it and open it again to use the new workspace.");
        }

        private async Task InitializeApplicationAsync(StartupWorkspace workspace, bool safeMode, string? interruptedTheme,
            bool hadProfileRecovery)
        {
            var runtimeContext = Services.GetRequiredService<AppRuntimeContext>();

            var launchProblems = await Task.Run(() => runtimeContext.Initialize(workspace, safeMode));
            MainWindow.ApplyLaunchWindowSize(runtimeContext.LaunchWindowSize, atLaunch: true);
            MainWindow.ApplyAppMode(runtimeContext.AppMode);
            MainWindow.ApplyAppBackdrop(runtimeContext.AppBackdrop);
            MainWindow.ApplyColorPreset();
            bool openGameProfiles = runtimeContext.CurrentGameProfile is null &&
                (hadProfileRecovery || launchProblems.Count > 0);
            MainWindow.OpenMainContent(openGameProfiles ? AppRoute.GameProfiles : null);
            MainWindow.Activate();

            var notices = new List<string>();
            if (safeMode)
            {
                notices.Add(string.IsNullOrWhiteSpace(interruptedTheme)
                    ? "The app started with built-in card themes."
                    : $"The last attempt to render {interruptedTheme} was interrupted. The app started with built-in card themes.");
            }
            if (workspace.ThemeProblems.Count > 0)
                notices.Add($"Couldn't load card themes: {string.Join(", ", workspace.ThemeProblems.Select(problem => problem.Name))}.");
            if (launchProblems.Count > 0)
                notices.Add($"Couldn't activate {string.Join(", ", launchProblems.Select(problem => problem.Name))}. These profiles were skipped.");

            if (notices.Count > 0)
                MainWindow.ShowStartupNotice(safeMode ? "Card theme recovery" : "Workspace opened with warnings",
                    string.Join("\n", notices), retryThemes: safeMode);
        }

        private void ConfigureServices(IServiceCollection services)
        {
            services.AddSingleton<IUiScheduler, WinUIScheduler>();
            services.AddSingleton<AppRuntimeContext>();
            services.AddSingleton<MainPageViewModel>();
            services.AddSingleton<BrowsePageViewModel>();
            services.AddSingleton<SelectionPageViewModel>();
            services.AddSingleton<PresetsPageViewModel>();
            services.AddSingleton<AppNavigationService>();
            services.AddSingleton<GameProfilesPageViewModel>();
            services.AddSingleton<CardThemesPageViewModel>();
            services.AddSingleton<ImageResizeService>();
            services.AddSingleton<SectionIconCacheService>();
            services.AddSingleton<ImageDiskCacheService>();
            services.AddSingleton<PreviewImageCacheService>();
            services.AddSingleton<GameIconCacheService>();
            services.AddSingleton<CardThemeResourcesService>();
            services.AddSingleton<CardThemeEditorService>();
            services.AddSingleton<ModCardAnimationSyncService>();
            services.AddSingleton<ModalService>();

            services.AddTransient<GameProfileDetailsPageViewModel>();
            services.AddTransient<NamespaceDetailsPageViewModel>();
            services.AddTransient<SectionDetailsPageViewModel>();
            services.AddTransient<DimensionsPageViewModel>();
            //services.AddTransient<CharactersPageViewModel>();
            //services.AddTransient<CharacterDetailsPageViewModel>();
            services.AddTransient<ModsPageViewModel>();
            services.AddTransient<ModDetailsPageViewModel>();
        }
    }
}
