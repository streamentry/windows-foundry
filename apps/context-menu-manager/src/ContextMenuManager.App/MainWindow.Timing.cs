using System.Diagnostics;
using ContextMenuManager.Core;
using Microsoft.UI.Xaml;
using Microsoft.Win32;

namespace ContextMenuManager.App;

/// <summary>"Find what slows its menu": time the menu in a helper process, block each candidate in turn, restore.</summary>
public sealed partial class MainWindow
{
    private HandlerEffect? slowest;

    /// <summary>Removes this app's own entries from the per-user Blocked list; values it did not create are never touched.</summary>
    private static int RemoveOwnBlocks(string marker)
    {
        using var key = Registry.CurrentUser.OpenSubKey(MenuDiagnosis.BlockedKey, writable: true);
        if (key is null) return 0;
        var values = key.GetValueNames().ToDictionary(n => n, n => key.GetValue(n) as string, StringComparer.OrdinalIgnoreCase);
        var own = MenuDiagnosis.OwnEntries(values, marker);
        foreach (string name in own) key.DeleteValue(name, throwOnMissingValue: false);
        return own.Count;
    }

    private static HashSet<string> AlreadyBlocked()
    {
        var set = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var hive in new[] { Registry.CurrentUser, Registry.LocalMachine })
        {
            using var key = hive.OpenSubKey(MenuDiagnosis.BlockedKey);
            if (key is null) continue;
            foreach (string name in key.GetValueNames())
                if (Guid.TryParse(name, out _)) set.Add(Inventory.NormalizeHandler(name));
        }
        return set;
    }

    private static string? DefaultValue(RegistryKey root, string path)
    {
        using var key = root.OpenSubKey(path);
        return key?.GetValue(null) as string;
    }

    /// <summary>Handlers registered for the file's classes, read from the merged HKCR view the shell uses.</summary>
    private static (IReadOnlyList<HandlerCandidate> Candidates, IReadOnlyList<string> Classes) FindCandidates(string file)
    {
        string extension = Path.GetExtension(file);
        string? progId = DefaultValue(Registry.ClassesRoot, extension);
        string? userChoice;
        using (var choice = Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Explorer\FileExts\" + extension + @"\UserChoice"))
            userChoice = choice?.GetValue("ProgId") as string;
        string? perceived;
        using (var ext = Registry.ClassesRoot.OpenSubKey(extension))
            perceived = ext?.GetValue("PerceivedType") as string;
        var classes = MenuDiagnosis.FileClasses(extension, progId, userChoice, perceived);
        var registered = new List<HandlerCandidate>();
        foreach (string cls in classes)
        {
            using var handlers = Registry.ClassesRoot.OpenSubKey(cls + @"\shellex\ContextMenuHandlers");
            if (handlers is null) continue;
            foreach (string name in handlers.GetSubKeyNames().Take(200))
            {
                string? value = DefaultValue(handlers, name);
                string clsid = Guid.TryParse(value, out _) ? value! : name; // some handlers are registered by CLSID key name
                registered.Add(new(cls, name, clsid));
            }
        }
        return (MenuDiagnosis.Candidates(registered, AlreadyBlocked()), classes);
    }

    private static async Task<double> TimeMenuOnce(string file, CancellationToken token)
    {
        string helper = Path.Combine(AppContext.BaseDirectory, "ContextMenuManager.MenuTimer.exe");
        if (!File.Exists(helper)) throw new FileNotFoundException("The timing helper is missing from the app folder.");
        var start = new ProcessStartInfo(helper) { UseShellExecute = false, RedirectStandardOutput = true, RedirectStandardError = true, CreateNoWindow = true };
        start.ArgumentList.Add(file);
        start.ArgumentList.Add(MenuDiagnosis.Repeats.ToString(System.Globalization.CultureInfo.InvariantCulture));
        using var process = Process.Start(start) ?? throw new IOException("The timing helper did not start.");
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(token);
        timeout.CancelAfter(TimeSpan.FromSeconds(60));
        try
        {
            var output = process.StandardOutput.ReadToEndAsync(timeout.Token);
            var error = process.StandardError.ReadToEndAsync(timeout.Token);
            await process.WaitForExitAsync(timeout.Token);
            if (process.ExitCode != 0) throw new IOException((await error).Trim() is { Length: > 0 } e ? e : "The timing helper failed.");
            return MenuDiagnosis.WarmMedian(MenuDiagnosis.ParseTimings(await output));
        }
        catch (OperationCanceledException)
        {
            try { process.Kill(entireProcessTree: true); } catch (InvalidOperationException) { }
            if (token.IsCancellationRequested) throw;
            throw new TimeoutException("Building the menu took over a minute; an add-on may be hanging.");
        }
    }

    private async void TimeMenuClicked(object sender, RoutedEventArgs e)
    {
        string file = FileToTime.Text.Trim().Trim('"');
        TimeMenu.IsEnabled = TurnOff.IsEnabled = TurnOn.IsEnabled = false;
        slowest = null;
        Output.Text = "";
        try
        {
            if (!Path.IsPathFullyQualified(file) || !File.Exists(file) || file.StartsWith(@"\\", StringComparison.Ordinal))
                throw new ArgumentException("Enter the full path of an existing local file.");
            Status.Text = "Finding the add-ons Windows loads for this file...";
            var (candidates, classes) = await Task.Run(() => FindCandidates(file));
            Status.Text = "Timing the menu as Explorer builds it...";
            double baseline = await TimeMenuOnce(file, CancellationToken.None);
            var effects = new List<HandlerEffect>();
            int done = 0;
            foreach (var candidate in candidates)
            {
                Status.Text = $"Timing without add-on {++done} of {candidates.Count}: {candidate.Name}";
                using (var key = Registry.CurrentUser.CreateSubKey(MenuDiagnosis.BlockedKey, writable: true))
                    key.SetValue(candidate.Clsid, MenuDiagnosis.TestMarker);
                try { effects.Add(MenuDiagnosis.Effect(candidate, baseline, await TimeMenuOnce(file, CancellationToken.None))); }
                finally { RemoveOwnBlocks(MenuDiagnosis.TestMarker); }
            }
            double after = await TimeMenuOnce(file, CancellationToken.None);
            var slow = effects.Where(x => x.Slow).OrderByDescending(x => x.AddedMs).ToArray();
            slowest = slow.FirstOrDefault();
            var lines = new List<string>
            {
                $"Right-click menu for {Path.GetFileName(file)}: {baseline:F0} ms (median of {MenuDiagnosis.Repeats - 1} warm builds; {after:F0} ms again at the end).",
                $"{candidates.Count} legacy add-ons apply (classes: {string.Join(", ", classes)}). Each was turned off for one timing and turned back on.",
                "",
            };
            lines.Add(slow.Length == 0
                ? $"No single add-on adds {MenuDiagnosis.SlowThresholdMs:F0} ms or more."
                : $"{slow.Length} add-on{(slow.Length == 1 ? "" : "s")} slow this menu:");
            foreach (var x in slow) lines.Add($"  Adds about {x.AddedMs:F0} ms: {x.Handler.Name}  {x.Handler.Clsid}  ({Describe(x.Handler.Clsid)}; registered for {x.Handler.Class})");
            var rest = effects.Except(slow).OrderByDescending(x => x.AddedMs).ToArray();
            if (rest.Length > 0)
            {
                lines.Add("");
                lines.Add($"Not slow (under {MenuDiagnosis.SlowThresholdMs:F0} ms each):");
                foreach (var x in rest) lines.Add($"  {x.AddedMs:F0} ms  {x.Handler.Name}  ({Describe(x.Handler.Clsid)})");
            }
            lines.Add("");
            lines.Add("Not timed: modern (packaged) menu items and Explorer's own items. Times come from a helper process, not Explorer itself; the first right-click after sign-in is slower.");
            Output.Text = string.Join("\n", lines);
            Status.Text = slowest is null ? "No slow add-on found. Nothing was left changed." : $"Slowest: {slowest.Handler.Name}, about {slowest.AddedMs:F0} ms. Nothing was left changed.";
            TurnOff.IsEnabled = slowest is not null;
        }
        catch (Exception ex) when (ex is ArgumentException or IOException or UnauthorizedAccessException or System.Security.SecurityException or FormatException or TimeoutException or System.ComponentModel.Win32Exception)
        {
            int restored = RemoveOwnBlocks(MenuDiagnosis.TestMarker);
            Status.Text = ex.Message + (restored > 0 ? $" Restored {restored} add-on(s) turned off for timing." : "");
        }
        finally { TimeMenu.IsEnabled = TurnOn.IsEnabled = true; }
    }

    /// <summary>The handler's file and publisher from its registration, without loading it.</summary>
    private static string Describe(string clsid)
    {
        try
        {
            string? path = DefaultValue(Registry.ClassesRoot, @"CLSID\" + clsid + @"\InprocServer32");
            if (string.IsNullOrWhiteSpace(path)) return "file not registered";
            path = Environment.ExpandEnvironmentVariables(path.Trim('"'));
            if (!Path.IsPathFullyQualified(path)) return path;
            if (!File.Exists(path)) return path + ", file missing";
            string? company = FileVersionInfo.GetVersionInfo(path).CompanyName;
            return string.IsNullOrWhiteSpace(company) ? path : $"{company}, {path}";
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or System.Security.SecurityException or ArgumentException) { return "file unknown"; }
    }

    private void TurnOffClicked(object sender, RoutedEventArgs e)
    {
        if (slowest is null) return;
        try
        {
            using var key = Registry.CurrentUser.CreateSubKey(MenuDiagnosis.BlockedKey, writable: true);
            if (key.GetValue(slowest.Handler.Clsid) is not null) { Status.Text = "That add-on is already turned off."; return; }
            key.SetValue(slowest.Handler.Clsid, MenuDiagnosis.OffMarker);
            Status.Text = $"Turned off {slowest.Handler.Name} for your account only. Windows that are already open may keep it until Explorer restarts. Use \"Turn back on\" to undo.";
            TurnOff.IsEnabled = false;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or System.Security.SecurityException) { Status.Text = ex.Message; }
    }

    private void TurnOnClicked(object sender, RoutedEventArgs e)
    {
        try
        {
            int restored = RemoveOwnBlocks(MenuDiagnosis.OffMarker);
            Status.Text = restored == 0 ? "No add-ons were turned off by Explorer Doctor." : $"Turned {restored} add-on(s) back on.";
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or System.Security.SecurityException) { Status.Text = ex.Message; }
    }
}
