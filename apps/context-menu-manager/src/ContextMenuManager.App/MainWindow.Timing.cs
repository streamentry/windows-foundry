using System.Diagnostics;
using ContextMenuManager.Core;
using Microsoft.UI.Xaml;
using Microsoft.Win32;

namespace ContextMenuManager.App;

/// <summary>"Find what slows its menu": time the menu in a helper process, then each add-on alone in one of its own. Nothing is changed.</summary>
public sealed partial class MainWindow
{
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

    private static async Task<double> TimeOnce(string file, HandlerCandidate? handler = null)
    {
        string helper = Environment.ProcessPath ?? throw new IOException("The timing helper did not start.");
        var start = new ProcessStartInfo(helper) { UseShellExecute = false, RedirectStandardOutput = true, RedirectStandardError = true, CreateNoWindow = true };
        start.ArgumentList.Add(Program.TimeMenuArgument);
        start.ArgumentList.Add(file);
        start.ArgumentList.Add(MenuDiagnosis.Repeats.ToString(System.Globalization.CultureInfo.InvariantCulture));
        if (handler is not null)
        {
            start.ArgumentList.Add(handler.Clsid);
            start.ArgumentList.Add(handler.Class);
        }
        using var process = Process.Start(start) ?? throw new IOException("The timing helper did not start.");
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(60));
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
            throw new TimeoutException("did not finish within a minute");
        }
    }

    private static async Task<HandlerTiming> TimeHandler(string file, HandlerCandidate handler)
    {
        try { return MenuDiagnosis.Timed(handler, await TimeOnce(file, handler)); }
        catch (TimeoutException ex) { return MenuDiagnosis.NotTimed(handler, ex.Message, hanging: true); }
        catch (Exception ex) when (ex is IOException or FormatException or ArgumentException) { return MenuDiagnosis.NotTimed(handler, ex.Message, hanging: false); }
    }

    private async void TimeMenuClicked(object sender, RoutedEventArgs e)
    {
        string file = FileToTime.Text.Trim().Trim('"');
        TimeMenu.IsEnabled = false;
        Output.Text = "";
        try
        {
            if (!Path.IsPathFullyQualified(file) || !File.Exists(file) || file.StartsWith(@"\\", StringComparison.Ordinal))
                throw new ArgumentException("Enter the full path of an existing local file.");
            Status.Text = "Finding the add-ons Windows loads for this file...";
            var (candidates, classes) = await Task.Run(() => FindCandidates(file));
            Status.Text = "Timing the menu as Explorer builds it...";
            string whole;
            try { whole = $"{await TimeOnce(file):F0} ms (median of {MenuDiagnosis.Repeats - 1} warm builds)"; }
            catch (TimeoutException) { whole = "over a minute; an add-on may be hanging"; }
            var timings = new List<HandlerTiming>();
            foreach (var candidate in candidates)
            {
                Status.Text = $"Timing add-on {timings.Count + 1} of {candidates.Count}: {candidate.Name}";
                timings.Add(await TimeHandler(file, candidate));
            }
            var slow = timings.Where(x => x.Slow).OrderByDescending(x => x.Ms ?? double.MaxValue).ToArray();
            var lines = new List<string>
            {
                $"Right-click menu for {Path.GetFileName(file)}: {whole}.",
                $"{candidates.Count} legacy add-ons apply (classes: {string.Join(", ", classes)}). Each was loaded and timed by itself.",
                "",
            };
            lines.Add(slow.Length == 0
                ? $"No single add-on takes {MenuDiagnosis.SlowThresholdMs:F0} ms or more."
                : $"{slow.Length} add-on{(slow.Length == 1 ? "" : "s")} slow this menu:");
            foreach (var x in slow) lines.Add($"  {(x.Ms is { } ms ? $"Adds about {ms:F0} ms" : "Hangs")}: {x.Handler.Name}  {x.Handler.Clsid}  ({Describe(x.Handler.Clsid)}; registered for {x.Handler.Class}{(x.Problem is null ? "" : "; " + x.Problem)})");
            if (slow.Length > 0) lines.Add("To speed up the menu, update or uninstall the program an add-on belongs to, or turn off its menu item in that program's own settings.");
            var rest = timings.Where(x => !x.Slow && x.Ms is not null).OrderByDescending(x => x.Ms).ToArray();
            if (rest.Length > 0)
            {
                lines.Add("");
                lines.Add($"Not slow (under {MenuDiagnosis.SlowThresholdMs:F0} ms each):");
                foreach (var x in rest) lines.Add($"  {x.Ms:F0} ms  {x.Handler.Name}  ({Describe(x.Handler.Clsid)})");
            }
            var untimed = timings.Where(x => !x.Slow && x.Ms is null).ToArray();
            if (untimed.Length > 0)
            {
                lines.Add("");
                lines.Add("Could not be timed:");
                foreach (var x in untimed) lines.Add($"  {x.Handler.Name}  ({Describe(x.Handler.Clsid)}): {x.Problem}");
            }
            lines.Add("");
            lines.Add("Not timed: modern (packaged) menu items and Explorer's own items. Times come from a helper process, not Explorer itself; the first right-click after sign-in is slower.");
            Output.Text = string.Join("\n", lines);
            Status.Text = (slow.Length == 0 ? "No slow add-on found." : slow[0].Ms is { } most ? $"Slowest: {slow[0].Handler.Name}, about {most:F0} ms." : $"{slow[0].Handler.Name} did not finish within a minute.") + " No setting was changed.";
        }
        catch (Exception ex) when (ex is ArgumentException or IOException or UnauthorizedAccessException or System.Security.SecurityException or FormatException or System.ComponentModel.Win32Exception)
        {
            Status.Text = ex.Message;
        }
        finally { TimeMenu.IsEnabled = true; }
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

    private void OpenAppsClicked(object sender, RoutedEventArgs e)
    {
        try { using var opened = Process.Start(new ProcessStartInfo("ms-settings:appsfeatures") { UseShellExecute = true }); }
        catch (System.ComponentModel.Win32Exception ex) { Status.Text = ex.Message; }
    }
}
