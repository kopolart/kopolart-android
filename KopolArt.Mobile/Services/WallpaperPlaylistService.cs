using System.Text.Json;
using KopolArt.Mobile.Helpers;
using KopolArt.Mobile.Models;

namespace KopolArt.Mobile.Services;

public sealed class WallpaperPlaylistService : IWallpaperPlaylistService
{
    private static readonly string ConfigFilePath = Path.Combine(FileSystem.AppDataDirectory, "wallpaper_playlist.json");
    private readonly IWallpaperService _wallpaperService;
    private readonly SemaphoreSlim _semaphore = new(1, 1);
    private WallpaperPlaylistConfig? _cached;

    public WallpaperPlaylistService(IWallpaperService wallpaperService)
    {
        _wallpaperService = wallpaperService;
    }

    public async Task<WallpaperPlaylistConfig> GetConfigAsync()
    {
        await _semaphore.WaitAsync().ConfigureAwait(false);
        try
        {
            return await LoadInternalAsync().ConfigureAwait(false);
        }
        finally
        {
            _semaphore.Release();
        }
    }

    public async Task SaveConfigAsync(WallpaperPlaylistConfig config)
    {
        await _semaphore.WaitAsync().ConfigureAwait(false);
        try
        {
            _cached = config ?? new WallpaperPlaylistConfig();
            await SaveInternalAsync(_cached).ConfigureAwait(false);
        }
        finally
        {
            _semaphore.Release();
        }
    }

    public async Task<bool> AddEntryAsync(string fileName, string localPath)
    {
        if (string.IsNullOrWhiteSpace(localPath)) return false;

        await _semaphore.WaitAsync().ConfigureAwait(false);
        try
        {
            var config = await LoadInternalAsync().ConfigureAwait(false);
            if (config.Entries.Any(e => string.Equals(e.LocalFilePath, localPath, StringComparison.OrdinalIgnoreCase)))
            {
                return false;
            }

            config.Entries.Add(new WallpaperPlaylistEntry
            {
                Id = Guid.NewGuid().ToString("N"),
                FileName = string.IsNullOrWhiteSpace(fileName) ? Path.GetFileName(localPath) : fileName,
                LocalFilePath = localPath,
                AddedAtUtc = DateTime.UtcNow
            });

            await SaveInternalAsync(config).ConfigureAwait(false);
            return true;
        }
        finally
        {
            _semaphore.Release();
        }
    }

    public async Task<bool> RemoveEntryAsync(string idOrPath)
    {
        if (string.IsNullOrWhiteSpace(idOrPath)) return false;

        await _semaphore.WaitAsync().ConfigureAwait(false);
        try
        {
            var config = await LoadInternalAsync().ConfigureAwait(false);
            int removed = config.Entries.RemoveAll(e =>
                string.Equals(e.Id, idOrPath, StringComparison.OrdinalIgnoreCase) ||
                string.Equals(e.LocalFilePath, idOrPath, StringComparison.OrdinalIgnoreCase));

            if (removed == 0) return false;

            if (config.CurrentIndex >= config.Entries.Count)
            {
                config.CurrentIndex = config.Entries.Count - 1;
            }

            await SaveInternalAsync(config).ConfigureAwait(false);
            return true;
        }
        finally
        {
            _semaphore.Release();
        }
    }

    public async Task<bool> ContainsPathAsync(string localPath)
    {
        if (string.IsNullOrWhiteSpace(localPath)) return false;

        await _semaphore.WaitAsync().ConfigureAwait(false);
        try
        {
            var config = await LoadInternalAsync().ConfigureAwait(false);
            return config.Entries.Any(e => string.Equals(e.LocalFilePath, localPath, StringComparison.OrdinalIgnoreCase));
        }
        finally
        {
            _semaphore.Release();
        }
    }

    public async Task MoveEntryAsync(string id, int direction)
    {
        if (string.IsNullOrWhiteSpace(id) || direction == 0) return;

        await _semaphore.WaitAsync().ConfigureAwait(false);
        try
        {
            var config = await LoadInternalAsync().ConfigureAwait(false);
            int idx = config.Entries.FindIndex(e => string.Equals(e.Id, id, StringComparison.OrdinalIgnoreCase));
            if (idx < 0) return;

            int newIdx = Math.Clamp(idx + (direction < 0 ? -1 : 1), 0, config.Entries.Count - 1);
            if (newIdx == idx) return;

            var item = config.Entries[idx];
            config.Entries.RemoveAt(idx);
            config.Entries.Insert(newIdx, item);
            await SaveInternalAsync(config).ConfigureAwait(false);
        }
        finally
        {
            _semaphore.Release();
        }
    }

    public async Task ClearAsync()
    {
        await _semaphore.WaitAsync().ConfigureAwait(false);
        try
        {
            var config = await LoadInternalAsync().ConfigureAwait(false);
            config.Entries.Clear();
            config.CurrentIndex = -1;
            await SaveInternalAsync(config).ConfigureAwait(false);
        }
        finally
        {
            _semaphore.Release();
        }
    }

