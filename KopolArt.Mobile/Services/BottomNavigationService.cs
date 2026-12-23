using KopolArt.Mobile.Models;
using KopolArt.Mobile.Views;

namespace KopolArt.Mobile.Services
{
    public class BottomNavigationService(
        ISettingsService settingsService,
        IUserService userService,
        ICloudSyncService cloudSyncService)
        : IBottomNavigationService
    {
        private bool _isNavigating;

        public async Task NavigateToTabAsync(BottomNavTab targetTab, BottomNavTab currentTab)
        {
            if (Shell.Current is null || targetTab == BottomNavTab.None || targetTab == currentTab || _isNavigating)
                return;

            _isNavigating = true;
            try
            {
                switch (targetTab)
                {
                    case BottomNavTab.Dashboard:
                        await Shell.Current.GoToAsync("//DashboardPage", animate: false);
                        break;

                    case BottomNavTab.Site:
                        await NavigateToBrowserAsync(null);
                        break;

                    case BottomNavTab.Downloads:
                        await NavigateToPrimaryNativeRouteAsync(nameof(DownloadHistoryPage));
                        break;

                    case BottomNavTab.Account:
                        await cloudSyncService.InitializeAsync();
                        if (cloudSyncService.IsSignedIn)
                        {
                            if (cloudSyncService.UserId > 0)
                            {
                                await NavigateToBrowserAsync($"{Constants.Urls.UserProfileBase}{cloudSyncService.UserId}");
                            }
                            else
                            {
                                await NavigateToPrimaryNativeRouteAsync(nameof(SettingsPage));
                            }
                        }
                        else
                        {
                            var currentUser = userService.GetCurrentUser();
                            if (currentUser != null && currentUser.UserId > 0)
                            {
                                await NavigateToBrowserAsync($"{Constants.Urls.UserProfileBase}{currentUser.UserId}");
                            }
                            else if (Shell.Current.CurrentPage is ICloudLoginHost host)
                            {
                                MainThread.BeginInvokeOnMainThread(() => host.ShowNativeCloudLogin(startOnRegister: false));
                            }
                            else
                            {
                                await Shell.Current.GoToAsync("//DashboardPage", animate: false);
                                if (Shell.Current.CurrentPage is ICloudLoginHost dashHost)
                                {
                                    MainThread.BeginInvokeOnMainThread(() => dashHost.ShowNativeCloudLogin(startOnRegister: false));
                                }
                            }
                        }
                        break;

                    case BottomNavTab.Settings:
                        await NavigateToPrimaryNativeRouteAsync(nameof(SettingsPage));
                        break;
                }
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"[BottomNavigationService] NavigateToTabAsync error: {ex.Message}");
            }
            finally
            {
                _isNavigating = false;
            }
        }

        public async Task NavigateToBrowserAsync(string? explicitUrl = null)
        {
            if (Shell.Current is null)
                return;

            string urlToLoad = explicitUrl ?? string.Empty;

            if (string.IsNullOrWhiteSpace(urlToLoad))
            {
                if (!string.IsNullOrWhiteSpace(settingsService.SessionLastVisitedUrl))
                {
                    urlToLoad = settingsService.SessionLastVisitedUrl;
                }
                else if (settingsService.Settings.RestoreLastPageAtStartup && !string.IsNullOrWhiteSpace(settingsService.Settings.LastVisitedUrl))
                {
                    urlToLoad = settingsService.Settings.LastVisitedUrl;
                }
                else
                {
                    urlToLoad = Constants.Urls.Home;
                }
            }

            var parameters = new Dictionary<string, object>
            {
                { "targetUrl", urlToLoad }
            };

            await Shell.Current.GoToAsync("BrowserPage", parameters);
        }

        private static async Task NavigateToPrimaryNativeRouteAsync(string route)
        {
            if (Shell.Current is null)
                return;

            try
            {
                int stackCount = Shell.Current.Navigation?.NavigationStack?.Count ?? 1;

                if (stackCount <= 1)
                {
                    await Shell.Current.GoToAsync(route, animate: false);
                }
                else if (stackCount == 2)
                {
                    await Shell.Current.GoToAsync($"../{route}", animate: false);
                }
                else
                {
                    await Shell.Current.GoToAsync($"//DashboardPage/{route}", animate: false);
                }
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"[BottomNavigationService] Primary route swap fallback: {ex.Message}");
                try
                {
                    await Shell.Current.GoToAsync(route, animate: false);
                }
                catch (Exception innerEx)
                {
                    System.Diagnostics.Debug.WriteLine($"[BottomNavigationService] Fallback navigation failed: {innerEx.Message}");
                }
            }
        }
    }
}
