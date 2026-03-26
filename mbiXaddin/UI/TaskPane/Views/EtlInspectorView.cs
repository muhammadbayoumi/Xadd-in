/* ========================================================================================================
 * FILE: EtlInspectorView.cs
 * NAMESPACE: mbiXaddin.UI.TaskPane.Views
 * --------------------------------------------------------------------------------------------------------
 * ETL Inspector — forensic view of the complete data pipeline per entity.
 *
 * SECTIONS:
 *   1. Entity Definition   — type, strategy, license, PK, column count
 *   2. Sources + Sync State— URL, region, version, license, last sync status/time/rows
 *   3. Column Mappings      — source→target with flags [PK][REQ][PRICE], transforms, match mode
 *   4. Engine Columns       — semantic roles for calculation engines
 *   5. Pipeline Steps       — step-by-step flow description
 *   6. Last Sync Report     — forensic events from _SYS_PIPELINE_LOG
 *      6a. Health Summary   — INFO/WARN/ERROR counts + duration + rows
 *      6b. Issues           — warnings and errors highlighted first
 *      6c. Event Timeline   — every event with icons, timestamps, values
 *
 * DATA SOURCES:
 *   MetadataRegistry  → entity metadata, columns, sources, mappings
 *   PipelineLogger    → last sync events from _SYS_PIPELINE_LOG
 *   LocalDbManager    → sync state from _SYS_SYNC_STATE
 * ======================================================================================================== */

