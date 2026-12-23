using System.Windows.Input;
using KopolArt.Mobile.Helpers;
using KopolArt.Mobile.Models;
using KopolArt.Mobile.Services;

namespace KopolArt.Mobile.ViewModels
{
    public class BottomNavBarViewModel : BaseViewModel
    {
        private readonly IBottomNavigationService _bottomNavigationService;
        private readonly IUserService _userService;
        private readonly ICloudSyncService _cloudSyncService;
        private readonly UpdateService _updateService;
        private BottomNavTab _activeTab = BottomNavTab.None;
        private bool _isAttached;

        public BottomNavItemModel DashboardItem { get; }
        public BottomNavItemModel SiteItem { get; }
        public BottomNavItemModel DownloadsItem { get; }
        public BottomNavItemModel AccountItem { get; }
        public BottomNavItemModel SettingsItem { get; }

        public ICommand SelectTabCommand { get; }

        public BottomNavBarViewModel(
            IBottomNavigationService bottomNavigationService,
            IUserService userService,
            ICloudSyncService cloudSyncService,
            UpdateService updateService)
        {
            _bottomNavigationService = bottomNavigationService;
            _userService = userService;
            _cloudSyncService = cloudSyncService;
            _updateService = updateService;

            DashboardItem = new BottomNavItemModel
            {
                Tab = BottomNavTab.Dashboard,
                Title = "داشبورد",
                IconGlyph = KopolArtFaIcons.ThLarge
            };

            SiteItem = new BottomNavItemModel
            {
                Tab = BottomNavTab.Site,
                Title = "کپل‌آرت",
                IconGlyph = KopolArtFaIcons.Compass
            };

            DownloadsItem = new BottomNavItemModel
            {
                Tab = BottomNavTab.Downloads,
                Title = "دانلودها",
                IconGlyph = KopolArtFaIcons.DownloadCloud
            };

            AccountItem = new BottomNavItemModel
            {
                Tab = BottomNavTab.Account,
                Title = "ورود",
                IconGlyph = KopolArtFaIcons.Login
            };

            SettingsItem = new BottomNavItemModel
            {
                Tab = BottomNavTab.Settings,
                Title = "تنظیمات",
                IconGlyph = KopolArtFaIcons.Setting
            };

            SelectTabCommand = new Command<BottomNavTab>(async tab =>
                await _bottomNavigationService.NavigateToTabAsync(tab, _activeTab));

            RefreshState();
        }

        public void SetActiveTab(BottomNavTab activeTab)
        {
            _activeTab = activeTab;
            DashboardItem.IsSelected = activeTab == BottomNavTab.Dashboard;
            SiteItem.IsSelected = activeTab == BottomNavTab.Site;
            DownloadsItem.IsSelected = activeTab == BottomNavTab.Downloads;
            AccountItem.IsSelected = activeTab == BottomNavTab.Account;
            SettingsItem.IsSelected = activeTab == BottomNavTab.Settings;
        }

        public void RefreshState()
        {
            RefreshUserState();
            RefreshUpdateBadge();
        }

        public void RefreshUserState()
        {
            try
            {
                bool isLoggedIn = _cloudSyncService.IsSignedIn;
                if (!isLoggedIn)
                {
                    var user = _userService.GetCurrentUser();
                    isLoggedIn = user != null && user.UserId > 0;
                }
                AccountItem.Title = isLoggedIn ? "حساب من" : "ورود";
                AccountItem.IconGlyph = isLoggedIn ? KopolArtFaIcons.User : KopolArtFaIcons.Login;
            }
            catch
            {
                AccountItem.Title = "ورود";
                AccountItem.IconGlyph = KopolArtFaIcons.Login;
            }
        }

        public void RefreshUpdateBadge()
        {
            SettingsItem.HasBadge = _updateService.HasAvailableUpdate;
        }

        public void Attach()
        {
            if (!_isAttached)
            {
                _isAttached = true;
                _updateService.UpdateAvailabilityChanged += OnUpdateAvailabilityChanged;
                _cloudSyncService.StateChanged += OnCloudSyncStateChanged;
            }

            RefreshState();
        }

        public void Detach()
        {
            if (!_isAttached)
                return;

            _isAttached = false;
            _updateService.UpdateAvailabilityChanged -= OnUpdateAvailabilityChanged;
            _cloudSyncService.StateChanged -= OnCloudSyncStateChanged;
        }

        private void OnCloudSyncStateChanged(object? sender, EventArgs e)
        {
            MainThread.BeginInvokeOnMainThread(RefreshUserState);
        }

        private void OnUpdateAvailabilityChanged(object? sender, bool hasUpdate)
        {
            MainThread.BeginInvokeOnMainThread(() => SettingsItem.HasBadge = hasUpdate);
        }
    }
}
