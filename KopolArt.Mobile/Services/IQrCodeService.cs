namespace KopolArt.Mobile.Services
{
    public interface IQrCodeService
    {
        byte[]? GeneratePngBytes(string url, int pixelsPerModule = 10);
        string? DecodeYuv(byte[] yPlaneBytes, int width, int height);
        Task<string?> DecodeImageStreamAsync(Stream imageStream);
        bool TryValidateKopolArtUrl(string? rawText, out string normalizedUrl);
    }
}
