using KopolArt.Mobile.Helpers;
using KopolArt.Mobile.Platforms.Android;
using KopolArt.Mobile.Services;
using KopolArt.Mobile.ViewModels;

namespace KopolArt.Mobile.Views
{
    public partial class DashboardPage : ContentPage, ICloudLoginHost
    {
        private static bool _hasLoadedOnce = false;
        private static bool _hasAnimatedWelcome = false;
        private readonly DashboardViewModel _viewModel;
        private readonly ICloudSyncService _cloudSyncService;
        private readonly ICustomAlertService _customAlertService;
        private readonly ISettingsService _settingsService;
        private DateTime _lastBackPress = DateTime.MinValue;
        private CancellationTokenSource? _periodicRefreshCts;

        public DashboardPage(
            DashboardViewModel viewModel,
            ICloudSyncService cloudSyncService,
            ICustomAlertService customAlertService,
            ISettingsService settingsService)
        {
            InitializeComponent();
            _viewModel = viewModel;
            _cloudSyncService = cloudSyncService;
            _customAlertService = customAlertService;
            _settingsService = settingsService;
            BindingContext = _viewModel;

            _viewModel.RequestShowCloudLogin += OnRequestShowCloudLogin;
            CloudLoginOverlay.LoginSucceeded += OnCloudLoginSucceeded;

            LandscapeSafeAreaHelper.Attach(this);

            if (RecentSearchesScrollView != null)
            {
                RecentSearchesScrollView.Loaded += (s, e) => ScrollRecentSearchesToStart();
            }

            if (RecentSearchesStack != null)
            {
                RecentSearchesStack.SizeChanged += (s, e) => ScrollRecentSearchesToStart();
            }

            _viewModel.RecentSearches.CollectionChanged += (s, e) => ScrollRecentSearchesToStart();

            if (SearchEntry != null)
            {
                SearchEntry.Completed += (s, e) => KeyboardHelper.HideKeyboard(SearchEntry);
                SearchEntry.Focused += async (s, e) =>
                {
                    await Task.Delay(130);
                    ScrollSearchToTop();
                };
            }

            _viewModel.PropertyChanged += (s, e) =>
            {
                if (e.PropertyName == nameof(DashboardViewModel.ShowSuggestions))
                {
                    if (_viewModel.ShowSuggestions)
                    {
                        ScrollSearchToTop();
                    }
                    else if (string.IsNullOrWhiteSpace(_viewModel.SearchQuery))
                    {
                        ScrollBackToTop();
                    }
                }
            };

            if (_hasLoadedOnce)
            {
                if (LoadingOverlay != null)
                {
                    LoadingOverlay.IsVisible = false;
                    LoadingOverlay.Opacity = 0;
                }

                if (WelcomeLabel != null)
                {
                    WelcomeLabel.Opacity = 1.0;
                    WelcomeLabel.TranslationY = 0;
                }
            }
        }

        protected override void OnAppearing()
        {
            base.OnAppearing();
            _viewModel.AttachDashboardEvents();
            _ = EnsureCloudSyncInitializedAsync();
            _viewModel.RefreshDashboardInfo();
            _viewModel.RefreshCompanionAppStatus();
            BottomNavBar?.Refresh();
            ScrollRecentSearchesToStart();
            TriggerOnlineUsersPulse();
            StartPeriodicOnlineUsersRefresh();
            _viewModel.StartCardRotation();

            if (!_hasLoadedOnce)
            {
                _ = HandleStartupSequenceAsync();
            }
            else
            {
                _ = CheckAndNavigatePendingIntentAsync();
                _ = AnimateWelcomeLabelAsync();
            }

#if ANDROID
            MainActivity.ShortcutActionReceived -= OnShortcutActionReceived;
            MainActivity.ShortcutActionReceived += OnShortcutActionReceived;
            MainActivity.DeepLinkReceived -= OnDeepLinkReceived;
            MainActivity.DeepLinkReceived += OnDeepLinkReceived;
            MainActivity.SsoDeepLinkReceived -= OnSsoDeepLinkReceived;
            MainActivity.SsoDeepLinkReceived += OnSsoDeepLinkReceived;
#endif
        }

        protected override void OnDisappearing()
        {
            base.OnDisappearing();
            _viewModel.DetachDashboardEvents();
#if ANDROID
            MainActivity.ShortcutActionReceived -= OnShortcutActionReceived;
            MainActivity.DeepLinkReceived -= OnDeepLinkReceived;
            MainActivity.SsoDeepLinkReceived -= OnSsoDeepLinkReceived;
#endif
            if (OnlineUsersContainer != null)
            {
                OnlineUsersContainer.Opacity = 1.0;
            }
            StopPeriodicOnlineUsersRefresh();
            _viewModel.StopCardRotation();
        }

