using Android.Content;
using KopolArt.Mobile.Models;

namespace KopolArt.Mobile.Platforms.Android
{
    /// <summary>
    /// Opens this app's page or review screen in the active distribution store client
    /// (Cafe Bazaar or Myket) via deep link, falling back to the store web URL.
    /// </summary>
    internal static class AndroidStorePageLauncher
    {
        public static Intent BuildAppPageIntent(Context context, StoreProfile profile)
        {
            var packageName = context.PackageName ?? "ir.kopolart.app";
            if (IsPackageInstalled(context, profile.StorePackageName))
            {
                var deepLink = new Intent(
                    Intent.ActionView,
                    global::Android.Net.Uri.Parse(string.Format(profile.DetailsDeepLinkFormat, packageName)));
                deepLink.SetPackage(profile.StorePackageName);
                deepLink.AddFlags(ActivityFlags.NewTask);
                return deepLink;
            }

            var webPage = new Intent(
                Intent.ActionView,
                global::Android.Net.Uri.Parse(string.Format(profile.WebFallbackUrlFormat, packageName)));
            webPage.AddFlags(ActivityFlags.NewTask);
            return webPage;
        }

        public static bool TryHandleStoreAppUrl(string? url)
        {
#if STORE_BUILD
            if (string.IsNullOrWhiteSpace(url))
                return false;

            var profile = StoreProfile.Current;
            if (profile == null)
                return false;

            if (url.StartsWith("bazaar://", StringComparison.OrdinalIgnoreCase) ||
                url.StartsWith("myket://", StringComparison.OrdinalIgnoreCase))
            {
                TryOpenAppPage(profile);
                return true;
            }

            if (Uri.TryCreate(url, UriKind.Absolute, out var uri) &&
                ((uri.Host.Contains("cafebazaar.ir", StringComparison.OrdinalIgnoreCase) &&
                  uri.AbsolutePath.Contains("ir.kopolart.app", StringComparison.OrdinalIgnoreCase)) ||
                 (uri.Host.Contains("myket.ir", StringComparison.OrdinalIgnoreCase) &&
                  uri.AbsolutePath.Contains("ir.kopolart.app", StringComparison.OrdinalIgnoreCase))))
            {
                TryOpenAppPage(profile);
                return true;
            }
#endif
            return false;
        }

        public static bool TryOpenAppPage(StoreProfile profile)
        {
            var context = global::Android.App.Application.Context;
            var packageName = context.PackageName;
            if (string.IsNullOrWhiteSpace(packageName))
                return false;

            return TryOpenAppPageForPackage(profile, packageName);
        }

        public static bool TryOpenAppPageForPackage(StoreProfile profile, string targetPackageName)
        {
            if (string.IsNullOrWhiteSpace(targetPackageName))
                return false;

            var context = global::Android.App.Application.Context;

            var deepLink = new Intent(
                Intent.ActionView,
                global::Android.Net.Uri.Parse(string.Format(profile.DetailsDeepLinkFormat, targetPackageName)));
            deepLink.SetPackage(profile.StorePackageName);
            deepLink.AddFlags(ActivityFlags.NewTask);

            if (TryStart(context, deepLink))
                return true;

            var webPage = new Intent(
                Intent.ActionView,
                global::Android.Net.Uri.Parse(string.Format(profile.WebFallbackUrlFormat, targetPackageName)));
            webPage.AddFlags(ActivityFlags.NewTask);

            return TryStart(context, webPage);
        }

        public static bool IsPackageInstalled(string targetPackage)
            => IsPackageInstalled(global::Android.App.Application.Context, targetPackage);

        public static bool TryLaunchPackage(string targetPackage)
        {
            if (string.IsNullOrWhiteSpace(targetPackage))
                return false;

            var context = global::Android.App.Application.Context;
            var launchIntent = context.PackageManager?.GetLaunchIntentForPackage(targetPackage);
            if (launchIntent == null)
                return false;

            launchIntent.AddFlags(ActivityFlags.NewTask);
            return TryStart(context, launchIntent);
        }

        public static bool TryOpenRateAndReviewPage(StoreProfile profile)
        {
            var context = global::Android.App.Application.Context;
            var packageName = context.PackageName;
            if (string.IsNullOrWhiteSpace(packageName))
                return false;

            string action = profile.ReviewUsesEditAction ? Intent.ActionEdit : Intent.ActionView;
            var reviewIntent = new Intent(
                action,
                global::Android.Net.Uri.Parse(string.Format(profile.ReviewDeepLinkFormat, packageName)));
            reviewIntent.SetPackage(profile.StorePackageName);
            reviewIntent.AddFlags(ActivityFlags.NewTask);

            if (TryStart(context, reviewIntent))
                return true;

            var webPage = new Intent(
                Intent.ActionView,
                global::Android.Net.Uri.Parse(string.Format(profile.WebFallbackUrlFormat, packageName)));
            webPage.AddFlags(ActivityFlags.NewTask);

            return TryStart(context, webPage);
        }

        private static bool IsPackageInstalled(Context context, string targetPackage)
        {
            try
            {
                var pm = context.PackageManager;
                if (pm == null) return false;
#pragma warning disable CA1422
                pm.GetPackageInfo(targetPackage, 0);
#pragma warning restore CA1422
                return true;
            }
            catch
            {
                return false;
            }
        }

        private static bool TryStart(Context context, Intent intent)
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
                System.Diagnostics.Debug.WriteLine($"[AndroidStorePageLauncher] Could not open store page: {ex.Message}");
                return false;
            }
        }
    }
}
