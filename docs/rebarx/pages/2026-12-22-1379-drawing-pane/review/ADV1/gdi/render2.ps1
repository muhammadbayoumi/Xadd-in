param([string]$OutDir)
$src = @"
using System;
using System.Drawing;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;
public static class G2 {
  [StructLayout(LayoutKind.Sequential)] public struct RECT { public int L, T, R, B; }
  [DllImport("gdi32.dll", CharSet=CharSet.Unicode)] public static extern IntPtr CreateFontW(int h, int w, int esc, int orient, int weight, uint italic, uint underline, uint strike, uint charset, uint outPrec, uint clipPrec, uint quality, uint pitch, string face);
  [DllImport("gdi32.dll")] public static extern IntPtr SelectObject(IntPtr dc, IntPtr obj);
  [DllImport("gdi32.dll")] public static extern bool DeleteObject(IntPtr obj);
  [DllImport("gdi32.dll")] public static extern int SetBkMode(IntPtr dc, int mode);
  [DllImport("gdi32.dll")] public static extern uint SetTextColor(IntPtr dc, int c);
  [DllImport("user32.dll", CharSet=CharSet.Unicode)] public static extern int DrawTextW(IntPtr dc, string s, int n, ref RECT r, uint fmt);
  public static void Render(string face, int h, int weight, string text, int width, string path) {
    using (var bmp = new Bitmap(width, 60, PixelFormat.Format32bppRgb))
    using (var g = Graphics.FromImage(bmp)) {
      g.Clear(Color.FromArgb(250, 249, 245));
      IntPtr dc = g.GetHdc();
      IntPtr f = CreateFontW(-h, 0, 0, 0, weight, 0, 0, 0, 1, 0, 0, 5, 0, face);
      IntPtr old = SelectObject(dc, f);
      SetBkMode(dc, 1); SetTextColor(dc, 0x00131414);
      var r = new RECT { L = 4, T = 4, R = width - 2, B = 58 };
      DrawTextW(dc, text, -1, ref r, 0x20 /*SINGLELINE*/ | 0x800);
      SelectObject(dc, old); DeleteObject(f);
      g.ReleaseHdc(dc);
      bmp.Save(path, ImageFormat.Png);
    }
  }
}
"@
Add-Type -TypeDefinition $src -ReferencedAssemblies System.Drawing
$d2 = "Elevation and sections " + [char]0x00B7 + " P1"
foreach ($c in @(@('Microsoft Sans Serif',16),@('Microsoft Sans Serif',17),@('Segoe UI',18),@('Segoe UI',16),@('Tahoma',16))) {
  $n = ($c[0] -replace ' ','') + '-' + $c[1]
  [G2]::Render($c[0], $c[1], 400, 'Drawing', 120, (Join-Path $OutDir ("d1-" + $n + ".png")))
  [G2]::Render($c[0], $c[1], 700, $d2, 320, (Join-Path $OutDir ("d2-" + $n + ".png")))
}
'done'
