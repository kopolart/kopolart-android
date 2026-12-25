using KopolArt.Mobile.Helpers;
using KopolArt.Mobile.Services;
using KopolArt.Mobile.ViewModels;

namespace KopolArt.Mobile.Views
{
    public partial class SettingsPage : ContentPage, ICloudLoginHost
    {
        private readonly SettingsViewModel _viewModel;
        private readonly UpdateService _updateService;
        private readonly ICloudSyncService _cloudSyncService;

        public SettingsPage(SettingsViewModel viewModel, UpdateService updateService, ICloudSyncService cloudSyncService)
        {
            InitializeComponent();
            _viewModel = viewModel;
            _updateService = updateService;
            _cloudSyncService = cloudSyncService;
            BindingContext = _viewModel;

            LandscapeSafeAreaHelper.Attach(this);

            _viewModel.RequestShowUpdatePopup += OnRequestShowUpdatePopup;
            _viewModel.RequestShowCloudLogin += OnRequestShowCloudLogin;
            _viewModel.PropertyChanged += OnViewModelPropertyChanged;
            CloudLoginOverlay.LoginSucceeded += OnCloudLoginSucceeded;
        }

        protected override void OnAppearing()
        {
            base.OnAppearing();
            BottomNavBar?.Refresh();
            _viewModel.RefreshStorageMetrics();
            _viewModel.RefreshCompanionAppStatus();
            _viewModel.RefreshCloudSyncState();
            _ = _viewModel.RefreshNotificationPermissionStateAsync();
            _ = _viewModel.CheckUpdateSilentlyAsync();

            if (Window != null)
            {
                Window.Activated -= OnWindowActivated;
                Window.Activated += OnWindowActivated;
            }

            if (_viewModel.HasUpdateBadge)
            {
                StartGlowAnimation();
            }
        }

        protected override void OnDisappearing()
        {
            base.OnDisappearing();
            _viewModel.ClearSettingsSearch();
            if (Window != null)
            {
                Window.Activated -= OnWindowActivated;
            }
        }

        private void OnWindowActivated(object? sender, EventArgs e)
        {
            _ = _viewModel.RefreshNotificationPermissionStateAsync();
        }

        private void OnViewModelPropertyChanged(object? sender, System.ComponentModel.PropertyChangedEventArgs e)
        {
            if (e.PropertyName == nameof(SettingsViewModel.HasUpdateBadge))
            {
                if (_viewModel.HasUpdateBadge)
                    StartGlowAnimation();
                else
                    StopGlowAnimation();
            }
        }

        private void StartGlowAnimation()
        {
            MainThread.BeginInvokeOnMainThread(() =>
            {
                if (GlowingBadge == null) return;
                GlowingBadge.CancelAnimations();

                var animation = new Animation();
                animation.Add(0, 0.5, new Animation(v => GlowingBadge.Opacity = v, 1.0, 0.35, Easing.CubicInOut));
                animation.Add(0.5, 1.0, new Animation(v => GlowingBadge.Opacity = v, 0.35, 1.0, Easing.CubicInOut));

                animation.Commit(GlowingBadge, "GlowAnim", length: 1400, repeat: () => true);
            });
        }

        private void StopGlowAnimation()
        {
            MainThread.BeginInvokeOnMainThread(() =>
            {
                if (GlowingBadge == null) return;
                GlowingBadge.CancelAnimations();
                GlowingBadge.Opacity = 1.0;
            });
        }

        public void ShowNativeCloudLogin(bool startOnRegister = false)
        {
            MainThread.BeginInvokeOnMainThread(() => CloudLoginOverlay.Show(_cloudSyncService, startOnRegister));
        }

        private void OnRequestShowCloudLogin(object? sender, EventArgs e)
        {
            ShowNativeCloudLogin(startOnRegister: false);
        }

        private async void OnCloudLoginSucceeded(object? sender, CloudVerifyResult result)
        {
            await _viewModel.HandleCloudLoginSucceededAsync(result);
        }

        protected override bool OnBackButtonPressed()
        {
            if (CloudLoginOverlay.IsVisible)
            {
                CloudLoginOverlay.Hide();
                return true;
            }
            return base.OnBackButtonPressed();
        }

        private void OnRequestShowUpdatePopup(object? sender, (Models.UpdateInfo Info, List<Models.UpdateRelease> Releases) e)
        {
            MainThread.BeginInvokeOnMainThread(() =>
            {
                try
                {
                    UpdatePopupView.Show(_updateService, e.Info, e.Releases);
                }
                catch (Exception ex)
                {
                    System.Diagnostics.Debug.WriteLine($"[SettingsPage] Show update popup error: {ex.Message}");
                }
            });
        }
    }
}
