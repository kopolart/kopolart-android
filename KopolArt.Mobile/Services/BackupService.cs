using System.Diagnostics;
using System.Text.Json;
using KopolArt.Mobile.Helpers;
using KopolArt.Mobile.Models;

namespace KopolArt.Mobile.Services;

public class BackupService(
	ISettingsService settingsService,
	IBookmarkService bookmarkService,
	IHistoryService historyService,
	IDownloadHistoryService downloadHistoryService,
	IUsageTrackerService usageTrackerService,
	IUsageMilestoneService usageMilestoneService,
	ICustomAlertService customAlertService,
	IOfflinePageService? offlinePageService = null,
	ISearchHistoryService? searchHistoryService = null,
	INetworkStatsService? networkStatsService = null,
	IHomeScreenService? homeScreenService = null,
	IWallpaperPlaylistService? wallpaperPlaylistService = null) : IBackupService
{
	private const long MaxBackupFileSizeBytes = 50L * 1024 * 1024;

	public async Task<string> BuildBackupJsonAsync(bool forCloudSync = false)
	{
		AppSettings settings = settingsService.Settings;
		List<BookmarkItem> bookmarks = await bookmarkService.GetBookmarksAsync();
		List<HistoryItem> history = await historyService.GetHistoryAsync();
		List<DownloadItem> downloads = await downloadHistoryService.GetDownloadsAsync();
		List<UsageRecord> sessions = await usageTrackerService.GetUsageSessionsAsync();
		long totalUsageSeconds = Preferences.Get("AppTotalUsageSeconds", 0L);
		List<OfflinePageItem>? offlinePages = offlinePageService == null
			? null
			: await offlinePageService.GetOfflinePagesAsync();
		List<string>? recentSearches = searchHistoryService != null ? await searchHistoryService.GetRecentSearchesAsync() : null;
		string? lastSearchCategory = Preferences.Default.Get(Constants.Keys.LastSelectedSearchCategory, string.Empty);
		WallpaperPlaylistConfig? wallpaperPlaylist = wallpaperPlaylistService != null
			? await wallpaperPlaylistService.GetConfigAsync()
			: null;

		BackupDataModel backupModel = new BackupDataModel
		{
			SchemaVersion = 1,
			AppName = "KopolArt.Mobile",
			AppVersion = forCloudSync ? "1" : AppInfo.Current.VersionString,
			ExportedAtUtc = forCloudSync ? DateTime.UnixEpoch : DateTime.UtcNow,
			Data = new BackupPayload
			{
				Settings = new AppSettings
				{
					ShowLoadingOnNavigation = settings.ShowLoadingOnNavigation,
					OpenDashboardAtStartup = settings.OpenDashboardAtStartup,
					RestoreLastPageAtStartup = settings.RestoreLastPageAtStartup,
					AutoClearCacheOnExit = settings.AutoClearCacheOnExit,
					AppThemeMode = settings.AppThemeMode,
					LastVisitedUrl = forCloudSync ? Constants.Urls.Home : settings.LastVisitedUrl,
					LastRunAppVersion = forCloudSync ? string.Empty : settings.LastRunAppVersion,
					HasCompletedOnboarding = settings.HasCompletedOnboarding,
					CustomDownloadFolderUri = forCloudSync ? null : settings.CustomDownloadFolderUri,
					CustomDownloadFolderName = forCloudSync ? null : settings.CustomDownloadFolderName,
					DontShowDownloadPromptAgain = settings.DontShowDownloadPromptAgain,
					WidgetOpacity = settings.WidgetOpacity,
					NotifyNewContent = settings.NotifyNewContent,
					HasHandledStoreRatingPrompt = settings.HasHandledStoreRatingPrompt,
					AppLaunchCount = forCloudSync ? 0 : settings.AppLaunchCount,
					ShowCompanionAppPromo = settings.ShowCompanionAppPromo,
					CompanionAppPromoFirstSeenUtc = settings.CompanionAppPromoFirstSeenUtc,
					CompanionAppPromoLastShownUtc = settings.CompanionAppPromoLastShownUtc
				},
				Bookmarks = bookmarks,
				History = forCloudSync ? history.Take(100).ToList() : history,
				Downloads = downloads,
				Usage = new UsageBackupData
				{
					TotalUsageSeconds = forCloudSync ? 0 : totalUsageSeconds,
					CumulativeNetworkBytes = forCloudSync ? null : networkStatsService?.TotalBytesConsumed,
					Sessions = forCloudSync ? [] : sessions,
					AwardedMilestones = usageMilestoneService.GetAwardedMilestones()
				},
				OfflinePages = offlinePages,
				RecentSearches = recentSearches,
				LastSelectedSearchCategory = string.IsNullOrWhiteSpace(lastSearchCategory) ? null : lastSearchCategory,
				WallpaperPlaylist = wallpaperPlaylist
			}
		};

		return JsonSerializer.Serialize(backupModel, AppJsonContext.Default.BackupDataModel);
	}

	public async Task<bool> ApplyBackupJsonAsync(string json, bool overwrite)
	{
		BackupDataModel? backup = JsonSerializer.Deserialize(json, AppJsonContext.Default.BackupDataModel);
		if (backup == null || backup.AppName != "KopolArt.Mobile" || backup.Data == null)
		{
			return false;
		}

		if (overwrite && backup.Data.Settings != null)
		{
			settingsService.Settings.ShowLoadingOnNavigation = backup.Data.Settings.ShowLoadingOnNavigation;
			settingsService.Settings.OpenDashboardAtStartup = backup.Data.Settings.OpenDashboardAtStartup;
			settingsService.Settings.RestoreLastPageAtStartup = backup.Data.Settings.RestoreLastPageAtStartup;
			settingsService.Settings.AutoClearCacheOnExit = backup.Data.Settings.AutoClearCacheOnExit;
			settingsService.Settings.AppThemeMode = backup.Data.Settings.AppThemeMode;
			settingsService.Settings.HasCompletedOnboarding = backup.Data.Settings.HasCompletedOnboarding;
			settingsService.Settings.DontShowDownloadPromptAgain = backup.Data.Settings.DontShowDownloadPromptAgain;
			settingsService.Settings.WidgetOpacity = backup.Data.Settings.WidgetOpacity;
			settingsService.Settings.NotifyNewContent = backup.Data.Settings.NotifyNewContent;
			settingsService.Settings.HasHandledStoreRatingPrompt = backup.Data.Settings.HasHandledStoreRatingPrompt;
			if (backup.Data.Settings.AppLaunchCount > 0)
			{
				settingsService.Settings.AppLaunchCount = backup.Data.Settings.AppLaunchCount;
			}
			settingsService.Settings.ShowCompanionAppPromo = backup.Data.Settings.ShowCompanionAppPromo;
			settingsService.Settings.CompanionAppPromoFirstSeenUtc = backup.Data.Settings.CompanionAppPromoFirstSeenUtc;
			settingsService.Settings.CompanionAppPromoLastShownUtc = backup.Data.Settings.CompanionAppPromoLastShownUtc;

			if (!string.IsNullOrEmpty(backup.Data.Settings.CustomDownloadFolderUri))
			{
				if (HasPersistedWritePermission(backup.Data.Settings.CustomDownloadFolderUri))
				{
					settingsService.Settings.CustomDownloadFolderUri = backup.Data.Settings.CustomDownloadFolderUri;
					settingsService.Settings.CustomDownloadFolderName = backup.Data.Settings.CustomDownloadFolderName;
				}
				else
				{
					settingsService.Settings.CustomDownloadFolderUri = null;
					settingsService.Settings.CustomDownloadFolderName = null;
				}
			}

			if (!string.IsNullOrEmpty(backup.Data.Settings.LastVisitedUrl)
				&& !backup.Data.Settings.LastVisitedUrl.StartsWith("file://", StringComparison.OrdinalIgnoreCase)
				&& Helpers.NavigationHelper.IsTrustedWebViewUrl(backup.Data.Settings.LastVisitedUrl))
			{
				settingsService.Settings.LastVisitedUrl = backup.Data.Settings.LastVisitedUrl;
			}
			await settingsService.SaveSettingsAsync(settingsService.Settings);
			settingsService.ApplyTheme(settingsService.Settings.AppThemeMode);
		}

		if (backup.Data.Bookmarks != null)
		{
			await bookmarkService.ImportBookmarksAsync(backup.Data.Bookmarks, overwrite);
		}
		if (backup.Data.History != null)
		{
			await historyService.ImportHistoryAsync(backup.Data.History, overwrite);
		}
		if (backup.Data.Downloads != null)
		{
			await downloadHistoryService.ImportDownloadsAsync(backup.Data.Downloads, overwrite);
		}
		if (backup.Data.Usage != null)
		{
			if (backup.Data.Usage.Sessions is { Count: > 0 } || backup.Data.Usage.TotalUsageSeconds > 0)
			{
				await usageTrackerService.ImportSessionsAsync(
					backup.Data.Usage.Sessions ?? new List<UsageRecord>(),
					backup.Data.Usage.TotalUsageSeconds,
					overwrite);
			}
			if (backup.Data.Usage.CumulativeNetworkBytes.HasValue)
			{
				networkStatsService?.RestoreCumulativeBytes(backup.Data.Usage.CumulativeNetworkBytes.Value, overwrite);
			}
			if (backup.Data.Usage.AwardedMilestones != null && backup.Data.Usage.AwardedMilestones.Count > 0)
			{
				if (overwrite)
				{
					usageMilestoneService.SetAwardedMilestones(backup.Data.Usage.AwardedMilestones);
				}
				else
				{
					IEnumerable<string> merged = usageMilestoneService.GetAwardedMilestones().Union(backup.Data.Usage.AwardedMilestones);
					usageMilestoneService.SetAwardedMilestones(merged);
				}
			}
		}
		if (backup.Data.OfflinePages != null && offlinePageService != null)
		{
			await offlinePageService.ImportOfflinePagesAsync(backup.Data.OfflinePages, overwrite);
		}
		if (backup.Data.RecentSearches != null && searchHistoryService != null)
		{
			await searchHistoryService.ImportRecentSearchesAsync(backup.Data.RecentSearches, overwrite);
		}
		if (backup.Data.WallpaperPlaylist != null && wallpaperPlaylistService != null)
		{
			await wallpaperPlaylistService.ImportConfigAsync(backup.Data.WallpaperPlaylist, overwrite);
#if ANDROID
			Platforms.Android.Services.WallpaperRotationScheduler.SyncScheduleFromDisk(global::Android.App.Application.Context);
#endif
		}
		if (!string.IsNullOrWhiteSpace(backup.Data.LastSelectedSearchCategory) &&
		    (overwrite || !Preferences.Default.ContainsKey(Constants.Keys.LastSelectedSearchCategory)))
		{
			Preferences.Default.Set(Constants.Keys.LastSelectedSearchCategory, backup.Data.LastSelectedSearchCategory);
		}

		homeScreenService?.NotifyWidgetUpdate();
		return true;
	}

	public async Task<bool> ExportBackupAsync()
	{
		try
		{
			CleanupOldBackupCacheFiles();

			string json = await BuildBackupJsonAsync(forCloudSync: false);
			string tempPath = Path.Combine(FileSystem.CacheDirectory, $"kopolart_backup_{DateTime.Now:yyyyMMdd_HHmmss}.json");
			await File.WriteAllTextAsync(tempPath, json, new System.Text.UTF8Encoding(encoderShouldEmitUTF8Identifier: true));
			await Share.Default.RequestAsync(new ShareFileRequest
			{
				Title = "ذخیره فایل پشتیبان کپل‌آرت",
				File = new ShareFile(tempPath, "application/json")
			});
			return true;
		}
		catch (Exception ex)
		{
			Debug.WriteLine("[BackupService] Export error: " + ex.Message);
			await customAlertService.ShowAlertAsync("خطا در پشتیبان‌گیری", "هنگام ایجاد فایل پشتیبان خطایی رخ داد. لطفاً دوباره تلاش کنید.", "تأیید", AlertType.Error);
			return false;
		}
	}

	public async Task<bool> ImportBackupAsync()
	{
		try
		{
			FileResult? pickResult = await FilePicker.Default.PickAsync(new PickOptions
			{
				PickerTitle = "انتخاب فایل پشتیبان کپل‌آرت (JSON)"
			});
			if (pickResult == null)
			{
				return false;
			}
			string json;
			using (Stream stream = await ((FileBase)pickResult).OpenReadAsync())
			{
				if (stream.CanSeek && stream.Length > MaxBackupFileSizeBytes)
				{
					await customAlertService.ShowAlertAsync("فایل بسیار بزرگ است", "حجم فایل پشتیبان نباید بیشتر از ۵۰ مگابایت باشد.", "متوجه شدم", AlertType.Error);
					return false;
				}
				using StreamReader reader = new StreamReader(stream);
				json = await reader.ReadToEndAsync();
				if (System.Text.Encoding.UTF8.GetByteCount(json) > MaxBackupFileSizeBytes)
				{
					await customAlertService.ShowAlertAsync("فایل بسیار بزرگ است", "حجم فایل پشتیبان نباید بیشتر از ۵۰ مگابایت باشد.", "متوجه شدم", AlertType.Error);
					return false;
				}
			}
			BackupDataModel? backup = null;
			try
			{
				backup = JsonSerializer.Deserialize(json, AppJsonContext.Default.BackupDataModel);
			}
			catch (Exception ex)
			{
				Debug.WriteLine("[BackupService] Deserialize error: " + ex.Message);
			}
			if (backup == null || backup.AppName != "KopolArt.Mobile" || backup.Data == null)
			{
				await customAlertService.ShowAlertAsync("فایل نامعتبر", "این فایل معتبر نیست یا ساختار استاندارد پشتیبان کپل‌آرت را ندارد.", "متوجه شدم", AlertType.Error);
				return false;
			}
			string persianDate = PersianFormatHelper.FormatPersianDate(backup.ExportedAtUtc).ToPersianDigits();
			string bCount = (backup.Data.Bookmarks?.Count ?? 0).ToString().ToPersianDigits();
			string hCount = (backup.Data.History?.Count ?? 0).ToString().ToPersianDigits();
			string dCount = (backup.Data.Downloads?.Count ?? 0).ToString().ToPersianDigits();
			string sCount = (backup.Data.Usage?.Sessions?.Count).GetValueOrDefault().ToString().ToPersianDigits();
			string oCount = (backup.Data.OfflinePages?.Count ?? 0).ToString().ToPersianDigits();
			string rCount = (backup.Data.RecentSearches?.Count ?? 0).ToString().ToPersianDigits();
			string message = $"فایل پشتیبان با مشخصات زیر پیدا شد:\n\n• تاریخ پشتیبان: {persianDate}\n• نشان‌شده‌ها: {bCount} مورد\n• تاریخچه صفحات: {hCount} مورد\n• سوابق دانلود: {dCount} مورد\n• جلسات و لاگ‌ها: {sCount} جلسه\n• صفحات آفلاین: {oCount} مورد\n• جستجوهای اخیر: {rCount} مورد\n\nنحوه بازگردانی اطلاعات را انتخاب کنید:";
			string choice = await customAlertService.ShowChoiceAsync("بازیابی فایل پشتیبان", message, "ادغام هوشمند (Smart Merge)", "جایگزینی کامل (Overwrite)");
			if (string.IsNullOrEmpty(choice))
			{
				return false;
			}
			bool overwrite = choice == "secondary";
			await ApplyBackupJsonAsync(json, overwrite);

			string modeText = overwrite ? "جایگزینی کامل" : "ادغام هوشمند";
			await customAlertService.ShowAlertAsync("بازیابی موفقیت‌آمیز", "اطلاعات فایل پشتیبان با موفقیت به روش «" + modeText + "» بازیابی شد.", "بسیار عالی", AlertType.Success);
			return true;
		}
		catch (Exception ex2)
		{
			Debug.WriteLine("[BackupService] Import error: " + ex2.Message);
			await customAlertService.ShowAlertAsync("خطا در بازیابی", "هنگام بازیابی اطلاعات خطایی رخ داد. لطفاً فایل را بررسی کرده و دوباره امتحان کنید.", "تأیید", AlertType.Error);
			return false;
		}
	}

	private static void CleanupOldBackupCacheFiles()
	{
		try
		{
			foreach (string file in Directory.EnumerateFiles(FileSystem.CacheDirectory, "kopolart_backup_*.json"))
			{
				File.Delete(file);
			}
		}
		catch
		{
			// Best effort cleanup
		}
	}

	private static bool HasPersistedWritePermission(string? uriString)
	{
		if (string.IsNullOrWhiteSpace(uriString))
		{
			return false;
		}
#if ANDROID
		try
		{
			var perms = Android.App.Application.Context.ContentResolver?.PersistedUriPermissions;
			if (perms == null) return false;
			foreach (var perm in perms)
			{
				if (perm.IsWritePermission &&
				    string.Equals(perm.Uri?.ToString(), uriString, StringComparison.OrdinalIgnoreCase))
				{
					return true;
				}
			}
		}
		catch (Exception ex)
		{
			Debug.WriteLine($"[BackupService] SAF permission check failed: {ex.Message}");
		}
#endif
		return false;
	}
}
