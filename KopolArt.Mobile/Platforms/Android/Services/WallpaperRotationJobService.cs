using Android.App;
using Android.App.Job;
using KopolArt.Mobile.Services;

namespace KopolArt.Mobile.Platforms.Android.Services;

[Service(
    Name = "ir.kopolart.app.services.WallpaperRotationJobService",
    Permission = "android.permission.BIND_JOB_SERVICE",
    Exported = false)]
public class WallpaperRotationJobService : JobService
{
    private CancellationTokenSource? _cts;

    public override bool OnStartJob(JobParameters? @params)
    {
        _cts?.Cancel();
        _cts?.Dispose();
        _cts = new CancellationTokenSource();
        var token = _cts.Token;

        _ = Task.Run(async () =>
        {
            bool needsReschedule = false;
            try
            {
                if (token.IsCancellationRequested) return;

                var wallpaperService = IPlatformApplication.Current?.Services.GetService<IWallpaperService>()
                    ?? new AndroidWallpaperService();
                var playlistService = IPlatformApplication.Current?.Services.GetService<IWallpaperPlaylistService>()
                    ?? new WallpaperPlaylistService(wallpaperService);

                var config = await playlistService.GetConfigAsync().ConfigureAwait(false);
                if (!config.IsEnabled || config.Entries.Count == 0)
                {
                    WallpaperRotationScheduler.Cancel(this);
                    return;
                }

                await playlistService.RotateNowAsync(respectInterval: true).ConfigureAwait(false);
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"[WallpaperRotationJobService] Error: {ex.Message}");
                needsReschedule = true;
            }
            finally
            {
                try { JobFinished(@params, needsReschedule); } catch { }
            }
        }, token);

        return true;
    }

    public override bool OnStopJob(JobParameters? @params)
    {
        _cts?.Cancel();
        return true;
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            _cts?.Dispose();
        }
        base.Dispose(disposing);
    }
}
