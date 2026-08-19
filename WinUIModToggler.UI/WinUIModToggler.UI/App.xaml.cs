using Microsoft.Extensions.DependencyInjection;
using Microsoft.UI.Xaml;
using System;
using WinUIModToggler.AppRuntime.Services;
using WinUIModToggler.UI.Services;
using WinUIModToggler.UIPrimitives.Extensions;
using WinUIModToggler.ViewModels;
using WinUIModToggler.ViewModels.Characters;
using WinUIModToggler.ViewModels.Dimensions;
using WinUIModToggler.ViewModels.ModManagement;
using WinUIModToggler.ViewModels.Mods;

// To learn more about WinUI, the WinUI project structure,
// and more about our project templates, see: http://aka.ms/winui-project-info.

namespace WinUIModToggler.UI
{
    /// <summary>
    /// Provides application-specific behavior to supplement the default Application class.
    /// </summary>
    public partial class App : Application
    {
        private Window? _window;
        public static Window MainWindow { get; private set; }
        public static IServiceProvider Services { get; private set; }

        /// <summary>
        /// Initializes the singleton application object.  This is the first line of authored code
        /// executed, and as such is the logical equivalent of main() or WinMain().
        /// </summary>
        public App()
        {
            InitializeComponent();

            ServiceCollection services = new();

            ConfigureServices(services);

            Services = services.BuildServiceProvider();
        }

        /// <summary>
        /// Invoked when the application is launched.
        /// </summary>
        /// <param name="args">Details about the launch request and process.</param>
        protected override void OnLaunched(Microsoft.UI.Xaml.LaunchActivatedEventArgs args)
        {
            _window = new MainWindow();
            _window.Activate();
        }

        private void ConfigureServices(IServiceCollection services)
        {
            services.AddSingleton<IUiScheduler, WinUIScheduler>();
            services.AddSingleton<AppRuntimeContext>();
            services.AddSingleton<MainPageViewModel>();
            services.AddSingleton<BrowsePageViewModel>();
            services.AddSingleton<AppNavigationService>();
            services.AddSingleton<GameProfilesPageViewModel>();
            //services.AddSingleton<CharacterIconService>();
            services.AddSingleton<PreviewImageService>();
            services.AddSingleton<GameIconService>();

            services.AddTransient<GameProfileDetailsPageViewModel>();
            services.AddTransient<DimensionsPageViewModel>();
            services.AddTransient<CharactersPageViewModel>();
            services.AddTransient<CharacterDetailsPageViewModel>();
            services.AddTransient<CharacterModsPageViewModel>();
            services.AddTransient<CharacterModDetailsPageViewModel>();
            //services.AddTransient<OtherModsPageViewModel>();
            //services.AddTransient<OtherModDetailsPageViewModel>();
            //services.AddTransient<UnresolvedModsPageViewModel>();
            services.AddTransient<ModsPageViewModel>();
        }
    }
}
