using System.Text.RegularExpressions;
using KopolArt.Mobile.Helpers;
using KopolArt.Mobile.Services;

namespace KopolArt.Mobile.Views;

public partial class CloudSyncLoginPopup : ContentView
{
    private static readonly Regex PersianNameRegex = new(@"^[\u0621-\u0629\u062A-\u063A\u0641-\u064A\u067E\u0686\u0698\u06AF\u06A9\u06CC\u200C\u200F ]+$", RegexOptions.Compiled);
    private static readonly Regex EmailRegex = new(@"^[^@\s]+@[^@\s]+\.[^@\s]+$", RegexOptions.Compiled);
    private static readonly Regex PhoneRegex = new(@"^09\d{9}$", RegexOptions.Compiled);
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
                ? Math.Max(260, Height - 24)
                : Math.Min(560, Height - 40);
        }
    }

    public void Show(ICloudSyncService cloudSyncService, bool startOnRegister = false)
    {
        _cloudSyncService = cloudSyncService;
        if (startOnRegister)
        {
            HideStatus();
            SetBusy(false);
            OtpEntry.Text = string.Empty;
            ShowRegisterStep(ContactEntry.Text);
        }
        else
        {
            ResetToStepOne();
        }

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
        StepRegisterPanel.IsVisible = false;
        StepTwoPanel.IsVisible = false;
        OtpEntry.Text = string.Empty;
        HideStatus();
        SetBusy(false);
        TitleLabel.Text = "ورود به حساب کاربری کپل‌آرت";
        SubtitleLabel.Text = "برای فعال‌سازی همگام‌سازی خودکار ابری، شماره موبایل یا ایمیل حساب کپل‌آرت خود را وارد کنید.";
    }

    private void ShowRegisterStep(string? prefillContact, string? hintMessage = null)
    {
        StopTimer();
        StepOnePanel.IsVisible = false;
        StepRegisterPanel.IsVisible = true;
        StepTwoPanel.IsVisible = false;
        TitleLabel.Text = "ثبت‌نام سریع در کپل‌آرت";
        SubtitleLabel.Text = "در چند ثانیه حساب بسازید و همگام‌سازی ابری را فعال کنید.";

        var clean = (prefillContact ?? string.Empty).Trim();
        if (clean.Contains('@'))
        {
            RegisterEmailEntry.Text = clean;
            if (string.IsNullOrWhiteSpace(RegisterPhoneEntry.Text))
                RegisterPhoneEntry.Text = string.Empty;
        }
        else if (!string.IsNullOrEmpty(clean))
        {
            RegisterPhoneEntry.Text = clean;
            if (string.IsNullOrWhiteSpace(RegisterEmailEntry.Text))
                RegisterEmailEntry.Text = string.Empty;
        }

        if (!string.IsNullOrWhiteSpace(hintMessage))
            ShowStatus(hintMessage, isError: false);
        else
            HideStatus();
    }

    private async void OnSendOtpClicked(object? sender, EventArgs e)
    {
        if (_isBusy || _cloudSyncService == null)
            return;

        var contact = NormalizeDigits(ContactEntry.Text).Trim();
        if (string.IsNullOrWhiteSpace(contact) || (!EmailRegex.IsMatch(contact) && !PhoneRegex.IsMatch(contact)))
        {
            ShowStatus("لطفاً شماره موبایل معتبر (با 09) یا ایمیل صحیح وارد کنید.", isError: true);
            return;
        }

        _currentContact = contact;
        await RequestOtpInternalAsync();
    }

    private void OnOpenRegisterClicked(object? sender, EventArgs e)
        => ShowRegisterStep(ContactEntry.Text);

    private async void OnRegisterSubmitClicked(object? sender, EventArgs e)
    {
        if (_isBusy || _cloudSyncService == null)
            return;

        var name = NormalizePersianName(RegisterNameEntry.Text);
        var email = (RegisterEmailEntry.Text ?? string.Empty).Trim().ToLowerInvariant();
        var phone = NormalizeDigits(RegisterPhoneEntry.Text).Replace(" ", string.Empty).Replace("-", string.Empty).Trim();

        if (name.Length is < 3 or > 75 || !PersianNameRegex.IsMatch(name))
        {
            ShowStatus("لطفاً نام و نام خانوادگی را با حروف فارسی (حداقل ۳ کاراکتر) وارد کنید.", isError: true);
            return;
        }

        if (string.IsNullOrWhiteSpace(email) || email.Length > 100 || !EmailRegex.IsMatch(email))
        {
            ShowStatus("لطفاً یک ایمیل معتبر وارد کنید.", isError: true);
            return;
        }

        if (!string.IsNullOrEmpty(phone) && !PhoneRegex.IsMatch(phone))
        {
            ShowStatus("شماره موبایل باید ۱۱ رقم و با 09 شروع شود.", isError: true);
            return;
        }

        if (!AcceptTermsCheckBox.IsChecked)
        {
            ShowStatus("پذیرفتن قوانین و مقررات کپل‌آرت الزامی است.", isError: true);
            return;
        }

        SetBusy(true);
        HideStatus();
        try
        {
            var res = await _cloudSyncService.RegisterAsync(name, email, phone, true);
            if (!res.Succeeded)
            {
                if (res.Status == "cooldown" && res.RemainingSeconds > 0 && !string.IsNullOrWhiteSpace(res.MaskedContact))
                {
                    _currentContact = email;
                    ShowOtpStep(res.MaskedContact, res.RemainingSeconds, res.Message);
                    return;
                }

                if (res.Status == "exists")
                {
                    ContactEntry.Text = email;
                    ResetToStepOne();
                    ShowStatus(res.Message ?? "این حساب قبلاً ثبت شده است. مستقیم با کد تایید وارد شوید.", isError: true);
                    return;
                }

                ShowStatus(res.Message ?? "ثبت‌نام انجام نشد.", isError: true);
                return;
            }

            _currentContact = email;
            ShowOtpStep(res.MaskedContact, res.RemainingSeconds, res.Message ?? "حساب شما ساخته شد و کد تایید ارسال گردید.");
        }
        finally
        {
            SetBusy(false);
        }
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
                if (res.Status == "not_found")
                {
                    ShowRegisterStep(_currentContact, "حسابی با این مشخصات پیدا نشد؛ در چند ثانیه ثبت‌نام کنید:");
                    return;
                }

                if (res.Status == "cooldown" && res.RemainingSeconds > 0)
                {
                    ShowOtpStep(res.MaskedContact, res.RemainingSeconds, res.Message);
                    return;
                }

                ShowStatus(res.Message ?? "ارسال کد تایید ناموفق بود.", isError: true);
                return;
            }

            ShowOtpStep(res.MaskedContact, res.RemainingSeconds, "کد تایید با موفقیت ارسال شد.");
        }
        finally
        {
            SetBusy(false);
        }
    }

    private void ShowOtpStep(string? maskedContact, int cooldownSeconds, string? message)
    {
        StepOnePanel.IsVisible = false;
        StepRegisterPanel.IsVisible = false;
        StepTwoPanel.IsVisible = true;
        TitleLabel.Text = "تایید کد ۴ رقمی";
        SubtitleLabel.Text = "کد تایید ۴ رقمی ارسال‌شده به حساب خود را وارد کنید.";
        SentToLabel.Text = string.IsNullOrWhiteSpace(maskedContact)
            ? "کد تایید ارسال شد."
            : $"کد تایید به \u2066{maskedContact.Trim()}\u2069 ارسال شد.";
        ShowStatus(message ?? "کد تایید ارسال شد.", isError: false);
        StartResendTimer(cooldownSeconds > 0 ? cooldownSeconds : 75);
    }

    private async void OnVerifyOtpClicked(object? sender, EventArgs e)
    {
        if (_isBusy || _cloudSyncService == null)
            return;

        var code = NormalizeDigits(OtpEntry.Text).Trim();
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

    private void OnToggleTermsTapped(object? sender, TappedEventArgs e)
        => AcceptTermsCheckBox.IsChecked = !AcceptTermsCheckBox.IsChecked;

    private async void OnOpenTermsTapped(object? sender, TappedEventArgs e)
    {
        try
        {
            await Launcher.OpenAsync(new Uri(Constants.Urls.Terms));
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
        RegisterSubmitButton.IsEnabled = !busy;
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

    private static string NormalizeDigits(string? input)
    {
        if (string.IsNullOrEmpty(input))
            return string.Empty;

        return input
            .Replace('۰', '0').Replace('۱', '1').Replace('۲', '2').Replace('۳', '3').Replace('۴', '4')
            .Replace('۵', '5').Replace('۶', '6').Replace('۷', '7').Replace('۸', '8').Replace('۹', '9')
            .Replace('٠', '0').Replace('١', '1').Replace('٢', '2').Replace('٣', '3').Replace('٤', '4')
            .Replace('٥', '5').Replace('٦', '6').Replace('٧', '7').Replace('٨', '8').Replace('٩', '9');
    }

    private static string NormalizePersianName(string? input)
    {
        if (string.IsNullOrWhiteSpace(input))
            return string.Empty;

        var normalized = input
            .Replace('ي', 'ی')
            .Replace('ك', 'ک')
            .Replace('ة', 'ه')
            .Trim();

        while (normalized.Contains("  ", StringComparison.Ordinal))
        {
            normalized = normalized.Replace("  ", " ", StringComparison.Ordinal);
        }

        return normalized;
    }
}
