/* ========================================================================================================
 * FILE: DialogTheme.cs
 * NAMESPACE: mbiXaddin.Infrastructure.UI
 * --------------------------------------------------------------------------------------------------------
 * SINGLE SOURCE OF TRUTH for the add-in's dialog design system.
 *
 * Every custom dialog (ModernDialog, LicenseActivationDialog, …) draws its colors, fonts, DPI scaling,
 * rounded geometry and window chrome from HERE — so the whole system shares one look. Change a token
 * once and every dialog follows. Do NOT re-declare these values inside individual dialogs.
 *
 * Contents:
 *   - DPI:       Scale(px)                     (computed once per process)
 *   - Colors:    surfaces, text, borders, brand accents, close-button
 *   - Geometry:  RoundRect(), Lighten(), Clamp()
 *   - Chrome:    ApplyRoundedCorners(handle)   (DWM rounded corners + drop shadow)
 * ======================================================================================================== */

using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace mbiXaddin.Infrastructure.UI
{
    /// <summary>Design tokens and low-level drawing primitives shared by all custom dialogs.</summary>
    public static class DialogTheme
    {
        // ════════════════════════════════════════════════════════════
        // DPI  (factor computed once — safe before any handle exists)
        // ════════════════════════════════════════════════════════════

        private static float _dpiScale = 0f;

        public static int Scale(int px)
        {
            if (_dpiScale == 0f)
            {
                using (var g = Graphics.FromHwnd(IntPtr.Zero))
                    _dpiScale = g.DpiX / 96f;
            }
            return (int)Math.Round(px * _dpiScale);
        }

        // ════════════════════════════════════════════════════════════
        // COLORS  (light theme — matches Office 365 / Win 11)
        // ════════════════════════════════════════════════════════════

        // ── Surfaces ──
        public static readonly Color Surface = Color.White;
        public static readonly Color FooterSurface = Color.FromArgb(250, 250, 250);
        public static readonly Color HairLine = Color.FromArgb(236, 236, 236);
        public static readonly Color WindowBorder = Color.FromArgb(216, 216, 216);

        // ── Text ──
        public static readonly Color Body = Color.FromArgb(50, 50, 50);
        public static readonly Color Label = Color.FromArgb(90, 90, 90);
        public static readonly Color TextMuted = Color.FromArgb(120, 120, 120);

        // ── Fields ──
        public static readonly Color FieldBorder = Color.FromArgb(207, 207, 207);
        public static readonly Color FieldFill = Color.FromArgb(247, 247, 247);    // recessed field, distinct from white dialog
        public static readonly Color SelectionBg = Color.FromArgb(215, 236, 226);  // green highlight (list hover/selection)
        public static readonly Color RowSeparator = Color.FromArgb(238, 238, 238); // hairline between list rows

        // ════════════════════════════════════════════════════════════
        // TYPE SCALE
        // ════════════════════════════════════════════════════════════
        //
        // This file called itself the single source of truth for the design system while owning no
        // typography, so every dialog picked its own sizes: body text existed at 9f, 9.5f and 10f, and
        // titles at 11f, 13f and 13.5f Semibold — differences too small to read as intent and too large
        // to be accidental. Typography is most of what makes an interface look current or dated, so the
        // scale belongs here with the colours. The values below are the ones already dominant in the
        // codebase, promoted rather than invented.
        //
        // Point sizes are NOT passed through Scale(). GDI+ measures fonts in points, which Windows
        // already resolves against the display DPI; scaling them here would apply DPI twice.
        //
        // Each method returns a NEW Font that the CALLER OWNS AND MUST DISPOSE. Shared static Font
        // instances were rejected deliberately: WinForms does not dispose a Font assigned to
        // Control.Font, so the existing controls all dispose their own — and one caller disposing a
        // shared instance would corrupt every other dialog.

        private const string UiFamily = "Segoe UI";
        private const string UiSemibold = "Segoe UI Semibold";

        /// <summary>Panel or dialog heading. Semibold carries the weight — do not add FontStyle.Bold on top.</summary>
        public static Font FontTitle() => new Font(UiSemibold, 13.5f, FontStyle.Regular);

        /// <summary>Default reading text.</summary>
        public static Font FontBody() => new Font(UiFamily, 9.5f, FontStyle.Regular);

        /// <summary>Body text that carries weight — a value beside its label, or the one actionable sentence.</summary>
        public static Font FontBodyStrong() => new Font(UiSemibold, 9.5f, FontStyle.Regular);

        /// <summary>Secondary text: field keys, captions, anything subordinate to body.</summary>
        public static Font FontLabel() => new Font(UiFamily, 9f, FontStyle.Regular);

        /// <summary>Small uppercase section header. Store the text already uppercased — never ToUpper() at runtime.</summary>
        public static Font FontSection() => new Font(UiFamily, 8.25f, FontStyle.Bold);

        // ── Shared control metrics (one button size across every dialog) ──
        public static int ButtonWidth => Scale(84);
        public static int ButtonHeight => Scale(28);
        public static int ButtonSpacing => Scale(8);

        // ── Secondary button ──
        public static readonly Color ButtonSecondaryBorder = Color.FromArgb(204, 204, 204);
        public static readonly Color ButtonSecondaryHover = Color.FromArgb(240, 240, 240);

        // ── Close (X) button ──
        public static readonly Color CloseGlyph = Color.FromArgb(130, 130, 130);
        public static readonly Color CloseHoverBg = Color.FromArgb(232, 60, 60);

        // ── Brand accents ──
        public static readonly Color AccentPrimary = Color.FromArgb(33, 115, 70);   // Excel Green (default/info)
        public static readonly Color AccentWarn = Color.FromArgb(240, 164, 0);   // Warning Orange
        public static readonly Color AccentError = Color.FromArgb(218, 50, 50);   // Red
        public static readonly Color AccentQuestion = Color.FromArgb(0, 120, 212);  // Blue

        /// <summary>Maps a MessageBox severity to its brand accent.</summary>
        public static Color AccentFor(MessageBoxIcon icon)
        {
            switch (icon)
            {
                case MessageBoxIcon.Error: return AccentError;
                case MessageBoxIcon.Warning: return AccentWarn;
                case MessageBoxIcon.Question: return AccentQuestion;
                case MessageBoxIcon.Information: return AccentPrimary;
                default: return AccentPrimary;
            }
        }

        // ════════════════════════════════════════════════════════════
        // GEOMETRY & COLOR MATH
        // ════════════════════════════════════════════════════════════

        /// <summary>A rounded-rectangle path. Caller owns disposal.</summary>
        public static GraphicsPath RoundRect(Rectangle rect, int radius)
        {
            var path = new GraphicsPath();
            int d = Math.Max(1, radius * 2);
            path.AddArc(rect.X, rect.Y, d, d, 180, 90);
            path.AddArc(rect.Right - d, rect.Y, d, d, 270, 90);
            path.AddArc(rect.Right - d, rect.Bottom - d, d, d, 0, 90);
            path.AddArc(rect.X, rect.Bottom - d, d, d, 90, 90);
            path.CloseFigure();
            return path;
        }

        /// <summary>Lightens (amount &gt; 0) or darkens (amount &lt; 0) a color.</summary>
        public static Color Lighten(Color c, float amount)
        {
            int r = (int)(c.R + (amount > 0 ? (255 - c.R) : c.R) * amount);
            int g = (int)(c.G + (amount > 0 ? (255 - c.G) : c.G) * amount);
            int b = (int)(c.B + (amount > 0 ? (255 - c.B) : c.B) * amount);
            return Color.FromArgb(Clamp(r, 0, 255), Clamp(g, 0, 255), Clamp(b, 0, 255));
        }

        public static int Clamp(int val, int min, int max) => val < min ? min : val > max ? max : val;

        // ════════════════════════════════════════════════════════════
        // WINDOW CHROME  (DWM rounded corners + drop shadow)
        // ════════════════════════════════════════════════════════════

        /// <summary>
        /// Extends the DWM frame into the client area (drop shadow) and requests small rounded corners.
        /// Best-effort: older Windows silently ignores unsupported attributes. Call from OnHandleCreated.
        /// </summary>
        public static void ApplyRoundedCorners(IntPtr handle)
        {
            try
            {
                var margins = new MARGINS { leftWidth = 1, rightWidth = 1, topHeight = 1, bottomHeight = 1 };
                NativeMethods.DwmExtendFrameIntoClientArea(handle, ref margins);

                int pref = 2; // DWMWCP_ROUNDSMALL
                NativeMethods.DwmSetWindowAttribute(handle, 33 /* DWMWA_WINDOW_CORNER_PREFERENCE */, ref pref, sizeof(int));
            }
            catch { /* Windows 10 and older may not support all attributes — non-critical */ }
        }

        private struct MARGINS { public int leftWidth, rightWidth, topHeight, bottomHeight; }

        // P/Invoke grouped per CA1060. Plain 'NativeMethods' (no SuppressUnmanagedCodeSecurity) keeps the
        // full runtime security check on these unmanaged entry points.
        private static class NativeMethods
        {
            [DllImport("dwmapi.dll")]
            internal static extern int DwmExtendFrameIntoClientArea(IntPtr hWnd, ref MARGINS pMarInset);

            [DllImport("dwmapi.dll")]
            internal static extern int DwmSetWindowAttribute(IntPtr hwnd, int attr, ref int attrValue, int attrSize);
        }
    }
}
