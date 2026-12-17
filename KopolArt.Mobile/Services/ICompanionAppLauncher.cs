using KopolArt.Mobile.Models;

namespace KopolArt.Mobile.Services;

public interface ICompanionAppLauncher
{
    bool IsInstalled(string packageName);
    bool TryLaunch(string packageName);
    bool TryOpenStorePage(StoreProfile profile, string targetPackageName);
}
