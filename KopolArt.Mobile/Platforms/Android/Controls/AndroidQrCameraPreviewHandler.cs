using Android.Content.PM;
using Android.Graphics;
using Android.Hardware.Camera2;
using Android.Hardware.Camera2.Params;
using Android.Media;
using Android.OS;
using Android.Views;
using AndroidX.Core.Content;
using KopolArt.Mobile.Controls;
using Microsoft.Maui.Handlers;

namespace KopolArt.Mobile.Platforms.Android.Controls
{
    public sealed class AndroidQrCameraPreviewHandler : ViewHandler<QrCameraPreviewView, TextureView>
    {
        public static readonly IPropertyMapper<QrCameraPreviewView, AndroidQrCameraPreviewHandler> PropertyMapper =
            new PropertyMapper<QrCameraPreviewView, AndroidQrCameraPreviewHandler>(ViewMapper)
            {
                [nameof(QrCameraPreviewView.IsScanning)] = MapIsScanning
            };

        private CameraManager? _cameraManager;
        private CameraDevice? _cameraDevice;
        private CameraCaptureSession? _captureSession;
        private ImageReader? _imageReader;
        private Surface? _previewSurface;
        private HandlerThread? _backgroundThread;
        private Handler? _backgroundHandler;

        private SurfaceListener? _surfaceListener;
        private CameraStateCallback? _cameraStateCallback;
        private SessionStateCallback? _sessionStateCallback;
        private ImageAvailableListener? _imageAvailableListener;

        private bool _surfaceReady;
        private bool _isStarting;
        private int _previewWidth = 1280;
        private int _previewHeight = 720;
        private int _sensorOrientation = 90;
        private long _lastFrameTicks;
        private readonly object _stateLock = new();

        public AndroidQrCameraPreviewHandler() : base(PropertyMapper)
        {
        }

        protected override TextureView CreatePlatformView()
        {
            var textureView = new TextureView(Context);
            _surfaceListener = new SurfaceListener(this);
            textureView.SurfaceTextureListener = _surfaceListener;
            return textureView;
        }

        protected override void ConnectHandler(TextureView platformView)
        {
            base.ConnectHandler(platformView);
            _cameraManager = Context.GetSystemService(global::Android.Content.Context.CameraService) as CameraManager;
            if (platformView.IsAvailable)
            {
                _surfaceReady = true;
                if (VirtualView?.IsScanning == true)
                {
                    StartCamera();
                }
            }
        }

        protected override void DisconnectHandler(TextureView platformView)
        {
            StopCamera();
            if (_surfaceListener != null)
            {
                platformView.SurfaceTextureListener = null;
                _surfaceListener.Dispose();
                _surfaceListener = null;
            }
            base.DisconnectHandler(platformView);
        }

        private static void MapIsScanning(AndroidQrCameraPreviewHandler handler, QrCameraPreviewView view)
        {
            if (view.IsScanning)
            {
                handler.StartCamera();
            }
            else
            {
                handler.StopCamera();
            }
        }

        private void OnSurfaceAvailable(int width, int height)
        {
            _surfaceReady = true;
            UpdateTextureTransform(width, height);
            if (VirtualView?.IsScanning == true)
            {
                StartCamera();
            }
        }

        private void OnSurfaceSizeChanged(int width, int height)
        {
            UpdateTextureTransform(width, height);
        }

        private void OnSurfaceDestroyed()
        {
            _surfaceReady = false;
            StopCamera();
        }

        private void StartCamera()
        {
            lock (_stateLock)
            {
                if (!_surfaceReady || _cameraDevice != null || _isStarting)
                    return;

                if (ContextCompat.CheckSelfPermission(Context, global::Android.Manifest.Permission.Camera) != Permission.Granted)
                    return;

                var textureView = PlatformView;
                if (textureView?.SurfaceTexture == null || _cameraManager == null)
                    return;

                _isStarting = true;
            }

            try
            {
                var cameraId = SelectBackCameraId();
                if (string.IsNullOrEmpty(cameraId))
                {
                    ResetStarting();
                    VirtualView?.RaiseCameraError("دوربینی روی دستگاه پیدا نشد.");
                    return;
                }

                ConfigureSizes(cameraId);
                StartBackgroundThread();

                var analysisWidth = Math.Min(_previewWidth, 1280);
                var analysisHeight = Math.Min(_previewHeight, 960);

                _imageReader = ImageReader.NewInstance(analysisWidth, analysisHeight, ImageFormatType.Yuv420888, 2);
                _imageAvailableListener = new ImageAvailableListener(this);
                _imageReader.SetOnImageAvailableListener(_imageAvailableListener, _backgroundHandler);

                _cameraStateCallback = new CameraStateCallback(this);
                _cameraManager!.OpenCamera(cameraId, _cameraStateCallback, _backgroundHandler);
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"[AndroidQrCameraPreview] StartCamera error: {ex.Message}");
                StopCamera();
                VirtualView?.RaiseCameraError("امکان باز کردن دوربین وجود ندارد.");
            }
        }

