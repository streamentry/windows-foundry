using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Text;
using FileOrganizer.Core;
using Xunit;

namespace FileOrganizer.Tests;

/// <summary>
/// Release checklist item 2.3 (docs/releases/file-organizer.md), with real cloud placeholders instead of attributes set by
/// hand. The Windows Cloud Files API (cldapi.dll, the mechanism OneDrive Files On-Demand uses) registers a sync root in a
/// temporary folder and creates online-only placeholders in it. The sync root counts every request for a placeholder's
/// content (FETCH_DATA), and these tests check that the app never makes one. The app's checks run in a child process
/// (FileOrganizer.KillHarness, view commands), because the process that owns the sync root sees extra attributes that an
/// ordinary app does not. No OneDrive account or client is used.
/// </summary>
public sealed class CloudFilesPlaceholderTests : IDisposable
{
    private const FileAttributes RecallOnDataAccess = (FileAttributes)0x00400000;

    private readonly string sandbox = Directory.CreateTempSubdirectory("invoice-cfapi-").FullName;
    private readonly string inbox;
    private readonly string journal;
    private readonly CloudSyncRoot syncRoot;

    public CloudFilesPlaceholderTests()
    {
        inbox = Path.Combine(sandbox, "inbox");
        journal = Path.Combine(sandbox, "journal");
        Directory.CreateDirectory(inbox);
        syncRoot = CloudSyncRoot.Start(inbox);
    }

    public void Dispose()
    {
        syncRoot.Dispose();
        Directory.Delete(sandbox, recursive: true);
    }

    [Fact]
    public void ReadByAnotherProcessIsCountedAsAContentRequest()
    {
        // Control for the app checks below, which run in child processes: their reads must reach this sync root too.
        string path = syncRoot.CreatePlaceholder(inbox, "control.pdf", size: 4096, DateTime.UtcNow);
        using Process child = StartView("read", path);
        bool counted = WaitUntil(() => syncRoot.FetchRequests > 0, TimeSpan.FromSeconds(30));
        child.Kill(entireProcessTree: true);
        child.WaitForExit();
        Assert.True(counted, "A read by another process did not reach the sync root, so the content-request count cannot be trusted.");
    }

    [Fact]
    public void AnAppProcessSeesARealPlaceholderAsNotLocal()
    {
        string path = syncRoot.CreatePlaceholder(inbox, "scan.pdf", size: 4096, DateTime.UtcNow);

        FileAttributes attributes = (FileAttributes)Convert.ToInt32(Expect(RunView("attrs", path), "ATTRS ")[2..], 16);
        Assert.True((attributes & RecallOnDataAccess) != 0, $"The app does not see RECALL_ON_DATA_ACCESS on a real placeholder: {attributes}.");
        Assert.True(Organizer.IsNotLocal(attributes), $"The app does not treat a real placeholder as not local: {attributes}.");
        Assert.Equal(0, syncRoot.FetchRequests);
    }

    [Fact]
    public void PreviewInsideASyncRootListsLocalFilesAndLeavesOutRealPlaceholders()
    {
        File.WriteAllText(Path.Combine(inbox, "local.pdf"), "local");
        syncRoot.CreatePlaceholder(inbox, "online.pdf", size: 4096, DateTime.UtcNow);

        Assert.Equal("local.pdf", Expect(RunView("preview", inbox), "PREVIEW "));
        Assert.Equal(0, syncRoot.FetchRequests);
    }

    [Fact]
    public void FilingPlanReportsARealPlaceholderAsSkippedWithoutReadingIt()
    {
        syncRoot.CreatePlaceholder(inbox, "scan.pdf", size: 4096, DateTime.UtcNow);

        Assert.Equal(ReviewText.Format("DocSkippedSpecial"), Expect(RunView("filing", inbox, "scan.pdf"), "FILING "));
        Assert.Equal(0, syncRoot.FetchRequests);
    }

    [Fact]
    public void ReconciliationSkipsARealPlaceholderWithoutReadingIt()
    {
        syncRoot.CreatePlaceholder(inbox, "scan.txt", size: 64, DateTime.UtcNow);

        var lines = RunView("reconcile", inbox, "scan.txt");
        Assert.Equal(ReviewText.Format("DocSkippedSpecial"), Expect(lines, "RECONCILE "));
        Assert.Equal("False", Expect(lines, "READ "));
        Assert.Equal(0, syncRoot.FetchRequests);
    }

