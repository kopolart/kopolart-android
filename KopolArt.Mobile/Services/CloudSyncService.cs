using System.Diagnostics;
using System.Net;
using System.Net.Http.Headers;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using KopolArt.Mobile.Models;

namespace KopolArt.Mobile.Services;

public sealed class CloudSyncService(
    ISettingsService settingsService,
    IBackupService backupService) : ICloudSyncService, IDisposable
{
    private const string TokenStorageKey = "kopolart_cloud_token_android";
    private const string NudgeLastShownKey = "kopolart_cloud_nudge_last_utc";
    private const string NudgeDismissedKey = "kopolart_cloud_nudge_dismissed";
    private const int NudgeIntervalDays = 7;
    private const int NudgeMinLaunches = 3;
    private const string AppKey = "kopolart-android";
    private static readonly TimeSpan AutoSyncDebounce = TimeSpan.FromSeconds(20);

    private readonly HttpClient _httpClient = CreateHttpClient();
    private readonly SemaphoreSlim _syncLock = new(1, 1);
    private readonly object _debounceLock = new();
    private CancellationTokenSource? _debounceCts;
    private bool _disposed;
    private string? _cachedToken;
    private bool _tokenLoaded;
    private bool _eventsSubscribed;
    private bool _isApplyingRemote;
    private bool _isSavingCloudMeta;
    private int _lastWebSsoAttemptUserId;
    private int _lastWebAdoptAttemptUserId;
    private bool _isAdoptingWebSession;

    public bool IsSignedIn => !string.IsNullOrEmpty(_cachedToken);
    public bool AutoSyncEnabled => IsSignedIn && settingsService.Settings.AutoCloudSyncEnabled;
    public string? AccountLabel => settingsService.Settings.CloudAccountLabel;
    public int UserId => settingsService.Settings.CloudUserId;
    public string? DisplayName => settingsService.Settings.CloudDisplayName;
    public DateTime? LastSyncUtc => settingsService.Settings.LastCloudSyncUtc;

    public event EventHandler? StateChanged;

    private static HttpClient CreateHttpClient()
    {
        var handler = new HttpClientHandler
        {
            UseCookies = false
        };
        var client = new HttpClient(handler) { Timeout = TimeSpan.FromSeconds(25) };
        client.DefaultRequestHeaders.UserAgent.ParseAdd(Constants.Network.AppUserAgent);
        client.DefaultRequestHeaders.Accept.Add(new MediaTypeWithQualityHeaderValue("application/json"));
        return client;
    }

    public async Task InitializeAsync()
    {
        if (!_eventsSubscribed)
        {
            _eventsSubscribed = true;
            settingsService.SettingsChanged += (_, _) =>
            {
                if (!_isSavingCloudMeta)
                    ScheduleAutoSync();
            };
        }

        if (_tokenLoaded)
            return;

        _cachedToken = await ReadTokenSafeAsync().ConfigureAwait(false);
        _tokenLoaded = true;
        RaiseStateChanged();
    }

    public async Task<CloudOtpRequestResult> RequestOtpAsync(string contact)
    {
        try
        {
            var payload = new AppAuthOtpRequest { Contact = contact?.Trim() ?? string.Empty };
            var json = JsonSerializer.Serialize(payload, AppJsonContext.Default.AppAuthOtpRequest);
            using var content = new StringContent(json, Encoding.UTF8, "application/json");
            using var response = await _httpClient.PostAsync(Constants.Urls.AppAuthRequestOtp, content).ConfigureAwait(false);
            var body = await response.Content.ReadAsStringAsync().ConfigureAwait(false);

            var dto = TryDeserializeOtpResponse(body);

            if (response.StatusCode == HttpStatusCode.TooManyRequests)
            {
                return new CloudOtpRequestResult(
                    false,
                    "rate_limited",
                    null,
                    0,
                    dto?.Message ?? TryReadErrorMessage(body) ?? "تعداد درخواست‌ها زیاد است. لطفاً چند دقیقه دیگر دوباره تلاش کنید.");
            }

            if (!response.IsSuccessStatusCode || dto == null)
            {
                return new CloudOtpRequestResult(
                    false,
                    dto?.Status ?? "error",
                    null,
                    0,
                    dto?.Message ?? TryReadErrorMessage(body) ?? "ارتباط با سرور کپل‌آرت برقرار نشد.");
            }

            bool ok = string.Equals(dto.Status, "ok", StringComparison.OrdinalIgnoreCase);
            return new CloudOtpRequestResult(ok, dto.Status, dto.MaskedContact, dto.RemainingSeconds, dto.Message);
        }
        catch (Exception ex)
        {
            Debug.WriteLine($"[CloudSync] RequestOtp error: {ex.Message}");
            return new CloudOtpRequestResult(false, "error", null, 0, "خطا در ارتباط با اینترنت. اتصال خود را بررسی کنید.");
        }
    }

    public async Task<CloudOtpRequestResult> RegisterAsync(string name, string email, string? phoneNumber, bool acceptTerms)
    {
        try
        {
            var payload = new AppAuthRegisterRequest
            {
                Name = name?.Trim() ?? string.Empty,
                Email = email?.Trim().ToLowerInvariant() ?? string.Empty,
                PhoneNumber = string.IsNullOrWhiteSpace(phoneNumber) ? null : phoneNumber.Trim(),
                AcceptTerms = acceptTerms
            };

            var json = JsonSerializer.Serialize(payload, AppJsonContext.Default.AppAuthRegisterRequest);
            using var content = new StringContent(json, Encoding.UTF8, "application/json");
            using var response = await _httpClient.PostAsync(Constants.Urls.AppAuthRegister, content).ConfigureAwait(false);
            var body = await response.Content.ReadAsStringAsync().ConfigureAwait(false);

            var dto = TryDeserializeOtpResponse(body);

            if (response.StatusCode == HttpStatusCode.TooManyRequests)
            {
                return new CloudOtpRequestResult(
                    false,
                    "rate_limited",
                    null,
                    0,
                    dto?.Message ?? TryReadErrorMessage(body) ?? "تعداد تلاش‌های ثبت‌نام زیاد است. لطفاً چند دقیقه دیگر دوباره تلاش کنید.");
            }

            if (!response.IsSuccessStatusCode || dto == null)
            {
                return new CloudOtpRequestResult(
                    false,
                    dto?.Status ?? "error",
                    null,
                    0,
                    dto?.Message ?? TryReadErrorMessage(body) ?? "ثبت‌نام انجام نشد. لطفاً اطلاعات را بررسی کنید و دوباره تلاش کنید.");
            }

            bool ok = string.Equals(dto.Status, "ok", StringComparison.OrdinalIgnoreCase);
            return new CloudOtpRequestResult(ok, dto.Status, dto.MaskedContact, dto.RemainingSeconds, dto.Message);
        }
        catch (Exception ex)
        {
            Debug.WriteLine($"[CloudSync] Register error: {ex.Message}");
            return new CloudOtpRequestResult(false, "error", null, 0, "خطا در ارتباط با اینترنت. اتصال خود را بررسی کنید.");
        }
    }

    public async Task<CloudVerifyResult> VerifyOtpAsync(string contact, string code)
    {
        try
        {
            string deviceName = $"{DeviceInfo.Current.Manufacturer} {DeviceInfo.Current.Model}".Trim();
            if (string.IsNullOrWhiteSpace(deviceName))
                deviceName = "Android Device";

            var payload = new AppAuthVerifyRequest
            {
                Contact = contact?.Trim() ?? string.Empty,
                Code = code?.Trim() ?? string.Empty,
                AppKey = AppKey,
                DeviceName = deviceName
            };

            var json = JsonSerializer.Serialize(payload, AppJsonContext.Default.AppAuthVerifyRequest);
            using var content = new StringContent(json, Encoding.UTF8, "application/json");
            using var response = await _httpClient.PostAsync(Constants.Urls.AppAuthVerifyOtp, content).ConfigureAwait(false);
            var body = await response.Content.ReadAsStringAsync().ConfigureAwait(false);

            if (!response.IsSuccessStatusCode)
            {
                return new CloudVerifyResult(false, false, null, null, TryReadErrorMessage(body) ?? "کد تایید نامعتبر یا منقضی شده است.");
            }

            var dto = JsonSerializer.Deserialize(body, AppJsonContext.Default.AppAuthVerifyResponse);
            if (dto == null || string.IsNullOrWhiteSpace(dto.AccessToken))
            {
                return new CloudVerifyResult(false, false, null, null, "پاسخ سرور نامعتبر بود.");
            }

            await WriteTokenSafeAsync(dto.AccessToken).ConfigureAwait(false);
            _cachedToken = dto.AccessToken;
            _tokenLoaded = true;
            _lastWebSsoAttemptUserId = 0;
            _lastWebAdoptAttemptUserId = 0;

            var label = string.IsNullOrWhiteSpace(dto.MaskedContact) ? dto.DisplayName : dto.MaskedContact;
            await SaveCloudSettingsAsync(s =>
            {
                s.CloudAccountLabel = label;
                s.CloudUserId = dto.UserId;
                s.CloudDisplayName = string.IsNullOrWhiteSpace(dto.DisplayName) ? null : dto.DisplayName.Trim();
                s.AutoCloudSyncEnabled = true;
                s.LastCloudSyncHash = null;
            }).ConfigureAwait(false);
            RaiseStateChanged();

            var meta = await CheckRemoteMetaAsync().ConfigureAwait(false);
            return new CloudVerifyResult(true, meta.Exists, meta.UpdatedAtUtc, label, null);
        }
        catch (Exception ex)
        {
            Debug.WriteLine($"[CloudSync] VerifyOtp error: {ex.Message}");
            return new CloudVerifyResult(false, false, null, null, "خطا در ارتباط با سرور کپل‌آرت.");
        }
    }

    public async Task SetAutoSyncEnabledAsync(bool enabled)
    {
        await SaveCloudSettingsAsync(s => s.AutoCloudSyncEnabled = enabled && IsSignedIn).ConfigureAwait(false);
        RaiseStateChanged();
    }

    public async Task<(bool Exists, DateTime? UpdatedAtUtc, long SizeBytes, string? ErrorMessage)> CheckRemoteMetaAsync()
    {
        await InitializeAsync().ConfigureAwait(false);
        if (!IsSignedIn)
            return (false, null, 0, "ابتدا وارد حساب کاربری کپل‌آرت شوید.");

        try
        {
            using var req = new HttpRequestMessage(HttpMethod.Get, $"{Constants.Urls.AppSyncMobileBase}/meta");
            req.Headers.Authorization = new AuthenticationHeaderValue("Bearer", _cachedToken);
            using var response = await _httpClient.SendAsync(req).ConfigureAwait(false);

            if (response.StatusCode == HttpStatusCode.Unauthorized)
            {
                await ClearLocalSessionAsync().ConfigureAwait(false);
                return (false, null, 0, "نشست شما منقضی شده است.");
            }

            if (response.StatusCode == HttpStatusCode.Forbidden)
            {
                await ClearLocalSessionAsync().ConfigureAwait(false);
                return (false, null, 0, "این نشست متعلق به این برنامه نیست. لطفاً دوباره وارد شوید.");
            }

            if (response.StatusCode == HttpStatusCode.TooManyRequests)
                return (false, null, 0, "تعداد درخواست‌ها زیاد است. لطفاً کمی بعد دوباره تلاش کنید.");

            if (!response.IsSuccessStatusCode)
                return (false, null, 0, "دریافت اطلاعات بکاپ ابری ممکن نشد.");

            var body = await response.Content.ReadAsStringAsync().ConfigureAwait(false);
            var dto = JsonSerializer.Deserialize(body, AppJsonContext.Default.AppSyncMetaResponse);
            return dto == null
                ? (false, null, 0, "پاسخ سرور نامعتبر بود.")
                : (dto.Exists, dto.UpdatedAtUtc, dto.SizeBytes, null);
        }
        catch (Exception ex)
        {
            Debug.WriteLine($"[CloudSync] CheckMeta error: {ex.Message}");
            return (false, null, 0, "خطا در ارتباط با اینترنت.");
        }
    }

    public async Task<CloudSyncActionResult> SyncNowAsync(bool silent = false)
    {
        await InitializeAsync().ConfigureAwait(false);
        if (!IsSignedIn)
            return new CloudSyncActionResult(false, false, true, "وارد حساب کاربری نشده‌اید.");

        if (!await _syncLock.WaitAsync(0).ConfigureAwait(false))
            return new CloudSyncActionResult(true, true, false, null);

        try
        {
            string payloadJson = await backupService.BuildBackupJsonAsync(forCloudSync: true).ConfigureAwait(false);
            string hash = ComputeSha256Hex(payloadJson);

            if (silent &&
                !string.IsNullOrEmpty(settingsService.Settings.LastCloudSyncHash) &&
                string.Equals(settingsService.Settings.LastCloudSyncHash, hash, StringComparison.OrdinalIgnoreCase))
            {
                return new CloudSyncActionResult(true, true, false, null);
            }

            var uploadReq = new AppSyncUploadRequest
            {
                SchemaVersion = 1,
                AppVersion = AppInfo.Current.VersionString,
                PayloadJson = payloadJson
            };

            var reqJson = JsonSerializer.Serialize(uploadReq, AppJsonContext.Default.AppSyncUploadRequest);
            using var req = new HttpRequestMessage(HttpMethod.Put, Constants.Urls.AppSyncMobileBase)
            {
                Content = new StringContent(reqJson, Encoding.UTF8, "application/json")
            };
            req.Headers.Authorization = new AuthenticationHeaderValue("Bearer", _cachedToken);

            using var response = await _httpClient.SendAsync(req).ConfigureAwait(false);
            var body = await response.Content.ReadAsStringAsync().ConfigureAwait(false);

            if (response.StatusCode == HttpStatusCode.Unauthorized)
            {
                await ClearLocalSessionAsync().ConfigureAwait(false);
                return new CloudSyncActionResult(false, false, true, "نشست شما منقضی شده است. لطفاً دوباره وارد شوید.");
            }

            if (response.StatusCode == HttpStatusCode.Forbidden)
            {
                await ClearLocalSessionAsync().ConfigureAwait(false);
                return new CloudSyncActionResult(false, false, true, "این نشست متعلق به این برنامه نیست. لطفاً دوباره وارد شوید.");
            }

            if (response.StatusCode == HttpStatusCode.TooManyRequests)
            {
                return new CloudSyncActionResult(false, false, false, TryReadErrorMessage(body) ?? "تعداد درخواست‌ها زیاد است. لطفاً کمی بعد دوباره تلاش کنید.");
            }

            if (!response.IsSuccessStatusCode)
            {
                return new CloudSyncActionResult(false, false, false, TryReadErrorMessage(body) ?? "ذخیره بکاپ ابری ناموفق بود.");
            }

            var dto = JsonSerializer.Deserialize(body, AppJsonContext.Default.AppSyncUploadResponse);
            await SaveCloudSettingsAsync(s =>
            {
                s.LastCloudSyncHash = dto?.PayloadHash ?? hash;
                s.LastCloudSyncUtc = dto?.UpdatedAtUtc ?? DateTime.UtcNow;
            }).ConfigureAwait(false);
            RaiseStateChanged();

            return new CloudSyncActionResult(true, dto?.Unchanged ?? false, false, null);
        }
        catch (Exception ex)
        {
            Debug.WriteLine($"[CloudSync] SyncNow error: {ex.Message}");
            return new CloudSyncActionResult(false, false, false, "خطا در ارتباط با اینترنت.");
        }
        finally
        {
            _syncLock.Release();
        }
    }

    public async Task<CloudSyncActionResult> RestoreFromCloudAsync(bool overwrite)
    {
        await InitializeAsync().ConfigureAwait(false);
        if (!IsSignedIn)
            return new CloudSyncActionResult(false, false, true, "ابتدا وارد حساب کاربری شوید.");

        await _syncLock.WaitAsync().ConfigureAwait(false);
        _isApplyingRemote = true;
        try
        {
            using var req = new HttpRequestMessage(HttpMethod.Get, Constants.Urls.AppSyncMobileBase);
            req.Headers.Authorization = new AuthenticationHeaderValue("Bearer", _cachedToken);
            using var response = await _httpClient.SendAsync(req).ConfigureAwait(false);
            var body = await response.Content.ReadAsStringAsync().ConfigureAwait(false);

            if (response.StatusCode == HttpStatusCode.Unauthorized)
            {
                await ClearLocalSessionAsync().ConfigureAwait(false);
                return new CloudSyncActionResult(false, false, true, "نشست شما منقضی شده است.");
            }

            if (response.StatusCode == HttpStatusCode.Forbidden)
            {
                await ClearLocalSessionAsync().ConfigureAwait(false);
                return new CloudSyncActionResult(false, false, true, "این نشست متعلق به این برنامه نیست. لطفاً دوباره وارد شوید.");
            }

            if (response.StatusCode == HttpStatusCode.TooManyRequests)
                return new CloudSyncActionResult(false, false, false, TryReadErrorMessage(body) ?? "تعداد درخواست‌ها زیاد است. لطفاً کمی بعد دوباره تلاش کنید.");

            if (response.StatusCode == HttpStatusCode.NotFound)
                return new CloudSyncActionResult(false, false, false, "بکاپ ابری برای حساب شما پیدا نشد.");

            if (!response.IsSuccessStatusCode)
                return new CloudSyncActionResult(false, false, false, TryReadErrorMessage(body) ?? "دریافت بکاپ ابری ناموفق بود.");

            var dto = JsonSerializer.Deserialize(body, AppJsonContext.Default.AppSyncDownloadResponse);
            if (dto == null || string.IsNullOrWhiteSpace(dto.PayloadJson))
                return new CloudSyncActionResult(false, false, false, "محتوای بکاپ ابری نامعتبر است.");

            bool applied = await backupService.ApplyBackupJsonAsync(dto.PayloadJson, overwrite).ConfigureAwait(false);
            if (!applied)
                return new CloudSyncActionResult(false, false, false, "بازگردانی اطلاعات بکاپ ناموفق بود.");

            await SaveCloudSettingsAsync(s =>
            {
                s.LastCloudSyncHash = dto.PayloadHash;
                s.LastCloudSyncUtc = dto.UpdatedAtUtc;
            }).ConfigureAwait(false);
            RaiseStateChanged();

            return new CloudSyncActionResult(true, false, false, null);
        }
        catch (Exception ex)
        {
            Debug.WriteLine($"[CloudSync] Restore error: {ex.Message}");
            return new CloudSyncActionResult(false, false, false, "خطا در بازیابی اطلاعات از ابر.");
        }
        finally
        {
            _isApplyingRemote = false;
            _syncLock.Release();
        }
    }

    public bool ShouldAttemptAutoWebSso(int currentWebUserId)
    {
        if (!IsSignedIn || UserId <= 0)
            return false;

        if (currentWebUserId == UserId)
            return false;

        return _lastWebSsoAttemptUserId != UserId;
    }

    public void MarkAutoWebSsoAttempted(int userId)
    {
        _lastWebSsoAttemptUserId = userId;
    }

    public async Task<string?> RequestWebSsoUrlAsync(string? targetUrl)
    {
        await InitializeAsync().ConfigureAwait(false);
        if (!IsSignedIn)
            return null;

        try
        {
            string returnUrl = "/";
            if (!string.IsNullOrWhiteSpace(targetUrl) &&
                Uri.TryCreate(targetUrl, UriKind.Absolute, out var targetUri) &&
                Helpers.NavigationHelper.IsKopolArtDomain(targetUri) &&
                string.Equals(targetUri.Scheme, Uri.UriSchemeHttps, StringComparison.OrdinalIgnoreCase))
            {
                var pq = targetUri.PathAndQuery;
                if (!pq.StartsWith("/auth/app-sso", StringComparison.OrdinalIgnoreCase) &&
                    !pq.StartsWith("/logoff", StringComparison.OrdinalIgnoreCase))
                {
                    returnUrl = pq;
                }
            }

            var payload = new AppWebSsoTicketRequest { ReturnUrl = returnUrl };
            var json = JsonSerializer.Serialize(payload, AppJsonContext.Default.AppWebSsoTicketRequest);
            using var req = new HttpRequestMessage(HttpMethod.Post, Constants.Urls.AppAuthWebSsoTicket)
            {
                Content = new StringContent(json, Encoding.UTF8, "application/json")
            };
            req.Headers.Authorization = new AuthenticationHeaderValue("Bearer", _cachedToken);

            using var cts = new CancellationTokenSource(TimeSpan.FromSeconds(4));
            using var response = await _httpClient.SendAsync(req, cts.Token).ConfigureAwait(false);

            if (response.StatusCode == HttpStatusCode.Unauthorized)
            {
                await ClearLocalSessionAsync(clearWebViewCookies: false).ConfigureAwait(false);
                return null;
            }

            if (!response.IsSuccessStatusCode)
                return null;

            var body = await response.Content.ReadAsStringAsync(cts.Token).ConfigureAwait(false);
            var dto = JsonSerializer.Deserialize(body, AppJsonContext.Default.AppWebSsoTicketResponse);
            if (dto == null ||
                string.IsNullOrWhiteSpace(dto.SsoUrl) ||
                !Uri.TryCreate(dto.SsoUrl, UriKind.Absolute, out var ssoUri) ||
                !string.Equals(ssoUri.Scheme, Uri.UriSchemeHttps, StringComparison.OrdinalIgnoreCase) ||
                !Helpers.NavigationHelper.IsKopolArtDomain(ssoUri))
            {
                return null;
            }

            return dto.SsoUrl;
        }
        catch (Exception ex)
        {
            Debug.WriteLine($"[CloudSync] RequestWebSsoUrl error: {ex.Message}");
            return null;
        }
    }

    public async Task<bool> TryAdoptWebSessionAsync(int observedWebUserId)
    {
        if (observedWebUserId <= 0)
            return false;

        await InitializeAsync().ConfigureAwait(false);

        if (IsSignedIn && UserId == observedWebUserId)
            return false;

        if (_isAdoptingWebSession || _lastWebAdoptAttemptUserId == observedWebUserId)
            return false;

#if ANDROID
        _isAdoptingWebSession = true;
        _lastWebAdoptAttemptUserId = observedWebUserId;
        try
        {
            var cookieManager = Android.Webkit.CookieManager.Instance;
            if (cookieManager == null)
                return false;

            try { cookieManager.Flush(); } catch { /* ignore */ }
            var cookieHeader = cookieManager.GetCookie("https://kopolart.ir");
            if (string.IsNullOrWhiteSpace(cookieHeader) ||
                !cookieHeader.Contains(".KopolArt.Auth=", StringComparison.OrdinalIgnoreCase))
            {
                return false;
            }

            string deviceName = $"{DeviceInfo.Current.Manufacturer} {DeviceInfo.Current.Model}".Trim();
            if (string.IsNullOrWhiteSpace(deviceName))
                deviceName = "Android Device";

            var payload = new AppAuthAdoptWebSessionRequest
            {
                AppKey = AppKey,
                DeviceName = deviceName
            };
            var json = JsonSerializer.Serialize(payload, AppJsonContext.Default.AppAuthAdoptWebSessionRequest);
            using var req = new HttpRequestMessage(HttpMethod.Post, Constants.Urls.AppAuthFromWebSession)
            {
                Content = new StringContent(json, Encoding.UTF8, "application/json")
            };
            req.Headers.Add("X-KopolArt-App", AppKey);
            req.Headers.TryAddWithoutValidation("Cookie", cookieHeader);

            using var cts = new CancellationTokenSource(TimeSpan.FromSeconds(8));
            using var response = await _httpClient.SendAsync(req, cts.Token).ConfigureAwait(false);
            if (!response.IsSuccessStatusCode)
                return false;

            var body = await response.Content.ReadAsStringAsync(cts.Token).ConfigureAwait(false);
            var dto = JsonSerializer.Deserialize(body, AppJsonContext.Default.AppAuthVerifyResponse);
            if (dto == null || string.IsNullOrWhiteSpace(dto.AccessToken))
                return false;

            await WriteTokenSafeAsync(dto.AccessToken).ConfigureAwait(false);
            _cachedToken = dto.AccessToken;
            _tokenLoaded = true;
            _lastWebSsoAttemptUserId = dto.UserId;

            var label = string.IsNullOrWhiteSpace(dto.MaskedContact) ? dto.DisplayName : dto.MaskedContact;
            await SaveCloudSettingsAsync(s =>
            {
                s.CloudAccountLabel = label;
                s.CloudUserId = dto.UserId;
                s.CloudDisplayName = string.IsNullOrWhiteSpace(dto.DisplayName) ? null : dto.DisplayName.Trim();
                s.AutoCloudSyncEnabled = true;
                s.LastCloudSyncHash = null;
            }).ConfigureAwait(false);
            RaiseStateChanged();
            return true;
        }
        catch (Exception ex)
        {
            Debug.WriteLine($"[CloudSync] TryAdoptWebSession error: {ex.Message}");
            _lastWebAdoptAttemptUserId = 0;
            return false;
        }
        finally
        {
            _isAdoptingWebSession = false;
        }
#else
        return false;
#endif
    }

    public Task SignOutAsync() => SignOutAsync(clearWebViewCookies: true);

    public async Task SignOutAsync(bool clearWebViewCookies)
    {
        try
        {
            if (!string.IsNullOrEmpty(_cachedToken))
            {
                using var req = new HttpRequestMessage(HttpMethod.Post, Constants.Urls.AppAuthLogout);
                req.Headers.Authorization = new AuthenticationHeaderValue("Bearer", _cachedToken);
                using var _ = await _httpClient.SendAsync(req).ConfigureAwait(false);
            }
        }
        catch
        {
            // Clear local session even when offline
        }
        finally
        {
            await ClearLocalSessionAsync(clearWebViewCookies).ConfigureAwait(false);
        }
    }

    public void ScheduleAutoSync()
    {
        if (_isApplyingRemote || !AutoSyncEnabled)
            return;

        CancellationTokenSource newCts;
        CancellationToken token;
        lock (_debounceLock)
        {
            if (_disposed)
                return;

            var prev = _debounceCts;
            newCts = new CancellationTokenSource();
            _debounceCts = newCts;
            token = newCts.Token;
            try { prev?.Cancel(); } catch (ObjectDisposedException) { }
        }

        _ = Task.Run(async () =>
        {
            try
            {
                await Task.Delay(AutoSyncDebounce, token).ConfigureAwait(false);
                if (!token.IsCancellationRequested && AutoSyncEnabled)
                {
                    await SyncNowAsync(silent: true).ConfigureAwait(false);
                }
            }
            catch (OperationCanceledException)
            {
                // newer change superseded
            }
            catch (Exception ex)
            {
                Debug.WriteLine($"[CloudSync] AutoSync error: {ex.Message}");
            }
            finally
            {
                lock (_debounceLock)
                {
                    if (ReferenceEquals(_debounceCts, newCts))
                        _debounceCts = null;
                }
                newCts.Dispose();
            }
        });
    }

    public void Dispose()
    {
        CancellationTokenSource? pending;
        lock (_debounceLock)
        {
            if (_disposed)
                return;

            _disposed = true;
            pending = _debounceCts;
            _debounceCts = null;
        }

        try { pending?.Cancel(); } catch (ObjectDisposedException) { }
        _syncLock.Dispose();
        _httpClient.Dispose();
    }

    public bool ShouldShowLoginNudge(int launchCount)
    {
        if (IsSignedIn)
            return false;

        if (launchCount < NudgeMinLaunches)
            return false;

        if (Preferences.Get(NudgeDismissedKey, false))
            return false;

        var lastRaw = Preferences.Get(NudgeLastShownKey, string.Empty);
        if (!string.IsNullOrEmpty(lastRaw) &&
            DateTime.TryParse(lastRaw, System.Globalization.CultureInfo.InvariantCulture,
                System.Globalization.DateTimeStyles.RoundtripKind, out var lastUtc) &&
            (DateTime.UtcNow - lastUtc).TotalDays < NudgeIntervalDays)
        {
            return false;
        }

        return true;
    }

    public void MarkLoginNudgeShown()
    {
        Preferences.Set(NudgeLastShownKey, DateTime.UtcNow.ToString("O", System.Globalization.CultureInfo.InvariantCulture));
    }

    public void DismissLoginNudgePermanently()
    {
        Preferences.Set(NudgeDismissedKey, true);
        MarkLoginNudgeShown();
    }

    private async Task ClearLocalSessionAsync(bool clearWebViewCookies = false)
    {
        lock (_debounceLock)
        {
            try { _debounceCts?.Cancel(); } catch (ObjectDisposedException) { }
        }
        _cachedToken = null;
        _lastWebSsoAttemptUserId = 0;
        _lastWebAdoptAttemptUserId = 0;
        try { SecureStorage.Default.Remove(TokenStorageKey); } catch { }

        if (clearWebViewCookies)
        {
            ClearAuthCookiesFromWebView();
        }

        await SaveCloudSettingsAsync(s =>
        {
            s.AutoCloudSyncEnabled = false;
            s.CloudAccountLabel = null;
            s.CloudUserId = 0;
            s.CloudDisplayName = null;
            s.LastCloudSyncHash = null;
        }).ConfigureAwait(false);
        RaiseStateChanged();
    }

    private static void ClearAuthCookiesFromWebView()
    {
#if ANDROID
        try
        {
            var cm = Android.Webkit.CookieManager.Instance;
            if (cm == null) return;

            var urls = new[] { "https://kopolart.ir", "https://www.kopolart.ir" };
            var expiries = new[]
            {
                ".KopolArt.Auth=; Max-Age=0; Expires=Thu, 01 Jan 1970 00:00:00 GMT; Path=/; Secure; HttpOnly; SameSite=Lax",
                ".KopolArt.Auth=; Max-Age=0; Expires=Thu, 01 Jan 1970 00:00:00 GMT; Path=/; Domain=.kopolart.ir; Secure; HttpOnly; SameSite=Lax",
                $"{Constants.Keys.UserCookieName}=; Max-Age=0; Expires=Thu, 01 Jan 1970 00:00:00 GMT; Path=/; Secure; SameSite=Lax",
                $"{Constants.Keys.UserCookieName}=; Max-Age=0; Expires=Thu, 01 Jan 1970 00:00:00 GMT; Path=/; Domain=.kopolart.ir; Secure; SameSite=Lax"
            };

            foreach (var url in urls)
            {
                foreach (var cookie in expiries)
                {
                    cm.SetCookie(url, cookie);
                }
            }

            cm.Flush();
        }
        catch (Exception ex)
        {
            Debug.WriteLine($"[CloudSync] ClearAuthCookies error: {ex.Message}");
        }
#endif
    }

    private async Task SaveCloudSettingsAsync(Action<AppSettings> mutator)
    {
        _isSavingCloudMeta = true;
        try
        {
            mutator(settingsService.Settings);
            await settingsService.SaveSettingsAsync(settingsService.Settings).ConfigureAwait(false);
        }
        finally
        {
            _isSavingCloudMeta = false;
        }
    }

    private static async Task<string?> ReadTokenSafeAsync()
    {
        try { return await SecureStorage.Default.GetAsync(TokenStorageKey).ConfigureAwait(false); }
        catch (Exception ex)
        {
            Debug.WriteLine($"[CloudSync] SecureStorage read error: {ex.Message}");
            return null;
        }
    }

    private static async Task WriteTokenSafeAsync(string token)
    {
        try { await SecureStorage.Default.SetAsync(TokenStorageKey, token).ConfigureAwait(false); }
        catch (Exception ex)
        {
            Debug.WriteLine($"[CloudSync] SecureStorage write error: {ex.Message}");
        }
    }

    private static AppAuthOtpResponse? TryDeserializeOtpResponse(string body)
    {
        if (string.IsNullOrWhiteSpace(body))
            return null;
        try
        {
            return JsonSerializer.Deserialize(body, AppJsonContext.Default.AppAuthOtpResponse);
        }
        catch
        {
            return null;
        }
    }

    private static string? TryReadErrorMessage(string body)
    {
        if (string.IsNullOrWhiteSpace(body))
            return null;
        try
        {
            return JsonSerializer.Deserialize(body, AppJsonContext.Default.AppSyncErrorResponse)?.Message;
        }
        catch
        {
            return null;
        }
    }

    private static string ComputeSha256Hex(string input)
    {
        var bytes = SHA256.HashData(Encoding.UTF8.GetBytes(input));
        return Convert.ToHexString(bytes).ToLowerInvariant();
    }

    private void RaiseStateChanged() =>
        MainThread.BeginInvokeOnMainThread(() => StateChanged?.Invoke(this, EventArgs.Empty));
}
