<#
Runs the Windows App Certification Kit (appcert.exe from the Windows SDK) against one MSIX package and
summarizes the result. The package must be installable on this machine (signed by a trusted certificate,
or Store-flavor in a Store submission check). Exit code 0 only when the overall result is PASS.
#>
param(
  [Parameter(Mandatory)][string]$Package,
  [Parameter(Mandatory)][string]$Report
)
$ErrorActionPreference = 'Stop'
$kits = @("${env:ProgramFiles(x86)}\Windows Kits\10\App Certification Kit\appcert.exe", "$env:ProgramFiles\Windows Kits\10\App Certification Kit\appcert.exe")
$appcert = $kits | Where-Object { Test-Path $_ } | Select-Object -First 1
if (-not $appcert) { throw 'appcert.exe not found. Install the Windows SDK with the App Certification Kit.' }
if (-not (Test-Path $Package)) { throw "Package not found: $Package" }
New-Item -ItemType Directory -Force -Path (Split-Path $Report) | Out-Null
Remove-Item $Report -ErrorAction SilentlyContinue

& $appcert reset | Out-Null
& $appcert test -appxpackagepath $Package -reportoutputpath $Report
if (-not (Test-Path $Report)) { throw "appcert produced no report (exit $LASTEXITCODE)" }

[xml]$xml = Get-Content -Raw $Report
$overall = $xml.REPORT.OVERALL_RESULT
"WACK overall result: $overall"
foreach ($test in $xml.SelectNodes('//TEST')) {
  $result = $test.RESULT.'#cdata-section'
  if (-not $result) { $result = $test.RESULT.InnerText }
  # Optional tests do not affect the overall result; on WinUI apps they flag Windows App SDK framework files.
  $kind = if ($test.OPTIONAL -eq 'TRUE') { 'optional ' } else { '' }
  if ($result -and $result.Trim() -ne 'PASS') { "  $kind$($result.Trim()): $($test.NAME)" }
}
if ($overall -ne 'PASS') { exit 1 }
