using KopolArt.Mobile.Helpers;
using KopolArt.Mobile.Services;
using KopolArt.Mobile.ViewModels;

namespace KopolArt.Mobile.Views
{
    public partial class DownloadHistoryPage : ContentPage, ICloudLoginHost
    {
        private readonly DownloadHistoryViewModel _viewModel;
        private readonly ICloudSyncService _cloudSyncService;
        private readonly ICustomAlertService _customAlertService;

        public DownloadHistoryPage(
            DownloadHistoryViewModel viewModel,
            ICloudSyncService cloudSyncService,
            ICustomAlertService customAlertService)
        {
            InitializeComponent();
            _viewModel = viewModel;
            _cloudSyncService = cloudSyncService;
            _customAlertService = customAlertService;
            BindingContext = _viewModel;

            LandscapeSafeAreaHelper.Attach(this);
            CloudLoginOverlay.LoginSucceeded += OnCloudLoginSucceeded;
        }

        public void ShowNativeCloudLogin(bool startOnRegister = false)
        {
            MainThread.BeginInvokeOnMainThread(() => CloudLoginOverlay.Show(_cloudSyncService, startOnRegister));
        }

        protected override void OnAppearing()
        {
            base.OnAppearing();
            BottomNavBar?.Refresh();
            _ = _viewModel.LoadDownloadsAsync();
        }

        protected override bool OnBackButtonPressed()
        {
            if (CloudLoginOverlay != null && CloudLoginOverlay.IsVisible)
            {
                CloudLoginOverlay.Hide();
                return true;
            }
            return base.OnBackButtonPressed();
        }

        private async void OnCloudLoginSucceeded(object? sender, CloudVerifyResult result)
        {
            BottomNavBar?.Refresh();
            if (result.HasRemoteBackup)
            {
                string dateText = result.RemoteUpdatedAtUtc.HasValue
                    ? PersianFormatHelper.FormatPersianDate(result.RemoteUpdatedAtUtc.Value).ToPersianDigits()
                    : "نامشخص";

                string? choice = await _customAlertService.ShowChoiceAsync(
                    "بکاپ ابری پیدا شد",
                    $"یک بکاپ ابری برای حساب شما (آخرین ذخیره: {dateText}) در کپل‌آرت وجود دارد.\n\nچگونه می‌خواهید ادامه دهید؟",
                    "ادغام هوشمند با اطلاعات فعلی",
                    "بازیابی کامل از ابر");

                if (string.Equals(choice, "primary", StringComparison.Ordinal))
                {
                    await _cloudSyncService.RestoreFromCloudAsync(overwrite: false);
                    return;
                }

                if (string.Equals(choice, "secondary", StringComparison.Ordinal))
                {
                    await _cloudSyncService.RestoreFromCloudAsync(overwrite: true);
                    return;
                }
            }

            await _cloudSyncService.SyncNowAsync(silent: true);
        }
    }
}
