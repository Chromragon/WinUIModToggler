using Microsoft.Extensions.DependencyInjection;
using Microsoft.UI.Xaml;
using System;
using System.Threading.Tasks;
using WinUIModToggler.AppRuntime.Services;
using WinUIModToggler.UI.Services;
using WinUIModToggler.UIPrimitives.Extensions;
using WinUIModToggler.ViewModels;
using WinUIModToggler.ViewModels.CardStyleEditor;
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

            await InitializeApplicationAsync();

            MainWindow.Activate();
        }

        private async Task InitializeApplicationAsync()
        {
            var runtimeContext = Services.GetRequiredService<AppRuntimeContext>();

            // Offload heavy directory/file scanning to a background thread
            await Task.Run(() => runtimeContext.Initialize());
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
            services.AddSingleton<SectionIconCacheService>();
            services.AddSingleton<PreviewImageCacheService>();
            services.AddSingleton<GameIconCacheService>();
            services.AddSingleton<CardThemeResourcesService>();
            services.AddSingleton<CardThemeEditorService>();
            services.AddSingleton<ModCardAnimationSyncService>();
            services.AddSingleton<ModalService>();

            services.AddTransient<GameProfileDetailsPageViewModel>();
            services.AddTransient<NamespacesPageViewModel>();
            services.AddTransient<NamespaceDetailsPageViewModel>();
            services.AddTransient<SectionDetailsPageViewModel>();
            services.AddTransient<DimensionsPageViewModel>();
            //services.AddTransient<CharactersPageViewModel>();
            //services.AddTransient<CharacterDetailsPageViewModel>();
            //services.AddTransient<CharacterModsPageViewModel>();
            //services.AddTransient<CharacterModDetailsPageViewModel>();
            //services.AddTransient<OtherModsPageViewModel>();
            //services.AddTransient<OtherModDetailsPageViewModel>();
            //services.AddTransient<UnresolvedModsPageViewModel>();
            //services.AddTransient<ModsPageViewModel>();
        }
    }
}
