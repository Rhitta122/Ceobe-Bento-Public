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
    private sealed record Request(IntPtr Hwnd, int Generation, TaskCompletionSource<BitmapSource?>? Result,
        uint ExpectedPid = 0, bool Manual = false);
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

    public Task<BitmapSource?> GrabAsync(IntPtr hwnd) => GrabAsync(hwnd, 0, false);

    internal Task<BitmapSource?> GrabAsync(IntPtr hwnd, uint expectedPid, bool manual)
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
            _queue.Add(new Request(hwnd, _generation, promise, expectedPid, manual));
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
        var sizing = new Sizing();
        (IntPtr Handle, uint Pid, int Generation) bound = default;
        try
        {
            while (!_queue.IsCompleted)
            {
                if (!_queue.TryTake(out var req, 6000) || req.Result == null)
                {
                    current?.Dispose();
                    current = null;
                    // A timeout releases D3D, not the evidence of size drift.
                    // An explicit Reset invalidates the entire window binding.
                    if (req != null) { _published = null; _paused = null; sizing = new(); bound = default; }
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
                        if (req.ExpectedPid != 0 && req.ExpectedPid != pid)
                            throw new InvalidOperationException("游戏窗口已更换，请重新选择。");
                        if (bound != (req.Hwnd, pid, req.Generation))
                        {
                            current?.Dispose();
                            current = null;
                            bound = (req.Hwnd, pid, req.Generation);
                            sizing = new();
                            _paused = null;
                        }
                        _published = null;
                        if (_paused != null)
                        {
                            if (!req.Manual && PausedForSize(req.Hwnd, pid))
                                throw new FrameSizeException(true);
                            _paused = null;
                            sizing = new();
                        }
                        sizing.Begin();
                        bool Cancelled() => req.Generation != _generation;
                        var started = Stopwatch.StartNew();
                        // A completely static window can return only the first
                        // frame of each session. Allow idle → first observation
                        // → confirmation → fresh pixels, under one time budget.
                        for (int attempt = 0; !Cancelled() && attempt < 4; attempt++)
                        {
                            if (CheckTarget(req.Hwnd) != pid)
                                throw new InvalidOperationException("窗口已变化，请重新选择。");
                            long after = QpcTicks();
                            current ??= OpenSession(req.Hwnd, pid, sizing);
                            output = current.Read(Cancelled, after, started);
                            if (Cancelled()) break;
                            if (output != null)
                            {
                                _published = new(req.Hwnd, pid, req.Generation, current.Delivered);
                                RequireCurrentFrame(req.Hwnd, pid);
                                sizing.Failures = 0;
                                break;
                            }
                            current.Dispose();
                            current = null;
                            if (started.ElapsedMilliseconds >= 2100 ||
                                (attempt != 0 && sizing.Candidate == null && sizing.Rebuilds == 0) ||
                                (attempt >= 2 && sizing.Rebuilds == 0)) break;
                        }
                        if (!Cancelled() && output == null)
                        {
                            if (sizing.Changing || sizing.Rebuilds > 0) throw new FrameSizeException();
                            if (sizing.RejectedTime) throw new FrameSizeException(stale: true);
                            throw new InvalidOperationException("窗口采集超时，请确认游戏可见后按 F5。");
                        }
                    }
                }
                catch (FrameSizeException ex)
                {
                    current?.Dispose();
                    current = null;
                    _published = null;
                    if (!ex.Paused && req.Generation == _generation && ++sizing.Failures >= 3)
                    {
                        _paused = new(req.Hwnd, bound.Pid, req.Generation, Measure(req.Hwnd));
                        error = new FrameSizeException(true, ex);
                    }
                    else error = ex;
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
    private Session OpenSession(IntPtr hwnd, uint pid, Sizing sizing)
    {
        if (_borderMode is BorderMode.AwaitingFrame or BorderMode.Requested)
        {
            try
            {
                var session = new Session(hwnd, pid, true, sizing);
                _borderMode = BorderMode.Requested;
                return session;
            }
            catch (Exception ex) when (ex is not FrameSizeException)
            {
                _borderMode = BorderMode.Fallback;
                if (CheckTarget(hwnd) != pid) throw;
                // The attempted session disposes all of its resources on error.
                // Continue with a fresh standard capture, never change the target.
            }
        }
        return new Session(hwnd, pid, false, sizing);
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
        private Size _size;
        private readonly Sizing _sizing;
        internal Layout Delivered { get; private set; }
        private bool _first = true;

        public Session(IntPtr hwnd, uint pid, bool withoutBorder, Sizing sizing)
        {
            Hwnd = hwnd;
            Pid = pid;
            _sizing = sizing;
            try
            {
                if (!OperatingSystem.IsWindowsVersionAtLeast(10, 0, 18362))
                    throw new InvalidOperationException("单窗口采集需要 Windows 10 1903 或更新版本。");

                var interop = Factory("Windows.Graphics.Capture.GraphicsCaptureItem", ItemInterop);
                try { Check(Method<CreateForWindow>(interop, 3)(interop, hwnd, in CaptureItem, out _item)); }
                finally { Release(ref interop); }

                Check(Method<GetSize>(_item, 7)(_item, out var item));
                _size = sizing.PoolSize(hwnd, item);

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

        private void Rebuild(Size size)
        {
            // Called only after the producer frame and every borrowed surface
            // have been closed. Recreate discards queued frames on this pool.
            Release(ref _staging);
            int hr = Method<RecreatePool>(_pool, 6)(_pool, _rtDevice, 87, 2, size);
            if (hr < 0) throw new FrameSizeException(false, Marshal.GetExceptionForHR(hr));
            _size = size;
        }

        internal BitmapSource? Read(Func<bool> cancelled, long after, Stopwatch request)
        {
            var next = Method<GetObject>(_pool, 7);
            // A queued frame can carry a presentation time just ahead of the
            // CPU clock. Discard the two pre-request slots on a reused pool.
            if (!_first)
            {
                for (int i = 0; i < 2 && !cancelled(); i++)
                {
                    Check(next(_pool, out var queued));
                    if (queued == IntPtr.Zero) break;
                    Close(ref queued);
                }
                after = QpcTicks();
            }
            var gap = Stopwatch.StartNew();
            int observed = 0;
            while (!cancelled() && request.ElapsedMilliseconds < 2200 && observed < 20)
            {
                Check(next(_pool, out var frame));
                if (frame == IntPtr.Zero)
                {
                    if (gap.ElapsedMilliseconds >= (_first ? 1450 : _sizing.Changing ? 310 : 190))
                        return null;
                    Thread.Sleep(10);
                    continue;
                }
                observed++;
                bool rebuild = false;
                Layout actual = default;
                try
                {
                    if (_first)
                    {
                        _first = false;
                        Thread.Sleep(110);
                    }
                    if (cancelled()) return null;
                    Check(next(_pool, out var newer));
                    if (newer != IntPtr.Zero)
                    {
                        Close(ref frame);
                        frame = newer;
                    }
                    Check(Method<GetFrameTime>(frame, 7)(frame, out long ticks));
                    long now = QpcTicks();
                    if (ticks <= _sizing.LastTime || ticks <= after || ticks > now + 50 * TimeSpan.TicksPerMillisecond)
                    {
                        _sizing.RejectedTime = true;
                        continue;
                    }
                    // WGC can timestamp the next presentation (~15 ms ahead
                    // on a 144-DPI test display). Wait out a short lead, but
                    // never accept a future timestamp or poison LastTime.
                    if (ticks > now)
                    {
                        Thread.Sleep((int)Math.Ceiling((ticks - now) / (double)TimeSpan.TicksPerMillisecond));
                        if (cancelled()) return null;
                        if (ticks > QpcTicks()) { _sizing.RejectedTime = true; continue; }
                    }
                    _sizing.RejectedTime = false;
                    _sizing.LastTime = ticks;
                    if (CheckTarget(Hwnd) != Pid)
                        throw new InvalidOperationException("游戏窗口已变化，请重新选择。");
                    Check(Method<GetSize>(frame, 8)(frame, out var content));
                    gap.Restart();
                    if (!TryLayout(Hwnd, content, out actual))
                    {
                        _sizing.Changing = true;
                        _sizing.Candidate = null;
                        continue;
                    }
                    if (_sizing.Ready(_size, actual, out rebuild))
                    {
                        if (cancelled()) return null;
                        var result = CopyFrame(frame, actual.Crop);
                        Delivered = actual;
                        return result;
                    }
                }
                finally { Close(ref frame); }

                if (rebuild && !cancelled())
                {
                    Rebuild(actual.Content);
                    after = QpcTicks();
                    gap.Restart();
                }
            }
            return null;
        }

        private BitmapSource CopyFrame(IntPtr frame, Rect crop)
        {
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

        private BitmapSource CopyClient(IntPtr texture, Rect crop)
        {
            Method<GetDesc>(texture, 10)(texture, out var desc);
            if (desc.Width != _size.Width || desc.Height != _size.Height)
                throw new FrameSizeException();
            if (desc.Format != 87 || desc.SampleCount != 1 || desc.MipLevels != 1 || desc.ArraySize != 1)
                throw new InvalidOperationException("窗口纹理格式不支持，请改用窗口或无边框模式。");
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

}
