param([int]$Seed = 7, [string]$Plan, [string]$Role, [int]$DelayMs = 500, [long]$StartTicks = 0)
# Synthetic 200-item clipboard workload, every item with a unique marker so a store can be audited.
#   100 normal snippets           copied from the "editor"   (allowed source)
#    40 secrets + ExcludeClipboardContentFromMonitorProcessing   from the "terminal"
#    30 secrets + CanIncludeInClipboardHistory = 0               from the "terminal"
#    20 secrets, no signal                                       from the "terminal"
#    10 secrets, no signal                                       from the "editor"  (an allowlist cannot catch these)
# Plan mode (no -Role): writes the plan TSV. Role mode: this process sets only its role's items, each at
# StartTicks + index * DelayMs, so two processes (editor, terminal) interleave as one stream.
Add-Type -AssemblyName System.Windows.Forms
if (-not $Role) {
  $rng = [Random]::new($Seed)
  $kinds = @(@('normal') * 100) + @(@('secret-exclude') * 40) + @(@('secret-nohistory') * 30) + @(@('secret-nosignal-terminal') * 20) + @(@('secret-nosignal-editor') * 10)
  $kinds = $kinds | Sort-Object { $rng.Next() }
  $i = 0
  $rows = foreach ($k in $kinds) {
    $i++; $m = 'WFQ{0:D4}X{1}' -f $i, $rng.Next(100000, 999999)
    $text = if ($k -eq 'normal') { "SELECT * FROM orders WHERE id = $i; -- $m" } else { "sk_live_FAKE$($rng.Next(10000000,99999999))$m" }
    $role = if ($k -in 'normal', 'secret-nosignal-editor') { 'editor' } else { 'terminal' }
    "$i`t$m`t$k`t$role`t$text"
  }
  @("index`tmarker`tkind`trole`ttext") + $rows | Set-Content -Encoding utf8 $Plan
  return
}
# Native clipboard writes from this process's own window, as editors such as Notepad do, so the window stays the
# clipboard owner (.NET's SetDataObject(copy: true) flushes through OLE and leaves no owner).
Add-Type -Namespace Wf -Name Clip -MemberDefinition @'
[DllImport("user32.dll", SetLastError=true)] static extern bool OpenClipboard(IntPtr h);
[DllImport("user32.dll")] static extern bool EmptyClipboard();
[DllImport("user32.dll")] static extern bool CloseClipboard();
[DllImport("user32.dll")] static extern IntPtr SetClipboardData(uint f, IntPtr h);
[DllImport("user32.dll", CharSet=CharSet.Unicode)] static extern uint RegisterClipboardFormatW(string n);
[DllImport("kernel32.dll")] static extern IntPtr GlobalAlloc(uint flags, UIntPtr bytes);
[DllImport("kernel32.dll")] static extern IntPtr GlobalLock(IntPtr h);
[DllImport("kernel32.dll")] static extern bool GlobalUnlock(IntPtr h);
static IntPtr Mem(byte[] b) { var h = GlobalAlloc(2, (UIntPtr)b.Length); var p = GlobalLock(h); Marshal.Copy(b, 0, p, b.Length); GlobalUnlock(h); return h; }
public static bool Set(IntPtr owner, string text, string flagFormat, byte[] flagValue) {
  for (int i = 0; i < 20 && !OpenClipboard(owner); i++) System.Threading.Thread.Sleep(25);
  try {
    if (!EmptyClipboard()) return false;
    SetClipboardData(13, Mem(System.Text.Encoding.Unicode.GetBytes(text + "\0")));
    if (flagFormat != null) SetClipboardData(RegisterClipboardFormatW(flagFormat), Mem(flagValue));
    return true;
  } finally { CloseClipboard(); }
}
'@
$form = [Windows.Forms.Form]::new(); $owner = $form.Handle
$items = Import-Csv $Plan -Delimiter "`t" | Where-Object role -eq $Role
foreach ($it in $items) {
  $due = [DateTime]::new($StartTicks).AddMilliseconds([int]$it.index * $DelayMs)
  $wait = ($due - [DateTime]::UtcNow).TotalMilliseconds; if ($wait -gt 0) { Start-Sleep -Milliseconds ([int]$wait) }
  $fmt, $val = switch ($it.kind) {
    'secret-exclude' { 'ExcludeClipboardContentFromMonitorProcessing', [byte[]](0, 0, 0, 0) }
    'secret-nohistory' { 'CanIncludeInClipboardHistory', [BitConverter]::GetBytes([int]0) }
    default { $null, $null } }
  [void][Wf.Clip]::Set($owner, $it.text, $fmt, $val)
}
Start-Sleep 2; $form.Dispose()
