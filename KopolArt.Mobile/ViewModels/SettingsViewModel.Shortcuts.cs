using KopolArt.Mobile.Models;

namespace KopolArt.Mobile.ViewModels
{
    public partial class SettingsViewModel
    {
        private async Task PinWidgetAsync()
        {
            if (_homeScreenService == null || !_homeScreenService.IsPinWidgetSupported())
            {
                await _customAlertService.ShowAlertAsync(
                    "ویجت کپل‌آرت",
                    "لانچر دستگاه شما از افزودن خودکار ویجت از داخل برنامه پشتیبانی نمی‌کند. لطفاً در صفحه اصلی گوشی انگشت خود را نگه داشته و از بخش Widgets، ویجت کپل‌آرت را اضافه کنید.",
                    "متوجه شدم",
                    AlertType.Info);
                return;
            }

            var opacityOptions = new List<AlertOptionItem>
            {
                new("۱۰۰٪ (مات)", returnValue: "100"),
                new("۷۵٪ (ملایم)", returnValue: "75"),
                new("۵۰٪ (متوسط)", returnValue: "50"),
                new("۰٪ (شیشه‌ای)", returnValue: "0")
            };

            var choice = await _customAlertService.ShowGridOptionsAsync(
                "تنظیم شفافیت ویجت",
                "میزان شفافیت پس‌زمینه ویجت را برای نمایش روی صفحه اصلی گوشی انتخاب کنید:",
                opacityOptions,
                "انصراف",
                AlertType.Question,
                columns: 2);

            if (string.IsNullOrWhiteSpace(choice) || choice == "انصراف")
            {
                return; // User cancelled
            }

            if (int.TryParse(choice, out int selectedOpacity))
            {
                SelectedWidgetOpacity = selectedOpacity;
            }

            var success = await _homeScreenService.RequestPinWidgetAsync();
            if (!success)
            {
                await _customAlertService.ShowAlertAsync(
                    "ویجت کپل‌آرت",
                    "امکان ارسال درخواست افزودن ویجت فراهم نشد. لطفاً از طریق منوی ویجت‌های صفحه اصلی گوشی اقدام کنید.",
                    "باشه",
                    AlertType.Warning);
            }
        }

        private async Task PinShortcutAsync()
        {
            if (_homeScreenService == null || !_homeScreenService.IsPinShortcutSupported())
            {
                await _customAlertService.ShowAlertAsync(
                    "میانبر کپل‌آرت",
                    "لانچر دستگاه شما از افزودن میانبر پشتیبانی نمی‌کند.",
                    "متوجه شدم",
                    AlertType.Info);
                return;
            }

            var success = await _homeScreenService.RequestPinShortcutAsync("shortcut_kopolart_pinned", "کپل‌آرت", "browse");
            if (!success)
            {
                await _customAlertService.ShowAlertAsync(
                    "میانبر کپل‌آرت",
                    "امکان ارسال درخواست افزودن میانبر فراهم نشد.",
                    "باشه",
                    AlertType.Warning);
            }
        }

        public async Task RefreshNotificationPermissionStateAsync()
        {
            if (_notificationPermissionService == null)
                return;

            try
            {
                bool granted = await _notificationPermissionService.IsNotificationPermissionGrantedAsync();
                MainThread.BeginInvokeOnMainThread(() =>
                {
                    if (_hasSystemNotificationPermission != granted)
                    {
                        _hasSystemNotificationPermission = granted;
                        OnPropertyChanged(nameof(IsSystemNotificationPermissionMissing));
                    }
                    OnPropertyChanged(nameof(NotifyNewContent));
                });
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"[SettingsViewModel] RefreshNotificationPermission error: {ex.Message}");
            }
        }

        private async Task EnableNotificationsWithPermissionAsync()
        {
            if (_isRequestingNotificationToggle)
                return;

            _isRequestingNotificationToggle = true;
            try
            {
                bool granted = await EnsureNotificationPermissionAsync();
                await MainThread.InvokeOnMainThreadAsync(() =>
                {
                    _hasSystemNotificationPermission = granted;
                    if (granted)
                    {
                        _notifyNewContent = true;
                        _settingsService.Settings.NotifyNewContent = true;
                        Preferences.Set(Constants.Keys.NotifyNewContent, true);
                        _ = _settingsService.SaveSettingsAsync(_settingsService.Settings);
                    }
                    OnPropertyChanged(nameof(IsSystemNotificationPermissionMissing));
                    OnPropertyChanged(nameof(NotifyNewContent));
                });
            }
            finally
            {
                _isRequestingNotificationToggle = false;
            }
        }

        /// <summary>
        /// Makes sure the app may post notifications and guides the user to Android settings if denied.
        /// </summary>
        private async Task<bool> EnsureNotificationPermissionAsync()
        {
            if (_notificationPermissionService == null)
                return true;

            try
            {
                if (await _notificationPermissionService.IsNotificationPermissionGrantedAsync())
                    return true;

                if (await _notificationPermissionService.RequestNotificationPermissionAsync())
                    return true;

                bool openSettings = await _customAlertService.ShowConfirmAsync(
                    "دسترسی اعلان‌ها غیرفعال است",
                    "برای دریافت اعلان مطالب جدید و اطلاع‌رسانی نسخه‌های تازه، لازم است مجوز اعلان برنامه را در تنظیمات گوشی فعال کنید.",
                    "باز کردن تنظیمات گوشی",
                    "فعلاً نه",
                    AlertType.Info);

                if (openSettings)
                {
                    _notificationPermissionService.OpenNotificationSettings();
                }

                return false;
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"[SettingsViewModel] Notification permission error: {ex.Message}");
                return false;
            }
        }

        /// <summary>
        /// Hidden diagnostics action (5 taps on the version label): shows a sample digest notification
        /// so the layout can be verified without waiting for a real post or the 3 day throttle.
        /// </summary>
        private async Task SendTestPostNotificationAsync()
        {
            if (_newContentNotifier == null)
            {
                await _customAlertService.ShowAlertAsync(
                    "اعلان تستی",
                    "این قابلیت روی این دستگاه پشتیبانی نمی‌شود.",
                    "تأیید",
                    AlertType.Warning);
                return;
            }

            if (!await EnsureNotificationPermissionAsync())
                return;

            try
            {
                bool shown = await _newContentNotifier.ShowTestAsync();

                await _customAlertService.ShowAlertAsync(
                    shown ? "اعلان تستی ارسال شد" : "اعلان نمایش داده نشد",
                    shown
                        ? "اعلان نمونه در نوار اعلان‌ها نمایش داده شد. اگر آن را نمی‌بینید، سطح اهمیت کانال «مطالب و طرح‌های تازه» را در تنظیمات اعلان‌های گوشی بررسی کنید."
                        : "بررسی کنید اعلان‌های برنامه در تنظیمات سیستم فعال باشند.",
                    "تأیید",
                    shown ? AlertType.Success : AlertType.Warning);
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"[SettingsViewModel] Test notification error: {ex.Message}");
                await _customAlertService.ShowAlertAsync(
                    "خطا",
                    "ارسال اعلان تستی با خطا مواجه شد.",
                    "تأیید",
                    AlertType.Error);
            }
        }
    }
}
