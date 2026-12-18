using System.Runtime.InteropServices;
using ScreenClip.Core;
using ScreenClip.Windows;
using Xunit;
using Xunit.Abstractions;
using Drawing = System.Drawing;
using Forms = System.Windows.Forms;

namespace ScreenClip.WindowsTests;

/// <summary>
/// Brief 17 stop condition: capture must honour window boundaries. A target window paints four known quadrant colours;
/// a topmost magenta window covers its centre. The capture must show the quadrants exactly and no magenta.
/// </summary>
public sealed partial class CaptureBoundaryTests(ITestOutputHelper log)
{
    private static readonly (byte R, byte G, byte B)[] Quadrants = [(220, 30, 30), (30, 170, 60), (30, 60, 220), (230, 200, 20)];
    private static readonly (byte R, byte G, byte B) Occluder = (255, 0, 255);

    [LibraryImport("user32.dll")][return: MarshalAs(UnmanagedType.Bool)] private static partial bool ClientToScreen(nint hwnd, ref Point p);
    [LibraryImport("user32.dll")][return: MarshalAs(UnmanagedType.Bool)] private static partial bool GetClientRect(nint hwnd, out RectI r);
    [LibraryImport("dwmapi.dll")] private static unsafe partial int DwmGetWindowAttribute(nint hwnd, uint attribute, RectI* value, int size);
    [LibraryImport("user32.dll")] private static partial nint SetThreadDpiAwarenessContext(nint context);
    [StructLayout(LayoutKind.Sequential)] private struct Point { public int X, Y; }
    [StructLayout(LayoutKind.Sequential)] private struct RectI { public int Left, Top, Right, Bottom; }

    /// <summary>Runs a WinForms window on its own STA thread with a message loop.</summary>
    private static (Forms.Form Form, Action Close) Show(Func<Forms.Form> create)
    {
        var ready = new ManualResetEventSlim();
        Forms.Form? form = null;
        var thread = new Thread(() => { form = create(); form.Shown += (_, _) => ready.Set(); Forms.Application.Run(form); });
        thread.SetApartmentState(ApartmentState.STA);
        thread.IsBackground = true;
        thread.Start();
        Assert.True(ready.Wait(TimeSpan.FromSeconds(20)), "window did not start");
        return (form!, () => { if (!form!.IsDisposed) form.Invoke(form.Close); thread.Join(TimeSpan.FromSeconds(10)); });
    }

    private static Forms.Form QuadrantWindow()
    {
        var form = new Forms.Form { Text = "Capture target", StartPosition = Forms.FormStartPosition.Manual, Location = new Drawing.Point(120, 120), ClientSize = new Drawing.Size(480, 360) };
        form.Paint += (_, e) =>
        {
            int w = form.ClientSize.Width / 2, h = form.ClientSize.Height / 2;
            for (int i = 0; i < 4; i++)
            {
                using var brush = new Drawing.SolidBrush(Drawing.Color.FromArgb(Quadrants[i].R, Quadrants[i].G, Quadrants[i].B));
                e.Graphics.FillRectangle(brush, i % 2 * w, i / 2 * h, w, h);
            }
        };
        return form;
    }

    private static Forms.Form MagentaOccluder() => new()
    {
        Text = "Occluder", StartPosition = Forms.FormStartPosition.Manual, Location = new Drawing.Point(300, 260), ClientSize = new Drawing.Size(260, 200),
        BackColor = Drawing.Color.FromArgb(Occluder.R, Occluder.G, Occluder.B), TopMost = true, FormBorderStyle = Forms.FormBorderStyle.None, ShowInTaskbar = false,
    };

    /// <summary>Counts client-area pixels that differ from the expected quadrant colour.</summary>
    private static (int Wrong, int Magenta, int Checked) Score(byte[] px, int w, int h, nint hwnd)
    {
        nint previous = SetThreadDpiAwarenessContext(-4);
        try
        {
            var origin = new Point();
            ClientToScreen(hwnd, ref origin);
            GetClientRect(hwnd, out var client);
            RectI frame;
            unsafe { DwmGetWindowAttribute(hwnd, 9, &frame, sizeof(RectI)); }
            int ox = origin.X - frame.Left, oy = origin.Y - frame.Top, cw = client.Right, ch = client.Bottom;
            int wrong = 0, magenta = 0, total = 0;
            for (int y = 0; y < h; y++)
                for (int x = 0; x < w; x++)
                {
                    int o = (y * w + x) * 4;
                    if (Math.Abs(px[o + 2] - Occluder.R) < 30 && px[o + 1] < 40 && Math.Abs(px[o] - Occluder.B) < 30) magenta++;
                    int cx = x - ox, cy = y - oy;
                    if (cx < 2 || cy < 2 || cx >= cw - 2 || cy >= ch - 2 || Math.Abs(cx - cw / 2) < 2 || Math.Abs(cy - ch / 2) < 2) continue;
                    // Windows 11 rounds window corners; skip a 16 px square at each bottom corner of the client.
                    if (cy >= ch - 16 && (cx < 16 || cx >= cw - 16)) continue;
                    var want = Quadrants[(cx >= cw / 2 ? 1 : 0) + (cy >= ch / 2 ? 2 : 0)];
                    total++;
                    if (Math.Abs(px[o + 2] - want.R) > 12 || Math.Abs(px[o + 1] - want.G) > 12 || Math.Abs(px[o] - want.B) > 12) wrong++;
                }
            return (wrong, magenta, total);
        }
        finally { SetThreadDpiAwarenessContext(previous); }
    }

    [Fact]
    public async Task CoveredWindowIsCapturedWithoutTheCoveringWindow()
    {
        Assert.True(GraphicsCapture.IsAvailable, "Windows.Graphics.Capture is not supported here");
        var (target, closeTarget) = Show(QuadrantWindow);
        var (_, closeCover) = Show(MagentaOccluder);
        try
        {
            await Task.Delay(500);
            var (px, w, h) = await GraphicsCapture.CaptureAsync(target.Handle, TimeSpan.FromSeconds(10));
            var (wrong, magenta, total) = Score(px, w, h, target.Handle);
            log.WriteLine($"captured {w}×{h}: client pixels checked={total}, wrong={wrong}, covering-window pixels={magenta}");
            Assert.True(total > 100_000, $"too few pixels checked ({total})");
            Assert.Equal(0, magenta);
            Assert.Equal(0, wrong);
            Assert.False(Frames.LooksBlank(px));
            Assert.Contains(WindowCapture.List(includeOwnProcess: true), x => x.Handle == target.Handle);
        }
        finally { closeCover(); closeTarget(); }
    }

    [Fact]
    public async Task MinimizedOrClosedWindowIsRefusedNotGuessed()
    {
        var (form, close) = Show(QuadrantWindow);
        nint hwnd = form.Handle;
        form.Invoke(() => form.WindowState = Forms.FormWindowState.Minimized);
        await Task.Delay(500);
        Assert.Contains("minimized", (await Assert.ThrowsAsync<InvalidOperationException>(() => GraphicsCapture.CaptureAsync(hwnd, TimeSpan.FromSeconds(5)))).Message, StringComparison.Ordinal);
        close();
        Assert.Contains("no longer exists", (await Assert.ThrowsAsync<InvalidOperationException>(() => GraphicsCapture.CaptureAsync(hwnd, TimeSpan.FromSeconds(5)))).Message, StringComparison.Ordinal);
    }
}
