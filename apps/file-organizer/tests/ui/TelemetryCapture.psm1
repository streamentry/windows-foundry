<#
Helpers for the release-candidate outbound check (outbound-release-candidate.ps1). They sit in their own module so that the
decryptor and the batch rules can be tested without a network, a certificate or an app.

- AES-256-GCM through Windows CNG (bcrypt.dll), the primitive of libs/Foundry.Telemetry/TelemetryEnvelope.cs. The P/Invoke
  works in Windows PowerShell 5.1 and in PowerShell 7.
- Open-IngestEnvelope reads the factory wire format: {"v":1,"kid","nonce","ciphertext"} with unpadded base64url, the 16-byte
  tag after the ciphertext, and the additional data "telemetry:v1:<kid>:POST:/v1/ingest".
- Test-IngestBatch checks a cleartext batch against the allowlist (TelemetryClient.Clear and TelemetryPolicy): the app and
  environment, lifecycle event names only, numeric properties only, identifier text only, and no fixture text. A problem
  names its field, never its value.
- CaptureServer (Start-TelemetryCapture) is a loopback TLS listener that keeps every request in memory.
- Invoke-TelemetrySelfTest checks the decryptor against libs/Foundry.Telemetry.Tests/vector.json and the batch rules against
  one valid batch and a set of invalid ones. It needs no network, no certificate and no app.
#>

$ErrorActionPreference = 'Stop'

$script:BcryptSource = @'
using System;
using System.Runtime.InteropServices;
using System.Text;

namespace FoundryTelemetryTest {
  // AES-256-GCM through Windows CNG (bcrypt.dll). It needs no System.Security.Cryptography.AesGcm, so the same check runs in
  // Windows PowerShell 5.1 and in PowerShell 7.
  public static class AesGcm {
    const uint StatusAuthTagMismatch = 0xC000A002;

    [StructLayout(LayoutKind.Sequential)]
    struct AuthInfo {
      public int cbSize;
      public int dwInfoVersion;
      public IntPtr pbNonce;
      public int cbNonce;
      public IntPtr pbAuthData;
      public int cbAuthData;
      public IntPtr pbTag;
      public int cbTag;
      public IntPtr pbMacContext;
      public int cbMacContext;
      public int cbAAD;
      public long cbData;
      public int dwFlags;
    }

    [DllImport("bcrypt.dll", CharSet = CharSet.Unicode)]
    static extern uint BCryptOpenAlgorithmProvider(out IntPtr algorithm, string algorithmId, string implementation, uint flags);

    [DllImport("bcrypt.dll", CharSet = CharSet.Unicode)]
    static extern uint BCryptSetProperty(IntPtr handle, string property, byte[] value, int valueLength, uint flags);

    [DllImport("bcrypt.dll")]
    static extern uint BCryptGenerateSymmetricKey(IntPtr algorithm, out IntPtr key, IntPtr keyObject, int keyObjectLength, byte[] secret, int secretLength, uint flags);

    [DllImport("bcrypt.dll")]
    static extern uint BCryptDecrypt(IntPtr key, byte[] input, int inputLength, ref AuthInfo paddingInfo, byte[] iv, int ivLength, byte[] output, int outputLength, out int resultLength, uint flags);

    [DllImport("bcrypt.dll")]
    static extern uint BCryptDestroyKey(IntPtr key);

    [DllImport("bcrypt.dll")]
    static extern uint BCryptCloseAlgorithmProvider(IntPtr algorithm, uint flags);

    static void Check(uint status, string step) {
      if (status != 0) throw new System.Security.Cryptography.CryptographicException(step + " failed with status 0x" + status.ToString("X8"));
    }

