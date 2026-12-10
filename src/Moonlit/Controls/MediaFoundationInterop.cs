using System;
using System.Runtime.InteropServices;

namespace Moonlit.Controls;

/// <summary>
/// Native Windows Media Foundation (IMFMediaEngine), D3D11, and D3D9Ex COM interop definitions.
/// Enables hardware-accelerated playback of all codecs installed on Windows 10/11 (H.264, HEVC, AV1, VP9, MKV, MP4, WebM).
/// </summary>
internal static class MediaFoundationInterop
{
    public const uint MF_VERSION = 0x00020070;
    public const uint D3D_SDK_VERSION = 32;
    public const uint D3D11_SDK_VERSION = 7;

    public const uint D3D11_CREATE_DEVICE_BGRA_SUPPORT = 0x20;
    public const int D3D_DRIVER_TYPE_HARDWARE = 1;

    public const uint D3DDEVTYPE_HAL = 1;
    public const uint D3DCREATE_FPU_PRESERVE = 0x00000002;
    public const uint D3DCREATE_MULTITHREADED = 0x00000004;
    public const uint D3DCREATE_HARDWARE_VERTEXPROCESSING = 0x00000040;
    public const uint D3DUSAGE_RENDERTARGET = 1;
    public const uint D3DFMT_A8R8G8B8 = 21;
    public const uint D3DPOOL_DEFAULT = 0;
    public const uint D3DSWAPEFFECT_DISCARD = 1;
    public const uint D3DPRESENT_INTERVAL_IMMEDIATE = 0x80000000;
    public const uint DXGI_FORMAT_B8G8R8A8_UNORM = 87;

    // IMFMediaEngine Events (from mfmediaengine.h)
    public const uint MF_MEDIA_ENGINE_EVENT_ABORT = 4;
    public const uint MF_MEDIA_ENGINE_EVENT_ERROR = 5;
    public const uint MF_MEDIA_ENGINE_EVENT_LOADEDMETADATA = 10;
    public const uint MF_MEDIA_ENGINE_EVENT_LOADEDDATA = 11;
    public const uint MF_MEDIA_ENGINE_EVENT_CANPLAY = 14;
    public const uint MF_MEDIA_ENGINE_EVENT_CANPLAYTHROUGH = 15;
    public const uint MF_MEDIA_ENGINE_EVENT_ENDED = 19;
    public const uint MF_MEDIA_ENGINE_EVENT_FIRSTFRAMEREADY = 1009;

    public static readonly Guid CLSID_MFMediaEngineClassFactory = new("b44392da-499b-446b-a4cb-005fead0e6d5");
    public static readonly Guid IID_IMFMediaEngineClassFactory = new("4D645ACE-26aa-4688-9be1-df3516990b93");
    public static readonly Guid IID_ID3D11Texture2D = new("6f15aaf2-d208-4e89-9ab4-489535d34f9c");
    public static readonly Guid MF_MEDIA_ENGINE_CALLBACK = new("c60381b8-83a4-41f8-a3d0-de05076849a9");
    public static readonly Guid MF_MEDIA_ENGINE_DXGI_MANAGER = new("065702da-1094-486d-8617-ee7cc4ee4648");
    public static readonly Guid MF_MEDIA_ENGINE_VIDEO_OUTPUT_FORMAT = new("5066893c-8cf9-42bc-8b8a-472212e52726");

    [StructLayout(LayoutKind.Sequential)]
    public struct RECT
    {
        public int left;
        public int top;
        public int right;
        public int bottom;
    }

    [StructLayout(LayoutKind.Sequential)]
    public struct MFARGB
    {
        public byte b;
        public byte g;
        public byte r;
        public byte a;
    }

    [StructLayout(LayoutKind.Sequential)]
    public struct D3DPRESENT_PARAMETERS
    {
        public uint BackBufferWidth;
        public uint BackBufferHeight;
        public uint BackBufferFormat;
        public uint BackBufferCount;
        public uint MultiSampleType;
        public uint MultiSampleQuality;
        public uint SwapEffect;
        public IntPtr hDeviceWindow;
        [MarshalAs(UnmanagedType.Bool)] public bool Windowed;
        [MarshalAs(UnmanagedType.Bool)] public bool EnableAutoDepthStencil;
        public uint AutoDepthStencilFormat;
        public uint Flags;
        public uint FullScreen_RefreshRateInHz;
        public uint PresentationInterval;
    }

