<#
.SYNOPSIS
  Read-only RIP sampler: suspends one thread of a process briefly, reads its instruction pointer,
  resumes it, and prints a histogram of module+offset. Used to see where Kestrel's busiest thread spends time.
.EXAMPLE
  powershell -File Tools\sample_thread.ps1 -ProcessName kyty_emulator -Samples 2000
#>
param([string]$ProcessName = 'kyty_emulator', [int]$ThreadId = 0, [int]$Samples = 2000, [int]$IntervalMs = 2,
      [string]$RawOut = '')  # optional: write one "module offset" line per sample (for llvm-symbolizer)

Add-Type -TypeDefinition @'
using System;
using System.Runtime.InteropServices;
public static class RipSampler {
    [DllImport("kernel32.dll")] public static extern IntPtr OpenThread(int access, bool inherit, int id);
    [DllImport("kernel32.dll")] public static extern int SuspendThread(IntPtr h);
    [DllImport("kernel32.dll")] public static extern int ResumeThread(IntPtr h);
    [DllImport("kernel32.dll")] public static extern bool CloseHandle(IntPtr h);
    [DllImport("kernel32.dll")] static extern bool GetThreadContext(IntPtr h, IntPtr ctx);
    // CONTEXT is 1232 bytes on x64 and must be 16-byte aligned; Rip is at offset 0xF8.
    public static long ReadRip(IntPtr h) {
        IntPtr raw = Marshal.AllocHGlobal(1232 + 16);
        try {
            IntPtr ctx = new IntPtr((raw.ToInt64() + 15) & ~15L);
            Marshal.WriteInt32(ctx, 0x30, 0x100001); // ContextFlags = CONTEXT_CONTROL (AMD64)
            if (!GetThreadContext(h, ctx)) return 0;
            return Marshal.ReadInt64(ctx, 0xF8);
        } finally { Marshal.FreeHGlobal(raw); }
    }
}
'@

$p = Get-Process $ProcessName -ErrorAction Stop | Select-Object -First 1
if ($ThreadId -eq 0) {
    $t1 = @{}; foreach ($th in $p.Threads) { try { $t1[$th.Id] = $th.TotalProcessorTime.TotalMilliseconds } catch {} }
    Start-Sleep -Seconds 2; $p.Refresh()
    $ThreadId = ($p.Threads | ForEach-Object { try { [pscustomobject]@{ Id = $_.Id; D = $_.TotalProcessorTime.TotalMilliseconds - $t1[$_.Id] } } catch {} } |
        Sort-Object D -Descending | Select-Object -First 1).Id
}
"thread $ThreadId"
$mods = $p.Modules | ForEach-Object { [pscustomobject]@{ Name = $_.ModuleName; Base = $_.BaseAddress.ToInt64(); End = $_.BaseAddress.ToInt64() + $_.ModuleMemorySize } }
$h = [RipSampler]::OpenThread(0x0002 -bor 0x0008 -bor 0x0040, $false, $ThreadId) # SUSPEND|GET_CONTEXT|QUERY_INFO
if ($h -eq [IntPtr]::Zero) { throw "cannot open thread $ThreadId" }
$hist = @{}; $modHist = @{}; $raw = New-Object System.Collections.Generic.List[string]
for ($i = 0; $i -lt $Samples; $i++) {
    [void][RipSampler]::SuspendThread($h)
    $rip = [RipSampler]::ReadRip($h)
    [void][RipSampler]::ResumeThread($h)
    $m = $mods | Where-Object { $rip -ge $_.Base -and $rip -lt $_.End } | Select-Object -First 1
    $key = if ($m) { '{0}+0x{1:x}' -f $m.Name, (($rip - $m.Base) -band -16L) } else { 'guest/jit 0x{0:x}' -f ($rip -band -4096L) }
    $mk = if ($m) { $m.Name } else { 'guest/jit' }
    $hist[$key] = 1 + [int]$hist[$key]; $modHist[$mk] = 1 + [int]$modHist[$mk]
    if ($RawOut -and $m) { $raw.Add(('{0} 0x{1:x}' -f $m.Name, ($rip - $m.Base))) }
    Start-Sleep -Milliseconds $IntervalMs
}
[void][RipSampler]::CloseHandle($h)
if ($RawOut) { $raw | Set-Content -Path $RawOut -Encoding ASCII }
'--- by module ---'
$modHist.GetEnumerator() | Sort-Object Value -Descending | Select-Object -First 10 | ForEach-Object { '{0,6:N1}%  {1}' -f (100 * $_.Value / $Samples), $_.Key }
'--- hottest 16-byte blocks ---'
$hist.GetEnumerator() | Sort-Object Value -Descending | Select-Object -First 20 | ForEach-Object { '{0,6:N1}%  {1}' -f (100 * $_.Value / $Samples), $_.Key }
