/* ========================================================================================================
 * FILE: PipelineLogViewer.cs
 * NAMESPACE: mbiXaddin.UI.TaskPane.Views
 * --------------------------------------------------------------------------------------------------------
 * Development-time viewer for the _SYS_PIPELINE_LOG table written by PipelineLogger.
 *
 * COMPANION TO: LogViewerPanel.cs
 *   - LogViewerPanel reads text .log files from Paths.LogsDir (written by LoggerService).
 *   - This class reads pipeline events from the SQLite table (written by PipelineLogger).
 *   - They are two independent files on purpose — delete either one and the other still works.
 *
 * WHY A DIFFERENT VIEWER:
 *   _SYS_PIPELINE_LOG has structured columns (Entity, Source, EventType, Severity, ColumnKey,
 *   RowCount, DurationMs, ...) that would be awkward to squeeze into the text-file viewer.
 *   A purpose-built viewer can offer Entity/Source/EventType dropdowns, a session sidebar
 *   backed by real SESSION_IDs, and per-severity counters — all tailored to this data shape.
 *
 * DEPENDENCIES (optional — see δ3 rules below):
 *   - LocalDbManager   (required to read the table)
 *   - ILoggerService   (optional; used only for diagnostic warnings about this viewer itself)
 *
 * RESOLUTION RULES:
 *   1. If passed via constructor            → use them.
 *   2. Else try AddinServices.Get<T>()      → most common path from ribbon button.
 *   3. If both fail                         → window still opens with a disabled state and
 *                                             a "Pipeline Logger not available" banner.
 *
 * LAUNCH
 *     PipelineLogViewer.ShowWindow();                       // auto-resolves via AddinServices
 *     PipelineLogViewer.ShowWindow(db, logger);             // explicit injection
 *
 * SINGLE-FILE PROMISE
 *   Every helper this viewer needs (Theme, GDI helpers, models, DB reader, custom-drawn
 *   sidebar) lives inside this file. Delete this file and nothing else breaks. That's the
 *   whole point of the duplication with LogViewerPanel.cs — the viewer is a development
 *   aid that should never be load-bearing.
 *
 * STRUCTURE (regions)
 *     1.  THEME             — colours, fonts, spacing constants
 *     2.  GDI HELPERS       — rounded rects, pills, chips, border lines
 *     3.  MODELS            — PipelineEntry, PipelineSessionInfo
 *     4.  DB READER         — all SQL, safely wrapped, returns typed results
 *     5.  CONTROL SHELL     — constructor, layout, lifecycle hooks
 *     6.  TOP BAR           — refresh, export, "not available" banner
 *     7.  STATS BAR         — per-severity counters
 *     8.  FILTERS BAR       — entity / source / event / severity filters, search
 *     9.  CENTER ROW        — sidebar + list + detail
 *    10.  LIST (owner-draw) — row painting per-column (9 columns)
 *    11.  DETAIL            — full message + structured column table
 *    12.  LIFECYCLE         — load, filter, render
 *    13.  EXPORT            — save filtered view to .tsv
 *    14.  SIDEBAR           — session list (custom-drawn)
 *    15.  LAUNCHER          — ShowWindow overloads
 * ======================================================================================================== */