        private void ResetStarting()
        {
            lock (_stateLock)
            {
                _isStarting = false;
            }
        }

        private void StopCamera()
        {
            lock (_stateLock)
            {
                _isStarting = false;
            }

            try
            {
                _captureSession?.Close();
            }
            catch { }
            _captureSession = null;

            try
            {
                _cameraDevice?.Close();
            }
            catch { }
            _cameraDevice = null;

            try
            {
                _imageReader?.Close();
            }
            catch { }
            _imageReader = null;

            try
            {
                _previewSurface?.Release();
            }
            catch { }
            _previewSurface = null;

            _imageAvailableListener?.Dispose();
            _imageAvailableListener = null;

            _sessionStateCallback?.Dispose();
            _sessionStateCallback = null;

            _cameraStateCallback?.Dispose();
            _cameraStateCallback = null;

            StopBackgroundThread();
        }

        private string? SelectBackCameraId()
        {
            if (_cameraManager == null)
                return null;

            var ids = _cameraManager.GetCameraIdList();
            if (ids == null || ids.Length == 0)
                return null;

            foreach (var id in ids)
            {
                var chars = _cameraManager.GetCameraCharacteristics(id);
                var facing = chars.Get(CameraCharacteristics.LensFacing) as Java.Lang.Integer;
                if (facing != null && facing.IntValue() == (int)LensFacing.Back)
                {
                    return id;
                }
            }

            return ids[0];
        }

        private void ConfigureSizes(string cameraId)
        {
            if (_cameraManager == null)
                return;

            var chars = _cameraManager.GetCameraCharacteristics(cameraId);
            if (chars.Get(CameraCharacteristics.SensorOrientation) is Java.Lang.Integer orientation)
            {
                _sensorOrientation = orientation.IntValue();
            }

            if (chars.Get(CameraCharacteristics.ScalerStreamConfigurationMap) is StreamConfigurationMap map)
            {
                var sizes = map.GetOutputSizes((int)ImageFormatType.Yuv420888);
                if (sizes != null && sizes.Length > 0)
                {
                    var chosen = sizes
                        .Where(s => s.Width >= 640 && s.Width <= 1280 && s.Height >= 480)
                        .OrderBy(s => Math.Abs((s.Width * s.Height) - (1280 * 720)))
                        .FirstOrDefault() ?? sizes[0];

                    _previewWidth = chosen.Width;
                    _previewHeight = chosen.Height;
                }
            }

            MainThread.BeginInvokeOnMainThread(() =>
            {
                var tv = PlatformView;
                if (tv != null)
                {
                    UpdateTextureTransform(tv.Width, tv.Height);
                }
            });
        }

        private void UpdateTextureTransform(int viewWidth, int viewHeight)
        {
            var textureView = PlatformView;
            if (textureView == null || viewWidth <= 0 || viewHeight <= 0 || _previewWidth <= 0 || _previewHeight <= 0)
                return;

            var swapDimensions = _sensorOrientation == 90 || _sensorOrientation == 270;
            float bufferW = swapDimensions ? _previewHeight : _previewWidth;
            float bufferH = swapDimensions ? _previewWidth : _previewHeight;

            var scaleX = 1f;
            var scaleY = 1f;
            var bufferRatio = bufferW / bufferH;
            var viewRatio = (float)viewWidth / viewHeight;

            if (bufferRatio > viewRatio)
            {
                scaleX = bufferRatio / viewRatio;
            }
            else
            {
                scaleY = viewRatio / bufferRatio;
            }

            using var matrix = new global::Android.Graphics.Matrix();
            matrix.SetScale(scaleX, scaleY, viewWidth / 2f, viewHeight / 2f);
            textureView.SetTransform(matrix);
        }

