param([int]$Seed = 1)
# Synthetic fixture: a window titled "WF Secret Fixture <seed>" with pure-red "secret" blocks (one holds fake
# credential text) and one pure-green block that must stay visible. Block screen rectangles are written to
# %TEMP%\wf-secret-<seed>.tsv so the drive script knows where they are.
Add-Type -AssemblyName System.Windows.Forms, System.Drawing
Add-Type -Namespace W -Name Dpi -MemberDefinition '[DllImport("user32.dll")] public static extern bool SetProcessDPIAware();'
[W.Dpi]::SetProcessDPIAware() | Out-Null
# The process may start hidden; Windows applies that to the first ShowWindow, so spend it on a throwaway form.
$spent = [Windows.Forms.Form]::new(); $spent.Show(); $spent.Close(); $spent.Dispose()
$rng = [Random]::new($Seed)
$form = [Windows.Forms.Form]::new(); $form.Text = "WF Secret Fixture $Seed"; $form.Width = 900; $form.Height = 620; $form.StartPosition = 'Manual'; $form.Left = 120; $form.Top = 120; $form.BackColor = [Drawing.Color]::White
$blocks = @()
for ($i = 0; $i -lt 4; $i++) {
  $p = [Windows.Forms.Label]::new(); $p.BackColor = [Drawing.Color]::FromArgb(255, 0, 0); $p.ForeColor = [Drawing.Color]::FromArgb(255, 0, 0)
  $p.Left = 30 + $i * 200 + $rng.Next(0, 40); $p.Top = 40 + $rng.Next(0, 300); $p.Width = 120 + $rng.Next(0, 40); $p.Height = 40 + $rng.Next(0, 60)
  if ($i -eq 0) { $p.ForeColor = [Drawing.Color]::FromArgb(255, 0, 0); $p.Text = 'password: hunter2-FAKE' }
  $form.Controls.Add($p); $blocks += $p
}
$keep = [Windows.Forms.Label]::new(); $keep.BackColor = [Drawing.Color]::FromArgb(0, 255, 0); $keep.Left = 400; $keep.Top = 470; $keep.Width = 200; $keep.Height = 60; $form.Controls.Add($keep)
$form.Add_Shown({
  $rows = foreach ($b in $blocks) { $r = $b.RectangleToScreen($b.ClientRectangle); "secret`t$($r.X)`t$($r.Y)`t$($r.Width)`t$($r.Height)" }
  $k = $keep.RectangleToScreen($keep.ClientRectangle); $rows += "keep`t$($k.X)`t$($k.Y)`t$($k.Width)`t$($k.Height)"
  $rows | Set-Content -Encoding utf8 (Join-Path $env:TEMP "wf-secret-$Seed.tsv")
})
[Windows.Forms.Application]::Run($form)
