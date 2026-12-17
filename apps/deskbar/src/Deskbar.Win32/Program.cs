using System.Net.NetworkInformation;
using System.Runtime.InteropServices;
using Deskbar.Core;
using Microsoft.Win32;
using static Deskbar.Win32.Native;

namespace Deskbar.Win32;

/// <summary>
/// Experiment: QuietBar's status window on plain Win32 controls (no WinUI, no WinRT). Same behaviour as the WinUI window:
/// the clock wakes once a minute, battery and connection update on Windows events, CPU and memory are sampled only while
/// the window is visible and not minimized (3 s on AC, 5 s on battery, 15 s with battery saver). Text is in standard
/// STATIC and BUTTON controls, so UI Automation reads it; the two bars are painted and carry no information of their own.
/// </summary>
internal static unsafe class Program
{
    // Same English strings as the WinUI window (which also has no localization resources yet).
    private const string Title = "QuietBar Travel";
    private const string Description = "Local status that wakes only when something changes. Nothing is sampled while the bar is hidden or minimized. No network traffic.";

    private enum Id { Title = 1, Description, Clock, Battery, Connection, Cpu, Memory, Budget, Status, Toggle }
    private const nuint ClockTimer = 1, SampleTimer = 2;
    private const uint NetworkChanged = WM_APP + 1;

    private static readonly string[] Widgets = ["clock", "battery", "connection", "CPU and memory"];
    private static readonly Budget budget = new(DateTime.Now);
    private static readonly Dictionary<Id, nint> controls = [];
    private static nint window, background, titleFont, bodyFont, clockFont, valueFont, powerNotification, networkNotification;
    private static Layout.Palette palette;
    private static bool highContrast;
    private static Layout.Box cpuBar, memoryBar;
    private static CpuSample? previous;
    private static double cpuValue, memoryValue;
    private static bool paused, visible = true, minimized, onBattery, energySaver;
    private static int connectivityLevel = -1;
    private static TimeSpan? sampleInterval;

    [STAThread]
    private static int Main()
    {
        nint instance = GetModuleHandleW(0);
        fixed (char* className = "QuietBarWin32")
        {
            var cls = new WndClassEx
            {
                Size = (uint)sizeof(WndClassEx), WndProc = &WindowProc, Instance = instance,
                Cursor = LoadCursorW(0, 32512), ClassName = className,
            };
            if (RegisterClassExW(cls) == 0) return Marshal.GetLastPInvokeError();
        }
        window = CreateWindowExW(WS_EX_CONTROLPARENT, "QuietBarWin32", Title, WS_OVERLAPPEDWINDOW | WS_CLIPCHILDREN,
            CW_USEDEFAULT, CW_USEDEFAULT, 0, 0, 0, 0, instance, 0);
        if (window == 0) return Marshal.GetLastPInvokeError();
        int dpi = (int)GetDpiForWindow(window);
        SetWindowPos(window, 0, 0, 0, Scale(560, dpi), Scale(680, dpi), 0x2 /* SWP_NOMOVE */ | SWP_NOZORDER | SWP_NOACTIVATE);

        foreach (Id id in Enum.GetValues<Id>())
        {
            bool button = id == Id.Toggle;
            controls[id] = CreateWindowExW(0, button ? "BUTTON" : "STATIC", Initial(id),
                WS_CHILD | WS_VISIBLE | (button ? WS_TABSTOP | BS_DEFPUSHBUTTON : SS_LEFT | SS_NOPREFIX), 0, 0, 0, 0, window, (nint)id, instance, 0);
        }
        ApplyTheme();
        CreateFonts(dpi);
        powerNotification = RegisterPowerSettingNotification(window, PowerSavingStatus, 0);
        NotifyNetworkConnectivityHintChange(&ConnectivityChanged, 0, 0, out networkNotification);

        ShowClock(); ShowBattery(); ShowConnection();
        ScheduleClock();
        ShowWindow(window, SW_SHOWNORMAL);
        Reschedule(); // takes the first CPU and memory sample
        SetFocus(controls[Id.Toggle]);

        while (GetMessageW(out var msg, 0, 0, 0) > 0)
        {
            if (IsDialogMessageW(window, msg)) continue; // Tab, Enter and Space for the button
            TranslateMessage(msg);
            DispatchMessageW(msg);
        }
        return 0;
    }

