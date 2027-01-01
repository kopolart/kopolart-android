using System.Windows.Input;
using KopolArt.Mobile.Helpers;
using KopolArt.Mobile.Models;
using KopolArt.Mobile.Services;

namespace KopolArt.Mobile.ViewModels
{
    public partial class SettingsViewModel : BaseViewModel
    {
        private readonly ISettingsService _settingsService;
        private readonly IUsageTrackerService _usageTrackerService;
        private readonly UpdateService _updateService;
        private readonly ICustomAlertService _customAlertService;
        private readonly IBackupService _backupService;
        private readonly ICloudSyncService? _cloudSyncService;
        private readonly IHomeScreenService? _homeScreenService;
        private bool _isCloudSyncBusy;
        private bool _isSyncingUi;
        private readonly INotificationPermissionService? _notificationPermissionService;
        private readonly INewContentNotifier? _newContentNotifier;
        private readonly IStoreRatingService? _storeRatingService;
        private readonly ICompanionAppService? _companionAppService;
        private bool _showCompanionAppPromo = true;
        private bool _hasSystemNotificationPermission = true;
        private bool _isRequestingNotificationToggle;

        private bool _showLoadingOnNavigation;
        private bool _openDashboardAtStartup;
        private bool _restoreLastPageAtStartup;
        private bool _autoClearCacheOnExit;
        private bool _notifyNewContent = true;
        private string _selectedTheme = "System";
        private int _selectedWidgetOpacity = 100;

        private readonly IDownloadFolderPickerService? _downloadFolderPickerService;
        private readonly IDownloadHistoryService? _downloadHistoryService;
        private string _downloadFolderDisplayName = StoragePathHelper.DefaultDownloadFolderDisplay;
        private string _settingsSearchQuery = string.Empty;

        public string SettingsSearchQuery
        {
            get => _settingsSearchQuery;
            set
            {
                var next = value ?? string.Empty;
                if (string.Equals(_settingsSearchQuery, next, StringComparison.Ordinal))
                    return;

                _settingsSearchQuery = next;
                OnPropertyChanged();
                NotifySettingsSearchChanged();
            }
        }

        public bool HasSettingsSearchQuery => !string.IsNullOrWhiteSpace(_settingsSearchQuery);

        private string NormalizedSearchQuery => SettingsSearchHelper.Normalize(_settingsSearchQuery);

        public bool ShowAccountStatusCard => SettingsSearchHelper.Matches(
            NormalizedSearchQuery,
            "حساب", "کاربری", "کاربر", "پروفایل", "ورود", "ثبت نام", "ثبت‌نام", "خروج", "اکانت", "account", "profile", "login", "logout", "user");

        public bool ShowThemeCard => SettingsSearchHelper.Matches(
            NormalizedSearchQuery,
            "پوسته", "تم", "ظاهر", "حالت", "روشن", "تاریک", "دارک", "لایت", "شب", "سیستم", "theme", "dark", "light", "system");

        public bool ShowNavigationCard => SettingsSearchHelper.Matches(
            NormalizedSearchQuery,
            "رفتار", "ناوبری", "مرورگر", "داشبورد", "شروع", "لودینگ", "بارگذاری", "بازیابی", "آخرین صفحه", "خروج", "کش", "navigation", "startup", "browser", "dashboard", "loading");

        public bool ShowCacheCard => SettingsSearchHelper.Matches(
            NormalizedSearchQuery,
            "حافظه", "داده", "کش", "کوکی", "وب ویو", "وب‌ویو", "پاکسازی", "پاک کردن", "سبک", "حجم", "cache", "storage", "data", "cookie", "webview", "clear");

        public bool ShowDownloadFolderCard => SettingsSearchHelper.Matches(
            NormalizedSearchQuery,
            "مسیر", "محل", "ذخیره", "دانلود", "دانلودها", "پوشه", "فایل", "پرسش", "سوال", "download", "folder", "path", "directory");

        public bool ShowNotificationsCard => SettingsSearchHelper.Matches(
            NormalizedSearchQuery,
            "اعلان", "اعلانها", "نوتیفیکیشن", "نوتیف", "پیام", "بروزرسانی", "به‌روزرسانی", "آپدیت", "اپدیت", "نسخه", "جدید", "تاریخچه", "تغییرات", "notification", "update", "version", "changelog");

