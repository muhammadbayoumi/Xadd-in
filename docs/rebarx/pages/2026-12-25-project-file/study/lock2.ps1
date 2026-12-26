param($Dir)
$ErrorActionPreference='Stop'
Add-Type -Namespace W -Name U -MemberDefinition '[System.Runtime.InteropServices.DllImport("user32.dll")] public static extern bool IsIconic(System.IntPtr h); [System.Runtime.InteropServices.DllImport("user32.dll")] public static extern bool IsWindowVisible(System.IntPtr h);'
function Try-It($name,[scriptblock]$b){ try { $r=& $b; "{0,-46} OK   {1}" -f $name,$r } catch { $e=$_.Exception; while($e.InnerException){$e=$e.InnerException}; "{0,-46} FAIL {1}" -f $name,$e.GetType().Name } }
$a=Join-Path $Dir 'r.xlsx'; $b=Join-Path $Dir 'r2.xlsx'; $t=Join-Path $Dir 'tmp.xlsx'
Copy-Item (Join-Path $Dir 'out\net48\01-simple-pile.xlsx') $a -Force; Copy-Item (Join-Path $Dir 'out\net48\12-three-types.xlsx') $b -Force; Copy-Item $b $t -Force
$xl=New-Object -ComObject Excel.Application
try {
  $xl.DisplayAlerts=$false
  $w=$xl.Workbooks.Open($a); $w2=$xl.Workbooks.Open($b)
  Try-It 'File.Replace while Excel has it open' { [IO.File]::Replace($t,$a,[NullString]::Value) }
  $xl.Visible=$true; Start-Sleep -Milliseconds 700
  $h1=[IntPtr]$w.Windows.Item(1).Hwnd; $h2=[IntPtr]$w2.Windows.Item(1).Hwnd
  function St($n){ "{0,-46} book 1 minimised={1} book 2 minimised={2}" -f $n,[W.U]::IsIconic($h1),[W.U]::IsIconic($h2) }
  "different top-level windows: $($h1 -ne $h2)"
  St 'both open'
  $w.Windows.Item(1).WindowState=-4140; Start-Sleep -Milliseconds 400; St 'book 1''s Window.WindowState = minimised'
  $w.Windows.Item(1).WindowState=-4143; $w.Activate(); Start-Sleep -Milliseconds 400; St 'book 1 restored and activated'
  $xl.WindowState=-4140; Start-Sleep -Milliseconds 400; St 'Application.WindowState = minimised'
  $w.Close($false); $w2.Close($false)
  Copy-Item $b $t -Force
  Try-It 'File.Replace after Excel closed it' { [IO.File]::Replace($t,$a,[NullString]::Value); (Get-Item $a).Length }
} finally { $xl.Quit(); [void][Runtime.InteropServices.Marshal]::FinalReleaseComObject($xl); [GC]::Collect(); [GC]::WaitForPendingFinalizers() }