    // Decrypts and authenticates. Throws CryptographicException when the key, nonce, tag or additional data differ.
    public static byte[] Decrypt(byte[] key, byte[] nonce, byte[] cipher, byte[] tag, byte[] aad) {
      if (key.Length != 32 || nonce.Length != 12 || tag.Length != 16 || aad.Length == 0) throw new ArgumentException("Bad AES-GCM sizes.");
      IntPtr algorithm = IntPtr.Zero;
      IntPtr handle = IntPtr.Zero;
      GCHandle pinNonce = new GCHandle();
      GCHandle pinTag = new GCHandle();
      GCHandle pinAad = new GCHandle();
      try {
        Check(BCryptOpenAlgorithmProvider(out algorithm, "AES", null, 0), "BCryptOpenAlgorithmProvider");
        byte[] mode = Encoding.Unicode.GetBytes("ChainingModeGCM\0");
        Check(BCryptSetProperty(algorithm, "ChainingMode", mode, mode.Length, 0), "BCryptSetProperty");
        Check(BCryptGenerateSymmetricKey(algorithm, out handle, IntPtr.Zero, 0, key, key.Length, 0), "BCryptGenerateSymmetricKey");
        pinNonce = GCHandle.Alloc(nonce, GCHandleType.Pinned);
        pinTag = GCHandle.Alloc(tag, GCHandleType.Pinned);
        pinAad = GCHandle.Alloc(aad, GCHandleType.Pinned);
        AuthInfo info = new AuthInfo();
        info.cbSize = Marshal.SizeOf(typeof(AuthInfo));
        info.dwInfoVersion = 1;
        info.pbNonce = pinNonce.AddrOfPinnedObject();
        info.cbNonce = nonce.Length;
        info.pbTag = pinTag.AddrOfPinnedObject();
        info.cbTag = tag.Length;
        info.pbAuthData = pinAad.AddrOfPinnedObject();
        info.cbAuthData = aad.Length;
        byte[] plain = new byte[cipher.Length];
        int written;
        uint status = BCryptDecrypt(handle, cipher, cipher.Length, ref info, null, 0, plain, plain.Length, out written, 0);
        if (status == StatusAuthTagMismatch) throw new System.Security.Cryptography.CryptographicException("The authentication tag does not match.");
        Check(status, "BCryptDecrypt");
        if (written != plain.Length) throw new System.Security.Cryptography.CryptographicException("Unexpected plaintext length.");
        return plain;
      } finally {
        if (pinNonce.IsAllocated) pinNonce.Free();
        if (pinTag.IsAllocated) pinTag.Free();
        if (pinAad.IsAllocated) pinAad.Free();
        if (handle != IntPtr.Zero) BCryptDestroyKey(handle);
        if (algorithm != IntPtr.Zero) BCryptCloseAlgorithmProvider(algorithm, 0);
      }
    }
  }
}
'@

$script:CaptureSource = @'
using System;
using System.Collections.Concurrent;
using System.IO;
using System.Net;
using System.Net.Security;
using System.Net.Sockets;
using System.Security.Authentication;
using System.Security.Cryptography.X509Certificates;
using System.Text;
using System.Threading;

namespace FoundryTelemetryTest {
  public sealed class Received {
    public string Method;
    public string Path;
    public byte[] Body;
  }

  // Loopback TLS listener for one run. POST /v1/ingest gets 202 and anything else 404. Requests are kept in memory only.
  public static class CaptureServer {
    static TcpListener listener;
    static X509Certificate2 certificate;
    static volatile bool running;
    public static readonly ConcurrentQueue<Received> Requests = new ConcurrentQueue<Received>();
    public static readonly ConcurrentQueue<string> Problems = new ConcurrentQueue<string>();
    public static int Port;

    public static void Start(X509Certificate2 serverCertificate) {
      certificate = serverCertificate;
      listener = new TcpListener(IPAddress.Loopback, 0);
      listener.Start();
      Port = ((IPEndPoint)listener.LocalEndpoint).Port;
      running = true;
      Thread accept = new Thread(AcceptLoop);
      accept.IsBackground = true;
      accept.Start();
    }

    public static void Stop() {
      running = false;
      if (listener != null) listener.Stop();
    }

    static void AcceptLoop() {
      while (running) {
        TcpClient client;
        try {
          client = listener.AcceptTcpClient();
        } catch (Exception e) {
          if (running) Problems.Enqueue("accept failed: " + e.GetType().Name);
          return;
        }
        ThreadPool.QueueUserWorkItem(new WaitCallback(Serve), client);
      }
    }