    private static string Initial(Id id) => id switch
    {
        Id.Title => Title, Id.Description => Description, Id.Clock => "--:--", Id.Battery => "Battery: unknown",
        Id.Connection => "Connection: unknown", Id.Cpu => "CPU: sampling", Id.Memory => "Memory: unknown",
        Id.Toggle => "Pause updates", _ => "",
    };

    private static int Scale(int dip, int dpi) => (int)Math.Round(dip * dpi / 96.0);

    [UnmanagedCallersOnly]
    private static nint WindowProc(nint hwnd, uint msg, nint w, nint l)
    {
        switch (msg)
        {
            case WM_TIMER when (nuint)w == ClockTimer:
                KillTimer(hwnd, ClockTimer); ShowClock(); ScheduleClock(); return 0;
            case WM_TIMER when (nuint)w == SampleTimer:
                Sample(); return 0;
            case WM_COMMAND when (Id)(w & 0xFFFF) == Id.Toggle:
                paused = !paused; previous = null;
                SetText(Id.Toggle, paused ? "Resume updates" : "Pause updates");
                Reschedule(); return 0;
            case WM_SIZE:
                bool wasMinimized = minimized;
                minimized = w == SIZE_MINIMIZED;
                if (!minimized) Arrange();
                if (wasMinimized != minimized) Reschedule();
                return 0;
            case WM_SHOWWINDOW:
                visible = w != 0; Reschedule(); return 0;
            case WM_POWERBROADCAST when w == PBT_APMPOWERSTATUSCHANGE || w == PBT_POWERSETTINGCHANGE:
                ShowBattery(); Reschedule(); return 1;
            case NetworkChanged:
                connectivityLevel = (int)w; ShowConnection(); return 0;
            case WM_DPICHANGED:
                var suggested = *(Rect*)l;
                CreateFonts((int)(w & 0xFFFF));
                SetWindowPos(hwnd, 0, suggested.Left, suggested.Top, suggested.Right - suggested.Left, suggested.Bottom - suggested.Top, SWP_NOZORDER | SWP_NOACTIVATE);
                return 0;
            case WM_GETMINMAXINFO:
                int dpi = (int)GetDpiForWindow(hwnd);
                if (dpi > 0) { var info = (MinMaxInfo*)l; info->MinTrackSize.X = Scale(360, dpi); info->MinTrackSize.Y = Scale(520, dpi); }
                return 0;
            case WM_SETTINGCHANGE or WM_SYSCOLORCHANGE or WM_THEMECHANGED:
                ApplyTheme(); InvalidateRect(hwnd, 0, true); return 0;
            case WM_CTLCOLORSTATIC or WM_CTLCOLORBTN:
                SetTextColor(w, palette.Text); SetBkColor(w, palette.Background); return background;
            case WM_ERASEBKGND:
                GetClientRect(hwnd, out var client); FillRect(w, client, background); return 1;
            case WM_PAINT:
                PaintBars(hwnd); return 0;
            case WM_DESTROY:
                KillTimer(hwnd, ClockTimer); KillTimer(hwnd, SampleTimer);
                if (powerNotification != 0) UnregisterPowerSettingNotification(powerNotification);
                if (networkNotification != 0) CancelMibChangeNotify2(networkNotification);
                PostQuitMessage(0); return 0;
        }
        return DefWindowProcW(hwnd, msg, w, l);
    }

