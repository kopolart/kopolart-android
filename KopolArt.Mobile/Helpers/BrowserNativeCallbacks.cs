#if ANDROID
namespace KopolArt.Mobile.Helpers
{
    public sealed class SaveWebArchiveValueCallback(Action<string?> callback)
        : Java.Lang.Object, Android.Webkit.IValueCallback
    {
        public void OnReceiveValue(Java.Lang.Object? value)
        {
            callback(value?.ToString());
        }
    }

    public sealed class WebViewFindListener(Action<int, int, bool> onResult)
        : Java.Lang.Object, Android.Webkit.WebView.IFindListener
    {
        public void OnFindResultReceived(int activeMatchOrdinal, int numberOfMatches, bool isDoneCounting)
        {
            onResult(activeMatchOrdinal, numberOfMatches, isDoneCounting);
        }
    }

    public sealed class WebViewChildScrollUpCallback(Func<bool> canChildScrollUp) : Java.Lang.Object,
        AndroidX.SwipeRefreshLayout.Widget.SwipeRefreshLayout.IOnChildScrollUpCallback
    {
        public bool CanChildScrollUp(AndroidX.SwipeRefreshLayout.Widget.SwipeRefreshLayout parent, Android.Views.View? child)
        {
            return canChildScrollUp();
        }
    }
}
#endif
