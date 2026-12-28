namespace KopolArt.Mobile.Services;

public sealed record CloudOtpRequestResult(
    bool Succeeded,
    string? Status,
    string? MaskedContact,
    int RemainingSeconds,
    string? Message);

public sealed record CloudVerifyResult(
    bool Succeeded,
    bool HasRemoteBackup,
    DateTime? RemoteUpdatedAtUtc,
    string? AccountLabel,
    string? ErrorMessage);

public sealed record CloudSyncActionResult(
    bool Succeeded,
    bool Unchanged,
    bool SessionExpired,
    string? ErrorMessage);

public interface ICloudSyncService
{
    bool IsSignedIn { get; }
    bool AutoSyncEnabled { get; }
    string? AccountLabel { get; }
    int UserId { get; }
    string? DisplayName { get; }
    DateTime? LastSyncUtc { get; }

    event EventHandler? StateChanged;

    Task InitializeAsync();
    Task<CloudOtpRequestResult> RequestOtpAsync(string contact);
    Task<CloudOtpRequestResult> RegisterAsync(string name, string email, string? phoneNumber, bool acceptTerms);
    Task<CloudVerifyResult> VerifyOtpAsync(string contact, string code);
    Task SetAutoSyncEnabledAsync(bool enabled);
    Task<CloudSyncActionResult> SyncNowAsync(bool silent = false);
    Task<CloudSyncActionResult> RestoreFromCloudAsync(bool overwrite);
    Task<(bool Exists, DateTime? UpdatedAtUtc, long SizeBytes, string? ErrorMessage)> CheckRemoteMetaAsync();
    Task<string?> RequestWebSsoUrlAsync(string? targetUrl);
    Task<bool> TryAdoptWebSessionAsync(int observedWebUserId);
    Task SignOutAsync();
    Task SignOutAsync(bool clearWebViewCookies);
    bool ShouldAttemptAutoWebSso(int currentWebUserId);
    void MarkAutoWebSsoAttempted(int userId);
    void ScheduleAutoSync();
    bool ShouldShowLoginNudge(int launchCount);
    void MarkLoginNudgeShown();
    void DismissLoginNudgePermanently();
}
