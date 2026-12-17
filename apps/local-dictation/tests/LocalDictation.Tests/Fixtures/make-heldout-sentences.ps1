# Writes heldout-sentences.tsv: new sentences (templates, control sentences and seed not used in asr-corpus.tsv) for the
# same 25 glossary terms, for each TTS voice. Written 2026-12-17 after the asr-corpus sentences had been scored; used only
# as held-out data. Columns match asr-corpus.tsv (recognized left empty). Then run make-whisper-corpus.ps1 -Sentences.
param([string]$Out)
$ErrorActionPreference = 'Stop'
$here = Split-Path -Parent $MyInvocation.MyCommand.Path
if (-not $Out) { $Out = Join-Path $here 'heldout-sentences.tsv' }
$names = @('kubectl','PostgreSQL','Grafana','Terraform','Redis','nginx','OAuth','JSON','GraphQL','pytest','Kafka','Kubernetes',
  'DynamoDB','Jira','Sentry','Nguyễn Văn An','Trần Thị Mai','Vercel','Supabase','Elasticsearch','Prometheus','gRPC','TypeScript',
  'Dockerfile','Phạm Quốc Bảo')
$templates = @(
  'Yesterday {0} stopped responding for ten minutes.', 'Who owns the {0} migration this sprint?', 'I added a note about {0} to the runbook.',
  'Our team still needs access to {0} in staging.', 'Before you merge, run {0} once more.', 'The demo uses {0} and {1} together.',
  'Please ask {0} to review the pull request.', 'We could replace {0} with something simpler.', 'The new hire asked how {0} works.',
  'Most of the errors this week came from {0}.'
)
$controls = @(
  'The jury asked to see the evidence again.', 'Please put the graph in the appendix.', 'The sentry walked along the wall at night.',
  'Her hair looked reddish in the evening light.', 'We drove past a large terra cotta pot.', 'The engine made a strange noise this morning.',
  'Jason will bring the snacks on Friday.', 'The pie tasted better than last time.', 'Send the report to the regional office.',
  'Our cat sleeps on the base of the stairs.'
)
$random = New-Object Random 2027
$lines = New-Object System.Collections.Generic.List[string]
$id = 0
foreach ($round in 1..3) {
  foreach ($term in ($names | Sort-Object { $random.Next() })) {
    $template = $templates[$random.Next($templates.Count)]
    $other = $names[$random.Next($names.Count)]; if ($other -eq $term) { $other = $names[($names.IndexOf($term) + 1) % $names.Count] }
    $used = if ($template.Contains('{1}')) { @($term, $other) } else { @($term) }
    $lines.Add("h$('{0:000}' -f ++$id)`t$([string]::Format($template, $used))`t$($used -join '|')")
  }
}
foreach ($c in $controls) { $lines.Add("k$('{0:000}' -f ++$id)`t$c`t") }
$output = New-Object System.Collections.Generic.List[string]
$output.Add("# voice`tid`treference`tterms`trecognized")
foreach ($voice in 'Zira', 'David') { foreach ($l in $lines) { $p = $l -split "`t"; $output.Add("$voice`t$($p[0])`t$($p[1])`t$($p[2])`t") } }
[IO.File]::WriteAllLines($Out, $output, (New-Object System.Text.UTF8Encoding $false))
"wrote $($output.Count - 1) sentences to $Out"