        private void TriggerOnlineUsersPulse()
        {
            if (OnlineUsersContainer == null) return;
            MainThread.BeginInvokeOnMainThread(async () =>
            {
                try
                {
                    if (OnlineUsersContainer != null && _viewModel.IsOnlineUsersLive)
                    {
                        await OnlineUsersContainer.FadeToAsync(0.45, 250, Easing.SinInOut);
                        await OnlineUsersContainer.FadeToAsync(1.0, 250, Easing.SinInOut);
                    }
                    else if (OnlineUsersContainer != null)
                    {
                        OnlineUsersContainer.Opacity = 1.0;
                    }
                }
                catch { /* ignored */ }
            });
        }

        private void StartPeriodicOnlineUsersRefresh()
        {
            StopPeriodicOnlineUsersRefresh();
            _periodicRefreshCts = new CancellationTokenSource();
            var token = _periodicRefreshCts.Token;

            _ = Task.Run(async () =>
            {
                while (!token.IsCancellationRequested)
                {
                    try
                    {
                        await Task.Delay(TimeSpan.FromSeconds(30), token);
                        if (token.IsCancellationRequested) break;

                        if (await _viewModel.LoadOnlineUsersAsync(forceRefresh: true))
                        {
                            TriggerOnlineUsersPulse();
                        }
                    }
                    catch (OperationCanceledException)
                    {
                        break;
                    }
                    catch (Exception ex)
                    {
                        System.Diagnostics.Debug.WriteLine($"[DashboardPage] Periodic online refresh warning: {ex.Message}");
                    }
                }
            }, token);
        }

        private void StopPeriodicOnlineUsersRefresh()
        {
            try
            {
                _periodicRefreshCts?.Cancel();
                _periodicRefreshCts?.Dispose();
                _periodicRefreshCts = null;
            }
            catch
            {
                // Ignored
            }
        }

        private async Task HandleStartupSequenceAsync()
        {
            // 1. Priority check: Check Deep Link and Launcher Shortcut first
            bool hasPendingIntent = await CheckAndNavigatePendingIntentAsync();
            if (hasPendingIntent)
            {
                _hasLoadedOnce = true;
                if (LoadingOverlay != null)
                {
                    LoadingOverlay.IsVisible = false;
                    LoadingOverlay.Opacity = 0;
                }
                if (await _viewModel.CheckAndShowPostUpdateMessageAsync())
                {
                    _viewModel.CompanionAppService?.MarkStartupSessionHandled();
                }
                return;
            }

            // 2. Normal startup: Open directly to Browser if user disabled OpenDashboardAtStartup
            if (!_viewModel.OpenDashboardAtStartup)
            {
                _hasLoadedOnce = true;
                if (LoadingOverlay != null)
                {
                    LoadingOverlay.IsVisible = false;
                    LoadingOverlay.Opacity = 0;
                }

                _viewModel.OpenBrowserCommand.Execute(null);
                if (await _viewModel.CheckAndShowPostUpdateMessageAsync())
                {
                    _viewModel.CompanionAppService?.MarkStartupSessionHandled();
                }
                return;
            }

            // 3. Normal Dashboard startup: Keep splash/loading screen with fade-out animation
            await Task.Delay(1800);
            if (!_hasLoadedOnce)
            {
                _hasLoadedOnce = true;
                if (LoadingOverlay != null)
                {
                    _ = AnimateWelcomeLabelAsync();
                    await LoadingOverlay.FadeToAsync(0, 450, Easing.CubicOut);
                    LoadingOverlay.IsVisible = false;
                }
                else
                {
                    _ = AnimateWelcomeLabelAsync();
                }

                bool showedPostUpdate = await _viewModel.CheckAndShowPostUpdateMessageAsync();
                if (showedPostUpdate)
                {
                    _viewModel.CompanionAppService?.MarkStartupSessionHandled();
                    return;
                }

                bool showedRating = await TryPromptStoreRatingAsync();
                if (showedRating)
                {
                    _viewModel.CompanionAppService?.MarkStartupSessionHandled();
                    return;
                }

                bool showedCompanionPromo = await TryShowStartupCompanionPromoAsync();
                if (!showedCompanionPromo)
                {
                    await TryShowCloudLoginNudgeAsync();
                }
            }
        }

        private async Task<bool> TryShowStartupCompanionPromoAsync()
        {
            try
            {
                var companionService = _viewModel.CompanionAppService;
                if (companionService == null)
                    return false;

                if (await companionService.ShouldShowStartupPromoAsync())
                {
                    await companionService.MarkPromoShownAsync();
                    MainThread.BeginInvokeOnMainThread(() =>
                    {
                        CompanionAppPromoOverlay?.Show(companionService);
                    });
                    return true;
                }
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"[DashboardPage] Companion promo error: {ex.Message}");
            }
            return false;
        }

