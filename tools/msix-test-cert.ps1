<#
.SYNOPSIS
  Local-only MSIX test certificate for Windows Foundry test-flavor packages.
.DESCRIPTION
  Create: non-exportable self-signed code-signing certificate in CurrentUser\My (6-month lifetime) and a public .cer.
  Trust:  imports the public .cer into LocalMachine\TrustedPeople (one UAC prompt) so signed test packages install.
  Sign:   signs a test-flavor .msix with SHA-256 and verifies the signature.
  Remove: deletes the certificate from both stores and the exported .cer (one UAC prompt).
  Never use this certificate for distribution; Store packages are signed by Microsoft after certification.
#>
param(
  [Parameter(Mandatory)][ValidateSet('Create', 'Trust', 'Sign', 'Remove')][string]$Action,
  [string]$Package
)
$ErrorActionPreference = 'Stop'
$Subject = 'CN=Windows Foundry Local Test'
$Cer = Join-Path $env:USERPROFILE 'WindowsFoundryLocalTest.cer'

function Get-TestCert {
  Get-ChildItem Cert:\CurrentUser\My | Where-Object { $_.Subject -eq $Subject -and $_.HasPrivateKey -and $_.NotAfter -gt (Get-Date) } |
    Sort-Object NotAfter -Descending | Select-Object -First 1
}

function Find-SignTool {
  $root = Join-Path $env:USERPROFILE '.nuget\packages\microsoft.windows.sdk.buildtools'
  $tool = Get-ChildItem $root -Recurse -Filter signtool.exe -ErrorAction SilentlyContinue |
    Where-Object { $_.Directory.Name -eq 'x64' } | Sort-Object FullName -Descending | Select-Object -First 1
  if (-not $tool) { throw 'signtool.exe not found; restore a WinUI project first.' }
  $tool.FullName
}

switch ($Action) {
  'Create' {
    $cert = Get-TestCert
    if (-not $cert) {
      $cert = New-SelfSignedCertificate -Type Custom -Subject $Subject -KeyUsage DigitalSignature `
        -FriendlyName 'Windows Foundry local MSIX test (not for distribution)' -CertStoreLocation Cert:\CurrentUser\My `
        -TextExtension @('2.5.29.37={text}1.3.6.1.5.5.7.3.3', '2.5.29.19={text}') -KeyExportPolicy NonExportable `
        -NotAfter (Get-Date).AddMonths(6)
    }
    Export-Certificate -Cert $cert -FilePath $Cer | Out-Null
    "Certificate $($cert.Thumbprint) expires $($cert.NotAfter.ToString('yyyy-MM-dd')); public cert: $Cer"
  }
  'Trust' {
    if (-not (Test-Path $Cer)) { throw "Run -Action Create first ($Cer missing)." }
    $cmd = "Import-Certificate -FilePath '$Cer' -CertStoreLocation Cert:\LocalMachine\TrustedPeople | Out-Null"
    Start-Process powershell -Verb RunAs -Wait -ArgumentList '-NoProfile', '-Command', $cmd
    $thumb = (New-Object System.Security.Cryptography.X509Certificates.X509Certificate2 $Cer).Thumbprint
    if (Test-Path "Cert:\LocalMachine\TrustedPeople\$thumb") { "Trusted $thumb in LocalMachine\TrustedPeople" }
    else { throw 'Certificate was not added to LocalMachine\TrustedPeople (UAC declined?).' }
  }
  'Sign' {
    if (-not $Package -or -not (Test-Path $Package)) { throw 'Pass -Package <path to .msix>.' }
    $cert = Get-TestCert
    if (-not $cert) { throw 'Run -Action Create first.' }
    & (Find-SignTool) sign /q /fd SHA256 /sha1 $cert.Thumbprint /s My $Package
    if ($LASTEXITCODE -ne 0) { throw "signtool failed ($LASTEXITCODE)" }
    $sig = Get-AuthenticodeSignature $Package
    "$($sig.Status) $($sig.SignerCertificate.Subject) $Package"
    if ($sig.Status -ne 'Valid') { throw 'Signature is not valid on this machine.' }
  }
  'Remove' {
    $thumbs = @(Get-ChildItem Cert:\CurrentUser\My | Where-Object Subject -eq $Subject | ForEach-Object Thumbprint)
    foreach ($t in $thumbs) { Remove-Item "Cert:\CurrentUser\My\$t" }
    $cmd = "Get-ChildItem Cert:\LocalMachine\TrustedPeople | Where-Object Subject -eq '$Subject' | Remove-Item"
    Start-Process powershell -Verb RunAs -Wait -ArgumentList '-NoProfile', '-Command', $cmd
    Remove-Item $Cer -ErrorAction SilentlyContinue
    "Removed $($thumbs.Count) user certificate(s) and the machine trust entry."
  }
}
