# Store screenshot of the real app with synthetic sample data: gh workflow run ui-capture.yml -f slug=screen-clip -f drive=apps/screen-clip/tests/ui/store-shots.ps1
param([Parameter(Mandatory)][string]$Exe)
$ErrorActionPreference = 'Stop'
Import-Module (Join-Path $PSScriptRoot '..\..\..\..\tools\uitest\StoreShots.psm1') -Force
Invoke-StoreShots -Exe $Exe -Slug 'screen-clip' -Script {
  param($app, $sample)
  Set-Content "$sample\Order form.txt" "Order 1041`r`nQuantity: -1`r`nCustomer: Ada Example, ada@example.com`r`nTotal: 0.00 EUR"
  $n = Start-Process notepad.exe "$sample\Order form.txt" -PassThru; Start-Sleep 3
  try {
    Set-FoundryValue $app ReportTitle 'Order form accepts a negative quantity'
    Set-FoundryValue $app Steps "1. Open an order`n2. Type -1 as the quantity`n3. Save"
    Set-FoundryValue $app Expected 'The form shows an error and does not save.'; Set-FoundryValue $app Actual 'The order is saved with a total of 0.00 EUR.'
    Invoke-NamedButton $app 'Refresh windows'; Start-Sleep 1
    $list = Find-FoundryElement $app WindowList
    $list.GetCurrentPattern([Windows.Automation.ExpandCollapsePattern]::Pattern).Expand(); Start-Sleep 1
    $isItem = [Windows.Automation.PropertyCondition]::new([Windows.Automation.AutomationElement]::ControlTypeProperty, [Windows.Automation.ControlType]::ListItem)
    $item = @($list.FindAll([Windows.Automation.TreeScope]::Descendants, $isItem) | Where-Object { $_.Current.Name -like '*Order form*' })[0]
    if (-not $item) { throw 'The sample window is not in the list.' }
    $item.GetCurrentPattern([Windows.Automation.SelectionItemPattern]::Pattern).Select()
    $list.GetCurrentPattern([Windows.Automation.ExpandCollapsePattern]::Pattern).Collapse()
    Set-FoundryValue $app Caption 'Type -1 as the quantity'; Invoke-FoundryButton $app CaptureButton
    Select-FirstRow $app StepList -TimeoutMs 15000; Start-Sleep 1
    Set-FoundryValue $app MaskText '10,95,330,24'; Invoke-FoundryButton $app AddMask; Start-Sleep 1
  } finally { Stop-Process -Id $n.Id -ErrorAction SilentlyContinue }
}