        public bool ShowCloudSyncCard => SettingsSearchHelper.Matches(
            NormalizedSearchQuery,
            "همگام سازی", "همگام‌سازی", "سینک", "ابر", "ابری", "ورود", "ثبت نام", "حساب", "خروج", "پشتیبان", "پشتیبان گیری", "بکاپ", "بازیابی", "فایل", "json", "ذخیره", "cloud", "sync", "login", "otp", "backup", "restore", "export", "import");

        public bool ShowWidgetsCard => SettingsSearchHelper.Matches(
            NormalizedSearchQuery,
            "ویجت", "میانبر", "شورتکات", "صفحه اصلی", "هوم", "widget", "shortcut", "home");

        public bool ShowRateCard => SupportsStoreRating && SettingsSearchHelper.Matches(
            NormalizedSearchQuery,
            "امتیاز", "نظر", "ستاره", "بازار", "مایکت", "کپل آرت", "rate", "review", "bazaar", "myket");

        public bool ShowOnboardingCard => SettingsSearchHelper.Matches(
            NormalizedSearchQuery,
            "راهنما", "امکانات", "تور", "آموزش", "معرفی", "اسلایدر", "tour", "onboarding", "help", "guide");

        public bool ShowCompanionAppCard => SettingsSearchHelper.Matches(
            NormalizedSearchQuery,
            "دیگر اپلیکیشن", "اپلیکیشن", "برنامه", "رنگ‌آرت", "وال‌آرت", "وال ارت", "والپیپر", "یادآور", "دوره ای", "رنگ", "companion", "rangart", "wallart", "app");

        public bool ShowResetCard => SettingsSearchHelper.Matches(
            NormalizedSearchQuery,
            "عملیات", "بازنشانی", "ریست", "آمار", "لاگ", "بازگردانی", "پیش فرض", "پیش‌فرض", "حذف", "reset", "default", "stats");

        public bool HasNoSettingsSearchResults =>
            HasSettingsSearchQuery &&
            !ShowAccountStatusCard &&
            !ShowThemeCard &&
            !ShowNavigationCard &&
            !ShowCacheCard &&
            !ShowDownloadFolderCard &&
            !ShowNotificationsCard &&
            !ShowCloudSyncCard &&
            !ShowWidgetsCard &&
            !ShowRateCard &&
            !ShowOnboardingCard &&
            !ShowCompanionAppCard &&
            !ShowResetCard;

        private void NotifySettingsSearchChanged()
        {
            OnPropertyChanged(nameof(HasSettingsSearchQuery));
            OnPropertyChanged(nameof(ShowAccountStatusCard));
            OnPropertyChanged(nameof(ShowThemeCard));
            OnPropertyChanged(nameof(ShowNavigationCard));
            OnPropertyChanged(nameof(ShowCacheCard));
            OnPropertyChanged(nameof(ShowDownloadFolderCard));
            OnPropertyChanged(nameof(ShowNotificationsCard));
            OnPropertyChanged(nameof(ShowCloudSyncCard));
            OnPropertyChanged(nameof(ShowWidgetsCard));
            OnPropertyChanged(nameof(ShowRateCard));
            OnPropertyChanged(nameof(ShowOnboardingCard));
            OnPropertyChanged(nameof(ShowCompanionAppCard));
            OnPropertyChanged(nameof(ShowResetCard));
            OnPropertyChanged(nameof(HasNoSettingsSearchResults));
        }

        public void ClearSettingsSearch() => SettingsSearchQuery = string.Empty;
        private bool _isCustomDownloadFolderSet;
        private bool _askBeforeDownload = true;

        private string _cacheSize = "در حال محاسبه...";
        private string _appDataSize = "در حال محاسبه...";
        private string _cookieCount = "۰ کوکی";

        private bool _hasUpdateBadge;
        private string _newVersionNumber = string.Empty;
        private string _updateStatusText = "برنامه شما به‌روز است";
        private bool _isCheckingUpdate;

        public bool ShowLoadingOnNavigation
        {
            get => _showLoadingOnNavigation;
            set
            {
                if (SetProperty(ref _showLoadingOnNavigation, value))
                {
                    _settingsService.Settings.ShowLoadingOnNavigation = value;
                    _ = _settingsService.SaveSettingsAsync(_settingsService.Settings);
                }
            }
        }

        public bool OpenDashboardAtStartup
        {
            get => _openDashboardAtStartup;
            set
            {
                if (SetProperty(ref _openDashboardAtStartup, value))
                {
                    _settingsService.Settings.OpenDashboardAtStartup = value;
                    _ = _settingsService.SaveSettingsAsync(_settingsService.Settings);
                }
            }
        }

