using Android.Content;
using Android.Content.PM;
using Android.Provider;
using AndroidX.Core.App;
using AndroidX.Core.Content;
using KopolArt.Mobile.Services;

namespace KopolArt.Mobile.Platforms.Android.Services
{
    public class AndroidNotificationPermissionService : INotificationPermissionService
    {
        public Task<bool> IsNotificationPermissionGrantedAsync()
        {
            var context = global::Android.App.Application.Context;
            bool areEnabled = NotificationManagerCompat.From(context)?.AreNotificationsEnabled() ?? true;

            if (!OperatingSystem.IsAndroidVersionAtLeast(33))
            {
                return Task.FromResult(areEnabled);
            }

            var granted = ContextCompat.CheckSelfPermission(
                context,
                global::Android.Manifest.Permission.PostNotifications) == Permission.Granted;

            return Task.FromResult(granted && areEnabled);
        }

        public Task<bool> RequestNotificationPermissionAsync()
        {
            var context = global::Android.App.Application.Context;

            if (!OperatingSystem.IsAndroidVersionAtLeast(33))
            {
                return Task.FromResult(NotificationManagerCompat.From(context)?.AreNotificationsEnabled() ?? true);
            }

            var tcs = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);

            MainThread.BeginInvokeOnMainThread(() =>
            {
                MainActivity.RequestNotificationPermission(granted =>
                {
                    bool enabled = granted && (NotificationManagerCompat.From(context)?.AreNotificationsEnabled() ?? true);
                    tcs.TrySetResult(enabled);
                });
            });

            return tcs.Task;
        }

        public bool OpenNotificationSettings()
        {
            var context = global::Android.App.Application.Context;
            var packageName = context.PackageName;
            if (string.IsNullOrWhiteSpace(packageName))
                return false;

            if (OperatingSystem.IsAndroidVersionAtLeast(26) && !string.IsNullOrEmpty(Settings.ActionAppNotificationSettings))
            {
                var notifIntent = new Intent(Settings.ActionAppNotificationSettings);
                if (!string.IsNullOrEmpty(Settings.ExtraAppPackage))
                {
                    notifIntent.PutExtra(Settings.ExtraAppPackage, packageName);
                }
                notifIntent.AddFlags(ActivityFlags.NewTask);
                if (TryStartActivity(context, notifIntent))
                    return true;
            }

            var detailsIntent = new Intent(
                Settings.ActionApplicationDetailsSettings,
                global::Android.Net.Uri.Parse($"package:{packageName}"));
            detailsIntent.AddFlags(ActivityFlags.NewTask);
            return TryStartActivity(context, detailsIntent);
        }

        private static bool TryStartActivity(Context context, Intent intent)
        {
            try
            {
                if (Platform.CurrentActivity != null)
                    Platform.CurrentActivity.StartActivity(intent);
                else
                    context.StartActivity(intent);
                return true;
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"[AndroidNotificationPermissionService] Could not open settings: {ex.Message}");
                return false;
            }
        }
    }
}