    /// <summary>Called on a system thread; hands the new level to the window's thread.</summary>
    [UnmanagedCallersOnly]
    private static void ConnectivityChanged(nint context, ConnectivityHint hint) => PostMessageW(window, NetworkChanged, hint.Level, 0);

    private static void SetText(Id id, string text) => SetWindowTextW(controls[id], text);

    private static void ScheduleClock() => SetTimer(window, ClockTimer, (uint)Math.Max(1, Schedule.UntilNextMinute(DateTime.Now).TotalMilliseconds), 0);

    private static void ShowClock() { SetText(Id.Clock, DateTime.Now.ToString("t")); budget.Count("clock"); ShowBudget(); }

    private static void ShowBattery()
    {
        bool ok = GetSystemPowerStatus(out var power);
        onBattery = ok && power.AC == 0;
        energySaver = ok && power.SystemStatusFlag == 1;
        SetText(Id.Battery, "Battery: " + (ok ? Metrics.Battery(power.Percent, power.AC, power.Flag) : "Unavailable") + (energySaver ? " · Energy saver on" : ""));
        budget.Count("battery");
    }

    private static void ShowConnection()
    {
        if (connectivityLevel < 0) connectivityLevel = GetNetworkConnectivityHint(out var hint) == 0 ? hint.Level : 0;
        string kind = connectivityLevel is 2 or 3 or 4 ? Kind() : "";
        SetText(Id.Connection, connectivityLevel switch
        {
            3 => "Connection: online" + kind,
            4 => "Connection: sign-in or limited access" + kind,
            2 => "Connection: local network only" + kind,
            _ => "Connection: offline",
        });
        budget.Count("connection");
    }

    /// <summary>The type of the first working adapter with a default gateway, as the WinUI window shows it.</summary>
    private static string Kind()
    {
        try
        {
            foreach (var nic in NetworkInterface.GetAllNetworkInterfaces())
            {
                if (nic.OperationalStatus != OperationalStatus.Up || nic.NetworkInterfaceType is NetworkInterfaceType.Loopback or NetworkInterfaceType.Tunnel) continue;
                if (nic.GetIPProperties().GatewayAddresses.Count == 0) continue;
                return nic.NetworkInterfaceType switch
                {
                    NetworkInterfaceType.Wireless80211 => " (Wi-Fi)",
                    NetworkInterfaceType.Wwanpp or NetworkInterfaceType.Wwanpp2 => " (mobile)",
                    _ => " (wired)",
                };
            }
        }
        catch (NetworkInformationException) { }
        return "";
    }

    private static void Sample()
    {
        if (GetSystemTimes(out var idle, out var kernel, out var user))
        {
            var current = new CpuSample(idle.Value, kernel.Value, user.Value);
            double? load = previous is null ? null : Metrics.CpuLoad(previous, current);
            previous = current;
            SetText(Id.Cpu, load is double percent ? $"CPU (sampled group): {percent:F0}%" : "CPU: sampling");
            cpuValue = load ?? 0;
        }
        else { previous = null; SetText(Id.Cpu, "CPU: unavailable"); cpuValue = 0; }
        var memory = new MemoryStatus { Length = (uint)sizeof(MemoryStatus) };
        if (GlobalMemoryStatusEx(ref memory) && memory.Load <= 100) { SetText(Id.Memory, $"Physical memory: {memory.Load}%"); memoryValue = memory.Load; }
        else { SetText(Id.Memory, "Memory: unavailable"); memoryValue = 0; }
        InvalidateBars();
        budget.Count("CPU and memory");
        ShowBudget();
    }

    private static void ShowBudget()
    {
        GetProcessTimes(GetCurrentProcess(), out _, out _, out var kernel, out var user);
        SetText(Id.Budget, budget.Describe(TimeSpan.FromTicks((long)(kernel.Value + user.Value)), Widgets));
    }

