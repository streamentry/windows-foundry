param([string[]]$Exe, [int]$Minutes = 5)
# Runs each status bar side by side: warm up 30 s, then measure its CPU time for N minutes visible, then N minutes
# minimized (ShowWindow SW_MINIMIZE). Pass several executables as a comma-separated list.
Add-Type -Namespace W -Name U -MemberDefinition '[DllImport("user32.dll")] public static extern bool ShowWindow(IntPtr h, int c);'
$procs = foreach ($e in ($Exe -split ',')) { Start-Process $e -PassThru }
try {
  Start-Sleep 30
  foreach ($phase in 'visible', 'minimized') {
    if ($phase -eq 'minimized') { foreach ($p in $procs) { $p.Refresh(); [W.U]::ShowWindow($p.MainWindowHandle, 6) | Out-Null }; Start-Sleep 5 }
    $start = foreach ($p in $procs) { $p.Refresh(); $p.TotalProcessorTime.TotalMilliseconds }
    Start-Sleep ($Minutes * 60)
    for ($i = 0; $i -lt $procs.Count; $i++) {
      $p = $procs[$i]; $p.Refresh()
      $ms = $p.TotalProcessorTime.TotalMilliseconds - $start[$i]
      "{0,-10} {1,-40} CPU {2,8:F0} ms in {3} min = {4:F2} ms/min; working set {5:F0} MB" -f $phase, ($p.Path -replace '.*\\(\w+)\\[^\\]*\\Deskbar.App.exe', '$1'), $ms, $Minutes, ($ms / $Minutes), ($p.WorkingSet64 / 1MB)
    }
  }
} finally { $procs | ForEach-Object { Stop-Process -Id $_.Id -ErrorAction SilentlyContinue } }
