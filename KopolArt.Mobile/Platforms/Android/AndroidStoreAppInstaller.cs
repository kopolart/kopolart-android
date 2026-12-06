using KopolArt.Mobile.Models;
using KopolArt.Mobile.Services;

namespace KopolArt.Mobile.Platforms.Android
{
    /// <summary>
    /// Store-managed installer used by Cafe Bazaar and Myket builds.
    /// Never downloads or launches an APK installer directly.
    /// </summary>
    public class AndroidStoreAppInstaller : IAppInstaller
    {
        private readonly StoreProfile _profile;

        public AndroidStoreAppInstaller(StoreProfile profile)
        {
            _profile = profile ?? throw new ArgumentNullException(nameof(profile));
        }

        public bool IsStoreManagedUpdate => true;
        public bool SupportsStoreRating => true;
        public string StoreDisplayName => _profile.StoreDisplayName;
        public string UpdateButtonText => _profile.UpdateButtonText;
        public string RateButtonText => _profile.RateButtonText;
        public string StoreUnavailableTitle => _profile.StoreUnavailableTitle;
        public string StoreUnavailableMessage => _profile.StoreUnavailableMessage;

        public bool CanInstallDirectly() => false;

        public void RequestInstallPermission() => OpenStorePage();

        public void Install(string localFilePath) => OpenStorePage();

        public bool OpenStorePage() => AndroidStorePageLauncher.TryOpenAppPage(_profile);

        public bool OpenRateAndReviewPage() => AndroidStorePageLauncher.TryOpenRateAndReviewPage(_profile);
    }
}
