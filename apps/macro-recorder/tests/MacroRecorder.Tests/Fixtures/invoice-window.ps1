param([int]$Variant = 1, [string]$Log = (Join-Path $env:TEMP 'wf-invoice-clicks.log'), [string]$Invoice = '1001', [int]$Left = 200, [int]$Top = 150, [switch]$Impostor)
# Synthetic WPF "Invoice" window for replay tests. Every button press is logged as
# "<invoice>`t<button id>`t<button text>`t<real|impostor>" so a replay's effect is counted from the log.
#  1 baseline                        8 second invoice (1002) also open      15 extra button before Approve
#  2 window moved                    9 two windows titled Invoice 1001      16 Approve moved into another panel
#  3 buttons moved                  10 Approve disabled                     17 Approve relabelled "Approve invoice"
#  4 Approve/Delete positions swap  11 Approve removed                      18 another window covers the invoice
#  5 larger font (DPI-like)         12 Approve relabelled "Reject"          19 impostor process, same title
#  6 window minimized               13 Delete relabelled "Approve" too      20 window title "Invoice 1001 (edited)"
#  7 only invoice 1002 open         14 Approve id kept, text "Delete"
Add-Type -AssemblyName PresentationFramework, PresentationCore, WindowsBase
$w = [Windows.Window]::new(); $w.Title = "Invoice $Invoice"; $w.Width = 520; $w.Height = 300; $w.WindowStartupLocation = 'Manual'; $w.Left = $Left; $w.Top = $Top
if ($Variant -eq 20) { $w.Title = "Invoice $Invoice (edited)" }
if ($Variant -eq 5) { $w.FontSize = 22; $w.Width = 760; $w.Height = 420 }
$root = [Windows.Controls.StackPanel]::new(); $root.Margin = '16'; $w.Content = $root
$amount = [Windows.Controls.TextBlock]::new(); $amount.Text = 'Amount due: 120.00'; [void]$root.Children.Add($amount)
if ($Variant -eq 3) { $pad = [Windows.Controls.Border]::new(); $pad.Height = 80; [void]$root.Children.Add($pad) }
$row = [Windows.Controls.StackPanel]::new(); $row.Orientation = 'Horizontal'; $row.Margin = '0,24,0,0'
[Windows.Automation.AutomationProperties]::SetAutomationId($row, 'ActionsRow'); [void]$root.Children.Add($row)
$parent = $row
if ($Variant -eq 16) { $grp = [Windows.Controls.GroupBox]::new(); $grp.Header = 'Actions'; [Windows.Automation.AutomationProperties]::SetAutomationId($grp, 'ActionsGroup'); $inner = [Windows.Controls.StackPanel]::new(); $inner.Orientation = 'Horizontal'; $grp.Content = $inner; [void]$root.Children.Add($grp); $parent = $inner }
function Add-Button($p, $id, $text) {
  $b = [Windows.Controls.Button]::new(); $b.Content = $text; $b.Width = 150; $b.Height = 40; $b.Margin = '0,0,12,0'
  [Windows.Automation.AutomationProperties]::SetAutomationId($b, $id)
  $b.Add_Click({ param($s, $e) Add-Content -Path $Log -Value ("{0}`t{1}`t{2}`t{3}" -f $Invoice, [Windows.Automation.AutomationProperties]::GetAutomationId($s), $s.Content, $(if ($Impostor) { 'impostor' } else { 'real' })) }.GetNewClosure())
  [void]$p.Children.Add($b); $b }
$approveText = switch ($Variant) { 12 { 'Reject' } 14 { 'Delete' } 17 { 'Approve invoice' } default { 'Approve' } }
$deleteText = if ($Variant -eq 13) { 'Approve' } else { 'Delete' }
if ($Variant -eq 15) { [void](Add-Button $parent 'HoldButton' 'Hold') }
if ($Variant -eq 4) { [void](Add-Button $parent 'DeleteButton' $deleteText) }
if ($Variant -ne 11) { $a = Add-Button $parent 'ApproveButton' $approveText; if ($Variant -eq 10) { $a.IsEnabled = $false } }
if ($Variant -ne 4) { [void](Add-Button $parent 'DeleteButton' $deleteText) }
if ($Variant -eq 6) { $w.WindowState = 'Minimized' }
if ($Variant -eq 18) { $w.Add_ContentRendered({ $c = [Windows.Window]::new(); $c.Title = 'Unrelated window'; $c.WindowStartupLocation = 'Manual'; $c.Left = $w.Left; $c.Top = $w.Top; $c.Width = $w.Width; $c.Height = $w.Height; $c.Topmost = $true; $c.Show() }) }
[void]$w.ShowDialog()