        public bool RestoreLastPageAtStartup
        {
            get => _restoreLastPageAtStartup;
            set
            {
                if (SetProperty(ref _restoreLastPageAtStartup, value))
                {
                    _settingsService.Settings.RestoreLastPageAtStartup = value;
                    _ = _settingsService.SaveSettingsAsync(_settingsService.Settings);
                }
            }
        }

        public bool AutoClearCacheOnExit
        {
            get => _autoClearCacheOnExit;
            set
            {
                if (SetProperty(ref _autoClearCacheOnExit, value))
                {
                    _settingsService.Settings.AutoClearCacheOnExit = value;
                    _ = _settingsService.SaveSettingsAsync(_settingsService.Settings);
                }
            }
        }

        public bool IsSystemThemeSelected => string.Equals(SelectedTheme, "System", StringComparison.OrdinalIgnoreCase);
        public bool IsLightThemeSelected => string.Equals(SelectedTheme, "Light", StringComparison.OrdinalIgnoreCase);
        public bool IsDarkThemeSelected => string.Equals(SelectedTheme, "Dark", StringComparison.OrdinalIgnoreCase);

        public string SelectedTheme
        {
            get => _selectedTheme;
            set
            {
                if (SetProperty(ref _selectedTheme, value))
                {
                    OnPropertyChanged(nameof(IsSystemThemeSelected));
                    OnPropertyChanged(nameof(IsLightThemeSelected));
                    OnPropertyChanged(nameof(IsDarkThemeSelected));

                    _settingsService.Settings.AppThemeMode = value;
                    _ = _settingsService.SaveSettingsAsync(_settingsService.Settings);
                    _settingsService.ApplyTheme(value);
                    _homeScreenService?.NotifyWidgetUpdate();
                }
            }
        }

        public int SelectedWidgetOpacity
        {
            get => _selectedWidgetOpacity;
            set
            {
                if (SetProperty(ref _selectedWidgetOpacity, value))
                {
                    _settingsService.Settings.WidgetOpacity = value;
                    _ = _settingsService.SaveSettingsAsync(_settingsService.Settings);
                    Preferences.Set("WidgetOpacity", value);
                    _homeScreenService?.NotifyWidgetUpdate();
                }
            }
        }

        public string CacheSize
        {
            get => _cacheSize;
            set => SetProperty(ref _cacheSize, value);
        }

        public string AppDataSize
        {
            get => _appDataSize;
            set => SetProperty(ref _appDataSize, value);
        }

        public string CookieCount
        {
            get => _cookieCount;
            set => SetProperty(ref _cookieCount, value);
        }

        public bool HasUpdateBadge
        {
            get => _hasUpdateBadge;
            set => SetProperty(ref _hasUpdateBadge, value);
        }

        public string NewVersionNumber
        {
            get => _newVersionNumber;
            set => SetProperty(ref _newVersionNumber, value);
        }

        public string UpdateStatusText
        {
            get => _updateStatusText;
            set => SetProperty(ref _updateStatusText, value);
        }

        public bool IsCheckingUpdate
        {
            get => _isCheckingUpdate;
            set => SetProperty(ref _isCheckingUpdate, value);
        }

        public bool IsSystemNotificationPermissionMissing => !_hasSystemNotificationPermission;

        public bool NotifyNewContent
        {
            get => _notifyNewContent && _hasSystemNotificationPermission;
            set
            {
                if (_isRequestingNotificationToggle)
                    return;

                if (!value)
                {
                    if (_notifyNewContent)
                    {
                        _notifyNewContent = false;
                        _settingsService.Settings.NotifyNewContent = false;
                        Preferences.Set(Constants.Keys.NotifyNewContent, false);
                        _ = _settingsService.SaveSettingsAsync(_settingsService.Settings);
                    }
                    OnPropertyChanged(nameof(NotifyNewContent));
                    return;
                }

                _ = EnableNotificationsWithPermissionAsync();
            }
        }

        public string CurrentAppVersion => $"نسخه {AppInfo.Current.VersionString}".ToPersianDigits();

        public string DownloadFolderDisplayName
        {
            get => _downloadFolderDisplayName;
            set => SetProperty(ref _downloadFolderDisplayName, value);
        }

        public bool IsCustomDownloadFolderSet
        {
            get => _isCustomDownloadFolderSet;
            set => SetProperty(ref _isCustomDownloadFolderSet, value);
        }

