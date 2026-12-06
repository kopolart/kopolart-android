using System.Diagnostics;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization.Metadata;

namespace KopolArt.Mobile.Helpers;

/// <summary>
/// Provides atomic JSON file writes (temp file + .bak backup + File.Move)
/// and automatic .bak fallback on read if the primary file is missing or corrupt.
/// </summary>
public static class AtomicJsonStore
{
    public static async Task WriteAtomicAsync(string filePath, string content)
    {
        if (string.IsNullOrWhiteSpace(filePath)) return;

        var dir = Path.GetDirectoryName(filePath);
        if (!string.IsNullOrWhiteSpace(dir))
        {
            Directory.CreateDirectory(dir);
        }

        string tempPath = filePath + ".tmp";
        string backupPath = filePath + ".bak";

        await File.WriteAllTextAsync(tempPath, content, new UTF8Encoding(encoderShouldEmitUTF8Identifier: true))
            .ConfigureAwait(false);

        if (File.Exists(filePath))
        {
            try
            {
                File.Copy(filePath, backupPath, overwrite: true);
            }
            catch (Exception ex)
            {
                Debug.WriteLine($"[AtomicJsonStore] Backup copy warning for {filePath}: {ex.Message}");
            }
        }

        File.Move(tempPath, filePath, overwrite: true);
    }

    public static async Task<string?> ReadWithBackupFallbackAsync(string filePath)
    {
        if (string.IsNullOrWhiteSpace(filePath)) return null;

        if (File.Exists(filePath))
        {
            try
            {
                var content = await File.ReadAllTextAsync(filePath).ConfigureAwait(false);
                if (!string.IsNullOrWhiteSpace(content))
                {
                    return content;
                }
            }
            catch (Exception ex)
            {
                Debug.WriteLine($"[AtomicJsonStore] Failed reading primary {filePath}: {ex.Message}");
            }
        }

        string backupPath = filePath + ".bak";
        if (File.Exists(backupPath))
        {
            try
            {
                var backupContent = await File.ReadAllTextAsync(backupPath).ConfigureAwait(false);
                if (!string.IsNullOrWhiteSpace(backupContent))
                {
                    return backupContent;
                }
            }
            catch (Exception ex)
            {
                Debug.WriteLine($"[AtomicJsonStore] Failed reading backup {backupPath}: {ex.Message}");
            }
        }

        return null;
    }

    public static async Task<T?> ReadJsonWithBackupFallbackAsync<T>(string filePath, JsonTypeInfo<T> jsonTypeInfo)
    {
        if (string.IsNullOrWhiteSpace(filePath)) return default;

        if (File.Exists(filePath))
        {
            try
            {
                var json = await File.ReadAllTextAsync(filePath).ConfigureAwait(false);
                if (!string.IsNullOrWhiteSpace(json))
                {
                    return JsonSerializer.Deserialize(json, jsonTypeInfo);
                }
            }
            catch (Exception ex)
            {
                Debug.WriteLine($"[AtomicJsonStore] Primary JSON invalid for {filePath}, trying backup: {ex.Message}");
            }
        }

        string backupPath = filePath + ".bak";
        if (File.Exists(backupPath))
        {
            try
            {
                var backupJson = await File.ReadAllTextAsync(backupPath).ConfigureAwait(false);
                if (!string.IsNullOrWhiteSpace(backupJson))
                {
                    return JsonSerializer.Deserialize(backupJson, jsonTypeInfo);
                }
            }
            catch (Exception ex)
            {
                Debug.WriteLine($"[AtomicJsonStore] Backup JSON invalid for {backupPath}: {ex.Message}");
            }
        }

        return default;
    }
}
