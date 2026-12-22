$src = @"
using System;
using System.Runtime.InteropServices;
public static class D {
  [DllImport("user32.dll")] public static extern IntPtr SetThreadDpiAwarenessContext(IntPtr ctx);
  [DllImport("user32.dll")] public static extern IntPtr GetThreadDpiAwarenessContext();
  [DllImport("user32.dll")] public static extern int GetAwarenessFromDpiAwarenessContext(IntPtr ctx);
  [DllImport("gdi32.dll")] public static extern IntPtr GetStockObject(int i);
  [StructLayout(LayoutKind.Sequential, CharSet=CharSet.Unicode)]
  public struct LOGFONT { public int lfHeight, lfWidth, lfEscapement, lfOrientation, lfWeight; public byte lfItalic, lfUnderline, lfStrikeOut, lfCharSet, lfOutPrecision, lfClipPrecision, lfQuality, lfPitchAndFamily; [MarshalAs(UnmanagedType.ByValTStr, SizeConst=32)] public string lfFaceName; }
  [DllImport("gdi32.dll", CharSet=CharSet.Unicode)] public static extern int GetObjectW(IntPtr h, int n, ref LOGFONT lf);
  [DllImport("user32.dll")] public static extern IntPtr GetDC(IntPtr w);
  [DllImport("gdi32.dll")] public static extern int GetDeviceCaps(IntPtr dc, int i);
  public static string Probe() {
    var lf = new LOGFONT(); GetObjectW(GetStockObject(17), Marshal.SizeOf(typeof(LOGFONT)), ref lf);
    IntPtr dc = GetDC(IntPtr.Zero);
    return "awareness=" + GetAwarenessFromDpiAwarenessContext(GetThreadDpiAwarenessContext()) + " DEFAULT_GUI_FONT lfHeight=" + lf.lfHeight + " face=" + lf.lfFaceName + " screenDC LOGPIXELSY=" + GetDeviceCaps(dc, 90);
  }
}
"@
Add-Type -TypeDefinition $src
Add-Type -AssemblyName System.Drawing
foreach ($ctx in @(-1, -2, -4)) {
  $old = [D]::SetThreadDpiAwarenessContext([IntPtr]$ctx)
  $f = [System.Drawing.SystemFonts]::DefaultFont
  Write-Output ("ctx " + $ctx + ": " + [D]::Probe() + " -> SystemFonts.DefaultFont = " + $f.Name + " " + $f.SizeInPoints + "pt")
}