        public bool AskBeforeDownload
        {
            get => _askBeforeDownload;
            set
            {
                if (SetProperty(ref _askBeforeDownload, value))
                {
                    _settingsService.Settings.DontShowDownloadPromptAgain = !value;
                    _ = _settingsService.SaveSettingsAsync(_settingsService.Settings);
                }
            }
        }

        public ICommand SetThemeCommand { get; }
        public ICommand ClearCacheCommand { get; }
        public ICommand ClearAppDataCommand { get; }
        public ICommand ClearCookiesCommand { get; }
        public ICommand ResetUsageStatsCommand { get; }
        public ICommand ResetDefaultsCommand { get; }
        public ICommand CheckUpdateCommand { get; }
        public ICommand OpenUpdatesHistoryCommand { get; }
        public ICommand OpenHistoryCommand { get; }
        public ICommand ExportBackupCommand { get; }
        public ICommand ImportBackupCommand { get; }
        public ICommand CloudLoginCommand { get; }
        public ICommand OpenWebProfileCommand { get; }
        public ICommand CloudSyncNowCommand { get; }
        public ICommand CloudRestoreCommand { get; }
        public ICommand CloudSignOutCommand { get; }
        public ICommand OpenOnboardingCommand { get; }
        public ICommand ClearSettingsSearchCommand { get; }
        public ICommand BackCommand { get; }
        public ICommand ChangeDownloadFolderCommand { get; }
        public ICommand ResetDownloadFolderCommand { get; }
        public ICommand PinWidgetCommand { get; }
        public ICommand PinShortcutCommand { get; }
        public ICommand SendTestPostNotificationCommand { get; }
        public ICommand FixNotificationPermissionCommand { get; }

        public bool IsPinWidgetSupported => _homeScreenService?.IsPinWidgetSupported() ?? false;
        public bool IsPinShortcutSupported => _homeScreenService?.IsPinShortcutSupported() ?? false;
        public bool SupportsStoreRating => _storeRatingService?.SupportsStoreRating ?? false;
        public string RateButtonText => _storeRatingService?.RateButtonText ?? string.Empty;
        public string RateCardSubtitle => _storeRatingService?.RateCardSubtitle ?? string.Empty;
        public ICommand RateAppCommand { get; }

        public string CompanionAppButtonText => _companionAppService?.ActionButtonText ?? "دریافت و نصب";
        public string CompanionAppSubtitle => _companionAppService?.CardSubtitle ?? "رنگ‌یاب ۶۰ فریم، قطره‌چکان عکس، هارمونی و والپیپر رنگی";
        public string CompanionAppBadgeText => _companionAppService?.IsCompanionInstalled == true ? "نصب‌شده" : "رایگان";

        public string WallArtButtonText => _companionAppService?.WallArtActionButtonText ?? "دریافت و نصب";
        public string WallArtSubtitle => _companionAppService?.WallArtSubtitle ?? "دانلود والپیپرهای موبایل کپل‌آرت، والپیپر چرخشی خودکار و ساخت والپیپر رنگی و پالتی";
        public string WallArtBadgeText => _companionAppService?.IsWallArtInstalled == true ? "نصب‌شده" : "رایگان";
        public ICommand OpenWallArtCommand { get; }
        public bool ShowCompanionAppPromo
        {
            get => _showCompanionAppPromo;
            set
            {
                if (SetProperty(ref _showCompanionAppPromo, value) && _companionAppService != null)
                {
                    _ = _companionAppService.SetStartupPromoEnabledAsync(value);
                }
            }
        }
        public ICommand OpenCompanionAppCommand { get; }

        public bool IsCloudSignedIn => _cloudSyncService?.IsSignedIn ?? false;
        public bool IsGuestAccount => !IsCloudSignedIn;

        public string AccountInitial
        {
            get
            {
                var raw = (_cloudSyncService?.DisplayName ?? _cloudSyncService?.AccountLabel ?? string.Empty).Trim();
                return string.IsNullOrEmpty(raw) ? "ک" : raw[..1].ToUpperInvariant();
            }
        }

        public string AccountCardTitle
        {
            get
            {
                if (!IsCloudSignedIn)
                    return "حساب کاربری کپل‌آرت";

                var displayName = _cloudSyncService?.DisplayName?.Trim();
                return !string.IsNullOrWhiteSpace(displayName)
                    ? $"{displayName} عزیز"
                    : "حساب کاربری کپل‌آرت";
            }
        }

