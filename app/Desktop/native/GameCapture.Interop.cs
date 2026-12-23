#nullable enable
using System;
using System.Runtime.InteropServices;

namespace Tide;

// ABI subset for Windows.Graphics.Capture, Direct3D11 and the Win32 interop factories.
// Slot numbers are from the Windows SDK interfaces, including IUnknown/IInspectable.
public sealed partial class GameCapture
{
    private static readonly Guid ItemInterop = new("3628E81B-3CAC-4C60-B7F4-23CE0E0C3356");
    private static readonly Guid CaptureItem = new("79C3F95B-31F7-4EC2-A464-632EF5D30760");
    private static readonly Guid PoolStatics2 = new("589B103F-6BBC-5DF5-A991-02E28B3B66D5");
    private static Guid Session2 = new("2C39AE40-7D2E-5044-804E-8B6799D4CF9E");
    private static Guid Session5 = new("67C0EA62-1F85-5061-925A-239BE0AC09CB");
    private static readonly Guid DxgiDevice = new("54EC77FA-1377-44E6-8C32-88FD5F44C84C");
    private static readonly Guid DxgiAccess = new("A9B3D012-3DF2-4EE3-B8D1-8695F457D3C1");
    private static readonly Guid Texture2D = new("6F15AAF2-D208-4E89-9AB4-489535D34F9C");
    private static Guid Closable = new("30D5A829-7FA4-4026-83BB-D75BAE4EA99E");

    [StructLayout(LayoutKind.Sequential)] private struct Size { public int Width, Height; }
    [StructLayout(LayoutKind.Sequential)] private struct Point { public int X, Y; }
    [StructLayout(LayoutKind.Sequential)] private struct Rect { public int Left, Top, Right, Bottom; }
    [StructLayout(LayoutKind.Sequential)] private struct TextureDesc
    {
        public uint Width, Height, MipLevels, ArraySize, Format, SampleCount, SampleQuality;
        public uint Usage, BindFlags, CpuAccessFlags, MiscFlags;
    }
    [StructLayout(LayoutKind.Sequential)] private struct Mapping { public IntPtr Data; public uint RowPitch, DepthPitch; }

    private delegate int CreateForWindow(IntPtr factory, IntPtr hwnd, in Guid id, out IntPtr item);
    private delegate int GetSize(IntPtr instance, out Size size);
    private delegate int CreatePool(IntPtr factory, IntPtr device, int format, int bufferCount, Size size, out IntPtr pool);
    private delegate int CreateSession(IntPtr pool, IntPtr item, out IntPtr session);
    private delegate int SetFlag(IntPtr instance, byte value);
    private delegate int SetInterval(IntPtr instance, long ticks);
    private delegate int Invoke(IntPtr instance);
    private delegate int GetObject(IntPtr instance, out IntPtr value);
    private delegate int GetInterface(IntPtr access, in Guid id, out IntPtr texture);
    private delegate void GetDesc(IntPtr texture, out TextureDesc description);
    private delegate int CreateTexture(IntPtr device, in TextureDesc desc, IntPtr initial, out IntPtr texture);
    private delegate void CopyResource(IntPtr context, IntPtr target, IntPtr source);
    private delegate int Map(IntPtr context, IntPtr resource, uint index, uint mode, uint flags, out Mapping data);
    private delegate void Unmap(IntPtr context, IntPtr resource, uint index);

    private static T Method<T>(IntPtr instance, int index) where T : Delegate
    {
        if (instance == IntPtr.Zero) throw new InvalidOperationException("采集接口未就绪。");
        var table = Marshal.ReadIntPtr(instance);
        return Marshal.GetDelegateForFunctionPointer<T>(Marshal.ReadIntPtr(table, index * IntPtr.Size));
    }

    private static void Check(int hr)
    {
        if (hr < 0) Marshal.ThrowExceptionForHR(hr, new IntPtr(-1));
    }

    private static IntPtr Factory(string name, Guid type)
    {
        Check(WindowsCreateString(name, name.Length, out var key));
        try
        {
            Check(RoGetActivationFactory(key, in type, out var factory));
            return factory;
        }
        finally { _ = WindowsDeleteString(key); }
    }

    private static IntPtr Query(IntPtr ptr, Guid type)
    {
        Check(Marshal.QueryInterface(ptr, ref type, out var value));
        return value;
    }

    private static void Release(ref IntPtr value)
    {
        if (value == IntPtr.Zero) return;
        Marshal.Release(value);
        value = IntPtr.Zero;
    }

    private static void Close(ref IntPtr value)
    {
        if (value == IntPtr.Zero) return;
        if (Marshal.QueryInterface(value, ref Closable, out var closable) >= 0)
        {
            try { _ = Method<Invoke>(closable, 6)(closable); }
            finally { Release(ref closable); }
        }
        Release(ref value);
    }

    [DllImport("user32.dll")] private static extern IntPtr SetThreadDpiAwarenessContext(IntPtr context);
    [DllImport("user32.dll")] private static extern uint GetWindowThreadProcessId(IntPtr hwnd, out uint pid);
    [DllImport("user32.dll")] private static extern bool GetClientRect(IntPtr hwnd, out Rect rect);
    [DllImport("user32.dll")] private static extern bool GetWindowRect(IntPtr hwnd, out Rect rect);
    [DllImport("user32.dll")] private static extern bool ClientToScreen(IntPtr hwnd, ref Point pt);
    [DllImport("user32.dll")] private static extern bool IsWindowVisible(IntPtr hwnd);
    [DllImport("user32.dll")] private static extern bool IsIconic(IntPtr hwnd);
    [DllImport("user32.dll")] private static extern IntPtr GetDesktopWindow();
    [DllImport("user32.dll")] private static extern IntPtr GetShellWindow();
    [DllImport("dwmapi.dll")] private static extern int DwmGetWindowAttribute(IntPtr hwnd, int id, out Rect rect, int size);
    [DllImport("combase.dll")] private static extern int RoInitialize(int mode);
    [DllImport("combase.dll")] private static extern void RoUninitialize();
    [DllImport("combase.dll", CharSet = CharSet.Unicode, ExactSpelling = true)]
    private static extern int WindowsCreateString(string input, int length, out IntPtr result);
    [DllImport("combase.dll")] private static extern int WindowsDeleteString(IntPtr input);
    [DllImport("combase.dll")] private static extern int RoGetActivationFactory(IntPtr name, in Guid id, out IntPtr result);
    [DllImport("d3d11.dll")] private static extern int D3D11CreateDevice(IntPtr adapter, uint type, IntPtr software,
        uint flags, IntPtr levels, uint count, uint version, out IntPtr device, out uint level, out IntPtr context);
    [DllImport("d3d11.dll")] private static extern int CreateDirect3D11DeviceFromDXGIDevice(IntPtr device, out IntPtr result);
}
