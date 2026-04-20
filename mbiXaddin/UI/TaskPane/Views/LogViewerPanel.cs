/* ========================================================================================================
 * FILE: LogViewerPanel.cs   (v3)
 * NAMESPACE: mbiXaddin.UI.TaskPane.Views
 * --------------------------------------------------------------------------------------------------------
 * Professional development-time log viewer.
 *
 * v3 CHANGES:
 *   [FIX] Cross-thread exception: removed IProgress<T>, uses Control.BeginInvoke with HandleCreated
 *         guard.  First load deferred to Shown event (not constructor).
 *   [FIX] Layout now uses TableLayoutPanel; sidebar fills full height; dock order correct.
 *   [NEW] "Table" column (replaces "Action"): extracts the 2nd [] token from the message for
 *         per-table/per-entity filtering (T_DIESEL, _SYS_DATA_SOURCES, etc.).
 *   [UI]  Fluent-aligned visual polish: cached GDI, AntiAlias + ClearTypeGridFit, Segoe UI
 *         Semibold titles, rounded pills/chips, Excel-green accent matching ModernDialog.cs.
 *   [FIX] Messages shown 1:1 from the raw log file — no transformation, no "action" parsing
 *         beyond the Table extraction used purely for filtering.
 *
 * DESIGN — SELF-CONTAINED SINGLE-FILE:
 *   All types (LogEntry, LogSession, LogParser, ViewerTheme, GdiCache, custom controls) are
 *   internal/private to this file so the whole viewer can be deleted as one unit.
 *
 * FILE REGIONS (ordered top-to-bottom):
 *   1. THEME            — centralised colours, fonts, sizes. Tweak once, affect everywhere.
 *   2. GDI HELPERS      — rounded-rect path builder, cached brush/pen painters
 *   3. MODELS           — LogEntry / LogSession / ParsedLog
 *   4. PARSER           — regex-based parser + normalisation + grouping
 *   5. CONTROL SHELL    — root layout
 *   6. TOP BAR          — file picker + buttons
 *   7. STATS BAR        — count pills
 *   8. FILTERS BAR      — level checkboxes + source/table dropdowns + search + group
 *   9. SIDEBAR          — session list
 *  10. LIST             — owner-draw rows
 *  11. DETAIL           — bottom textbox with copy buttons
 *  12. LIFECYCLE        — Load, Shown, Refresh, ApplyFilter
 *  13. EXPORT
 *  14. LAUNCHER         — static ShowWindow()
 *
 * LAUNCH:
 *     LogViewerPanel.ShowWindow();
 * ======================================================================================================== */

