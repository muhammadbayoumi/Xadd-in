# sweep-fold-widths.ps1 -- finds the window widths at which Office changes the layout of the ribbon tab in front:
# the design profile's "widths where Office collapses Xadd-in's groups" (.claude/design-the-experience-profile.md,
# section 4). Written and run by the ribbon study #180.
#
#   powershell.exe -ExecutionPolicy Bypass -File tools\ribbon\sweep-fold-widths.ps1 -OutDir <folder>
#   powershell.exe -ExecutionPolicy Bypass -File tools\ribbon\sweep-fold-widths.ps1 -Test    # do two captures agree?
#
# Excel must be running and in front, with the tab to measure selected, on a display at the scale to measure.
# For each width W (physical px; see the limits) Excel is restored at (-7,0), W+14 wide, the ribbon is captured through
# PrintWindow until two captures agree, and its body is compared with the previous width's over their common
# left part. A coarse pass runs from -From down to -To by -Step; each step that changed is bisected to -Tol px.
# Saves w-<W>.png on both sides of every change, and widths.tsv (last width of a layout, first width of the next).
# Excel is left restored at the last width; maximize it afterwards.
#
# Limits:
# - The right -Margin px are left out of the comparison. Office draws the scroll button it clips a tab behind in
#   about the last 95 px at 150 %, so the default doesn't find that width; and as frames are saved only at the
#   changes found, they can't show where it starts either. Run again over a narrow range with -Margin 40 to 80
#   (#180's stage 4 found 1290 -> 1289 that way). Below 40, at 150 %, the ribbon's right edge differs between two
#   widths of one layout by more than the noise limit, so the sweep would report a change that isn't there.
# - The screen rows kept (-Top, -Bottom) and compared (-CompareTop, -CompareBottom, counted from -Top) are set for
#   Excel at 150 % on a display 1920 px wide. #180 used the same rows at 100 %, where the compared rows hold the
#   ribbon's lower half, the formula bar and the column headers. Check them against w-<From>.png when the scale,
#   the display or Office's layout differs.
# - The window is 1015 physical px high.
# - W is the width meant to be seen: the window is W+14 wide, for two 7 px edges. On #180's display Excel drew
#   8 px less at 150 % and 2 px less at 100 %; the rest is the window's edge, black in the frames.
# - The frames show the Windows user name (the Profile group's label): never post one unmasked.
param([string]$OutDir, [int]$From = 1920, [int]$To = 400, [int]$Step = 20, [int]$Tol = 2, [int]$Margin = 140, [int]$MaxChanges = 0,
      [int]$Top = 70, [int]$Bottom = 282, [int]$CompareTop = 48, [int]$CompareBottom = 188, [switch]$Test)
