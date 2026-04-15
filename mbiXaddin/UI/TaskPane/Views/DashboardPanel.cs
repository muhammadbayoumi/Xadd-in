/* ========================================================================================================
 * FILE: DashboardPanel.cs
 * NAMESPACE: mbiXaddin.UI.TaskPane.Views
 * --------------------------------------------------------------------------------------------------------
 * Dashboard tab content — system health, database metrics, sync status, services.
 * Loads data asynchronously to prevent Excel freezing.
 *
 * DESIGN:
 *   - Implements IActivatable — refreshes on every tab switch.
 *   - All DB queries run on ThreadPool via Task.Run.
 *   - UI updates marshalled back to UI thread.
 *   - Collapsible card sections.
 * ======================================================================================================== */

using mbiXaddin.Core;
using mbiXaddin.Core.Licensing;
using mbiXaddin.Infrastructure.Database;
using mbiXaddin.Infrastructure.Services;
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace mbiXaddin.UI.TaskPane.Views
{
    public sealed class DashboardPanel : UserControl, IActivatable
    {
        private readonly IAddinState _state;
        private readonly LocalDbManager _db;
        private FlowLayoutPanel _flow;
        private bool _isLoading;

        // ── Theme ──
        private static class S
        {
            public static readonly Color Bg = Color.FromArgb(246, 246, 246);
            public static readonly Color Card = Color.White;
            public static readonly Color Border = Color.FromArgb(228, 228, 228);
            public static readonly Color Title = Color.FromArgb(50, 50, 50);
            public static readonly Color Label = Color.FromArgb(115, 115, 115);
            public static readonly Color Value = Color.FromArgb(35, 35, 35);
            public static readonly Color Blue = Color.FromArgb(0, 122, 204);
            public static readonly Color Green = Color.FromArgb(16, 137, 62);
            public static readonly Color Red = Color.FromArgb(205, 49, 49);
            public static readonly Color Orange = Color.FromArgb(215, 130, 20);
            public static readonly Color Dim = Color.FromArgb(155, 155, 155);
            public static readonly Font Lbl = new Font("Segoe UI", 8.75f);
            public static readonly Font Val = new Font("Segoe UI Semibold", 8.75f);
            public static readonly Font Sec = new Font("Segoe UI Semibold", 8.75f);
        }

        // ════════════════════════════════════════════════════════════
        // CONSTRUCTOR
        // ════════════════════════════════════════════════════════════

        public DashboardPanel(IAddinState state, LocalDbManager db)
        {
            _state = state ?? throw new ArgumentNullException(nameof(state));
            _db = db ?? throw new ArgumentNullException(nameof(db));

            Dock = DockStyle.Fill;
            BackColor = S.Bg;

            _flow = new FlowLayoutPanel
            {
                Dock = DockStyle.Fill,
                AutoScroll = true,
                FlowDirection = FlowDirection.TopDown,
                WrapContents = false,
                Padding = new Padding(8, 6, 8, 6),
                BackColor = S.Bg
            };

            // Refresh button
            var bar = new Panel { Width = 370, Height = 30, Margin = new Padding(0, 0, 0, 4) };
            var btn = new Button
            {
                Text = "Refresh",
                Width = 76,
                Height = 25,
                Location = new Point(294, 2),
                FlatStyle = FlatStyle.Flat,
                BackColor = S.Blue,
                ForeColor = Color.White,
                Font = new Font("Segoe UI", 8f, FontStyle.Bold),
                Cursor = Cursors.Hand
            };
            btn.FlatAppearance.BorderSize = 0;
            btn.Click += async (s, e) => await LoadAsync();
            bar.Controls.Add(btn);
            _flow.Controls.Add(bar);

            Controls.Add(_flow);
        }

        // ════════════════════════════════════════════════════════════
        // IActivatable — called every time tab becomes visible
        // ════════════════════════════════════════════════════════════

        public async void OnActivated() => await LoadAsync();

        // ════════════════════════════════════════════════════════════
        // ASYNC LOAD — all DB work on background thread
        // ════════════════════════════════════════════════════════════

        private async Task LoadAsync()
        {
            if (_isLoading) return;
            _isLoading = true;

            var snap = _state.Snapshot;
            var dbInfo = await Task.Run(() => CollectDbMetrics());

            // Marshal back to UI thread (VSTO TaskPane may lack SynchronizationContext)
            if (InvokeRequired)
                BeginInvoke(new Action(() => { RebuildCards(snap, dbInfo); _isLoading = false; }));
            else
            {
                RebuildCards(snap, dbInfo);
                _isLoading = false;
            }
        }
        private DbMetrics CollectDbMetrics()
        {
            var m = new DbMetrics();
            try
            {
                string path = Paths.DatabaseFullPath;
                if (File.Exists(path))
                    m.SizeMb = Math.Round(new FileInfo(path).Length / 1024.0 / 1024.0, 2);

                var all = _db.GetTableNames();
                var data = all.Where(t => !t.StartsWith("_SYS_") && !t.StartsWith("sqlite_")).ToList();
                m.DataTables = data.Count;
                m.SysTables = all.Count(t => t.StartsWith("_SYS_"));

                foreach (var t in data)
                {
                    var r = _db.ExecuteScalar($"SELECT COUNT(*) FROM [{t}];");
                    if (r != null) m.TotalRows += Convert.ToInt64(r);
                }
            }
            catch (Exception ex) { Debug.WriteLine($"[WARN] Dashboard render failed: {ex.Message}"); }
            return m;
        }

        // ════════════════════════════════════════════════════════════
        // REBUILD CARDS
        // ════════════════════════════════════════════════════════════

        private void RebuildCards(AddinSnapshot snap, DbMetrics db)
        {
            _flow.SuspendLayout();

            // Keep toolbar (index 0), remove rest
            while (_flow.Controls.Count > 1)
                _flow.Controls[_flow.Controls.Count - 1].Dispose();

            _flow.Controls.Add(BuildSystemCard(snap));
            _flow.Controls.Add(BuildDatabaseCard(db));
            _flow.Controls.Add(BuildSyncCard(snap));
            _flow.Controls.Add(BuildServicesCard(snap));
            _flow.Controls.Add(BuildInfoCard());

            _flow.ResumeLayout(true);
        }

        // ════════════════════════════════════════════════════════════
        // CARDS
        // ════════════════════════════════════════════════════════════

        private CardPanel BuildSystemCard(AddinSnapshot snap)
        {
            bool online = snap.IsOnline;
            string tier = snap.User?.Tier.ToString() ?? "Unknown";
            string status = snap.User?.Status.ToString() ?? "None";
            bool active = snap.IsLicenseActive;

            var card = new CardPanel("SYSTEM STATUS", 370);
            card.AddRow("Network", online ? "● Online" : "● Offline", online ? S.Green : S.Red);
            card.AddRow("License", $"{tier}  ·  {status}", active ? S.Green : status == "Expired" ? S.Orange : S.Red);
            card.AddRow("Region", snap.User?.RegionCode ?? "GLOBAL", S.Value);
            card.AddRow("Boot", snap.SystemBootState.ToString(),
                snap.SystemBootState == BootStatus.Ready ? S.Green : S.Orange);
            return card;
        }

        private CardPanel BuildDatabaseCard(DbMetrics m)
        {
            var card = new CardPanel("DATABASE", 370);
            card.AddRow("Size", $"{m.SizeMb:N2} MB", S.Value);
            card.AddRow("Data Tables", m.DataTables.ToString(), S.Blue);
            card.AddRow("Total Rows", m.TotalRows.ToString("N0"), S.Value);
            card.AddRow("System Tables", m.SysTables.ToString(), S.Dim);
            return card;
        }

        private CardPanel BuildSyncCard(AddinSnapshot snap)
        {
            var card = new CardPanel("LAST SYNC", 370);
            var rpt = snap.DataSync.LastReport;

            if (rpt == null)
            {
                string s = snap.DataSync.Status == DataSyncStatus.Running ? "● In Progress"
                         : snap.DataSync.Status == DataSyncStatus.Failed ? "● Failed"
                         : "No sync this session";
                Color c = snap.DataSync.Status == DataSyncStatus.Failed ? S.Red
                        : snap.DataSync.Status == DataSyncStatus.Running ? S.Orange : S.Dim;
                card.AddRow("Status", s, c);
                if (!string.IsNullOrEmpty(snap.DataSync.Error))
                    card.AddRow("Error", Trunc(snap.DataSync.Error, 55), S.Red);
                return card;
            }

            string st = rpt.IsAborted ? "● Aborted" : rpt.Failed > 0 ? "● Partial" : "● Success";
            Color sc = rpt.IsAborted ? S.Orange : rpt.Failed > 0 ? S.Red : S.Green;

            card.AddRow("Status", st, sc);
            card.AddRow("Time", rpt.FinishedAt?.ToLocalTime().ToString("dd MMM, hh:mm tt") ?? "—", S.Value);
            card.AddRow("Duration", $"{rpt.Duration.TotalSeconds:F1}s", S.Value);

            var parts = new List<string>();
            if (rpt.SourcesSynced > 0) parts.Add($"{rpt.SourcesSynced} synced");
            if (rpt.SourcesUnchanged > 0) parts.Add($"{rpt.SourcesUnchanged} unchanged");
            if (rpt.SourcesFailed > 0) parts.Add($"{rpt.SourcesFailed} failed");
            if (parts.Count > 0) card.AddRow("Sources", string.Join(", ", parts), S.Value);

            return card;
        }

        private CardPanel BuildServicesCard(AddinSnapshot snap)
        {
            var card = new CardPanel("SERVICES", 370);

            card.AddRow("License", Dot(snap.LicenseCheck.Status == LicenseSyncStatus.Succeeded, "Verified",
                snap.LicenseCheck.Status == LicenseSyncStatus.Running ? "Checking..." :
                snap.LicenseCheck.Status == LicenseSyncStatus.Failed ? "Failed" : "Pending"),
                snap.LicenseCheck.Status == LicenseSyncStatus.Succeeded ? S.Green :
                snap.LicenseCheck.Status == LicenseSyncStatus.Failed ? S.Red : S.Orange);

            bool ico = snap.IconState == IconSyncStatus.UpToDate || snap.IconState == IconSyncStatus.Succeeded;
            card.AddRow("Icons", ico ? $"● v{snap.IconVersion}" : $"● {snap.IconState}",
                ico ? S.Green : snap.IconState == IconSyncStatus.Error ? S.Red : S.Orange);

            card.AddRow("Updates",
                snap.UpdateState == UpdateStatus.Idle ? $"● v{Identity.Version}" :
                snap.UpdateState == UpdateStatus.UpdateAvailable ? $"● v{snap.NewVersion}" :
                $"● {snap.UpdateState}",
                snap.UpdateState == UpdateStatus.Idle ? S.Green :
                snap.UpdateState == UpdateStatus.UpdateAvailable ? S.Blue :
                snap.UpdateState == UpdateStatus.Error ? S.Red : S.Orange);

            card.AddRow("Data",
                snap.DataSync.Status == DataSyncStatus.Succeeded ? "● Synced" :
                snap.DataSync.Status == DataSyncStatus.Failed ? "● Failed" :
                snap.DataSync.Status == DataSyncStatus.Running ? "● Running" : "● Idle",
                snap.DataSync.Status == DataSyncStatus.Succeeded ? S.Green :
                snap.DataSync.Status == DataSyncStatus.Failed ? S.Red :
                snap.DataSync.Status == DataSyncStatus.Running ? S.Orange : S.Dim);

            return card;
        }

        private CardPanel BuildInfoCard()
        {
            var card = new CardPanel("ADD-IN", 370);
            card.AddRow("Name", Identity.ToolName, S.Value);
            card.AddRow("Version", $"v{Identity.Version}", S.Blue);
            card.AddRow("Publisher", Identity.CompanyName, S.Dim);
            return card;
        }

        // ════════════════════════════════════════════════════════════
        // HELPERS
        // ════════════════════════════════════════════════════════════

        private static string Dot(bool ok, string yes, string no) => ok ? $"● {yes}" : $"● {no}";
        private static string Trunc(string s, int m) => string.IsNullOrEmpty(s) ? "" : s.Length <= m ? s : s.Substring(0, m) + "...";

        private sealed class DbMetrics
        {
            public double SizeMb;
            public int DataTables;
            public int SysTables;
            public long TotalRows;
        }

        // ════════════════════════════════════════════════════════════
        // COLLAPSIBLE CARD
        // ════════════════════════════════════════════════════════════

        internal sealed class CardPanel : Panel
        {
            private readonly Panel _header;
            private readonly TableLayoutPanel _body;
            private readonly Label _lblTitle;
            private bool _collapsed;
            private int _rows;
            private const int RH = 23;
            private const int HH = 32;

            public CardPanel(string title, int w)
            {
                Width = w;
                Margin = new Padding(0, 0, 0, 6);
                BackColor = S.Card;

                _header = new Panel
                {
                    Dock = DockStyle.Top,
                    Height = HH,
                    BackColor = Color.FromArgb(251, 251, 251),
                    Cursor = Cursors.Hand
                };

                _lblTitle = new Label
                {
                    Text = "▾  " + title,
                    Dock = DockStyle.Fill,
                    Font = S.Sec,
                    ForeColor = S.Title,
                    TextAlign = ContentAlignment.MiddleLeft,
                    Padding = new Padding(10, 0, 0, 0)
                };
                _lblTitle.Click += (s, e) => Toggle();
                _header.Click += (s, e) => Toggle();

                var sep = new Panel { Dock = DockStyle.Top, Height = 1, BackColor = S.Border };

                _body = new TableLayoutPanel
                {
                    Dock = DockStyle.Top,
                    AutoSize = false,
                    ColumnCount = 2,
                    Padding = new Padding(12, 5, 12, 5),
                    BackColor = S.Card
                };
                _body.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 95));
                _body.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));

                _header.Controls.Add(_lblTitle);
                Controls.Add(_body);
                Controls.Add(sep);
                Controls.Add(_header);

                Paint += (s, e) =>
                {
                    using (var pen = new Pen(S.Border))
                    using (var path = RRect(new Rectangle(0, 0, Width - 1, Height - 1), 4))
                    {
                        e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
                        e.Graphics.DrawPath(pen, path);
                    }
                };
            }

            public void AddRow(string label, string value, Color vc)
            {
                _body.RowCount = _rows + 1;
                _body.RowStyles.Add(new RowStyle(SizeType.Absolute, RH));
                _body.Controls.Add(new Label
                {
                    Text = label,
                    Dock = DockStyle.Fill,
                    Font = S.Lbl,
                    ForeColor = S.Label,
                    TextAlign = ContentAlignment.MiddleLeft,
                    Margin = Padding.Empty
                }, 0, _rows);
                _body.Controls.Add(new Label
                {
                    Text = value,
                    Dock = DockStyle.Fill,
                    Font = S.Val,
                    ForeColor = vc,
                    TextAlign = ContentAlignment.MiddleLeft,
                    AutoEllipsis = true,
                    Margin = Padding.Empty
                }, 1, _rows);
                _rows++;
                RecalcHeight();
            }

            private void Toggle()
            {
                _collapsed = !_collapsed;
                _body.Visible = !_collapsed;
                string raw = _lblTitle.Text.Substring(3);
                _lblTitle.Text = (_collapsed ? "▸  " : "▾  ") + raw;
                RecalcHeight();
            }

            private void RecalcHeight()
            {
                int bh = (_rows * RH) + 10;
                _body.Height = bh;
                Height = _collapsed ? HH + 1 : HH + 1 + bh;
            }

            private static GraphicsPath RRect(Rectangle r, int rad)
            {
                var p = new GraphicsPath();
                int d = rad * 2;
                p.AddArc(r.X, r.Y, d, d, 180, 90);
                p.AddArc(r.Right - d, r.Y, d, d, 270, 90);
                p.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90);
                p.AddArc(r.X, r.Bottom - d, d, d, 90, 90);
                p.CloseFigure();
                return p;
            }
        }
    }
}