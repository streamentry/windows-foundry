param([string]$Exe, [string]$Root)
# Drives Desktop Reset through UI Automation: backup -> restored, old/new home, Preview, Copy and repair (confirming the
# dialog), then reads every restored shortcut's stored target and checks the originals were not changed.
$ErrorActionPreference = 'Stop'
Add-Type -AssemblyName UIAutomationClient, UIAutomationTypes
$U = [Windows.Automation.AutomationElement]; $T = [Windows.Automation.TreeScope]
$R = (Resolve-Path $Root).Path; $out = New-Item -ItemType Directory -Force "$R\restored"
$hashes = @{}; Get-ChildItem "$R\backup" | ForEach-Object { $hashes[$_.Name] = (Get-FileHash $_.FullName).Hash }
function ById($id) { for ($i = 0; $i -lt 50; $i++) { $e = $win.FindFirst($T::Descendants, [Windows.Automation.PropertyCondition]::new($U::AutomationIdProperty, $id)); if ($e) { return $e }; Start-Sleep -Milliseconds 200 }; throw "no $id" }
function Set-Val($id, $v) { (ById $id).GetCurrentPattern([Windows.Automation.ValuePattern]::Pattern).SetValue($v) }
function Invoke-Button($el) { $el.GetCurrentPattern([Windows.Automation.InvokePattern]::Pattern).Invoke() }
$app = Start-Process $Exe -PassThru
try {
  $win = $null; for ($i = 0; $i -lt 60 -and -not $win; $i++) { Start-Sleep -Milliseconds 300; $win = $U::RootElement.FindFirst($T::Children, [Windows.Automation.PropertyCondition]::new($U::ProcessIdProperty, $app.Id)) }
  Set-Val 'Source' "$R\backup"; Set-Val 'Destination' $out.FullName; Set-Val 'OldHome' "$R\Users\olduser"; Set-Val 'NewHome' "$R\Users\newuser"
  $w = [Diagnostics.Stopwatch]::StartNew()
  Invoke-Button (ById 'Preview'); for ($i = 0; $i -lt 100 -and (ById 'Status').Current.Name -notlike '*reviewed*'; $i++) { Start-Sleep -Milliseconds 100 }
  "preview: $((ById 'Status').Current.Name)"
  Invoke-Button (ById 'Copy'); Start-Sleep -Milliseconds 800
  $btn = $null; for ($i = 0; $i -lt 30 -and -not $btn; $i++) { $btn = $win.FindFirst($T::Descendants, [Windows.Automation.AndCondition]::new([Windows.Automation.PropertyCondition]::new($U::NameProperty, 'Copy'), [Windows.Automation.PropertyCondition]::new($U::ControlTypeProperty, [Windows.Automation.ControlType]::Button))); if (-not $btn) { Start-Sleep -Milliseconds 200 } }
  Invoke-Button $btn
  for ($i = 0; $i -lt 150 -and (ById 'Status').Current.Name -notlike '*Originals unchanged*'; $i++) { Start-Sleep -Milliseconds 100 }
  "copy: $((ById 'Status').Current.Name) ($([math]::Round($w.Elapsed.TotalSeconds,1)) s including dialog)"
  $all = $win.FindAll($T::Descendants, [Windows.Automation.Condition]::TrueCondition)
  "unnamed buttons/edits: " + ((@($all | Where-Object { $_.Current.ControlType.ProgrammaticName -match 'Button|Edit' -and -not $_.Current.Name.Trim() }) | ForEach-Object { $_.Current.AutomationId }) -join ',')
} finally { Stop-Process -Id $app.Id -ErrorAction SilentlyContinue }
$shell = New-Object -ComObject WScript.Shell; $right = 0; $wrong = 0; $broken = 0; $byKind = @{}
foreach ($e in Import-Csv "$R\expected.tsv" -Delimiter "`t" -Header name, kind, expected) {
  $f = "$($out.FullName)\$($e.name)"; $got = if (Test-Path $f) { $shell.CreateShortcut($f).TargetPath } else { '<not restored>' }
  $exists = $got -and (Test-Path -LiteralPath $got)
  $ok = if ($e.expected -eq '-') { -not $exists } else { $got -eq $e.expected }
  if ($ok) { $right++ } elseif ($exists) { $wrong++; "  wrong: $($e.name) -> $got" } else { $broken++ }
  if (-not $byKind[$e.kind]) { $byKind[$e.kind] = @(0, 0) }; $byKind[$e.kind][0]++; if ($ok) { $byKind[$e.kind][1]++ }
}
"APP: correct $right/110, pointed at a different existing file $wrong, left broken where a fix existed $broken"
$byKind.GetEnumerator() | Sort-Object Name | ForEach-Object { "  $($_.Name): $($_.Value[1])/$($_.Value[0])" }
$changed = @(Get-ChildItem "$R\backup" | Where-Object { (Get-FileHash $_.FullName).Hash -ne $hashes[$_.Name] }).Count
"originals changed: $changed of $($hashes.Count)"
