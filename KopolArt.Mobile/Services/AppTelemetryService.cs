using System.Text;
using System.Text.Json;
using KopolArt.Mobile.Models;

namespace KopolArt.Mobile.Services;

public interface IAppTelemetryService
{
    Task SendDailyPingAsync();
}

/// <summary>
/// Sends a lightweight, anonymous daily foreground heartbeat (max once per 24h or on app upgrade).
/// Uses a random local Guid (no hardware ID, email, phone, or user data).
/// </summary>
public sealed class AppTelemetryService : IAppTelemetryService
{
    private const string AppKey = "kopolart-android";
    private const string InstallIdKey = "kopolart_telemetry_install_id";
    private const string LastPingUtcKey = "kopolart_telemetry_last_ping_utc";
    private const string LastPingVersionKey = "kopolart_telemetry_last_ping_ver";
    private static readonly HttpClient Http = new() { Timeout = TimeSpan.FromSeconds(10) };

    public Task SendDailyPingAsync() => Task.Run(async () =>
    {
        try
        {
            await Task.Delay(3000).ConfigureAwait(false);
            if (Connectivity.Current.NetworkAccess != NetworkAccess.Internet)
                return;

            var version = AppInfo.Current.VersionString;
            var now = DateTime.UtcNow;

            var lastVersion = Preferences.Get(LastPingVersionKey, string.Empty);
            var lastTicks = Preferences.Get(LastPingUtcKey, 0L);
            if (string.Equals(lastVersion, version, StringComparison.Ordinal) &&
                lastTicks > 0 &&
                (now - new DateTime(lastTicks, DateTimeKind.Utc)).TotalHours < 24)
            {
                return;
            }

            var installId = GetOrCreateInstallId();
            var payload = new AppTelemetryPingRequest
            {
                AppKey = AppKey,
                InstallId = installId,
                AppVersion = version,
                Channel = ResolveChannel(),
                OsVersion = $"Android {DeviceInfo.Current.Version.Major}",
                DeviceBrand = DeviceInfo.Current.Manufacturer?.Trim(),
                DeviceModel = DeviceInfo.Current.Model?.Trim()
            };

            var json = JsonSerializer.Serialize(payload, AppJsonContext.Default.AppTelemetryPingRequest);
            using var content = new StringContent(json, Encoding.UTF8, "application/json");
            using var resp = await Http.PostAsync(Constants.Urls.AppTelemetryPing, content).ConfigureAwait(false);
            if (resp.IsSuccessStatusCode)
            {
                Preferences.Set(LastPingUtcKey, now.Ticks);
                Preferences.Set(LastPingVersionKey, version);
            }
        }
        catch
        {
            // Silent best-effort telemetry
        }
    });

    private static Guid GetOrCreateInstallId()
    {
        var raw = Preferences.Get(InstallIdKey, string.Empty);
        if (Guid.TryParse(raw, out var id) && id != Guid.Empty)
            return id;

        id = Guid.NewGuid();
        Preferences.Set(InstallIdKey, id.ToString("D"));
        return id;
    }

    private static string ResolveChannel() =>
#if BAZAAR_BUILD
        "Bazaar";
#elif MYKET_BUILD
        "Myket";
#else
        "Direct";
#endif
}