    [Fact]
    public void MoveRefusesAFileThatBecameAPlaceholderAfterPreviewWithoutReadingIt()
    {
        string source = Path.Combine(inbox, "note.txt");
        string destination = Path.Combine(inbox, "Documents", "note.txt");
        File.WriteAllText(source, "original");
        var before = new FileInfo(source);
        long length = before.Length;
        DateTime written = before.LastWriteTimeUtc;
        File.Delete(source);
        syncRoot.CreatePlaceholder(inbox, "note.txt", length, written);

        var lines = RunView("apply", inbox, journal, source, destination, length.ToString(), written.Ticks.ToString());
        Assert.StartsWith("False ", Expect(lines, "MOVE "));
        Assert.True(File.Exists(source));
        Assert.False(File.Exists(destination));
        Assert.Equal(0, syncRoot.FetchRequests);
    }

    [Fact]
    public void UndoLeavesAMovedFileThatBecameAPlaceholderInPlaceWithoutReadingIt()
    {
        string source = Path.Combine(inbox, "note.txt");
        string destination = Path.Combine(inbox, "Documents", "note.txt");
        File.WriteAllText(source, "original");
        var before = new FileInfo(source);
        long length = before.Length;
        DateTime written = before.LastWriteTimeUtc;

        var applied = RunView("apply", inbox, journal, source, destination, length.ToString(), written.Ticks.ToString());
        Assert.StartsWith("True ", Expect(applied, "MOVE "));
        string batch = Expect(applied, "BATCH ");
        Assert.True(File.Exists(destination));

        File.Delete(destination);
        syncRoot.CreatePlaceholder(Path.Combine(inbox, "Documents"), "note.txt", length, written);

        Assert.Equal("0 1", Expect(RunView("undo", inbox, journal, batch), "UNDO "));
        Assert.True(File.Exists(destination));
        Assert.False(File.Exists(source));
        Assert.Equal(0, syncRoot.FetchRequests);
    }

    /// <summary>Starts one view command of FileOrganizer.KillHarness, the test-only child process.</summary>
    private static Process StartView(params string[] arguments)
    {
        string harness = Path.Combine(AppContext.BaseDirectory, "FileOrganizer.KillHarness.exe");
        Assert.True(File.Exists(harness), "Harness not built next to the tests: " + harness);
        var info = new ProcessStartInfo(harness)
        { UseShellExecute = false, CreateNoWindow = true, RedirectStandardOutput = true, RedirectStandardError = true };
        info.ArgumentList.Add("view");
        foreach (string argument in arguments) info.ArgumentList.Add(argument);
        return Process.Start(info)!;
    }

    /// <summary>Runs one view command and returns its output lines. A check that waits for a placeholder's content never
    /// finishes, so it is killed after a minute and the test fails.</summary>
    private static IReadOnlyList<string> RunView(params string[] arguments)
    {
        using Process process = StartView(arguments);
        Task<string> output = process.StandardOutput.ReadToEndAsync();
        Task<string> error = process.StandardError.ReadToEndAsync();
        if (!process.WaitForExit(TimeSpan.FromMinutes(1)))
        {
            process.Kill(entireProcessTree: true);
            process.WaitForExit(); // the folder cannot be deleted while the child still holds the placeholder open
            throw new TimeoutException("The app's check did not finish: it waited for a cloud file's content, which is a read of a placeholder.");
        }
        Assert.True(process.ExitCode == 0, "Harness failed: " + error.Result);
        return output.Result.Split('\n').Select(line => line.TrimEnd('\r')).Where(line => line.Length > 0).ToArray();
    }

    /// <summary>The rest of the single output line that starts with <paramref name="prefix"/>.</summary>
    private static string Expect(IReadOnlyList<string> lines, string prefix)
    {
        string[] matches = lines.Where(line => line.StartsWith(prefix, StringComparison.Ordinal)).ToArray();
        Assert.True(matches.Length == 1, $"Expected one '{prefix.Trim()}' line; the check printed: {string.Join(" / ", lines)}");
        return matches[0][prefix.Length..];
    }

    private static bool WaitUntil(Func<bool> condition, TimeSpan timeout)
    {
        DateTime stop = DateTime.UtcNow + timeout;
        while (DateTime.UtcNow < stop)
        {
            if (condition()) return true;
            Thread.Sleep(50);
        }
        return condition();
    }
}