    [DllImport("mfplat.dll")]
    public static extern int MFStartup(uint version, uint flags);

    [DllImport("mfplat.dll")]
    public static extern int MFShutdown();

    [DllImport("mfplat.dll")]
    public static extern int MFCreateAttributes(out IMFAttributes ppMFAttributes, uint cInitialSize);

    [DllImport("mfplat.dll")]
    public static extern int MFCreateDXGIDeviceManager(out uint resetToken, out IMFDXGIDeviceManager ppDeviceManager);

    [DllImport("d3d11.dll")]
    public static extern int D3D11CreateDevice(
        IntPtr pAdapter,
        int driverType,
        IntPtr software,
        uint flags,
        IntPtr pFeatureLevels,
        uint featureLevels,
        uint sdkVersion,
        out IntPtr ppDevice,
        out int pFeatureLevel,
        out IntPtr ppImmediateContext);

    [DllImport("d3d9.dll")]
    public static extern int Direct3DCreate9Ex(uint sdkVersion, out IDirect3D9Ex d3d9);

    [DllImport("ole32.dll")]
    public static extern int CoCreateInstance(
        ref Guid rclsid,
        IntPtr pUnkOuter,
        uint dwClsContext,
        ref Guid riid,
        out IntPtr ppv);

    [DllImport("user32.dll")]
    public static extern IntPtr GetDesktopWindow();

    [UnmanagedFunctionPointer(CallingConvention.StdCall)]
    private delegate void D3D11ContextFlushDelegate(IntPtr contextPtr);

    public static void FlushD3D11Context(IntPtr contextPtr)
    {
        if (contextPtr == IntPtr.Zero) return;
        IntPtr vtable = Marshal.ReadIntPtr(contextPtr);
        // ID3D11DeviceContext::Flush is at zero-based vtable slot 111
        IntPtr flushPtr = Marshal.ReadIntPtr(vtable, 111 * IntPtr.Size);
        var flush = Marshal.GetDelegateForFunctionPointer<D3D11ContextFlushDelegate>(flushPtr);
        flush(contextPtr);
    }