        private void OnCameraOpened(CameraDevice camera)
        {
            lock (_stateLock)
            {
                _cameraDevice = camera;
                _isStarting = false;
            }

            try
            {
                var textureView = PlatformView;
                var surfaceTexture = textureView?.SurfaceTexture;
                if (surfaceTexture == null || _imageReader?.Surface == null)
                    return;

                surfaceTexture.SetDefaultBufferSize(_previewWidth, _previewHeight);
                _previewSurface = new Surface(surfaceTexture);

                var previewBuilder = camera.CreateCaptureRequest(CameraTemplate.Preview);
                previewBuilder.AddTarget(_previewSurface);
                previewBuilder.AddTarget(_imageReader.Surface);
                if (CaptureRequest.ControlAfMode != null)
                {
                    previewBuilder.Set(CaptureRequest.ControlAfMode, (int)ControlAFMode.ContinuousPicture);
                }

                _sessionStateCallback = new SessionStateCallback(this, previewBuilder);

                if (OperatingSystem.IsAndroidVersionAtLeast(28))
                {
                    var outputs = new List<OutputConfiguration>
                    {
                        new OutputConfiguration(_previewSurface),
                        new OutputConfiguration(_imageReader.Surface)
                    };
                    var sessionConfig = new SessionConfiguration(
                        (int)SessionType.Regular,
                        outputs,
                        Context.MainExecutor!,
                        _sessionStateCallback);
                    camera.CreateCaptureSession(sessionConfig);
                }
                else
                {
#pragma warning disable CA1422
                    camera.CreateCaptureSession(
                        new List<Surface> { _previewSurface, _imageReader.Surface },
                        _sessionStateCallback,
                        _backgroundHandler);
#pragma warning restore CA1422
                }
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"[AndroidQrCameraPreview] OnCameraOpened error: {ex.Message}");
                StopCamera();
            }
        }

        private void OnSessionConfigured(CameraCaptureSession session, CaptureRequest.Builder previewBuilder)
        {
            if (_cameraDevice == null)
                return;

            try
            {
                _captureSession = session;
                session.SetRepeatingRequest(previewBuilder.Build(), null, _backgroundHandler);
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"[AndroidQrCameraPreview] SetRepeatingRequest error: {ex.Message}");
            }
        }

        private void OnImageAvailable(ImageReader reader)
        {
            global::Android.Media.Image? image = null;
            try
            {
                image = reader.AcquireLatestImage();
                if (image == null)
                    return;

                var now = global::System.Environment.TickCount64;
                if (now - _lastFrameTicks < 220)
                    return;
                _lastFrameTicks = now;

                var planes = image.GetPlanes();
                if (planes == null || planes.Length == 0)
                    return;

                var yPlane = planes[0];
                var buffer = yPlane.Buffer;
                if (buffer == null)
                    return;

                var width = image.Width;
                var height = image.Height;
                var rowStride = yPlane.RowStride;
                var pixelStride = yPlane.PixelStride;

                var yBytes = new byte[width * height];
                buffer.Rewind();

                if (pixelStride == 1 && rowStride == width)
                {
                    buffer.Get(yBytes, 0, yBytes.Length);
                }
                else if (pixelStride == 1)
                {
                    var rowBuffer = new byte[rowStride];
                    for (var row = 0; row < height; row++)
                    {
                        var remaining = Math.Min(rowStride, buffer.Remaining());
                        if (remaining <= 0) break;
                        buffer.Get(rowBuffer, 0, remaining);
                        Buffer.BlockCopy(rowBuffer, 0, yBytes, row * width, Math.Min(width, remaining));
                    }
                }
                else
                {
                    var all = new byte[buffer.Remaining()];
                    buffer.Get(all, 0, all.Length);
                    for (var row = 0; row < height; row++)
                    {
                        var rowStart = row * rowStride;
                        for (var col = 0; col < width; col++)
                        {
                            var idx = rowStart + (col * pixelStride);
                            if (idx < all.Length)
                                yBytes[(row * width) + col] = all[idx];
                        }
                    }
                }

                VirtualView?.RaiseFrameCaptured(yBytes, width, height);
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"[AndroidQrCameraPreview] OnImageAvailable error: {ex.Message}");
            }
            finally
            {
                image?.Close();
            }
        }

        private void StartBackgroundThread()
        {
            if (_backgroundThread != null)
                return;

            _backgroundThread = new HandlerThread("KopolArtQrCamera");
            _backgroundThread.Start();
            if (_backgroundThread.Looper != null)
            {
                _backgroundHandler = new Handler(_backgroundThread.Looper);
            }
        }

        private void StopBackgroundThread()
        {
            if (_backgroundThread == null)
                return;

            try
            {
                _backgroundThread.QuitSafely();
                _backgroundThread.Join(300);
            }
            catch { }
            finally
            {
                _backgroundThread.Dispose();
                _backgroundThread = null;
                _backgroundHandler?.Dispose();
                _backgroundHandler = null;
            }
        }

        private sealed class SurfaceListener : Java.Lang.Object, TextureView.ISurfaceTextureListener
        {
            private readonly WeakReference<AndroidQrCameraPreviewHandler> _owner;

            public SurfaceListener(AndroidQrCameraPreviewHandler owner)
            {
                _owner = new WeakReference<AndroidQrCameraPreviewHandler>(owner);
            }

            public void OnSurfaceTextureAvailable(SurfaceTexture surface, int width, int height)
            {
                if (_owner.TryGetTarget(out var owner))
                    owner.OnSurfaceAvailable(width, height);
            }

            public bool OnSurfaceTextureDestroyed(SurfaceTexture surface)
            {
                if (_owner.TryGetTarget(out var owner))
                    owner.OnSurfaceDestroyed();
                return true;
            }

            public void OnSurfaceTextureSizeChanged(SurfaceTexture surface, int width, int height)
            {
                if (_owner.TryGetTarget(out var owner))
                    owner.OnSurfaceSizeChanged(width, height);
            }

            public void OnSurfaceTextureUpdated(SurfaceTexture surface) { }
        }

        private sealed class CameraStateCallback : CameraDevice.StateCallback
        {
            private readonly WeakReference<AndroidQrCameraPreviewHandler> _owner;

            public CameraStateCallback(AndroidQrCameraPreviewHandler owner)
            {
                _owner = new WeakReference<AndroidQrCameraPreviewHandler>(owner);
            }

            public override void OnOpened(CameraDevice camera)
            {
                if (_owner.TryGetTarget(out var owner))
                    owner.OnCameraOpened(camera);
                else
                    camera.Close();
            }

            public override void OnDisconnected(CameraDevice camera)
            {
                camera.Close();
                if (_owner.TryGetTarget(out var owner))
                    owner.StopCamera();
            }

            public override void OnError(CameraDevice camera, CameraError error)
            {
                camera.Close();
                if (_owner.TryGetTarget(out var owner))
                {
                    owner.StopCamera();
                    owner.VirtualView?.RaiseCameraError("خطا در اتصال به دوربین رخ داد.");
                }
            }
        }

        private sealed class SessionStateCallback : CameraCaptureSession.StateCallback
        {
            private readonly WeakReference<AndroidQrCameraPreviewHandler> _owner;
            private readonly CaptureRequest.Builder _previewBuilder;

            public SessionStateCallback(AndroidQrCameraPreviewHandler owner, CaptureRequest.Builder previewBuilder)
            {
                _owner = new WeakReference<AndroidQrCameraPreviewHandler>(owner);
                _previewBuilder = previewBuilder;
            }

            public override void OnConfigured(CameraCaptureSession session)
            {
                if (_owner.TryGetTarget(out var owner))
                    owner.OnSessionConfigured(session, _previewBuilder);
            }

            public override void OnConfigureFailed(CameraCaptureSession session)
            {
                if (_owner.TryGetTarget(out var owner))
                {
                    owner.StopCamera();
                    owner.VirtualView?.RaiseCameraError("پیکربندی دوربین ناموفق بود.");
                }
            }
        }

        private sealed class ImageAvailableListener : Java.Lang.Object, ImageReader.IOnImageAvailableListener
        {
            private readonly WeakReference<AndroidQrCameraPreviewHandler> _owner;

            public ImageAvailableListener(AndroidQrCameraPreviewHandler owner)
            {
                _owner = new WeakReference<AndroidQrCameraPreviewHandler>(owner);
            }

            public void OnImageAvailable(ImageReader? reader)
            {
                if (reader != null && _owner.TryGetTarget(out var owner))
                    owner.OnImageAvailable(reader);
            }
        }
    }
}
