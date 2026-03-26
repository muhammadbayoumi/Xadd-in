/* ========================================================================================================
 * FILE: EtlInspectorView.cs
 * NAMESPACE: mbiXaddin.UI.TaskPane.Views
 * --------------------------------------------------------------------------------------------------------
 * ETL Inspector — forensic dashboard for the complete data pipeline.
 *
 * CONTROLS:
 *   - Entity dropdown    → select any registered table
 *   - Source dropdown     → filter by specific source or "All Sources"
 *   - Flowchart button   → opens visual pipeline flow in browser
 *
 * SECTIONS (10):
 *   1.  Entity Definition      — type, strategy, license, domain, parent, active status
 *   2.  Table Config            — UX_CONFIG + SYS_CONFIG resolved values
 *   3.  Schema Rules            — every column with data type, flags, UX, LOGIC details
 *   4.  Sources + Sync State    — per-source status, last sync, rows, schema hash (NO URI!)
 *   5.  Column Mappings         — source→target with transforms (separate from schema)
 *   6.  Engine Columns          — semantic roles for calculation engines
 *   7.  Pipeline Steps          — step-by-step flow description
 *   8.  Last Sync Report        — health summary + issues + full event timeline
 *
 * SECURITY:
 *   SOURCE_URI is NEVER displayed — it contains sensitive Google Sheet tokens.
 *
 * DATA SOURCES:
 *   MetadataRegistry → metadata     PipelineLogger → events     LocalDbManager → sync state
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
using System.IO;
using System.Linq;
using System.Text;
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
        private readonly ComboBox _cmbSource;
        private readonly Button _btnFlow;
        private readonly Panel _contentPanel;
        private readonly Label _spinner;
        private bool _loading;

        // Colors
        static readonly Color COk = Color.FromArgb(16, 137, 62);
        static readonly Color CWn = Color.FromArgb(215, 130, 20);
        static readonly Color CEr = Color.FromArgb(205, 49, 49);
        static readonly Color CIn = SystemColors.Highlight;
        static readonly Color CMu = SystemColors.GrayText;
        static readonly Color CTx = SystemColors.ControlText;
        static readonly Color CAc = Color.FromArgb(100, 100, 170);
        static readonly Color CHint = Color.FromArgb(70, 130, 180);

        public EtlInspectorView(MetadataRegistry registry, PipelineLogger pipeLog = null, LocalDbManager db = null)
        {
            _registry = registry ?? throw new ArgumentNullException(nameof(registry));
            _pipeLog = pipeLog;
            _db = db;

            Dock = DockStyle.Fill;
            BackColor = SystemColors.Window;

            // ── Header panel ──
            var header = new Panel { Dock = DockStyle.Top, Height = 78, BackColor = SystemColors.Window, Padding = new Padding(8, 6, 8, 4) };

            header.Controls.Add(new Label { Text = "Entity:", Location = new Point(8, 10), AutoSize = true, Font = SystemFonts.MessageBoxFont, ForeColor = CTx });
            _cmbEntity = new ComboBox { Location = new Point(52, 7), Width = 200, DropDownStyle = ComboBoxStyle.DropDownList, Font = SystemFonts.MessageBoxFont };
            _cmbEntity.SelectedIndexChanged += async (s, e) => { UpdateSourceDropdown(); await LoadAsync(); };
            header.Controls.Add(_cmbEntity);

            header.Controls.Add(new Label { Text = "Source:", Location = new Point(8, 38), AutoSize = true, Font = SystemFonts.MessageBoxFont, ForeColor = CTx });
            _cmbSource = new ComboBox { Location = new Point(52, 35), Width = 200, DropDownStyle = ComboBoxStyle.DropDownList, Font = SystemFonts.MessageBoxFont };
            _cmbSource.SelectedIndexChanged += async (s, e) => await LoadAsync();
            header.Controls.Add(_cmbSource);

            _btnFlow = new Button
            {
                Text = "\u25B6 Flowchart",
                Location = new Point(260, 7),
                Size = new Size(85, 52),
                FlatStyle = FlatStyle.Flat,
                Font = new Font(SystemFonts.MessageBoxFont.FontFamily, 8f, FontStyle.Bold),
                ForeColor = CIn,
                BackColor = SystemColors.Window
            };
            _btnFlow.FlatAppearance.BorderColor = CIn;
            _btnFlow.Click += (s, e) => OpenFlowchart();
            header.Controls.Add(_btnFlow);

            var sep = new Panel { Dock = DockStyle.Top, Height = 1, BackColor = SystemColors.ControlLight };

            _spinner = new Label
            {
                Text = "\u25cf  Loading...",
                Dock = DockStyle.Fill,
                TextAlign = ContentAlignment.MiddleCenter,
                Font = new Font(SystemFonts.MessageBoxFont.FontFamily, 11f),
                ForeColor = CIn,
                Visible = false
            };

            _contentPanel = new Panel { Dock = DockStyle.Fill, AutoScroll = true, Padding = new Padding(10, 6, 10, 6), BackColor = SystemColors.Window };

            Controls.Add(_contentPanel);
            Controls.Add(_spinner);
            Controls.Add(sep);
            Controls.Add(header);
        }

        public async void OnActivated() => await LoadEntityListAsync();

        // ════════════════════════════════════════════════════════════
        // DROPDOWNS
        // ════════════════════════════════════════════════════════════

        private async Task LoadEntityListAsync()
        {
            if (_loading) return;
            _loading = true;
            var keys = await Task.Run(() =>
            {
                try { return _registry.GetAll().OrderBy(c => c.EntityKey).Select(c => c.EntityKey).ToList(); }
                catch { return new List<string>(); }
            });
            Act(() =>
            {
                _cmbEntity.Items.Clear();
                foreach (var k in keys) _cmbEntity.Items.Add(k);
                if (_cmbEntity.Items.Count > 0) _cmbEntity.SelectedIndex = 0;
                else Msg("No entities found. Run a data sync first.");
                _loading = false;
            });
        }

        private void UpdateSourceDropdown()
        {
            _cmbSource.Items.Clear();
            _cmbSource.Items.Add("All Sources");
            string ek = _cmbEntity.SelectedItem?.ToString();
            if (string.IsNullOrEmpty(ek)) return;
            try
            {
                var ctx = _registry.Get(ek);
                if (ctx?.Sources != null)
                    foreach (var src in ctx.Sources)
                        _cmbSource.Items.Add(src.SOURCE_KEY);
            }
            catch { }
            _cmbSource.SelectedIndex = 0;
        }

        private async Task LoadAsync()
        {
            if (_loading) return;
            string ek = _cmbEntity.SelectedItem?.ToString();
            if (string.IsNullOrEmpty(ek)) return;
            string sk = _cmbSource.SelectedIndex > 0 ? _cmbSource.SelectedItem?.ToString() : null;
            _loading = true;
            Spin(true);
            var d = await Task.Run(() => Collect(ek, sk));
            Act(() => { Build(d); Spin(false); _loading = false; });
        }

        void Spin(bool on) { Act(() => { _spinner.Visible = on; _contentPanel.Visible = !on; }); }
        void Msg(string t) { _contentPanel.Controls.Clear(); _contentPanel.Controls.Add(new Label { Text = t, Dock = DockStyle.Fill, Font = SystemFonts.MessageBoxFont, ForeColor = CMu, Padding = new Padding(12) }); }
        void Act(Action a) { if (InvokeRequired) BeginInvoke(a); else a(); }

        // ════════════════════════════════════════════════════════════
        // COLLECT DATA
        // ════════════════════════════════════════════════════════════

        private Dta Collect(string entityKey, string sourceFilter)
        {
            var d = new Dta { EntityKey = entityKey, SourceFilter = sourceFilter };
            try
            {
                var ctx = _registry.Get(entityKey);
                if (ctx == null) { d.Error = "Entity not found in registry."; return d; }

                var def = ctx.Definition;
                d.DisplayName = def?.DISPLAY_NAME ?? entityKey;
                d.EntityType = def?.ENTITY_TYPE?.ToString() ?? "\u2014";
                d.Strategy = def?.STORAGE_STRATEGY.ToString() ?? "\u2014";
                d.LicenseTier = def?.LICENSE_TIER.ToString() ?? "\u2014";
                d.Domain = def?.BUSINESS_DOMAIN?.ToString() ?? "\u2014";
                d.IsActive = ctx.IsActive;
                d.ColCount = ctx.HasColumns ? ctx.Columns.Count : 0;
                d.ParentKey = def?.PARENT_KEY ?? "\u2014";
                var pk = ctx.PrimaryKeyColumn;
                d.PrimaryKey = pk != null ? $"{pk.ATTRIBUTE_KEY} ({pk.DATA_TYPE})" : "None";
                d.HasPK = pk != null;
                d.ViewMode = def?.VIEW_MODE.ToString() ?? "Table";

                // UX_CONFIG resolved
                if (def?.IsUxResolved == true)
                {
                    var ux = def.UX_CONFIG;
                    d.UxProps.Add("TabColor", ux.TabColor ?? "\u2014");
                    d.UxProps.Add("Direction", ux.Direction ?? "\u2014");
                    d.UxProps.Add("FreezePanes", ux.FreezePanes ?? "\u2014");
                    d.UxProps.Add("ZoomLevel", ux.ZoomLevel?.ToString() ?? "\u2014");
                    d.UxProps.Add("ShowGridlines", ux.ShowGridlines?.ToString() ?? "\u2014");
                }

                // SYS_CONFIG resolved
                if (def?.IsSysResolved == true)
                {
                    var sc = def.SYS_CONFIG;
                    d.SysProps.Add("AllowEdit", sc.AllowEdit?.ToString() ?? "\u2014");
                    d.SysProps.Add("ExportMode", sc.ExportMode?.ToString() ?? "\u2014");
                }

                // Raw JSON bags
                d.UxRaw = def?.UX_CONFIG_RAW;
                d.SysRaw = def?.SYS_CONFIG_RAW;

                // Schema Rules — all columns
                if (ctx.HasColumns)
                    foreach (var col in ctx.Columns.OrderBy(c => c.ORDINAL_POS))
                    {
                        var ci = new ColInfo
                        {
                            Key = col.ATTRIBUTE_KEY,
                            DataType = col.DATA_TYPE.ToString(),
                            DisplayHeader = col.DISPLAY_HEADER,
                            Ordinal = col.ORDINAL_POS,
                            Tier = col.LICENSE_TIER.ToString(),
                            Role = col.SEMANTIC_ROLE.ToString(),
                            IsPk = col.IS_PK,
                            IsMandatory = col.IS_MANDATORY,
                            IsVirtual = col.IS_VIRTUAL,
                            IsDerived = col.IS_DERIVED,
                            IsVisible = col.IS_VISIBLE
                        };
                        // Column UX
                        if (col.IsUxResolved)
                        {
                            var cux = col.UX_CONFIG;
                            if (cux.Width.HasValue) ci.UxDetail += $"W={cux.Width} ";
                            if (!string.IsNullOrEmpty(cux.Format)) ci.UxDetail += $"Fmt={cux.Format} ";
                            if (!string.IsNullOrEmpty(cux.Align)) ci.UxDetail += $"Align={cux.Align} ";
                            if (cux.WrapText == true) ci.UxDetail += "Wrap ";
                        }
                        ci.UxRaw = col.UX_CONFIG_RAW;
                        // Column LOGIC
                        if (col.IsLogicResolved)
                        {
                            var lg = col.LOGIC_CONFIG;
                            if (lg.Min.HasValue) ci.LogicDetail += $"Min={lg.Min} ";
                            if (lg.Max.HasValue) ci.LogicDetail += $"Max={lg.Max} ";
                            if (!string.IsNullOrEmpty(lg.Formula)) ci.LogicDetail += $"Formula={lg.Formula} ";
                            if (!string.IsNullOrEmpty(lg.LookupRef)) ci.LogicDetail += $"FK={lg.LookupRef} ";
                            if (!string.IsNullOrEmpty(lg.DefaultVal)) ci.LogicDetail += $"Default={lg.DefaultVal} ";
                        }
                        ci.LogicRaw = col.LOGIC_CONFIG_RAW;
                        d.Columns.Add(ci);

                        if (col.SEMANTIC_ROLE != SemanticRole.NONE)
                            d.EngCols.Add(new EngCol { Column = col.ATTRIBUTE_KEY, Role = col.SEMANTIC_ROLE.ToString(), DataType = col.DATA_TYPE.ToString() });
                    }

                // Sources
                if (ctx.Sources != null)
                    foreach (var src in ctx.Sources)
                    {
                        if (sourceFilter != null && !string.Equals(src.SOURCE_KEY, sourceFilter, StringComparison.OrdinalIgnoreCase))
                            continue;
                        var si = new SrcInfo
                        {
                            Key = src.SOURCE_KEY,
                            Profile = src.PROFILE_KEY,
                            Region = string.IsNullOrEmpty(src.SOURCE_REGION) ? "GLOBAL" : src.SOURCE_REGION,
                            Version = src.VERSION_TAG ?? "\u2014",
                            License = src.MIN_LICENSE_REQ.ToString(),
                            IsActive = src.IS_ACTIVE,
                            Label = src.DISPLAY_LABEL ?? src.SOURCE_KEY,
                            SourceType = src.CONTEXT_PROPS?.SourceType.ToString() ?? "GoogleSheetTsv",
                            SyncFreq = src.CONTEXT_PROPS?.SyncFreq.ToString() ?? "Manual"
                        };
                        if (_db != null)
                        {
                            try
                            {
                                var st = _db.GetSyncState(entityKey, src.SOURCE_KEY);
                                if (st != null) { si.SyncStatus = st.SyncStatus ?? "\u2014"; si.SyncedAt = st.SyncedAt?.ToString("yyyy-MM-dd HH:mm:ss") ?? "Never"; si.RowCount = st.RowCount; si.Hash = st.SchemaHash != null && st.SchemaHash.Length >= 8 ? st.SchemaHash.Substring(0, 8) : "\u2014"; }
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
                        // Filter by source's profile if source filter active
                        if (sourceFilter != null)
                        {
                            var matchSrc = d.Sources.FirstOrDefault(s => s.Key == sourceFilter);
                            if (matchSrc != null && !string.Equals(kv.Key, matchSrc.Profile, StringComparison.OrdinalIgnoreCase))
                                continue;
                        }
                        foreach (var map in kv.Value)
                        {
                            var col = ctx.GetColumn(map.TARGET_ATTRIBUTE_KEY);
                            d.Maps.Add(new MapInfo
                            {
                                Profile = kv.Key,
                                Target = map.TARGET_ATTRIBUTE_KEY,
                                SrcType = map.SOURCE_TYPE.ToString(),
                                Match = map.MATCH_MODE.ToString(),
                                Expr = map.SOURCE_EXPRESSION ?? "\u2014",
                                Chain = map.TRANSFORM_CHAIN ?? "\u2014",
                                HasChain = map.HasTransform,
                                DType = col?.DATA_TYPE.ToString() ?? "?",
                                IsPk = col?.IS_PK ?? false,
                                IsReq = col?.IS_MANDATORY ?? false,
                                Role = col?.SEMANTIC_ROLE.ToString() ?? "NONE",
                                NullStrategy = map.PROCESS_CONFIG?.NullStrategy ?? "Skip",
                                DefaultValue = map.PROCESS_CONFIG?.DefaultValue,
                                ErrorStrategy = map.PROCESS_CONFIG?.ErrorStrategy ?? "Skip"
                            });
                        }
                    }

                // Pipeline events
                if (_pipeLog != null)
                {
                    try
                    {
                        d.Summary = _pipeLog.GetLastSessionSummary(entityKey);
                        var dt = _pipeLog.GetLastSessionEvents(entityKey);
                        if (dt != null)
                            foreach (DataRow row in dt.Rows)
                                d.Events.Add(new Evt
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

        private void Build(Dta d)
        {
            _contentPanel.SuspendLayout();
            _contentPanel.Controls.Clear();
            int y = 0;

            if (!string.IsNullOrEmpty(d.Error))
            {
                y = Sec("\u26a0 Error", y); y = R("Details", d.Error, CEr, y);
                _contentPanel.ResumeLayout(true); return;
            }

            // ═══════ 1. ENTITY DEFINITION ═══════
            y = Sec("1. Entity Definition", y);
            y = R("Entity", d.EntityKey, CIn, y);
            y = R("Display", d.DisplayName, CTx, y);
            y = R("Type", d.EntityType, CTx, y);
            if (d.EntityType == "\u2014") y = Hint("No ENTITY_TYPE set. Engine will not process this table.", y);
            y = R("Domain", d.Domain, CTx, y);
            y = R("Strategy", d.Strategy, d.Strategy == "ReplaceAll" ? CWn : CTx, y);
            if (d.Strategy == "ReplaceAll") y = Hint("ReplaceAll deletes ALL rows before each sync. Data loss if sync fails.", y);
            y = R("License", d.LicenseTier, CTx, y);
            y = R("Parent", d.ParentKey, CMu, y);
            if (d.ParentKey != "\u2014") y = Hint("This entity inherits settings from parent. Child values override parent.", y);
            y = R("PK", d.PrimaryKey, d.HasPK ? CTx : CEr, y);
            if (!d.HasPK) y = Hint("NO PRIMARY KEY! MergeUpsert will fail. Every sync creates duplicates.", y);
            y = R("View", d.ViewMode, CTx, y);
            y = R("Columns", d.ColCount.ToString(), CTx, y);
            y = R("Active", d.IsActive ? "\u2705 Yes" : "\u274c No", d.IsActive ? COk : CEr, y);
            if (!d.IsActive) y = Hint("Entity is INACTIVE. It will not appear in UI or sync.", y);
            y += 8;

            // ═══════ 2. TABLE CONFIG ═══════
            bool hasUx = d.UxProps.Count > 0;
            bool hasSys = d.SysProps.Count > 0;
            if (hasUx || hasSys || d.UxRaw != null || d.SysRaw != null)
            {
                y = Sec("2. Table Config (UX + SYS)", y);
                if (hasUx)
                {
                    y = R("", "\u2500 UX_CONFIG (resolved):", CIn, y);
                    foreach (var kv in d.UxProps)
                        y = R(kv.Key, kv.Value, kv.Value == "\u2014" ? CMu : CTx, y);
                }
                if (!string.IsNullOrEmpty(d.UxRaw))
                    y = R("RAW", Tr(d.UxRaw, 80), CMu, y);
                if (!hasUx && !string.IsNullOrEmpty(d.UxRaw))
                    y = Hint("UX_CONFIG defined but not yet resolved. Check PresetResolver logs.", y);
                if (!hasUx && string.IsNullOrEmpty(d.UxRaw))
                    y = R("UX_CONFIG", "Not configured \u2014 Excel defaults will be used.", CMu, y);

                if (hasSys)
                {
                    y = R("", "\u2500 SYS_CONFIG (resolved):", CIn, y);
                    foreach (var kv in d.SysProps)
                        y = R(kv.Key, kv.Value, kv.Value == "\u2014" ? CMu : CTx, y);
                }
                if (!string.IsNullOrEmpty(d.SysRaw))
                    y = R("RAW", Tr(d.SysRaw, 80), CMu, y);
                if (!hasSys && string.IsNullOrEmpty(d.SysRaw))
                    y = R("SYS_CONFIG", "Not configured \u2014 read-only, no export.", CMu, y);
                y += 8;
            }

            // ═══════ 3. SCHEMA RULES ═══════
            y = Sec($"3. Schema Rules ({d.Columns.Count} columns)", y);
            foreach (var c in d.Columns)
            {
                string flags = "";
                if (c.IsPk) flags += " \u25c6PK";
                if (c.IsMandatory) flags += " \u2022REQ";
                if (c.IsVirtual) flags += " \u25cb VIRT";
                if (c.IsDerived) flags += " \u25cb DERV";
                if (!c.IsVisible) flags += " \u25cb HID";
                if (c.Role != "NONE") flags += $" \u2605{c.Role}";

                Color colColor = c.IsPk ? CIn : c.IsMandatory ? CTx : CMu;
                y = R($"#{c.Ordinal}", $"{c.Key} ({c.DataType}){flags}", colColor, y);
                y = R("", $"  Header: \"{c.DisplayHeader}\"  |  Tier: {c.Tier}", CMu, y);

                if (!string.IsNullOrEmpty(c.UxDetail))
                    y = R("", $"  UX: {c.UxDetail.Trim()}", CAc, y);
                if (!string.IsNullOrEmpty(c.LogicDetail))
                    y = R("", $"  Logic: {c.LogicDetail.Trim()}", CAc, y);

                if (c.IsPk && !c.IsMandatory)
                    y = Hint($"PK column '{c.Key}' is not IS_MANDATORY=true. Null PKs break MergeUpsert.", y);
                if (c.IsDerived && string.IsNullOrEmpty(c.LogicDetail))
                    y = Hint($"IS_DERIVED=true but no Formula in LOGIC_CONFIG. Column stays empty.", y);
            }
            y += 8;

            // ═══════ 4. SOURCES ═══════
            y = Sec($"4. Sources ({d.Sources.Count})", y);
            if (d.Sources.Count == 0)
            {
                y = R("", "\u26a0 No sources \u2014 table empty after sync.", CWn, y);
                y = Hint("Add a row to SYS_DATA_SOURCES with TARGET_ENTITY_KEY='" + d.EntityKey + "'.", y);
            }
            else foreach (var s in d.Sources)
            {
                Color sc = s.IsActive ? COk : CEr;
                y = R("Source", $"{(s.IsActive ? "\u25cf" : "\u25cb")} {s.Label}", sc, y);
                y = R("Key", s.Key, CMu, y);
                y = R("Profile", s.Profile, CTx, y);
                y = R("Region", s.Region, CTx, y);
                y = R("Version", s.Version, CTx, y);
                y = R("License", s.License, CTx, y);
                y = R("Type", s.SourceType, CTx, y);
                y = R("Frequency", s.SyncFreq, s.SyncFreq == "Manual" ? CMu : CTx, y);
                if (s.SyncFreq != "Manual") y = Hint("SyncFreq is defined but not yet active in SyncManager.", y);

                // Sync state
                Color synC = s.SyncStatus == "SYNCED" ? COk : s.SyncStatus == "NEVER_SYNCED" ? CWn : s.SyncStatus == "TEASER" ? CAc : CMu;
                y = R("Status", s.SyncStatus ?? "Unknown", synC, y);
                y = R("Last Sync", s.SyncedAt ?? "Never", CMu, y);
                y = R("Rows", s.RowCount.ToString(), CTx, y);
                y = R("Schema", s.Hash ?? "\u2014", CMu, y);
                if (!s.IsActive) y = Hint("Source is INACTIVE. SyncManager skips it.", y);
                y += 6;
            }
            y += 4;

            // ═══════ 5. COLUMN MAPPINGS ═══════
            y = Sec($"5. Column Mappings ({d.Maps.Count})", y);
            if (d.Maps.Count == 0)
            {
                y = R("", "No mappings defined.", CMu, y);
                y = Hint("Without mappings, all columns will be NULL after sync.", y);
            }
            else foreach (var g in d.Maps.GroupBy(m => m.Profile))
            {
                y = R("Profile", g.Key, CIn, y);
                foreach (var m in g)
                {
                    string arrow = m.SrcType == "Constant" ? $"= \"{m.Expr}\""
                        : m.SrcType == "Context" ? $"\u2190 ctx.{m.Expr}"
                        : $"\u2190 \"{m.Expr}\"";
                    string flags = "";
                    if (m.IsPk) flags += " [PK]";
                    if (m.IsReq) flags += " [REQ]";
                    if (m.Role != "NONE") flags += $" [{m.Role}]";

                    y = R("", $"{m.Target} ({m.DType}){flags}  {arrow}", CTx, y);

                    if (m.HasChain) y = R("", $"  \u21b3 Transform: {m.Chain}", CAc, y);
                    if (m.SrcType == "Header" && m.Match != "Exact")
                        y = R("", $"  \u21b3 Match: {m.Match}", CMu, y);

                    // Null/Error strategy
                    string strat = $"  \u21b3 OnNull={m.NullStrategy}";
                    if (!string.IsNullOrEmpty(m.DefaultValue)) strat += $" Default=\"{m.DefaultValue}\"";
                    strat += $" OnError={m.ErrorStrategy}";
                    y = R("", strat, CMu, y);
                }
                y += 4;
            }
            y += 4;

            // ═══════ 6. ENGINE COLUMNS ═══════
            if (d.EngCols.Count > 0)
            {
                y = Sec($"6. Engine Columns ({d.EngCols.Count})", y);
                foreach (var c in d.EngCols) y = R(c.Role, $"{c.Column} ({c.DataType})", CIn, y);
                y = Hint("These columns are used by CostEngine/CurrencyConverter for calculations.", y);
                y += 8;
            }

            // ═══════ 7. PIPELINE STEPS ═══════
            y = Sec("7. Pipeline Steps", y);
            int sn = 1;
            y = R($"{sn++}", "Security check (LICENSE_TIER + REGION)", CTx, y);
            y = R($"{sn++}", "Decision hash check (skip if unchanged)", CTx, y);
            y = R($"{sn++}", "Download TSV from SOURCE_URI", CTx, y);
            y = R($"{sn++}", $"Parse headers + {d.ColCount} columns", CTx, y);
            y = R($"{sn++}", $"Build execution plan ({d.Maps.Count} mappings)", CTx, y);
            int tf = d.Maps.Count(m => m.HasChain);
            if (tf > 0) y = R($"{sn++}", $"Apply {tf} transform chain(s)", CTx, y);
            y = R($"{sn++}", "Validate mandatory + type cast", CTx, y);
            y = R($"{sn++}", $"BulkInsert ({d.Strategy})", CTx, y);
            y = R($"{sn++}", "Save sync state + pipeline log", CTx, y);
            y += 8;

            // ═══════ 8. LAST SYNC REPORT ═══════
            if (d.Events.Count > 0)
            {
                int ni = Val(d.Summary, "INFO"), nw = Val(d.Summary, "WARN"), ne = Val(d.Summary, "ERROR"), nc = Val(d.Summary, "CRITICAL");
                int tot = ni + nw + ne + nc;
                var end = d.Events.LastOrDefault(e => e.Type == "SYNC_END");
                string dur = end?.Ms != null ? $"{end.Ms}ms" : "\u2014";
                string rows = end?.Rows?.ToString() ?? "\u2014";
                Color hc = (ne + nc) > 0 ? CEr : nw > 0 ? CWn : COk;
                string hi = (ne + nc) > 0 ? "\u274c" : nw > 0 ? "\u26a0" : "\u2705";

                y = Sec($"8. Last Sync Report ({tot} events)", y);
                y = R("Health", $"{hi} {ni} info  {nw} warn  {ne} error  {nc} critical", hc, y);
                y = R("Duration", dur, CTx, y);
                y = R("Rows", rows, CTx, y);
                y += 4;

                // Issues
                var issues = d.Events.Where(e => e.Sev == "WARN" || e.Sev == "ERROR" || e.Sev == "CRITICAL").ToList();
                if (issues.Count > 0)
                {
                    y = Sec($"\u26a0 Issues ({issues.Count})", y);
                    foreach (var e in issues)
                    {
                        Color ec = e.Sev == "WARN" ? CWn : CEr;
                        y = R(e.Sev == "WARN" ? "\u26a0" : "\u2718", $"{e.Type}", ec, y);
                        y = R("", Tr(e.Msg, 110), ec, y);
                        if (!string.IsNullOrEmpty(e.Raw)) y = R("", $"  Raw: \"{Tr(e.Raw, 50)}\"", CMu, y);
                        if (!string.IsNullOrEmpty(e.Res)) y = R("", $"  \u2192 \"{Tr(e.Res, 50)}\"", CAc, y);
                    }
                    y += 4;
                }

                // Timeline
                y = Sec("Event Timeline", y);
                foreach (var e in d.Events)
                {
                    Color ec = e.Sev == "ERROR" || e.Sev == "CRITICAL" ? CEr : e.Sev == "WARN" ? CWn
                        : e.Type.Contains("INGEST") ? COk : e.Type.Contains("MAP_RESOLVE") || e.Type.Contains("PRESET_OK") ? CAc
                        : e.Type.Contains("SKIP") ? CMu : CTx;
                    string ts = e.Time.Length > 11 ? e.Time.Substring(11, Math.Min(8, e.Time.Length - 11)) : "";
                    string main = $"{Ic(e.Type, e.Sev)} {e.Type}";
                    if (e.Rows.HasValue) main += $" ({e.Rows} rows)";
                    if (e.Ms.HasValue) main += $" [{e.Ms}ms]";
                    y = R(ts, main, ec, y);
                    if (!string.IsNullOrEmpty(e.Msg)) y = R("", $"  {Tr(e.Msg, 95)}", CMu, y);
                    if (!string.IsNullOrEmpty(e.Raw) || !string.IsNullOrEmpty(e.Res))
                    {
                        string vl = "";
                        if (!string.IsNullOrEmpty(e.Col)) vl += $"[{e.Col}] ";
                        if (!string.IsNullOrEmpty(e.Raw)) vl += $"\"{Tr(e.Raw, 35)}\"";
                        if (!string.IsNullOrEmpty(e.Res)) vl += $" \u2192 \"{Tr(e.Res, 35)}\"";
                        y = R("", $"  {vl}", CAc, y);
                    }
                }
            }
            else
            {
                y = Sec("8. Last Sync Report", y);
                y = R("", "No pipeline events yet. Run a sync to see the report.", CMu, y);
                y = Hint("Pipeline events are recorded by PipelineLogger during SyncManager.RunAsync().", y);
            }

            _contentPanel.ResumeLayout(true);
        }

        // ════════════════════════════════════════════════════════════
        // FLOWCHART — generates HTML and opens in browser
        // ════════════════════════════════════════════════════════════

        private void OpenFlowchart()
        {
            string ek = _cmbEntity.SelectedItem?.ToString();
            if (string.IsNullOrEmpty(ek)) return;

            try
            {
                var ctx = _registry.Get(ek);
                if (ctx == null) return;

                var sb = new StringBuilder();
                sb.AppendLine("<!DOCTYPE html><html><head><meta charset='utf-8'>");
                sb.AppendLine("<title>Pipeline Flowchart \u2014 " + ek + "</title>");
                sb.AppendLine("<style>");
                sb.AppendLine("body{font-family:'Segoe UI',sans-serif;background:#f5f5f5;padding:30px;color:#333}");
                sb.AppendLine("h1{color:#1a73e8;font-size:20px}h2{color:#555;font-size:14px;margin-top:20px}");
                sb.AppendLine(".flow{display:flex;flex-direction:column;align-items:center;gap:0}");
                sb.AppendLine(".step{background:#fff;border:2px solid #1a73e8;border-radius:10px;padding:14px 24px;min-width:320px;text-align:center;font-size:13px;position:relative}");
                sb.AppendLine(".step.warn{border-color:#f0ad4e}.step.error{border-color:#d9534f}.step.success{border-color:#5cb85c}");
                sb.AppendLine(".step .title{font-weight:bold;font-size:14px;margin-bottom:4px}");
                sb.AppendLine(".step .detail{color:#777;font-size:11px}");
                sb.AppendLine(".arrow{font-size:24px;color:#1a73e8;line-height:1}");
                sb.AppendLine(".cols{display:flex;flex-wrap:wrap;gap:6px;justify-content:center;margin:10px 0}");
                sb.AppendLine(".col{background:#e8f0fe;border:1px solid #1a73e8;border-radius:4px;padding:3px 8px;font-size:11px}");
                sb.AppendLine(".col.pk{background:#1a73e8;color:#fff}.col.req{border-color:#f0ad4e}.col.eng{background:#e8f5e9;border-color:#5cb85c}");
                sb.AppendLine(".meta{background:#f8f8f8;border:1px solid #ddd;border-radius:6px;padding:10px;margin:10px 0;font-size:11px;text-align:left;max-width:400px}");
                sb.AppendLine("</style></head><body>");

                sb.AppendLine($"<h1>\u25b6 Pipeline Flowchart: {ek}</h1>");
                sb.AppendLine($"<h2>{ctx.Definition?.DISPLAY_NAME} | {ctx.Definition?.ENTITY_TYPE} | {ctx.Definition?.STORAGE_STRATEGY}</h2>");

                sb.AppendLine("<div class='flow'>");

                // Step 1: Sources
                int srcCount = ctx.Sources?.Count ?? 0;
                sb.AppendLine($"<div class='step'><div class='title'>\u2601 Data Sources ({srcCount})</div>");
                if (ctx.Sources != null)
                    foreach (var src in ctx.Sources)
                        sb.AppendLine($"<div class='detail'>{(src.IS_ACTIVE ? "\u25cf" : "\u25cb")} {src.DISPLAY_LABEL ?? src.SOURCE_KEY} ({src.SOURCE_REGION ?? "GLOBAL"}) v{src.VERSION_TAG ?? "?"}</div>");
                sb.AppendLine("</div><div class='arrow'>\u2193</div>");

                // Step 2: Security
                sb.AppendLine($"<div class='step'><div class='title'>\uD83D\uDD12 Security Gates</div>");
                sb.AppendLine($"<div class='detail'>Table License: {ctx.Definition?.LICENSE_TIER} | Region Filter | Decision Hash Check</div>");
                sb.AppendLine("</div><div class='arrow'>\u2193</div>");

                // Step 3: Download + Parse
                sb.AppendLine($"<div class='step'><div class='title'>\u2B07 Download + Parse TSV</div>");
                sb.AppendLine($"<div class='detail'>Skip metadata rows | Split headers | Build row arrays</div>");
                sb.AppendLine("</div><div class='arrow'>\u2193</div>");

                // Step 4: Schema
                int colCount = ctx.HasColumns ? ctx.Columns.Count : 0;
                sb.AppendLine($"<div class='step'><div class='title'>\uD83D\uDCCB Schema ({colCount} columns)</div>");
                sb.AppendLine("<div class='cols'>");
                if (ctx.HasColumns)
                    foreach (var col in ctx.Columns.OrderBy(c => c.ORDINAL_POS))
                    {
                        string cls = col.IS_PK ? "col pk" : col.IS_MANDATORY ? "col req" : col.SEMANTIC_ROLE != SemanticRole.NONE ? "col eng" : "col";
                        sb.AppendLine($"<span class='{cls}'>{col.ATTRIBUTE_KEY} ({col.DATA_TYPE})</span>");
                    }
                sb.AppendLine("</div></div><div class='arrow'>\u2193</div>");

                // Step 5: Mapping
                int mapCount = ctx.Maps?.Values.Sum(v => v?.Count ?? 0) ?? 0;
                sb.AppendLine($"<div class='step'><div class='title'>\uD83D\uDD17 Column Mapping ({mapCount})</div>");
                sb.AppendLine("<div class='detail'>Header match \u2192 Transform chain \u2192 Type cast \u2192 Null strategy</div>");
                sb.AppendLine("</div><div class='arrow'>\u2193</div>");

                // Step 6: Validate
                sb.AppendLine($"<div class='step warn'><div class='title'>\u2705 Validate</div>");
                sb.AppendLine("<div class='detail'>IS_MANDATORY null check | Data type verification | PK uniqueness</div>");
                sb.AppendLine("</div><div class='arrow'>\u2193</div>");

                // Step 7: Write
                sb.AppendLine($"<div class='step success'><div class='title'>\uD83D\uDCBE Write to SQLite</div>");
                sb.AppendLine($"<div class='detail'>Strategy: {ctx.Definition?.STORAGE_STRATEGY} | BulkInsert with prepared statements</div>");
                sb.AppendLine("</div><div class='arrow'>\u2193</div>");

                // Step 8: State
                sb.AppendLine($"<div class='step'><div class='title'>\uD83D\uDCCA Save State</div>");
                sb.AppendLine("<div class='detail'>_SYS_SYNC_STATE (decision hash) + _SYS_PIPELINE_LOG (events)</div>");
                sb.AppendLine("</div>");

                sb.AppendLine("</div>");

                // Pipeline events summary
                if (_pipeLog != null)
                {
                    var summary = _pipeLog.GetLastSessionSummary(ek);
                    int ni = Val(summary, "INFO"), nw = Val(summary, "WARN"), ne = Val(summary, "ERROR");
                    sb.AppendLine("<div class='meta'>");
                    sb.AppendLine($"<strong>Last Sync:</strong> {ni} info, {nw} warnings, {ne} errors<br>");
                    var evts = _pipeLog.GetLastSessionEvents(ek);
                    if (evts != null)
                    {
                        sb.AppendLine("<br><strong>Event Log:</strong><br>");
                        foreach (DataRow row in evts.Rows)
                        {
                            string sev = row["SEVERITY"]?.ToString() ?? "";
                            string color = sev == "ERROR" ? "#d9534f" : sev == "WARN" ? "#f0ad4e" : "#333";
                            sb.AppendLine($"<span style='color:{color}'>{row["EVENT_TYPE"]} \u2014 {Tr(row["MESSAGE"]?.ToString(), 80)}</span><br>");
                        }
                    }
                    sb.AppendLine("</div>");
                }

                sb.AppendLine("</body></html>");

                string path = Path.Combine(Path.GetTempPath(), $"mbi_flowchart_{ek}.html");
                File.WriteAllText(path, sb.ToString(), Encoding.UTF8);
                System.Diagnostics.Process.Start(path);
            }
            catch (Exception ex)
            {
                MessageBox.Show($"Failed to generate flowchart: {ex.Message}", "Flowchart", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            }
        }

        // ════════════════════════════════════════════════════════════
        // UI HELPERS
        // ════════════════════════════════════════════════════════════

        int Sec(string t, int y)
        {
            _contentPanel.Controls.Add(new Label
            {
                Text = t,
                Location = new Point(0, y),
                Size = new Size(_contentPanel.ClientSize.Width - 20, 22),
                Font = new Font(SystemFonts.MessageBoxFont.FontFamily, 8.75f, FontStyle.Bold),
                ForeColor = CTx,
                Anchor = AnchorStyles.Left | AnchorStyles.Right | AnchorStyles.Top
            });
            y += 22;
            _contentPanel.Controls.Add(new Panel
            {
                Location = new Point(0, y),
                Size = new Size(_contentPanel.ClientSize.Width - 20, 1),
                BackColor = SystemColors.ControlLight,
                Anchor = AnchorStyles.Left | AnchorStyles.Right | AnchorStyles.Top
            });
            return y + 5;
        }

        int R(string l, string v, Color c, int y)
        {
            if (!string.IsNullOrEmpty(l))
                _contentPanel.Controls.Add(new Label
                {
                    Text = l,
                    Location = new Point(4, y),
                    Size = new Size(78, 17),
                    Font = SystemFonts.MessageBoxFont,
                    ForeColor = CMu,
                    TextAlign = ContentAlignment.MiddleLeft
                });
            int x = string.IsNullOrEmpty(l) ? 16 : 86;
            _contentPanel.Controls.Add(new Label
            {
                Text = v ?? "\u2014",
                Location = new Point(x, y),
                Size = new Size(_contentPanel.ClientSize.Width - x - 20, 17),
                Font = SystemFonts.MessageBoxFont,
                ForeColor = c,
                TextAlign = ContentAlignment.MiddleLeft,
                AutoEllipsis = true,
                Anchor = AnchorStyles.Left | AnchorStyles.Right | AnchorStyles.Top
            });
            return y + 18;
        }

        int Hint(string t, int y)
        {
            _contentPanel.Controls.Add(new Label
            {
                Text = $"\u2139 {t}",
                Location = new Point(16, y),
                Size = new Size(_contentPanel.ClientSize.Width - 36, 17),
                Font = new Font(SystemFonts.MessageBoxFont, FontStyle.Italic),
                ForeColor = CHint,
                AutoEllipsis = true,
                Anchor = AnchorStyles.Left | AnchorStyles.Right | AnchorStyles.Top
            });
            return y + 18;
        }

        static string Ic(string t, string s)
        {
            if (s == "ERROR" || s == "CRITICAL") return "\u2718";
            if (s == "WARN") return "\u26a0";
            if (t == "SYNC_START") return "\u25b6"; if (t == "SYNC_END") return "\u25a0";
            if (t == "SYNC_SKIP") return "\u23ed"; if (t == "INGEST") return "\u2714";
            if (t == "MAP_RESOLVE") return "\u2192"; if (t == "MAP_FAIL") return "\u2717";
            if (t == "PRESET_OK") return "\u2713"; if (t == "SCHEMA_DRIFT") return "\u26a1";
            if (t == "DEFAULT_USED") return "\u2190"; if (t == "ROW_DROP") return "\u2212";
            if (t == "VALIDATE") return "\u2611"; return "\u2022";
        }

        static string Tr(string s, int m) => s == null || s.Length <= m ? s : s.Substring(0, m) + "...";
        static int Val(Dictionary<string, int> d, string k) => d != null && d.ContainsKey(k) ? d[k] : 0;

        // ════════════════════════════════════════════════════════════
        // DATA MODELS
        // ════════════════════════════════════════════════════════════

        sealed class Dta
        {
            public string EntityKey, DisplayName, EntityType, Strategy, LicenseTier;
            public string Domain, PrimaryKey, ParentKey, Error, ViewMode;
            public string UxRaw, SysRaw, SourceFilter;
            public bool IsActive, HasPK; public int ColCount;
            public Dictionary<string, string> UxProps = new Dictionary<string, string>();
            public Dictionary<string, string> SysProps = new Dictionary<string, string>();
            public List<ColInfo> Columns = new List<ColInfo>();
            public List<SrcInfo> Sources = new List<SrcInfo>();
            public List<MapInfo> Maps = new List<MapInfo>();
            public List<EngCol> EngCols = new List<EngCol>();
            public List<Evt> Events = new List<Evt>();
            public Dictionary<string, int> Summary = new Dictionary<string, int>();
        }
        sealed class ColInfo
        {
            public string Key, DataType, DisplayHeader, Tier, Role;
            public string UxDetail = "", LogicDetail = "", UxRaw, LogicRaw;
            public int Ordinal; public bool IsPk, IsMandatory, IsVirtual, IsDerived, IsVisible;
        }
        sealed class SrcInfo
        {
            public string Key, Profile, Region, Version, License, Label;
            public string SyncStatus, SyncedAt, Hash, SourceType, SyncFreq;
            public bool IsActive; public int RowCount;
        }
        sealed class MapInfo
        {
            public string Profile, Target, SrcType, Match, Expr, Chain, DType, Role;
            public string NullStrategy, DefaultValue, ErrorStrategy;
            public bool HasChain, IsPk, IsReq;
        }
        sealed class EngCol { public string Column, Role, DataType; }
        sealed class Evt
        {
            public string Type, Sev, Msg, Col, Raw, Res, Time;
            public int? Rows, Ms;
        }
    }
}