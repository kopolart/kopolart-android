using Android.App.Job;
using Android.Content;
using KopolArt.Mobile.Models;
using KopolArt.Mobile.Services;

namespace KopolArt.Mobile.Platforms.Android.Services;

public static class WallpaperRotationScheduler
{
    public const int JobId = 2002;

    public static void SyncSchedule(Context context, WallpaperPlaylistConfig config)
    {
        if (config == null || !config.IsEnabled || config.Entries.Count == 0)
        {
            Cancel(context);
            return;
        }

        try
        {
            var jobScheduler = (JobScheduler?)context.GetSystemService(Context.JobSchedulerService);
            if (jobScheduler == null) return;

            long intervalMillis = (long)TimeSpan.FromHours(Math.Min((int)config.Interval * 24, 24)).TotalMilliseconds;
            var componentName = new ComponentName(context, Java.Lang.Class.FromType(typeof(WallpaperRotationJobService)));

#pragma warning disable CS8602
            var jobInfo = new JobInfo.Builder(JobId, componentName)
                .SetPeriodic(intervalMillis)
                .SetRequiredNetworkType(NetworkType.None)
                .SetPersisted(true)
                .Build();
#pragma warning restore CS8602

            if (jobInfo != null)
            {
                jobScheduler.Schedule(jobInfo);
            }
        }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine($"[WallpaperRotationScheduler] SyncSchedule error: {ex.Message}");
        }
    }

    public static void SyncScheduleFromDisk(Context context)
    {
        _ = Task.Run(async () =>
        {
            try
            {
                var wallpaperService = IPlatformApplication.Current?.Services.GetService<IWallpaperService>()
                    ?? new AndroidWallpaperService();
                var playlistService = IPlatformApplication.Current?.Services.GetService<IWallpaperPlaylistService>()
                    ?? new WallpaperPlaylistService(wallpaperService);

                var config = await playlistService.GetConfigAsync().ConfigureAwait(false);
                SyncSchedule(context, config);
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"[WallpaperRotationScheduler] SyncScheduleFromDisk error: {ex.Message}");
            }
        });
    }

    public static void Cancel(Context context)
    {
        try
        {
            var jobScheduler = (JobScheduler?)context.GetSystemService(Context.JobSchedulerService);
            jobScheduler?.Cancel(JobId);
        }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine($"[WallpaperRotationScheduler] Cancel error: {ex.Message}");
        }
    }
}
