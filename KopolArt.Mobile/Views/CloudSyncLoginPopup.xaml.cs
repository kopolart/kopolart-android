using KopolArt.Mobile.Helpers;
using KopolArt.Mobile.Services;

namespace KopolArt.Mobile.Views;

public partial class CloudSyncLoginPopup : ContentView
{
    private ICloudSyncService? _cloudSyncService;
    private CancellationTokenSource? _timerCts;
    private string _currentContact = string.Empty;
    private int _resendSeconds;
    private bool _isBusy;

    public event EventHandler<CloudVerifyResult>? LoginSucceeded;
    public event EventHandler? Closed;

    public CloudSyncLoginPopup()
    {
        InitializeComponent();
        SizeChanged += OnPopupSizeChanged;
    }

    private void OnPopupSizeChanged(object? sender, EventArgs e)
    {
        if (Height > 0)
        {
            LoginCard.MaximumHeightRequest = Width > Height
                ? Math.Max(260, Height - 28)
                : Math.Min(480, Height - 48);
        }
    }

    public void Show(ICloudSyncService cloudSyncService)
    {
        _cloudSyncService = cloudSyncService;
        ResetToStepOne();

        IsVisible = true;
        Opacity = 0;
        new Animation(v => Opacity = v, 0, 1, Easing.CubicOut).Commit(this, "CloudLoginFadeIn", length: 280);
    }

    public void Hide()
    {
        StopTimer();
        var hideAnim = new Animation(v => Opacity = v, 1, 0, Easing.CubicIn);
        hideAnim.Commit(this, "CloudLoginFadeOut", length: 200, finished: (_, _) =>
        {
            IsVisible = false;
            Closed?.Invoke(this, EventArgs.Empty);
        });
    }

    private void ResetToStepOne()
    {
        StopTimer();
        StepOnePanel.IsVisible = true;
        StepTwoPanel.IsVisible = false;
        OtpEntry.Text = string.Empty;
        HideStatus();
        SetBusy(false);
        SubtitleLabel.Text = "برای فعال‌سازی همگام‌سازی خودکار ابری، شماره موبایل یا ایمیل حساب کپل‌آرت خود را وارد کنید.";
    }

    private async void OnSendOtpClicked(object? sender, EventArgs e)
    {
        if (_isBusy || _cloudSyncService == null)
            return;

        var contact = (ContactEntry.Text ?? string.Empty).Trim();
        if (string.IsNullOrWhiteSpace(contact))
        {
            ShowStatus("لطفاً شماره موبایل یا ایمیل خود را وارد کنید.", isError: true);
            return;
        }

        _currentContact = contact;
        await RequestOtpInternalAsync();
    }

    private async void OnResendOtpClicked(object? sender, EventArgs e)
    {
        if (_isBusy || _resendSeconds > 0 || _cloudSyncService == null)
            return;

        await RequestOtpInternalAsync();
    }

    private async Task RequestOtpInternalAsync()
    {
        if (_cloudSyncService == null)
            return;

        SetBusy(true);
        HideStatus();
        try
        {
            var res = await _cloudSyncService.RequestOtpAsync(_currentContact);
            if (!res.Succeeded)
            {
                if (res.Status == "cooldown" && res.RemainingSeconds > 0)
                {
                    StepOnePanel.IsVisible = false;
                    StepTwoPanel.IsVisible = true;
                    StartResendTimer(res.RemainingSeconds);
                }

                ShowStatus(res.Message ?? "ارسال کد تایید ناموفق بود.", isError: true);
                return;
            }

            StepOnePanel.IsVisible = false;
            StepTwoPanel.IsVisible = true;
            SubtitleLabel.Text = "کد تایید ۴ رقمی ارسال‌شده به حساب خود را وارد کنید.";
            SentToLabel.Text = string.IsNullOrWhiteSpace(res.MaskedContact)
                ? "کد تایید ارسال شد."
                : $"کد تایید به {res.MaskedContact} ارسال شد.";
            ShowStatus("کد تایید با موفقیت ارسال شد.", isError: false);
            StartResendTimer(res.RemainingSeconds > 0 ? res.RemainingSeconds : 75);
        }
        finally
        {
            SetBusy(false);
        }
    }

    private async void OnVerifyOtpClicked(object? sender, EventArgs e)
    {
        if (_isBusy || _cloudSyncService == null)
            return;

        var code = (OtpEntry.Text ?? string.Empty).Trim();
        if (code.Length < 4)
        {
            ShowStatus("لطفاً کد تایید ۴ رقمی را کامل وارد کنید.", isError: true);
            return;
        }

        SetBusy(true);
        HideStatus();
        try
        {
            var result = await _cloudSyncService.VerifyOtpAsync(_currentContact, code);
            if (!result.Succeeded)
            {
                ShowStatus(result.ErrorMessage ?? "کد تایید نامعتبر است.", isError: true);
                return;
            }

            StopTimer();
            IsVisible = false;
            LoginSucceeded?.Invoke(this, result);
        }
        finally
        {
            SetBusy(false);
        }
    }

    private void OnChangeContactClicked(object? sender, EventArgs e) => ResetToStepOne();

    private async void OnRegisterClicked(object? sender, EventArgs e)
    {
        try
        {
            await Launcher.OpenAsync(new Uri(Constants.Urls.UserRegister));
        }
        catch
        {
            // ignore
        }
    }

    private void OnCloseTapped(object? sender, TappedEventArgs e) => Hide();
    private void OnBackdropTapped(object? sender, TappedEventArgs e) => Hide();

    private void SetBusy(bool busy)
    {
        _isBusy = busy;
        BusyIndicator.IsVisible = busy;
        BusyIndicator.IsRunning = busy;
        SendOtpButton.IsEnabled = !busy;
        VerifyOtpButton.IsEnabled = !busy;
        ResendButton.IsEnabled = !busy && _resendSeconds <= 0;
    }

    private void ShowStatus(string message, bool isError)
    {
        StatusLabel.Text = message;
        StatusLabel.TextColor = isError
            ? Color.FromArgb("#C0392B")
            : Color.FromArgb("#1E7E43");
        StatusLabel.IsVisible = true;
    }

    private void HideStatus()
    {
        StatusLabel.IsVisible = false;
        StatusLabel.Text = string.Empty;
    }

    private void StartResendTimer(int seconds)
    {
        StopTimer();
        _resendSeconds = seconds;
        var cts = new CancellationTokenSource();
        _timerCts = cts;

        _ = Task.Run(async () =>
        {
            try
            {
                while (_resendSeconds > 0 && !cts.IsCancellationRequested)
                {
                    int display = _resendSeconds;
                    MainThread.BeginInvokeOnMainThread(() =>
                    {
                        ResendButton.IsEnabled = false;
                        ResendButton.Text = $"ارسال مجدد ({display})".ToPersianDigits();
                    });
                    await Task.Delay(1000, cts.Token).ConfigureAwait(false);
                    _resendSeconds--;
                }

                if (!cts.IsCancellationRequested)
                {
                    MainThread.BeginInvokeOnMainThread(() =>
                    {
                        ResendButton.Text = "ارسال مجدد کد";
                        ResendButton.IsEnabled = !_isBusy;
                    });
                }
            }
            catch (OperationCanceledException)
            {
                // cancelled
            }
        });
    }

    private void StopTimer()
    {
        _timerCts?.Cancel();
        _timerCts?.Dispose();
        _timerCts = null;
        _resendSeconds = 0;
    }
}