        public string AccountCardSubtitle
        {
            get
            {
                if (!IsCloudSignedIn)
                    return "برای همگام‌سازی ابری و دسترسی سریع به پروفایل وارد شوید";

                var rawAccount = _cloudSyncService?.AccountLabel?.Trim();
                if (string.IsNullOrWhiteSpace(rawAccount))
                    return "متصل به حساب کاربری کپل‌آرت";

                var prefix = rawAccount.Contains('@') ? "ایمیل ثبت شده" : "شماره ثبت شده";
                return $"{prefix}: \u2066{rawAccount}\u2069";
            }
        }

        public bool AutoCloudSyncEnabled
        {
            get => _cloudSyncService?.AutoSyncEnabled ?? false;
            set
            {
                if (_isSyncingUi || _cloudSyncService == null)
                    return;

                if (value && !_cloudSyncService.IsSignedIn)
                {
                    OnPropertyChanged(nameof(AutoCloudSyncEnabled));
                    RequestShowCloudLogin?.Invoke(this, EventArgs.Empty);
                    return;
                }

                _ = SetAutoCloudSyncAsync(value);
            }
        }

        public string CloudSyncSubtitle
        {
            get
            {
                if (_cloudSyncService == null || !_cloudSyncService.IsSignedIn)
                    return "برای همگام‌سازی خودکار با حساب کپل‌آرت وارد شوید";

                var displayName = _cloudSyncService.DisplayName?.Trim();
                var rawAccount = _cloudSyncService.AccountLabel?.Trim();

                var lines = new List<string>(3);
                if (!string.IsNullOrWhiteSpace(displayName))
                {
                    lines.Add($"{displayName} عزیز");
                    if (!string.IsNullOrWhiteSpace(rawAccount) &&
                        !string.Equals(rawAccount, displayName, StringComparison.Ordinal))
                    {
                        lines.Add($"\u2066{rawAccount}\u2069");
                    }
                }
                else
                {
                    lines.Add(string.IsNullOrWhiteSpace(rawAccount)
                        ? "حساب متصل"
                        : $"\u2066{rawAccount}\u2069");
                }

                if (_cloudSyncService.LastSyncUtc.HasValue)
                {
                    var dateText = PersianFormatHelper.FormatPersianDate(_cloudSyncService.LastSyncUtc.Value).ToPersianDigits();
                    lines.Add($"آخرین همگام‌سازی: {dateText}");
                }
                else
                {
                    lines.Add("آماده همگام‌سازی");
                }

                return string.Join("\n", lines);
            }
        }

        public event EventHandler? RequestShowCloudLogin;
        public event EventHandler<(UpdateInfo Info, List<UpdateRelease> Releases)>? RequestShowUpdatePopup;

