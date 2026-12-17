param([Parameter(Mandatory)][ValidatePattern('^P\d{2}$')][string]$Participant,
      [Parameter(Mandatory)][ValidateRange(1, 7)][int]$Day,
      [Parameter(Mandatory)][ValidateSet('T', 'C', 'I', 'free')][string]$Condition,
      [string]$Csv = (Join-Path $PSScriptRoot 'diary.csv'))
# Evening diary for the Intentional Focus pilot (USER_STUDY_KIT.md). Records only counts and yes/no answers:
# no app names, sites, window titles or work content.
function Read-Count($q) { do { $a = Read-Host $q } until ($a -match '^\d{1,3}$'); [int]$a }
function Read-YesNo($q) { do { $a = (Read-Host "$q (y/n)").ToLowerInvariant() } until ($a -in 'y', 'n'); $a -eq 'y' }
if (-not (Test-Path $Csv)) { 'participant,day,condition,sessions,unwanted_switches,disruptions,emergency_needed,emergency_worked,comment' | Set-Content -Encoding utf8 $Csv }
$sessions = Read-Count 'How many focus sessions did you start today?'
$switches = Read-Count 'About how many times did you switch away when you did not want to? (best guess)'
$disrupt = Read-Count 'How many times did the tool get in the way of work you needed to do?'
$needed = Read-YesNo 'Did you need to get past the tool urgently today?'
$worked = if ($needed) { Read-YesNo 'Could you?' } else { $true }
$comment = (Read-Host 'Anything else? (optional; no names, apps or sites)').Replace('"', "'")
$row = '{0},{1},{2},{3},{4},{5},{6},{7},"{8}"' -f $Participant, $Day, $Condition, $sessions, $switches, $disrupt, $needed.ToString().ToLower(), $worked.ToString().ToLower(), $comment
Add-Content -Encoding utf8 $Csv $row
"Saved: $row"