    private static void Reschedule()
    {
        var interval = paused ? null : Schedule.SampleInterval(visible, minimized, energySaver, onBattery);
        if (interval is null)
        {
            KillTimer(window, SampleTimer); sampleInterval = null; previous = null;
            SetText(Id.Status, paused ? "Paused; CPU and memory values are stale." : "Hidden; CPU and memory sampling is asleep.");
            return;
        }
        bool wasAsleep = sampleInterval is null;
        if (sampleInterval != interval) { SetTimer(window, SampleTimer, (uint)interval.Value.TotalMilliseconds, 0); sampleInterval = interval; }
        if (wasAsleep) Sample();
        SetText(Id.Status, $"CPU and memory every {interval.Value.TotalSeconds:F0} s while visible; clock once a minute; battery and connection when Windows reports a change.");
        Arrange(); // the status text changes length
    }

    private static void CreateFonts(int dpi)
    {
        foreach (var f in new[] { titleFont, bodyFont, clockFont, valueFont }) if (f != 0) DeleteObject(f);
        nint Font(int px, int weight) => CreateFontW(-Scale(px, dpi), 0, 0, 0, weight, 0, 0, 0, 1, 0, 0, 5 /* ClearType */, 0, "Segoe UI");
        titleFont = Font(28, 600); bodyFont = Font(14, 400); clockFont = Font(40, 400); valueFont = Font(20, 400);
        foreach (var (id, hwnd) in controls)
            SendMessageW(hwnd, WM_SETFONT, id switch { Id.Title => titleFont, Id.Clock => clockFont, Id.Battery or Id.Connection or Id.Cpu or Id.Memory => valueFont, _ => bodyFont }, 1);
        Arrange();
    }

    /// <summary>Height in pixels that <paramref name="id"/>'s text needs at <paramref name="width"/>, wrapped.</summary>
    private static int Measure(Id id, nint font, int width)
    {
        var hwnd = controls[id];
        int length = (int)SendMessageW(hwnd, 0x000E /* WM_GETTEXTLENGTH */, 0, 0);
        var buffer = new char[length + 1];
        fixed (char* p = buffer) SendMessageW(hwnd, 0x000D /* WM_GETTEXT */, buffer.Length, (nint)p);
        string text = new string(buffer, 0, length);
        nint dc = GetDC(window);
        nint old = SelectObject(dc, font);
        var rect = new Rect { Right = Math.Max(1, width) };
        DrawTextW(dc, text.Length == 0 ? " " : text, -1, ref rect, DT_CALCRECT | DT_WORDBREAK | DT_NOPREFIX);
        SelectObject(dc, old);
        ReleaseDC(window, dc);
        return rect.Bottom;
    }

    private static void Arrange()
    {
        if (window == 0 || controls.Count == 0 || bodyFont == 0) return;
        int dpi = (int)GetDpiForWindow(window);
        GetClientRect(window, out var client);
        int pad = Scale(24, dpi), width = Math.Max(0, client.Right - 2 * pad);
        int Dip(Id id, nint font) => (int)Math.Ceiling(Measure(id, font, width) * 96.0 / dpi);
        var rows = new Layout.Row[]
        {
            new(Dip(Id.Title, titleFont), 4), new(Dip(Id.Description, bodyFont), 24), new(Dip(Id.Clock, clockFont), 16),
            new(Dip(Id.Battery, valueFont), 16), new(Dip(Id.Connection, valueFont), 16),
            new(Dip(Id.Cpu, valueFont), 8), new(6, 16), new(Dip(Id.Memory, valueFont), 8), new(6, 16), new(Dip(Id.Budget, bodyFont), 0),
        };
        var boxes = Layout.Stack(rows, client.Right, dpi);
        Id[] order = [Id.Title, Id.Description, Id.Clock, Id.Battery, Id.Connection, Id.Cpu, 0, Id.Memory, 0, Id.Budget];
        for (int i = 0; i < order.Length; i++)
            if (order[i] != 0) Move(order[i], boxes[i]);
        cpuBar = boxes[6]; memoryBar = boxes[8];

        // Bottom row: the button, then the status text beside it.
        int buttonWidth = Scale(140, dpi), buttonHeight = Scale(32, dpi), gap = Scale(8, dpi);
        int statusWidth = Math.Max(0, width - buttonWidth - gap);
        int statusHeight = Measure(Id.Status, bodyFont, statusWidth);
        int rowHeight = Math.Max(buttonHeight, statusHeight);
        int top = Math.Max(boxes[^1].Y + boxes[^1].Height + Scale(16, dpi), client.Bottom - pad - rowHeight);
        Move(Id.Toggle, new(pad, top + (rowHeight - buttonHeight) / 2, buttonWidth, buttonHeight));
        Move(Id.Status, new(pad + buttonWidth + gap, top + (rowHeight - statusHeight) / 2, statusWidth, statusHeight));
        InvalidateRect(window, 0, true);
    }