        public SettingsViewModel(
            ISettingsService settingsService,
            IUsageTrackerService usageTrackerService,
            UpdateService updateService,
            ICustomAlertService customAlertService,
            IBackupService backupService,
            ICloudSyncService? cloudSyncService = null,
            IDownloadFolderPickerService? downloadFolderPickerService = null,
            IDownloadHistoryService? downloadHistoryService = null,
            IHomeScreenService? homeScreenService = null,
            INotificationPermissionService? notificationPermissionService = null,
            INewContentNotifier? newContentNotifier = null,
            IStoreRatingService? storeRatingService = null,
            ICompanionAppService? companionAppService = null)
        {
            _settingsService = settingsService;
            _downloadFolderPickerService = downloadFolderPickerService;
            _downloadHistoryService = downloadHistoryService;
            _usageTrackerService = usageTrackerService;
            _updateService = updateService;
            _customAlertService = customAlertService;
            _backupService = backupService;
            _cloudSyncService = cloudSyncService;
            _homeScreenService = homeScreenService;
            _notificationPermissionService = notificationPermissionService;
            _newContentNotifier = newContentNotifier;
            _storeRatingService = storeRatingService;
            _companionAppService = companionAppService;
            _showCompanionAppPromo = _settingsService.Settings.ShowCompanionAppPromo;

            _showLoadingOnNavigation = _settingsService.Settings.ShowLoadingOnNavigation;
            _openDashboardAtStartup = _settingsService.Settings.OpenDashboardAtStartup;
            _restoreLastPageAtStartup = _settingsService.Settings.RestoreLastPageAtStartup;
            _autoClearCacheOnExit = _settingsService.Settings.AutoClearCacheOnExit;
            _notifyNewContent = _settingsService.Settings.NotifyNewContent;
            _selectedTheme = _settingsService.Settings.AppThemeMode;
            _selectedWidgetOpacity = _settingsService.Settings.WidgetOpacity;

            SetThemeCommand = new Command<string>(theme =>
            {
                if (!string.IsNullOrEmpty(theme))
                    SelectedTheme = theme;
            });

            ClearCacheCommand = new Command(async () => await ClearCacheAsync());
            ClearAppDataCommand = new Command(async () => await ClearAppDataAsync());
            ClearCookiesCommand = new Command(async () => await ClearCookiesAsync());
            ResetUsageStatsCommand = new Command(async () => await ResetUsageStatsAsync());
            ResetDefaultsCommand = new Command(async () => await ResetDefaultsAsync());
            CheckUpdateCommand = new Command(async () => await CheckUpdateAsync());
            OpenUpdatesHistoryCommand = new Command(async () => await Shell.Current.GoToAsync("UpdatesHistoryPage"));
            OpenHistoryCommand = new Command(async () => await Shell.Current.GoToAsync("HistoryPage"));
            ExportBackupCommand = new Command(async () => await _backupService.ExportBackupAsync());
            ImportBackupCommand = new Command(async () =>
            {
                var success = await _backupService.ImportBackupAsync();
                if (success)
                {
                    SyncUiFromSettings();
                }
            });
            CloudLoginCommand = new Command(() => RequestShowCloudLogin?.Invoke(this, EventArgs.Empty));
            OpenWebProfileCommand = new Command(async () => await OnOpenWebProfileAsync());
            CloudSyncNowCommand = new Command(async () => await OnCloudSyncNowAsync());
            CloudRestoreCommand = new Command(async () => await OnCloudRestoreAsync());
            CloudSignOutCommand = new Command(async () => await OnCloudSignOutAsync());
            OpenOnboardingCommand = new Command(async () => await Shell.Current.GoToAsync("OnboardingPage"));
            ClearSettingsSearchCommand = new Command(ClearSettingsSearch);
            BackCommand = new Command(async () => await NavigationHelper.GoBackSafelyAsync());
            ChangeDownloadFolderCommand = new Command(async () => await ChangeDownloadFolderAsync());
            ResetDownloadFolderCommand = new Command(async () => await ResetDownloadFolderAsync());
            PinWidgetCommand = new Command(async () => await PinWidgetAsync());
            PinShortcutCommand = new Command(async () => await PinShortcutAsync());
            SendTestPostNotificationCommand = new Command(async () => await SendTestPostNotificationAsync());
            FixNotificationPermissionCommand = new Command(async () => await EnableNotificationsWithPermissionAsync());
            RateAppCommand = new Command(async () =>
            {
                if (_storeRatingService != null)
                    await _storeRatingService.ShowRatingDialogAndOpenStoreAsync();
            });
            OpenCompanionAppCommand = new Command(async () =>
            {
                if (_companionAppService != null)
                {
                    await _companionAppService.OpenOrPromptInstallAsync();
                    RefreshCompanionAppStatus();
                }
            });
            OpenWallArtCommand = new Command(async () =>
            {
                if (_companionAppService != null)
                {
                    await _companionAppService.OpenWallArtOrPromptInstallAsync();
                    RefreshCompanionAppStatus();
                }
            });

            if (_cloudSyncService != null)
            {
                var weakThis = new WeakReference<SettingsViewModel>(this);
                void OnCloudStateChanged(object? s, EventArgs _)
                {
                    if (weakThis.TryGetTarget(out var vm))
                    {
                        MainThread.BeginInvokeOnMainThread(vm.RefreshCloudSyncState);
                    }
                    else
                    {
                        cloudSyncService!.StateChanged -= OnCloudStateChanged;
                    }
                }
                _cloudSyncService.StateChanged += OnCloudStateChanged;
            }

            UpdateDownloadFolderState();
            RefreshStorageMetrics();
            RefreshCloudSyncState();
            _ = RefreshNotificationPermissionStateAsync();
            _ = CheckUpdateSilentlyAsync();
        }

