param([Parameter(Mandatory)][ValidatePattern('^P\d{2}$')][string]$Participant,
      [Parameter(Mandatory)][string]$App, [Parameter(Mandatory)][ValidateSet('app', 'incumbent')][string]$Condition,
      [Parameter(Mandatory)][ValidateSet(1, 2)][int]$Order, [Parameter(Mandatory)][string]$Task,
      [string]$Csv = (Join-Path $PSScriptRoot 'results.csv'))
# Facilitator stopwatch for USER_STUDY_KIT.md. Records only: participant code, app, condition, order, task, seconds,
# outcome, error count and an optional comment. No names, no screen capture.
if (-not (Test-Path $Csv)) { 'participant,app,condition,order,task,seconds,outcome,errors,comment' | Set-Content -Encoding utf8 $Csv }
Read-Host "Read the task card for '$Task' ($Condition). Press Enter when the participant says start"
$w = [Diagnostics.Stopwatch]::StartNew()
Read-Host 'Press Enter when the participant says done or gives up'
$w.Stop()
do { $outcome = Read-Host 'Outcome: c = completed correctly, p = completed with errors, g = gave up' } until ($outcome -in 'c', 'p', 'g')
$errors = Read-Host 'Number of scored errors (wrong deliveries, leaked areas, wrong items...)'; if ($errors -notmatch '^\d+$') { $errors = '0' }
$comment = (Read-Host 'Optional comment, no names').Replace('"', "'")
$row = '{0},{1},{2},{3},{4},{5:F1},{6},{7},"{8}"' -f $Participant, $App, $Condition, $Order, $Task, $w.Elapsed.TotalSeconds, @{ c = 'completed'; p = 'errors'; g = 'gave-up' }[$outcome], $errors, $comment
Add-Content -Encoding utf8 $Csv $row
"Saved: $row"
