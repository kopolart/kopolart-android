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

    public string ActionButtonText
    {
        get
        {
            if (IsCompanionInstalled)
                return "باز کردن رنگارت";

#if BAZAAR_BUILD
            return "نصب از بازار";
#elif MYKET_BUILD
            return "نصب از مایکت";
#else
            return "دریافت و نصب";
#endif
        }
    }

    public string CardSubtitle => IsCompanionInstalled
        ? "برنامه رنگارت روی دستگاه شما نصب است — لمس برای اجرا"
        : "جعبه‌ابزار جامع رنگ؛ از قطره‌چکان هوشمند عکس و ساخت هارمونی رنگ تا طراحی کارت رنگ و والپیپرهای اختصاصی";

    public bool IsStartupPromoEnabled => settingsService.Settings.ShowCompanionAppPromo;

    public async Task OpenOrPromptInstallAsync()
    {
        if (IsCompanionInstalled && launcher.TryLaunch(Constants.CompanionAppPromo.PackageName))
            return;

#if BAZAAR_BUILD
        OpenStoreOrShowFallback(StoreProfile.Bazaar);
        await Task.CompletedTask;
#elif MYKET_BUILD
        OpenStoreOrShowFallback(StoreProfile.Myket);
        await Task.CompletedTask;
#else
        var selected = await customAlertService.ShowOptionsAsync(
            "دریافت اپلیکیشن رنگارت",
            "مسیر دلخواه خود را برای دانلود و نصب رنگارت انتخاب کنید:",
            [OptionDirect, OptionBazaar, OptionMyket],
            "انصراف",
            AlertType.Info);

        if (selected == OptionDirect)
        {
            await NavigationHelper.OpenExternalAsync(Constants.Urls.RangArtDirectDownload);
        }
        else if (selected == OptionBazaar)
        {
            OpenStoreOrShowFallback(StoreProfile.Bazaar);
        }
        else if (selected == OptionMyket)
        {
            OpenStoreOrShowFallback(StoreProfile.Myket);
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

    private void OpenStoreOrShowFallback(StoreProfile profile)
    {
        bool opened = launcher.TryOpenStorePage(profile, Constants.CompanionAppPromo.PackageName);
        if (!opened)
        {
            _ = customAlertService.ShowAlertAsync(
                profile.StoreUnavailableTitle,
                $"لطفاً برنامه رنگارت را از {profile.StoreDisplayName} جستجو و نصب کنید.",
                "باشه",
                AlertType.Warning);
        }
    }
}