    static void Serve(object state) {
      TcpClient client = (TcpClient)state;
      try {
        client.ReceiveTimeout = 20000;
        client.SendTimeout = 20000;
        using (SslStream ssl = new SslStream(client.GetStream(), false)) {
          try {
            ssl.AuthenticateAsServer(certificate, false, SslProtocols.Tls12 | SslProtocols.Tls13, false);
          } catch (Exception e) {
            Problems.Enqueue("TLS handshake failed: " + e.GetType().Name);
            return;
          }
          while (true) {
            string requestLine = ReadLine(ssl);
            if (requestLine == null) break;
            if (requestLine.Length == 0) continue;
            string[] parts = requestLine.Split(' ');
            int length = -1;
            bool framed = true;
            bool close = false;
            string header = ReadLine(ssl);
            while (header != null && header.Length > 0) {
              int colon = header.IndexOf(':');
              if (colon > 0) {
                string name = header.Substring(0, colon).Trim();
                string value = header.Substring(colon + 1).Trim();
                if (string.Equals(name, "Content-Length", StringComparison.OrdinalIgnoreCase)) {
                  int parsed;
                  length = int.TryParse(value, out parsed) ? parsed : -1;
                } else if (string.Equals(name, "Transfer-Encoding", StringComparison.OrdinalIgnoreCase)) {
                  framed = false;
                } else if (string.Equals(name, "Connection", StringComparison.OrdinalIgnoreCase) &&
                           string.Equals(value, "close", StringComparison.OrdinalIgnoreCase)) {
                  close = true;
                }
              }
              header = ReadLine(ssl);
            }
            if (header == null) break;
            if (parts.Length < 3 || !framed || length < 0 || length > 1048576) {
              Problems.Enqueue("a request has framing that this capture does not read");
              Reply(ssl, "400 Bad Request", true);
              break;
            }
            byte[] body = ReadExact(ssl, length);
            Requests.Enqueue(new Received { Method = parts[0], Path = parts[1], Body = body });
            bool accepted = parts[0] == "POST" && parts[1] == "/v1/ingest";
            Reply(ssl, accepted ? "202 Accepted" : "404 Not Found", close);
            if (close) break;
          }
        }
      } catch (Exception) {
        // The client closed the connection or went quiet. Telemetry retries by itself; a batch that never arrives fails the check.
      } finally {
        try { client.Close(); } catch (Exception) { }
      }
    }

    static string ReadLine(Stream stream) {
      MemoryStream line = new MemoryStream();
      int b;
      while ((b = stream.ReadByte()) >= 0) {
        if (b == '\n') {
          byte[] raw = line.ToArray();
          int n = raw.Length;
          if (n > 0 && raw[n - 1] == '\r') n--;
          return Encoding.ASCII.GetString(raw, 0, n);
        }
        if (line.Length >= 16384) throw new IOException("header line too long");
        line.WriteByte((byte)b);
      }
      if (line.Length == 0) return null;
      throw new IOException("connection closed inside a line");
    }

    static byte[] ReadExact(Stream stream, int count) {
      byte[] buffer = new byte[count];
      int offset = 0;
      while (offset < count) {
        int n = stream.Read(buffer, offset, count - offset);
        if (n <= 0) throw new IOException("connection closed inside a body");
        offset += n;
      }
      return buffer;
    }

    static void Reply(Stream stream, string status, bool close) {
      string head = "HTTP/1.1 " + status + "\r\nContent-Type: application/json\r\nContent-Length: 2\r\n" +
                    (close ? "Connection: close\r\n" : "") + "\r\n{}";
      byte[] bytes = Encoding.ASCII.GetBytes(head);
      stream.Write(bytes, 0, bytes.Length);
      stream.Flush();
    }
  }
}
'@