using mbiXaddin.Core;
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Text;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace mbiXaddin.UI.TaskPane.Views
{
    // ════════════════════════════════════════════════════════════════════════════
    #region 1. THEME
    // ════════════════════════════════════════════════════════════════════════════
    //  All visual tokens live here. To retheme the viewer, edit this region only.
    //  Palette intentionally matches ModernDialog.cs so the two feel like one product.

    internal static class ViewerTheme
    {
        // ── Surfaces ──
        public static readonly Color Background = Color.White;
        public static readonly Color SurfaceAlt = Color.FromArgb(250, 250, 250);
        public static readonly Color SidebarBg = Color.FromArgb(245, 245, 245);
        public static readonly Color SidebarHover = Color.FromArgb(234, 234, 234);
        public static readonly Color Border = Color.FromArgb(225, 225, 225);
        public static readonly Color BorderStrong = Color.FromArgb(200, 200, 200);

        // ── Text ──
        public static readonly Color Text = Color.FromArgb(32, 32, 32);
        public static readonly Color TextMuted = Color.FromArgb(105, 105, 105);
        public static readonly Color TextFaint = Color.FromArgb(150, 150, 150);

        // ── Accents (match ModernDialog) ──
        public static readonly Color AccentExcelGreen = Color.FromArgb(33, 115, 70);    // #217346
        public static readonly Color AccentSelection = Color.FromArgb(230, 242, 237);  // green tint

        // ── Levels ──
        public static readonly Color LvlError = Color.FromArgb(218, 50, 50);     // #DA3232
        public static readonly Color LvlWarn = Color.FromArgb(240, 164, 0);     // #F0A400
        public static readonly Color LvlInfo = Color.FromArgb(0, 120, 212);     // #0078D4
        public static readonly Color LvlDebug = Color.FromArgb(117, 117, 117);   // #757575

        // Row tints (very subtle)
        public static readonly Color RowErrorBg = Color.FromArgb(253, 240, 240);
        public static readonly Color RowWarnBg = Color.FromArgb(255, 249, 231);
        public static readonly Color RowSelected = Color.FromArgb(220, 236, 230);
        public static readonly Color RowZebra = Color.FromArgb(252, 252, 252);
        public static readonly Color RowSeparator = Color.FromArgb(239, 239, 239);

        // ── Typography ──
        public static Font TitleFont() => new Font("Segoe UI Semibold", 13.5f, FontStyle.Bold);
        public static Font StatsFont() => new Font("Segoe UI Semibold", 11f, FontStyle.Bold);
        public static Font LabelFont() => new Font("Segoe UI", 9f);
        public static Font LabelSmallFont() => new Font("Segoe UI", 8.5f);
        public static Font LabelBoldFont() => new Font("Segoe UI Semibold", 9f, FontStyle.Bold);
        public static Font LabelSmallBoldFont() => new Font("Segoe UI Semibold", 8.5f, FontStyle.Bold);
        public static Font MonoFont() => new Font("Consolas", 9f);
        public static Font MonoSmallFont() => new Font("Consolas", 8.5f);

        // ── Measurements ──
        public const int TopBarHeight = 48;
        public const int StatsBarHeight = 60;
        public const int FiltersBarHeight = 82;
        public const int StatusBarHeight = 26;
        public const int DetailHeight = 140;
        public const int SidebarWidth = 230;
        public const int RowHeight = 24;
        public const int SessionItemHeight = 58;
    }

    #endregion

    // ════════════════════════════════════════════════════════════════════════════
    #region 2. GDI HELPERS
    // ════════════════════════════════════════════════════════════════════════════

    internal static class GdiHelpers
    {
        public static GraphicsPath RoundRect(Rectangle r, int radius)
        {
            var path = new GraphicsPath();
            if (radius <= 0) { path.AddRectangle(r); return path; }
            int d = Math.Min(radius * 2, Math.Min(r.Width, r.Height));
            path.AddArc(r.X, r.Y, d, d, 180, 90);
            path.AddArc(r.Right - d, r.Y, d, d, 270, 90);
            path.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90);
            path.AddArc(r.X, r.Bottom - d, d, d, 90, 90);
            path.CloseFigure();
            return path;
        }

        public static void EnableHighQualityText(Graphics g)
        {
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.TextRenderingHint = TextRenderingHint.ClearTypeGridFit;
        }

        public static void FillRoundedRect(Graphics g, Rectangle r, int radius, Color fill)
        {
            using (var path = RoundRect(r, radius))
            using (var b = new SolidBrush(fill))
                g.FillPath(b, path);
        }

        public static void DrawRoundedRect(Graphics g, Rectangle r, int radius, Color border, float width = 1f)
        {
            using (var path = RoundRect(r, radius))
            using (var p = new Pen(border, width))
                g.DrawPath(p, path);
        }

        /// <summary>A colour-tinted badge with readable contrast.</summary>
        public static void DrawPill(Graphics g, Rectangle r, string text, Color accent, Font font,
            ContentAlignment align = ContentAlignment.MiddleCenter)
        {
            using (var bg = new SolidBrush(Color.FromArgb(28, accent.R, accent.G, accent.B)))
            using (var path = RoundRect(r, 4))
                g.FillPath(bg, path);

            var flags = TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis;
            switch (align)
            {
                case ContentAlignment.MiddleLeft: flags |= TextFormatFlags.Left; break;
                case ContentAlignment.MiddleRight: flags |= TextFormatFlags.Right; break;
                default: flags |= TextFormatFlags.HorizontalCenter; break;
            }
            TextRenderer.DrawText(g, text, font, r, accent, flags);
        }

        public static void DrawChip(Graphics g, Rectangle r, string text, Color bgColor, Color fgColor, Font font)
        {
            using (var bg = new SolidBrush(bgColor))
            using (var path = RoundRect(r, 3))
                g.FillPath(bg, path);

            TextRenderer.DrawText(g, text, font, r, fgColor,
                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis);
        }

        public static void DrawBottomBorder(Graphics g, Rectangle r, Color color)
        {
            using (var pen = new Pen(color))
                g.DrawLine(pen, r.Left, r.Bottom - 1, r.Right, r.Bottom - 1);
        }

        public static void DrawTopBorder(Graphics g, Rectangle r, Color color)
        {
            using (var pen = new Pen(color))
                g.DrawLine(pen, r.Left, 0, r.Right, 0);
        }

        public static void DrawRightBorder(Graphics g, Rectangle r, Color color)
        {
            using (var pen = new Pen(color))
                g.DrawLine(pen, r.Right - 1, 0, r.Right - 1, r.Bottom);
        }
    }

    #endregion

    // ════════════════════════════════════════════════════════════════════════════
    #region 3. MODELS
    // ════════════════════════════════════════════════════════════════════════════

    internal sealed class LogEntry
    {
        public DateTime Timestamp;
        public string Level;       // ERROR / WARN / INFO / DEBUG / TRACE
        public string Source;      // First [] after level  (e.g. MetaOrch)
        public string Table;       // Second [] in message, if any  (e.g. _SYS_DATA_SOURCES)
        public string Message;     // Full message body (unchanged)
        public string RawLine;     // Original raw line (for Copy / Detail view)
        public int LineNumber;
        public int SessionIndex;

        public int Count = 1;
        public List<LogEntry> Duplicates;
        public string GroupKey;
    }

    internal sealed class LogSession
    {
        public int Index;
        public DateTime StartTime;
        public DateTime? EndTime;
        public int ErrorCount, WarnCount, InfoCount, DebugCount;

        public string DurationText
        {
            get
            {
                if (EndTime == null) return "";
                var d = EndTime.Value - StartTime;
                if (d.TotalSeconds < 60) return d.Seconds + "s";
                if (d.TotalMinutes < 60) return $"{(int)d.TotalMinutes}m {d.Seconds}s";
                return $"{(int)d.TotalHours}h {d.Minutes}m";
            }
        }
    }

    internal sealed class ParsedLog
    {
        public string FilePath;
        public List<LogEntry> AllEntries = new List<LogEntry>();
        public List<LogSession> Sessions = new List<LogSession>();
        public HashSet<string> Sources = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        public HashSet<string> Tables = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        public int ErrorCount, WarnCount, InfoCount, DebugCount;
    }

    #endregion

    // ════════════════════════════════════════════════════════════════════════════
    #region 4. PARSER
    // ════════════════════════════════════════════════════════════════════════════

    internal static class LogParser
    {
        // [08:22:41.941] [WARN ] [MetaOrch] rest-of-message...
        private static readonly Regex LineRegex = new Regex(
            @"^\[(?<time>\d{2}:\d{2}:\d{2}\.\d{3})\]\s+\[(?<level>\w+)\s*\]\s+\[(?<source>[^\]]+)\]\s*(?<msg>.*)$",
            RegexOptions.Compiled);

        // ═══════════════════════════════════════════════════════════════════
        // "TABLE" EXTRACTION  —  ζ2 smart logic
        // ─────────────────────────────────────────────────────────────────────
        // A log line's "Table" is the entity/source it's talking about. We look in
        // three places, in order of preference:
        //
        //   1. If the MESSAGE starts with "[X]" and X looks like a table name
        //        (T_XXX or _SYS_XXX) → that X is the Table.
        //   2. Otherwise, if the MESSAGE contains T_XXX or _SYS_XXX anywhere
        //        (often inside quotes like "Entity 'T_DIESEL' has no..."),
        //        that identifier is the Table.
        //   3. Otherwise, if the SOURCE column itself is T_XXX, _SYS_XXX, or
        //        SRC_XXX, use it as the Table.
        //
        // Ignored: bracket tokens that are markers / categories, not tables:
        //   [PROFILE] [NEW TABLE] [ERR_NULL] [ERR_REF] [GHOST] [SKIP:Unchanged] [SyncReport]
        //
        // This makes the Table dropdown useful for drilling into one sync-able
        // entity at a time.
        // ═══════════════════════════════════════════════════════════════════

        // Bracket at the very start of the message, e.g. "[_SYS_DATA_SOURCES] Row..."
        private static readonly Regex LeadingBracketRegex = new Regex(
            @"^\[(?<tok>[^\]\s]+)\]",
            RegexOptions.Compiled);

        // T_* or _SYS_* identifier anywhere in the message (table-looking names)
        private static readonly Regex TableIdInMessageRegex = new Regex(
            @"\b(?<tok>(?:T_[A-Z0-9_]{2,}|_SYS_[A-Z0-9_]{2,}))\b",
            RegexOptions.Compiled | RegexOptions.IgnoreCase);

        // Source column that looks table-ish: T_*, _SYS_*, SRC_*
        private static readonly Regex TableIdInSourceRegex = new Regex(
            @"^(?:T_[A-Z0-9_]{2,}|_SYS_[A-Z0-9_]{2,}|SRC_[A-Za-z0-9_]{2,})$",
            RegexOptions.Compiled | RegexOptions.IgnoreCase);

        // Tokens in brackets that are MARKERS, not tables — ignored by rule #1
        private static readonly HashSet<string> NonTableMarkers = new HashSet<string>(
            StringComparer.OrdinalIgnoreCase)
        {
            "PROFILE", "NEW TABLE", "ERR_NULL", "ERR_REF", "GHOST",
            "SyncReport", "SKIP:Unchanged", "SKIP", "WARN", "WARNING",
            "ERROR", "INFO", "DEBUG",
        };

        /// <summary>
        /// Smart "Table" detection per the rules above. Returns "" when no table
        /// is identifiable (e.g. startup log lines, general info messages).
        /// </summary>
        private static string ExtractTable(string msg, string source)
        {
            // Rule 1 — leading [TOKEN] that looks like a table name
            if (!string.IsNullOrEmpty(msg))
            {
                var lead = LeadingBracketRegex.Match(msg);
                if (lead.Success)
                {
                    string tok = lead.Groups["tok"].Value;
                    if (!NonTableMarkers.Contains(tok) && LooksLikeTableName(tok))
                        return tok;
                }
            }

            // Rule 2 — T_* or _SYS_* mentioned anywhere in the message
            if (!string.IsNullOrEmpty(msg))
            {
                var inMsg = TableIdInMessageRegex.Match(msg);
                if (inMsg.Success)
                    return inMsg.Groups["tok"].Value;
            }

            // Rule 3 — Source is a table/source identifier
            if (!string.IsNullOrEmpty(source) && TableIdInSourceRegex.IsMatch(source))
                return source;

            return string.Empty;
        }

        /// <summary>
        /// Conservative test: starts with T_ or _SYS_ (case-insensitive).
        /// </summary>
        private static bool LooksLikeTableName(string tok)
        {
            if (string.IsNullOrEmpty(tok)) return false;
            if (tok.StartsWith("T_", StringComparison.OrdinalIgnoreCase)) return true;
            if (tok.StartsWith("_SYS_", StringComparison.OrdinalIgnoreCase)) return true;
            return false;
        }

        // Exact boundary marker (γ1) — note the surrounding ">>>" and trailing "<<<"
        private const string SessionBoundaryMarker = ">>> Core Orchestration: Starting <<<";

        public static ParsedLog Parse(string filePath)
        {
            var result = new ParsedLog { FilePath = filePath };
            if (string.IsNullOrEmpty(filePath) || !File.Exists(filePath)) return result;

            string[] lines;
            try
            {
                using (var fs = new FileStream(filePath, FileMode.Open, FileAccess.Read, FileShare.ReadWrite))
                using (var sr = new StreamReader(fs, Encoding.UTF8))
                    lines = sr.ReadToEnd().Split(new[] { "\r\n", "\n" }, StringSplitOptions.None);
            }
            catch { return result; }

            LogSession current = null;
            int sessionCounter = 0;

            for (int i = 0; i < lines.Length; i++)
            {
                string line = lines[i];
                if (string.IsNullOrWhiteSpace(line)) continue;

                var m = LineRegex.Match(line);
                if (!m.Success) continue;

                if (!TryParseTime(m.Groups["time"].Value, out var ts)) continue;

                string level = m.Groups["level"].Value.Trim().ToUpperInvariant();
                string source = m.Groups["source"].Value.Trim();
                string msg = m.Groups["msg"].Value.Trim();

                // Session boundary — exact match
                if (msg.IndexOf(SessionBoundaryMarker, StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    sessionCounter++;
                    current = new LogSession { Index = sessionCounter, StartTime = ts };
                    result.Sessions.Add(current);
                }
                else if (current == null)
                {
                    sessionCounter = 1;
                    current = new LogSession { Index = 1, StartTime = ts };
                    result.Sessions.Add(current);
                }

                // Smart table extraction (ζ2) — see ExtractTable() comments above
                string table = ExtractTable(msg, source);
                if (!string.IsNullOrEmpty(table)) result.Tables.Add(table);

                var entry = new LogEntry
                {
                    Timestamp = ts,
                    Level = level,
                    Source = source,
                    Table = table,
                    Message = msg,
                    RawLine = line,
                    LineNumber = i + 1,
                    SessionIndex = current.Index
                };

                result.AllEntries.Add(entry);
                result.Sources.Add(source);

                switch (level)
                {
                    case "ERROR":
                    case "FATAL":
                    case "CRITICAL":
                        result.ErrorCount++; current.ErrorCount++; break;
                    case "WARN":
                    case "WARNING":
                        result.WarnCount++; current.WarnCount++; break;
                    case "INFO":
                        result.InfoCount++; current.InfoCount++; break;
                    case "DEBUG":
                    case "TRACE":
                        result.DebugCount++; current.DebugCount++; break;
                }
            }

            // End time of each session = start of next, or last entry time
            for (int i = 0; i < result.Sessions.Count - 1; i++)
                result.Sessions[i].EndTime = result.Sessions[i + 1].StartTime;
            if (result.Sessions.Count > 0 && result.AllEntries.Count > 0)
            {
                var last = result.Sessions[result.Sessions.Count - 1];
                if (last.EndTime == null)
                    last.EndTime = result.AllEntries[result.AllEntries.Count - 1].Timestamp;
            }

            return result;
        }

        private static bool TryParseTime(string raw, out DateTime ts)
        {
            if (TimeSpan.TryParse(raw, out var span))
            {
                ts = DateTime.Today.Add(span);
                return true;
            }
            ts = default(DateTime);
            return false;
        }

        // ── Grouping ────────────────────────────────────────────────────────────
        private static readonly Regex NormQuoted = new Regex(@"'[^']*'", RegexOptions.Compiled);
        private static readonly Regex NormDQuoted = new Regex("\"[^\"]*\"", RegexOptions.Compiled);
        private static readonly Regex NormNumbers = new Regex(@"\b\d+\.?\d*\b", RegexOptions.Compiled);
        private static readonly Regex NormGuid = new Regex(
            @"[0-9a-f]{8}-[0-9a-f]{4}-[0-9a-f]{4}-[0-9a-f]{4}-[0-9a-f]{12}",
            RegexOptions.Compiled | RegexOptions.IgnoreCase);
        private static readonly Regex NormSlashIds = new Regex(
            @"\b[A-Za-z_][A-Za-z0-9_]+\/[A-Za-z_][A-Za-z0-9_]+\b",
            RegexOptions.Compiled);

        public static string NormalizeMessage(string msg)
        {
            if (string.IsNullOrEmpty(msg)) return string.Empty;
            string n = msg;
            n = NormGuid.Replace(n, "{*}");
            n = NormSlashIds.Replace(n, "{*}");
            n = NormQuoted.Replace(n, "{*}");
            n = NormDQuoted.Replace(n, "{*}");
            n = NormNumbers.Replace(n, "#");
            return n;
        }

        public static List<LogEntry> GroupSimilar(IEnumerable<LogEntry> entries)
        {
            var groups = new Dictionary<string, LogEntry>(StringComparer.Ordinal);
            var ordered = new List<LogEntry>();
            foreach (var e in entries)
            {
                string key = e.Level + "|" + e.Source + "|" + NormalizeMessage(e.Message);
                if (groups.TryGetValue(key, out var rep))
                {
                    rep.Count++;
                    if (rep.Duplicates == null) rep.Duplicates = new List<LogEntry>();
                    rep.Duplicates.Add(e);
                }
                else
                {
                    var clone = new LogEntry
                    {
                        Timestamp = e.Timestamp,
                        Level = e.Level,
                        Source = e.Source,
                        Table = e.Table,
                        Message = e.Message,
                        RawLine = e.RawLine,
                        LineNumber = e.LineNumber,
                        SessionIndex = e.SessionIndex,
                        GroupKey = key,
                        Count = 1
                    };
                    groups[key] = clone;
                    ordered.Add(clone);
                }
            }
            return ordered;
        }
    }

    #endregion

    // ════════════════════════════════════════════════════════════════════════════
    #region 5. CONTROL SHELL
    // ════════════════════════════════════════════════════════════════════════════

    public sealed class LogViewerPanel : UserControl
    {
        // ── UI handles ──
        private ComboBox _cmbFile;
        private Button _btnOpenFolder, _btnRefresh, _btnExport, _btnPipeline;

        // Stats
        private Label _statTotal, _statFile;
        private Label _statErrCount, _statWarnCount, _statInfoCount, _statDebugCount;

        // Filters
        private CheckBox _chkError, _chkWarn, _chkInfo, _chkDebug;
        private ComboBox _cmbSource, _cmbTable;
        private TextBox _txtSearch;
        private CheckBox _chkGroup;

        // Main
        private SessionSidebar _sidebar;
        private ListView _list;
        private TextBox _txtDetail;
        private Button _btnCopy, _btnCopySimilar;
        private Label _lblStatus;

        // State
        private ParsedLog _parsed;
        private LogSession _selectedSession;
        private bool _suppressFilterEvent;
        private bool _firstLoadDone;
        private List<LogEntry> _currentView = new List<LogEntry>();

        public LogViewerPanel()
        {
            Dock = DockStyle.Fill;
            BackColor = ViewerTheme.Background;
            Font = ViewerTheme.LabelFont();
            DoubleBuffered = true;

            BuildLayout();

            // First load deferred to Shown event to guarantee HandleCreated
            Load += (s, e) =>
            {
                PopulateFileList();
                if (_cmbFile.Items.Count == 0)
                    _lblStatus.Text = "No log files found in " + Paths.LogsDir;
            };
            // Trigger parsing after the form is visible — handle is guaranteed created here.
            VisibleChanged += OnVisibleChangedFirstLoad;
        }

        // First-show load — fires exactly once, on the UI thread, after HandleCreated
        private void OnVisibleChangedFirstLoad(object sender, EventArgs e)
        {
            if (_firstLoadDone || !Visible || !IsHandleCreated) return;
            _firstLoadDone = true;
            if (_cmbFile.Items.Count > 0 && _cmbFile.SelectedIndex < 0)
                _cmbFile.SelectedIndex = 0;
            else if (_cmbFile.Items.Count > 0)
                LoadSelectedFileAsync();
        }

        // ════════════════════════════════════════════════════════════════════════
        //  LAYOUT — the entire control is built with a top-level TableLayoutPanel.
        //  Row order (outer):   TopBar | StatsBar | FiltersBar | CenterRow | StatusBar
        //  CenterRow is a second TLP with columns: Sidebar | (List + Detail)
        // ════════════════════════════════════════════════════════════════════════
        private void BuildLayout()
        {
            var outer = new TableLayoutPanel
            {
                Dock = DockStyle.Fill,
                ColumnCount = 1,
                RowCount = 5,
                BackColor = ViewerTheme.Background
            };
            outer.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100f));
            outer.RowStyles.Add(new RowStyle(SizeType.Absolute, ViewerTheme.TopBarHeight));
            outer.RowStyles.Add(new RowStyle(SizeType.Absolute, ViewerTheme.StatsBarHeight));
            outer.RowStyles.Add(new RowStyle(SizeType.Absolute, ViewerTheme.FiltersBarHeight));
            outer.RowStyles.Add(new RowStyle(SizeType.Percent, 100f));
            outer.RowStyles.Add(new RowStyle(SizeType.Absolute, ViewerTheme.StatusBarHeight));

            outer.Controls.Add(BuildTopBar(), 0, 0);
            outer.Controls.Add(BuildStatsBar(), 0, 1);
            outer.Controls.Add(BuildFiltersBar(), 0, 2);
            outer.Controls.Add(BuildCenterRow(), 0, 3);
            outer.Controls.Add(BuildStatusBar(), 0, 4);

            Controls.Add(outer);
        }

        #endregion

        // ════════════════════════════════════════════════════════════════════════
        #region 6. TOP BAR
        // ════════════════════════════════════════════════════════════════════════
        private Panel BuildTopBar()
        {
            var bar = new Panel { Dock = DockStyle.Fill, BackColor = ViewerTheme.Background };
            bar.Paint += (s, e) => GdiHelpers.DrawBottomBorder(e.Graphics, bar.ClientRectangle, ViewerTheme.Border);

            var lblFile = new Label
            {
                Text = "File",
                AutoSize = true,
                Location = new Point(16, 16),
                ForeColor = ViewerTheme.TextMuted,
                Font = ViewerTheme.LabelBoldFont(),
                BackColor = Color.Transparent
            };

            _cmbFile = new ComboBox
            {
                Location = new Point(48, 13),
                Width = 260,
                DropDownStyle = ComboBoxStyle.DropDownList,
                Font = ViewerTheme.LabelFont(),
                FlatStyle = FlatStyle.System
            };
            _cmbFile.SelectedIndexChanged += (s, e) => LoadSelectedFileAsync();

            _btnOpenFolder = MakeButton("Open Folder", 316, 11, 110);
            _btnOpenFolder.Click += (s, e) => OpenLogsFolder();

            _btnRefresh = MakeButton("Refresh", 432, 11, 80);
            _btnRefresh.Click += (s, e) => LoadSelectedFileAsync();

            _btnExport = MakeButton("Export…", 518, 11, 90);
            _btnExport.Click += (s, e) => ExportCurrentView();

            // Opens the separate PipelineLogViewer window (reads _SYS_PIPELINE_LOG from DB).
            // Independent file, independent window — the two viewers can be open side by side.
            _btnPipeline = MakeButton("Pipeline Logs…", 614, 11, 130);
            _btnPipeline.Click += (s, e) =>
            {
                try { PipelineLogViewer.ShowWindow(); }
                catch (Exception ex)
                {
                    MessageBox.Show("Cannot open Pipeline Log Viewer:\n" + ex.Message,
                        "Pipeline Logs", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                }
            };

            bar.Controls.Add(lblFile);
            bar.Controls.Add(_cmbFile);
            bar.Controls.Add(_btnOpenFolder);
            bar.Controls.Add(_btnRefresh);
            bar.Controls.Add(_btnExport);
            bar.Controls.Add(_btnPipeline);
            return bar;
        }

        private static Button MakeButton(string text, int x, int y, int width)
        {
            return new Button
            {
                Text = text,
                Location = new Point(x, y),
                Width = width,
                Height = 26,
                FlatStyle = FlatStyle.System,
                Font = ViewerTheme.LabelFont()
            };
        }
        #endregion

        // ════════════════════════════════════════════════════════════════════════
        #region 7. STATS BAR
        // ════════════════════════════════════════════════════════════════════════
        private Panel BuildStatsBar()
        {
            var bar = new Panel { Dock = DockStyle.Fill, BackColor = ViewerTheme.Background };
            bar.Paint += (s, e) => GdiHelpers.DrawBottomBorder(e.Graphics, bar.ClientRectangle, ViewerTheme.Border);

            _statFile = new Label
            {
                Text = "",
                AutoSize = true,
                Location = new Point(16, 8),
                ForeColor = ViewerTheme.TextMuted,
                Font = ViewerTheme.LabelSmallFont(),
                BackColor = Color.Transparent
            };

            _statTotal = new Label
            {
                Text = "—",
                AutoSize = true,
                Location = new Point(16, 26),
                ForeColor = ViewerTheme.Text,
                Font = ViewerTheme.StatsFont(),
                BackColor = Color.Transparent
            };

            int x = 260;
            _statErrCount = AddStatsPill(bar, "ERROR", ViewerTheme.LvlError, ref x);
            _statWarnCount = AddStatsPill(bar, "WARN", ViewerTheme.LvlWarn, ref x);
            _statInfoCount = AddStatsPill(bar, "INFO", ViewerTheme.LvlInfo, ref x);
            _statDebugCount = AddStatsPill(bar, "DEBUG", ViewerTheme.LvlDebug, ref x);

            bar.Controls.Add(_statFile);
            bar.Controls.Add(_statTotal);
            return bar;
        }

        private Label AddStatsPill(Panel parent, string label, Color color, ref int x)
        {
            var pill = new Panel
            {
                Location = new Point(x, 16),
                Size = new Size(136, 30),
                BackColor = Color.Transparent
            };

            var countLbl = new Label
            {
                Text = "0",
                AutoSize = false,
                Size = new Size(52, 22),
                Location = new Point(72, 4),
                ForeColor = color,
                Font = ViewerTheme.StatsFont(),
                BackColor = Color.Transparent,
                TextAlign = ContentAlignment.MiddleLeft
            };

            pill.Paint += (s, e) =>
            {
                GdiHelpers.EnableHighQualityText(e.Graphics);
                var r = new Rectangle(0, 0, pill.Width - 1, pill.Height - 1);
                GdiHelpers.FillRoundedRect(e.Graphics, r, 4,
                    Color.FromArgb(22, color.R, color.G, color.B));

                // tiny coloured square to mimic the ModernDialog icon feel
                using (var b = new SolidBrush(color))
                    e.Graphics.FillRectangle(b, 10, 11, 8, 8);

                TextRenderer.DrawText(e.Graphics, label, ViewerTheme.LabelSmallBoldFont(),
                    new Rectangle(24, 0, 48, pill.Height), color,
                    TextFormatFlags.VerticalCenter | TextFormatFlags.Left);
            };

            pill.Controls.Add(countLbl);
            parent.Controls.Add(pill);
            x += 144;
            return countLbl;
        }
        #endregion

        // ════════════════════════════════════════════════════════════════════════
        #region 8. FILTERS BAR
        // ════════════════════════════════════════════════════════════════════════
        private Panel BuildFiltersBar()
        {
            var bar = new Panel { Dock = DockStyle.Fill, BackColor = ViewerTheme.Background };
            bar.Paint += (s, e) => GdiHelpers.DrawBottomBorder(e.Graphics, bar.ClientRectangle, ViewerTheme.Border);

            // Row 1: level toggles
            _chkError = MakeLevelCheckBox("ERROR", ViewerTheme.LvlError, 16, 10);
            _chkWarn = MakeLevelCheckBox("WARN", ViewerTheme.LvlWarn, 108, 10);
            _chkInfo = MakeLevelCheckBox("INFO", ViewerTheme.LvlInfo, 188, 10);
            _chkDebug = MakeLevelCheckBox("DEBUG", ViewerTheme.LvlDebug, 268, 10);
            _chkDebug.Checked = false;

            _chkGroup = new CheckBox
            {
                Text = "Group similar",
                Location = new Point(380, 12),
                AutoSize = true,
                Checked = true,
                ForeColor = ViewerTheme.Text,
                Font = ViewerTheme.LabelFont(),
                BackColor = Color.Transparent
            };
            _chkGroup.CheckedChanged += (s, e) => ApplyFilter();

            foreach (var c in new[] { _chkError, _chkWarn, _chkInfo, _chkDebug })
                c.CheckedChanged += (s, e) => ApplyFilter();

            // Row 2: dropdowns + search
            int row2Y = 46;
            var lblSrc = MakeMutedLabel("Source", 16, row2Y + 3);
            _cmbSource = MakeFilterCombo(64, row2Y, 160);
            _cmbSource.SelectedIndexChanged += (s, e) => ApplyFilter();

            var lblTbl = MakeMutedLabel("Table", 240, row2Y + 3);
            _cmbTable = MakeFilterCombo(284, row2Y, 170);
            _cmbTable.SelectedIndexChanged += (s, e) => ApplyFilter();

            var lblSrch = MakeMutedLabel("Search", 472, row2Y + 3);
            _txtSearch = new TextBox
            {
                Location = new Point(520, row2Y),
                Width = 280,
                Font = ViewerTheme.LabelFont()
            };
            _txtSearch.TextChanged += (s, e) => ApplyFilter();

            bar.Controls.AddRange(new Control[]
            {
                _chkError, _chkWarn, _chkInfo, _chkDebug, _chkGroup,
                lblSrc, _cmbSource, lblTbl, _cmbTable, lblSrch, _txtSearch
            });
            return bar;
        }

        private static CheckBox MakeLevelCheckBox(string text, Color color, int x, int y)
        {
            return new CheckBox
            {
                Text = text,
                Location = new Point(x, y),
                AutoSize = true,
                Checked = true,
                ForeColor = color,
                Font = ViewerTheme.LabelBoldFont(),
                BackColor = Color.Transparent
            };
        }

        private static Label MakeMutedLabel(string text, int x, int y)
        {
            return new Label
            {
                Text = text,
                AutoSize = true,
                Location = new Point(x, y),
                ForeColor = ViewerTheme.TextMuted,
                Font = ViewerTheme.LabelFont(),
                BackColor = Color.Transparent
            };
        }

        private static ComboBox MakeFilterCombo(int x, int y, int width)
        {
            return new ComboBox
            {
                Location = new Point(x, y),
                Width = width,
                DropDownStyle = ComboBoxStyle.DropDownList,
                Font = ViewerTheme.LabelFont(),
                FlatStyle = FlatStyle.System
            };
        }
        #endregion

        // ════════════════════════════════════════════════════════════════════════
        #region 9. CENTER ROW (sidebar + list + detail)
        // ════════════════════════════════════════════════════════════════════════
        private Control BuildCenterRow()
        {
            var row = new TableLayoutPanel
            {
                Dock = DockStyle.Fill,
                ColumnCount = 2,
                RowCount = 1,
                BackColor = ViewerTheme.Background,
                Margin = new Padding(0),
                Padding = new Padding(0)
            };
            row.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, ViewerTheme.SidebarWidth));
            row.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100f));
            row.RowStyles.Add(new RowStyle(SizeType.Percent, 100f));

            _sidebar = new SessionSidebar { Dock = DockStyle.Fill };
            _sidebar.SessionChanged += session =>
            {
                _selectedSession = session;
                ApplyFilter();
            };

            var rightSide = new TableLayoutPanel
            {
                Dock = DockStyle.Fill,
                ColumnCount = 1,
                RowCount = 2,
                Margin = new Padding(0),
                Padding = new Padding(0)
            };
            rightSide.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100f));
            rightSide.RowStyles.Add(new RowStyle(SizeType.Percent, 100f));
            rightSide.RowStyles.Add(new RowStyle(SizeType.Absolute, ViewerTheme.DetailHeight));

            rightSide.Controls.Add(BuildList(), 0, 0);
            rightSide.Controls.Add(BuildDetail(), 0, 1);

            row.Controls.Add(_sidebar, 0, 0);
            row.Controls.Add(rightSide, 1, 0);
            return row;
        }

        #endregion

        // ════════════════════════════════════════════════════════════════════════
        #region 10. LIST (owner-draw)
        // ════════════════════════════════════════════════════════════════════════
        private Control BuildList()
        {
            _list = new ListView
            {
                Dock = DockStyle.Fill,
                View = View.Details,
                FullRowSelect = true,
                GridLines = false,
                HideSelection = false,
                MultiSelect = false,
                Font = ViewerTheme.LabelFont(),
                OwnerDraw = true,
                BorderStyle = BorderStyle.None,
                BackColor = ViewerTheme.Background
            };
            _list.Columns.Add("Time", 76);
            _list.Columns.Add("Level", 70);
            _list.Columns.Add("Source", 130);
            _list.Columns.Add("Table", 140);
            _list.Columns.Add("Message", 620);
            _list.Columns.Add("Count", 60);

            _list.DrawColumnHeader += OnDrawColumnHeader;
            _list.DrawSubItem += OnDrawSubItem;
            _list.SelectedIndexChanged += (s, e) => OnSelectedEntryChanged();

            return _list;
        }

        private void OnDrawColumnHeader(object sender, DrawListViewColumnHeaderEventArgs e)
        {
            GdiHelpers.EnableHighQualityText(e.Graphics);
            using (var bg = new SolidBrush(ViewerTheme.SurfaceAlt))
                e.Graphics.FillRectangle(bg, e.Bounds);
            using (var pen = new Pen(ViewerTheme.Border))
                e.Graphics.DrawLine(pen, e.Bounds.Left, e.Bounds.Bottom - 1,
                    e.Bounds.Right, e.Bounds.Bottom - 1);

            var textRect = new Rectangle(e.Bounds.Left + 10, e.Bounds.Top,
                e.Bounds.Width - 12, e.Bounds.Height);
            TextRenderer.DrawText(e.Graphics, e.Header.Text, ViewerTheme.LabelSmallBoldFont(),
                textRect, ViewerTheme.TextMuted,
                TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis);
        }

        private void OnDrawSubItem(object sender, DrawListViewSubItemEventArgs e)
        {
            var entry = e.Item.Tag as LogEntry;
            if (entry == null) { e.DrawDefault = true; return; }

            bool selected = e.Item.Selected;
            Color rowBg;
            if (selected) rowBg = ViewerTheme.RowSelected;
            else if (entry.Level == "ERROR" || entry.Level == "FATAL" || entry.Level == "CRITICAL") rowBg = ViewerTheme.RowErrorBg;
            else if (entry.Level == "WARN" || entry.Level == "WARNING") rowBg = ViewerTheme.RowWarnBg;
            else rowBg = e.ItemIndex % 2 == 0 ? ViewerTheme.Background : ViewerTheme.RowZebra;

            using (var b = new SolidBrush(rowBg))
                e.Graphics.FillRectangle(b, e.Bounds);

            var g = e.Graphics;
            GdiHelpers.EnableHighQualityText(g);

            var textRect = new Rectangle(e.Bounds.Left + 8, e.Bounds.Top,
                e.Bounds.Width - 14, e.Bounds.Height);
            var flags = TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.Left;

            switch (e.ColumnIndex)
            {
                case 0: // Time
                    TextRenderer.DrawText(g, entry.Timestamp.ToString("HH:mm:ss"),
                        ViewerTheme.MonoSmallFont(), textRect, ViewerTheme.TextMuted, flags);
                    break;

                case 1: // Level pill
                    DrawLevelPill(g, e.Bounds, entry.Level);
                    break;

                case 2: // Source
                    TextRenderer.DrawText(g, entry.Source, ViewerTheme.LabelFont(),
                        textRect, ViewerTheme.Text, flags);
                    break;

                case 3: // Table chip
                    if (!string.IsNullOrEmpty(entry.Table))
                        DrawTableChip(g, e.Bounds, entry.Table);
                    break;

                case 4: // Message — shown as-is
                    TextRenderer.DrawText(g, entry.Message, ViewerTheme.LabelFont(),
                        textRect, ViewerTheme.Text, flags);
                    break;

                case 5: // Count
                    if (entry.Count > 1)
                    {
                        var cRect = new Rectangle(e.Bounds.Left + 8, e.Bounds.Top + 4,
                            e.Bounds.Width - 16, e.Bounds.Height - 8);
                        GdiHelpers.DrawChip(g, cRect, "×" + entry.Count,
                            ViewerTheme.SurfaceAlt, ViewerTheme.TextMuted,
                            ViewerTheme.LabelSmallBoldFont());
                    }
                    break;
            }

            // subtle separator
            using (var pen = new Pen(ViewerTheme.RowSeparator))
                g.DrawLine(pen, e.Bounds.Left, e.Bounds.Bottom - 1,
                    e.Bounds.Right, e.Bounds.Bottom - 1);
        }

        private static void DrawLevelPill(Graphics g, Rectangle bounds, string level)
        {
            Color color = ColorForLevel(level);
            var pillRect = new Rectangle(bounds.Left + 8, bounds.Top + 4, 56, bounds.Height - 8);
            GdiHelpers.DrawPill(g, pillRect, level.Trim(), color, ViewerTheme.LabelSmallBoldFont());
        }

        private static void DrawTableChip(Graphics g, Rectangle bounds, string table)
        {
            var size = TextRenderer.MeasureText(table, ViewerTheme.MonoSmallFont());
            int w = Math.Min(size.Width + 14, bounds.Width - 16);
            var chipRect = new Rectangle(bounds.Left + 8, bounds.Top + 4, w, bounds.Height - 8);
            GdiHelpers.DrawChip(g, chipRect, table,
                Color.FromArgb(240, 240, 240), ViewerTheme.TextMuted, ViewerTheme.MonoSmallFont());
        }

        private static Color ColorForLevel(string level)
        {
            switch (level)
            {
                case "ERROR":
                case "FATAL":
                case "CRITICAL": return ViewerTheme.LvlError;
                case "WARN":
                case "WARNING": return ViewerTheme.LvlWarn;
                case "INFO": return ViewerTheme.LvlInfo;
                default: return ViewerTheme.LvlDebug;
            }
        }
        #endregion

        // ════════════════════════════════════════════════════════════════════════
        #region 11. DETAIL
        // ════════════════════════════════════════════════════════════════════════
        private Panel BuildDetail()
        {
            var panel = new Panel
            {
                Dock = DockStyle.Fill,
                BackColor = ViewerTheme.Background,
                Padding = new Padding(12, 8, 12, 8)
            };
            panel.Paint += (s, e) => GdiHelpers.DrawTopBorder(e.Graphics, panel.ClientRectangle, ViewerTheme.Border);

            var header = new Panel { Dock = DockStyle.Top, Height = 30, BackColor = Color.Transparent };

            var lblDetail = new Label
            {
                Text = "SELECTED LINE",
                AutoSize = true,
                Location = new Point(0, 8),
                ForeColor = ViewerTheme.TextMuted,
                Font = ViewerTheme.LabelSmallBoldFont(),
                BackColor = Color.Transparent
            };

            _btnCopy = new Button
            {
                Text = "Copy",
                Location = new Point(132, 3),
                Width = 72,
                Height = 24,
                FlatStyle = FlatStyle.System,
                Font = ViewerTheme.LabelFont()
            };
            _btnCopy.Click += (s, e) => CopySelectedLine();

            _btnCopySimilar = new Button
            {
                Text = "Copy all similar",
                Location = new Point(210, 3),
                Width = 120,
                Height = 24,
                FlatStyle = FlatStyle.System,
                Font = ViewerTheme.LabelFont(),
                Enabled = false
            };
            _btnCopySimilar.Click += (s, e) => CopyAllSimilar();

            header.Controls.Add(lblDetail);
            header.Controls.Add(_btnCopy);
            header.Controls.Add(_btnCopySimilar);

            _txtDetail = new TextBox
            {
                Dock = DockStyle.Fill,
                Multiline = true,
                ReadOnly = true,
                ScrollBars = ScrollBars.Vertical,
                Font = ViewerTheme.MonoFont(),
                BackColor = Color.FromArgb(252, 252, 252),
                ForeColor = ViewerTheme.Text,
                WordWrap = true,
                BorderStyle = BorderStyle.FixedSingle
            };

            panel.Controls.Add(_txtDetail);
            panel.Controls.Add(header);
            return panel;
        }

        private Panel BuildStatusBar()
        {
            var bar = new Panel
            {
                Dock = DockStyle.Fill,
                BackColor = ViewerTheme.Background,
                Padding = new Padding(16, 4, 16, 4)
            };
            bar.Paint += (s, e) => GdiHelpers.DrawTopBorder(e.Graphics, bar.ClientRectangle, ViewerTheme.Border);

            _lblStatus = new Label
            {
                AutoSize = true,
                Location = new Point(16, 6),
                ForeColor = ViewerTheme.TextMuted,
                Font = ViewerTheme.LabelSmallFont(),
                Text = "Ready",
                BackColor = Color.Transparent
            };
            bar.Controls.Add(_lblStatus);
            return bar;
        }
        #endregion

        // ════════════════════════════════════════════════════════════════════════
        #region 12. LIFECYCLE (load, parse, filter, render)
        // ════════════════════════════════════════════════════════════════════════

        // Guaranteed-safe UI marshaling. Works before/after handle creation; no Progress<T>.
        private void InvokeOnUi(Action action)
        {
            if (!IsHandleCreated) return;
            try
            {
                if (InvokeRequired) BeginInvoke(action);
                else action();
            }
            catch (ObjectDisposedException) { /* [CLEANUP] Form was closed mid-flight. */ }
            catch (InvalidOperationException) { /* [CLEANUP] Handle destroyed between check and call. */ }
        }

        private void LoadSelectedFileAsync()
        {
            if (!(_cmbFile.SelectedItem is FileListItem item)) return;
            if (!IsHandleCreated) return; // first-load path — Shown handler will retry

            _lblStatus.Text = "Parsing " + Path.GetFileName(item.FullPath) + " …";
            _btnRefresh.Enabled = false;
            _btnExport.Enabled = false;
            _list.Items.Clear();
            _txtDetail.Clear();

            string path = item.FullPath;

            ThreadPool.QueueUserWorkItem(_ =>
            {
                ParsedLog parsed;
                try { parsed = LogParser.Parse(path); }
                catch { parsed = new ParsedLog { FilePath = path }; }

                InvokeOnUi(() => OnParsingComplete(parsed));
            });
        }

        private void OnParsingComplete(ParsedLog parsed)
        {
            _parsed = parsed;
            _btnRefresh.Enabled = true;
            _btnExport.Enabled = true;

            _statFile.Text = Path.GetFileName(parsed.FilePath ?? "");
            _statTotal.Text = $"{parsed.AllEntries.Count:N0} entries · {parsed.Sessions.Count} session(s)";
            _statErrCount.Text = parsed.ErrorCount.ToString("N0");
            _statWarnCount.Text = parsed.WarnCount.ToString("N0");
            _statInfoCount.Text = parsed.InfoCount.ToString("N0");
            _statDebugCount.Text = parsed.DebugCount.ToString("N0");

            _sidebar.SetSessions(parsed.Sessions);
            _selectedSession = _sidebar.SelectedSession;

            PopulateSourceCombo();
            PopulateTableCombo();
            ApplyFilter();

            _lblStatus.Text = "Loaded.";
        }

        private void PopulateSourceCombo()
        {
            _suppressFilterEvent = true;
            _cmbSource.Items.Clear();
            _cmbSource.Items.Add("All Sources");
            foreach (var s in _parsed.Sources.OrderBy(x => x)) _cmbSource.Items.Add(s);
            _cmbSource.SelectedIndex = 0;
            _suppressFilterEvent = false;
        }

        private void PopulateTableCombo()
        {
            _suppressFilterEvent = true;
            _cmbTable.Items.Clear();
            _cmbTable.Items.Add("All Tables");
            foreach (var t in _parsed.Tables.OrderBy(x => x)) _cmbTable.Items.Add(t);
            _cmbTable.SelectedIndex = 0;
            _suppressFilterEvent = false;
        }

        private void ApplyFilter()
        {
            if (_suppressFilterEvent || _parsed == null) return;

            IEnumerable<LogEntry> q = _parsed.AllEntries;

            if (_selectedSession != null)
                q = q.Where(e => e.SessionIndex == _selectedSession.Index);

            var allowed = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            if (_chkError.Checked) { allowed.Add("ERROR"); allowed.Add("FATAL"); allowed.Add("CRITICAL"); }
            if (_chkWarn.Checked) { allowed.Add("WARN"); allowed.Add("WARNING"); }
            if (_chkInfo.Checked) allowed.Add("INFO");
            if (_chkDebug.Checked) { allowed.Add("DEBUG"); allowed.Add("TRACE"); }
            q = q.Where(e => allowed.Contains(e.Level));

            if (_cmbSource.SelectedIndex > 0)
            {
                string src = _cmbSource.SelectedItem.ToString();
                q = q.Where(e => string.Equals(e.Source, src, StringComparison.OrdinalIgnoreCase));
            }

            if (_cmbTable.SelectedIndex > 0)
            {
                string tbl = _cmbTable.SelectedItem.ToString();
                q = q.Where(e => string.Equals(e.Table, tbl, StringComparison.OrdinalIgnoreCase));
            }

            string needle = _txtSearch.Text?.Trim();
            if (!string.IsNullOrEmpty(needle))
                q = q.Where(e => e.Message.IndexOf(needle, StringComparison.OrdinalIgnoreCase) >= 0);

            _currentView = _chkGroup.Checked ? LogParser.GroupSimilar(q) : q.ToList();
            RenderList(_currentView);
        }

        private void RenderList(List<LogEntry> entries)
        {
            _list.BeginUpdate();
            _list.Items.Clear();
            foreach (var e in entries)
            {
                var li = new ListViewItem(new[] { "", "", "", "", "", "" }) { Tag = e };
                _list.Items.Add(li);
            }
            _list.EndUpdate();

            _lblStatus.Text = _list.Items.Count == 0
                ? "No entries match the current filter."
                : $"Showing {_list.Items.Count:N0} of {_parsed.AllEntries.Count:N0} entries.";
        }

        private void OnSelectedEntryChanged()
        {
            if (_list.SelectedItems.Count == 0)
            {
                _txtDetail.Clear();
                _btnCopySimilar.Enabled = false;
                return;
            }

            var e = _list.SelectedItems[0].Tag as LogEntry;
            if (e == null) { _txtDetail.Clear(); return; }

            var sb = new StringBuilder();
            sb.AppendLine(e.RawLine);
            if (e.Count > 1 && e.Duplicates != null)
            {
                sb.AppendLine();
                sb.AppendLine($"— This group contains {e.Count} similar entries:");
                int shown = 0;
                foreach (var d in e.Duplicates)
                {
                    sb.AppendLine("   " + d.RawLine);
                    if (++shown >= 5)
                    {
                        sb.AppendLine($"   … and {e.Duplicates.Count - shown} more.");
                        break;
                    }
                }
            }
            _txtDetail.Text = sb.ToString();
            _btnCopySimilar.Enabled = e.Count > 1;
        }

        // ── File list + folder ──────────────────────────────────────────────────
        private void PopulateFileList()
        {
            _cmbFile.Items.Clear();
            try
            {
                if (!Directory.Exists(Paths.LogsDir)) return;
                var files = Directory.GetFiles(Paths.LogsDir, "*.log")
                    .OrderByDescending(f => File.GetLastWriteTime(f));
                foreach (var f in files) _cmbFile.Items.Add(new FileListItem(f));
            }
            catch (Exception ex)
            {
                _lblStatus.Text = "Failed to enumerate log folder: " + ex.Message;
            }
        }

        private void OpenLogsFolder()
        {
            try
            {
                if (Directory.Exists(Paths.LogsDir))
                    System.Diagnostics.Process.Start("explorer.exe", Paths.LogsDir);
            }
            catch (Exception ex)
            {
                MessageBox.Show("Cannot open logs folder: " + ex.Message,
                    "Log Viewer", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            }
        }

        private void CopySelectedLine()
        {
            if (_list.SelectedItems.Count == 0) return;
            var e = _list.SelectedItems[0].Tag as LogEntry;
            if (e == null) return;
            try { Clipboard.SetText(e.RawLine); _lblStatus.Text = "Copied 1 line."; }
            catch { /* [CLEANUP] Clipboard busy — no-op. */ }
        }

        private void CopyAllSimilar()
        {
            if (_list.SelectedItems.Count == 0) return;
            var e = _list.SelectedItems[0].Tag as LogEntry;
            if (e == null) return;

            var sb = new StringBuilder();
            sb.AppendLine(e.RawLine);
            if (e.Duplicates != null)
                foreach (var d in e.Duplicates) sb.AppendLine(d.RawLine);
            try
            {
                Clipboard.SetText(sb.ToString());
                _lblStatus.Text = $"Copied {e.Count} line(s).";
            }
            catch { /* [CLEANUP] Clipboard busy — no-op. */ }
        }

        #endregion

        // ════════════════════════════════════════════════════════════════════════
        #region 13. EXPORT
        // ════════════════════════════════════════════════════════════════════════
        private void ExportCurrentView()
        {
            if (_currentView == null || _currentView.Count == 0)
            {
                MessageBox.Show("Nothing to export — the current filtered view is empty.",
                    "Export", MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }

            using (var dlg = new SaveFileDialog())
            {
                dlg.Filter = "Text file (*.txt)|*.txt|Log file (*.log)|*.log|All files (*.*)|*.*";
                dlg.FileName = BuildExportFileName();
                if (dlg.ShowDialog(this) != DialogResult.OK) return;

                try
                {
                    using (var sw = new StreamWriter(dlg.FileName, false, Encoding.UTF8))
                    {
                        sw.WriteLine("# MBI Log Viewer export");
                        sw.WriteLine($"# Generated:   {DateTime.Now:yyyy-MM-dd HH:mm:ss}");
                        sw.WriteLine($"# Source file: {_parsed.FilePath}");
                        sw.WriteLine($"# Session:     {(_selectedSession == null ? "All" : "#" + _selectedSession.Index)}");
                        sw.WriteLine($"# Source:      {_cmbSource.SelectedItem}");
                        sw.WriteLine($"# Table:       {_cmbTable.SelectedItem}");
                        sw.WriteLine($"# Search:      {_txtSearch.Text ?? ""}");
                        sw.WriteLine($"# Grouped:     {_chkGroup.Checked}");
                        sw.WriteLine($"# Entries:     {_currentView.Count:N0}");
                        sw.WriteLine(new string('-', 80));

                        foreach (var e in _currentView)
                        {
                            sw.WriteLine(e.RawLine);
                            if (e.Count > 1 && e.Duplicates != null)
                                foreach (var d in e.Duplicates)
                                    sw.WriteLine(d.RawLine);
                        }
                    }
                    _lblStatus.Text = $"Exported {_currentView.Count:N0} entries to {Path.GetFileName(dlg.FileName)}.";
                }
                catch (Exception ex)
                {
                    MessageBox.Show("Export failed: " + ex.Message, "Export",
                        MessageBoxButtons.OK, MessageBoxIcon.Error);
                }
            }
        }

        private string BuildExportFileName()
        {
            var parts = new List<string> { "mbi-log" };
            if (_selectedSession != null) parts.Add("s" + _selectedSession.Index);
            if (_cmbSource.SelectedIndex > 0) parts.Add(Sanitize(_cmbSource.SelectedItem.ToString()));
            if (_cmbTable.SelectedIndex > 0) parts.Add(Sanitize(_cmbTable.SelectedItem.ToString()));
            parts.Add(DateTime.Now.ToString("yyyyMMdd-HHmmss"));
            return string.Join("_", parts) + ".txt";
        }

        private static string Sanitize(string s)
        {
            var sb = new StringBuilder();
            foreach (var c in s)
                sb.Append(char.IsLetterOrDigit(c) || c == '-' || c == '_' ? c : '-');
            return sb.ToString();
        }
        #endregion

        // ════════════════════════════════════════════════════════════════════════
        #region 14. COMBO ITEM & SIDEBAR & LAUNCHER
        // ════════════════════════════════════════════════════════════════════════

        private sealed class FileListItem
        {
            public string FullPath;
            public FileListItem(string fullPath) { FullPath = fullPath; }
            public override string ToString()
            {
                string name = Path.GetFileName(FullPath);
                try { return $"{name}   ({new FileInfo(FullPath).Length / 1024:N0} KB)"; }
                catch { return name; }
            }
        }

        // ── SIDEBAR (owner-drawn ListBox with session cards) ────────────────────
        private sealed class SessionSidebar : Panel
        {
            private readonly ListBox _list;
            private List<LogSession> _sessions = new List<LogSession>();

            public event Action<LogSession> SessionChanged;
            public LogSession SelectedSession { get; private set; }

            public SessionSidebar()
            {
                BackColor = ViewerTheme.SidebarBg;
                DoubleBuffered = true;

                var header = new Panel
                {
                    Dock = DockStyle.Top,
                    Height = 34,
                    BackColor = ViewerTheme.SidebarBg
                };
                var title = new Label
                {
                    Text = "SESSIONS",
                    AutoSize = true,
                    Location = new Point(14, 10),
                    ForeColor = ViewerTheme.TextMuted,
                    Font = ViewerTheme.LabelSmallBoldFont(),
                    BackColor = Color.Transparent
                };
                header.Controls.Add(title);
                Controls.Add(header);

                _list = new ListBox
                {
                    Dock = DockStyle.Fill,
                    BorderStyle = BorderStyle.None,
                    BackColor = ViewerTheme.SidebarBg,
                    DrawMode = DrawMode.OwnerDrawFixed,
                    ItemHeight = ViewerTheme.SessionItemHeight,
                    IntegralHeight = false
                };
                _list.DrawItem += OnDrawItem;
                _list.SelectedIndexChanged += (s, e) =>
                {
                    if (_list.SelectedIndex < 0) return;
                    SelectedSession = _list.SelectedIndex == 0
                        ? null
                        : _sessions[_list.SelectedIndex - 1];
                    SessionChanged?.Invoke(SelectedSession);
                };
                Controls.Add(_list);

                Paint += (s, e) =>
                    GdiHelpers.DrawRightBorder(e.Graphics, ClientRectangle, ViewerTheme.Border);
            }

            public void SetSessions(List<LogSession> sessions)
            {
                _sessions = sessions ?? new List<LogSession>();
                _list.Items.Clear();
                _list.Items.Add("All sessions");
                foreach (var s in _sessions) _list.Items.Add(s);

                // ε1 — default to the MOST RECENT session (last in list)
                if (_sessions.Count > 0)
                {
                    _list.SelectedIndex = _sessions.Count;         // last position
                    SelectedSession = _sessions[_sessions.Count - 1];
                }
                else
                {
                    _list.SelectedIndex = 0;
                    SelectedSession = null;
                }
            }

            private void OnDrawItem(object sender, DrawItemEventArgs e)
            {
                if (e.Index < 0) return;
                var g = e.Graphics;
                GdiHelpers.EnableHighQualityText(g);

                bool selected = (e.State & DrawItemState.Selected) != 0;
                Color bg = selected ? Color.White
                    : (e.State & DrawItemState.HotLight) != 0 ? ViewerTheme.SidebarHover
                    : ViewerTheme.SidebarBg;

                using (var b = new SolidBrush(bg)) g.FillRectangle(b, e.Bounds);

                if (selected)
                {
                    using (var accent = new SolidBrush(ViewerTheme.AccentExcelGreen))
                        g.FillRectangle(accent, e.Bounds.Left, e.Bounds.Top, 3, e.Bounds.Height);
                }

                var titleRect = new Rectangle(e.Bounds.Left + 14, e.Bounds.Top + 8,
                    e.Bounds.Width - 24, 20);
                var subRect = new Rectangle(e.Bounds.Left + 14, e.Bounds.Top + 30,
                    e.Bounds.Width - 24, 18);

                if (e.Index == 0)
                {
                    TextRenderer.DrawText(g, "All sessions", ViewerTheme.LabelBoldFont(),
                        titleRect, ViewerTheme.Text, TextFormatFlags.VerticalCenter);
                    TextRenderer.DrawText(g, _sessions.Count + " run(s)", ViewerTheme.LabelSmallFont(),
                        subRect, ViewerTheme.TextMuted, TextFormatFlags.VerticalCenter);
                }
                else
                {
                    var s = _sessions[e.Index - 1];
                    TextRenderer.DrawText(g, $"Session #{s.Index}", ViewerTheme.LabelBoldFont(),
                        titleRect, ViewerTheme.Text, TextFormatFlags.VerticalCenter);
                    var sub = s.StartTime.ToString("HH:mm:ss");
                    if (!string.IsNullOrEmpty(s.DurationText)) sub += "  ·  " + s.DurationText;
                    TextRenderer.DrawText(g, sub, ViewerTheme.LabelSmallFont(),
                        subRect, ViewerTheme.TextMuted, TextFormatFlags.VerticalCenter);

                    int x = e.Bounds.Right - 14;
                    if (s.ErrorCount > 0)
                    {
                        x -= 32;
                        DrawCountPill(g, x, e.Bounds.Top + 20, s.ErrorCount.ToString(), ViewerTheme.LvlError);
                    }
                    if (s.WarnCount > 0)
                    {
                        x -= 36;
                        DrawCountPill(g, x, e.Bounds.Top + 20, s.WarnCount.ToString(), ViewerTheme.LvlWarn);
                    }
                }

                using (var pen = new Pen(Color.FromArgb(235, 235, 235)))
                    g.DrawLine(pen, e.Bounds.Left + 10, e.Bounds.Bottom - 1,
                               e.Bounds.Right - 10, e.Bounds.Bottom - 1);
            }

            private static void DrawCountPill(Graphics g, int x, int y, string text, Color color)
            {
                var rect = new Rectangle(x, y, 30, 18);
                GdiHelpers.DrawChip(g, rect, text,
                    Color.FromArgb(40, color.R, color.G, color.B),
                    color, ViewerTheme.LabelSmallBoldFont());
            }
        }

        // ── Launcher ────────────────────────────────────────────────────────────
        public static void ShowWindow()
        {
            var form = new Form
            {
                Text = "MBI — Log Viewer",
                Width = 1400,
                Height = 820,
                StartPosition = FormStartPosition.CenterScreen,
                MinimizeBox = true,
                MaximizeBox = true,
                ShowInTaskbar = true,
                BackColor = ViewerTheme.Background,
                Font = new Font("Segoe UI", 9f)
            };
            form.Controls.Add(new LogViewerPanel());
            form.Show();
        }
        #endregion
    }
}