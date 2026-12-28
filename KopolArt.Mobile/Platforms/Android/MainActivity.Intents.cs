using Android.Content;

namespace KopolArt.Mobile.Platforms.Android
{
    public partial class MainActivity
    {
        // ─── Deep link (new intent while app is running) ──────────────────────
        protected override void OnNewIntent(Intent? intent)
        {
            base.OnNewIntent(intent);

            ExtractShortcutAction(intent);
            ExtractUpdateNotificationAction(intent);

            if (intent?.Data != null)
            {
                var url = intent.Data.ToString();
                if (!string.IsNullOrEmpty(url) && IsKopolArtUrl(url))
                {
                    var sso = TryExtractSsoDeepLink(intent, url);
                    if (sso != null)
                    {
                        var ssoHandler = SsoDeepLinkReceived;
                        if (ssoHandler != null)
                        {
                            ssoHandler.Invoke(this, sso);
                        }
                        else
                        {
                            PendingSsoDeepLink = sso;
                            PendingDeepLinkUrl = null;
                        }
                    }
                    else
                    {
                        var handler = DeepLinkReceived;
                        if (handler != null)
                        {
                            handler.Invoke(this, url);
                        }
                        else
                        {
                            // No subscriber yet (page not Loaded) - queue the link
                            // so MainPage can consume it when it subscribes.
                            PendingDeepLinkUrl = url;
                        }
                    }
                }
            }
        }


        // ─── Private helpers ──────────────────────────────────────────────────
        private void ExtractDeepLinkUrl(Intent? intent)
        {
            if (intent is { Action: Intent.ActionView, Data: not null })
            {
                var url = intent.Data.ToString();
                if (!string.IsNullOrEmpty(url) && IsKopolArtUrl(url))
                {
                    var sso = TryExtractSsoDeepLink(intent, url);
                    if (sso != null)
                    {
                        PendingSsoDeepLink = sso;
                        PendingDeepLinkUrl = null;
                    }
                    else
                    {
                        PendingDeepLinkUrl = url;
                    }
                }
            }
        }

        private static Models.PendingSsoDeepLink? TryExtractSsoDeepLink(Intent intent, string url)
        {
            if (!intent.HasExtra("kopolart_sso_ticket"))
                return null;

            var ticket = intent.GetStringExtra("kopolart_sso_ticket");
            if (!Helpers.SsoHandoffHelper.IsValidTicketFormat(ticket))
                return null;

            var expectedUserId = intent.GetIntExtra("kopolart_sso_user_id", 0);
            var sourceApp = intent.GetStringExtra("kopolart_source_app");
            return new Models.PendingSsoDeepLink(url, ticket!, expectedUserId, sourceApp);
        }

        private void ExtractShortcutAction(Intent? intent)
        {
            if (intent != null && intent.HasExtra(ShortcutHelper.ExtraShortcutAction))
            {
                var action = intent.GetStringExtra(ShortcutHelper.ExtraShortcutAction);
                if (!string.IsNullOrEmpty(action))
                {
                    if (ShortcutActionReceived != null)
                    {
                        ShortcutActionReceived.Invoke(this, action);
                    }
                    else
                    {
                        PendingShortcutAction = action;
                    }
                }
            }
        }

        private void ExtractUpdateNotificationAction(Intent? intent)
        {
            if (intent != null && intent.GetBooleanExtra("from_update_notification", false))
            {
#if STORE_BUILD
                AndroidStorePageLauncher.TryOpenAppPage(Models.StoreProfile.Current!);
                return;
#else
                const string updateUrl = "https://kopolart.ir/download-app/android";
                var handler = DeepLinkReceived;
                if (handler != null)
                {
                    handler.Invoke(this, updateUrl);
                }
                else
                {
                    PendingDeepLinkUrl = updateUrl;
                }
#endif
            }
            else if (intent != null && intent.GetBooleanExtra("from_new_post_notification", false))
            {
                string? targetPostUrl = intent.GetStringExtra("target_post_url");
                if (!string.IsNullOrWhiteSpace(targetPostUrl) && IsKopolArtUrl(targetPostUrl))
                {
                    var handler = DeepLinkReceived;
                    if (handler != null)
                    {
                        handler.Invoke(this, targetPostUrl);
                    }
                    else
                    {
                        PendingDeepLinkUrl = targetPostUrl;
                    }
                }
            }
        }

        private static bool IsKopolArtUrl(string url)
        {
            if (string.IsNullOrWhiteSpace(url) || !Uri.TryCreate(url, UriKind.Absolute, out var uri))
                return false;

            if (!string.Equals(uri.Scheme, Uri.UriSchemeHttps, StringComparison.OrdinalIgnoreCase))
                return false;

            return Helpers.NavigationHelper.IsKopolArtDomain(uri);
        }
    }
}
