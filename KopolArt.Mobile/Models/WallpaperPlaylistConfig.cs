namespace KopolArt.Mobile.Models;

public class WallpaperPlaylistConfig
{
    public bool IsEnabled { get; set; } = false;
    public WallpaperRotationInterval Interval { get; set; } = WallpaperRotationInterval.Daily;
    public bool Shuffle { get; set; } = false;
    public WallpaperTarget Target { get; set; } = WallpaperTarget.Both;
    public int CurrentIndex { get; set; } = -1;
    public DateTime? LastRotatedUtc { get; set; }
    public List<WallpaperPlaylistEntry> Entries { get; set; } = new();
}