        private async Task TryShowCloudLoginNudgeAsync()
        {
            try
            {
                await _cloudSyncService.InitializeAsync();
                if (!_cloudSyncService.ShouldShowLoginNudge(_settingsService.Settings.AppLaunchCount))
                    return;

                _cloudSyncService.MarkLoginNudgeShown();
                await Task.Delay(350);

                string? choice = await _customAlertService.ShowChoiceAsync(
                    "حفظ امن اطلاعات در فضای ابری",
                    "با ورود یا ثبت‌نام سریع در حساب کپل‌آرت، نشان‌ها، تنظیمات و اطلاعات برنامه شما به‌صورت خودکار در فضای ابری ذخیره می‌شوند تا با تعویض یا حذف برنامه از دست نروند.",
                    "ورود / ثبت‌نام سریع",
                    "دیگر نشان نده",
                    "فعلاً نه",
                    Models.AlertType.Info);

                if (string.Equals(choice, "primary", StringComparison.Ordinal))
                {
                    ShowNativeCloudLogin(startOnRegister: false);
                }
                else if (string.Equals(choice, "secondary", StringComparison.Ordinal))
                {
                    _cloudSyncService.DismissLoginNudgePermanently();
                }
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"[DashboardPage] Cloud login nudge error: {ex.Message}");
            }
        }

        public void ShowNativeCloudLogin(bool startOnRegister = false)
        {
            MainThread.BeginInvokeOnMainThread(() => CloudLoginOverlay.Show(_cloudSyncService, startOnRegister));
        }

        private static async Task<bool> TryPromptStoreRatingAsync()
        {
            try
            {
                var ratingService = IPlatformApplication.Current?.Services.GetService<Services.IStoreRatingService>();
                if (ratingService != null)
                {
                    return await ratingService.TryPromptIfEligibleAsync();
                }
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"[DashboardPage] Store rating prompt error: {ex.Message}");
            }
            return false;
        }

        private async Task<bool> CheckAndNavigatePendingIntentAsync()
        {
#if ANDROID
            // Priority 0: Check pending companion SSO Deep Link (e.g. from RangArt)
            var ssoDeepLink = MainActivity.PendingSsoDeepLink;
            if (ssoDeepLink != null)
            {
                MainActivity.PendingSsoDeepLink = null;
                await _viewModel.NavigateSsoDeepLinkAsync(ssoDeepLink);
                return true;
            }

            // Priority 1: Check pending Deep Link (e.g. user clicked website link externally)
            var deepLink = MainActivity.PendingDeepLinkUrl;
            if (!string.IsNullOrEmpty(deepLink))
            {
                MainActivity.PendingDeepLinkUrl = null;
                await _viewModel.NavigateDeepLinkAsync(deepLink);
                return true;
            }

            // Priority 2: Check pending Launcher Shortcut / Widget action
            var action = MainActivity.PendingShortcutAction;
            if (!string.IsNullOrEmpty(action))
            {
                MainActivity.PendingShortcutAction = null;
                await _viewModel.NavigateShortcutActionAsync(action);
                return true;
            }
#endif
            return false;
        }

#if ANDROID
        private void OnDeepLinkReceived(object? sender, string url)
        {
            MainThread.BeginInvokeOnMainThread(async () =>
            {
                await _viewModel.NavigateDeepLinkAsync(url);
            });
        }

        private void OnSsoDeepLinkReceived(object? sender, Models.PendingSsoDeepLink handoff)
        {
            MainThread.BeginInvokeOnMainThread(async () =>
            {
                await _viewModel.NavigateSsoDeepLinkAsync(handoff);
            });
        }

        private void OnShortcutActionReceived(object? sender, string action)
        {
            MainThread.BeginInvokeOnMainThread(async () =>
            {
                await _viewModel.NavigateShortcutActionAsync(action);
            });
        }
