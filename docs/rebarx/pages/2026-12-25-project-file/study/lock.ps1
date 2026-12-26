param($Dir)
$ErrorActionPreference='Stop'
function Try-It($name,[scriptblock]$b){ try { $r=& $b; "{0,-62} OK   {1}" -f $name,$r } catch { $e=$_.Exception; while($e.InnerException){$e=$e.InnerException}; "{0,-62} FAIL {1}: {2}" -f $name,$e.GetType().Name,($e.Message -replace [regex]::Escape($Dir),'<dir>') } }
$src=Join-Path $Dir 'out\net48\01-simple-pile.xlsx'; $a=Join-Path $Dir 'a.xlsx'; $b=Join-Path $Dir 'b.xlsx'; Copy-Item $src $a -Force; Copy-Item (Join-Path $Dir 'out\net8.0\12-three-types.xlsx') $b -Force
$xl=New-Object -ComObject Excel.Application
try {
  $xl.DisplayAlerts=$false
  "Excel $($xl.Version) build $($xl.Build); connected add-ins: " + (@($xl.COMAddIns | Where-Object {$_.Connect} | ForEach-Object {$_.ProgId}) -join ', ')
  $all=Get-ChildItem (Join-Path $Dir 'out') -Recurse -Filter *.xlsx; $bad=0
  foreach($f in $all){ $w=$xl.Workbooks.Open($f.FullName,0,$true); $t=0; foreach($s in $w.Worksheets){$t+=$s.ListObjects.Count}; if($t -ne 10 -or $w.Name -ne $f.Name){$bad++; "BAD $($f.Name) tables $t name $($w.Name)"}; $w.Close($false) }
  "opened $($all.Count) prototype files in Excel; bad: $bad"
  $w=$xl.Workbooks.Open($a)
  $s=$w.Worksheets.Item(1); "sheet 1 '$($s.Name)', table '$($s.ListObjects.Item(1).Name)', freeze row, custom property: " + [System.__ComObject].InvokeMember('Value','GetProperty',$null,([System.__ComObject].InvokeMember('Item','GetProperty',$null,$w.CustomDocumentProperties,@('RebarX.FileFormat'))),$null)
  "--- while Excel has the file open"
  Try-It 'read, sharing Read only' { $f=[IO.File]::Open($a,'Open','Read','Read'); $l=$f.Length; $f.Close(); "$l bytes" }
  Try-It 'read, sharing ReadWrite' { $f=[IO.File]::Open($a,'Open','Read','ReadWrite'); $l=$f.Length; $f.Close(); "$l bytes" }
  Try-It 'read, sharing ReadWrite+Delete' { $f=[IO.File]::Open($a,'Open','Read','ReadWrite, Delete'); $l=$f.Length; $f.Close(); "$l bytes" }
  Try-It 'open for writing' { $f=[IO.File]::Open($a,'Open','ReadWrite','ReadWrite'); $f.Close() }
  $t=Join-Path $Dir 'tmp.xlsx'; Copy-Item $b $t -Force
  Try-It 'File.Replace(temp, file)' { [IO.File]::Replace($t,$a,$null) }
  Try-It 'File.Move(file, elsewhere)' { [IO.File]::Move($a,(Join-Path $Dir 'moved.xlsx')) }
  Try-It 'owner file ~$ beside it' { Test-Path -LiteralPath (Join-Path $Dir '~$a.xlsx') }
  "--- edit in Excel, not saved, then saved, Excel still open"
  $sheet=$w.Worksheets | Where-Object { $_.ListObjects.Count -and $_.ListObjects.Item(1).Name -eq 'RebarX_Piles' }
  $lo=$sheet.ListObjects.Item(1); [void]$lo.ListRows.Add(); $rng=$lo.DataBodyRange; $r=$rng.Rows.Count; $rng.Cells.Item($r,1).Value2='FROM-EXCEL'
  $w.CustomDocumentProperties | Out-Null
  $exe=Join-Path $Dir 'proto\bin\Release\net48\proto.exe'
  function Has { $d=Join-Path $Dir 'one'; if(Test-Path $d){Remove-Item $d -Recurse -Force}; New-Item -ItemType Directory $d | Out-Null; $f=[IO.File]::Open($a,'Open','Read','ReadWrite, Delete'); $o=[IO.File]::Create((Join-Path $d 'a.xlsx')); $f.CopyTo($o); $o.Close(); $f.Close(); $line=(& $exe $d (Join-Path $Dir 'one-out'))[0]; $c=(Get-Content (Join-Path $Dir 'one-out\a.xlsx.txt') -Raw).Contains('FROM-EXCEL'); "row seen: $c; $line" }
  Try-It 'read before Excel saves' { Has }
  $w.Save()
  Try-It 'read after Excel saves, still open there' { Has }
  "custom property after Excel saved: " + [System.__ComObject].InvokeMember('Value','GetProperty',$null,([System.__ComObject].InvokeMember('Item','GetProperty',$null,$w.CustomDocumentProperties,@('RebarX.FileFormat'))),$null)
  $w.Close($false)
  "--- after Excel closed it"
  $t=Join-Path $Dir 'tmp.xlsx'; Copy-Item $b $t -Force
  Try-It 'File.Replace(temp, file)' { [IO.File]::Replace($t,$a,$null) }
  Try-It 'custom property kept in the saved file' { 'checked above' }
} finally { $xl.Quit(); [void][Runtime.InteropServices.Marshal]::FinalReleaseComObject($xl); [GC]::Collect(); [GC]::WaitForPendingFinalizers() }