$script:EnvelopeKeys = @('v', 'kid', 'nonce', 'ciphertext')
$script:BatchKeys = @('app', 'environment', 'platform', 'version', 'os', 'device', 'locale', 'arch', 'distribution', 'sdk_version', 'events')
$script:EventKeys = @('id', 'install_id', 'session_id', 'name', 'occurred_at', 'props')
# Lifecycle events the client sends, and the only properties each may carry (TelemetryPolicy.Lifecycle).
$script:AllowedEvents = @{
  first_open = @()
  session_start = @()
  session_end = @('duration_seconds')
  active_day = @()
  telemetry_queue_loss = @('dropped_count')
}
$script:UuidV4 = '^[0-9a-f]{8}-[0-9a-f]{4}-4[0-9a-f]{3}-[89ab][0-9a-f]{3}-[0-9a-f]{12}$'
$script:IdentifierText = '^[A-Za-z0-9][A-Za-z0-9._+-]{0,127}$'

function Add-TelemetryTestTypes {
  if (-not ('FoundryTelemetryTest.AesGcm' -as [type])) { Add-Type -TypeDefinition $script:BcryptSource -Language CSharp }
}

function Add-TelemetryCaptureTypes {
  if (-not ('FoundryTelemetryTest.CaptureServer' -as [type])) { Add-Type -TypeDefinition $script:CaptureSource -Language CSharp }
}

function ConvertTo-Base64Url {
  param([Parameter(Mandatory)][byte[]]$Bytes)
  [Convert]::ToBase64String($Bytes).TrimEnd('=').Replace('+', '-').Replace('/', '_')
}

function ConvertFrom-Base64Url {
  param([Parameter(Mandatory)][string]$Text)
  if ($Text.Length -eq 0 -or $Text -notmatch '^[A-Za-z0-9_-]+$' -or $Text.Length % 4 -eq 1) { throw 'The value is not unpadded base64url.' }
  $padded = $Text.Replace('-', '+').Replace('_', '/')
  switch ($padded.Length % 4) {
    2 { $padded += '==' }
    3 { $padded += '=' }
  }
  , [Convert]::FromBase64String($padded)
}

function Test-IntegerValue {
  param($Value)
  if ($Value -isnot [int] -and $Value -isnot [long] -and $Value -isnot [double] -and $Value -isnot [decimal]) { return $false }
  $number = [double]$Value
  if ([double]::IsNaN($number) -or [double]::IsInfinity($number)) { return $false }
  [Math]::Floor($number) -eq $number
}

# Decrypts one ingest envelope (the body of POST /v1/ingest) and returns the cleartext batch JSON. Throws when the header
# is not v1 with the expected key id, or when the tag does not verify (wrong key, nonce, ciphertext or additional data).
function Open-IngestEnvelope {
  param([Parameter(Mandatory)][string]$Body, [Parameter(Mandatory)][byte[]]$Key, [Parameter(Mandatory)][string]$Kid)
  Add-TelemetryTestTypes
  $envelope = $Body | ConvertFrom-Json
  $names = @($envelope.PSObject.Properties.Name)
  if (@($names | Where-Object { $_ -notin $script:EnvelopeKeys }).Count -gt 0 -or $envelope.v -ne 1 -or $envelope.kid -ne $Kid) {
    throw 'The envelope is not v1 with the expected key id.'
  }
  $nonce = ConvertFrom-Base64Url ([string]$envelope.nonce)
  if ($nonce.Length -ne 12) { throw 'The nonce is not 12 bytes.' }
  $sealed = ConvertFrom-Base64Url ([string]$envelope.ciphertext)
  if ($sealed.Length -le 16) { throw 'The ciphertext has no data before the tag.' }
  $cipherLength = $sealed.Length - 16
  $cipher = New-Object byte[] $cipherLength
  [Array]::Copy($sealed, 0, $cipher, 0, $cipherLength)
  $tag = New-Object byte[] 16
  [Array]::Copy($sealed, $cipherLength, $tag, 0, 16)
  $aad = [Text.Encoding]::UTF8.GetBytes("telemetry:v1:${Kid}:POST:/v1/ingest")
  $plain = [FoundryTelemetryTest.AesGcm]::Decrypt($Key, $nonce, $cipher, $tag, $aad)
  [Text.Encoding]::UTF8.GetString($plain)
}

