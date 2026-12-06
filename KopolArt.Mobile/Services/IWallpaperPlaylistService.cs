using KopolArt.Mobile.Models;

namespace KopolArt.Mobile.Services;

public interface IWallpaperPlaylistService
{
    Task<WallpaperPlaylistConfig> GetConfigAsync();
    Task SaveConfigAsync(WallpaperPlaylistConfig config);
    Task<bool> AddEntryAsync(string fileName, string localPath);
    Task<bool> RemoveEntryAsync(string idOrPath);
    Task<bool> ContainsPathAsync(string localPath);
    Task MoveEntryAsync(string id, int direction);
    Task ClearAsync();
    Task<WallpaperSetResult> RotateNowAsync(bool respectInterval = false);
    Task ImportConfigAsync(WallpaperPlaylistConfig incoming, bool overwrite);
}
