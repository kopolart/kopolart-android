namespace KopolArt.Mobile.Helpers
{
    /// <summary>
    /// Decides which downloads may offer the "set as wallpaper" action.
    /// Any existing static image in Downloads is eligible regardless of category or dimensions.
    /// </summary>
    public static class WallpaperEligibility
    {
        public static bool IsWallpaperCandidate(
            string? fileName,
            string? mimeType,
            bool fileExists,
            string? localFilePath = null)
        {
            if (!fileExists)
                return false;

            return IsSupportedImage(fileName, mimeType, localFilePath);
        }

        public static bool IsSupportedImage(string? fileName, string? mimeType, string? localFilePath = null)
        {
            string extension = Path.GetExtension(fileName ?? string.Empty).ToLowerInvariant();
            if (string.IsNullOrEmpty(extension) && !string.IsNullOrWhiteSpace(localFilePath))
            {
                extension = Path.GetExtension(localFilePath).ToLowerInvariant();
            }

            // Animated and vector formats are not usable as static wallpapers.
            if (extension is ".gif" or ".svg")
                return false;

            if (!string.IsNullOrWhiteSpace(mimeType))
            {
                string mime = mimeType.ToLowerInvariant();
                if (mime is "image/gif" or "image/svg+xml")
                    return false;

                if (mime.StartsWith("image/", StringComparison.Ordinal))
                    return true;
            }

            return extension is ".jpg" or ".jpeg" or ".png" or ".webp" or ".heic" or ".heif" or ".bmp";
        }
    }
}
