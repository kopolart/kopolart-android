using System.Collections.Generic;
using KopolArt.Mobile.Helpers;
using QRCoder;
using ZXing;
using ZXing.Common;
using ZXing.QrCode;

namespace KopolArt.Mobile.Services
{
    public sealed class QrCodeService : IQrCodeService
    {
        private readonly QRCodeReader _reader = new();
        private readonly Dictionary<DecodeHintType, object> _decodeHints = new()
        {
            { DecodeHintType.POSSIBLE_FORMATS, new List<BarcodeFormat> { BarcodeFormat.QR_CODE } },
            { DecodeHintType.TRY_HARDER, true }
        };

        public byte[]? GeneratePngBytes(string url, int pixelsPerModule = 10)
        {
            if (!TryValidateKopolArtUrl(url, out var normalized))
                return null;

            using var generator = new QRCodeGenerator();
            using var qrData = generator.CreateQrCode(normalized, QRCodeGenerator.ECCLevel.M);
            using var qrCode = new PngByteQRCode(qrData);
            return qrCode.GetGraphic(pixelsPerModule);
        }

        public string? DecodeYuv(byte[] yPlaneBytes, int width, int height)
        {
            if (yPlaneBytes == null || width <= 0 || height <= 0 || yPlaneBytes.Length < width * height)
                return null;

            var text = TryDecodeLuminance(new PlanarYUVLuminanceSource(yPlaneBytes, width, height, 0, 0, width, height, false));
            if (!string.IsNullOrEmpty(text))
                return text;

            // Camera2 YUV sensors are commonly rotated 90 degrees relative to portrait display
            var rotated = RotateYPlane90Clockwise(yPlaneBytes, width, height);
            return TryDecodeLuminance(new PlanarYUVLuminanceSource(rotated, height, width, 0, 0, height, width, false));
        }

        public async Task<string?> DecodeImageStreamAsync(Stream imageStream)
        {
            if (imageStream == null)
                return null;

            try
            {
#if ANDROID
                using var ms = new MemoryStream();
                await imageStream.CopyToAsync(ms).ConfigureAwait(false);
                var data = ms.ToArray();
                if (data.Length == 0)
                    return null;

                var boundsOpts = new global::Android.Graphics.BitmapFactory.Options
                {
                    InJustDecodeBounds = true
                };
                global::Android.Graphics.BitmapFactory.DecodeByteArray(data, 0, data.Length, boundsOpts);

                var sampleSize = 1;
                const int maxDim = 1400;
                while ((boundsOpts.OutWidth / sampleSize) > maxDim || (boundsOpts.OutHeight / sampleSize) > maxDim)
                {
                    sampleSize *= 2;
                }

                var decodeOpts = new global::Android.Graphics.BitmapFactory.Options
                {
                    InSampleSize = sampleSize,
                    InPreferredConfig = global::Android.Graphics.Bitmap.Config.Argb8888
                };

                using var bitmap = global::Android.Graphics.BitmapFactory.DecodeByteArray(data, 0, data.Length, decodeOpts);
                if (bitmap == null || bitmap.Width <= 0 || bitmap.Height <= 0)
                    return null;

                try
                {
                    var w = bitmap.Width;
                    var h = bitmap.Height;
                    var pixels = new int[w * h];
                    bitmap.GetPixels(pixels, 0, w, 0, 0, w, h);

                    var bgra = new byte[pixels.Length * 4];
                    for (var i = 0; i < pixels.Length; i++)
                    {
                        var argb = pixels[i];
                        var offset = i * 4;
                        bgra[offset] = (byte)(argb & 0xFF);             // B
                        bgra[offset + 1] = (byte)((argb >> 8) & 0xFF);  // G
                        bgra[offset + 2] = (byte)((argb >> 16) & 0xFF); // R
                        bgra[offset + 3] = (byte)((argb >> 24) & 0xFF); // A
                    }

                    var source = new RGBLuminanceSource(bgra, w, h, RGBLuminanceSource.BitmapFormat.BGRA32);
                    return TryDecodeLuminance(source);
                }
                finally
                {
                    bitmap.Recycle();
                }
#else
                await Task.CompletedTask;
                return null;
#endif
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"[QrCodeService] DecodeImageStreamAsync error: {ex.Message}");
                return null;
            }
        }

        public bool TryValidateKopolArtUrl(string? rawText, out string normalizedUrl)
        {
            normalizedUrl = string.Empty;
            if (string.IsNullOrWhiteSpace(rawText))
                return false;

            var trimmed = rawText.Trim();
            if (!Uri.TryCreate(trimmed, UriKind.Absolute, out var uri))
                return false;

            if (!string.Equals(uri.Scheme, Uri.UriSchemeHttp, StringComparison.OrdinalIgnoreCase) &&
                !string.Equals(uri.Scheme, Uri.UriSchemeHttps, StringComparison.OrdinalIgnoreCase))
            {
                return false;
            }

            if (!NavigationHelper.IsKopolArtDomain(uri))
                return false;

            if (string.Equals(uri.Scheme, Uri.UriSchemeHttp, StringComparison.OrdinalIgnoreCase))
            {
                var builder = new UriBuilder(uri)
                {
                    Scheme = Uri.UriSchemeHttps,
                    Port = uri.IsDefaultPort ? -1 : uri.Port
                };
                uri = builder.Uri;
            }

            normalizedUrl = uri.AbsoluteUri;
            return true;
        }

        private string? TryDecodeLuminance(LuminanceSource luminance)
        {
            try
            {
                var bitmap = new BinaryBitmap(new HybridBinarizer(luminance));
                lock (_reader)
                {
                    var result = _reader.decode(bitmap, _decodeHints);
                    _reader.reset();
                    return string.IsNullOrWhiteSpace(result?.Text) ? null : result.Text.Trim();
                }
            }
            catch
            {
                return null;
            }
        }

        private static byte[] RotateYPlane90Clockwise(byte[] source, int width, int height)
        {
            var rotated = new byte[width * height];
            for (var y = 0; y < height; y++)
            {
                var rowOffset = y * width;
                var targetCol = height - 1 - y;
                for (var x = 0; x < width; x++)
                {
                    rotated[x * height + targetCol] = source[rowOffset + x];
                }
            }
            return rotated;
        }
    }
}
