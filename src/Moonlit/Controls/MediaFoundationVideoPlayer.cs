using System;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Windows.Media;
using static Moonlit.Controls.MediaFoundationInterop;

namespace Moonlit.Controls;

/// <summary>
/// Hardware-accelerated WPF video player powered by Windows Media Foundation (IMFMediaEngine)
/// and D3D11/D3D9Ex shared-surface D3DImage interop.
/// Supports all codecs available on Windows 10/11 (H.264, HEVC, AV1, VP9, MKV, WebM, MP4, MOV).
/// </summary>
public sealed class MediaFoundationVideoPlayer : Grid
{
    private readonly Image _videoImage;
    private D3DImage? _d3dImage;

    private Uri? _source;
    private bool _isMuted;
    private double _volume = 1.0;
    private bool _isLooping;
    private bool _pendingPlay;
    private bool _isRenderingHooked;
    private bool _mediaOpenedRaised;
    private bool _mfStarted;
    private int _currentSessionId;

    // Native Graphics & Media Foundation state
    private IDirect3D9Ex? _d3d9;
    private IDirect3DDevice9Ex? _d3d9Device;
    private IDirect3DTexture9? _d3d9Texture;
    private IntPtr _surface9Ptr;
    private IntPtr _d3d11DevicePtr;
    private ID3D11Device? _d3d11Device;
    private IntPtr _d3d11ContextPtr;
    private IntPtr _d3d11TexturePtr;
    private object? _d3d11TextureObj;
    private IMFDXGIDeviceManager? _dxgiManager;
    private IMFMediaEngine? _mediaEngine;
    private MediaEngineNotifyCallback? _notifyCallback;

    private int _targetWidth;
    private int _targetHeight;
    private RECT _destRect;
    private MFARGB _borderColor = new() { a = 255, r = 0, g = 0, b = 0 };

    public event EventHandler? MediaOpened;
    public event EventHandler? MediaEnded;
    public event EventHandler<string>? MediaFailed;
    public Action<string>? DiagnosticTrace { get; set; }

    public MediaFoundationVideoPlayer()
    {
        Background = Brushes.Transparent;
        _videoImage = new Image
        {
            Stretch = Stretch.Uniform,
            HorizontalAlignment = HorizontalAlignment.Stretch,
            VerticalAlignment = VerticalAlignment.Stretch
        };
        RenderOptions.SetBitmapScalingMode(_videoImage, BitmapScalingMode.HighQuality);
        Children.Add(_videoImage);

        Loaded += OnControlLoaded;
        Unloaded += OnControlUnloaded;
    }

    public Uri? Source
    {
        get => _source;
        set
        {
            _source = value;
            LoadSource(value);
        }
    }

    public Stretch Stretch
    {
        get => _videoImage.Stretch;
        set => _videoImage.Stretch = value;
    }

    public bool IsMuted
    {
        get => _isMuted;
        set
        {
            _isMuted = value;
            ApplyAudioSettings();
        }
    }

    public double Volume
    {
        get => _volume;
        set
        {
            _volume = Math.Clamp(value, 0.0, 1.0);
            ApplyAudioSettings();
        }
    }

    public bool IsLooping
    {
        get => _isLooping;
        set
        {
            _isLooping = value;
            try
            {
                _mediaEngine?.SetLoop(value);
            }
            catch
            {
                // Ignore if engine is disposed
            }
        }
    }

    public TimeSpan Position
    {
        get
        {
            try
            {
                return _mediaEngine != null
                    ? TimeSpan.FromSeconds(Math.Max(0, _mediaEngine.GetCurrentTime()))
                    : TimeSpan.Zero;
            }
            catch
            {
                return TimeSpan.Zero;
            }
        }
        set
        {
            try
            {
                _mediaEngine?.SetCurrentTime(Math.Max(0, value.TotalSeconds));
            }
            catch
            {
                // Ignore if engine is not ready
            }
        }
    }

    public int NaturalVideoWidth { get; private set; }
    public int NaturalVideoHeight { get; private set; }