# Checks one cleartext batch against the allowlist. Returns the problems found (an empty array when the batch is clean).
# Problems name a field, never a value, so a failure cannot echo what was sent.
function Test-IngestBatch {
  param(
    [Parameter(Mandatory)][string]$Json,
    [string]$ExpectedApp = 'windowsfoundry.fileorganizer',
    [string]$ExpectedEnvironment = 'production',
    [string]$ExpectedDistribution = 'direct',
    [string[]]$Canaries = @()
  )
  $problems = New-Object System.Collections.Generic.List[string]
  try {
    $batch = $Json | ConvertFrom-Json
  } catch {
    $problems.Add('the batch is not JSON')
    return , $problems.ToArray()
  }
  $top = @($batch.PSObject.Properties.Name)
  if (@($top | Where-Object { $_ -notin $script:BatchKeys }).Count -gt 0) { $problems.Add('the batch has a field that is not allowed') }
  foreach ($key in 'app', 'environment', 'platform', 'events') {
    if ($top -notcontains $key) { $problems.Add("batch field $key is missing") }
  }
  foreach ($key in 'app', 'environment', 'platform', 'version', 'os', 'device', 'locale', 'arch', 'distribution', 'sdk_version') {
    if ($top -contains $key -and ($batch.$key -isnot [string] -or $batch.$key -notmatch $script:IdentifierText)) {
      $problems.Add("batch field $key is not an identifier")
    }
  }
  if ($batch.app -ne $ExpectedApp) { $problems.Add('the batch app is not the expected app id') }
  if ($batch.environment -ne $ExpectedEnvironment) { $problems.Add('the batch environment is not the expected one') }
  if ($batch.platform -ne 'windows') { $problems.Add('the batch platform is not windows') }
  if ($top -contains 'distribution' -and $batch.distribution -ne $ExpectedDistribution) { $problems.Add('the batch distribution is not the expected one') }

  $events = @($batch.events)
  if ($events.Count -lt 1 -or $events.Count -gt 25) { $problems.Add('a batch must carry 1 to 25 events') }
  $index = 0
  foreach ($event in $events) {
    $index++
    $label = "event $index"
    $eventKeys = @($event.PSObject.Properties.Name)
    if (@($eventKeys | Where-Object { $_ -notin $script:EventKeys }).Count -gt 0) { $problems.Add("$label has a field that is not allowed") }
    foreach ($key in $script:EventKeys) {
      if ($eventKeys -notcontains $key) { $problems.Add("$label has no $key") }
    }
    if ($event.id -isnot [string] -or $event.id -notmatch $script:UuidV4) { $problems.Add("$label id is not a UUID v4") }
    if ($event.install_id -isnot [string] -or $event.install_id -notmatch $script:UuidV4) { $problems.Add("$label install_id is not a UUID v4") }
    if ($event.session_id -isnot [string] -or ($event.session_id -ne '' -and $event.session_id -notmatch $script:UuidV4)) {
      $problems.Add("$label session_id is not a UUID v4 or empty")
    }
    if ($event.name -isnot [string] -or -not $script:AllowedEvents.ContainsKey($event.name)) {
      $problems.Add("$label is not a lifecycle event")
      continue
    }
    if (-not (Test-IntegerValue $event.occurred_at) -or $event.occurred_at -le 0) { $problems.Add("$label occurred_at is not a positive integer") }
    if ($event.props -isnot [pscustomobject]) {
      $problems.Add("$label props is not an object")
      continue
    }
    $allowed = $script:AllowedEvents[$event.name]
    foreach ($property in @($event.props.PSObject.Properties)) {
      if ($property.Name -notin $allowed) {
        $problems.Add("$label carries a property that its event name does not allow")
        continue
      }
      if (-not (Test-IntegerValue $property.Value) -or $property.Value -lt 0) { $problems.Add("$label property is not a non-negative integer") }
    }
  }
  foreach ($canary in $Canaries) {
    if ($canary -and $Json.IndexOf($canary, [StringComparison]::OrdinalIgnoreCase) -ge 0) {
      $problems.Add('the batch contains a canary string (fixture text or a user or computer name)')
    }
  }
  , $problems.ToArray()
}

