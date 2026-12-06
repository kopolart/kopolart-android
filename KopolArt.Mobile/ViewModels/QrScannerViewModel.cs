using System.Windows.Input;
using KopolArt.Mobile.Models;
using KopolArt.Mobile.Services;
using KopolArt.Mobile.Views;

namespace KopolArt.Mobile.ViewModels
{
    public class QrScannerViewModel : BaseViewModel
    {
        private readonly IQrCodeService _qrCodeService;
        private readonly ICustomAlertService _customAlertService;
        private readonly IBottomNavigationService _bottomNavigationService;

        private bool _isCameraPermissionGranted;
        private bool _isCameraScanning;
        private bool _isBusyDecoding;
        private bool _isHandlingResult;
        private string _statusText = "دوربین را روی کد QR قرار دهید";

        public bool IsCameraPermissionGranted
        {
            get => _isCameraPermissionGranted;
            private set
            {
                if (SetProperty(ref _isCameraPermissionGranted, value))
                {
                    OnPropertyChanged(nameof(NeedsPermission));
                }
            }
        }

        public bool NeedsPermission => !IsCameraPermissionGranted;

        public bool IsCameraScanning
        {
            get => _isCameraScanning;
            private set => SetProperty(ref _isCameraScanning, value);
        }

        public bool IsBusyDecoding
        {
            get => _isBusyDecoding;
            private set => SetProperty(ref _isBusyDecoding, value);
        }

        public string StatusText
        {
            get => _statusText;
            private set => SetProperty(ref _statusText, value);
        }

        public ICommand BackCommand { get; }
        public ICommand RequestPermissionCommand { get; }
        public ICommand PickQrImageCommand { get; }

        public QrScannerViewModel(
            IQrCodeService qrCodeService,
            ICustomAlertService customAlertService,
            IBottomNavigationService bottomNavigationService)
        {
            _qrCodeService = qrCodeService;
            _customAlertService = customAlertService;
            _bottomNavigationService = bottomNavigationService;

            BackCommand = new Command(async () =>
            {
                StopScanning();
                if (Shell.Current != null)
                {
                    await Shell.Current.GoToAsync("..");
                }
            });

            RequestPermissionCommand = new Command(async () => await EnsureCameraAndStartAsync(openSettingsIfDenied: true));
            PickQrImageCommand = new Command(async () => await PickQrImageAsync());
        }

        public async Task EnsureCameraAndStartAsync(bool openSettingsIfDenied = false)
        {
            _isHandlingResult = false;
            try
            {
                var status = await Permissions.CheckStatusAsync<Permissions.Camera>();
                if (status != PermissionStatus.Granted)
                {
                    status = await Permissions.RequestAsync<Permissions.Camera>();
                }

                if (status == PermissionStatus.Granted)
                {
                    IsCameraPermissionGranted = true;
                    IsCameraScanning = true;
                    StatusText = "دوربین را مقابل کد QR صفحه کپل‌آرت بگیرید";
                    return;
                }

                IsCameraPermissionGranted = false;
                IsCameraScanning = false;
                StatusText = "برای اسکن مستقیم به مجوز دوربین نیاز است یا تصویر کد QR را از گالری انتخاب کنید.";

                if (openSettingsIfDenied && status == PermissionStatus.Denied)
                {
                    AppInfo.Current.ShowSettingsUI();
                }
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"[QrScannerViewModel] Permission error: {ex.Message}");
                IsCameraPermissionGranted = false;
                IsCameraScanning = false;
                StatusText = "امکان بررسی مجوز دوربین وجود نداشت. می‌توانید کد QR را از گالری انتخاب کنید.";
            }
        }

        public void StopScanning()
        {
            IsCameraScanning = false;
        }

        public void HandleCameraError(string message)
        {
            MainThread.BeginInvokeOnMainThread(() =>
            {
                StatusText = string.IsNullOrWhiteSpace(message)
                    ? "خطا در راه‌اندازی دوربین. از انتخاب تصویر استفاده کنید."
                    : message;
            });
        }

