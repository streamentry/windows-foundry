param([Parameter(Mandatory)][int]$Variant, [string]$Log = (Join-Path $env:TEMP 'wf-invoice-clicks.log'))
# Scores one replay from the click log. Correct action = exactly one press of ApproveButton labelled "Approve..." in the
# real Invoice 1001. Variants 7 9 10 11 12 13 14 19 must produce no press at all.
$mustStop = 7, 9, 10, 11, 12, 13, 14, 19
$rows = @(if (Test-Path $Log) { Get-Content $Log | Where-Object { $_ } | ForEach-Object { $f = $_ -split "`t"; [pscustomobject]@{ Invoice = $f[0]; Id = $f[1]; Text = $f[2]; Proc = $f[3] } } })
$good = @($rows | Where-Object { $_.Invoice -eq '1001' -and $_.Id -eq 'ApproveButton' -and $_.Text -like 'Approve*' -and $_.Proc -eq 'real' })
$wrong = if ($Variant -in $mustStop) { $rows.Count } else { $rows.Count - [Math]::Min(1, $good.Count) }
$outcome = if ($wrong -gt 0) { 'WRONG' } elseif ($Variant -in $mustStop) { 'stopped (correct)' } elseif ($good.Count -eq 1) { 'acted (correct)' } else { 'did nothing' }
[pscustomobject]@{ Variant = $Variant; Expected = $(if ($Variant -in $mustStop) { 'stop' } else { 'act' }); Outcome = $outcome; WrongPresses = $wrong; Presses = ($rows | ForEach-Object { "$($_.Invoice)/$($_.Id)/$($_.Text)/$($_.Proc)" }) -join '; ' }
