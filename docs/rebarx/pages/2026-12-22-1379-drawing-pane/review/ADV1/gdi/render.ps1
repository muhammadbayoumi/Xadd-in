param([string]$OutDir)
$src = @"
using System;
using System.Drawing;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;
public static class G {
  [StructLayout(LayoutKind.Sequential, CharSet=CharSet.Unicode)]
  public struct TEXTMETRIC { public int tmHeight, tmAscent, tmDescent, tmInternalLeading, tmExternalLeading, tmAveCharWidth, tmMaxCharWidth, tmWeight, tmOverhang, tmDigitizedAspectX, tmDigitizedAspectY; public char tmFirstChar, tmLastChar, tmDefaultChar, tmBreakChar; public byte tmItalic, tmUnderlined, tmStruckOut, tmPitchAndFamily, tmCharSet; }
  [StructLayout(LayoutKind.Sequential)] public struct RECT { public int L, T, R, B; }
  [DllImport("gdi32.dll", CharSet=CharSet.Unicode)] public static extern IntPtr CreateFontW(int h, int w, int esc, int orient, int weight, uint italic, uint underline, uint strike, uint charset, uint outPrec, uint clipPrec, uint quality, uint pitch, string face);
  [DllImport("gdi32.dll")] public static extern IntPtr SelectObject(IntPtr dc, IntPtr obj);
  [DllImport("gdi32.dll")] public static extern bool DeleteObject(IntPtr obj);
  [DllImport("gdi32.dll", CharSet=CharSet.Unicode)] public static extern bool GetTextMetricsW(IntPtr dc, out TEXTMETRIC tm);
  [DllImport("gdi32.dll", CharSet=CharSet.Unicode)] public static extern int GetTextFaceW(IntPtr dc, int n, System.Text.StringBuilder sb);
  [DllImport("gdi32.dll")] public static extern int SetBkMode(IntPtr dc, int mode);
  [DllImport("gdi32.dll")] public static extern uint SetTextColor(IntPtr dc, int c);
  [DllImport("user32.dll", CharSet=CharSet.Unicode)] public static extern int DrawTextW(IntPtr dc, string s, int n, ref RECT r, uint fmt);
  public static string Render(string face, int h, int weight, string text, int width, string path) {
    using (var bmp = new Bitmap(width, 200, PixelFormat.Format32bppRgb))
    using (var g = Graphics.FromImage(bmp)) {
      g.Clear(Color.FromArgb(250, 249, 245));
      IntPtr dc = g.GetHdc();
      IntPtr f = CreateFontW(-h, 0, 0, 0, weight, 0, 0, 0, 1, 0, 0, 5 /*CLEARTYPE*/, 0, face);
      IntPtr old = SelectObject(dc, f);
      TEXTMETRIC tm; GetTextMetricsW(dc, out tm);
      var sb = new System.Text.StringBuilder(64); GetTextFaceW(dc, 64, sb);
      SetBkMode(dc, 1); SetTextColor(dc, 0x00131414);
      var r = new RECT { L = 2, T = 2, R = width - 2, B = 198 };
      DrawTextW(dc, text, -1, ref r, 0x10 /*WORDBREAK*/ | 0x800 /*NOPREFIX*/);
      SelectObject(dc, old); DeleteObject(f);
      g.ReleaseHdc(dc);
      bmp.Save(path, ImageFormat.Png);
      return sb.ToString() + " h=" + h + " tmHeight=" + tm.tmHeight + " asc=" + tm.tmAscent + " desc=" + tm.tmDescent + " intLead=" + tm.tmInternalLeading + " ave=" + tm.tmAveCharWidth;
    }
  }
}
"@
Add-Type -TypeDefinition $src -ReferencedAssemblies System.Drawing
$text = "Section B-B`r`n20H25 " + [char]0x00B7 + "`r`nH12@150"
foreach ($c in @(@('Microsoft Sans Serif',16),@('Microsoft Sans Serif',17),@('Tahoma',16),@('Tahoma',17),@('Segoe UI',16),@('Segoe UI',17),@('Segoe UI',21))) {
  $face = $c[0]; $h = $c[1]
  $p = Join-Path $OutDir (($face -replace ' ','') + "-$h.png")
  [G]::Render($face, $h, 400, $text, 200, $p)
}
