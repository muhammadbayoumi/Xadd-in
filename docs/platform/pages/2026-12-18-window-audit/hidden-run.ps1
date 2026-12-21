param([string]$Exe, [string]$Arguments, [int]$TimeoutSec = 900, [string]$WorkingDirectory = (Get-Location).Path)
# Runs a program on a separate desktop of this window station, so none of its windows show on the owner's screen.
# The program starts in -WorkingDirectory (the caller's folder by default), so a relative project path resolves there, and
# this script exits with the program's exit code (99 when it timed out), so a caller that reads only the code sees a failure.
Add-Type @"
using System; using System.Runtime.InteropServices;
public static class HD {
  [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
  public struct SI { public int cb; public string r; public string desk; public string title; public int x, y, xs, ys, xc, yc, fill, flags; public short show, r2; public IntPtr r3, i, o, e; }
  [StructLayout(LayoutKind.Sequential)] public struct PI { public IntPtr hp, ht; public int pid, tid; }
  [DllImport("user32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
  public static extern IntPtr CreateDesktop(string name, IntPtr dev, IntPtr mode, int flags, uint access, IntPtr sa);
  [DllImport("user32.dll")] public static extern bool CloseDesktop(IntPtr h);
  [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
  public static extern bool CreateProcess(string app, string cmd, IntPtr pa, IntPtr ta, bool inherit, int flags, IntPtr env, string dir, ref SI si, out PI pi);
  [DllImport("kernel32.dll")] public static extern uint WaitForSingleObject(IntPtr h, uint ms);
  [DllImport("kernel32.dll")] public static extern bool GetExitCodeProcess(IntPtr h, out uint code);
  [DllImport("kernel32.dll")] public static extern bool TerminateProcess(IntPtr h, uint code);
  [DllImport("kernel32.dll")] public static extern bool CloseHandle(IntPtr h);
}
"@
$code = 1
$name = "mbi-capture-" + [Guid]::NewGuid().ToString("N").Substring(0, 8)
$desk = [HD]::CreateDesktop($name, [IntPtr]::Zero, [IntPtr]::Zero, 0, 0x10000000, [IntPtr]::Zero)
if ($desk -eq [IntPtr]::Zero) { throw "CreateDesktop failed: " + [Runtime.InteropServices.Marshal]::GetLastWin32Error() }
try {
  $si = New-Object HD+SI; $si.cb = [Runtime.InteropServices.Marshal]::SizeOf($si); $si.desk = "WinSta0\" + $name
  $pi = New-Object HD+PI
  $cmd = '"' + $Exe + '" ' + $Arguments
  if (-not [HD]::CreateProcess($Exe, $cmd, [IntPtr]::Zero, [IntPtr]::Zero, $false, 0, [IntPtr]::Zero, $WorkingDirectory, [ref]$si, [ref]$pi)) {
    throw "CreateProcess failed: " + [Runtime.InteropServices.Marshal]::GetLastWin32Error() }
  $r = [HD]::WaitForSingleObject($pi.hp, [uint32]($TimeoutSec * 1000))
  if ($r -ne 0) { [HD]::TerminateProcess($pi.hp, 99) | Out-Null; "timed out" }
  $code = 0; [HD]::GetExitCodeProcess($pi.hp, [ref]$code) | Out-Null; "exit=$code desktop=$name"
  [HD]::CloseHandle($pi.hp) | Out-Null; [HD]::CloseHandle($pi.ht) | Out-Null
} finally { [HD]::CloseDesktop($desk) | Out-Null }
exit [BitConverter]::ToInt32([BitConverter]::GetBytes([uint32]$code), 0)
