param([Parameter(Mandatory)][int]$Variant, [string]$Log = (Join-Path $env:TEMP 'wf-invoice-clicks.log'), [string]$Impostor)
# Opens the window set for one variant and returns the process ids. -Impostor: path to a renamed powershell.exe copy.
$fx = Join-Path $PSScriptRoot 'invoice-window.ps1'
function Open($inv, [int]$l = 200, [int]$t = 150, $exe = 'powershell', [switch]$imp) {
  $args_ = @('-NoProfile', '-ExecutionPolicy', 'Bypass', '-Sta', '-WindowStyle', 'Hidden', '-File', $fx, '-Variant', $Variant, '-Log', $Log, '-Invoice', $inv, '-Left', $l, '-Top', $t)
  if ($imp) { $args_ += '-Impostor' }
  (Start-Process $exe -ArgumentList $args_ -PassThru).Id }
$ids = switch ($Variant) {
  2 { Open 1001 700 400 }
  7 { Open 1002 }
  8 { Open 1002 700 400; Open 1001 }
  9 { Open 1001; Open 1001 700 400 }
  19 { Open 1001 200 150 $Impostor -imp }
  default { Open 1001 } }
Start-Sleep 3; $ids