    public void Play()
    {
        _pendingPlay = true;

        if (_source != null && _mediaEngine == null)
        {
            LoadSource(_source);
        }

        HookRendering();

        try
        {
            if (_mediaEngine != null)
            {
                _mediaEngine.SetAutoPlay(true);
                _mediaEngine.Play();
            }
        }
        catch (Exception ex)
        {
            RaiseMediaFailed($"Unable to start playback: {ex.Message}");
        }
    }

    public void Pause()
    {
        _pendingPlay = false;
        UnhookRendering();

        try
        {
            _mediaEngine?.Pause();
        }
        catch
        {
            // Ignore if already stopped
        }
    }

    public void Stop()
    {
        _pendingPlay = false;
        UnhookRendering();

        try
        {
            if (_mediaEngine != null)
            {
                _mediaEngine.Pause();
                _mediaEngine.SetCurrentTime(0);
            }
        }
        catch
        {
            // Ignore if already closed
        }
    }

    public void Close()
    {
        _pendingPlay = false;
        _source = null;
        _currentSessionId++;
        TeardownNativeResources();
    }

    private void OnControlLoaded(object sender, RoutedEventArgs e)
    {
        if (_pendingPlay && _source != null)
        {
            if (_mediaEngine == null)
            {
                LoadSource(_source);
            }
            HookRendering();
        }
    }

    private void OnControlUnloaded(object sender, RoutedEventArgs e)
    {
        UnhookRendering();
    }

    private void LoadSource(Uri? uri)
    {
        _currentSessionId++;
        int sessionId = _currentSessionId;
        _mediaOpenedRaised = false;
        NaturalVideoWidth = 0;
        NaturalVideoHeight = 0;

        if (uri == null)
        {
            TeardownMediaEngineOnly();
            ClearImageBackBuffer();
            return;
        }

        try
        {
            EnsureGraphicsAndEngineInitialized(sessionId);

            if (_mediaEngine == null)
            {
                RaiseMediaFailed("Unable to initialize Windows Media Foundation engine.");
                return;
            }

            ApplyAudioSettings();
            _mediaEngine.SetLoop(_isLooping);
            _mediaEngine.SetAutoPlay(_pendingPlay);

            int hr = _mediaEngine.SetSource(uri.AbsoluteUri);
            if (hr < 0)
            {
                RaiseMediaFailed($"Media Foundation failed to open source (0x{hr:X8}).");
                return;
            }

            if (_pendingPlay)
            {
                HookRendering();
            }
        }
        catch (Exception ex)
        {
            RaiseMediaFailed($"Media initialization error: {ex.Message}");
        }
    }