        public void SyncUiFromSettings()
        {
            var s = _settingsService.Settings;
            _showLoadingOnNavigation = s.ShowLoadingOnNavigation;
            _openDashboardAtStartup = s.OpenDashboardAtStartup;
            _restoreLastPageAtStartup = s.RestoreLastPageAtStartup;
            _autoClearCacheOnExit = s.AutoClearCacheOnExit;
            _notifyNewContent = s.NotifyNewContent;
            _selectedTheme = s.AppThemeMode;
            _selectedWidgetOpacity = s.WidgetOpacity;
            _askBeforeDownload = !s.DontShowDownloadPromptAgain;
            _showCompanionAppPromo = s.ShowCompanionAppPromo;

            OnPropertyChanged(nameof(ShowLoadingOnNavigation));
            OnPropertyChanged(nameof(OpenDashboardAtStartup));
            OnPropertyChanged(nameof(RestoreLastPageAtStartup));
            OnPropertyChanged(nameof(AutoClearCacheOnExit));
            OnPropertyChanged(nameof(NotifyNewContent));
            OnPropertyChanged(nameof(SelectedTheme));
            OnPropertyChanged(nameof(IsSystemThemeSelected));
            OnPropertyChanged(nameof(IsLightThemeSelected));
            OnPropertyChanged(nameof(IsDarkThemeSelected));
            OnPropertyChanged(nameof(SelectedWidgetOpacity));
            OnPropertyChanged(nameof(AskBeforeDownload));
            OnPropertyChanged(nameof(ShowCompanionAppPromo));
            RefreshCompanionAppStatus();
            RefreshCloudSyncState();

            UpdateDownloadFolderState();
            RefreshStorageMetrics();
            _ = RefreshNotificationPermissionStateAsync();
        }

        public void RefreshCompanionAppStatus()
        {
            _showCompanionAppPromo = _settingsService.Settings.ShowCompanionAppPromo;
            OnPropertyChanged(nameof(ShowCompanionAppPromo));
            OnPropertyChanged(nameof(CompanionAppButtonText));
            OnPropertyChanged(nameof(CompanionAppSubtitle));
            OnPropertyChanged(nameof(CompanionAppBadgeText));
            OnPropertyChanged(nameof(WallArtButtonText));
            OnPropertyChanged(nameof(WallArtSubtitle));
            OnPropertyChanged(nameof(WallArtBadgeText));
        }

        public void RefreshCloudSyncState()
        {
            _isSyncingUi = true;
            try
            {
                OnPropertyChanged(nameof(IsCloudSignedIn));
                OnPropertyChanged(nameof(IsGuestAccount));
                OnPropertyChanged(nameof(AccountInitial));
                OnPropertyChanged(nameof(AccountCardTitle));
                OnPropertyChanged(nameof(AccountCardSubtitle));
                OnPropertyChanged(nameof(AutoCloudSyncEnabled));
                OnPropertyChanged(nameof(CloudSyncSubtitle));
            }
            finally
            {
                _isSyncingUi = false;
            }
        }

        public async Task HandleCloudLoginSucceededAsync(CloudVerifyResult result)
        {
            RefreshCloudSyncState();
            if (result.HasRemoteBackup)
            {
                string dateText = result.RemoteUpdatedAtUtc.HasValue
                    ? PersianFormatHelper.FormatPersianDate(result.RemoteUpdatedAtUtc.Value).ToPersianDigits()
                    : "نامشخص";

                string choice = await _customAlertService.ShowChoiceAsync(
                    "بکاپ ابری پیدا شد",
                    $"یک بکاپ ابری برای حساب شما (آخرین ذخیره: {dateText}) در کپل‌آرت وجود دارد.\n\nچگونه می‌خواهید ادامه دهید؟",
                    "ادغام هوشمند با اطلاعات فعلی",
                    "بازیابی کامل از ابر");

                if (string.Equals(choice, "primary", StringComparison.Ordinal))
                {
                    await ExecuteCloudRestoreAsync(overwrite: false);
                    return;
                }

                if (string.Equals(choice, "secondary", StringComparison.Ordinal))
                {
                    await ExecuteCloudRestoreAsync(overwrite: true);
                    return;
                }
            }

            await OnCloudSyncNowAsync();
        }

        private async Task SetAutoCloudSyncAsync(bool enabled)
        {
            if (_cloudSyncService == null) return;
            await _cloudSyncService.SetAutoSyncEnabledAsync(enabled);
            if (enabled)
            {
                await _cloudSyncService.SyncNowAsync(silent: true);
            }
            RefreshCloudSyncState();
        }

        private async Task OnCloudSyncNowAsync()
        {
            if (_isCloudSyncBusy || _cloudSyncService == null) return;
            if (!_cloudSyncService.IsSignedIn)
            {
                RequestShowCloudLogin?.Invoke(this, EventArgs.Empty);
                return;
            }

            _isCloudSyncBusy = true;
            try
            {
                var res = await _cloudSyncService.SyncNowAsync(silent: false);
                RefreshCloudSyncState();

                if (res.SessionExpired)
                {
                    RequestShowCloudLogin?.Invoke(this, EventArgs.Empty);
                    return;
                }

                if (res.Succeeded)
                {
                    await _customAlertService.ShowAlertAsync(
                        "همگام‌سازی موفق",
                        res.Unchanged ? "اطلاعات شما از قبل با ابر هماهنگ بود." : "پشتیبان ابری با موفقیت در حساب کپل‌آرت ذخیره شد.",
                        "بسیار عالی",
                        AlertType.Success);
                }
                else
                {
                    await _customAlertService.ShowAlertAsync("خطای همگام‌سازی", res.ErrorMessage ?? "ذخیره بکاپ ابری ناموفق بود.", "تأیید", AlertType.Error);
                }
            }
            finally
            {
                _isCloudSyncBusy = false;
            }
        }