        public void HandleFrameCaptured(QrFrameEventArgs frame)
        {
            if (!IsCameraScanning || _isHandlingResult || IsBusyDecoding)
                return;

            var decoded = _qrCodeService.DecodeYuv(frame.YPlaneBytes, frame.Width, frame.Height);
            if (string.IsNullOrWhiteSpace(decoded))
                return;

            _isHandlingResult = true;
            MainThread.BeginInvokeOnMainThread(async () =>
            {
                await HandleDecodedPayloadAsync(decoded);
            });
        }

        private async Task PickQrImageAsync()
        {
            if (_isHandlingResult || IsBusyDecoding)
                return;

            StopScanning();
            try
            {
                var files = await MediaPicker.Default.PickPhotosAsync(new MediaPickerOptions
                {
                    Title = "انتخاب تصویر حاوی کد QR",
                    SelectionLimit = 1
                });
                var file = files?.FirstOrDefault();

                if (file == null)
                {
                    ResumeIfPermitted();
                    return;
                }

                IsBusyDecoding = true;
                StatusText = "در حال خواندن کد QR از تصویر...";

                await using var stream = await file.OpenReadAsync();
                var decoded = await _qrCodeService.DecodeImageStreamAsync(stream);
                IsBusyDecoding = false;

                if (string.IsNullOrWhiteSpace(decoded))
                {
                    await _customAlertService.ShowAlertAsync(
                        "کد QR یافت نشد",
                        "در تصویر انتخاب‌شده هیچ کد QR معتبری شناسایی نشد.",
                        "تلاش مجدد",
                        AlertType.Warning);
                    ResumeIfPermitted();
                    return;
                }

                _isHandlingResult = true;
                await HandleDecodedPayloadAsync(decoded);
            }
            catch (Exception ex)
            {
                IsBusyDecoding = false;
                System.Diagnostics.Debug.WriteLine($"[QrScannerViewModel] PickQrImage error: {ex.Message}");
                await _customAlertService.ShowAlertAsync(
                    "خطا",
                    "خواندن تصویر انتخاب‌شده ممکن نشد.",
                    "تأیید",
                    AlertType.Warning);
                ResumeIfPermitted();
            }
        }

        private async Task HandleDecodedPayloadAsync(string rawText)
        {
            StopScanning();

            if (_qrCodeService.TryValidateKopolArtUrl(rawText, out var validUrl))
            {
                try
                {
                    HapticFeedback.Default.Perform(HapticFeedbackType.Click);
                }
                catch { }

                StatusText = "در حال باز کردن صفحه...";
                try
                {
                    if (Shell.Current != null)
                    {
                        var parameters = new Dictionary<string, object>
                        {
                            { "targetUrl", validUrl }
                        };
                        await Shell.Current.GoToAsync($"../{nameof(BrowserPage)}", parameters);
                        return;
                    }
                }
                catch (Exception ex)
                {
                    System.Diagnostics.Debug.WriteLine($"[QrScannerViewModel] Relative nav fallback: {ex.Message}");
                }

                await _bottomNavigationService.NavigateToBrowserAsync(validUrl);
                return;
            }

            await _customAlertService.ShowAlertAsync(
                "کد QR نامعتبر",
                "این کد QR مربوط به سایت کپل‌آرت نیست.\nتنها پیوندهای kopolart.ir پشتیبانی می‌شوند.",
                "تلاش مجدد",
                AlertType.Warning);

            _isHandlingResult = false;
            ResumeIfPermitted();
        }

        private void ResumeIfPermitted()
        {
            _isHandlingResult = false;
            if (IsCameraPermissionGranted)
            {
                IsCameraScanning = true;
                StatusText = "دوربین را مقابل کد QR صفحه کپل‌آرت بگیرید";
            }
        }
    }
}
