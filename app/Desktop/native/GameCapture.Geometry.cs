#nullable enable
using System;
using System.Diagnostics;
using System.Runtime.InteropServices;

namespace Tide;

public sealed partial class GameCapture
{
    // IDirect3D11CaptureFramePool.Recreate (6), IDirect3D11CaptureFrame.SystemRelativeTime (7).
    private delegate int RecreatePool(IntPtr pool, IntPtr device, int format, int bufferCount, Size size);
    private delegate int GetFrameTime(IntPtr frame, out long ticks);
    [DllImport("user32.dll")] private static extern uint GetDpiForWindow(IntPtr hwnd);

    private static long QpcTicks() =>
        (long)(Stopwatch.GetTimestamp() * ((double)TimeSpan.TicksPerSecond / Stopwatch.Frequency));

    private static bool Valid(Size size) => size.Width is >= 2 and <= 16384 &&
        size.Height is >= 2 and <= 16384 && (long)size.Width * size.Height <= 4096L * 8192;

    private readonly record struct Layout(Size Content, Rect Crop, uint Dpi);
    private readonly record struct Extent(int Width, int Height, int OuterWidth, int OuterHeight, uint Dpi);
    private sealed record Stamp(IntPtr Hwnd, uint Pid, int Generation, Layout Layout)
    {
        // Only the UI's observation can taint its own published image. A new
        // frame has a new stamp, even if the observed size is identical.
        internal volatile bool Invalidated;
    }
    private sealed record Hold(IntPtr Hwnd, uint Pid, int Generation, Extent Extent);
    private volatile Stamp? _published;
    private volatile Hold? _paused;

    private static Extent Measure(IntPtr hwnd)
    {
        GetClientRect(hwnd, out var client);
        GetWindowRect(hwnd, out var window);
        return new(client.Right, client.Bottom, window.Right - window.Left, window.Bottom - window.Top,
            GetDpiForWindow(hwnd));
    }

    internal sealed class FrameSizeException : InvalidOperationException
    {
        internal bool Paused { get; }
        internal FrameSizeException(bool paused = false, Exception? cause = null, bool stale = false) : base(paused
            ? "窗口持续未返回匹配的新画面，已暂停采集。请停稳后在小刻按 F5，或点「选择窗口」重连。"
            : stale ? "未取得新的窗口画面，请停稳窗口后按 F5。"
            : "窗口尺寸正在变化，等待画面稳定。停稳后可在小刻按 F5。", cause)
        { Paused = paused; }
    }

    internal bool PausedForSize(IntPtr hwnd, uint pid) =>
        _paused is {} p && p.Generation == _generation && hwnd == p.Hwnd && pid == p.Pid &&
        Measure(hwnd) == p.Extent;

    // Observe while OCR is running. A minimised or resized window may already
    // have its original dimensions back by the time the result is delivered.
    // Do not reset the pool here: a new capture may still be settling.
    internal void ObservePublishedFrame(IntPtr hwnd, uint pid)
    {
        if (_published is not {} frame || frame.Invalidated || frame.Hwnd != hwnd ||
            frame.Pid != pid || frame.Generation != _generation) return;
        if (!IsWindowVisible(hwnd) || IsIconic(hwnd) ||
            GetWindowThreadProcessId(hwnd, out var owner) == 0 || owner != pid ||
            !TryLayout(hwnd, frame.Layout.Content, out var now) || now != frame.Layout)
            frame.Invalidated = true;
    }

    // Called after async work as well as at publication. A previous size must
    // not update the map while a move between monitors or a resize is in flight.
    internal void RequireCurrentFrame(IntPtr hwnd, uint pid)
    {
        if (_published is not {} s || s.Hwnd != hwnd || s.Pid != pid ||
            s.Generation != _generation || CheckTarget(hwnd) != pid)
            throw new InvalidOperationException("游戏窗口已变化，请重新读取。");
        if (s.Invalidated || !TryLayout(hwnd, s.Layout.Content, out var now) || now != s.Layout)
            throw new FrameSizeException();
    }

    private static bool TryLayout(IntPtr hwnd, Size size, out Layout layout)
    {
        layout = default;
        uint dpi = GetDpiForWindow(hwnd);
        if (!Valid(size) || dpi == 0 || !GetClientRect(hwnd, out var area) ||
            area.Left != 0 || area.Top != 0 || area.Right < 2 || area.Bottom < 2 ||
            area.Right > size.Width || area.Bottom > size.Height) return false;
        if (area.Right == size.Width && area.Bottom == size.Height)
        {
            layout = new(size, area, dpi);
            return true;
        }
        Point origin = default;
        if (!ClientToScreen(hwnd, ref origin)) return false;
        bool Fits(Rect outer, out Rect crop)
        {
            crop = default;
            // Retain the DWM border tolerance only for locating a window.
            // No tolerance is allowed for either edge of the actual client.
            if (Math.Abs((long)outer.Right - outer.Left - size.Width) > 2 ||
                Math.Abs((long)outer.Bottom - outer.Top - size.Height) > 2) return false;
            long x = (long)origin.X - outer.Left, y = (long)origin.Y - outer.Top;
            if (x < 0 || y < 0 || x + area.Right > size.Width || y + area.Bottom > size.Height) return false;
            crop = new Rect { Left = (int)x, Top = (int)y, Right = (int)x + area.Right, Bottom = (int)y + area.Bottom };
            return true;
        }
        if ((DwmGetWindowAttribute(hwnd, 9, out var outer, Marshal.SizeOf<Rect>()) == 0 && Fits(outer, out var rect)) ||
            (GetWindowRect(hwnd, out outer) && Fits(outer, out rect)))
        {
            layout = new(size, rect, dpi);
            return true;
        }
        return false;
    }

    // Lives only on the MTA. Keeps geometry and time, never a bitmap or a
    // borrowed surface. Static-window reopenings reuse a confirmed size even
    // when GraphicsCaptureItem.Size consistently reports a different value.
    private sealed class Sizing
    {
        internal Layout? Confirmed;
        internal Layout? Candidate;
        internal long LastTime;
        internal int Failures;
        internal bool Changing;
        internal bool RejectedTime;
        internal int Rebuilds;

        internal void Begin()
        {
            Candidate = null;
            Rebuilds = 0;
            RejectedTime = false;
        }

        internal Size PoolSize(IntPtr hwnd, Size item)
        {
            if (Confirmed is {} known && TryLayout(hwnd, known.Content, out var current) && current == known)
                return known.Content;
            if (!Valid(item)) throw new FrameSizeException();
            return item;
        }

        internal bool Ready(Size pool, Layout actual, out bool rebuild)
        {
            rebuild = false;
            if (!Changing && pool.Equals(actual.Content) && (Confirmed == null || Confirmed == actual))
            {
                Confirmed = actual;
                return true;
            }
            Changing = true;
            if (Candidate != actual)
            {
                Candidate = actual;
                return false;
            }
            Candidate = null;
            Confirmed = actual;
            Changing = false;
            // Both observations might be clipped. Never copy the confirming
            // frame. Require a new frame after the pool / layout barrier.
            if (++Rebuilds > 2) throw new FrameSizeException();
            rebuild = true;
            return false;
        }
    }
}
