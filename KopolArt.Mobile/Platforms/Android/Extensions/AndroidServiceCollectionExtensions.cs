using KopolArt.Mobile.Models;
using KopolArt.Mobile.Platforms.Android.Services;
using KopolArt.Mobile.Services;

namespace KopolArt.Mobile.Platforms.Android.Extensions
{
    public static class AndroidServiceCollectionExtensions
    {
        public static IServiceCollection AddPlatformServices(this IServiceCollection services)
        {
#if BAZAAR_BUILD
            services.AddSingleton<IAppInstaller>(_ => new AndroidStoreAppInstaller(StoreProfile.Bazaar));
#elif MYKET_BUILD
            services.AddSingleton<IAppInstaller>(_ => new AndroidStoreAppInstaller(StoreProfile.Myket));
#else
            services.AddSingleton<IAppInstaller, AndroidAppInstaller>();
#endif
            services.AddSingleton<IUpdateDownloader, AndroidUpdateDownloader>();
            services.AddSingleton<INotificationPermissionService, AndroidNotificationPermissionService>();
            services.AddSingleton<INewContentNotifier>(_ => new NewContentNotifier(global::Android.App.Application.Context));
            services.AddSingleton<IDownloadFolderPickerService, AndroidDownloadFolderPickerService>();
            services.AddSingleton<IDownloadService, AndroidDownloadService>();
            services.AddSingleton<IHomeScreenService, AndroidHomeScreenService>();
            services.AddSingleton<IWallpaperService, AndroidWallpaperService>();
            services.AddSingleton<ICompanionAppLauncher, AndroidCompanionAppLauncher>();

            return services;
        }
    }
}
