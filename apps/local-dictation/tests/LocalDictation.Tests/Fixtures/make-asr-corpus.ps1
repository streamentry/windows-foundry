# Regenerates asr-corpus.tsv: synthetic speech (Windows desktop TTS voices) recognised by the offline Windows desktop
# dictation recognizer (SAPI, en-US). The recognizer output is real ASR output with real terminology errors; the audio
# is synthetic and English-only. Run in Windows PowerShell 5.1:  powershell -NoProfile -File make-asr-corpus.ps1
param([string]$Out = (Join-Path $PSScriptRoot 'asr-corpus.tsv'))
$ErrorActionPreference = 'Stop'
Add-Type -AssemblyName System.Speech

# Glossary terms as written, and how a speaker says them (what the TTS voice is given).
$terms = [ordered]@{
  'kubectl' = 'cube control'; 'PostgreSQL' = 'Postgres Q L'; 'Grafana' = 'Grafana'; 'Terraform' = 'Terraform'; 'Redis' = 'Redis'
  'nginx' = 'engine X'; 'OAuth' = 'O auth'; 'JSON' = 'Jason'; 'GraphQL' = 'graph Q L'; 'pytest' = 'pie test'
  'Kafka' = 'Kafka'; 'Kubernetes' = 'Kubernetes'; 'DynamoDB' = 'Dynamo D B'; 'Jira' = 'Jira'; 'Sentry' = 'Sentry'
  'Nguyễn Văn An' = 'Nguyen Van An'; 'Trần Thị Mai' = 'Tran Thi Mai'; 'Vercel' = 'Vercel'; 'Supabase' = 'Supa base'
  'Elasticsearch' = 'Elastic search'; 'Prometheus' = 'Prometheus'; 'gRPC' = 'G R P C'; 'TypeScript' = 'TypeScript'
  'Dockerfile' = 'Docker file'; 'Phạm Quốc Bảo' = 'Pham Quoc Bao'
}
$templates = @(
  'Please check {0} before the release on Friday.', 'The {0} change broke the nightly build.', 'Can you ask {0} about the deployment window?',
  'We moved the billing service to {0} last month.', 'I think {0} is the reason the tests are slow.', 'Let us review the {0} settings tomorrow morning.',
  'The alert came from {0} at three in the morning.', 'Write a short note about {0} for the new engineers.', 'After the upgrade, {0} works with the {1} module.',
  'Send the {0} report to the team and copy {1}.'
)
$controls = @(
  'Please send the meeting notes to the whole team.', 'The quarterly report is due next Thursday.', 'I will call the customer after lunch.',
  'Let us move the review to the afternoon.', 'The printer on the second floor is broken again.', 'Thanks for fixing the login page so quickly.',
  'We should hire two more people for support.', 'The build passed after the second attempt.', 'Remember to update the holiday calendar.',
  'Our office will be closed on Monday.', 'The graph in the report looks much better now.', 'Can you share the slides before the call?',
  'The engine of the delivery van needs service.', 'She wrote a long post about the base camp trip.', 'The sentry at the gate checked our badges.',
  'He gave a short talk about type safety.', 'The doctor asked me to rest for a week.', 'We need a better file naming scheme.',
  'The jury reached a decision this morning.', 'Please do not park in front of the main door.'
)
$random = New-Object Random 1010
$names = @($terms.Keys)
$lines = New-Object System.Collections.Generic.List[string]
$id = 0
foreach ($round in 1..4) {
  foreach ($term in ($names | Sort-Object { $random.Next() })) {
    $template = $templates[$random.Next($templates.Count)]
    $other = $names[$random.Next($names.Count)]; if ($other -eq $term) { $other = $names[($names.IndexOf($term) + 1) % $names.Count] }
    $used = if ($template.Contains('{1}')) { @($term, $other) } else { @($term) }
    $written = [string]::Format($template, $used)
    $spoken = [string]::Format($template, @($used | % { $terms[$_] }))
    $lines.Add("u$('{0:000}' -f ++$id)`t$written`t$spoken`t$($used -join '|')")
  }
}
foreach ($c in $controls) { $lines.Add("c$('{0:000}' -f ++$id)`t$c`t$c`t") }

$wav = Join-Path ([IO.Path]::GetTempPath()) ("asr-" + [Guid]::NewGuid().ToString('N') + '.wav')
$output = New-Object System.Collections.Generic.List[string]
$output.Add("# voice`tid`treference`tterms`trecognized")
foreach ($voice in 'Microsoft Zira Desktop', 'Microsoft David Desktop') {
  foreach ($line in $lines) {
    $p = $line -split "`t"
    $tts = New-Object System.Speech.Synthesis.SpeechSynthesizer
    $tts.SelectVoice($voice); $tts.SetOutputToWaveFile($wav); $tts.Speak($p[2]); $tts.Dispose()
    $sr = New-Object System.Speech.Recognition.SpeechRecognitionEngine ([Globalization.CultureInfo]'en-US')
    $sr.LoadGrammar((New-Object System.Speech.Recognition.DictationGrammar)); $sr.SetInputToWaveFile($wav)
    $heard = New-Object System.Collections.Generic.List[string]
    for ($i = 0; $i -lt 20; $i++) {
      $result = $null
      try { $result = $sr.Recognize() } catch [InvalidOperationException] { break }
      if ($null -eq $result) { break }
      $heard.Add($result.Text)
    }
    $sr.Dispose()
    $output.Add("$($voice.Split(' ')[1])`t$($p[0])`t$($p[1])`t$($p[3])`t$($heard -join ' ')")
  }
}
Remove-Item $wav -ErrorAction SilentlyContinue
[IO.File]::WriteAllLines($Out, $output, (New-Object System.Text.UTF8Encoding $false))
"wrote $($output.Count - 1) utterances to $Out"