/// <summary>
/// A Cloud Files sync root for one test folder. Each request for a placeholder's content is counted and never answered,
/// so a read waits until the sync root disconnects. A check that reads a placeholder therefore stalls and fails by its
/// timeout, and the count shows the read.
/// </summary>
internal sealed class CloudSyncRoot : IDisposable
{
    private readonly string root;
    private readonly CloudFilesNative.FetchDataCallback fetchData;
    private IntPtr connection;
    private bool registered;
    private int fetchRequests;

    private CloudSyncRoot(string root)
    {
        this.root = root;
        fetchData = OnFetchData;
    }

    public int FetchRequests => Volatile.Read(ref fetchRequests);

    public static CloudSyncRoot Start(string root)
    {
        var syncRoot = new CloudSyncRoot(root);
        try
        {
            syncRoot.Register();
            syncRoot.Connect();
            return syncRoot;
        }
        catch
        {
            syncRoot.Dispose();
            throw;
        }
    }

    /// <summary>Creates an online-only placeholder (no content, in sync) in <paramref name="directory"/>.</summary>
    public string CreatePlaceholder(string directory, string name, long size, DateTime lastWriteUtc)
    {
        byte[] identity = Encoding.Unicode.GetBytes(name);
        GCHandle handle = GCHandle.Alloc(identity, GCHandleType.Pinned);
        try
        {
            long time = lastWriteUtc.ToFileTimeUtc();
            var items = new[]
            {
                new CloudFilesNative.PlaceholderCreateInfo
                {
                    RelativeFileName = name,
                    FsMetadata = new CloudFilesNative.FsMetadata
                    {
                        BasicInfo = new CloudFilesNative.BasicInfo
                        {
                            CreationTime = time,
                            LastAccessTime = time,
                            LastWriteTime = time,
                            ChangeTime = time,
                            FileAttributes = (uint)FileAttributes.Normal,
                        },
                        FileSize = size,
                    },
                    FileIdentity = handle.AddrOfPinnedObject(),
                    FileIdentityLength = (uint)identity.Length,
                    Flags = CloudFilesNative.PlaceholderMarkInSync,
                },
            };
            Check(CloudFilesNative.CfCreatePlaceholders(directory, items, 1, 0, out uint processed), "CfCreatePlaceholders");
            if (processed != 1 || items[0].Result != 0)
                throw new IOException($"CfCreatePlaceholders did not create {name}: item result 0x{items[0].Result:X8}.");
        }
        finally
        {
            handle.Free();
        }
        return Path.Combine(directory, name);
    }

    public void Dispose()
    {
        if (connection != IntPtr.Zero)
        {
            CloudFilesNative.CfDisconnectSyncRoot(connection);
            connection = IntPtr.Zero;
        }
        if (registered)
        {
            Check(CloudFilesNative.CfUnregisterSyncRoot(root), "CfUnregisterSyncRoot");
            registered = false;
        }
    }

    private void Register()
    {
        byte[] identity = Encoding.Unicode.GetBytes("WindowsFoundryTest-" + Guid.NewGuid().ToString("N"));
        GCHandle handle = GCHandle.Alloc(identity, GCHandleType.Pinned);
        try
        {
            var registration = new CloudFilesNative.SyncRegistration
            {
                StructSize = (uint)Marshal.SizeOf<CloudFilesNative.SyncRegistration>(),
                ProviderName = "WindowsFoundryTest",
                ProviderVersion = "1.0",
                SyncRootIdentity = handle.AddrOfPinnedObject(),
                SyncRootIdentityLength = (uint)identity.Length,
                ProviderId = Guid.NewGuid(),
            };
            var policies = new CloudFilesNative.SyncPolicies
            {
                StructSize = (uint)Marshal.SizeOf<CloudFilesNative.SyncPolicies>(),
                Hydration = new() { Primary = CloudFilesNative.HydrationFull },
                Population = new() { Primary = CloudFilesNative.PopulationFull },
            };
            // The root is treated as fully populated: the provider does not answer population requests, so a listing or a
            // lookup inside the root would otherwise wait for it.
            Check(CloudFilesNative.CfRegisterSyncRoot(root, ref registration, ref policies, CloudFilesNative.RegisterDisableOnDemandPopulationOnRoot), "CfRegisterSyncRoot");
            registered = true;
        }
        finally
        {
            handle.Free();
        }
    }