    private void EnsureGraphicsAndEngineInitialized(int sessionId)
    {
        if (!_mfStarted)
        {
            int mfHr = MFStartup(MF_VERSION, 0);
            if (mfHr < 0)
            {
                throw new InvalidOperationException($"MFStartup failed (0x{mfHr:X8}).");
            }
            _mfStarted = true;
        }

        if (_d3d9 == null || _d3d9Device == null)
        {
            int hr9 = Direct3DCreate9Ex(D3D_SDK_VERSION, out _d3d9);
            if (hr9 < 0 || _d3d9 == null)
            {
                throw new InvalidOperationException($"Direct3DCreate9Ex failed (0x{hr9:X8}).");
            }

            var pp = new D3DPRESENT_PARAMETERS
            {
                BackBufferWidth = 1,
                BackBufferHeight = 1,
                BackBufferFormat = D3DFMT_A8R8G8B8,
                BackBufferCount = 1,
                SwapEffect = D3DSWAPEFFECT_DISCARD,
                hDeviceWindow = GetDesktopWindow(),
                Windowed = true,
                PresentationInterval = D3DPRESENT_INTERVAL_IMMEDIATE
            };

            uint flags = D3DCREATE_HARDWARE_VERTEXPROCESSING | D3DCREATE_MULTITHREADED | D3DCREATE_FPU_PRESERVE;
            int hrDev9 = _d3d9.CreateDeviceEx(0, D3DDEVTYPE_HAL, pp.hDeviceWindow, flags, ref pp, IntPtr.Zero, out _d3d9Device);
            if (hrDev9 < 0 || _d3d9Device == null)
            {
                throw new InvalidOperationException($"D3D9Ex CreateDeviceEx failed (0x{hrDev9:X8}).");
            }
        }

        if (_d3d11Device == null || _d3d11DevicePtr == IntPtr.Zero)
        {
            int hr11 = D3D11CreateDevice(
                IntPtr.Zero,
                D3D_DRIVER_TYPE_HARDWARE,
                IntPtr.Zero,
                D3D11_CREATE_DEVICE_BGRA_SUPPORT,
                IntPtr.Zero,
                0,
                D3D11_SDK_VERSION,
                out _d3d11DevicePtr,
                out _,
                out _d3d11ContextPtr);

            if (hr11 < 0 || _d3d11DevicePtr == IntPtr.Zero)
            {
                throw new InvalidOperationException($"D3D11CreateDevice failed (0x{hr11:X8}).");
            }

            _d3d11Device = (ID3D11Device)Marshal.GetObjectForIUnknown(_d3d11DevicePtr);

            if (Marshal.GetObjectForIUnknown(_d3d11DevicePtr) is ID3D10Multithread mt)
            {
                mt.SetMultithreadProtected(true);
            }
        }

        if (_dxgiManager == null)
        {
            int mgrHr = MFCreateDXGIDeviceManager(out uint resetToken, out _dxgiManager);
            if (mgrHr < 0 || _dxgiManager == null)
            {
                throw new InvalidOperationException($"MFCreateDXGIDeviceManager failed (0x{mgrHr:X8}).");
            }

            int resetHr = _dxgiManager.ResetDevice(_d3d11Device, resetToken);
            if (resetHr < 0)
            {
                throw new InvalidOperationException($"DXGI ResetDevice failed (0x{resetHr:X8}).");
            }
        }

        if (_d3dImage == null)
        {
            _d3dImage = new D3DImage();
            _d3dImage.IsFrontBufferAvailableChanged += OnFrontBufferAvailableChanged;
            _videoImage.Source = _d3dImage;
        }

        TeardownMediaEngineOnly();

        int attrHr = MFCreateAttributes(out IMFAttributes attributes, 3);
        if (attrHr < 0)
        {
            throw new InvalidOperationException($"MFCreateAttributes failed (0x{attrHr:X8}).");
        }

        _notifyCallback = new MediaEngineNotifyCallback(this, sessionId);
        Guid kCallback = MF_MEDIA_ENGINE_CALLBACK;
        Guid kDxgiMgr = MF_MEDIA_ENGINE_DXGI_MANAGER;
        Guid kOutFmt = MF_MEDIA_ENGINE_VIDEO_OUTPUT_FORMAT;

        attributes.SetUnknown(ref kCallback, _notifyCallback);
        attributes.SetUnknown(ref kDxgiMgr, _dxgiManager);
        attributes.SetUINT32(ref kOutFmt, DXGI_FORMAT_B8G8R8A8_UNORM);

        Guid clsid = CLSID_MFMediaEngineClassFactory;
        Guid iid = IID_IMFMediaEngineClassFactory;
        int coHr = CoCreateInstance(ref clsid, IntPtr.Zero, 1, ref iid, out IntPtr factoryPtr);
        if (coHr < 0 || factoryPtr == IntPtr.Zero)
        {
            throw new InvalidOperationException($"CoCreateInstance(MFMediaEngineClassFactory) failed (0x{coHr:X8}).");
        }

        try
        {
            var factory = (IMFMediaEngineClassFactory)Marshal.GetObjectForIUnknown(factoryPtr);
            factory.CreateInstance(0, attributes, out _mediaEngine);
        }
        finally
        {
            Marshal.Release(factoryPtr);
        }
    }