        private async Task OnCloudRestoreAsync()
        {
            if (_isCloudSyncBusy || _cloudSyncService == null) return;
            if (!_cloudSyncService.IsSignedIn)
            {
                RequestShowCloudLogin?.Invoke(this, EventArgs.Empty);
                return;
            }

            string choice = await _customAlertService.ShowChoiceAsync(
                "بازیابی از ابر کپل‌آرت",
                "نحوه بازگردانی بکاپ ابری را انتخاب کنید:",
                "ادغام هوشمند",
                "جایگزینی کامل");

            if (string.IsNullOrEmpty(choice))
                return;

            await ExecuteCloudRestoreAsync(overwrite: string.Equals(choice, "secondary", StringComparison.Ordinal));
        }

        private async Task ExecuteCloudRestoreAsync(bool overwrite)
        {
            if (_cloudSyncService == null) return;
            _isCloudSyncBusy = true;
            try
            {
                var res = await _cloudSyncService.RestoreFromCloudAsync(overwrite);
                RefreshCloudSyncState();
                SyncUiFromSettings();

                if (res.SessionExpired)
                {
                    RequestShowCloudLogin?.Invoke(this, EventArgs.Empty);
                    return;
                }

                if (res.Succeeded)
                {
                    await _customAlertService.ShowAlertAsync(
                        "بازیابی موفق",
                        overwrite ? "تمام اطلاعات با موفقیت از ابر جایگزین شدند." : "اطلاعات ابری با موفقیت با داده‌های فعلی ادغام شدند.",
                        "بسیار عالی",
                        AlertType.Success);
                }
                else
                {
                    await _customAlertService.ShowAlertAsync("خطا در بازیابی", res.ErrorMessage ?? "بازیابی از ابر ناموفق بود.", "تأیید", AlertType.Error);
                }
            }
            finally
            {
                _isCloudSyncBusy = false;
            }
        }

        private async Task OnOpenWebProfileAsync()
        {
            if (_cloudSyncService == null || !_cloudSyncService.IsSignedIn)
            {
                RequestShowCloudLogin?.Invoke(this, EventArgs.Empty);
                return;
            }

            var uid = _cloudSyncService.UserId;
            var targetUrl = uid > 0
                ? $"{Constants.Urls.UserProfileBase}{uid}"
                : $"{Constants.Urls.Home}profile-edit";

            var parameters = new Dictionary<string, object>
            {
                { "targetUrl", targetUrl }
            };
            await Shell.Current.GoToAsync("BrowserPage", parameters);
        }

        private async Task OnCloudSignOutAsync()
        {
            if (_cloudSyncService == null) return;
            bool confirmed = await _customAlertService.ShowConfirmAsync(
                "خروج از حساب کاربری",
                "آیا مطمئن هستید که می‌خواهید از حساب کاربری خود خارج شوید؟ همگام‌سازی خودکار متوقف می‌شود اما اطلاعات محلی گوشی و بکاپ قبلی روی سرور دست‌نخورده باقی می‌مانند.",
                "بله، خروج",
                "انصراف",
                AlertType.Warning,
                isDestructive: true);

            if (!confirmed)
                return;

            await _cloudSyncService.SignOutAsync();
            RefreshCloudSyncState();
        }

        public void RefreshStorageMetrics()
        {
            Task.Run(async () =>
            {
                var cacheBytes = await _settingsService.GetCacheSizeBytesAsync();
                var dataBytes = await _settingsService.GetAppDataSizeBytesAsync();
                var cookies = _settingsService.GetCookieCount();

                MainThread.BeginInvokeOnMainThread(() =>
                {
                    CacheSize = PersianFormatHelper.FormatBytes(cacheBytes);
                    AppDataSize = PersianFormatHelper.FormatBytes(dataBytes);
                    CookieCount = $"{cookies} کوکی".ToPersianDigits();
                });
            });
        }

    }
}
