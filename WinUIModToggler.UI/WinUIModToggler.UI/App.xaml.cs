using Microsoft.Extensions.DependencyInjection;
using Microsoft.UI.Xaml;
using Microsoft.Windows.AppLifecycle;
using System;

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

        internal static string? WorkspaceFeedback { get; set; }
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
            WorkspaceFeedback = await Task.Run(WorkspaceLocation.Initialize);
            MainWindow = new MainWindow();
            await InitializeApplicationAsync();
            MainWindow.Activate();

            if (WorkspaceFeedback is not null)
                Services.GetRequiredService<AppNavigationService>().NavigateTo(AppRoute.AppSettings);
        }

        internal static void ReloadForWorkspace()
        {
            var failure = AppInstance.Restart(string.Empty);
            throw new InvalidOperationException($"Couldn't reload the app automatically ({failure}). Close it and open it again to use the new workspace.");
        }

        private async Task InitializeApplicationAsync()
        {
            var runtimeContext = Services.GetRequiredService<AppRuntimeContext>();

            // Offload heavy directory/file scanning to a background thread
            await Task.Run(() => runtimeContext.Initialize());
            MainWindow.ApplyLaunchWindowSize(runtimeContext.LaunchWindowSize, atLaunch: true);
            MainWindow.ApplyAppMode(runtimeContext.AppMode);
            MainWindow.ApplyAppBackdrop(runtimeContext.AppBackdrop);
            MainWindow.ApplyBackgroundColor(runtimeContext.BackgroundColorPreset);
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
