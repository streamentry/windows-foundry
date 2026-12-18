# Regenerates whisper-corpus.tsv: the same 240 sentences as asr-corpus.tsv (Windows desktop TTS voices Zira and David),
# rendered as 16 kHz mono WAV and transcribed by whisper.cpp's whisper-cli with exactly the arguments the app uses
# (Transcription.Arguments): once with no vocabulary prompt, once with the glossary prompt hint (Glossary.PromptHint).
# The audio is synthetic and English-only. Nothing is downloaded; you supply a verified whisper-cli.exe and model.
# Run in Windows PowerShell 5.1:
#   powershell -NoProfile -File make-whisper-corpus.ps1 -Cli <whisper-cli.exe> -Model <ggml-small.bin>
param([Parameter(Mandatory)][string]$Cli, [Parameter(Mandatory)][string]$Model, [string]$Out, [int]$Limit = 0, [string]$Sentences = 'asr-corpus.tsv')
$ErrorActionPreference = 'Stop'
$here = Split-Path -Parent $MyInvocation.MyCommand.Path
if (-not $Out) { $Out = Join-Path $here 'whisper-corpus.tsv' }
Add-Type -AssemblyName System.Speech

# Same glossary as GlossaryBenchmarkTests.GlossaryText: term as written = how it is said.
$terms = [ordered]@{
  'kubectl' = 'cube control'; 'PostgreSQL' = 'Postgres Q L'; 'Grafana' = 'Grafana'; 'Terraform' = 'Terraform'; 'Redis' = 'Redis'
  'nginx' = 'engine X'; 'OAuth' = 'O auth'; 'JSON' = 'Jason'; 'GraphQL' = 'graph Q L'; 'pytest' = 'pie test'
  'Kafka' = 'Kafka'; 'Kubernetes' = 'Kubernetes'; 'DynamoDB' = 'Dynamo D B'; 'Jira' = 'Jira'; 'Sentry' = 'Sentry'
  'Nguyễn Văn An' = 'Nguyen Van An'; 'Trần Thị Mai' = 'Tran Thi Mai'; 'Vercel' = 'Vercel'; 'Supabase' = 'Supa base'
  'Elasticsearch' = 'Elastic search'; 'Prometheus' = 'Prometheus'; 'gRPC' = 'G R P C'; 'TypeScript' = 'TypeScript'
  'Dockerfile' = 'Docker file'; 'Phạm Quốc Bảo' = 'Pham Quoc Bao'
}
# Glossary.PromptHint (terms in glossary order, ", " separated), then Transcription.AsciiPrompt: whisper-cli reads its
# arguments in the ANSI code page, so diacritics are removed before the prompt is passed.
$hint = (($terms.Keys -join ', ').Normalize([Text.NormalizationForm]::FormD).ToCharArray() |
  Where-Object { [Globalization.CharUnicodeInfo]::GetUnicodeCategory($_) -ne 'NonSpacingMark' } |
  ForEach-Object { if ($_ -eq [char]0x111) { 'd' } elseif ($_ -eq [char]0x110) { 'D' } elseif ([int]$_ -lt 128) { $_ } }) -join ''

$rows = @(Get-Content -Encoding UTF8 (Join-Path $here $Sentences) | Where-Object { $_ -and -not $_.StartsWith('#') })
if ($Limit -gt 0) { $rows = $rows[0..($Limit - 1)] }
$work = Join-Path ([IO.Path]::GetTempPath()) ('wh-' + [Guid]::NewGuid().ToString('N'))
New-Item -ItemType Directory $work | Out-Null
$format = New-Object System.Speech.AudioFormat.SpeechAudioFormatInfo 16000, ([System.Speech.AudioFormat.AudioBitsPerSample]::Sixteen), ([System.Speech.AudioFormat.AudioChannel]::Mono)

function Invoke-Whisper([string]$wav, [string]$prompt) {
  $base = Join-Path $work 'out'
  $a = @('-m', $Model, '-f', $wav, '-l', 'en', '-nt', '-otxt', '-of', $base)
  if ($prompt) { $a += @('--prompt', $prompt) }
  $ErrorActionPreference = 'Continue'
  & $Cli @a 2>$null | Out-Null
  if ($LASTEXITCODE -ne 0) { throw "whisper-cli exit $LASTEXITCODE" }
  $text = (Get-Content -Encoding UTF8 "$base.txt") -join ' '
  Remove-Item "$base.txt"
  ($text -replace '\s+', ' ').Trim()
}

$output = New-Object System.Collections.Generic.List[string]
$output.Add("# voice`tid`treference`tterms`twhisper (no prompt)`twhisper (glossary prompt)")
$wav = Join-Path $work 'u.wav'
$timer = [Diagnostics.Stopwatch]::StartNew(); $n = 0
foreach ($row in $rows) {
  $p = $row -split "`t"
  $voice = $p[0]; $reference = $p[2]; $used = if ($p[3]) { $p[3] -split '\|' } else { @() }
  $spoken = $reference
  foreach ($t in $used) { $spoken = $spoken.Replace($t, $terms[$t]) }
  $tts = New-Object System.Speech.Synthesis.SpeechSynthesizer
  $tts.SelectVoice("Microsoft $voice Desktop"); $tts.SetOutputToWaveFile($wav, $format); $tts.Speak($spoken); $tts.Dispose()
  $plain = Invoke-Whisper $wav ''
  $hinted = Invoke-Whisper $wav $hint
  $output.Add("$voice`t$($p[1])`t$reference`t$($p[3])`t$plain`t$hinted")
  if ((++$n % 20) -eq 0) { "$n/$($rows.Count) in $([int]$timer.Elapsed.TotalSeconds) s" }
}
Remove-Item -Recurse $work -ErrorAction SilentlyContinue
[IO.File]::WriteAllLines($Out, $output, (New-Object System.Text.UTF8Encoding $false))
"wrote $($output.Count - 1) utterances to $Out in $([int]$timer.Elapsed.TotalSeconds) s"
