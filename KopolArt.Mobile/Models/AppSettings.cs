namespace KopolArt.Mobile.Models
{
    public class AppSettings
    {
        public bool ShowLoadingOnNavigation { get; set; } = true;
        public bool OpenDashboardAtStartup { get; set; } = true;
        public bool RestoreLastPageAtStartup { get; set; } = false;
        public bool AutoClearCacheOnExit { get; set; } = false;
        public string AppThemeMode { get; set; } = "System"; // "System", "Dark", "Light"
        public string LastVisitedUrl { get; set; } = Constants.Urls.Home;
        public string LastRunAppVersion { get; set; } = string.Empty;
        public bool HasCompletedOnboarding { get; set; } = false;
        public string? CustomDownloadFolderUri { get; set; }
        public string? CustomDownloadFolderName { get; set; }
        public bool DontShowDownloadPromptAgain { get; set; } = false;
        public int WidgetOpacity { get; set; } = 100;
        public bool NotifyNewContent { get; set; } = true;
        public bool HasHandledStoreRatingPrompt { get; set; } = false;
        public int AppLaunchCount { get; set; } = 0;
        public bool ShowCompanionAppPromo { get; set; } = true;
        public DateTime? CompanionAppPromoFirstSeenUtc { get; set; }
        public DateTime? CompanionAppPromoLastShownUtc { get; set; }
        public bool AutoCloudSyncEnabled { get; set; }
        public string? CloudAccountLabel { get; set; }
        public int CloudUserId { get; set; }
        public string? CloudDisplayName { get; set; }
        public DateTime? LastCloudSyncUtc { get; set; }
        public string? LastCloudSyncHash { get; set; }
    }
}
