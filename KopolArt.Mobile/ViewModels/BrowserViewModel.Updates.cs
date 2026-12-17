using KopolArt.Mobile.Helpers;

namespace KopolArt.Mobile.ViewModels
{
    public partial class BrowserViewModel
    {
        public async Task CheckStartupUpdatesThenCompanionPromoAsync()
        {
            bool showedUpdate = await CheckForUpdatesAsync();
            if (showedUpdate)
                return;

            if (_companionAppService != null && await _companionAppService.ShouldShowStartupPromoAsync())
            {
                await _companionAppService.MarkPromoShownAsync();
                MainThread.BeginInvokeOnMainThread(() =>
                {
                    if (!_disposed)
                        RequestShowCompanionPromo?.Invoke(this, EventArgs.Empty);
                });
            }
        }

        public async Task<bool> CheckForUpdatesAsync()
        {
            if (!_updateService.ShouldCheckForUpdates())
                return false;
            try
            {
                var updateInfo = await _updateService.FetchUpdateInfoAsync();
                if (updateInfo == null) return false;
                var currentVersion = AppInfo.Current.VersionString;
                var newReleases = _updateService.GetNewReleases(updateInfo, currentVersion);
                if (newReleases.Count > 0)
                {
                    _companionAppService?.MarkStartupSessionHandled();
                    MainThread.BeginInvokeOnMainThread(() =>
                    {
                        if (!_disposed)
                        {
                            RequestShowUpdate?.Invoke(this, (updateInfo, newReleases));
                        }
                    });
                    return true;
                }
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"[BrowserViewModel] Update check failed: {ex.Message}");
            }
            return false;
        }
        private async Task RetryAfterDelayAsync(int retryAttempt)
        {
            CancelRetry();
            _retryCts = new CancellationTokenSource();
            var token = _retryCts.Token;
            try
            {
                if (!_hasSuccessfullyLoadedPage)
                {
                    SetRetryTextOnMainThread($"در حال تلاش مجدد ({retryAttempt.ToPersianDigits()}/{MaxRetries.ToPersianDigits()})...");
                }
                var delay = BaseRetryDelayMs * retryAttempt;
                await Task.Delay(delay, token);
                if (token.IsCancellationRequested || _disposed)
                    return;
                if (Connectivity.Current.NetworkAccess == NetworkAccess.Internet)
                {
                    RaiseReloadRequest();
                }
                else
                {
                    if (_hasSuccessfullyLoadedPage)
                    {
                        MainThread.BeginInvokeOnMainThread(() =>
                        {
                            IsLoading = false;
                            IsBrowserVisible = true;
                            IsError = false;
                        });
                    }
                    else
                    {
                        ShowErrorOnMainThread();
                    }
                }
            }
            catch (TaskCanceledException)
            {
                // ignored
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"Retry error: {ex.Message}");
                if (_hasSuccessfullyLoadedPage)
                {
                    MainThread.BeginInvokeOnMainThread(() =>
                    {
                        IsLoading = false;
                        IsBrowserVisible = true;
                        IsError = false;
                    });
                }
                else
                {
                    ShowErrorOnMainThread();
                }
            }
        }
    }
}
