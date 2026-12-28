using KopolArt.Mobile.Models;
using KopolArt.Mobile.Services;

namespace KopolArt.Mobile.Helpers;

public static class SsoHandoffHelper
{
    public static bool IsValidTicketFormat(string? ticket)
    {
        if (string.IsNullOrWhiteSpace(ticket))
            return false;

        var trimmed = ticket.Trim();
        if (trimmed.Length is < 32 or > 128)
            return false;

        for (int i = 0; i < trimmed.Length; i++)
        {
            char c = trimmed[i];
            bool ok = (c >= 'A' && c <= 'Z') ||
                      (c >= 'a' && c <= 'z') ||
                      (c >= '0' && c <= '9') ||
                      c == '-' || c == '_';
            if (!ok)
                return false;
        }

        return true;
    }

    public static bool IsTransientAuthUrl(string? url)
    {
        if (string.IsNullOrWhiteSpace(url) || !Uri.TryCreate(url, UriKind.Absolute, out var uri))
            return false;

        return NavigationHelper.IsKopolArtDomain(uri) &&
               uri.AbsolutePath.StartsWith("/auth/app-sso", StringComparison.OrdinalIgnoreCase);
    }

    public static string BuildSsoEntryUrl(string ticket, string targetUrl)
    {
        string returnUrl = "/";
        if (!string.IsNullOrWhiteSpace(targetUrl) &&
            Uri.TryCreate(targetUrl, UriKind.Absolute, out var uri) &&
            NavigationHelper.IsKopolArtDomain(uri) &&
            string.Equals(uri.Scheme, Uri.UriSchemeHttps, StringComparison.OrdinalIgnoreCase))
        {
            var pq = uri.PathAndQuery;
            if (!pq.StartsWith("/auth/app-sso", StringComparison.OrdinalIgnoreCase) &&
                !pq.StartsWith("/logoff", StringComparison.OrdinalIgnoreCase))
            {
                returnUrl = pq;
            }
        }

        return $"{Constants.Urls.AppSsoEntry}?ticket={Uri.EscapeDataString(ticket)}&returnUrl={Uri.EscapeDataString(returnUrl)}";
    }

    public static async Task<string> ResolveIncomingSsoUrlAsync(
        PendingSsoDeepLink handoff,
        ICloudSyncService? cloudSyncService,
        IUserService? userService,
        ICustomAlertService? alertService)
    {
        if (cloudSyncService != null)
        {
            await cloudSyncService.InitializeAsync().ConfigureAwait(false);
        }

        int activeCloudUserId = cloudSyncService?.IsSignedIn == true ? cloudSyncService.UserId : 0;
        int activeWebUserId = (int)(userService?.GetCurrentUser()?.UserId ?? 0);
        int currentUserId = activeCloudUserId > 0 ? activeCloudUserId : activeWebUserId;

        if (!IsValidTicketFormat(handoff.Ticket))
            return handoff.Url;

        // Same user or no active account on KopolArt: seamlessly apply SSO ticket
        if (currentUserId <= 0 || handoff.ExpectedUserId <= 0 || currentUserId == handoff.ExpectedUserId)
        {
            return BuildSsoEntryUrl(handoff.Ticket, handoff.Url);
        }

        // Different account active in KopolArt: ask confirmation before switching
        bool switchAccount = false;
        if (alertService != null)
        {
            switchAccount = await alertService.ShowConfirmAsync(
                "تغییر حساب کاربری",
                "حساب فعال فعلی در کپل‌آرت با حساب رنگ‌آرت متفاوت است. آیا مایلید به حساب رنگ‌آرت تغییر دهید و این صفحه را با آن باز کنید؟",
                "بله، تغییر حساب",
                "خیر، حفظ حساب فعلی",
                AlertType.Question);
        }

        if (!switchAccount)
        {
            return handoff.Url;
        }

        if (cloudSyncService != null)
        {
            await cloudSyncService.SignOutAsync(clearWebViewCookies: true);
        }

        return BuildSsoEntryUrl(handoff.Ticket, handoff.Url);
    }
}
