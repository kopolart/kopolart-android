using KopolArt.Mobile.Models;

namespace KopolArt.Mobile.Controls
{
    public class QrCameraPreviewView : View
    {
        public static readonly BindableProperty IsScanningProperty = BindableProperty.Create(
            nameof(IsScanning),
            typeof(bool),
            typeof(QrCameraPreviewView),
            false);

        public bool IsScanning
        {
            get => (bool)GetValue(IsScanningProperty);
            set => SetValue(IsScanningProperty, value);
        }

        public event EventHandler<QrFrameEventArgs>? FrameCaptured;
        public event EventHandler<string>? CameraError;

        internal void RaiseFrameCaptured(byte[] yPlaneBytes, int width, int height)
        {
            FrameCaptured?.Invoke(this, new QrFrameEventArgs(yPlaneBytes, width, height));
        }

        internal void RaiseCameraError(string message)
        {
            CameraError?.Invoke(this, message);
        }
    }
}