using mbiXaddin.Core.Entities;
using mbiXaddin.Core.Models;
using mbiXaddin.Infrastructure.Database;
using mbiXaddin.Infrastructure.Pipeline;
using mbiXaddin.Infrastructure.Services;
using System;
using System.Collections.Generic;
using System.Data;
using System.Drawing;
using System.Linq;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace mbiXaddin.UI.TaskPane.Views
{
    public sealed class EtlInspectorView : UserControl, IActivatable
    {
        private readonly MetadataRegistry _registry;
        private readonly PipelineLogger _pipeLog;
        private readonly LocalDbManager _db;

        private readonly ComboBox _cmbEntity;
        private readonly Panel _contentPanel;
        private readonly Label _spinner;
        private bool _loading;

        private static readonly Color CSuccess = Color.FromArgb(16, 137, 62);
        private static readonly Color CWarn = Color.FromArgb(215, 130, 20);
        private static readonly Color CError = Color.FromArgb(205, 49, 49);
        private static readonly Color CInfo = SystemColors.Highlight;
        private static readonly Color CMuted = SystemColors.GrayText;
        private static readonly Color CText = SystemColors.ControlText;
        private static readonly Color CAccent = Color.FromArgb(120, 120, 180);

        // ════════════════════════════════════════════════════════════
        // CONSTRUCTOR
        // ════════════════════════════════════════════════════════════

        public EtlInspectorView(MetadataRegistry registry, PipelineLogger pipeLog = null, LocalDbManager db = null)
        {
            _registry = registry ?? throw new ArgumentNullException(nameof(registry));
            _pipeLog = pipeLog;
            _db = db;

            Dock = DockStyle.Fill;
            BackColor = SystemColors.Window;

            var header = new Panel
            {
                Dock = DockStyle.Top,
                Height = 50,
                Padding = new Padding(12, 8, 12, 4),
                BackColor = SystemColors.Window
            };
            header.Controls.Add(new Label
            {
                Text = "Entity:",
                Location = new Point(12, 14),
                AutoSize = true,
                Font = SystemFonts.MessageBoxFont,
                ForeColor = CText
            });
            _cmbEntity = new ComboBox
            {
                Location = new Point(60, 11),
                Width = 260,
                DropDownStyle = ComboBoxStyle.DropDownList,
                Font = SystemFonts.MessageBoxFont,
                FlatStyle = FlatStyle.System
            };
            _cmbEntity.SelectedIndexChanged += async (s, e) => await LoadEntityAsync();
            header.Controls.Add(_cmbEntity);

            var sep = new Panel { Dock = DockStyle.Top, Height = 1, BackColor = SystemColors.ControlLight };

            _spinner = new Label
            {
                Text = "\u25cf  Loading...",
                Dock = DockStyle.Fill,
                TextAlign = ContentAlignment.MiddleCenter,
                Font = new Font(SystemFonts.MessageBoxFont.FontFamily, 11f),
                ForeColor = CInfo,
                Visible = false
            };

            _contentPanel = new Panel
            {
                Dock = DockStyle.Fill,
                AutoScroll = true,
                Padding = new Padding(12, 8, 12, 8),
                BackColor = SystemColors.Window
            };

            Controls.Add(_contentPanel);
            Controls.Add(_spinner);
            Controls.Add(sep);
            Controls.Add(header);
        }

        public async void OnActivated() => await LoadEntityListAsync();

        private async Task LoadEntityListAsync()
        {
            if (_loading) return;
            _loading = true;

            var entities = await Task.Run(() =>
            {
                try { return _registry.GetAll().OrderBy(c => c.EntityKey).Select(c => c.EntityKey).ToList(); }
                catch { return new List<string>(); }
            });

            Action ui = () =>
            {
                _cmbEntity.Items.Clear();
                foreach (var e in entities) _cmbEntity.Items.Add(e);
                if (_cmbEntity.Items.Count > 0) _cmbEntity.SelectedIndex = 0;
                else ShowMsg("No entities found. Run a data sync first.");
                _loading = false;
            };
            if (InvokeRequired) BeginInvoke(ui); else ui();
        }

        private async Task LoadEntityAsync()
        {
            if (_loading) return;
            string key = _cmbEntity.SelectedItem?.ToString();
            if (string.IsNullOrEmpty(key)) return;
            _loading = true;
            Spin(true);
            var data = await Task.Run(() => Collect(key));
            Action ui = () => { Build(data); Spin(false); _loading = false; };
            if (InvokeRequired) BeginInvoke(ui); else ui();
        }

        private void Spin(bool on)
        {
            Action a = () => { _spinner.Visible = on; _contentPanel.Visible = !on; };
            if (InvokeRequired) BeginInvoke(a); else a();
        }

        private void ShowMsg(string msg)
        {
            _contentPanel.Controls.Clear();
            _contentPanel.Controls.Add(new Label
            {
                Text = msg,
                Dock = DockStyle.Fill,
                TextAlign = ContentAlignment.TopLeft,
                Font = SystemFonts.MessageBoxFont,
                ForeColor = CMuted,
                Padding = new Padding(12)
            });
        }

        // ════════════════════════════════════════════════════════════
        // DATA COLLECTION
        // ════════════════════════════════════════════════════════════

        private D Collect(string entityKey)
        {
            var d = new D { EntityKey = entityKey };
            try
            {
                var ctx = _registry.Get(entityKey);
                if (ctx == null) { d.Error = "Entity not found in registry."; return d; }

                var def = ctx.Definition;
                d.DisplayName = def?.DISPLAY_NAME ?? entityKey;
                d.EntityType = def?.ENTITY_TYPE?.ToString() ?? "\u2014";
                d.Strategy = def?.STORAGE_STRATEGY.ToString() ?? "\u2014";
                d.LicenseTier = def?.LICENSE_TIER.ToString() ?? "\u2014";
                d.BusinessDomain = def?.BUSINESS_DOMAIN?.ToString() ?? "\u2014";
                d.IsActive = ctx.IsActive;
                d.ColumnCount = ctx.HasColumns ? ctx.Columns.Count : 0;
                d.ParentKey = def?.PARENT_KEY ?? "\u2014";
                var pk = ctx.PrimaryKeyColumn;
                d.PrimaryKey = pk != null ? $"{pk.ATTRIBUTE_KEY} ({pk.DATA_TYPE})" : "None \u26a0";

                // Sources + sync state
                if (ctx.Sources != null)
                    foreach (var src in ctx.Sources)
                    {
                        var si = new SI
                        {
                            SourceKey = src.SOURCE_KEY,
                            ProfileKey = src.PROFILE_KEY,
                            Region = string.IsNullOrEmpty(src.SOURCE_REGION) ? "GLOBAL" : src.SOURCE_REGION,
                            Uri = src.SOURCE_URI ?? "\u2014",
                            Version = src.VERSION_TAG ?? "\u2014",
                            License = src.MIN_LICENSE_REQ.ToString(),
                            IsActive = src.IS_ACTIVE,
                            Label = src.DISPLAY_LABEL ?? src.SOURCE_KEY
                        };
                        if (_db != null)
                        {
                            try
                            {
                                var st = _db.GetSyncState(entityKey, src.SOURCE_KEY);
                                if (st != null)
                                {
                                    si.SyncStatus = st.SyncStatus ?? "\u2014";
                                    si.SyncedAt = st.SyncedAt?.ToString("yyyy-MM-dd HH:mm:ss") ?? "Never";
                                    si.RowCount = st.RowCount;
                                    si.SchemaHash = st.SchemaHash != null && st.SchemaHash.Length >= 8
                                        ? st.SchemaHash.Substring(0, 8) : "\u2014";
                                }
                                else { si.SyncStatus = "NEVER_SYNCED"; si.SyncedAt = "Never"; }
                            }
                            catch { si.SyncStatus = "READ_ERROR"; }
                        }
                        d.Sources.Add(si);
                    }

                // Mappings
                if (ctx.Maps != null)
                    foreach (var kv in ctx.Maps)
                    {
                        if (kv.Value == null) continue;
                        foreach (var map in kv.Value)
                        {
                            var col = ctx.GetColumn(map.TARGET_ATTRIBUTE_KEY);
                            d.Mappings.Add(new MI
                            {
                                ProfileKey = kv.Key,
                                TargetCol = map.TARGET_ATTRIBUTE_KEY,
                                SourceType = map.SOURCE_TYPE.ToString(),
                                MatchMode = map.MATCH_MODE.ToString(),
                                Expression = map.SOURCE_EXPRESSION ?? "\u2014",
                                Transform = map.TRANSFORM_CHAIN ?? "\u2014",
                                HasTransform = map.HasTransform,
                                DataType = col?.DATA_TYPE.ToString() ?? "?",
                                IsPk = col?.IS_PK ?? false,
                                IsMandatory = col?.IS_MANDATORY ?? false,
                                SemanticRole = col?.SEMANTIC_ROLE.ToString() ?? "NONE"
                            });
                        }
                    }

                // Engine columns
                if (ctx.HasColumns)
                    foreach (var col in ctx.Columns.OrderBy(c => c.ORDINAL_POS))
                        if (col.SEMANTIC_ROLE != SemanticRole.NONE)
                            d.EngCols.Add(new EC { Column = col.ATTRIBUTE_KEY, Role = col.SEMANTIC_ROLE.ToString(), DataType = col.DATA_TYPE.ToString() });

                // Pipeline log
                if (_pipeLog != null)
                {
                    try
                    {
                        d.Summary = _pipeLog.GetLastSessionSummary(entityKey);
                        var dt = _pipeLog.GetLastSessionEvents(entityKey);
                        if (dt != null)
                            foreach (DataRow row in dt.Rows)
                                d.Events.Add(new PE
                                {
                                    Type = row["EVENT_TYPE"]?.ToString() ?? "",
                                    Sev = row["SEVERITY"]?.ToString() ?? "INFO",
                                    Msg = row["MESSAGE"]?.ToString() ?? "",
                                    Col = row["COLUMN_KEY"] != DBNull.Value ? row["COLUMN_KEY"]?.ToString() : null,
                                    Raw = row["RAW_VALUE"] != DBNull.Value ? row["RAW_VALUE"]?.ToString() : null,
                                    Res = row["RESOLVED_VALUE"] != DBNull.Value ? row["RESOLVED_VALUE"]?.ToString() : null,
                                    Rows = row["ROW_COUNT"] != DBNull.Value ? Convert.ToInt32(row["ROW_COUNT"]) : (int?)null,
                                    Ms = row["DURATION_MS"] != DBNull.Value ? Convert.ToInt32(row["DURATION_MS"]) : (int?)null,
                                    Time = row["CREATED_AT"]?.ToString() ?? ""
                                });
                    }
                    catch { }
                }
            }
            catch (Exception ex) { d.Error = ex.Message; }
            return d;
        }

        // ════════════════════════════════════════════════════════════
        // BUILD UI
        // ════════════════════════════════════════════════════════════

        private void Build(D d)
        {
            _contentPanel.SuspendLayout();
            _contentPanel.Controls.Clear();
            int y = 0;

            if (!string.IsNullOrEmpty(d.Error))
            {
                y = Sec("\u26a0 Error", y); y = Row("Details", d.Error, CError, y);
                _contentPanel.ResumeLayout(true); return;
            }

            // ── 1. Definition ──
            y = Sec("Entity Definition", y);
            y = Row("Entity", d.EntityKey, CInfo, y);
            y = Row("Display", d.DisplayName, CText, y);
            y = Row("Type", d.EntityType, CText, y);
            y = Row("Domain", d.BusinessDomain, CText, y);
            y = Row("Strategy", d.Strategy, d.Strategy == "ReplaceAll" ? CWarn : CText, y);
            y = Row("License", d.LicenseTier, CText, y);
            y = Row("Parent", d.ParentKey, CMuted, y);
            y = Row("PK", d.PrimaryKey, d.PrimaryKey.Contains("\u26a0") ? CError : CText, y);
            y = Row("Columns", d.ColumnCount.ToString(), CText, y);
            y = Row("Active", d.IsActive ? "\u2705 Yes" : "\u274c No", d.IsActive ? CSuccess : CError, y);
            y += 8;

            // ── 2. Sources ──
            y = Sec($"Sources ({d.Sources.Count})", y);
            if (d.Sources.Count == 0)
                y = Row("", "\u26a0 No sources \u2014 table empty after sync.", CWarn, y);
            else foreach (var s in d.Sources)
            {
                Color sc = s.IsActive ? CSuccess : CError;
                y = Row("Source", $"{(s.IsActive ? "\u25cf" : "\u25cb")} {s.Label}", sc, y);
                y = Row("Key", s.SourceKey, CMuted, y);
                y = Row("Profile", s.ProfileKey, CText, y);
                y = Row("Region", s.Region, CText, y);
                y = Row("Version", s.Version, CText, y);
                y = Row("License", s.License, CText, y);
                y = Row("URI", s.Uri.Length > 55 ? s.Uri.Substring(0, 52) + "..." : s.Uri, CMuted, y);
                Color syncC = s.SyncStatus == "SYNCED" ? CSuccess : s.SyncStatus == "NEVER_SYNCED" ? CWarn : CMuted;
                y = Row("Sync", s.SyncStatus ?? "Unknown", syncC, y);
                y = Row("Last Sync", s.SyncedAt ?? "Never", CMuted, y);
                y = Row("Rows", s.RowCount.ToString(), CText, y);
                y = Row("Schema", s.SchemaHash ?? "\u2014", CMuted, y);
                y += 6;
            }
            y += 4;

            // ── 3. Mappings ──
            y = Sec($"Column Mappings ({d.Mappings.Count})", y);
            if (d.Mappings.Count == 0)
                y = Row("", "No mappings defined.", CMuted, y);
            else foreach (var g in d.Mappings.GroupBy(m => m.ProfileKey))
            {
                y = Row("Profile", g.Key, CInfo, y);
                foreach (var m in g)
                {
                    string arrow = m.SourceType == "Constant" ? $"= \"{m.Expression}\""
                        : m.SourceType == "Context" ? $"\u2190 ctx.{m.Expression}"
                        : $"\u2190 \"{m.Expression}\"";
                    string flags = "";
                    if (m.IsPk) flags += " [PK]";
                    if (m.IsMandatory) flags += " [REQ]";
                    if (m.SemanticRole != "NONE") flags += $" [{m.SemanticRole}]";
                    y = Row("", $"{m.TargetCol} ({m.DataType}){flags}  {arrow}", CText, y);
                    if (m.HasTransform) y = Row("", $"  \u21b3 Transform: {m.Transform}", CAccent, y);
                    if (m.SourceType == "Header" && m.MatchMode != "Exact")
                        y = Row("", $"  \u21b3 Match: {m.MatchMode}", CMuted, y);
                }
                y += 4;
            }
            y += 4;

            // ── 4. Engine ──
            if (d.EngCols.Count > 0)
            {
                y = Sec($"Engine Columns ({d.EngCols.Count})", y);
                foreach (var c in d.EngCols) y = Row(c.Role, $"{c.Column} ({c.DataType})", CInfo, y);
                y += 8;
            }

            // ── 5. Pipeline Steps ──
            y = Sec("Pipeline Steps", y);
            int st = 1;
            y = Row($"{st++}", "Download TSV from SOURCE_URI", CText, y);
            y = Row($"{st++}", $"Parse {d.ColumnCount} columns", CText, y);
            y = Row($"{st++}", $"Apply {d.Mappings.Count} mapping(s)", CText, y);
            int tf = d.Mappings.Count(m => m.HasTransform);
            if (tf > 0) y = Row($"{st++}", $"Run {tf} transform(s)", CText, y);
            y = Row($"{st++}", "Validate mandatory + types", CText, y);
            y = Row($"{st++}", $"BulkInsert ({d.Strategy})", CText, y);
            y = Row($"{st++}", "Save _SYS_SYNC_STATE", CText, y);
            y += 8;

            // ── 6. Pipeline Report ──
            if (d.Events.Count > 0)
            {
                int ni = d.Summary.ContainsKey("INFO") ? d.Summary["INFO"] : 0;
                int nw = d.Summary.ContainsKey("WARN") ? d.Summary["WARN"] : 0;
                int ne = d.Summary.ContainsKey("ERROR") ? d.Summary["ERROR"] : 0;
                int nc = d.Summary.ContainsKey("CRITICAL") ? d.Summary["CRITICAL"] : 0;
                int tot = ni + nw + ne + nc;
                var end = d.Events.LastOrDefault(e => e.Type == "SYNC_END");
                string dur = end?.Ms != null ? $"{end.Ms}ms" : "\u2014";
                string rows = end?.Rows?.ToString() ?? "\u2014";
                Color hc = (ne + nc) > 0 ? CError : nw > 0 ? CWarn : CSuccess;
                string hi = (ne + nc) > 0 ? "\u274c" : nw > 0 ? "\u26a0" : "\u2705";

                y = Sec($"Last Sync Report ({tot} events)", y);
                y = Row("Health", $"{hi} {ni} info, {nw} warn, {ne} error, {nc} critical", hc, y);
                y = Row("Duration", dur, CText, y);
                y = Row("Rows", rows, CText, y);
                y += 4;

                // Issues first
                var issues = d.Events.Where(e => e.Sev == "WARN" || e.Sev == "ERROR" || e.Sev == "CRITICAL").ToList();
                if (issues.Count > 0)
                {
                    y = Sec($"\u26a0 Issues ({issues.Count})", y);
                    foreach (var e in issues)
                    {
                        Color ec = e.Sev == "WARN" ? CWarn : CError;
                        string ic = e.Sev == "WARN" ? "\u26a0" : "\u2718";
                        y = Row($"{ic} {e.Type}", "", ec, y);
                        y = Row("", Tr(e.Msg, 120), ec, y);
                        if (!string.IsNullOrEmpty(e.Raw))
                            y = Row("", $"  Raw: \"{Tr(e.Raw, 60)}\"", CMuted, y);
                        if (!string.IsNullOrEmpty(e.Res))
                            y = Row("", $"  \u2192 Resolved: \"{Tr(e.Res, 60)}\"", CAccent, y);
                    }
                    y += 4;
                }

                // Full timeline
                y = Sec("Event Timeline", y);
                foreach (var e in d.Events)
                {
                    Color ec = e.Sev == "ERROR" || e.Sev == "CRITICAL" ? CError
                        : e.Sev == "WARN" ? CWarn
                        : e.Type.Contains("INGEST") ? CSuccess
                        : e.Type.Contains("MAP_RESOLVE") || e.Type.Contains("PRESET_OK") ? CAccent
                        : e.Type.Contains("SKIP") ? CMuted : CText;

                    string ic = Icon(e.Type, e.Sev);
                    string ts = e.Time.Length > 11 ? e.Time.Substring(11, Math.Min(8, e.Time.Length - 11)) : "";
                    string main = $"{ic} {e.Type}";
                    if (e.Rows.HasValue) main += $" ({e.Rows} rows)";
                    if (e.Ms.HasValue) main += $" [{e.Ms}ms]";

                    y = Row(ts, main, ec, y);
                    if (!string.IsNullOrEmpty(e.Msg)) y = Row("", $"  {Tr(e.Msg, 100)}", CMuted, y);
                    if (!string.IsNullOrEmpty(e.Raw) || !string.IsNullOrEmpty(e.Res))
                    {
                        string vl = "";
                        if (!string.IsNullOrEmpty(e.Col)) vl += $"[{e.Col}] ";
                        if (!string.IsNullOrEmpty(e.Raw)) vl += $"\"{Tr(e.Raw, 40)}\"";
                        if (!string.IsNullOrEmpty(e.Res)) vl += $" \u2192 \"{Tr(e.Res, 40)}\"";
                        y = Row("", $"  {vl}", CAccent, y);
                    }
                }
            }
            else
            {
                y = Sec("Last Sync Report", y);
                y = Row("", "No pipeline events yet. Run a sync to see the report.", CMuted, y);
            }

            _contentPanel.ResumeLayout(true);
        }

        // ════════════════════════════════════════════════════════════
        // HELPERS
        // ════════════════════════════════════════════════════════════

        private static string Icon(string t, string s)
        {
            if (s == "ERROR" || s == "CRITICAL") return "\u2718";
            if (s == "WARN") return "\u26a0";
            if (t == "SYNC_START") return "\u25b6";
            if (t == "SYNC_END") return "\u25a0";
            if (t == "SYNC_SKIP") return "\u23ed";
            if (t == "INGEST") return "\u2714";
            if (t == "MAP_RESOLVE") return "\u2192";
            if (t == "MAP_FAIL") return "\u2717";
            if (t == "TRANSFORM") return "\u21c4";
            if (t == "PRESET_OK") return "\u2713";
            if (t == "PRESET_MISSING") return "?";
            if (t == "SCHEMA_DRIFT") return "\u26a1";
            if (t == "DEFAULT_USED") return "\u2190";
            if (t == "ROW_DROP") return "\u2212";
            if (t == "VALIDATE") return "\u2611";
            return "\u2022";
        }

        private int Sec(string title, int y)
        {
            _contentPanel.Controls.Add(new Label
            {
                Text = title,
                Location = new Point(0, y),
                Size = new Size(_contentPanel.ClientSize.Width - 24, 22),
                Font = new Font(SystemFonts.MessageBoxFont.FontFamily, 8.75f, FontStyle.Bold),
                ForeColor = CText,
                Anchor = AnchorStyles.Left | AnchorStyles.Right | AnchorStyles.Top
            });
            y += 22;
            _contentPanel.Controls.Add(new Panel
            {
                Location = new Point(0, y),
                Size = new Size(_contentPanel.ClientSize.Width - 24, 1),
                BackColor = SystemColors.ControlLight,
                Anchor = AnchorStyles.Left | AnchorStyles.Right | AnchorStyles.Top
            });
            return y + 5;
        }

        private int Row(string lbl, string val, Color c, int y)
        {
            if (!string.IsNullOrEmpty(lbl))
                _contentPanel.Controls.Add(new Label
                {
                    Text = lbl,
                    Location = new Point(4, y),
                    Size = new Size(80, 18),
                    Font = SystemFonts.MessageBoxFont,
                    ForeColor = CMuted,
                    TextAlign = ContentAlignment.MiddleLeft
                });
            int x = string.IsNullOrEmpty(lbl) ? 16 : 88;
            _contentPanel.Controls.Add(new Label
            {
                Text = val ?? "\u2014",
                Location = new Point(x, y),
                Size = new Size(_contentPanel.ClientSize.Width - x - 24, 18),
                Font = SystemFonts.MessageBoxFont,
                ForeColor = c,
                TextAlign = ContentAlignment.MiddleLeft,
                AutoEllipsis = true,
                Anchor = AnchorStyles.Left | AnchorStyles.Right | AnchorStyles.Top
            });
            return y + 19;
        }

        private static string Tr(string s, int m) => s == null || s.Length <= m ? s : s.Substring(0, m) + "...";

        // ════════════════════════════════════════════════════════════
        // DATA MODELS
        // ════════════════════════════════════════════════════════════

        sealed class D
        {
            public string EntityKey, DisplayName, EntityType, Strategy, LicenseTier;
            public string BusinessDomain, PrimaryKey, ParentKey, Error;
            public bool IsActive; public int ColumnCount;
            public List<SI> Sources = new List<SI>();
            public List<MI> Mappings = new List<MI>();
            public List<EC> EngCols = new List<EC>();
            public List<PE> Events = new List<PE>();
            public Dictionary<string, int> Summary = new Dictionary<string, int>();
        }
        sealed class SI
        {
            public string SourceKey, ProfileKey, Region, Uri, Version, License, Label;
            public string SyncStatus, SyncedAt, SchemaHash;
            public bool IsActive; public int RowCount;
        }
        sealed class MI
        {
            public string ProfileKey, TargetCol, SourceType, MatchMode, Expression, Transform;
            public string DataType, SemanticRole;
            public bool HasTransform, IsPk, IsMandatory;
        }
        sealed class EC { public string Column, Role, DataType; }
        sealed class PE
        {
            public string Type, Sev, Msg, Col, Raw, Res, Time;
            public int? Rows, Ms;
        }
    }
}