using KopolArt.Mobile.Models;
using KopolArt.Mobile.Services;

namespace KopolArt.Mobile.Platforms.Android.Services;

internal sealed class AndroidCompanionAppLauncher : ICompanionAppLauncher
{
    public bool IsInstalled(string packageName)
        => AndroidStorePageLauncher.IsPackageInstalled(packageName);

    public bool TryLaunch(string packageName)
        => AndroidStorePageLauncher.TryLaunchPackage(packageName);

    public bool TryOpenStorePage(StoreProfile profile, string targetPackageName)
        => AndroidStorePageLauncher.TryOpenAppPageForPackage(profile, targetPackageName);
}
