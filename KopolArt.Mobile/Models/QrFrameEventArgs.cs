namespace KopolArt.Mobile.Models
{
    public sealed class QrFrameEventArgs : EventArgs
    {
        public byte[] YPlaneBytes { get; }
        public int Width { get; }
        public int Height { get; }

        public QrFrameEventArgs(byte[] yPlaneBytes, int width, int height)
        {
            YPlaneBytes = yPlaneBytes;
            Width = width;
            Height = height;
        }
    }
}
