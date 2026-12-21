namespace KopolArt.Mobile.Services
{
    public interface IBackupService
    {
        Task<bool> ExportBackupAsync();
        Task<bool> ImportBackupAsync();
        Task<string> BuildBackupJsonAsync(bool forCloudSync = false);
        Task<bool> ApplyBackupJsonAsync(string json, bool overwrite);
    }
}