using mbiXaddin.Core;
using mbiXaddin.Infrastructure.Database;
using mbiXaddin.Infrastructure.Logging;
using mbiXaddin.Infrastructure.Pipeline;
using System;
using System.Collections.Generic;
using System.Data;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace mbiXaddin.UI.TaskPane.Views
{
    public sealed class PipelineLogViewer : UserControl
    {
        // ════════════════════════════════════════════════════════════════════════
        #region 1. THEME  (self-contained — intentionally duplicated from LogViewerPanel)
        // ════════════════════════════════════════════════════════════════════════
        // Edit all visual styling here. The constants mirror LogViewerPanel's theme so
        // the two windows look like siblings when placed side by side.
        private static class T
        {
            // Palette (Fluent / Excel)
            public static readonly Color AccentPrimary = Color.FromArgb(33, 115, 70);    // Excel green
            public static readonly Color AccentHover = Color.FromArgb(46, 138, 88);
            public static readonly Color Error = Color.FromArgb(218, 50, 50);
            public static readonly Color Warn = Color.FromArgb(240, 164, 0);
            public static readonly Color Info = Color.FromArgb(0, 120, 212);
            public static readonly Color Debug = Color.FromArgb(96, 96, 96);
            public static readonly Color Critical = Color.FromArgb(155, 20, 20);

            // Surfaces
            public static readonly Color Background = Color.FromArgb(250, 250, 250);
            public static readonly Color Surface = Color.White;
            public static readonly Color SidebarBg = Color.FromArgb(244, 244, 244);
            public static readonly Color SidebarHover = Color.FromArgb(234, 234, 234);
            public static readonly Color Border = Color.FromArgb(224, 224, 224);
            public static readonly Color RowAlt = Color.FromArgb(250, 250, 250);
            public static readonly Color RowHover = Color.FromArgb(245, 245, 245);
            public static readonly Color RowSelected = Color.FromArgb(205, 232, 250);
            public static readonly Color ErrorRowTint = Color.FromArgb(253, 237, 237);
            public static readonly Color WarnRowTint = Color.FromArgb(255, 248, 225);
            public static readonly Color BannerBg = Color.FromArgb(255, 243, 224);
            public static readonly Color BannerFg = Color.FromArgb(132, 88, 0);

            // Text
            public static readonly Color Text = Color.FromArgb(32, 32, 32);
            public static readonly Color TextMuted = Color.FromArgb(96, 96, 96);
            public static readonly Color TextSubtle = Color.FromArgb(128, 128, 128);

            // Fonts (read from methods so they're fresh — Forms dispose them on close)
            public static Font Label() => new Font("Segoe UI", 9f);
            public static Font LabelSmall() => new Font("Segoe UI", 8.5f);
            public static Font LabelBold() => new Font("Segoe UI", 9f, FontStyle.Bold);
            public static Font LabelSmallBold() => new Font("Segoe UI", 8.5f, FontStyle.Bold);
            public static Font BadgeFont() => new Font("Segoe UI", 8f, FontStyle.Bold);
            public static Font Mono() => new Font("Consolas", 8.5f);
            public static Font StatTitle() => new Font("Segoe UI", 8.5f, FontStyle.Bold);
            public static Font StatNumber() => new Font("Segoe UI", 11f, FontStyle.Bold);

            // Sizes
            public const int RowHeight = 26;
            public const int SidebarItemHeight = 52;
        }
        #endregion

        // ════════════════════════════════════════════════════════════════════════
        #region 2. GDI HELPERS
        // ════════════════════════════════════════════════════════════════════════
        private static class Gdi
        {
            public static void EnableHighQualityText(Graphics g)
            {
                g.SmoothingMode = SmoothingMode.AntiAlias;
                g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.ClearTypeGridFit;
            }

            public static GraphicsPath RoundRect(Rectangle r, int radius)
            {
                var path = new GraphicsPath();
                int d = radius * 2;
                if (r.Width < d || r.Height < d) { path.AddRectangle(r); return path; }
                path.AddArc(r.X, r.Y, d, d, 180, 90);
                path.AddArc(r.Right - d, r.Y, d, d, 270, 90);
                path.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90);
                path.AddArc(r.X, r.Bottom - d, d, d, 90, 90);
                path.CloseFigure();
                return path;
            }

            /// <summary>A rounded pill with background tint + coloured text.</summary>
            public static void DrawPill(Graphics g, Rectangle r, Color color, string text, Font font)
            {
                EnableHighQualityText(g);
                using (var bg = new SolidBrush(Color.FromArgb(30, color.R, color.G, color.B)))
                using (var path = RoundRect(r, 3))
                    g.FillPath(bg, path);
                TextRenderer.DrawText(g, text, font, r, color,
                    TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
            }

            /// <summary>A neutral rounded chip (light grey background).</summary>
            public static void DrawChip(Graphics g, Rectangle r, string text, Font font, Color fg)
            {
                EnableHighQualityText(g);
                using (var bg = new SolidBrush(Color.FromArgb(240, 240, 240)))
                using (var path = RoundRect(r, 3))
                    g.FillPath(bg, path);
                TextRenderer.DrawText(g, text, font, r, fg,
                    TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis);
            }

            public static void DrawBottomBorder(Graphics g, Rectangle r, Color c)
            {
                using (var pen = new Pen(c)) g.DrawLine(pen, r.Left, r.Bottom - 1, r.Right, r.Bottom - 1);
            }

            public static void DrawTopBorder(Graphics g, Rectangle r, Color c)
            {
                using (var pen = new Pen(c)) g.DrawLine(pen, r.Left, r.Top, r.Right, r.Top);
            }
        }
        #endregion

        // ════════════════════════════════════════════════════════════════════════
        #region 3. MODELS
        // ════════════════════════════════════════════════════════════════════════
        // One row from _SYS_PIPELINE_LOG flattened into a typed struct. `Details` lazily
        // holds rarely-viewed columns (Column/Raw/Resolved/DetailsJson/etc) so filter
        // operations don't drag the whole payload through memory twice.
        private sealed class PipelineEntry
        {
            public long LogId;
            public string SessionId;
            public string EntityKey;
            public string SourceKey;
            public string EventType;
            public string Severity;      // INFO / WARN / ERROR / CRITICAL
            public string Message;
            public string ColumnKey;
            public string RawValue;
            public string ResolvedValue;
            public string DetailsJson;
            public int? RowCount;
            public int? DurationMs;
            public DateTime CreatedAt;   // DB stores UTC; we convert to local on display
        }

        private sealed class PipelineSessionInfo
        {
            public string SessionId;
            public DateTime StartTime;
            public DateTime EndTime;
            public string EntityKey;       // The primary entity associated with this session
            public int Total;
            public int ErrorCount;
            public int WarnCount;
            public int InfoCount;

            public string ShortLabel => $"{StartTime:HH:mm:ss}  ·  {(EntityKey ?? "?")}";
            public string DurationText
            {
                get
                {
                    var d = EndTime - StartTime;
                    if (d.TotalSeconds < 1) return "<1s";
                    if (d.TotalMinutes < 1) return $"{d.Seconds}s";
                    return $"{(int)d.TotalMinutes}m {d.Seconds}s";
                }
            }
        }
        #endregion

        // ════════════════════════════════════════════════════════════════════════
        #region 4. DB READER  (all SQL lives here; swallows errors into empty results)
        // ════════════════════════════════════════════════════════════════════════
        // Every read is wrapped in try/catch that logs to ILoggerService (when present)
        // and returns an empty/default value. The viewer should NEVER throw into the UI.
        private static class DbReader
        {
            private const string Table = "_SYS_PIPELINE_LOG";

            public static List<PipelineEntry> LoadRecent(LocalDbManager db, ILoggerService log,
                int maxDays = 14, int maxRows = 5000)
            {
                var result = new List<PipelineEntry>(capacity: 256);
                if (db == null) return result;

                try
                {
                    var dt = db.ExecuteDataTable(
                        $@"SELECT LOG_ID, SESSION_ID, ENTITY_KEY, SOURCE_KEY, EVENT_TYPE,
                                  SEVERITY, MESSAGE, COLUMN_KEY, RAW_VALUE, RESOLVED_VALUE,
                                  DETAILS_JSON, ROW_COUNT, DURATION_MS, CREATED_AT
                           FROM [{Table}]
                           WHERE CREATED_AT >= datetime('now', '-{maxDays} days')
                           ORDER BY LOG_ID ASC
                           LIMIT {maxRows};");
                    if (dt == null) return result;

                    foreach (DataRow r in dt.Rows)
                        result.Add(RowToEntry(r));
                }
                catch (Exception ex)
                {
                    log?.LogDebug("PipelineLogViewer.LoadRecent failed: " + ex.Message,
                        nameof(PipelineLogViewer));
                }
                return result;
            }

            public static List<PipelineSessionInfo> BuildSessionList(IEnumerable<PipelineEntry> entries)
            {
                var groups = new Dictionary<string, PipelineSessionInfo>(StringComparer.Ordinal);
                foreach (var e in entries)
                {
                    if (string.IsNullOrEmpty(e.SessionId)) continue;

                    if (!groups.TryGetValue(e.SessionId, out var info))
                    {
                        info = new PipelineSessionInfo
                        {
                            SessionId = e.SessionId,
                            StartTime = e.CreatedAt,
                            EndTime = e.CreatedAt,
                            EntityKey = e.EntityKey
                        };
                        groups[e.SessionId] = info;
                    }

                    if (e.CreatedAt < info.StartTime) info.StartTime = e.CreatedAt;
                    if (e.CreatedAt > info.EndTime) info.EndTime = e.CreatedAt;
                    info.Total++;
                    switch ((e.Severity ?? "INFO").ToUpperInvariant())
                    {
                        case "ERROR":
                        case "CRITICAL": info.ErrorCount++; break;
                        case "WARN":
                        case "WARNING": info.WarnCount++; break;
                        default: info.InfoCount++; break;
                    }
                }

                // Most recent first — matches how the user usually thinks about sync runs
                return groups.Values.OrderByDescending(s => s.StartTime).ToList();
            }

            private static PipelineEntry RowToEntry(DataRow r)
            {
                return new PipelineEntry
                {
                    LogId = GetLong(r, "LOG_ID"),
                    SessionId = GetString(r, "SESSION_ID"),
                    EntityKey = GetString(r, "ENTITY_KEY"),
                    SourceKey = GetString(r, "SOURCE_KEY"),
                    EventType = GetString(r, "EVENT_TYPE"),
                    Severity = GetString(r, "SEVERITY") ?? "INFO",
                    Message = GetString(r, "MESSAGE"),
                    ColumnKey = GetString(r, "COLUMN_KEY"),
                    RawValue = GetString(r, "RAW_VALUE"),
                    ResolvedValue = GetString(r, "RESOLVED_VALUE"),
                    DetailsJson = GetString(r, "DETAILS_JSON"),
                    RowCount = GetNullableInt(r, "ROW_COUNT"),
                    DurationMs = GetNullableInt(r, "DURATION_MS"),
                    CreatedAt = ParseDateTime(GetString(r, "CREATED_AT"))
                };
            }

            private static string GetString(DataRow r, string col)
            {
                if (!r.Table.Columns.Contains(col)) return null;
                var v = r[col];
                return v == null || v == DBNull.Value ? null : v.ToString();
            }

            private static long GetLong(DataRow r, string col)
            {
                var s = GetString(r, col);
                return long.TryParse(s, out var v) ? v : 0L;
            }

            private static int? GetNullableInt(DataRow r, string col)
            {
                var s = GetString(r, col);
                if (string.IsNullOrEmpty(s)) return null;
                return int.TryParse(s, out var v) ? v : (int?)null;
            }

            private static DateTime ParseDateTime(string raw)
            {
                if (string.IsNullOrEmpty(raw)) return DateTime.MinValue;
                // The logger writes "yyyy-MM-dd HH:mm:ss.fff" — stored as UTC, display as local.
                if (DateTime.TryParse(raw, System.Globalization.CultureInfo.InvariantCulture,
                        System.Globalization.DateTimeStyles.AssumeUniversal |
                        System.Globalization.DateTimeStyles.AdjustToUniversal, out var dt))
                    return dt.ToLocalTime();
                return DateTime.MinValue;
            }
        }
        #endregion

        // ════════════════════════════════════════════════════════════════════════
        #region 5. CONTROL SHELL + FIELDS
        // ════════════════════════════════════════════════════════════════════════

        // Injected dependencies (resolved in constructor)
        private readonly LocalDbManager _db;
        private readonly ILoggerService _log;
        private readonly bool _available;     // false if DB is null — viewer becomes read-only banner

        // Top bar controls
        private Panel _bannerPanel;
        private Label _bannerLabel;
        private Button _btnRefresh;
        private Button _btnExport;

        // Stats
        private Label _statFile;
        private Label _statTotal;
        private Label _statCntErr, _statCntWarn, _statCntInfo;

        // Filter controls
        private CheckBox _chkError, _chkWarn, _chkInfo;
        private ComboBox _cmbEntity, _cmbSource, _cmbEvent;
        private TextBox _txtSearch;

        // Center controls
        private SessionSidebar _sidebar;
        private ListView _list;
        private TextBox _txtDetail;
        private Button _btnCopy;

        // Status
        private Label _lblStatus;

        // State
        private List<PipelineEntry> _allEntries = new List<PipelineEntry>();
        private List<PipelineEntry> _currentView = new List<PipelineEntry>();
        private List<PipelineSessionInfo> _sessions = new List<PipelineSessionInfo>();
        private PipelineSessionInfo _selectedSession;
        private bool _suppressFilterEvent;
        private bool _firstLoadDone;

        /// <summary>
        /// Public constructor. Both parameters are optional — the viewer falls back to
        /// AddinServices.Get&lt;T&gt;() when either is null. If both lookups fail the
        /// viewer still loads but shows a "not available" banner with no data.
        /// </summary>
        public PipelineLogViewer(LocalDbManager db = null, ILoggerService log = null)
        {
            // δ3 — Optional DI with graceful fallback
            _db = db ?? TryResolve<LocalDbManager>();
            _log = log ?? TryResolve<ILoggerService>();
            _available = _db != null;

            Dock = DockStyle.Fill;
            BackColor = T.Background;
            Font = T.Label();
            DoubleBuffered = true;

            BuildLayout();

            // Deferred first load — guarantees HandleCreated so BeginInvoke works cleanly
            VisibleChanged += OnVisibleChangedFirstLoad;
        }

        /// <summary>
        /// Safe AddinServices.Get&lt;T&gt; — returns null if the host is not initialised
        /// or if T is not registered. Never throws, never logs (the logger may be T itself).
        /// </summary>
        private static TService TryResolve<TService>() where TService : class
        {
            try { return mbiXaddin.Core.Bootstrap.AddinServices.Get<TService>(); }
            catch { return null; }
        }

        private void OnVisibleChangedFirstLoad(object sender, EventArgs e)
        {
            if (_firstLoadDone || !Visible || !IsHandleCreated) return;
            _firstLoadDone = true;
            if (_available) LoadDataAsync();
            else ShowUnavailableBanner();
        }

        private void BuildLayout()
        {
            // Outer TLP: 5 rows stacked — banner, top bar, stats, filters, center, status.
            // "Center" is its own TLP with sidebar + (list+detail).
            var outer = new TableLayoutPanel
            {
                Dock = DockStyle.Fill,
                ColumnCount = 1,
                RowCount = 6,
                BackColor = T.Background
            };
            outer.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            outer.RowStyles.Add(new RowStyle(SizeType.Absolute, 0));   // banner (collapsed by default)
            outer.RowStyles.Add(new RowStyle(SizeType.Absolute, 46));  // top bar
            outer.RowStyles.Add(new RowStyle(SizeType.Absolute, 56));  // stats
            outer.RowStyles.Add(new RowStyle(SizeType.Absolute, 76));  // filters
            outer.RowStyles.Add(new RowStyle(SizeType.Percent, 100));  // center (flex)
            outer.RowStyles.Add(new RowStyle(SizeType.Absolute, 26));  // status

            outer.Controls.Add(BuildBanner(), 0, 0);
            outer.Controls.Add(BuildTopBar(), 0, 1);
            outer.Controls.Add(BuildStatsBar(), 0, 2);
            outer.Controls.Add(BuildFiltersBar(), 0, 3);
            outer.Controls.Add(BuildCenterRow(), 0, 4);
            outer.Controls.Add(BuildStatusBar(), 0, 5);

            Controls.Add(outer);
        }
        #endregion

        // ════════════════════════════════════════════════════════════════════════
        #region 6. TOP BAR  (refresh + export + banner)
        // ════════════════════════════════════════════════════════════════════════

        private Panel BuildBanner()
        {
            _bannerPanel = new Panel
            {
                Dock = DockStyle.Fill,
                BackColor = T.BannerBg,
                Padding = new Padding(12, 4, 12, 4),
                Visible = false
            };
            _bannerLabel = new Label
            {
                AutoSize = true,
                Dock = DockStyle.Left,
                ForeColor = T.BannerFg,
                Font = T.LabelBold(),
                TextAlign = ContentAlignment.MiddleLeft,
                BackColor = Color.Transparent
            };
            _bannerPanel.Controls.Add(_bannerLabel);
            _bannerPanel.Paint += (s, e) =>
                Gdi.DrawBottomBorder(e.Graphics, _bannerPanel.ClientRectangle, T.Border);
            return _bannerPanel;
        }

        private Panel BuildTopBar()
        {
            var bar = new Panel { Dock = DockStyle.Fill, BackColor = T.Surface };
            bar.Paint += (s, e) => Gdi.DrawBottomBorder(e.Graphics, bar.ClientRectangle, T.Border);

            var title = new Label
            {
                Text = "Pipeline Logs",
                AutoSize = true,
                Location = new Point(16, 12),
                ForeColor = T.Text,
                Font = new Font("Segoe UI Semibold", 11f),
                BackColor = Color.Transparent
            };

            _btnRefresh = MakeButton("Refresh", 170, 11, 90);
            _btnRefresh.Click += (s, e) => { if (_available) LoadDataAsync(); };

            _btnExport = MakeButton("Export…", 268, 11, 90);
            _btnExport.Click += (s, e) => ExportCurrentView();

            bar.Controls.Add(title);
            bar.Controls.Add(_btnRefresh);
            bar.Controls.Add(_btnExport);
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
                Font = T.Label()
            };
        }

        private void ShowUnavailableBanner()
        {
            // Expand the collapsed banner row to ~40 px
            if (Controls[0] is TableLayoutPanel tlp && tlp.RowStyles.Count > 0)
                tlp.RowStyles[0] = new RowStyle(SizeType.Absolute, 40);

            _bannerPanel.Visible = true;
            _bannerLabel.Text =
                "⚠  Pipeline Logger not available — the add-in services are not initialised, " +
                "or the DB is not yet created. Reopen after a full start-up.";
            _btnRefresh.Enabled = false;
            _btnExport.Enabled = false;
            _lblStatus.Text = "Disabled — no DB connection.";
        }

        #endregion

        // ════════════════════════════════════════════════════════════════════════
        #region 7. STATS BAR
        // ════════════════════════════════════════════════════════════════════════
        private Panel BuildStatsBar()
        {
            var bar = new Panel { Dock = DockStyle.Fill, BackColor = T.Background };
            bar.Paint += (s, e) => Gdi.DrawBottomBorder(e.Graphics, bar.ClientRectangle, T.Border);

            _statFile = new Label
            {
                Text = _available ? "_SYS_PIPELINE_LOG" : "(unavailable)",
                AutoSize = true,
                Location = new Point(16, 8),
                ForeColor = T.TextMuted,
                Font = T.LabelSmall(),
                BackColor = Color.Transparent
            };

            _statTotal = new Label
            {
                Text = "0 events  ·  0 session(s)",
                AutoSize = true,
                Location = new Point(16, 24),
                ForeColor = T.Text,
                Font = new Font("Segoe UI", 12.5f, FontStyle.Bold),
                BackColor = Color.Transparent
            };

            bar.Controls.Add(_statFile);
            bar.Controls.Add(_statTotal);

            int x = 300;
            _statCntErr = AddCounterPill(bar, "ERROR", T.Error, ref x);
            _statCntWarn = AddCounterPill(bar, "WARN", T.Warn, ref x);
            _statCntInfo = AddCounterPill(bar, "INFO", T.Info, ref x);
            return bar;
        }

        private static Label AddCounterPill(Panel parent, string label, Color color, ref int x)
        {
            var pill = new Panel
            {
                Location = new Point(x, 18),
                Size = new Size(122, 30),
                BackColor = Color.Transparent
            };
            pill.Paint += (s, e) =>
            {
                Gdi.EnableHighQualityText(e.Graphics);
                using (var bg = new SolidBrush(Color.FromArgb(30, color.R, color.G, color.B)))
                using (var path = Gdi.RoundRect(new Rectangle(0, 0, pill.Width, pill.Height), 4))
                    e.Graphics.FillPath(bg, path);
                using (var b = new SolidBrush(color))
                    e.Graphics.FillEllipse(b, 10, 11, 8, 8);
            };

            var lbl = new Label
            {
                Text = label,
                AutoSize = true,
                Location = new Point(26, 6),
                ForeColor = color,
                Font = T.StatTitle(),
                BackColor = Color.Transparent
            };
            var count = new Label
            {
                Text = "0",
                AutoSize = true,
                Location = new Point(68, 4),
                ForeColor = color,
                Font = T.StatNumber(),
                BackColor = Color.Transparent
            };

            pill.Controls.Add(lbl);
            pill.Controls.Add(count);
            parent.Controls.Add(pill);
            x += 128;
            return count;
        }
        #endregion

        // ════════════════════════════════════════════════════════════════════════
        #region 8. FILTERS BAR
        // ════════════════════════════════════════════════════════════════════════
        private Panel BuildFiltersBar()
        {
            var bar = new Panel { Dock = DockStyle.Fill, BackColor = T.Surface };
            bar.Paint += (s, e) => Gdi.DrawBottomBorder(e.Graphics, bar.ClientRectangle, T.Border);

            // Row 1 — severity checkboxes (DEBUG not applicable to pipeline log)
            _chkError = MakeLevelCheck("ERROR", T.Error, 16, 12);
            _chkWarn = MakeLevelCheck("WARN", T.Warn, 108, 12);
            _chkInfo = MakeLevelCheck("INFO", T.Info, 196, 12);

            // Row 2 — dropdowns + search
            int row2Y = 44;
            var lblEnt = MakeSmallLabel("Entity:", 16, row2Y + 3);
            _cmbEntity = MakeFilterCombo(60, row2Y, 160);
            _cmbEntity.SelectedIndexChanged += (s, e) => ApplyFilter();

            var lblSrc = MakeSmallLabel("Source:", 232, row2Y + 3);
            _cmbSource = MakeFilterCombo(278, row2Y, 150);
            _cmbSource.SelectedIndexChanged += (s, e) => ApplyFilter();

            var lblEvt = MakeSmallLabel("Event:", 440, row2Y + 3);
            _cmbEvent = MakeFilterCombo(482, row2Y, 170);
            _cmbEvent.SelectedIndexChanged += (s, e) => ApplyFilter();

            var lblSearch = MakeSmallLabel("Search:", 666, row2Y + 3);
            _txtSearch = new TextBox
            {
                Location = new Point(714, row2Y),
                Width = 240,
                Font = T.Label()
            };
            _txtSearch.TextChanged += (s, e) => ApplyFilter();

            bar.Controls.AddRange(new Control[]
            {
                _chkError, _chkWarn, _chkInfo,
                lblEnt, _cmbEntity, lblSrc, _cmbSource, lblEvt, _cmbEvent,
                lblSearch, _txtSearch
            });

            _chkError.CheckedChanged += (s, e) => ApplyFilter();
            _chkWarn.CheckedChanged += (s, e) => ApplyFilter();
            _chkInfo.CheckedChanged += (s, e) => ApplyFilter();
            return bar;
        }

        private static CheckBox MakeLevelCheck(string text, Color color, int x, int y)
        {
            return new CheckBox
            {
                Text = text,
                Location = new Point(x, y),
                AutoSize = true,
                Checked = true,
                ForeColor = color,
                Font = T.LabelBold(),
                BackColor = Color.Transparent,
                UseVisualStyleBackColor = false
            };
        }

        private static Label MakeSmallLabel(string text, int x, int y)
        {
            return new Label
            {
                Text = text,
                Location = new Point(x, y),
                AutoSize = true,
                ForeColor = T.TextMuted,
                Font = T.Label(),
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
                Font = T.Label(),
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
                BackColor = T.Surface
            };
            row.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 230));
            row.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            row.RowStyles.Add(new RowStyle(SizeType.Percent, 100));

            _sidebar = new SessionSidebar();
            _sidebar.SessionChanged += s => { _selectedSession = s; ApplyFilter(); };
            row.Controls.Add(_sidebar, 0, 0);

            // Right side: list on top, detail pinned to bottom
            var right = new Panel { Dock = DockStyle.Fill, BackColor = T.Surface };
            right.Controls.Add(BuildList());
            right.Controls.Add(BuildDetail());
            row.Controls.Add(right, 1, 0);
            return row;
        }

        private Panel BuildStatusBar()
        {
            var bar = new Panel { Dock = DockStyle.Fill, BackColor = T.Surface };
            bar.Paint += (s, e) => Gdi.DrawTopBorder(e.Graphics, bar.ClientRectangle, T.Border);
            _lblStatus = new Label
            {
                Text = "Ready",
                AutoSize = true,
                Location = new Point(16, 6),
                ForeColor = T.TextMuted,
                BackColor = Color.Transparent
            };
            bar.Controls.Add(_lblStatus);
            return bar;
        }
        #endregion

        // ════════════════════════════════════════════════════════════════════════
        #region 10. LIST (owner-draw, 9 columns)
        // ════════════════════════════════════════════════════════════════════════
        private Panel BuildList()
        {
            var host = new Panel { Dock = DockStyle.Fill, BackColor = T.Surface, Padding = new Padding(0) };

            _list = new ListView
            {
                Dock = DockStyle.Fill,
                View = View.Details,
                FullRowSelect = true,
                GridLines = false,
                HideSelection = false,
                MultiSelect = false,
                OwnerDraw = true,
                BorderStyle = BorderStyle.None,
                BackColor = T.Surface,
                Font = T.Label()
            };

            // 9 columns — wide enough for the typical screen
            _list.Columns.Add("Time", 80);
            _list.Columns.Add("Severity", 80);
            _list.Columns.Add("Entity", 130);
            _list.Columns.Add("Source", 120);
            _list.Columns.Add("Event", 130);
            _list.Columns.Add("Message", 440);
            _list.Columns.Add("Column", 110);
            _list.Columns.Add("Dur", 60);
            _list.Columns.Add("Rows", 60);

            _list.DrawColumnHeader += OnDrawColumnHeader;
            _list.DrawSubItem += OnDrawSubItem;
            _list.SelectedIndexChanged += (s, e) => OnSelectedEntryChanged();

            host.Controls.Add(_list);
            return host;
        }

        private void OnDrawColumnHeader(object sender, DrawListViewColumnHeaderEventArgs e)
        {
            using (var bg = new SolidBrush(Color.FromArgb(250, 250, 250)))
                e.Graphics.FillRectangle(bg, e.Bounds);
            using (var pen = new Pen(T.Border))
                e.Graphics.DrawLine(pen, e.Bounds.Left, e.Bounds.Bottom - 1,
                    e.Bounds.Right, e.Bounds.Bottom - 1);

            var rect = new Rectangle(e.Bounds.Left + 8, e.Bounds.Top,
                e.Bounds.Width - 8, e.Bounds.Height);
            TextRenderer.DrawText(e.Graphics, e.Header.Text, T.LabelSmallBold(),
                rect, T.TextMuted,
                TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis);
        }

        private void OnDrawSubItem(object sender, DrawListViewSubItemEventArgs e)
        {
            var entry = e.Item.Tag as PipelineEntry;
            if (entry == null) { e.DrawDefault = true; return; }

            bool selected = e.Item.Selected;
            Color rowBg;
            if (selected) rowBg = T.RowSelected;
            else if (IsErrorSev(entry.Severity)) rowBg = T.ErrorRowTint;
            else if (IsWarnSev(entry.Severity)) rowBg = T.WarnRowTint;
            else rowBg = e.ItemIndex % 2 == 0 ? T.Surface : T.RowAlt;

            using (var b = new SolidBrush(rowBg)) e.Graphics.FillRectangle(b, e.Bounds);

            var g = e.Graphics;
            Gdi.EnableHighQualityText(g);
            var textRect = new Rectangle(e.Bounds.Left + 8, e.Bounds.Top,
                e.Bounds.Width - 16, e.Bounds.Height);
            var flags = TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis;

            switch (e.ColumnIndex)
            {
                case 0: // Time
                    TextRenderer.DrawText(g, entry.CreatedAt == DateTime.MinValue
                        ? "--" : entry.CreatedAt.ToString("HH:mm:ss.fff"),
                        T.Mono(), textRect, T.TextMuted, flags);
                    break;

                case 1: // Severity
                    DrawSeverityPill(g, e.Bounds, entry.Severity);
                    break;

                case 2: // Entity
                    TextRenderer.DrawText(g, entry.EntityKey ?? "", T.Label(), textRect, T.Text, flags);
                    break;

                case 3: // Source
                    TextRenderer.DrawText(g, entry.SourceKey ?? "", T.Label(), textRect, T.TextMuted, flags);
                    break;

                case 4: // Event
                    if (!string.IsNullOrEmpty(entry.EventType))
                    {
                        var pillRect = new Rectangle(e.Bounds.Left + 6, e.Bounds.Top + 4,
                            e.Bounds.Width - 12, e.Bounds.Height - 8);
                        Gdi.DrawChip(g, pillRect, entry.EventType, T.Mono(), T.TextMuted);
                    }
                    break;

                case 5: // Message
                    TextRenderer.DrawText(g, entry.Message ?? "", T.Label(), textRect, T.Text, flags);
                    break;

                case 6: // Column
                    if (!string.IsNullOrEmpty(entry.ColumnKey))
                        TextRenderer.DrawText(g, entry.ColumnKey, T.Mono(), textRect, T.TextSubtle, flags);
                    break;

                case 7: // Duration
                    if (entry.DurationMs.HasValue)
                        TextRenderer.DrawText(g, entry.DurationMs.Value + "ms",
                            T.Mono(), textRect, T.TextMuted,
                            TextFormatFlags.Right | TextFormatFlags.VerticalCenter);
                    break;

                case 8: // Rows
                    if (entry.RowCount.HasValue)
                        TextRenderer.DrawText(g, entry.RowCount.Value.ToString("N0"),
                            T.Mono(), textRect, T.TextMuted,
                            TextFormatFlags.Right | TextFormatFlags.VerticalCenter);
                    break;
            }

            using (var pen = new Pen(Color.FromArgb(240, 240, 240)))
                g.DrawLine(pen, e.Bounds.Left, e.Bounds.Bottom - 1,
                    e.Bounds.Right, e.Bounds.Bottom - 1);
        }

        private static void DrawSeverityPill(Graphics g, Rectangle bounds, string severity)
        {
            Color c = ColorForSeverity(severity);
            var rect = new Rectangle(bounds.Left + 8, bounds.Top + 4, 64, bounds.Height - 8);
            Gdi.DrawPill(g, rect, c, severity ?? "", T.BadgeFont());
        }

        private static Color ColorForSeverity(string sev)
        {
            switch ((sev ?? "").Trim().ToUpperInvariant())
            {
                case "ERROR": return T.Error;
                case "CRITICAL": return T.Critical;
                case "WARN":
                case "WARNING": return T.Warn;
                case "INFO": return T.Info;
                default: return T.Debug;
            }
        }

        private static bool IsErrorSev(string s) =>
            string.Equals(s, "ERROR", StringComparison.OrdinalIgnoreCase) ||
            string.Equals(s, "CRITICAL", StringComparison.OrdinalIgnoreCase);

        private static bool IsWarnSev(string s) =>
            string.Equals(s, "WARN", StringComparison.OrdinalIgnoreCase) ||
            string.Equals(s, "WARNING", StringComparison.OrdinalIgnoreCase);
        #endregion

        // ════════════════════════════════════════════════════════════════════════
        #region 11. DETAIL
        // ════════════════════════════════════════════════════════════════════════
        private Panel BuildDetail()
        {
            var panel = new Panel
            {
                Dock = DockStyle.Bottom,
                Height = 150,
                BackColor = T.Surface,
                Padding = new Padding(12, 8, 12, 8)
            };
            panel.Paint += (s, e) => Gdi.DrawTopBorder(e.Graphics, panel.ClientRectangle, T.Border);

            var header = new Panel { Dock = DockStyle.Top, Height = 28, BackColor = Color.Transparent };
            var lbl = new Label
            {
                Text = "Selected event",
                AutoSize = true,
                Location = new Point(0, 6),
                ForeColor = T.TextMuted,
                Font = T.LabelSmall(),
                BackColor = Color.Transparent
            };
            _btnCopy = new Button
            {
                Text = "Copy",
                Location = new Point(90, 2),
                Width = 70,
                Height = 24,
                FlatStyle = FlatStyle.System
            };
            _btnCopy.Click += (s, e) => CopySelectedLine();
            header.Controls.Add(lbl);
            header.Controls.Add(_btnCopy);

            _txtDetail = new TextBox
            {
                Dock = DockStyle.Fill,
                Multiline = true,
                ReadOnly = true,
                ScrollBars = ScrollBars.Vertical,
                Font = T.Mono(),
                BackColor = Color.FromArgb(252, 252, 252),
                ForeColor = T.Text,
                WordWrap = true,
                BorderStyle = BorderStyle.FixedSingle
            };

            panel.Controls.Add(_txtDetail);
            panel.Controls.Add(header);
            return panel;
        }
        #endregion

        // ════════════════════════════════════════════════════════════════════════
        #region 12. LIFECYCLE (load, filter, render)
        // ════════════════════════════════════════════════════════════════════════
        private void LoadDataAsync()
        {
            if (!_available) return;

            _lblStatus.Text = "Loading pipeline events…";
            _btnRefresh.Enabled = false;
            _btnExport.Enabled = false;
            _list.Items.Clear();
            _txtDetail.Clear();

            var dbRef = _db;
            var logRef = _log;

            Task.Run(() =>
            {
                List<PipelineEntry> loaded;
                try { loaded = DbReader.LoadRecent(dbRef, logRef, maxDays: 14, maxRows: 5000); }
                catch { loaded = new List<PipelineEntry>(); }

                RunOnUiThread(() => OnDataLoaded(loaded));
            });
        }

        /// <summary>
        /// Marshals a callback onto this control's UI thread. Safe even if the control is
        /// not yet handle-created or has been disposed between Task.Run and callback.
        /// </summary>
        private void RunOnUiThread(Action callback)
        {
            if (!IsHandleCreated) return;
            try
            {
                if (InvokeRequired) BeginInvoke(callback);
                else callback();
            }
            catch
            {
                // [CLEANUP] Control disposed while Task was in flight — no-op.
            }
        }

        private void OnDataLoaded(List<PipelineEntry> loaded)
        {
            _allEntries = loaded;
            _sessions = DbReader.BuildSessionList(loaded);

            _btnRefresh.Enabled = true;
            _btnExport.Enabled = true;

            PopulateFilters();
            _sidebar.SetSessions(_sessions);
            _selectedSession = _sidebar.SelectedSession;

            UpdateStatsBar();
            ApplyFilter();
            _lblStatus.Text = "Loaded.";
        }

        private void UpdateStatsBar()
        {
            int err = _allEntries.Count(IsErrorEntry);
            int warn = _allEntries.Count(IsWarnEntry);
            int info = _allEntries.Count - err - warn;

            _statTotal.Text = $"{_allEntries.Count:N0} events  ·  {_sessions.Count} session(s)";
            _statCntErr.Text = err.ToString();
            _statCntWarn.Text = warn.ToString();
            _statCntInfo.Text = info.ToString();
        }

        private static bool IsErrorEntry(PipelineEntry e) =>
            IsErrorSev(e.Severity);

        private static bool IsWarnEntry(PipelineEntry e) =>
            IsWarnSev(e.Severity);

        private void PopulateFilters()
        {
            _suppressFilterEvent = true;

            var entities = _allEntries
                .Select(e => e.EntityKey)
                .Where(k => !string.IsNullOrEmpty(k))
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .OrderBy(k => k).ToList();
            _cmbEntity.Items.Clear();
            _cmbEntity.Items.Add("All Entities");
            foreach (var k in entities) _cmbEntity.Items.Add(k);
            _cmbEntity.SelectedIndex = 0;

            var sources = _allEntries
                .Select(e => e.SourceKey)
                .Where(k => !string.IsNullOrEmpty(k))
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .OrderBy(k => k).ToList();
            _cmbSource.Items.Clear();
            _cmbSource.Items.Add("All Sources");
            foreach (var k in sources) _cmbSource.Items.Add(k);
            _cmbSource.SelectedIndex = 0;

            var events = _allEntries
                .Select(e => e.EventType)
                .Where(k => !string.IsNullOrEmpty(k))
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .OrderBy(k => k).ToList();
            _cmbEvent.Items.Clear();
            _cmbEvent.Items.Add("All Events");
            foreach (var k in events) _cmbEvent.Items.Add(k);
            _cmbEvent.SelectedIndex = 0;

            _suppressFilterEvent = false;
        }

        private void ApplyFilter()
        {
            if (_suppressFilterEvent) return;
            if (_allEntries == null) return;

            IEnumerable<PipelineEntry> q = _allEntries;

            if (_selectedSession != null)
                q = q.Where(e => string.Equals(e.SessionId, _selectedSession.SessionId, StringComparison.Ordinal));

            var allowed = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            if (_chkError.Checked) { allowed.Add("ERROR"); allowed.Add("CRITICAL"); }
            if (_chkWarn.Checked) { allowed.Add("WARN"); allowed.Add("WARNING"); }
            if (_chkInfo.Checked) { allowed.Add("INFO"); }
            q = q.Where(e => allowed.Contains(e.Severity ?? "INFO"));

            if (_cmbEntity.SelectedIndex > 0)
            {
                string entity = _cmbEntity.SelectedItem.ToString();
                q = q.Where(e => string.Equals(e.EntityKey, entity, StringComparison.OrdinalIgnoreCase));
            }
            if (_cmbSource.SelectedIndex > 0)
            {
                string src = _cmbSource.SelectedItem.ToString();
                q = q.Where(e => string.Equals(e.SourceKey, src, StringComparison.OrdinalIgnoreCase));
            }
            if (_cmbEvent.SelectedIndex > 0)
            {
                string evt = _cmbEvent.SelectedItem.ToString();
                q = q.Where(e => string.Equals(e.EventType, evt, StringComparison.OrdinalIgnoreCase));
            }

            string needle = _txtSearch.Text?.Trim();
            if (!string.IsNullOrEmpty(needle))
                q = q.Where(e => (e.Message ?? "").IndexOf(needle, StringComparison.OrdinalIgnoreCase) >= 0);

            _currentView = q.ToList();
            RenderList();
        }

        private void RenderList()
        {
            _list.BeginUpdate();
            _list.Items.Clear();
            foreach (var e in _currentView)
            {
                var li = new ListViewItem(new[] { "", "", "", "", "", "", "", "", "" });
                li.Tag = e;
                _list.Items.Add(li);
            }
            _list.EndUpdate();

            _lblStatus.Text = _list.Items.Count == 0
                ? "No entries match the current filter."
                : $"Showing {_list.Items.Count:N0} of {_allEntries.Count:N0} events.";
        }

        private void OnSelectedEntryChanged()
        {
            if (_list.SelectedItems.Count == 0) { _txtDetail.Clear(); return; }
            var e = _list.SelectedItems[0].Tag as PipelineEntry;
            if (e == null) { _txtDetail.Clear(); return; }

            // Print the row as a key-value block — easier to scan than a single line
            var sb = new StringBuilder();
            sb.AppendLine($"LOG_ID    : {e.LogId}");
            sb.AppendLine($"Time      : {(e.CreatedAt == DateTime.MinValue ? "--" : e.CreatedAt.ToString("yyyy-MM-dd HH:mm:ss.fff"))}");
            sb.AppendLine($"Session   : {e.SessionId}");
            sb.AppendLine($"Severity  : {e.Severity}");
            sb.AppendLine($"Entity    : {e.EntityKey}");
            if (!string.IsNullOrEmpty(e.SourceKey)) sb.AppendLine($"Source    : {e.SourceKey}");
            sb.AppendLine($"Event     : {e.EventType}");
            sb.AppendLine();
            sb.AppendLine("Message:");
            sb.AppendLine("  " + (e.Message ?? ""));
            if (!string.IsNullOrEmpty(e.ColumnKey)) sb.AppendLine("Column   : " + e.ColumnKey);
            if (!string.IsNullOrEmpty(e.RawValue)) sb.AppendLine("Raw      : " + e.RawValue);
            if (!string.IsNullOrEmpty(e.ResolvedValue)) sb.AppendLine("Resolved : " + e.ResolvedValue);
            if (e.RowCount.HasValue) sb.AppendLine("RowCount : " + e.RowCount.Value);
            if (e.DurationMs.HasValue) sb.AppendLine("Duration : " + e.DurationMs.Value + " ms");
            if (!string.IsNullOrEmpty(e.DetailsJson))
            {
                sb.AppendLine();
                sb.AppendLine("Details  : " + e.DetailsJson);
            }
            _txtDetail.Text = sb.ToString();
        }

        private void CopySelectedLine()
        {
            if (string.IsNullOrEmpty(_txtDetail.Text)) return;
            try { Clipboard.SetText(_txtDetail.Text); _lblStatus.Text = "Copied."; }
            catch { /* Clipboard busy — no-op. */ }
        }
        #endregion

        // ════════════════════════════════════════════════════════════════════════
        #region 13. EXPORT
        // ════════════════════════════════════════════════════════════════════════
        // Tab-separated — survives re-opening in Excel without quoting dramas.
        private void ExportCurrentView()
        {
            if (_currentView == null || _currentView.Count == 0)
            {
                MessageBox.Show("Nothing to export — the current view is empty.",
                    "Export", MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }

            using (var dlg = new SaveFileDialog())
            {
                dlg.Filter = "Tab-separated (*.tsv)|*.tsv|Text file (*.txt)|*.txt|All files (*.*)|*.*";
                dlg.FileName = BuildExportFileName();
                if (dlg.ShowDialog(this) != DialogResult.OK) return;

                try
                {
                    using (var sw = new StreamWriter(dlg.FileName, false, Encoding.UTF8))
                    {
                        sw.WriteLine("# MBI Pipeline Log export");
                        sw.WriteLine($"# Generated:  {DateTime.Now:yyyy-MM-dd HH:mm:ss}");
                        sw.WriteLine($"# Session:    {(_selectedSession == null ? "All" : _selectedSession.SessionId)}");
                        sw.WriteLine($"# Entity:     {_cmbEntity.SelectedItem}");
                        sw.WriteLine($"# Source:     {_cmbSource.SelectedItem}");
                        sw.WriteLine($"# Event:      {_cmbEvent.SelectedItem}");
                        sw.WriteLine($"# Search:     {(_txtSearch.Text ?? "")}");
                        sw.WriteLine($"# Rows:       {_currentView.Count:N0}");
                        sw.WriteLine(new string('-', 80));
                        sw.WriteLine("LOG_ID\tCREATED_AT\tSESSION\tSEVERITY\tENTITY\tSOURCE\tEVENT\tMESSAGE\tCOLUMN\tRAW\tRESOLVED\tROWS\tDURATION_MS");

                        foreach (var e in _currentView)
                        {
                            sw.WriteLine(string.Join("\t",
                                e.LogId.ToString(),
                                e.CreatedAt == DateTime.MinValue ? "" : e.CreatedAt.ToString("yyyy-MM-dd HH:mm:ss.fff"),
                                Safe(e.SessionId),
                                Safe(e.Severity),
                                Safe(e.EntityKey),
                                Safe(e.SourceKey),
                                Safe(e.EventType),
                                Safe(e.Message),
                                Safe(e.ColumnKey),
                                Safe(e.RawValue),
                                Safe(e.ResolvedValue),
                                e.RowCount?.ToString() ?? "",
                                e.DurationMs?.ToString() ?? ""));
                        }
                    }
                    _lblStatus.Text = $"Exported {_currentView.Count:N0} events to {Path.GetFileName(dlg.FileName)}.";
                }
                catch (Exception ex)
                {
                    MessageBox.Show("Export failed:\n" + ex.Message,
                        "Export", MessageBoxButtons.OK, MessageBoxIcon.Error);
                }
            }
        }

        // Strip tabs/newlines so the TSV stays well-formed
        private static string Safe(string v) =>
            v == null ? "" : v.Replace('\t', ' ').Replace('\r', ' ').Replace('\n', ' ');

        private string BuildExportFileName()
        {
            var parts = new List<string> { "pipeline-log" };
            if (_selectedSession != null) parts.Add("sess-" + _selectedSession.SessionId.Substring(0, Math.Min(8, _selectedSession.SessionId.Length)));
            if (_cmbEntity.SelectedIndex > 0) parts.Add(SanitizeForFile(_cmbEntity.SelectedItem.ToString()));
            if (_cmbEvent.SelectedIndex > 0) parts.Add(SanitizeForFile(_cmbEvent.SelectedItem.ToString()));
            parts.Add(DateTime.Now.ToString("yyyyMMdd-HHmmss"));
            return string.Join("_", parts) + ".tsv";
        }

        private static string SanitizeForFile(string s)
        {
            var sb = new StringBuilder();
            foreach (var c in s ?? "")
                sb.Append(char.IsLetterOrDigit(c) || c == '-' || c == '_' ? c : '-');
            return sb.ToString();
        }
        #endregion

        // ════════════════════════════════════════════════════════════════════════
        #region 14. SIDEBAR  (custom-drawn session list)
        // ════════════════════════════════════════════════════════════════════════
        private sealed class SessionSidebar : Panel
        {
            private readonly ListBox _list;
            private List<PipelineSessionInfo> _sessions = new List<PipelineSessionInfo>();

            public event Action<PipelineSessionInfo> SessionChanged;
            public PipelineSessionInfo SelectedSession { get; private set; }

            public SessionSidebar()
            {
                Dock = DockStyle.Fill;
                BackColor = T.SidebarBg;

                var header = new Panel
                {
                    Dock = DockStyle.Top,
                    Height = 34,
                    BackColor = T.SidebarBg
                };
                var title = new Label
                {
                    Text = "SESSIONS",
                    AutoSize = true,
                    Location = new Point(14, 10),
                    ForeColor = T.TextMuted,
                    Font = T.LabelSmallBold(),
                    BackColor = Color.Transparent
                };
                header.Controls.Add(title);
                Controls.Add(header);

                _list = new ListBox
                {
                    Dock = DockStyle.Fill,
                    BorderStyle = BorderStyle.None,
                    BackColor = T.SidebarBg,
                    DrawMode = DrawMode.OwnerDrawFixed,
                    ItemHeight = T.SidebarItemHeight,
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

                // Right border
                Paint += (s, e) =>
                {
                    using (var pen = new Pen(T.Border))
                        e.Graphics.DrawLine(pen, Width - 1, 0, Width - 1, Height);
                };
            }

            public void SetSessions(List<PipelineSessionInfo> sessions)
            {
                _sessions = sessions ?? new List<PipelineSessionInfo>();
                _list.Items.Clear();
                _list.Items.Add("All sessions");
                foreach (var s in _sessions) _list.Items.Add(s);

                // ε1 — default to MOST RECENT. Our list is already sorted most-recent-first,
                // so index 1 is the latest session.
                if (_sessions.Count > 0)
                {
                    _list.SelectedIndex = 1;
                    SelectedSession = _sessions[0];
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
                Gdi.EnableHighQualityText(g);

                bool selected = (e.State & DrawItemState.Selected) != 0;
                Color bg = selected ? T.Surface
                    : (e.State & DrawItemState.HotLight) != 0 ? T.SidebarHover
                    : T.SidebarBg;
                using (var b = new SolidBrush(bg)) g.FillRectangle(b, e.Bounds);

                if (selected)
                {
                    using (var accent = new SolidBrush(T.AccentPrimary))
                        g.FillRectangle(accent, e.Bounds.Left, e.Bounds.Top, 3, e.Bounds.Height);
                }

                var titleRect = new Rectangle(e.Bounds.Left + 14, e.Bounds.Top + 6,
                    e.Bounds.Width - 18, 20);
                var subRect = new Rectangle(e.Bounds.Left + 14, e.Bounds.Top + 26,
                    e.Bounds.Width - 18, 18);

                if (e.Index == 0)
                {
                    TextRenderer.DrawText(g, "All sessions", T.LabelBold(), titleRect, T.Text,
                        TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis);
                    TextRenderer.DrawText(g, _sessions.Count + " run(s)", T.LabelSmall(), subRect, T.TextMuted,
                        TextFormatFlags.VerticalCenter);
                }
                else
                {
                    var s = _sessions[e.Index - 1];
                    TextRenderer.DrawText(g, s.ShortLabel, T.LabelBold(), titleRect, T.Text,
                        TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis);

                    var sub = $"{s.Total} event(s)  ·  {s.DurationText}";
                    TextRenderer.DrawText(g, sub, T.LabelSmall(), subRect, T.TextMuted,
                        TextFormatFlags.VerticalCenter);

                    // Error/Warn pills on the right
                    int right = e.Bounds.Right - 10;
                    int y = e.Bounds.Top + 20;
                    if (s.ErrorCount > 0)
                    {
                        DrawCountPill(g, right - 28, y, s.ErrorCount.ToString(), T.Error);
                        right -= 36;
                    }
                    if (s.WarnCount > 0)
                        DrawCountPill(g, right - 28, y, s.WarnCount.ToString(), T.Warn);
                }

                using (var pen = new Pen(Color.FromArgb(236, 236, 236)))
                    g.DrawLine(pen, e.Bounds.Left + 8, e.Bounds.Bottom - 1,
                        e.Bounds.Right - 8, e.Bounds.Bottom - 1);
            }

            private static void DrawCountPill(Graphics g, int x, int y, string text, Color color)
            {
                var rect = new Rectangle(x, y, 28, 16);
                Gdi.DrawPill(g, rect, color, text, new Font("Segoe UI", 8f, FontStyle.Bold));
            }
        }
        #endregion

        // ════════════════════════════════════════════════════════════════════════
        #region 15. LAUNCHER
        // ════════════════════════════════════════════════════════════════════════

        /// <summary>
        /// Opens the viewer in a non-modal window, resolving dependencies automatically
        /// from AddinServices. Use this overload from ribbon buttons / menus.
        /// </summary>
        public static void ShowWindow()
        {
            ShowWindow(null, null);
        }

        /// <summary>
        /// Opens the viewer with explicit dependencies — useful for tests or scenarios
        /// where AddinServices isn't initialised. Pass null for either parameter to fall
        /// back to AddinServices.Get&lt;T&gt;().
        /// </summary>
        public static void ShowWindow(LocalDbManager db, ILoggerService log)
        {
            var form = new Form
            {
                Text = "MBI — Pipeline Log Viewer",
                Width = 1400,
                Height = 820,
                StartPosition = FormStartPosition.CenterScreen,
                MinimizeBox = true,
                MaximizeBox = true,
                ShowInTaskbar = true,
                BackColor = Color.White
            };
            form.Controls.Add(new PipelineLogViewer(db, log));
            form.Show();    // non-modal — can stay open alongside LogViewerPanel
        }
        #endregion
    }
}