    private void AllocateSharedVideoSurface(int videoWidth, int videoHeight)
    {
        // Preserve aspect ratio while capping extreme resolutions (> 4K) to 3840x2160
        int targetW = Math.Clamp(videoWidth, 16, 3840);
        int targetH = Math.Clamp(videoHeight, 16, 2160);
        if (videoWidth > 3840 || videoHeight > 2160)
        {
            double scale = Math.Min(3840.0 / videoWidth, 2160.0 / videoHeight);
            targetW = Math.Max(16, (int)Math.Round(videoWidth * scale));
            targetH = Math.Max(16, (int)Math.Round(videoHeight * scale));
        }

        if (_targetWidth == targetW && _targetHeight == targetH && _d3d11TextureObj != null && _surface9Ptr != IntPtr.Zero)
        {
            return;
        }

        ReleaseSharedSurfaces();

        if (_d3d9Device == null || _d3d11Device == null || _d3dImage == null)
            return;

        IntPtr sharedHandle = IntPtr.Zero;
        int hrTex9 = _d3d9Device.CreateTexture(
            (uint)targetW,
            (uint)targetH,
            1,
            D3DUSAGE_RENDERTARGET,
            D3DFMT_A8R8G8B8,
            D3DPOOL_DEFAULT,
            out _d3d9Texture,
            ref sharedHandle);

        if (hrTex9 < 0 || _d3d9Texture == null || sharedHandle == IntPtr.Zero)
        {
            RaiseMediaFailed($"Failed to create shared D3D9 texture (0x{hrTex9:X8}).");
            return;
        }

        int hrSurf = _d3d9Texture.GetSurfaceLevel(0, out _surface9Ptr);
        if (hrSurf < 0 || _surface9Ptr == IntPtr.Zero)
        {
            RaiseMediaFailed($"Failed to acquire D3D9 surface (0x{hrSurf:X8}).");
            return;
        }

        Guid iidTex2D = IID_ID3D11Texture2D;
        int hrOpen11 = _d3d11Device.OpenSharedResource(sharedHandle, ref iidTex2D, out _d3d11TexturePtr);
        if (hrOpen11 < 0 || _d3d11TexturePtr == IntPtr.Zero)
        {
            RaiseMediaFailed($"Failed to open shared D3D11 texture (0x{hrOpen11:X8}).");
            return;
        }

        _d3d11TextureObj = Marshal.GetObjectForIUnknown(_d3d11TexturePtr);
        _targetWidth = targetW;
        _targetHeight = targetH;
        _destRect = new RECT { left = 0, top = 0, right = targetW, bottom = targetH };

        DiagnosticTrace?.Invoke($"Allocated {targetW}x{targetH}, FrontBuf={_d3dImage.IsFrontBufferAvailable}");
        AttachBackBufferToD3DImage();
    }

    private void AttachBackBufferToD3DImage()
    {
        if (_d3dImage == null || _surface9Ptr == IntPtr.Zero)
            return;

        if (_d3dImage.IsFrontBufferAvailable)
        {
            _d3dImage.Lock();
            _d3dImage.SetBackBuffer(D3DResourceType.IDirect3DSurface9, _surface9Ptr, enableSoftwareFallback: true);
            _d3dImage.Unlock();
        }
    }

    private void ClearImageBackBuffer()
    {
        if (_d3dImage == null)
            return;

        _d3dImage.Lock();
        _d3dImage.SetBackBuffer(D3DResourceType.IDirect3DSurface9, IntPtr.Zero);
        _d3dImage.Unlock();
    }

    private void OnFrontBufferAvailableChanged(object sender, DependencyPropertyChangedEventArgs e)
    {
        if (_d3dImage != null && _d3dImage.IsFrontBufferAvailable && _surface9Ptr != IntPtr.Zero)
        {
            AttachBackBufferToD3DImage();
        }
    }

