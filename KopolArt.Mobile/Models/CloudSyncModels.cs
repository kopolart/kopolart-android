namespace KopolArt.Mobile.Models;

public sealed class AppAuthOtpRequest
{
    public string Contact { get; set; } = string.Empty;
}

public sealed class AppAuthRegisterRequest
{
    public string Name { get; set; } = string.Empty;
    public string Email { get; set; } = string.Empty;
    public string? PhoneNumber { get; set; }
    public bool AcceptTerms { get; set; }
}

public sealed class AppAuthOtpResponse
{
    public string Status { get; set; } = string.Empty;
    public string? MaskedContact { get; set; }
    public int RemainingSeconds { get; set; }
    public string? Message { get; set; }
}

public sealed class AppAuthVerifyRequest
{
    public string Contact { get; set; } = string.Empty;
    public string Code { get; set; } = string.Empty;
    public string AppKey { get; set; } = "kopolart-android";
    public string? DeviceName { get; set; }
}

public sealed class AppAuthVerifyResponse
{
    public string AccessToken { get; set; } = string.Empty;
    public DateTime ExpiresAtUtc { get; set; }
    public int UserId { get; set; }
    public string DisplayName { get; set; } = string.Empty;
    public string MaskedContact { get; set; } = string.Empty;
}

public sealed class AppSyncMetaResponse
{
    public bool Exists { get; set; }
    public int SchemaVersion { get; set; }
    public string? AppVersion { get; set; }
    public string? PayloadHash { get; set; }
    public long SizeBytes { get; set; }
    public DateTime? UpdatedAtUtc { get; set; }
}

public sealed class AppSyncUploadRequest
{
    public int SchemaVersion { get; set; } = 1;
    public string AppVersion { get; set; } = "1.0.0";
    public string PayloadJson { get; set; } = string.Empty;
}

public sealed class AppSyncUploadResponse
{
    public string PayloadHash { get; set; } = string.Empty;
    public DateTime UpdatedAtUtc { get; set; }
    public long SizeBytes { get; set; }
    public bool Unchanged { get; set; }
}

public sealed class AppSyncDownloadResponse
{
    public int SchemaVersion { get; set; }
    public string AppVersion { get; set; } = string.Empty;
    public string PayloadHash { get; set; } = string.Empty;
    public DateTime UpdatedAtUtc { get; set; }
    public string PayloadJson { get; set; } = string.Empty;
}

public sealed class AppSyncErrorResponse
{
    public string? Message { get; set; }
}

public sealed class AppWebSsoTicketRequest
{
    public string? ReturnUrl { get; set; } = "/";
}

public sealed class AppWebSsoTicketResponse
{
    public string Ticket { get; set; } = string.Empty;
    public string SsoUrl { get; set; } = string.Empty;
    public string ReturnUrl { get; set; } = "/";
    public int ExpiresInSeconds { get; set; }
    public int UserId { get; set; }
}

public sealed class AppAuthAdoptWebSessionRequest
{
    public string AppKey { get; set; } = "kopolart-android";
    public string? DeviceName { get; set; }
}

public sealed record PendingSsoDeepLink(
    string Url,
    string Ticket,
    int ExpectedUserId,
    string? SourceApp);
