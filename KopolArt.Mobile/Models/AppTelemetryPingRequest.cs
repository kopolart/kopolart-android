namespace KopolArt.Mobile.Models;

public sealed class AppTelemetryPingRequest
{
    public string AppKey { get; set; } = string.Empty;
    public Guid InstallId { get; set; }
    public string AppVersion { get; set; } = string.Empty;
    public string Channel { get; set; } = string.Empty;
    public string OsVersion { get; set; } = string.Empty;
    public string? DeviceBrand { get; set; }
    public string? DeviceModel { get; set; }
}
