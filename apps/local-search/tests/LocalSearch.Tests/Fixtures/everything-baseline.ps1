param([string]$Fixture, [switch]$Probe)
# Needs Everything already installed by the PC's owner; this script installs nothing.
# Fixture: make-scan-fixture.ps1 -Root <new folder> -Seed <n>. Results go to <fixture>\everything-results.csv.
# Runs searches through Everything's own -search command line and reads the result count from its
# status bar. Everything's result list is not exposed to UI Automation, so each task is scored with a
# search scoped to the right file (count 1 = found). Everything drops quote characters given on its
# command line, so a space in a file name is matched with ? and an ID containing a space is given as
# two content: terms.
$ErrorActionPreference = 'Stop'
Add-Type -AssemblyName UIAutomationClient, UIAutomationTypes
$U = [Windows.Automation.AutomationElement]; $T = [Windows.Automation.TreeScope]
$exe = 'C:\Program Files\Everything\Everything.exe'
$win = $U::RootElement.FindFirst($T::Children, [Windows.Automation.PropertyCondition]::new($U::ClassNameProperty, 'EVERYTHING'))
if (-not $win) { Start-Process $exe; Start-Sleep 2; $win = $U::RootElement.FindFirst($T::Children, [Windows.Automation.PropertyCondition]::new($U::ClassNameProperty, 'EVERYTHING')) }
$bar = $win.FindFirst($T::Descendants, [Windows.Automation.PropertyCondition]::new($U::ClassNameProperty, 'msctls_statusbar32'))

function Count([string]$q) {
  Start-Process $exe -ArgumentList ('-search "' + $q + '"')
  for ($i = 0; $i -lt 50 -and $win.Current.Name -ne "$q - Everything"; $i++) { Start-Sleep -Milliseconds 100 }
  if ($win.Current.Name -ne "$q - Everything") { return -2 }
  $last = ''; $same = 0
  for ($i = 0; $i -lt 400 -and $same -lt 5; $i++) {
    Start-Sleep -Milliseconds 150
    $st = $bar.Current.Name
    if ($st -eq $last) { $same++ } else { $same = 0; $last = $st }
  }
  if ($last -match '([\d,]+) object') { [int]($Matches[1] -replace ',', '') } else { -1 }
}
function Terms([string]$id) { (($id -split ' ') | ForEach-Object { "content:$_" }) -join ' ' }

$scans = Join-Path $Fixture 'Scans'
if ($Probe) {
  "bare file name: $(Count "Scan?001.pdf")"
  "folder name only: $(Count "bench-search")"
  "a desktop-wide name: $(Count "notepad.exe")"
  "documents folder: $(Count "$([Environment]::GetFolderPath('MyDocuments'))\ ")"
  "control txt, right id: $(Count "$Fixture\Control\ content:INV-2026-0081")"
  "control txt, wrong id: $(Count "$Fixture\Control\ content:INV-2026-0082")"
  "scans by name: $(Count "$scans\ Scan")"
  "one scan by name: $(Count "$scans\Scan?001.pdf")"
  "scans content, title word printed on every page: $(Count "$scans\ content:Archive")"
  return
}
$tasks = Import-Csv (Join-Path $Fixture 'tasks.tsv') -Delimiter "`t"
$sw = [Diagnostics.Stopwatch]::StartNew()
$rows = foreach ($t in $tasks) {
  $file = Join-Path $scans ($t.file -replace ' ', '?')
  [pscustomobject]@{
    Query = $t.query; File = $t.file
    PrintedInFile = Count "$file $(Terms $t.printed)"
    TypedInFile = Count "$file $(Terms $t.query)"
    PrintedInFolder = Count "$scans\ $(Terms $t.printed)"
  }
}
$sw.Stop()
$rows | Export-Csv (Join-Path $Fixture 'everything-results.csv') -NoTypeInformation
"tasks: $($rows.Count) in $([int]$sw.Elapsed.TotalSeconds) s"
"found (printed form, scoped to the right file): $(@($rows | ? PrintedInFile -eq 1).Count)"
"found (as typed, scoped to the right file): $(@($rows | ? TypedInFile -eq 1).Count)"
"folder-wide searches with any result: $(@($rows | ? PrintedInFolder -gt 0).Count)"
"searches not applied (-2) or unreadable (-1): $(@($rows | ? { $_.PrintedInFile -lt 0 -or $_.TypedInFile -lt 0 -or $_.PrintedInFolder -lt 0 }).Count)"
