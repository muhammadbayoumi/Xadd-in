param([string]$Exe, [string]$Arguments, [int]$TimeoutSec = 900, [string]$WorkingDirectory = (Get-Location).Path)
# Runs a program on a separate desktop of this window station, so none of its windows show on the owner's screen.
# The program starts in -WorkingDirectory (the caller's folder by default), so a relative project path resolves there, and
# this script exits with the program's exit code (99 when it timed out), so a caller that reads only the code sees a failure.
# The program and every process it starts are in a job object of this run's own. A timeout ends the whole job, and so does
# the end of this script itself, so no test runs on after its run (#1672); a process outside the job is never touched. A run
# that ends by itself ends nothing: a compiler server it started may be serving another session's build. test_hidden_run.py
# holds all three.
Add-Type @"
using System; using System.Runtime.InteropServices;
public static class HD {
  [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
  public struct SI { public int cb; public string r; public string desk; public string title; public int x, y, xs, ys, xc, yc, fill, flags; public short show, r2; public IntPtr r3, i, o, e; }
  [StructLayout(LayoutKind.Sequential)] public struct PI { public IntPtr hp, ht; public int pid, tid; }
  // JOBOBJECT_EXTENDED_LIMIT_INFORMATION (class 9) and JOBOBJECT_BASIC_ACCOUNTING_INFORMATION (class 1).
  [StructLayout(LayoutKind.Sequential)]
  struct Limits { public long pt, jt; public uint flags; public UIntPtr min, max; public uint count; public UIntPtr cpus; public uint prio, sched; public ulong r, w, o, rb, wb, ob; public UIntPtr pm, jm, pp, pj; }
  [StructLayout(LayoutKind.Sequential)] struct Counts { public long u, k, pu, pk; public uint faults, total, active, ended; }
  [DllImport("user32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
  public static extern IntPtr CreateDesktop(string name, IntPtr dev, IntPtr mode, int flags, uint access, IntPtr sa);
  [DllImport("user32.dll")] public static extern bool CloseDesktop(IntPtr h);
  [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
  public static extern bool CreateProcess(string app, string cmd, IntPtr pa, IntPtr ta, bool inherit, int flags, IntPtr env, string dir, ref SI si, out PI pi);
  [DllImport("kernel32.dll")] public static extern uint ResumeThread(IntPtr h);
  [DllImport("kernel32.dll")] public static extern uint WaitForSingleObject(IntPtr h, uint ms);
  [DllImport("kernel32.dll")] public static extern bool GetExitCodeProcess(IntPtr h, out uint code);
  [DllImport("kernel32.dll")] public static extern bool TerminateProcess(IntPtr h, uint code);
  [DllImport("kernel32.dll")] public static extern bool CloseHandle(IntPtr h);
  [DllImport("kernel32.dll", SetLastError = true)] public static extern IntPtr CreateJobObject(IntPtr sa, IntPtr name);
  [DllImport("kernel32.dll", SetLastError = true)] public static extern bool AssignProcessToJobObject(IntPtr job, IntPtr process);
  [DllImport("kernel32.dll")] public static extern bool TerminateJobObject(IntPtr job, uint code);
  [DllImport("kernel32.dll", SetLastError = true)] static extern bool SetInformationJobObject(IntPtr job, int what, ref Limits l, int size);
  [DllImport("kernel32.dll")] static extern bool QueryInformationJobObject(IntPtr job, int what, out Counts c, int size, IntPtr needed);
  // Whether the job's processes end when its last handle closes, as it does when this script ends however it ends.
  public static bool EndOnClose(IntPtr job, bool on) {
    var l = new Limits { flags = on ? 0x2000u : 0u }; return SetInformationJobObject(job, 9, ref l, Marshal.SizeOf(typeof(Limits))); }
  public static uint Running(IntPtr job) {
    Counts c; return QueryInformationJobObject(job, 1, out c, Marshal.SizeOf(typeof(Counts)), IntPtr.Zero) ? c.active : 0; }
}
"@
$code = 1
$name = "mbi-capture-" + [Guid]::NewGuid().ToString("N").Substring(0, 8)
$job = [IntPtr]::Zero
$desk = [HD]::CreateDesktop($name, [IntPtr]::Zero, [IntPtr]::Zero, 0, 0x10000000, [IntPtr]::Zero)
if ($desk -eq [IntPtr]::Zero) { throw "CreateDesktop failed: " + [Runtime.InteropServices.Marshal]::GetLastWin32Error() }
try {
  $job = [HD]::CreateJobObject([IntPtr]::Zero, [IntPtr]::Zero)
  if ($job -eq [IntPtr]::Zero -or -not [HD]::EndOnClose($job, $true)) {
    throw "The run's job object failed: " + [Runtime.InteropServices.Marshal]::GetLastWin32Error() }
  $si = New-Object HD+SI; $si.cb = [Runtime.InteropServices.Marshal]::SizeOf($si); $si.desk = "WinSta0\" + $name
  $pi = New-Object HD+PI
  $cmd = '"' + $Exe + '" ' + $Arguments
  # Suspended (4) until it is in the job, so that it starts no process outside it.
  if (-not [HD]::CreateProcess($Exe, $cmd, [IntPtr]::Zero, [IntPtr]::Zero, $false, 4, [IntPtr]::Zero, $WorkingDirectory, [ref]$si, [ref]$pi)) {
    throw "CreateProcess failed: " + [Runtime.InteropServices.Marshal]::GetLastWin32Error() }
  if (-not [HD]::AssignProcessToJobObject($job, $pi.hp)) {
    $e = [Runtime.InteropServices.Marshal]::GetLastWin32Error()
    [HD]::TerminateProcess($pi.hp, 1) | Out-Null
    throw "AssignProcessToJobObject failed: $e" }
  [HD]::ResumeThread($pi.ht) | Out-Null
  $r = [HD]::WaitForSingleObject($pi.hp, [uint32]($TimeoutSec * 1000))
  if ($r -ne 0) {
    [HD]::TerminateJobObject($job, 99) | Out-Null
    # Ended, and their files closed, before this script says so: a caller removes the run's log next.
    for ($i = 0; $i -lt 100 -and [HD]::Running($job) -gt 0; $i++) { Start-Sleep -Milliseconds 100 }
    $left = [HD]::Running($job)
    if ($left -gt 0) { "$left of its processes had not ended 10 s after they were told to" }
    "timed out"; $code = 99
  } else {
    [HD]::EndOnClose($job, $false) | Out-Null
    $code = 0; [HD]::GetExitCodeProcess($pi.hp, [ref]$code) | Out-Null
  }
  "exit=$code desktop=$name"
  [HD]::CloseHandle($pi.hp) | Out-Null; [HD]::CloseHandle($pi.ht) | Out-Null
} finally {
  if ($job -ne [IntPtr]::Zero) { [HD]::CloseHandle($job) | Out-Null }
  [HD]::CloseDesktop($desk) | Out-Null
}
exit [BitConverter]::ToInt32([BitConverter]::GetBytes([uint32]$code), 0)