    public async Task<WallpaperSetResult> RotateNowAsync(bool respectInterval = false)
    {
        await _semaphore.WaitAsync().ConfigureAwait(false);
        try
        {
            var config = await LoadInternalAsync().ConfigureAwait(false);

            if (respectInterval)
            {
                if (!config.IsEnabled)
                    return new WallpaperSetResult { Status = WallpaperSetStatus.Unknown };

                if (config.LastRotatedUtc.HasValue)
                {
                    double requiredHours = Math.Max(1, (int)config.Interval * 24 - 1);
                    if ((DateTime.UtcNow - config.LastRotatedUtc.Value).TotalHours < requiredHours)
                    {
                        return new WallpaperSetResult { Status = WallpaperSetStatus.Unknown };
                    }
                }
            }

            // Prune missing files/URIs
            var validEntries = new List<WallpaperPlaylistEntry>();
            foreach (var entry in config.Entries)
            {
                if (await IsEntryReadableAsync(entry.LocalFilePath).ConfigureAwait(false))
                {
                    validEntries.Add(entry);
                }
            }

            if (validEntries.Count != config.Entries.Count)
            {
                config.Entries = validEntries;
            }

            if (config.Entries.Count == 0)
            {
                config.CurrentIndex = -1;
                await SaveInternalAsync(config).ConfigureAwait(false);
                return new WallpaperSetResult { Status = WallpaperSetStatus.FileMissing };
            }

            int nextIndex;
            if (config.Shuffle && config.Entries.Count > 1)
            {
                do
                {
                    nextIndex = Random.Shared.Next(0, config.Entries.Count);
                } while (nextIndex == config.CurrentIndex);
            }
            else
            {
                nextIndex = (config.CurrentIndex + 1) % config.Entries.Count;
            }

            var selected = config.Entries[nextIndex];
            var result = await _wallpaperService.SetAsync(selected.LocalFilePath, WallpaperCrop.Full, config.Target)
                .ConfigureAwait(false);

            if (result.Status is WallpaperSetStatus.Success or WallpaperSetStatus.HomeScreenOnly)
            {
                config.CurrentIndex = nextIndex;
                config.LastRotatedUtc = DateTime.UtcNow;
                await SaveInternalAsync(config).ConfigureAwait(false);
            }

            return result;
        }
        finally
        {
            _semaphore.Release();
        }
    }

    public async Task ImportConfigAsync(WallpaperPlaylistConfig incoming, bool overwrite)
    {
        if (incoming == null) return;

        await _semaphore.WaitAsync().ConfigureAwait(false);
        try
        {
            var config = await LoadInternalAsync().ConfigureAwait(false);
            var validIncoming = new List<WallpaperPlaylistEntry>();
            foreach (var entry in incoming.Entries ?? [])
            {
                if (!string.IsNullOrWhiteSpace(entry.LocalFilePath) &&
                    await IsEntryReadableAsync(entry.LocalFilePath).ConfigureAwait(false))
                {
                    validIncoming.Add(entry);
                }
            }

            if (overwrite)
            {
                config.IsEnabled = incoming.IsEnabled;
                config.Interval = incoming.Interval;
                config.Shuffle = incoming.Shuffle;
                config.Target = incoming.Target;
                config.LastRotatedUtc = incoming.LastRotatedUtc;
                config.Entries = validIncoming;
                config.CurrentIndex = validIncoming.Count > 0
                    ? Math.Clamp(incoming.CurrentIndex, -1, validIncoming.Count - 1)
                    : -1;
            }
            else
            {
                foreach (var entry in validIncoming)
                {
                    if (!config.Entries.Any(e => string.Equals(e.LocalFilePath, entry.LocalFilePath, StringComparison.OrdinalIgnoreCase)))
                    {
                        config.Entries.Add(entry);
                    }
                }
            }

            await SaveInternalAsync(config).ConfigureAwait(false);
        }
        finally
        {
            _semaphore.Release();
        }
    }

    private async Task<bool> IsEntryReadableAsync(string pathOrUri)
    {
        if (string.IsNullOrWhiteSpace(pathOrUri)) return false;
        if (!pathOrUri.StartsWith("content://", StringComparison.OrdinalIgnoreCase) &&
            !pathOrUri.StartsWith("file://", StringComparison.OrdinalIgnoreCase))
        {
            return File.Exists(pathOrUri);
        }

        var info = await _wallpaperService.InspectAsync(pathOrUri).ConfigureAwait(false);
        return info != null;
    }

    private async Task<WallpaperPlaylistConfig> LoadInternalAsync()
    {
        if (_cached != null) return _cached;

        var loaded = await AtomicJsonStore.ReadJsonWithBackupFallbackAsync(
            ConfigFilePath,
            AppJsonContext.Default.WallpaperPlaylistConfig).ConfigureAwait(false);

        _cached = loaded ?? new WallpaperPlaylistConfig();
        _cached.Entries ??= new List<WallpaperPlaylistEntry>();
        return _cached;
    }

    private static async Task SaveInternalAsync(WallpaperPlaylistConfig config)
    {
        var json = JsonSerializer.Serialize(config, AppJsonContext.Default.WallpaperPlaylistConfig);
        await AtomicJsonStore.WriteAtomicAsync(ConfigFilePath, json).ConfigureAwait(false);
    }
}