    private static void Move(Id id, Layout.Box b) => SetWindowPos(controls[id], 0, b.X, b.Y, b.Width, b.Height, SWP_NOZORDER | SWP_NOACTIVATE);

    private static void InvalidateBars() => InvalidateRect(window, 0, false);

    private static void PaintBars(nint hwnd)
    {
        nint dc = BeginPaint(hwnd, out var ps);
        nint pen = SelectObject(dc, GetStockObject(8 /* NULL_PEN */));
        int radius = Scale(6, (int)GetDpiForWindow(hwnd));
        foreach (var (bar, value) in new[] { (cpuBar, cpuValue), (memoryBar, memoryValue) })
        {
            if (bar.Width <= 0) continue;
            nint track = CreateSolidBrush(palette.Track), fill = CreateSolidBrush(palette.Fill);
            nint old = SelectObject(dc, track);
            RoundRect(dc, bar.X, bar.Y, bar.X + bar.Width + 1, bar.Y + bar.Height + 1, radius, radius);
            int filled = Layout.Fill(bar.Width, value);
            if (filled > 0) { SelectObject(dc, fill); RoundRect(dc, bar.X, bar.Y, bar.X + filled + 1, bar.Y + bar.Height + 1, radius, radius); }
            SelectObject(dc, old);
            DeleteObject(track); DeleteObject(fill);
        }
        SelectObject(dc, pen);
        EndPaint(hwnd, ps);
    }

    private static void ApplyTheme()
    {
        var hc = new HighContrast { Size = (uint)sizeof(HighContrast) };
        highContrast = SystemParametersInfoW(0x0042 /* SPI_GETHIGHCONTRAST */, hc.Size, ref hc, 0) && (hc.Flags & 1) != 0;
        bool light = ReadDword(@"Software\Microsoft\Windows\CurrentVersion\Themes\Personalize", "AppsUseLightTheme", 1) != 0;
        // DWM AccentColor is 0xAABBGGRR; COLORREF is 0x00BBGGRR.
        uint accent = (uint)ReadDword(@"Software\Microsoft\Windows\DWM", "AccentColor", unchecked((int)0xFFC06700)) & 0x00FFFFFF;
        palette = Layout.Choose(highContrast, light, accent, i => GetSysColor(i));
        if (background != 0) DeleteObject(background);
        background = CreateSolidBrush(palette.Background);
        int dark = !highContrast && !light ? 1 : 0;
        DwmSetWindowAttribute(window, 20 /* DWMWA_USE_IMMERSIVE_DARK_MODE */, dark, 4);
        if (controls.TryGetValue(Id.Toggle, out var button)) SetWindowTheme(button, highContrast ? null : dark == 1 ? "DarkMode_Explorer" : "Explorer", null);
    }

    private static int ReadDword(string key, string name, int fallback)
    {
        using var k = Registry.CurrentUser.OpenSubKey(key);
        return k?.GetValue(name) is int v ? v : fallback;
    }
}