    private void OnMediaEngineEvent(int sessionId, uint ev, uint param2)
    {
        if (sessionId != _currentSessionId || _mediaEngine == null)
            return;

        DiagnosticTrace?.Invoke($"MFEvent ev={ev} param2=0x{param2:X8}");

        switch (ev)
        {
            case MF_MEDIA_ENGINE_EVENT_LOADEDMETADATA:
            case MF_MEDIA_ENGINE_EVENT_LOADEDDATA:
            case MF_MEDIA_ENGINE_EVENT_CANPLAY:
            case MF_MEDIA_ENGINE_EVENT_CANPLAYTHROUGH:
            case MF_MEDIA_ENGINE_EVENT_FIRSTFRAMEREADY:
                Dispatcher.BeginInvoke(() =>
                {
                    if (sessionId != _currentSessionId || _mediaEngine == null)
                        return;

                    if (_mediaEngine.GetNativeVideoSize(out uint w, out uint h) == 0 && w > 0 && h > 0)
                    {
                        NaturalVideoWidth = (int)w;
                        NaturalVideoHeight = (int)h;
                        AllocateSharedVideoSurface((int)w, (int)h);
                    }

                    if (_pendingPlay)
                    {
                        HookRendering();
                        _mediaEngine.Play();
                    }
                    else
                    {
                        TryRenderSingleFrame();
                    }
                });
                break;

            case MF_MEDIA_ENGINE_EVENT_ENDED:
                Dispatcher.BeginInvoke(() =>
                {
                    if (sessionId != _currentSessionId)
                        return;

                    MediaEnded?.Invoke(this, EventArgs.Empty);
                });
                break;

            case MF_MEDIA_ENGINE_EVENT_ERROR:
                int extendedHr = unchecked((int)param2);
                ushort errorCode = 0;
                try
                {
                    if (_mediaEngine.GetError(out IMFMediaError? err) == 0 && err != null)
                    {
                        errorCode = err.GetErrorCode();
                        int ext = err.GetExtendedErrorCode();
                        if (ext != 0) extendedHr = ext;
                    }
                }
                catch
                {
                    // Use param2 fallback
                }

                Dispatcher.BeginInvoke(() =>
                {
                    if (sessionId != _currentSessionId)
                        return;

                    UnhookRendering();
                    RaiseMediaFailed($"Media error {errorCode} (0x{extendedHr:X8}).");
                });
                break;
        }
    }

    private void OnCompositionRendering(object? sender, EventArgs e)
    {
        TryRenderSingleFrame();
    }

    private void TryRenderSingleFrame()
    {
        if (_mediaEngine == null || _d3d11TextureObj == null || _d3dImage == null)
            return;

        if (!_d3dImage.IsFrontBufferAvailable)
            return;

        try
        {
            int tickHr = _mediaEngine.OnVideoStreamTick(out _);
            if (tickHr == 0)
            {
                int transferHr = _mediaEngine.TransferVideoFrame(_d3d11TextureObj, IntPtr.Zero, ref _destRect, ref _borderColor);
                if (transferHr == 0)
                {
                    FlushD3D11Context(_d3d11ContextPtr);

                    _d3dImage.Lock();
                    _d3dImage.AddDirtyRect(new Int32Rect(0, 0, _targetWidth, _targetHeight));
                    _d3dImage.Unlock();

                    if (!_mediaOpenedRaised)
                    {
                        _mediaOpenedRaised = true;
                        DiagnosticTrace?.Invoke("First frame transferred -> raising MediaOpened");
                        MediaOpened?.Invoke(this, EventArgs.Empty);
                    }
                }
                else
                {
                    DiagnosticTrace?.Invoke($"TransferVideoFrame hr=0x{transferHr:X8}");
                }
            }
        }
        catch
        {
            // Ignore transient device loss ticks
        }
    }

    private void ApplyAudioSettings()
    {
        if (_mediaEngine == null) return;
        try
        {
            _mediaEngine.SetMuted(_isMuted);
            _mediaEngine.SetVolume(_isMuted ? 0.0 : _volume);
        }
        catch
        {
            // Ignore if disposed
        }
    }

    private void HookRendering()
    {
        if (!_isRenderingHooked)
        {
            CompositionTarget.Rendering += OnCompositionRendering;
            _isRenderingHooked = true;
        }
    }

    private void UnhookRendering()
    {
        if (_isRenderingHooked)
        {
            CompositionTarget.Rendering -= OnCompositionRendering;
            _isRenderingHooked = false;
        }
    }

