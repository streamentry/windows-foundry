using System.Runtime.InteropServices;
using System.Runtime.InteropServices.WindowsRuntime;
using Windows.Graphics.Capture;
using Windows.Graphics.DirectX;
using Windows.Graphics.DirectX.Direct3D11;
using Windows.Graphics.Imaging;

namespace ScreenClip.Windows;

/// <summary>
/// Captures one window through Windows.Graphics.Capture: the window's own composition surface, so GPU-rendered content
/// is included and windows covering it are not. Measured: PrintWindow returned a white client area for a hardware-
/// rendered WPF window, which is why this path exists.
/// </summary>
public static partial class GraphicsCapture
{
    private static readonly Guid InteropIid = new("3628E81B-3CAC-4C60-B7F4-23CE0E0C3356");
    private static readonly Guid ItemIid = new("79C3F95B-31F7-4EC2-A464-632EF5D30760");
    private static readonly Guid DxgiDeviceIid = new("54EC77FA-1377-44E6-8C32-88FD5F44C84C");

    public static bool IsAvailable => GraphicsCaptureSession.IsSupported();

    public static async Task<(byte[] Bgra, int Width, int Height)> CaptureAsync(nint hwnd, TimeSpan timeout, CancellationToken token = default)
    {
        if (!IsWindow(hwnd)) throw new InvalidOperationException("The window no longer exists.");
        if (IsIconic(hwnd)) throw new InvalidOperationException("The window is minimized; restore it and capture again.");
        var item = CreateItem(hwnd);
        using var device = CreateDevice();
        using var pool = Direct3D11CaptureFramePool.CreateFreeThreaded(device.Value, DirectXPixelFormat.B8G8R8A8UIntNormalized, 1, item.Size);
        using var session = pool.CreateCaptureSession(item);
        session.IsCursorCaptureEnabled = false;
        var arrived = new TaskCompletionSource<Direct3D11CaptureFrame>(TaskCreationOptions.RunContinuationsAsynchronously);
        pool.FrameArrived += (p, _) => { var f = p.TryGetNextFrame(); if (f is not null && !arrived.TrySetResult(f)) f.Dispose(); };
        session.StartCapture();
        using var frame = await arrived.Task.WaitAsync(timeout, token).ConfigureAwait(false);
        using var bitmap = await SoftwareBitmap.CreateCopyFromSurfaceAsync(frame.Surface, BitmapAlphaMode.Premultiplied);
        int w = Math.Min(bitmap.PixelWidth, frame.ContentSize.Width), h = Math.Min(bitmap.PixelHeight, frame.ContentSize.Height);
        var full = new byte[bitmap.PixelWidth * bitmap.PixelHeight * 4];
        bitmap.CopyToBuffer(full.AsBuffer());
        var result = new byte[w * h * 4];
        for (int y = 0; y < h; y++) Buffer.BlockCopy(full, y * bitmap.PixelWidth * 4, result, y * w * 4, w * 4);
        for (int i = 3; i < result.Length; i += 4) result[i] = 255;
        return (result, w, h);
    }

    private static unsafe GraphicsCaptureItem CreateItem(nint hwnd)
    {
        var factory = WinRT.ActivationFactory.Get("Windows.Graphics.Capture.GraphicsCaptureItem", InteropIid);
        nint interop = factory.ThisPtr, raw = 0;
        Guid iid = ItemIid;
        // IGraphicsCaptureItemInterop::CreateForWindow is vtable slot 3 (after IUnknown).
        var create = (delegate* unmanaged[Stdcall]<nint, nint, Guid*, nint*, int>)(*(nint**)interop)[3];
        Marshal.ThrowExceptionForHR(create(interop, hwnd, &iid, &raw));
        try { return GraphicsCaptureItem.FromAbi(raw); }
        finally { Marshal.Release(raw); }
    }

    private sealed class Device(IDirect3DDevice value) : IDisposable
    {
        public IDirect3DDevice Value { get; } = value;
        public void Dispose() => (Value as IDisposable)?.Dispose();
    }

    private static Device CreateDevice()
    {
        // Hardware first, WARP (software) when there is no GPU, e.g. on CI runners.
        foreach (int driver in new[] { 1, 5 })
        {
            if (D3D11CreateDevice(0, driver, 0, 0x20, 0, 0, 7, out nint d3d, out _, out nint context) < 0) continue;
            try
            {
                Guid dxgiIid = DxgiDeviceIid;
                Marshal.ThrowExceptionForHR(Marshal.QueryInterface(d3d, in dxgiIid, out nint dxgi));
                try
                {
                    Marshal.ThrowExceptionForHR(CreateDirect3D11DeviceFromDXGIDevice(dxgi, out nint inspectable));
                    try { return new(WinRT.MarshalInterface<IDirect3DDevice>.FromAbi(inspectable)); }
                    finally { Marshal.Release(inspectable); }
                }
                finally { Marshal.Release(dxgi); }
            }
            finally { Marshal.Release(d3d); if (context != 0) Marshal.Release(context); }
        }
        throw new InvalidOperationException("No Direct3D device is available for capture.");
    }

    [LibraryImport("d3d11.dll")] private static partial int D3D11CreateDevice(nint adapter, int driverType, nint software, uint flags, nint levels, uint count, uint sdk, out nint device, out int level, out nint context);
    [LibraryImport("d3d11.dll")] private static partial int CreateDirect3D11DeviceFromDXGIDevice(nint dxgiDevice, out nint graphicsDevice);
    [LibraryImport("user32.dll")][return: MarshalAs(UnmanagedType.Bool)] private static partial bool IsWindow(nint hwnd);
    [LibraryImport("user32.dll")][return: MarshalAs(UnmanagedType.Bool)] private static partial bool IsIconic(nint hwnd);
}
