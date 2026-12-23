#nullable enable
using System;
using System.Collections.Concurrent;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace Tide;

/// <summary>
/// WGC capture for one explicitly selected window. All COM operations and immediate-context
/// access remain on one MTA worker, including shutdown and target changes.
/// </summary>
public sealed partial class GameCapture : IDisposable
{
    private sealed record Request(IntPtr Hwnd, int Generation, TaskCompletionSource<BitmapSource?>? Result);
    private readonly BlockingCollection<Request> _queue = new();
    private readonly object _gate = new();
    private volatile int _generation;
    private bool _disposed;
    private int _outstanding;

    internal enum BorderMode { Normal, AwaitingFrame, Requested, Fallback }
    private volatile BorderMode _borderMode;
    internal BorderMode Mode => _borderMode;

    public GameCapture() : this(false) { }

    internal GameCapture(bool borderGranted)
    {
        _borderMode = borderGranted ? BorderMode.AwaitingFrame : BorderMode.Normal;
        var thread = new Thread(Worker) { Name = "Tide.WindowCapture", IsBackground = true };
        thread.SetApartmentState(ApartmentState.MTA);
        thread.Start();
    }

    public Task<BitmapSource?> GrabAsync(IntPtr hwnd)
    {
        lock (_gate)
        {
            if (_disposed) throw new ObjectDisposedException(nameof(GameCapture));
            if (hwnd == IntPtr.Zero)
                return Task.FromException<BitmapSource?>(new InvalidOperationException("请先选择游戏窗口。"));
            // Avoid a backlog of stale frames if the consumer's polling interval is very short.
            if (Interlocked.CompareExchange(ref _outstanding, 1, 0) != 0)
                return Task.FromResult<BitmapSource?>(null);
            var promise = new TaskCompletionSource<BitmapSource?>(TaskCreationOptions.RunContinuationsAsynchronously);
            _queue.Add(new Request(hwnd, _generation, promise));
            return promise.Task;
        }
    }

    public void Reset()
    {
        lock (_gate)
        {
            if (!_disposed) _queue.Add(new Request(IntPtr.Zero, ++_generation, null));
        }
    }

    public void Dispose()
    {
        lock (_gate)
        {
            if (_disposed) return;
            _disposed = true;
            _generation++;
            _queue.CompleteAdding();
        }
    }

    private void Worker()
    {
        int hr = RoInitialize(1); // RO_INIT_MULTITHREADED
        var oldDpi = SetThreadDpiAwarenessContext(new IntPtr(-4)); // PerMonitorV2
        Session? current = null;
        try
        {
            while (!_queue.IsCompleted)
            {
                if (!_queue.TryTake(out var req, 6000) || req.Result == null)
                {
                    current?.Dispose();
                    current = null;
                    continue;
                }

                BitmapSource? output = null;
                Exception? error = null;
                try
                {
                    if (req.Generation == _generation)
                    {
                        Check(hr);
                        uint pid = CheckTarget(req.Hwnd);
                        if (current == null || current.Hwnd != req.Hwnd || current.Pid != pid || current.Resized())
                        {
                            current?.Dispose();
                            current = OpenSession(req.Hwnd, pid);
                        }
                        output = current.Read(() => req.Generation != _generation);
                        if (output == null && req.Generation == _generation)
                        {
                            // WGC delivers only dirty frames for some static windows. Get a
                            // fresh surface rather than counting the same observation twice.
                            current.Dispose();
                            if (CheckTarget(req.Hwnd) != pid)
                                throw new InvalidOperationException("窗口已变化，请重新选择。");
                            current = OpenSession(req.Hwnd, pid);
                            output = current.Read(() => req.Generation != _generation);
                        }
                        if (pid != CheckTarget(req.Hwnd) || current.Resized())
                            throw new InvalidOperationException("游戏窗口已变化，等待重新采集。");
                    }
                }
                catch (Exception ex)
                {
                    current?.Dispose();
                    current = null;
                    error = ex switch
                    {
                        InvalidOperationException => ex,
                        UnauthorizedAccessException => new InvalidOperationException("Windows 未允许采集此窗口。", ex),
                        _ => new InvalidOperationException($"无法获取游戏画面，请使用窗口或无边框模式（0x{ex.HResult:X8}）。", ex)
                    };
                }
                Interlocked.Exchange(ref _outstanding, 0);
                if (req.Generation != _generation) req.Result.TrySetResult(null);
                else if (error != null) req.Result.TrySetException(error);
                else req.Result.TrySetResult(output);
            }
        }
        finally
        {
            current?.Dispose();
            if (oldDpi != IntPtr.Zero) SetThreadDpiAwarenessContext(oldDpi);
            if (hr >= 0) RoUninitialize();
            _queue.Dispose();
        }
    }

