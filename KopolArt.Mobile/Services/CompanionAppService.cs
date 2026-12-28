using KopolArt.Mobile.Helpers;
using KopolArt.Mobile.Models;

namespace KopolArt.Mobile.Services;

public sealed class CompanionAppService(
    ICompanionAppLauncher launcher,
    ISettingsService settingsService,
    ICustomAlertService customAlertService)
    : ICompanionAppService
{
    private const string OptionDirect = "دانلود مستقیم اپلیکیشن";
    private const string OptionBazaar = "دریافت از کافه‌بازار";
    private const string OptionMyket = "دریافت از مایکت";

    private bool _startupSessionHandled;

    public bool IsCompanionInstalled => launcher.IsInstalled(Constants.CompanionAppPromo.PackageName);
    public bool IsWallArtInstalled => launcher.IsInstalled(Constants.CompanionAppPromo.WallArtPackageName);

    public string ActionButtonText => ResolveButtonText(IsCompanionInstalled, "باز کردن رنگ‌آرت");
    public string WallArtActionButtonText => ResolveButtonText(IsWallArtInstalled, "باز کردن وال‌آرت");

    public string CardSubtitle => IsCompanionInstalled
        ? "برنامه رنگ‌آرت روی دستگاه شما نصب است — لمس برای اجرا"
        : "جعبه‌ابزار جامع رنگ؛ از قطره‌چکان هوشمند عکس و ساخت هارمونی رنگ تا طراحی کارت رنگ و والپیپرهای اختصاصی";

    public string WallArtSubtitle => IsWallArtInstalled
        ? "برنامه وال‌آرت روی دستگاه شما نصب است — لمس برای اجرا"
        : "دانلود والپیپرهای موبایل کپل‌آرت، والپیپر چرخشی خودکار و ساخت والپیپر رنگی و پالتی";

    private static string ResolveButtonText(bool installed, string openLabel)
    {
        if (installed)
            return openLabel;

#if BAZAAR_BUILD
        return "نصب از بازار";
#elif MYKET_BUILD
        return "نصب از مایکت";
#else
        return "دریافت و نصب";
#endif
    }

    public bool IsStartupPromoEnabled => settingsService.Settings.ShowCompanionAppPromo;

    public Task OpenOrPromptInstallAsync()
        => OpenOrPromptAsync(
            Constants.CompanionAppPromo.PackageName,
            "اپلیکیشن رنگ‌آرت",
            "رنگ‌آرت",
            Constants.Urls.RangArtDirectDownload);

    public Task OpenWallArtOrPromptInstallAsync()
        => OpenOrPromptAsync(
            Constants.CompanionAppPromo.WallArtPackageName,
            "اپلیکیشن وال‌آرت",
            "وال‌آرت",
            Constants.Urls.WallArtDirectDownload);

    private async Task OpenOrPromptAsync(string packageName, string appTitle, string shortName, string directUrl)
    {
        if (launcher.IsInstalled(packageName) && launcher.TryLaunch(packageName))
            return;

#if BAZAAR_BUILD
        OpenStoreOrShowFallback(StoreProfile.Bazaar, packageName, shortName);
        await Task.CompletedTask;
#elif MYKET_BUILD
        OpenStoreOrShowFallback(StoreProfile.Myket, packageName, shortName);
        await Task.CompletedTask;
#else
        var selected = await customAlertService.ShowOptionsAsync(
            $"دریافت {appTitle}",
            $"مسیر دلخواه خود را برای دانلود و نصب {shortName} انتخاب کنید:",
            [OptionDirect, OptionBazaar, OptionMyket],
            "انصراف",
            AlertType.Info);

        if (selected == OptionDirect)
        {
            await NavigationHelper.OpenExternalAsync(directUrl);
        }
        else if (selected == OptionBazaar)
        {
            OpenStoreOrShowFallback(StoreProfile.Bazaar, packageName, shortName);
        }
        else if (selected == OptionMyket)
        {
            OpenStoreOrShowFallback(StoreProfile.Myket, packageName, shortName);
        }
#endif
    }

    public void MarkStartupSessionHandled()
    {
        _startupSessionHandled = true;
    }

    public async Task<bool> ShouldShowStartupPromoAsync()
    {
        if (_startupSessionHandled || IsCompanionInstalled)
            return false;

        _startupSessionHandled = true;

        var settings = settingsService.Settings;
        if (!settings.HasCompletedOnboarding || !settings.ShowCompanionAppPromo)
            return false;

        var now = DateTime.UtcNow;
        if (!settings.CompanionAppPromoFirstSeenUtc.HasValue)
        {
            settings.CompanionAppPromoFirstSeenUtc = now;
            await settingsService.SaveSettingsAsync(settings);
            return false;
        }

        if ((now - settings.CompanionAppPromoFirstSeenUtc.Value).TotalDays < Constants.CompanionAppPromo.InitialDelayDays)
            return false;

        if (settings.CompanionAppPromoLastShownUtc.HasValue &&
            (now - settings.CompanionAppPromoLastShownUtc.Value).TotalDays < Constants.CompanionAppPromo.IntervalDays)
            return false;

        return true;
    }

    public async Task MarkPromoShownAsync()
    {
        var settings = settingsService.Settings;
        settings.CompanionAppPromoLastShownUtc = DateTime.UtcNow;
        await settingsService.SaveSettingsAsync(settings);
    }

    public async Task SetStartupPromoEnabledAsync(bool enabled)
    {
        var settings = settingsService.Settings;
        if (settings.ShowCompanionAppPromo == enabled)
            return;

        settings.ShowCompanionAppPromo = enabled;
        if (!enabled)
        {
            settings.CompanionAppPromoLastShownUtc = DateTime.UtcNow;
        }
        await settingsService.SaveSettingsAsync(settings);
    }

    private void OpenStoreOrShowFallback(StoreProfile profile, string packageName, string shortName)
    {
        bool opened = launcher.TryOpenStorePage(profile, packageName);
        if (!opened)
        {
            _ = customAlertService.ShowAlertAsync(
                profile.StoreUnavailableTitle,
                $"لطفاً برنامه {shortName} را از {profile.StoreDisplayName} جستجو و نصب کنید.",
                "باشه",
                AlertType.Warning);
        }
    }
}
