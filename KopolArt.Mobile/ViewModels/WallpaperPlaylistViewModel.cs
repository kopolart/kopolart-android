using System.Collections.ObjectModel;
using System.Windows.Input;
using KopolArt.Mobile.Helpers;
using KopolArt.Mobile.Models;
using KopolArt.Mobile.Presentation;
using KopolArt.Mobile.Services;

namespace KopolArt.Mobile.ViewModels;

public class WallpaperPlaylistViewModel : BaseViewModel
{
    private readonly IWallpaperPlaylistService _playlistService;
    private readonly IWallpaperService _wallpaperService;
    private readonly ICustomAlertService _customAlertService;

    private bool _isLoading;
    private bool _isRotating;
    private bool _isEnabled;
    private bool _shuffle;
    private int _selectedIntervalIndex;
    private int _selectedTargetIndex = 2;
    private string _statusSummary = string.Empty;

    public ObservableCollection<WallpaperPlaylistDisplayItem> Entries { get; } = [];

    public List<string> IntervalOptions { get; } =
    [
        "روزانه",
        "هر ۳ روز",
        "هفتگی"
    ];

    public List<string> TargetOptions { get; } =
    [
        "صفحه اصلی",
        "صفحه قفل",
        "هر دو"
    ];

    public bool IsLoading
    {
        get => _isLoading;
        private set => SetProperty(ref _isLoading, value);
    }

    public bool IsRotating
    {
        get => _isRotating;
        private set => SetProperty(ref _isRotating, value);
    }

    public bool IsEmpty => Entries.Count == 0;
    public bool HasEntries => Entries.Count > 0;

    public bool IsEnabled
    {
        get => _isEnabled;
        set
        {
            if (SetProperty(ref _isEnabled, value))
            {
                _ = SaveSettingsAsync();
            }
        }
    }

    public bool Shuffle
    {
        get => _shuffle;
        set
        {
            if (SetProperty(ref _shuffle, value))
            {
                _ = SaveSettingsAsync();
            }
        }
    }

    public string CurrentIntervalTitle => IntervalOptions[Math.Clamp(_selectedIntervalIndex, 0, IntervalOptions.Count - 1)];
    public string CurrentTargetTitle => TargetOptions[Math.Clamp(_selectedTargetIndex, 0, TargetOptions.Count - 1)];

    public string StatusSummary
    {
        get => _statusSummary;
        private set => SetProperty(ref _statusSummary, value);
    }

    public ICommand BackCommand { get; }
    public ICommand RotateNowCommand { get; }
    public ICommand RemoveEntryCommand { get; }
    public ICommand ClearAllCommand { get; }
    public ICommand SelectIntervalCommand { get; }
    public ICommand SelectTargetCommand { get; }

    public WallpaperPlaylistViewModel(
        IWallpaperPlaylistService playlistService,
        IWallpaperService wallpaperService,
        ICustomAlertService customAlertService)
    {
        _playlistService = playlistService;
        _wallpaperService = wallpaperService;
        _customAlertService = customAlertService;

        BackCommand = new Command(async () => await NavigationHelper.GoBackSafelyAsync());
        RotateNowCommand = new Command(async () => await RotateNowAsync());
        RemoveEntryCommand = new Command<WallpaperPlaylistDisplayItem>(async entry => await RemoveEntryAsync(entry));
        ClearAllCommand = new Command(async () => await ClearAllAsync());
        SelectIntervalCommand = new Command(async () => await SelectIntervalAsync());
        SelectTargetCommand = new Command(async () => await SelectTargetAsync());
    }

    public async Task LoadAsync()
    {
        IsLoading = true;
        try
        {
            var config = await _playlistService.GetConfigAsync();
            _isEnabled = config.IsEnabled;
            _shuffle = config.Shuffle;
            _selectedIntervalIndex = config.Interval switch
            {
                WallpaperRotationInterval.Every3Days => 1,
                WallpaperRotationInterval.Weekly => 2,
                _ => 0
            };
            _selectedTargetIndex = config.Target switch
            {
                WallpaperTarget.HomeScreen => 0,
                WallpaperTarget.LockScreen => 1,
                _ => 2
            };

            OnPropertyChanged(nameof(IsEnabled));
            OnPropertyChanged(nameof(Shuffle));
            OnPropertyChanged(nameof(CurrentIntervalTitle));
            OnPropertyChanged(nameof(CurrentTargetTitle));

            Entries.Clear();
            var displayItems = new List<WallpaperPlaylistDisplayItem>(config.Entries.Count);
            foreach (var entry in config.Entries)
            {
                var displayItem = new WallpaperPlaylistDisplayItem(entry);
                Entries.Add(displayItem);
                displayItems.Add(displayItem);
            }

            OnPropertyChanged(nameof(IsEmpty));
            OnPropertyChanged(nameof(HasEntries));
            UpdateStatusSummary(config);

            _ = LoadThumbnailsAsync(displayItems);
        }
        finally
        {
            IsLoading = false;
        }
    }

    private async Task LoadThumbnailsAsync(IReadOnlyList<WallpaperPlaylistDisplayItem> items)
    {
        foreach (var item in items)
        {
            try
            {
                string? thumbPath = await _wallpaperService.GetOrCreateThumbnailAsync(item.LocalFilePath).ConfigureAwait(false);
                if (!string.IsNullOrWhiteSpace(thumbPath) && File.Exists(thumbPath))
                {
                    MainThread.BeginInvokeOnMainThread(() =>
                    {
                        item.ThumbnailSource = ImageSource.FromFile(thumbPath);
                    });
                }
            }
            catch
            {
                // Ignore thumbnail generation error for missing items
            }
        }
    }

