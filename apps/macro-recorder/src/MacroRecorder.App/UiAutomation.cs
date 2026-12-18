using System.Diagnostics;
using System.Runtime.InteropServices;
using MacroRecorder.Core;

namespace MacroRecorder.App;

/// <summary>
/// Minimal UI Automation client through raw COM vtable calls (Native AOT safe, no generated interop).
/// Slots come from UIAutomationCore.dll's type library. Call only from an MTA thread (Task.Run).
/// </summary>
internal static unsafe partial class UiAutomation
{
    private static readonly Guid ClsidCuiAutomation = new("ff48dba4-60ef-4201-aa87-54103eef594e");
    private static readonly Guid IidIuiAutomation = new("30cbe57d-d9d0-452a-ab13-7ac5ac4825ee");
    private static readonly Guid IidInvokePattern = new("fb377fbe-8ea6-46d5-9c73-6499642d3059");
    private const int InvokePatternId = 10000, TreeScopeDescendants = 4;

    [StructLayout(LayoutKind.Sequential)] private struct Point { public int X, Y; }
    [LibraryImport("ole32.dll")] private static partial int CoInitializeEx(nint reserved, uint flags);
    [LibraryImport("ole32.dll")] private static partial int CoCreateInstance(in Guid clsid, nint outer, uint context, in Guid iid, out nint ppv);
    [LibraryImport("user32.dll")] private static partial nint GetTopWindow(nint parent);
    [LibraryImport("user32.dll")] private static partial nint GetWindow(nint window, uint command);
    [LibraryImport("user32.dll")][return: MarshalAs(UnmanagedType.Bool)] private static partial bool IsWindowVisible(nint window);
    [LibraryImport("user32.dll")][return: MarshalAs(UnmanagedType.Bool)] private static partial bool IsIconic(nint window);
    [LibraryImport("user32.dll")][return: MarshalAs(UnmanagedType.Bool)] private static partial bool GetCursorPos(out Point point);
    [LibraryImport("user32.dll")] private static partial nint WindowFromPoint(Point point);
    [LibraryImport("user32.dll")] private static partial nint GetAncestor(nint window, uint flags);
    [LibraryImport("user32.dll")] private static partial uint GetWindowThreadProcessId(nint window, out uint process);
    [LibraryImport("user32.dll", EntryPoint = "GetWindowTextW")] private static partial int GetWindowText(nint window, char* text, int max);

    private static nint* Vtbl(nint p) => *(nint**)p;
    private static void Release(nint p) { if (p != 0) ((delegate* unmanaged[Stdcall]<nint, uint>)Vtbl(p)[2])(p); }
    private static nint GetPtr(nint p, int slot)
    {
        nint r = 0; int hr = ((delegate* unmanaged[Stdcall]<nint, nint*, int>)Vtbl(p)[slot])(p, &r);
        return hr < 0 ? 0 : r;
    }
    private static int GetInt(nint p, int slot)
    {
        int r = 0; int hr = ((delegate* unmanaged[Stdcall]<nint, int*, int>)Vtbl(p)[slot])(p, &r);
        Marshal.ThrowExceptionForHR(hr); return r;
    }
    private static string GetString(nint p, int slot)
    {
        nint b = 0; int hr = ((delegate* unmanaged[Stdcall]<nint, nint*, int>)Vtbl(p)[slot])(p, &b);
        Marshal.ThrowExceptionForHR(hr);
        if (b == 0) return "";
        try { return Marshal.PtrToStringBSTR(b); } finally { Marshal.FreeBSTR(b); }
    }

    private static nint Create()
    {
        _ = CoInitializeEx(0, 0);
        int hr = CoCreateInstance(ClsidCuiAutomation, 0, 1, IidIuiAutomation, out nint automation);
        Marshal.ThrowExceptionForHR(hr);
        return automation;
    }

    private static UiElementInfo Describe(nint element) =>
        new(GetString(element, 29), GetInt(element, 21), GetString(element, 23), GetInt(element, 28) != 0);

    private static bool CanInvoke(nint element)
    {
        nint invoke = 0; Guid iid = IidInvokePattern;
        int hr = ((delegate* unmanaged[Stdcall]<nint, int, Guid*, nint*, int>)Vtbl(element)[14])(element, InvokePatternId, &iid, &invoke);
        Release(invoke);
        return hr >= 0 && invoke != 0;
    }

    private static string Title(nint hwnd)
    {
        char* t = stackalloc char[1024]; int n = GetWindowText(hwnd, t, 1024);
        return n > 0 ? new string(t, 0, n) : "";
    }
    private static string ProcessName(nint hwnd)
    {
        if (GetWindowThreadProcessId(hwnd, out uint pid) == 0 || pid == 0) return "";
        try { using var p = Process.GetProcessById((int)pid); return p.ProcessName; }
        catch (Exception ex) when (ex is ArgumentException or InvalidOperationException) { return ""; }
    }