Add-Type -ReferencedAssemblies System.Drawing @"
using System; using System.Drawing; using System.Drawing.Imaging; using System.Runtime.InteropServices;
public static class SW {
  [DllImport("user32.dll")] public static extern bool SetProcessDPIAware();
  [DllImport("user32.dll")] public static extern bool ShowWindow(IntPtr h, int c);
  [DllImport("user32.dll")] public static extern bool SetWindowPos(IntPtr h, IntPtr after, int x, int y, int w, int hh, uint f);
  [DllImport("user32.dll")] public static extern bool GetWindowRect(IntPtr h, out RECT r);
  [DllImport("user32.dll")] public static extern bool PrintWindow(IntPtr h, IntPtr dc, uint flags);
  public struct RECT { public int L, T, R, B; }
  // The window through PrintWindow, cropped to screen rows y0..y1, from screen x 0 to the window's visible right edge.
  public static Bitmap Grab(IntPtr h, int y0, int y1) {
    RECT r; GetWindowRect(h, out r);
    int ww = r.R - r.L, wh = r.B - r.T;
    using (var full = new Bitmap(ww, wh, PixelFormat.Format32bppArgb)) {
      using (var g = Graphics.FromImage(full)) { IntPtr dc = g.GetHdc(); PrintWindow(h, dc, 2); g.ReleaseHdc(dc); }
      int x0 = Math.Max(0, -r.L), vis = Math.Min(ww - x0, r.R - 7 - Math.Max(0, r.L));
      return full.Clone(new Rectangle(x0, y0 - r.T, vis, y1 - y0), PixelFormat.Format32bppArgb);
    }
  }
  // Pixels that differ between a and b over x in [0, w) and rows [ya, yb).
  public static int Diff(Bitmap a, Bitmap b, int w, int ya, int yb) {
    w = Math.Min(w, Math.Min(a.Width, b.Width)); int n = 0;
    var da = a.LockBits(new Rectangle(0, 0, a.Width, a.Height), ImageLockMode.ReadOnly, PixelFormat.Format32bppArgb);
    var db = b.LockBits(new Rectangle(0, 0, b.Width, b.Height), ImageLockMode.ReadOnly, PixelFormat.Format32bppArgb);
    try {
      int[] la = new int[a.Width], lb = new int[b.Width];
      for (int y = ya; y < yb; y++) {
        Marshal.Copy(da.Scan0 + y * da.Stride, la, 0, a.Width);
        Marshal.Copy(db.Scan0 + y * db.Stride, lb, 0, b.Width);
        for (int x = 0; x < w; x++) if (la[x] != lb[x]) n++;
      }
    } finally { a.UnlockBits(da); b.UnlockBits(db); }
    return n;
  }
}
"@
[SW]::SetProcessDPIAware() | Out-Null
$hwnd = (Get-Process EXCEL | Where-Object { $_.MainWindowHandle -ne 0 } | Select-Object -First 1).MainWindowHandle
$Y0 = $Top; $Y1 = $Bottom                # screen rows kept: at 150 %, the tab row and the ribbon body
$BA = $CompareTop; $BB = $CompareBottom  # rows of the crop compared: at 150 %, the ribbon body above its bottom edge
# -Margin: the right end left out, the chevron and the edge where Office clips a tab it cannot collapse further (140)
$Noise = 40              # differing pixels below this are rendering noise at the ribbon's edge, not a layout change
if ($Test) {
  $a = [SW]::Grab($hwnd, $Y0, $Y1); Start-Sleep -Milliseconds 200; $b = [SW]::Grab($hwnd, $Y0, $Y1)
  "test: $($a.Width)x$($a.Height), differing pixels between two captures: $([SW]::Diff($a, $b, $a.Width, 0, $a.Height))"
  return
}
New-Item -ItemType Directory -Force $OutDir | Out-Null
[SW]::ShowWindow($hwnd, 9) | Out-Null; Start-Sleep -Milliseconds 300
$script:unsettled = @()
function Get-Settled([int]$w) {
  [SW]::SetWindowPos($hwnd, [IntPtr]::Zero, -7, 0, $w + 14, 1015, 0x0014) | Out-Null
  Start-Sleep -Milliseconds 350
  $prev = [SW]::Grab($hwnd, $Y0, $Y1)
  for ($i = 0; $i -lt 10; $i++) {
    Start-Sleep -Milliseconds 150
    $cur = [SW]::Grab($hwnd, $Y0, $Y1)
    if ($cur.Width -eq $prev.Width -and [SW]::Diff($prev, $cur, $cur.Width, 0, $cur.Height) -le $Noise) { $prev.Dispose(); return $cur }
    $prev.Dispose(); $prev = $cur
  }
  $script:unsettled += $w; return $prev
}
function Test-Same($wide, $narrow, [int]$w) { [SW]::Diff($wide, $narrow, $w - $Margin, $BA, $BB) -le $Noise }
$rows = New-Object System.Collections.Generic.List[string]
$last = Get-Settled $From; $lastW = $From; $last.Save("$OutDir\w-$From.png")
for ($w = $From - $Step; $w -ge $To; $w -= $Step) {
  $cur = Get-Settled $w
  while (-not (Test-Same $last $cur $w)) {
    $hi = $lastW; $hiImg = $last; $lo = $w; $loImg = $cur
    while ($hi - $lo -gt $Tol) {
      $mid = [int][Math]::Floor(($hi + $lo) / 2)
      $m = Get-Settled $mid
      if (Test-Same $hiImg $m $mid) { if ($hiImg -ne $last) { $hiImg.Dispose() }; $hi = $mid; $hiImg = $m }
      else { if ($loImg -ne $cur) { $loImg.Dispose() }; $lo = $mid; $loImg = $m }
    }
    $hiImg.Save("$OutDir\w-$hi.png"); $loImg.Save("$OutDir\w-$lo.png")
    $rows.Add("$hi`t$lo"); "change between $hi and $lo"
    if ($hiImg -ne $last) { $hiImg.Dispose() }
    if ($last -ne $cur) { $last.Dispose() }
    $last = $loImg; $lastW = $lo
    if ($MaxChanges -gt 0 -and $rows.Count -ge $MaxChanges) { break }
    if ($last -eq $cur) { break }
  }
  if ($MaxChanges -gt 0 -and $rows.Count -ge $MaxChanges) { break }
  if ($last -ne $cur) { $last.Dispose() }
  $last = $cur; $lastW = $w
  [GC]::Collect()
}
$last.Save("$OutDir\w-$lastW.png")
"last`tfirst" | Set-Content "$OutDir\widths.tsv" -Encoding utf8
$rows | Add-Content "$OutDir\widths.tsv" -Encoding utf8
"done: $($rows.Count) changes; unsettled widths: $($script:unsettled -join ',')"
