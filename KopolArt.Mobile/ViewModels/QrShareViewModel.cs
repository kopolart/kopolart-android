using System.Windows.Input;
using KopolArt.Mobile.Services;

namespace KopolArt.Mobile.ViewModels
{
    [QueryProperty(nameof(TargetUrl), "url")]
    [QueryProperty(nameof(PageTitle), "title")]
    public class QrShareViewModel : BaseViewModel
    {
        private readonly IQrCodeService _qrCodeService;
        private readonly ICustomAlertService _customAlertService;

        private string _targetUrl = string.Empty;
        private string _displayUrl = string.Empty;
        private string _pageTitle = "صفحه کپل‌آرت";
        private ImageSource? _qrImageSource;
        private byte[]? _qrPngBytes;
        private bool _hasValidQr;
        private string _statusMessage = string.Empty;

        public string TargetUrl
        {
            get => _targetUrl;
            set
            {
                if (SetProperty(ref _targetUrl, value ?? string.Empty))
                {
                    GenerateQr();
                }
            }
        }

        public string PageTitle
        {
            get => _pageTitle;
            set => SetProperty(ref _pageTitle, string.IsNullOrWhiteSpace(value) ? "صفحه کپل‌آرت" : value.Trim());
        }

        public string DisplayUrl
        {
            get => _displayUrl;
            private set => SetProperty(ref _displayUrl, value);
        }

        public ImageSource? QrImageSource
        {
            get => _qrImageSource;
            private set => SetProperty(ref _qrImageSource, value);
        }

        public bool HasValidQr
        {
            get => _hasValidQr;
            private set => SetProperty(ref _hasValidQr, value);
        }

        public string StatusMessage
        {
            get => _statusMessage;
            private set => SetProperty(ref _statusMessage, value);
        }

        public ICommand BackCommand { get; }
        public ICommand CopyUrlCommand { get; }
        public ICommand ShareUrlCommand { get; }
        public ICommand ShareQrImageCommand { get; }

        public QrShareViewModel(IQrCodeService qrCodeService, ICustomAlertService customAlertService)
        {
            _qrCodeService = qrCodeService;
            _customAlertService = customAlertService;

            BackCommand = new Command(async () =>
            {
                if (Shell.Current != null)
                {
                    await Shell.Current.GoToAsync("..");
                }
            });

            CopyUrlCommand = new Command(async () => await CopyUrlAsync());
            ShareUrlCommand = new Command(async () => await ShareUrlAsync());
            ShareQrImageCommand = new Command(async () => await ShareQrImageAsync());
        }

        private void GenerateQr()
        {
            var raw = _targetUrl;
            if (!_qrCodeService.TryValidateKopolArtUrl(raw, out var normalizedUrl))
            {
                _qrPngBytes = null;
                QrImageSource = null;
                DisplayUrl = string.Empty;
                HasValidQr = false;
                StatusMessage = "برای این صفحه امکان ساخت کد QR وجود ندارد؛ تنها پیوندهای kopolart.ir پشتیبانی می‌شوند.";
                return;
            }

            var bytes = _qrCodeService.GeneratePngBytes(normalizedUrl, 12);
            if (bytes == null || bytes.Length == 0)
            {
                _qrPngBytes = null;
                QrImageSource = null;
                DisplayUrl = normalizedUrl;
                HasValidQr = false;
                StatusMessage = "خطا در تولید کد QR.";
                return;
            }

            _qrPngBytes = bytes;
            DisplayUrl = normalizedUrl;
            QrImageSource = ImageSource.FromStream(() => new MemoryStream(bytes));
            HasValidQr = true;
            StatusMessage = "این کد را با کپل‌آرت ویندوز یا گوشی دیگر اسکن کنید تا صفحه فوراً باز شود.";
        }

        private async Task CopyUrlAsync()
        {
            if (string.IsNullOrWhiteSpace(DisplayUrl))
                return;

            await Clipboard.Default.SetTextAsync(DisplayUrl);
#if ANDROID
            global::Android.Widget.Toast.MakeText(
                global::Android.App.Application.Context,
                "پیوند صفحه کپی شد",
                global::Android.Widget.ToastLength.Short)?.Show();
#endif
        }

        private async Task ShareUrlAsync()
        {
            if (string.IsNullOrWhiteSpace(DisplayUrl))
                return;

            await Share.Default.RequestAsync(new ShareTextRequest
            {
                Title = PageTitle,
                Text = PageTitle,
                Uri = DisplayUrl
            });
        }

        private async Task ShareQrImageAsync()
        {
            if (_qrPngBytes == null || _qrPngBytes.Length == 0)
                return;

            try
            {
                var path = Path.Combine(FileSystem.CacheDirectory, "kopolart-qr.png");
                await File.WriteAllBytesAsync(path, _qrPngBytes);
                await Share.Default.RequestAsync(new ShareFileRequest
                {
                    Title = PageTitle,
                    File = new ShareFile(path)
                });
            }
            catch (Exception ex)
            {
                await _customAlertService.ShowAlertAsync("خطا در اشتراک‌گذاری", ex.Message, "تأیید", Models.AlertType.Warning);
            }
        }
    }
}