    /// <summary>Records the control under the pointer and its top-level window. Returns null when anything is missing.</summary>
    public static UiSelector? RecordUnderPointer()
    {
        if (!GetCursorPos(out var pt)) return null;
        nint top = GetAncestor(WindowFromPoint(pt), 2);
        if (top == 0 || GetWindowThreadProcessId(top, out uint pid) == 0 || pid == Environment.ProcessId) return null;
        nint automation = Create(), element = 0;
        try
        {
            int hr = ((delegate* unmanaged[Stdcall]<nint, Point, nint*, int>)Vtbl(automation)[7])(automation, pt, &element);
            if (hr < 0 || element == 0) return null;
            // The pointer is often over a label inside a button: climb to the nearest control that can be pressed.
            nint walker = GetPtr(automation, 14);
            try
            {
                for (int depth = 0; depth < 8 && !CanInvoke(element); depth++)
                {
                    nint parent = 0;
                    if (walker == 0 || ((delegate* unmanaged[Stdcall]<nint, nint, nint*, int>)Vtbl(walker)[3])(walker, element, &parent) < 0 || parent == 0) return null;
                    Release(element); element = parent;
                }
            }
            finally { Release(walker); }
            if (!CanInvoke(element)) return null;
            var info = Describe(element);
            var step = new UiSelector(ProcessName(top), Title(top), info.AutomationId, info.ControlType, info.Name);
            return step.Valid ? step : null;
        }
        finally { Release(element); Release(automation); }
    }

    /// <summary>Plans the step against every open window with the recorded title; presses only when the plan is
    /// Ready and the chosen control still reads the same immediately before the press.</summary>
    public static ReplayPlan Run(UiSelector step, bool press)
    {
        nint automation = Create(), condition = 0;
        var held = new List<nint>();
        var pointers = new List<nint[]>();
        try
        {
            condition = GetPtr(automation, 21);
            var windows = new List<UiWindowInfo>();
            for (nint h = GetTopWindow(0); h != 0; h = GetWindow(h, 2))
            {
                if (!(IsWindowVisible(h) || IsIconic(h)) || GetWindow(h, 4) != 0 || Title(h) != step.WindowTitle) continue;
                if (GetWindowThreadProcessId(h, out uint pid) == 0 || pid == Environment.ProcessId) continue;
                nint root = 0;
                if (((delegate* unmanaged[Stdcall]<nint, nint, nint*, int>)Vtbl(automation)[6])(automation, h, &root) < 0 || root == 0) continue;
                held.Add(root);
                nint array = 0;
                int hr = ((delegate* unmanaged[Stdcall]<nint, int, nint, nint*, int>)Vtbl(root)[6])(root, TreeScopeDescendants, condition, &array);
                var infos = new List<UiElementInfo>(); var ptrs = new List<nint>();
                if (hr >= 0 && array != 0)
                {
                    held.Add(array);
                    int count = GetInt(array, 3);
                    for (int i = 0; i < count && i < 2000; i++)
                    {
                        nint e = 0;
                        if (((delegate* unmanaged[Stdcall]<nint, int, nint*, int>)Vtbl(array)[4])(array, i, &e) < 0 || e == 0) continue;
                        held.Add(e);
                        try { infos.Add(Describe(e)); ptrs.Add(e); } catch (COMException) { }
                    }
                }
                windows.Add(new((long)h, ProcessName(h), step.WindowTitle, infos));
                pointers.Add([.. ptrs]);
            }
            var plan = ReplayPlanner.Decide(step, windows);
            if (!press || !plan.Ready) return plan;
            nint target = pointers[windows.IndexOf(plan.Window!)][plan.ElementIndex];
            var again = Describe(target);
            if (again != plan.Window!.Elements[plan.ElementIndex])
                return plan with { Verdict = ReplayVerdict.MeaningChanged, Explanation = "The control changed just before pressing. Nothing was pressed." };
            nint invoke = 0; Guid iid = IidInvokePattern;
            int phr = ((delegate* unmanaged[Stdcall]<nint, int, Guid*, nint*, int>)Vtbl(target)[14])(target, InvokePatternId, &iid, &invoke);
            if (phr < 0 || invoke == 0)
                return plan with { Verdict = ReplayVerdict.NoElement, Explanation = $"\"{step.Name}\" cannot be pressed through UI Automation. Nothing was pressed." };
            try { Marshal.ThrowExceptionForHR(((delegate* unmanaged[Stdcall]<nint, int>)Vtbl(invoke)[3])(invoke)); }
            finally { Release(invoke); }
            return plan with { Explanation = $"Pressed \"{step.Name}\" in \"{step.WindowTitle}\"." };
        }
        finally
        {
            for (int i = held.Count - 1; i >= 0; i--) Release(held[i]);
            Release(condition); Release(automation);
        }
    }
}