#endif

        private async Task AnimateWelcomeLabelAsync()
        {
            if (WelcomeLabel == null) return;

            if (_hasAnimatedWelcome)
            {
                WelcomeLabel.Opacity = 1.0;
                WelcomeLabel.TranslationY = 0;
                return;
            }

            _hasAnimatedWelcome = true;

            try
            {
                WelcomeLabel.Opacity = 0;
                WelcomeLabel.TranslationY = 18;

                await Task.WhenAll(
                    WelcomeLabel.FadeToAsync(1.0, 1000, Easing.CubicOut),
                    WelcomeLabel.TranslateToAsync(0, 0, 1000, Easing.CubicOut)
                );
            }
            catch
            {
                WelcomeLabel.Opacity = 1.0;
                WelcomeLabel.TranslationY = 0;
            }
        }

        protected override bool OnBackButtonPressed()
        {
            if (CloudLoginOverlay != null && CloudLoginOverlay.IsVisible)
            {
                CloudLoginOverlay.Hide();
                return true;
            }

            if (CompanionAppPromoOverlay != null && CompanionAppPromoOverlay.IsVisible)
            {
                CompanionAppPromoOverlay.Hide();
                return true;
            }

            // Double-press back to exit on Dashboard
            if ((DateTime.Now - _lastBackPress).TotalSeconds < 2)
            {
                return false; // Allow system to exit app
            }

            _lastBackPress = DateTime.Now;

#if ANDROID
            Android.Widget.Toast.MakeText(
                Android.App.Application.Context,
                "برای خروج از برنامه، دوباره دکمه بازگشت را بزنید",
                Android.Widget.ToastLength.Short)?.Show();
#endif

            return true; // Cancel first back press
        }

        private async Task EnsureCloudSyncInitializedAsync()
        {
            try
            {
                await _cloudSyncService.InitializeAsync();
                MainThread.BeginInvokeOnMainThread(_viewModel.RefreshUserInfo);
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"[DashboardPage] CloudSync init error: {ex.Message}");
            }
        }

        private void OnRequestShowCloudLogin(object? sender, bool startOnRegister)
        {
            MainThread.BeginInvokeOnMainThread(() => CloudLoginOverlay.Show(_cloudSyncService, startOnRegister));
        }

        private async void OnCloudLoginSucceeded(object? sender, CloudVerifyResult result)
        {
            await _viewModel.HandleCloudLoginSucceededAsync(result);
        }

        private void ScrollSearchToTop()
        {
            if (SearchSectionContainer == null || DashboardScrollView == null) return;
            MainThread.BeginInvokeOnMainThread(async () =>
            {
                try
                {
                    if (SearchSectionContainer != null && DashboardScrollView != null)
                    {
                        await DashboardScrollView.ScrollToAsync(SearchSectionContainer, ScrollToPosition.Start, true);
                    }
                }
                catch (Exception ex)
                {
                    System.Diagnostics.Debug.WriteLine($"[DashboardPage] ScrollSearchToTop error: {ex.Message}");
                }
            });
        }

        private void ScrollBackToTop()
        {
            if (DashboardScrollView == null) return;
            MainThread.BeginInvokeOnMainThread(async () =>
            {
                try
                {
                    if (DashboardScrollView != null)
                    {
                        await DashboardScrollView.ScrollToAsync(0, 0, true);
                    }
                }
                catch (Exception ex)
                {
                    System.Diagnostics.Debug.WriteLine($"[DashboardPage] ScrollBackToTop error: {ex.Message}");
                }
            });
        }

        private void ScrollRecentSearchesToStart()
        {
            if (RecentSearchesScrollView == null) return;
            MainThread.BeginInvokeOnMainThread(async () =>
            {
                try
                {
#if ANDROID
                    if (RecentSearchesScrollView.Handler?.PlatformView is global::Android.Views.ViewGroup vg)
                    {
                        vg.LayoutDirection = global::Android.Views.LayoutDirection.Rtl;

                        var hsv = vg as global::Android.Widget.HorizontalScrollView;
                        if (hsv == null)
                        {
                            for (int i = 0; i < vg.ChildCount; i++)
                            {
                                if (vg.GetChildAt(i) is global::Android.Widget.HorizontalScrollView childHsv)
                                {
                                    hsv = childHsv;
                                    break;
                                }
                            }
                        }

                        if (hsv != null)
                        {
                            hsv.LayoutDirection = global::Android.Views.LayoutDirection.Rtl;
                            hsv.Post(() =>
                            {
                                try
                                {
                                    var child = hsv.GetChildAt(0);
                                    if (child != null)
                                    {
                                        int maxScroll = Math.Max(0, child.Right - hsv.Width);
                                        hsv.ScrollTo(maxScroll, 0);
                                    }
                                    hsv.FullScroll(global::Android.Views.FocusSearchDirection.Right);
                                }
                                catch (Exception ex)
                                {
                                    System.Diagnostics.Debug.WriteLine($"[DashboardPage] Horizontal FullScroll failed: {ex.Message}");
                                }
                            });
                            return;
                        }
                    }
#endif
                    await RecentSearchesScrollView.ScrollToAsync(0, 0, false);
                }
                catch (Exception ex)
                {
                    System.Diagnostics.Debug.WriteLine($"[DashboardPage] ScrollRecentSearchesToStart error: {ex.Message}");
                }
            });
        }
    }
}
