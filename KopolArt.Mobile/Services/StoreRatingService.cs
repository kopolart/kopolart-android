using KopolArt.Mobile.Models;

namespace KopolArt.Mobile.Services;

public sealed class StoreRatingService(
    IAppInstaller installer,
    ISettingsService settingsService,
    ICustomAlertService customAlertService)
    : IStoreRatingService
{
    private bool _launchRecordedThisSession;
    private bool _isShowingDialog;

    public bool SupportsStoreRating => installer.SupportsStoreRating && StoreProfile.Current != null;
    public string StoreDisplayName => installer.StoreDisplayName;
    public string RateButtonText => installer.RateButtonText;
    public string RateCardSubtitle => StoreProfile.Current?.RateCardSubtitle ?? string.Empty;

    public async Task ShowRatingDialogAndOpenStoreAsync()
    {
        var profile = StoreProfile.Current;
        if (!SupportsStoreRating || profile == null || _isShowingDialog)
            return;

        _isShowingDialog = true;
        try
        {
            bool confirmed = await customAlertService.ShowConfirmAsync(
                profile.RateDialogTitle,
                profile.RateDialogMessage,
                profile.RateButtonText,
                "فعلاً نه",
                AlertType.Info);

            await MarkHandledAsync();

            if (!confirmed)
                return;

            bool opened = installer.OpenRateAndReviewPage();
            if (!opened)
            {
                await customAlertService.ShowAlertAsync(
                    installer.StoreUnavailableTitle,
                    installer.StoreUnavailableMessage,
                    "باشه",
                    AlertType.Warning);
            }
        }
        finally
        {
            _isShowingDialog = false;
        }
    }

    public async Task<bool> TryPromptIfEligibleAsync()
    {
        if (!SupportsStoreRating)
            return false;

        var settings = settingsService.Settings;
        if (!settings.HasCompletedOnboarding)
            return false;

        if (!_launchRecordedThisSession)
        {
            _launchRecordedThisSession = true;
            settings.AppLaunchCount++;
            await settingsService.SaveSettingsAsync(settings);
        }

        if (settings.HasHandledStoreRatingPrompt)
            return false;

        if (settings.AppLaunchCount < 3)
            return false;

        long totalUsageSeconds = Preferences.Get("AppTotalUsageSeconds", 0L);
        if (totalUsageSeconds < 15 * 60)
            return false;

        await ShowRatingDialogAndOpenStoreAsync();
        return true;
    }

    private async Task MarkHandledAsync()
    {
        if (!settingsService.Settings.HasHandledStoreRatingPrompt)
        {
            settingsService.Settings.HasHandledStoreRatingPrompt = true;
            await settingsService.SaveSettingsAsync(settingsService.Settings);
        }
    }
}