    private void RaiseMediaFailed(string message)
    {
        MediaFailed?.Invoke(this, message);
    }

    private void TeardownMediaEngineOnly()
    {
        UnhookRendering();

        if (_mediaEngine != null)
        {
            try
            {
                _mediaEngine.Shutdown();
            }
            catch
            {
                // Ignore shutdown errors
            }

            if (Marshal.IsComObject(_mediaEngine))
            {
                Marshal.ReleaseComObject(_mediaEngine);
            }
            _mediaEngine = null;
        }

        _notifyCallback = null;
    }

    private void ReleaseSharedSurfaces()
    {
        ClearImageBackBuffer();

        if (_d3d11TextureObj != null)
        {
            if (Marshal.IsComObject(_d3d11TextureObj))
            {
                Marshal.ReleaseComObject(_d3d11TextureObj);
            }
            _d3d11TextureObj = null;
        }

        if (_d3d11TexturePtr != IntPtr.Zero)
        {
            Marshal.Release(_d3d11TexturePtr);
            _d3d11TexturePtr = IntPtr.Zero;
        }

        if (_surface9Ptr != IntPtr.Zero)
        {
            Marshal.Release(_surface9Ptr);
            _surface9Ptr = IntPtr.Zero;
        }

        if (_d3d9Texture != null)
        {
            if (Marshal.IsComObject(_d3d9Texture))
            {
                Marshal.ReleaseComObject(_d3d9Texture);
            }
            _d3d9Texture = null;
        }

        _targetWidth = 0;
        _targetHeight = 0;
    }

    private void TeardownNativeResources()
    {
        TeardownMediaEngineOnly();
        ReleaseSharedSurfaces();

        if (_dxgiManager != null)
        {
            if (Marshal.IsComObject(_dxgiManager))
            {
                Marshal.ReleaseComObject(_dxgiManager);
            }
            _dxgiManager = null;
        }

        if (_d3d11Device != null)
        {
            if (Marshal.IsComObject(_d3d11Device))
            {
                Marshal.ReleaseComObject(_d3d11Device);
            }
            _d3d11Device = null;
        }

        if (_d3d11ContextPtr != IntPtr.Zero)
        {
            Marshal.Release(_d3d11ContextPtr);
            _d3d11ContextPtr = IntPtr.Zero;
        }

        if (_d3d11DevicePtr != IntPtr.Zero)
        {
            Marshal.Release(_d3d11DevicePtr);
            _d3d11DevicePtr = IntPtr.Zero;
        }

        if (_d3d9Device != null)
        {
            if (Marshal.IsComObject(_d3d9Device))
            {
                Marshal.ReleaseComObject(_d3d9Device);
            }
            _d3d9Device = null;
        }

        if (_d3d9 != null)
        {
            if (Marshal.IsComObject(_d3d9))
            {
                Marshal.ReleaseComObject(_d3d9);
            }
            _d3d9 = null;
        }

        if (_d3dImage != null)
        {
            _d3dImage.IsFrontBufferAvailableChanged -= OnFrontBufferAvailableChanged;
            _videoImage.Source = null;
            _d3dImage = null;
        }

        if (_mfStarted)
        {
            try
            {
                MFShutdown();
            }
            catch
            {
                // Ignore
            }
            _mfStarted = false;
        }
    }

    private sealed class MediaEngineNotifyCallback : IMFMediaEngineNotify
    {
        private readonly WeakReference<MediaFoundationVideoPlayer> _owner;
        private readonly int _sessionId;

        public MediaEngineNotifyCallback(MediaFoundationVideoPlayer owner, int sessionId)
        {
            _owner = new WeakReference<MediaFoundationVideoPlayer>(owner);
            _sessionId = sessionId;
        }

        public int EventNotify(uint ev, UIntPtr param1, uint param2)
        {
            if (_owner.TryGetTarget(out var target))
            {
                target.OnMediaEngineEvent(_sessionId, ev, param2);
            }
            return 0;
        }
    }
}