    [ComImport, Guid("2cd2d921-c447-44a7-a13c-4adabfc247e3"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    public interface IMFAttributes
    {
        int GetItem(ref Guid guidKey, IntPtr pValue);
        int GetItemType(ref Guid guidKey, out int pType);
        int CompareItem(ref Guid guidKey, IntPtr Value, out bool pbResult);
        int Compare(IMFAttributes pTheirs, int MatchType, out bool pbResult);
        int GetUINT32(ref Guid guidKey, out uint punValue);
        int GetUINT64(ref Guid guidKey, out ulong punValue);
        int GetDouble(ref Guid guidKey, out double pfValue);
        int GetGUID(ref Guid guidKey, out Guid pguidValue);
        int GetStringLength(ref Guid guidKey, out uint pcchLength);
        int GetString(ref Guid guidKey, IntPtr pwszValue, uint cchBufSize, out uint pcchLength);
        int GetAllocatedString(ref Guid guidKey, out IntPtr ppwszValue, out uint pcchLength);
        int GetBlobSize(ref Guid guidKey, out uint pcbBlobSize);
        int GetBlob(ref Guid guidKey, byte[] pBuf, uint cbBufSize, out uint pcbBlobSize);
        int GetAllocatedBlob(ref Guid guidKey, out IntPtr ppBuf, out uint pcbSize);
        int GetUnknown(ref Guid guidKey, ref Guid riid, out IntPtr ppv);
        int SetItem(ref Guid guidKey, IntPtr Value);
        int DeleteItem(ref Guid guidKey);
        int DeleteAllItems();
        int SetUINT32(ref Guid guidKey, uint unValue);
        int SetUINT64(ref Guid guidKey, ulong unValue);
        int SetDouble(ref Guid guidKey, double fValue);
        int SetGUID(ref Guid guidKey, ref Guid guidValue);
        int SetString(ref Guid guidKey, [MarshalAs(UnmanagedType.LPWStr)] string wszValue);
        int SetBlob(ref Guid guidKey, byte[] pBuf, uint cbBufSize);
        int SetUnknown(ref Guid guidKey, [MarshalAs(UnmanagedType.IUnknown)] object pUnknown);
    }

    [ComImport, Guid("eb533d5d-2db6-40f8-97a9-494692014f07"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    public interface IMFDXGIDeviceManager
    {
        int CloseDeviceHandle(IntPtr hDevice);
        int GetVideoService(IntPtr hDevice, ref Guid riid, out IntPtr ppService);
        int LockDevice(IntPtr hDevice, ref Guid riid, out IntPtr ppUnkDevice, bool fBlock);
        int OpenDeviceHandle(out IntPtr phDevice);
        int ResetDevice([MarshalAs(UnmanagedType.IUnknown)] object pUnkDevice, uint resetToken);
        int TestDevice(IntPtr hDevice);
        int UnlockDevice(IntPtr hDevice, bool fSaveState);
    }

    [ComImport, Guid("fee7c112-e776-42b5-9bbf-0048524e2bd5"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    public interface IMFMediaEngineNotify
    {
        [PreserveSig]
        int EventNotify(uint ev, UIntPtr param1, uint param2);
    }

    [ComImport, Guid("fc0e10d2-ab2a-4501-a951-06bb1075184c"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    public interface IMFMediaError
    {
        [PreserveSig]
        ushort GetErrorCode();
        [PreserveSig]
        int GetExtendedErrorCode();
        int SetErrorCode(int error);
    }

    [ComImport, Guid("4D645ACE-26aa-4688-9be1-df3516990b93"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    public interface IMFMediaEngineClassFactory
    {
        int CreateInstance(uint dwFlags, IMFAttributes pAttr, out IMFMediaEngine ppPlayer);
    }

    [ComImport, Guid("98a1b0bb-03eb-4935-ae7c-93c1fa0e1c93"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    public interface IMFMediaEngine
    {
        [PreserveSig] int GetError(out IMFMediaError? ppError);
        int SetErrorCode(int error);
        int SetSourceElements(IntPtr pSrcEls);
        [PreserveSig] int SetSource([MarshalAs(UnmanagedType.BStr)] string pUrl);
        int GetCurrentSource(out IntPtr ppUrl);
        [PreserveSig] ushort GetNetworkState();
        int GetPreload();
        int SetPreload(int Preload);
        int GetBuffered(out IntPtr ppBuffered);
        [PreserveSig] int Load();
        int CanPlayType([MarshalAs(UnmanagedType.BStr)] string type, out int pAnswer);
        [PreserveSig] ushort GetReadyState();
        [PreserveSig] [return: MarshalAs(UnmanagedType.Bool)] bool IsSeeking();
        [PreserveSig] double GetCurrentTime();
        [PreserveSig] int SetCurrentTime(double seekTime);
        [PreserveSig] double GetStartTime();
        [PreserveSig] double GetDuration();
        [PreserveSig] [return: MarshalAs(UnmanagedType.Bool)] bool IsPaused();
        [PreserveSig] double GetDefaultPlaybackRate();
        int SetDefaultPlaybackRate(double Rate);
        [PreserveSig] double GetPlaybackRate();
        int SetPlaybackRate(double Rate);
        int GetPlayed(out IntPtr ppPlayed);
        int GetSeekable(out IntPtr ppSeekable);
        [PreserveSig] [return: MarshalAs(UnmanagedType.Bool)] bool IsEnded();
        [PreserveSig] [return: MarshalAs(UnmanagedType.Bool)] bool GetAutoPlay();
        [PreserveSig] int SetAutoPlay([MarshalAs(UnmanagedType.Bool)] bool AutoPlay);
        [PreserveSig] [return: MarshalAs(UnmanagedType.Bool)] bool GetLoop();
        [PreserveSig] int SetLoop([MarshalAs(UnmanagedType.Bool)] bool Loop);
        [PreserveSig] int Play();
        [PreserveSig] int Pause();
        [PreserveSig] [return: MarshalAs(UnmanagedType.Bool)] bool GetMuted();
        [PreserveSig] int SetMuted([MarshalAs(UnmanagedType.Bool)] bool Muted);
        [PreserveSig] double GetVolume();
        [PreserveSig] int SetVolume(double Volume);
        [PreserveSig] [return: MarshalAs(UnmanagedType.Bool)] bool HasVideo();
        [PreserveSig] [return: MarshalAs(UnmanagedType.Bool)] bool HasAudio();
        [PreserveSig] int GetNativeVideoSize(out uint cx, out uint cy);
        [PreserveSig] int GetVideoAspectRatio(out uint cx, out uint cy);
        [PreserveSig] int Shutdown();
        [PreserveSig] int TransferVideoFrame([MarshalAs(UnmanagedType.IUnknown)] object pDstSurf, IntPtr pSrc, ref RECT pDst, ref MFARGB pBorderClr);
        [PreserveSig] int OnVideoStreamTick(out long pPts);
    }

    [ComImport, Guid("02177241-69FC-400C-8FF1-93A44DF6861D"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    public interface IDirect3D9Ex
    {
        void S3(); void S4(); void S5(); void S6(); void S7(); void S8(); void S9(); void S10();
        void S11(); void S12(); void S13(); void S14(); void S15(); void S16();
        void S17(); void S18(); void S19();
        [PreserveSig]
        int CreateDeviceEx(
            uint adapter,
            uint deviceType,
            IntPtr hFocusWindow,
            uint behaviorFlags,
            ref D3DPRESENT_PARAMETERS pPresentationParameters,
            IntPtr pFullscreenDisplayMode,
            out IDirect3DDevice9Ex ppReturnedDeviceInterface);
    }

    [ComImport, Guid("B18B10CE-2649-405a-870F-95F777D4313A"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    public interface IDirect3DDevice9Ex
    {
        void S3(); void S4(); void S5(); void S6(); void S7(); void S8(); void S9(); void S10();
        void S11(); void S12(); void S13(); void S14(); void S15(); void S16(); void S17(); void S18();
        void S19(); void S20(); void S21(); void S22();
        [PreserveSig]
        int CreateTexture(
            uint width,
            uint height,
            uint levels,
            uint usage,
            uint format,
            uint pool,
            out IDirect3DTexture9 ppTexture,
            ref IntPtr pSharedHandle);
    }

    [ComImport, Guid("85C31227-3DE5-4f00-9B3A-F11AC38C18B5"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    public interface IDirect3DTexture9
    {
        void S3(); void S4(); void S5(); void S6(); void S7(); void S8(); void S9(); void S10();
        void S11(); void S12(); void S13(); void S14(); void S15(); void S16(); void S17();
        [PreserveSig]
        int GetSurfaceLevel(uint level, out IntPtr ppSurfaceLevel);
    }

    [ComImport, Guid("db6f6ddb-ac77-4e88-8253-819df9bbf140"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    public interface ID3D11Device
    {
        void S3(); void S4(); void S5(); void S6(); void S7(); void S8(); void S9(); void S10();
        void S11(); void S12(); void S13(); void S14(); void S15(); void S16(); void S17(); void S18();
        void S19(); void S20(); void S21(); void S22(); void S23(); void S24(); void S25(); void S26();
        void S27();
        [PreserveSig]
        int OpenSharedResource(IntPtr hResource, ref Guid returnedInterface, out IntPtr ppResource);
    }

    [ComImport, Guid("9B7E4E00-342C-4106-A19F-4F2704F689F0"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    public interface ID3D10Multithread
    {
        [PreserveSig] void Enter();
        [PreserveSig] void Leave();
        [PreserveSig]
        [return: MarshalAs(UnmanagedType.Bool)]
        bool SetMultithreadProtected([MarshalAs(UnmanagedType.Bool)] bool bMTProtect);
        [PreserveSig]
        [return: MarshalAs(UnmanagedType.Bool)]
        bool GetMultithreadProtected();
    }
}