    private async Task SelectIntervalAsync()
    {
        string? choice = await _customAlertService.ShowOptionsAsync(
            "بازه زمانی تغییر خودکار",
            "بازه زمانی تعویض تصویر زمینه را انتخاب نمایید:",
            IntervalOptions,
            "انصراف",
            AlertType.Info);

        if (string.IsNullOrWhiteSpace(choice))
            return;

        int index = IntervalOptions.IndexOf(choice);
        if (index >= 0 && index != _selectedIntervalIndex)
        {
            _selectedIntervalIndex = index;
            OnPropertyChanged(nameof(CurrentIntervalTitle));
            await SaveSettingsAsync();
        }
    }

    private async Task SelectTargetAsync()
    {
        string? choice = await _customAlertService.ShowOptionsAsync(
            "محل اعمال تصویر زمینه",
            "تصویر زمینه روی کدام صفحه اعمال شود؟",
            TargetOptions,
            "انصراف",
            AlertType.Info);

        if (string.IsNullOrWhiteSpace(choice))
            return;

        int index = TargetOptions.IndexOf(choice);
        if (index >= 0 && index != _selectedTargetIndex)
        {
            _selectedTargetIndex = index;
            OnPropertyChanged(nameof(CurrentTargetTitle));
            await SaveSettingsAsync();
        }
    }

    private async Task SaveSettingsAsync()
    {
        if (IsLoading) return;

        var config = await _playlistService.GetConfigAsync();
        config.IsEnabled = _isEnabled;
        config.Shuffle = _shuffle;
        config.Interval = _selectedIntervalIndex switch
        {
            1 => WallpaperRotationInterval.Every3Days,
            2 => WallpaperRotationInterval.Weekly,
            _ => WallpaperRotationInterval.Daily
        };
        config.Target = _selectedTargetIndex switch
        {
            0 => WallpaperTarget.HomeScreen,
            1 => WallpaperTarget.LockScreen,
            _ => WallpaperTarget.Both
        };

        await _playlistService.SaveConfigAsync(config);
        UpdateStatusSummary(config);
#if ANDROID
        Platforms.Android.Services.WallpaperRotationScheduler.SyncSchedule(
            global::Android.App.Application.Context,
            config);
#endif
    }

    private async Task RotateNowAsync()
    {
        if (IsRotating) return;
        IsRotating = true;
        try
        {
            var result = await _playlistService.RotateNowAsync(respectInterval: false);
            await LoadAsync();

            if (result.Status is WallpaperSetStatus.Success or WallpaperSetStatus.HomeScreenOnly)
            {
                string msg = result.Status == WallpaperSetStatus.HomeScreenOnly
                    ? "پس‌زمینه صفحه اصلی تغییر یافت (صفحه قفل در این دستگاه پشتیبانی نشد)."
                    : "تصویر زمینه با موفقیت تغییر یافت.";
                await _customAlertService.ShowAlertAsync("موفق", msg, "تأیید", AlertType.Success);
            }
            else if (result.Status == WallpaperSetStatus.FileMissing)
            {
                await _customAlertService.ShowAlertAsync(
                    "لیست خالی است",
                    "والپیپر معتبری در پلی‌لیست یافت نشد. لطفاً از بخش دانلودها تصویر اضافه کنید.",
                    "متوجه شدم",
                    AlertType.Warning);
            }
            else
            {
                await _customAlertService.ShowAlertAsync(
                    "خطا",
                    "تغییر خودکار تصویر زمینه انجام نشد.",
                    "تأیید",
                    AlertType.Error);
            }
        }
        finally
        {
            IsRotating = false;
        }
    }

    private async Task RemoveEntryAsync(WallpaperPlaylistDisplayItem? entry)
    {
        if (entry == null) return;
        await _playlistService.RemoveEntryAsync(entry.Id);
        await LoadAsync();
        var config = await _playlistService.GetConfigAsync();
#if ANDROID
        Platforms.Android.Services.WallpaperRotationScheduler.SyncSchedule(
            global::Android.App.Application.Context,
            config);
#endif
    }

    private async Task ClearAllAsync()
    {
        if (Entries.Count == 0) return;

        bool confirm = await _customAlertService.ShowConfirmAsync(
            "پاک کردن پلی‌لیست",
            "آیا می‌خواهید تمام والپیپرها از پلی‌لیست چرخش خودکار حذف شوند؟",
            "بله، پاک شود",
            "انصراف",
            AlertType.Warning,
            isDestructive: true);

        if (!confirm) return;

        await _playlistService.ClearAsync();
        await LoadAsync();
#if ANDROID
        Platforms.Android.Services.WallpaperRotationScheduler.Cancel(global::Android.App.Application.Context);
#endif
    }

    private void UpdateStatusSummary(WallpaperPlaylistConfig config)
    {
        string countText = config.Entries.Count.ToString().ToPersianDigits();
        string lastText = config.LastRotatedUtc.HasValue
            ? PersianFormatHelper.FormatPersianDate(config.LastRotatedUtc.Value).ToPersianDigits()
            : "هنوز انجام نشده";
        StatusSummary = $"{countText} تصویر در لیست • آخرین تغییر: {lastText}";
    }
}
