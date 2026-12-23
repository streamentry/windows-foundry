# Real Store screenshots: runs an app at 1600x900 with synthetic sample data and saves its window.
# Used by apps/<slug>/tests/ui/store-shots.ps1 through ui-capture.yml. Partner Center needs at least 1366x768.
Import-Module (Join-Path $PSScriptRoot 'FoundryUi.psm1') -Force -Global
Add-Type -AssemblyName System.Drawing

function Invoke-StoreShots {
  <# Starts the app maximized, runs -Script with $app and an empty sample folder, saves store-1.png. #>
  param([Parameter(Mandatory)][string]$Exe, [Parameter(Mandatory)][string]$Slug, [Parameter(Mandatory)][scriptblock]$Script)
  $ErrorActionPreference = 'Stop'
  if ($env:GITHUB_ACTIONS -eq 'true') { Set-DisplayResolution -Width 1600 -Height 900 -Force | Out-Null; Start-Sleep -Seconds 2 }
  $root = if ($env:GITHUB_WORKSPACE) { $env:GITHUB_WORKSPACE } else { [IO.Path]::GetTempPath() }
  $out = Join-Path $root "ui-capture\$Slug"
  $sample = 'C:\Samples'
  if (Test-Path $sample) { throw "$sample already exists; it is created only on a clean runner." }
  New-Item -ItemType Directory -Force -Path $sample, $out | Out-Null
  $app = Start-FoundryApp -Exe (Resolve-Path $Exe).Path
  $failure = $null
  try {
    Maximize-FoundryWindow $app
    try { & $Script $app $sample } catch { $failure = $_ }
    $shot = Save-FoundryWindowImage $app (Join-Path $out 'store-1.png')
    Write-Output "store-1.png $($shot.Width)x$($shot.Height)"
  } finally { Stop-FoundryApp $app; Remove-Item -Recurse -Force $sample }
  if ($failure) { throw $failure }
  if ($shot.Width -lt 1366 -or $shot.Height -lt 768) { throw "Too small for Partner Center: $($shot.Width)x$($shot.Height)" }
}

function New-SampleImage {
  <# Draws a plain synthetic picture: a page of text lines (-Lines) or a coloured shape (-Color). #>
  param([Parameter(Mandatory)][string]$Path, [string[]]$Lines, [string]$Color = '#4C6900', [int]$Width = 1600, [int]$Height = 1200)
  $b = [Drawing.Bitmap]::new($Width, $Height); $g = [Drawing.Graphics]::FromImage($b)
  try {
    $g.SmoothingMode = 'AntiAlias'; $g.TextRenderingHint = 'AntiAlias'; $g.Clear([Drawing.Color]::White)
    if ($Lines) {
      $font = [Drawing.Font]::new('Arial', 34, [Drawing.GraphicsUnit]::Pixel); $y = 120
      foreach ($l in $Lines) { $g.DrawString($l, $font, [Drawing.Brushes]::Black, 120, $y); $y += 70 }
    } else {
      $brush = [Drawing.SolidBrush]::new([Drawing.ColorTranslator]::FromHtml($Color))
      $g.FillEllipse($brush, [int]($Width * .25), [int]($Height * .2), [int]($Width * .5), [int]($Height * .6))
      $g.FillRectangle([Drawing.Brushes]::DimGray, [int]($Width * .45), [int]($Height * .1), [int]($Width * .1), [int]($Height * .15))
    }
    $format = if ($Path -like '*.jpg') { [Drawing.Imaging.ImageFormat]::Jpeg } else { [Drawing.Imaging.ImageFormat]::Png }
    $b.Save($Path, $format)
  } finally { $g.Dispose(); $b.Dispose() }
}

function Invoke-NamedButton {
  param([Parameter(Mandatory)]$App, [Parameter(Mandatory)][string]$Name)
  $type = [Windows.Automation.PropertyCondition]::new([Windows.Automation.AutomationElement]::ControlTypeProperty, [Windows.Automation.ControlType]::Button)
  $byName = [Windows.Automation.PropertyCondition]::new([Windows.Automation.AutomationElement]::NameProperty, $Name)
  $e = $App.Window.FindFirst([Windows.Automation.TreeScope]::Descendants, [Windows.Automation.AndCondition]::new($type, $byName))
  if (-not $e) { throw "Button not found: $Name" }
  $e.GetCurrentPattern([Windows.Automation.InvokePattern]::Pattern).Invoke()
}

function Select-FirstRow {
  param([Parameter(Mandatory)]$App, [Parameter(Mandatory)][string]$List, [int]$TimeoutMs = 60000)
  $clock = [Diagnostics.Stopwatch]::StartNew()
  $isRow = [Windows.Automation.PropertyCondition]::new([Windows.Automation.AutomationElement]::ControlTypeProperty, [Windows.Automation.ControlType]::ListItem)
  do {
    $row = (Find-FoundryElement $App $List).FindFirst([Windows.Automation.TreeScope]::Descendants, $isRow)
    if ($row) { $row.GetCurrentPattern([Windows.Automation.SelectionItemPattern]::Pattern).Select(); return }
    Start-Sleep -Milliseconds 200
  } while ($clock.ElapsedMilliseconds -lt $TimeoutMs)
  throw "No rows in $List"
}

Export-ModuleMember -Function Invoke-StoreShots, New-SampleImage, Invoke-NamedButton, Select-FirstRow