    // Run on the capture worker. All session recreation paths (including a
    // resized window and static frames) respect the same explicit permission.
    private Session OpenSession(IntPtr hwnd, uint pid)
    {
        if (_borderMode is BorderMode.AwaitingFrame or BorderMode.Requested)
        {
            try
            {
                var session = new Session(hwnd, pid, true);
                _borderMode = BorderMode.Requested;
                return session;
            }
            catch (Exception)
            {
                _borderMode = BorderMode.Fallback;
                if (CheckTarget(hwnd) != pid) throw;
                // The attempted session disposes all of its resources on error.
                // Continue with a fresh standard capture, never change the target.
            }
        }
        return new Session(hwnd, pid, false);
    }

    private static uint CheckTarget(IntPtr hwnd)
    {
        if (hwnd == GetDesktopWindow() || hwnd == GetShellWindow() || !IsWindowVisible(hwnd) ||
            GetWindowThreadProcessId(hwnd, out var pid) == 0 || pid == 0)
            throw new InvalidOperationException("目标窗口不可用，请重新选择游戏窗口。");
        if (IsIconic(hwnd)) throw new InvalidOperationException("游戏窗口已最小化，恢复后继续。");
        return pid;
    }

    private sealed class Session : IDisposable
    {
        internal readonly IntPtr Hwnd;
        internal readonly uint Pid;
        private IntPtr _device, _context, _rtDevice, _item, _pool, _session, _staging;
        private readonly Size _size;
        private bool _first = true;

        public Session(IntPtr hwnd, uint pid, bool withoutBorder)
        {
            Hwnd = hwnd;
            Pid = pid;
            try
            {
                if (!OperatingSystem.IsWindowsVersionAtLeast(10, 0, 18362))
                    throw new InvalidOperationException("单窗口采集需要 Windows 10 1903 或更新版本。");

                var interop = Factory("Windows.Graphics.Capture.GraphicsCaptureItem", ItemInterop);
                try { Check(Method<CreateForWindow>(interop, 3)(interop, hwnd, in CaptureItem, out _item)); }
                finally { Release(ref interop); }

                Check(Method<GetSize>(_item, 7)(_item, out _size));
                if (_size.Width < 2 || _size.Height < 2 || (long)_size.Width * _size.Height > 4096L * 8192)
                    throw new InvalidOperationException("游戏窗口尺寸无效，请调整分辨率。");

                // D3D_DRIVER_TYPE_HARDWARE, BGRA_SUPPORT, D3D11_SDK_VERSION
                int hr = D3D11CreateDevice(IntPtr.Zero, 1, IntPtr.Zero, 32, IntPtr.Zero, 0, 7,
                    out _device, out _, out _context);
                if (hr < 0)
                {
                    // WARP for machines without a usable hardware adapter.
                    Check(D3D11CreateDevice(IntPtr.Zero, 5, IntPtr.Zero, 32, IntPtr.Zero, 0, 7,
                        out _device, out _, out _context));
                }
                var dxgi = Query(_device, DxgiDevice);
                try { Check(CreateDirect3D11DeviceFromDXGIDevice(dxgi, out _rtDevice)); }
                finally { Release(ref dxgi); }

                var statics = Factory("Windows.Graphics.Capture.Direct3D11CaptureFramePool", PoolStatics2);
                try { Check(Method<CreatePool>(statics, 6)(statics, _rtDevice, 87, 2, _size, out _pool)); }
                finally { Release(ref statics); }

                Check(Method<CreateSession>(_pool, 10)(_pool, _item, out _session));
                if (Marshal.QueryInterface(_session, ref Session2, out var options) >= 0)
                {
                    try { _ = Method<SetFlag>(options, 7)(options, 0); } // no cursor
                    finally { Release(ref options); }
                }
                // On supporting Windows builds, avoid capturing at the monitor's refresh rate.
                if (Marshal.QueryInterface(_session, ref Session5, out var throttle) >= 0)
                {
                    try { _ = Method<SetInterval>(throttle, 7)(throttle, TimeSpan.FromMilliseconds(80).Ticks); }
                    finally { Release(ref throttle); }
                }
                if (withoutBorder && !TryWithoutBorder(_session))
                    throw new InvalidOperationException("系统未接受无边框取图。");
                Check(Method<Invoke>(_session, 6)(_session)); // StartCapture
            }
            catch { Dispose(); throw; }
        }

        internal bool Resized()
        {
            Check(Method<GetSize>(_item, 7)(_item, out var now));
            return now.Width != _size.Width || now.Height != _size.Height;
        }

