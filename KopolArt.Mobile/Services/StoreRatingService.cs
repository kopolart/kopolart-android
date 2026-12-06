using KopolArt.Mobile.Models;

namespace KopolArt.Mobile.Services;

public sealed class StoreRatingService : IStoreRatingService
{
    private readonly IAppInstaller _installer;
    private readonly ISettingsService _settingsService;
    private readonly ICustomAlertService _customAlertService;

    private bool _launchRecordedThisSession;
    private bool _isShowingDialog;

    public StoreRatingService(
        IAppInstaller installer,
        ISettingsService settingsService,
        ICustomAlertService customAlertService)
    {
        _installer = installer;
        _settingsService = settingsService;
        _customAlertService = customAlertService;
    }

    public bool SupportsStoreRating => _installer.SupportsStoreRating && StoreProfile.Current != null;
    public string StoreDisplayName => _installer.StoreDisplayName;
    public string RateButtonText => _installer.RateButtonText;
    public string RateCardSubtitle => StoreProfile.Current?.RateCardSubtitle ?? string.Empty;

    public async Task ShowRatingDialogAndOpenStoreAsync()
    {
        var profile = StoreProfile.Current;
        if (!SupportsStoreRating || profile == null || _isShowingDialog)
            return;

        _isShowingDialog = true;
        try
        {
            bool confirmed = await _customAlertService.ShowConfirmAsync(
                profile.RateDialogTitle,
                profile.RateDialogMessage,
                profile.RateButtonText,
                "فعلاً نه",
                AlertType.Info);

            await MarkHandledAsync();

            if (!confirmed)
                return;

            bool opened = _installer.OpenRateAndReviewPage();
            if (!opened)
            {
                await _customAlertService.ShowAlertAsync(
                    _installer.StoreUnavailableTitle,
                    _installer.StoreUnavailableMessage,
                    "باشه",
                    AlertType.Warning);
            }
        }
        finally
        {
            _isShowingDialog = false;
        }
    }

    public async Task TryPromptIfEligibleAsync()
    {
        if (!SupportsStoreRating)
            return;

        var settings = _settingsService.Settings;
        if (!settings.HasCompletedOnboarding)
            return;

        if (!_launchRecordedThisSession)
        {
            _launchRecordedThisSession = true;
            settings.AppLaunchCount++;
            await _settingsService.SaveSettingsAsync(settings);
        }

        if (settings.HasHandledStoreRatingPrompt)
            return;

        if (settings.AppLaunchCount < 3)
            return;

        long totalUsageSeconds = Preferences.Get("AppTotalUsageSeconds", 0L);
        if (totalUsageSeconds < 15 * 60)
            return;

        await ShowRatingDialogAndOpenStoreAsync();
    }

    private async Task MarkHandledAsync()
    {
        if (!_settingsService.Settings.HasHandledStoreRatingPrompt)
        {
            _settingsService.Settings.HasHandledStoreRatingPrompt = true;
            await _settingsService.SaveSettingsAsync(_settingsService.Settings);
        }
    }
}