# Creates the test endpoint's certificate for 127.0.0.1 in the current user's store. The PKI cmdlet runs in Windows PowerShell
# 5.1, where it is native; PowerShell 7 would load it through a compatibility session. The child process has a time limit.
function New-TelemetryTestCertificate {
  $childScript = @'
$certificate = New-SelfSignedCertificate -Subject 'CN=127.0.0.1' -CertStoreLocation 'Cert:\CurrentUser\My' -KeyAlgorithm RSA -KeyLength 2048 -KeyUsage DigitalSignature -NotAfter (Get-Date).AddHours(6) -TextExtension @('2.5.29.17={text}IPAddress=127.0.0.1')
$certificate.Thumbprint
'@
  $encoded = [Convert]::ToBase64String([Text.Encoding]::Unicode.GetBytes($childScript))
  $output = Join-Path ([IO.Path]::GetTempPath()) ('telemetry-certificate-' + [Guid]::NewGuid().ToString('N') + '.txt')
  $shell = Join-Path $env:SystemRoot 'System32\WindowsPowerShell\v1.0\powershell.exe'
  $savedModulePath = $env:PSModulePath
  $env:PSModulePath = Join-Path $env:SystemRoot 'System32\WindowsPowerShell\v1.0\Modules'
  try {
    $process = Start-Process -FilePath $shell -ArgumentList @('-NoProfile', '-NonInteractive', '-ExecutionPolicy', 'Bypass', '-EncodedCommand', $encoded) -RedirectStandardOutput $output -NoNewWindow -PassThru
  } finally {
    $env:PSModulePath = $savedModulePath
  }
  try {
    if (-not $process.WaitForExit(120000)) {
      $process.Kill()
      throw 'Creating the test certificate did not finish within 120 seconds.'
    }
    $thumbprint = @(Get-Content -LiteralPath $output | Where-Object { $_ -match '^[0-9A-Fa-f]{40}$' })[0]
    if ($process.ExitCode -ne 0 -or -not $thumbprint) { throw "Creating the test certificate failed (exit code $($process.ExitCode))." }
  } finally {
    Remove-Item -LiteralPath $output -ErrorAction SilentlyContinue
  }
  $certificate = Get-Item -LiteralPath ('Cert:\CurrentUser\My\' + $thumbprint)
  if (-not $certificate.HasPrivateKey) { throw 'The test certificate has no private key.' }
  $certificate
}

# Adds the public part of the test certificate to the machine's trusted roots, or removes it again. certutil does this
# without the security prompt that X509Store.Add can raise for a root; a prompt on the runner's desktop would block the run.
# The run is elevated (the runner is an administrator). The public certificate passes through a file in the work folder.
function Set-TelemetryTestTrust {
  param([Parameter(Mandatory)]$Certificate, [switch]$Remove, [Parameter(Mandatory)][string]$WorkFolder)
  $certutil = Join-Path $env:SystemRoot 'System32\certutil.exe'
  $file = Join-Path $WorkFolder 'telemetry-test-endpoint.cer'
  if ($Remove) {
    $arguments = @('-delstore', 'Root', $Certificate.Thumbprint)
  } else {
    $principal = New-Object -TypeName Security.Principal.WindowsPrincipal -ArgumentList ([Security.Principal.WindowsIdentity]::GetCurrent())
    if (-not $principal.IsInRole([Security.Principal.WindowsBuiltInRole]::Administrator)) { throw 'Trusting the test certificate needs an elevated session.' }
    [IO.File]::WriteAllBytes($file, $Certificate.Export('Cert'))
    $arguments = @('-addstore', '-f', 'Root', $file)
  }
  try {
    $process = Start-Process -FilePath $certutil -ArgumentList $arguments -NoNewWindow -PassThru
    if (-not $process.WaitForExit(60000)) {
      $process.Kill()
      throw 'certutil did not finish within 60 seconds.'
    }
    if ($process.ExitCode -ne 0) { throw "certutil failed with exit code $($process.ExitCode)." }
  } finally {
    Remove-Item -LiteralPath $file -ErrorAction SilentlyContinue
  }
}

# Starts the loopback listener on a free port and returns that port.
function Start-TelemetryCapture {
  param([Parameter(Mandatory)]$Certificate)
  Add-TelemetryCaptureTypes
  [FoundryTelemetryTest.CaptureServer]::Start($Certificate)
  [FoundryTelemetryTest.CaptureServer]::Port
}

function Stop-TelemetryCapture {
  if ('FoundryTelemetryTest.CaptureServer' -as [type]) { [FoundryTelemetryTest.CaptureServer]::Stop() }
}

# Checks the decryptor against the library's own test vector and the batch rules against valid and invalid batches.
# Throws with the list of failed checks. It touches no network, certificate or app.
function Invoke-TelemetrySelfTest {
  Add-TelemetryTestTypes
  $failures = New-Object System.Collections.Generic.List[string]
  $checks = 0
  $vector = Get-Content -LiteralPath (Join-Path $PSScriptRoot '..\..\..\..\libs\Foundry.Telemetry.Tests\vector.json') -Raw | ConvertFrom-Json
  $vectorKey = ConvertFrom-Base64Url ([string]$vector.key)

  # The library's known answer: the envelope must open to the vector's plaintext.
  $envelope = ConvertTo-Json -Compress -InputObject @{ v = 1; kid = [string]$vector.kid; nonce = [string]$vector.nonce; ciphertext = [string]$vector.ciphertext }
  $checks++
  if ((Open-IngestEnvelope -Body $envelope -Key $vectorKey -Kid ([string]$vector.kid)) -cne [string]$vector.plaintext) { $failures.Add('the vector does not open to its plaintext') }

  # A changed ciphertext byte, a changed key byte and a changed key id must each fail to authenticate.
  $tampered = [string]$vector.ciphertext
  $tampered = ($(if ($tampered[0] -eq 'q') { 'r' } else { 'q' })) + $tampered.Substring(1)
  $checks++
  try { Open-IngestEnvelope -Body (ConvertTo-Json -Compress -InputObject @{ v = 1; kid = [string]$vector.kid; nonce = [string]$vector.nonce; ciphertext = $tampered }) -Key $vectorKey -Kid ([string]$vector.kid) | Out-Null; $failures.Add('a changed ciphertext opened') } catch { }
  $wrongKey = [byte[]]$vectorKey.Clone()
  $wrongKey[0] = $wrongKey[0] -bxor 1
  $checks++
  try { Open-IngestEnvelope -Body $envelope -Key $wrongKey -Kid ([string]$vector.kid) | Out-Null; $failures.Add('a changed key opened') } catch { }
  $checks++
  try { Open-IngestEnvelope -Body $envelope -Key $vectorKey -Kid 'other-kid' | Out-Null; $failures.Add('a different key id was accepted') } catch { }

  # Base64url helpers: a 32-byte key is 43 characters with no padding, and the round trip is exact.
  $checks++
  $sample = New-Object byte[] 32
  [Security.Cryptography.RandomNumberGenerator]::Create().GetBytes($sample)
  $text = ConvertTo-Base64Url $sample
  $decoded = ConvertFrom-Base64Url $text
  if ($text.Length -ne 43 -or $text -match '[=+/]' -or $decoded.Length -ne 32 -or (ConvertTo-Base64Url $decoded) -cne $text) {
    $failures.Add('the base64url helpers do not round-trip a 32-byte key')
  }

  # Batch rules. The valid batch is the shape the client sends; each mutation below must be caught.
  $canaries = @('Offline Check', 'invoice-', 'Filed', '.txt')
  $newBatch = {
    [ordered]@{
      app = 'windowsfoundry.fileorganizer'; environment = 'production'; platform = 'windows'; version = '0.0.2'
      os = '10.0.26100.0'; device = 'desktop'; locale = 'en-US'; arch = 'x64'; distribution = 'direct'; sdk_version = 'dotnet-foundry-1.0.0'
      events = @(
        [ordered]@{ id = '0f8fad5b-d9cb-4f9a-8165-70867728950e'; install_id = '1b4e28ba-2fa1-41d2-883f-0e9b1e5c1a2b'; session_id = '3d594650-3436-4e5b-8f7d-2f0c6f3e9a10'; name = 'first_open'; occurred_at = 1766500000000; props = [ordered]@{} },
        [ordered]@{ id = '2c1a7e9d-44b1-4c2e-9a3f-6b0d8e1f7a52'; install_id = '1b4e28ba-2fa1-41d2-883f-0e9b1e5c1a2b'; session_id = '3d594650-3436-4e5b-8f7d-2f0c6f3e9a10'; name = 'session_start'; occurred_at = 1766500003000; props = [ordered]@{} },
        [ordered]@{ id = '7b9e2f10-5c3d-4a8e-b1f6-9d2c4e6a8b30'; install_id = '1b4e28ba-2fa1-41d2-883f-0e9b1e5c1a2b'; session_id = '3d594650-3436-4e5b-8f7d-2f0c6f3e9a10'; name = 'session_end'; occurred_at = 1766500060000; props = [ordered]@{ duration_seconds = 57 } }
      )
    }
  }
  $checks++
  $valid = Test-IngestBatch -Json (ConvertTo-Json -Depth 8 -Compress -InputObject (& $newBatch)) -Canaries $canaries
  if ($valid.Count -ne 0) { $failures.Add("a valid batch was rejected: $($valid -join '; ')") }

  $mutations = [ordered]@{
    'an unknown event name' = { param($b) $b['events'][0]['name'] = 'file_opened' }
    'a file name in a property' = { param($b) $b['events'][2]['props']['file_name'] = 'invoice-001.txt' }
    'a text property value' = { param($b) $b['events'][2]['props']['duration_seconds'] = '57' }
    'a path in an event field' = { param($b) $b['events'][0]['path'] = 'C:\Users\someone' }
    'an extra batch field' = { param($b) $b['user'] = 'someone' }
    'another app id' = { param($b) $b['app'] = 'com.runlumi.other' }
    'another environment' = { param($b) $b['environment'] = 'development' }
    'a path as the OS string' = { param($b) $b['os'] = 'C:\Users\runneradmin' }
    'fixture text as the locale' = { param($b) $b['locale'] = 'Offline Check Document 1' }
    'no events' = { param($b) $b['events'] = @() }
    'a string occurred_at' = { param($b) $b['events'][0]['occurred_at'] = '1766500000000' }
    'a negative duration' = { param($b) $b['events'][2]['props']['duration_seconds'] = -1 }
    'a session id that is not a UUID' = { param($b) $b['events'][0]['session_id'] = 'abc' }
    'an install id that is not a UUID' = { param($b) $b['events'][0]['install_id'] = 'not-a-uuid' }
    'a property the event does not carry' = { param($b) $b['events'][1]['props']['dropped_count'] = 1 }
    'a fractional queue count' = { param($b) $b['events'][1]['name'] = 'telemetry_queue_loss'; $b['events'][1]['props'] = [ordered]@{ dropped_count = 2.5 } }
    'fixture text as the distribution' = { param($b) $b['distribution'] = 'Offline Check Supplier' }
  }
  foreach ($name in $mutations.Keys) {
    $batch = & $newBatch
    & $mutations[$name] $batch
    $checks++
    $found = Test-IngestBatch -Json (ConvertTo-Json -Depth 8 -Compress -InputObject $batch) -Canaries $canaries
    if ($found.Count -eq 0) { $failures.Add("the batch rules did not catch $name") }
  }

  if ($failures.Count) { throw "Telemetry self-test failed ($($failures.Count) of $checks checks): $($failures -join '; ')" }
  Write-Host "Telemetry self-test passed: $checks checks."
}

Export-ModuleMember -Function ConvertTo-Base64Url, ConvertFrom-Base64Url, Open-IngestEnvelope, Test-IngestBatch, New-TelemetryTestCertificate,
  Set-TelemetryTestTrust, Start-TelemetryCapture, Stop-TelemetryCapture, Invoke-TelemetrySelfTest, Add-TelemetryTestTypes