        internal BitmapSource? Read(Func<bool> cancelled)
        {
            IntPtr frame = IntPtr.Zero;
            try
            {
                var next = Method<GetObject>(_pool, 7);
                var watch = Stopwatch.StartNew();
                while (!cancelled())
                {
                    Check(next(_pool, out frame));
                    if (frame != IntPtr.Zero) break;
                    if (!_first && watch.ElapsedMilliseconds >= 160) return null;
                    if (watch.ElapsedMilliseconds > 1600)
                        throw new InvalidOperationException("采集超时，请检查游戏窗口是否可见。");
                    Thread.Sleep(10);
                }
                if (frame == IntPtr.Zero || cancelled()) return null;
                if (_first)
                {
                    _first = false;
                    Thread.Sleep(110);
                }

                // The two-slot queue may contain a previous frame after an idle interval.
                Check(next(_pool, out var newer));
                if (newer != IntPtr.Zero)
                {
                    Close(ref frame);
                    frame = newer;
                }
                Check(Method<GetSize>(frame, 8)(frame, out var content));
                if (content.Width != _size.Width || content.Height != _size.Height)
                    throw new InvalidOperationException("游戏窗口尺寸变化，等待下一帧。");
                var crop = ClientCrop(Hwnd, content);
                Check(Method<GetObject>(frame, 6)(frame, out var surface));
                try
                {
                    var access = Query(surface, DxgiAccess);
                    try
                    {
                        Check(Method<GetInterface>(access, 3)(access, in Texture2D, out var texture));
                        try { return CopyClient(texture, crop); }
                        finally { Release(ref texture); }
                    }
                    finally { Release(ref access); }
                }
                finally { Release(ref surface); }
            }
            finally { Close(ref frame); }
        }

        private BitmapSource CopyClient(IntPtr texture, Rect crop)
        {
            Method<GetDesc>(texture, 10)(texture, out var desc);
            if (desc.Width != _size.Width || desc.Height != _size.Height || desc.Format != 87)
                throw new InvalidOperationException("窗口纹理格式已变化，等待重新采集。");
            if (_staging == IntPtr.Zero)
            {
                desc.Usage = 3; // D3D11_USAGE_STAGING
                desc.BindFlags = desc.MiscFlags = 0;
                desc.CpuAccessFlags = 0x20000; // D3D11_CPU_ACCESS_READ
                Check(Method<CreateTexture>(_device, 5)(_device, in desc, IntPtr.Zero, out _staging));
            }
            Method<CopyResource>(_context, 47)(_context, _staging, texture);
            Check(Method<Map>(_context, 14)(_context, _staging, 0, 1, 0, out var data));
            try
            {
                int stride = checked((int)data.RowPitch);
                if (stride < 4 * _size.Width || data.Data == IntPtr.Zero)
                    throw new InvalidOperationException("没有收到有效的游戏像素。");
                int width = crop.Right - crop.Left, height = crop.Bottom - crop.Top;
                var origin = IntPtr.Add(data.Data, checked(stride * crop.Top + 4 * crop.Left));
                if (IsBlack(origin, stride, width, height))
                    throw new InvalidOperationException("游戏画面过暗或全黑，暂不识别。");
                // WPF copies the client rectangle before the staging texture is unmapped.
                var result = BitmapSource.Create(width, height, 96, 96, PixelFormats.Bgra32, null,
                    origin, checked(stride * (height - 1) + width * 4), stride);
                result.Freeze();
                return result;
            }
            finally { Method<Unmap>(_context, 15)(_context, _staging, 0); }
        }

        private static bool IsBlack(IntPtr data, int stride, int width, int height)
        {
            int bright = 0;
            int dx = Math.Max(1, width / 40), dy = Math.Max(1, height / 30);
            for (int y = dy / 2; y < height; y += dy)
            for (int x = dx / 2; x < width; x += dx)
                if ((Marshal.ReadInt32(data, y * stride + 4 * x) & 0xf0f0f0) != 0 && ++bright >= 4) return false;
            return true;
        }

        public void Dispose()
        {
            Close(ref _session);
            Close(ref _pool);
            Release(ref _item);
            Release(ref _staging);
            Close(ref _rtDevice);
            Release(ref _context);
            Release(ref _device);
        }
    }

    private static Rect ClientCrop(IntPtr hwnd, Size size)
    {
        if (!GetClientRect(hwnd, out var area) || area.Right <= 0 || area.Bottom <= 0)
            throw new InvalidOperationException("无法读取游戏客户区。");
        if (area.Right == size.Width && area.Bottom == size.Height) return area;
        Point origin = default;
        if (!ClientToScreen(hwnd, ref origin)) throw new InvalidOperationException("当前窗口位置不可用。");
        bool Matches(Rect bounds) => Math.Abs(bounds.Right - bounds.Left - size.Width) <= 2 &&
                                     Math.Abs(bounds.Bottom - bounds.Top - size.Height) <= 2;
        if (DwmGetWindowAttribute(hwnd, 9, out var outer, Marshal.SizeOf<Rect>()) != 0 || !Matches(outer))
        {
            if (!GetWindowRect(hwnd, out outer) || !Matches(outer))
                throw new InvalidOperationException("捕获画面和窗口尺寸不一致，请等窗口稳定。");
        }
        int x = origin.X - outer.Left, y = origin.Y - outer.Top;
        if (x < -2 || y < -2 || x + area.Right > size.Width + 2 || y + area.Bottom > size.Height + 2)
            throw new InvalidOperationException("游戏客户区已移出采集范围。");
        x = Math.Max(0, x); y = Math.Max(0, y);
        return new Rect { Left = x, Top = y, Right = Math.Min(size.Width, x + area.Right),
                          Bottom = Math.Min(size.Height, y + area.Bottom) };
    }
}