    private void Connect()
    {
        var callbacks = new[]
        {
            new CloudFilesNative.CallbackRegistration
            {
                Type = CloudFilesNative.CallbackTypeFetchData,
                Callback = Marshal.GetFunctionPointerForDelegate(fetchData),
            },
            new CloudFilesNative.CallbackRegistration { Type = CloudFilesNative.CallbackTypeNone, Callback = IntPtr.Zero },
        };
        Check(CloudFilesNative.CfConnectSyncRoot(root, callbacks, IntPtr.Zero, 0, out connection), "CfConnectSyncRoot");
    }

    private void OnFetchData(IntPtr callbackInfo, IntPtr callbackParameters) => Interlocked.Increment(ref fetchRequests);

    private static void Check(int hresult, string api)
    {
        if (hresult != 0) throw new IOException($"{api} failed with HRESULT 0x{hresult:X8}.");
    }
}

/// <summary>The part of cfapi.h that the tests use (Windows 10 2004 or later).</summary>
internal static class CloudFilesNative
{
    private const string Library = "cldapi.dll";

    internal const int CallbackTypeFetchData = 0;
    internal const int CallbackTypeNone = -1;
    internal const ushort HydrationFull = 2;
    internal const ushort PopulationFull = 2;
    internal const uint PlaceholderMarkInSync = 0x2;
    internal const uint RegisterDisableOnDemandPopulationOnRoot = 0x2;

    [UnmanagedFunctionPointer(CallingConvention.Winapi)]
    internal delegate void FetchDataCallback(IntPtr callbackInfo, IntPtr callbackParameters);

    [StructLayout(LayoutKind.Sequential)]
    internal struct SyncRegistration
    {
        public uint StructSize;
        [MarshalAs(UnmanagedType.LPWStr)] public string ProviderName;
        [MarshalAs(UnmanagedType.LPWStr)] public string ProviderVersion;
        public IntPtr SyncRootIdentity;
        public uint SyncRootIdentityLength;
        public IntPtr FileIdentity;
        public uint FileIdentityLength;
        public Guid ProviderId;
    }

    [StructLayout(LayoutKind.Sequential)]
    internal struct HydrationPolicy
    {
        public ushort Primary;
        public ushort Modifier;
    }

    [StructLayout(LayoutKind.Sequential)]
    internal struct PopulationPolicy
    {
        public ushort Primary;
        public ushort Modifier;
    }

    [StructLayout(LayoutKind.Sequential)]
    internal struct SyncPolicies
    {
        public uint StructSize;
        public HydrationPolicy Hydration;
        public PopulationPolicy Population;
        public uint InSync;
        public uint HardLink;
        public uint PlaceholderManagement;
    }

    [StructLayout(LayoutKind.Sequential)]
    internal struct BasicInfo
    {
        public long CreationTime;
        public long LastAccessTime;
        public long LastWriteTime;
        public long ChangeTime;
        public uint FileAttributes;
    }

    [StructLayout(LayoutKind.Sequential)]
    internal struct FsMetadata
    {
        public BasicInfo BasicInfo;
        public long FileSize;
    }

    [StructLayout(LayoutKind.Sequential)]
    internal struct PlaceholderCreateInfo
    {
        [MarshalAs(UnmanagedType.LPWStr)] public string RelativeFileName;
        public FsMetadata FsMetadata;
        public IntPtr FileIdentity;
        public uint FileIdentityLength;
        public uint Flags;
        public int Result;
        public long CreateUsn;
    }

    [StructLayout(LayoutKind.Sequential)]
    internal struct CallbackRegistration
    {
        public int Type;
        public IntPtr Callback;
    }

    [DllImport(Library, CharSet = CharSet.Unicode)]
    internal static extern int CfRegisterSyncRoot(string syncRootPath, ref SyncRegistration registration, ref SyncPolicies policies, uint registerFlags);

    [DllImport(Library, CharSet = CharSet.Unicode)]
    internal static extern int CfUnregisterSyncRoot(string syncRootPath);

    [DllImport(Library, CharSet = CharSet.Unicode)]
    internal static extern int CfConnectSyncRoot(string syncRootPath, CallbackRegistration[] callbackTable, IntPtr callbackContext, uint connectFlags, out IntPtr connectionKey);

    [DllImport(Library)]
    internal static extern int CfDisconnectSyncRoot(IntPtr connectionKey);

    [DllImport(Library, CharSet = CharSet.Unicode)]
    internal static extern int CfCreatePlaceholders(string baseDirectoryPath, [In, Out] PlaceholderCreateInfo[] placeholderArray, uint placeholderCount, uint createFlags, out uint entriesProcessed);
}
