/* ========================================================================================================
 * FILE: EtlInspectorView.cs
 * NAMESPACE: mbiXaddin.UI.TaskPane.Views
 * --------------------------------------------------------------------------------------------------------
 * ETL Inspector V4 — WebBrowser-based forensic dashboard.
 *
 * ARCHITECTURE (9 sections — each independently maintainable):
 *   Section 1: Layout & Controls      — Constructor, dropdowns, radio buttons, WebBrowser
 *   Section 2: Data Collection        — Collect() on background thread
 *   Section 3: View Router            — RenderView() dispatches to correct builder
 *   Section 4: CSS                    — BuildCss() centralized styles
 *   Section 5: Info View              — Entity + Config + Sources + Schema
 *   Section 6: Flow View              — Pipeline flowchart with actual events
 *   Section 7: Log View               — Health + Issues + Timeline
 *   Section 8: HTML Components        — Reusable: Card, Badge, Row, Alert, Arrow
 *   Section 9: Data Models            — POCOs for collected data
 *
 * ADDING A NEW VIEW:
 *   1. Add RadioButton in Constructor  (1 line)
 *   2. Add case in RenderView()        (1 line)
 *   3. Create BuildXxxHtml(Dta d)      (new method)
 *
 * SECURITY:
 *   SOURCE_URI is NEVER displayed anywhere.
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
using System.Text;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace mbiXaddin.UI.TaskPane.Views
{
    public sealed class EtlInspectorView : UserControl, IActivatable
    {
        // ════════════════════════════════════════════════════════════
        // SECTION 1: LAYOUT & CONTROLS
        // ════════════════════════════════════════════════════════════

        private readonly IMetadataRegistry _registry;
        private readonly PipelineLogger _pipeLog;
        private readonly LocalDbManager _db;

        private readonly ComboBox _cmbEntity;
        private readonly ComboBox _cmbSource;
        private readonly RadioButton _rdInfo, _rdFlow, _rdLog;
        private readonly WebBrowser _browser;
        private readonly Label _spinner;

        private bool _loading;
        private bool _isUpdatingUI; // 🛡️ الحارس الجديد لمنع تداخل الأحداث
        private Dta _data;

        public EtlInspectorView(IMetadataRegistry registry, PipelineLogger pipeLog = null, LocalDbManager db = null)
        {
            _registry = registry ?? throw new ArgumentNullException(nameof(registry));
            _pipeLog = pipeLog;
            _db = db;

            Dock = DockStyle.Fill;
            BackColor = SystemColors.Window;

            // ── Header panel ──
            var header = new Panel { Dock = DockStyle.Top, Height = 74, BackColor = SystemColors.Window, Padding = new Padding(6, 4, 6, 0) };

            // Row 1: Entity + Source dropdowns
            header.Controls.Add(new Label { Text = "Entity:", Location = new Point(4, 8), AutoSize = true, Font = SystemFonts.MessageBoxFont });
            _cmbEntity = new ComboBox { Location = new Point(44, 5), Width = 140, DropDownStyle = ComboBoxStyle.DropDownList, Font = SystemFonts.MessageBoxFont };

            // 🛡️ فحص الحارس قبل التنفيذ
            _cmbEntity.SelectedIndexChanged += async (s, e) => {
                if (_loading || _isUpdatingUI) return;
                UpdateSourceDropdown();
                await LoadAndRender();
            };
            header.Controls.Add(_cmbEntity);

            header.Controls.Add(new Label { Text = "Src:", Location = new Point(190, 8), AutoSize = true, Font = SystemFonts.MessageBoxFont });
            _cmbSource = new ComboBox { Location = new Point(212, 5), Width = 130, DropDownStyle = ComboBoxStyle.DropDownList, Font = SystemFonts.MessageBoxFont };

            // 🛡️ فحص الحارس قبل التنفيذ
            _cmbSource.SelectedIndexChanged += async (s, e) => {
                if (_loading || _isUpdatingUI) return;
                await LoadAndRender();
            };
            header.Controls.Add(_cmbSource);

            // Row 2: View radio buttons
            var viewPanel = new FlowLayoutPanel { Location = new Point(2, 32), Size = new Size(340, 32), FlowDirection = FlowDirection.LeftToRight };
            _rdInfo = new RadioButton { Text = "📋 Info", AutoSize = true, Checked = true, Font = SystemFonts.MessageBoxFont };
            _rdFlow = new RadioButton { Text = "▶ Flow", AutoSize = true, Font = SystemFonts.MessageBoxFont };
            _rdLog = new RadioButton { Text = "📊 Log", AutoSize = true, Font = SystemFonts.MessageBoxFont };

            _rdInfo.CheckedChanged += (s, e) => { if (_rdInfo.Checked && _data != null) RenderView(); };
            _rdFlow.CheckedChanged += (s, e) => { if (_rdFlow.Checked && _data != null) RenderView(); };
            _rdLog.CheckedChanged += (s, e) => { if (_rdLog.Checked && _data != null) RenderView(); };

            viewPanel.Controls.AddRange(new Control[] { _rdInfo, _rdFlow, _rdLog });
            header.Controls.Add(viewPanel);

            // ── Separator ──
            var sep = new Panel { Dock = DockStyle.Top, Height = 1, BackColor = SystemColors.ControlLight };

            // ── Spinner ──
            _spinner = new Label
            {
                Text = "●  Loading...",
                Dock = DockStyle.Fill,
                TextAlign = ContentAlignment.MiddleCenter,
                Font = new Font(SystemFonts.MessageBoxFont.FontFamily, 11f),
                ForeColor = SystemColors.Highlight,
                Visible = false
            };

            // ── WebBrowser ──
            _browser = new WebBrowser
            {
                Dock = DockStyle.Fill,
                IsWebBrowserContextMenuEnabled = false,
                AllowNavigation = true,
                ScriptErrorsSuppressed = true,
                AllowWebBrowserDrop = false
            };

            Controls.Add(_browser);
            Controls.Add(_spinner);
            Controls.Add(sep);
            Controls.Add(header);
        }

        public async void OnActivated() => await LoadEntityListAsync();

        private async Task LoadEntityListAsync()
        {
            if (_loading) return;
            _loading = true;
            var keys = await Task.Run(() =>
            {
                try { return _registry.GetAll().OrderBy(c => c.EntityKey).Select(c => c.EntityKey).ToList(); }
                catch { return new List<string>(); }
            });

            Do(() =>
            {
                // 🛡️ إغلاق الأحداث أثناء تعبئة القائمة
                _isUpdatingUI = true;
                try
                {
                    _cmbEntity.Items.Clear();
                    foreach (var k in keys) _cmbEntity.Items.Add(k);
                }
                finally
                {
                    _isUpdatingUI = false;
                }

                _loading = false;
                // السطر القادم سيطلق الحدث بشكل سليم لأن الحارس تم فتحه
                if (_cmbEntity.Items.Count > 0) _cmbEntity.SelectedIndex = 0;
            });
        }

        private void UpdateSourceDropdown()
        {
            // 🛡️ إغلاق الأحداث أثناء مسح وتعبئة المصادر حتى لا تعمل مرتين
            _isUpdatingUI = true;
            try
            {
                _cmbSource.Items.Clear();
                _cmbSource.Items.Add("All Sources");
                string ek = _cmbEntity.SelectedItem?.ToString();

                if (!string.IsNullOrEmpty(ek))
                {
                    try
                    {
                        var ctx = _registry.Get(ek);
                        if (ctx?.Sources != null)
                            foreach (var src in ctx.Sources)
                                _cmbSource.Items.Add(src.SOURCE_KEY);
                    }
                    catch { }
                }

                if (_cmbSource.Items.Count > 0)
                    _cmbSource.SelectedIndex = 0;
            }
            finally
            {
                _isUpdatingUI = false; // 🛡️ فتح الحارس بعد الانتهاء
            }
        }

        private async Task LoadAndRender()
        {
            if (_loading) return;
            string ek = _cmbEntity.SelectedItem?.ToString();
            if (string.IsNullOrEmpty(ek)) return;
            string sk = _cmbSource.SelectedIndex > 0 ? _cmbSource.SelectedItem?.ToString() : null;

            _loading = true;

            try
            {
                _spinner.Visible = true;
                _browser.Visible = false;

                _data = await Task.Run(() => Collect(ek, sk));

                Do(() =>
                {
                    _spinner.Visible = false;
                    _browser.Visible = true;
                    RenderView();
                });
            }
            catch { }
            finally
            {
                _loading = false;
            }
        }

        void Do(Action a) { if (InvokeRequired) BeginInvoke(a); else a(); }
        // ════════════════════════════════════════════════════════════
        // SECTION 2: DATA COLLECTION (background thread)
        // ════════════════════════════════════════════════════════════

        private Dta Collect(string entityKey, string sourceFilter)
        {
            var d = new Dta { EntityKey = entityKey };
            try
            {
                var ctx = _registry.Get(entityKey);
                if (ctx == null) { d.Error = "Entity not found in registry."; return d; }
                var def = ctx.Definition;

                // ── Definition ──
                d.DisplayName = def?.DISPLAY_NAME ?? entityKey;
                d.EntityType = def?.ENTITY_TYPE?.ToString();
                d.Strategy = def?.STORAGE_STRATEGY.ToString();
                d.LicenseTier = def?.LICENSE_TIER.ToString();
                d.Domain = def?.BUSINESS_DOMAIN?.ToString();
                d.IsActive = ctx.IsActive;
                d.ColCount = ctx.HasColumns ? ctx.Columns.Count : 0;
                d.ParentKey = def?.PARENT_KEY;
                d.ViewMode = def?.VIEW_MODE.ToString();
                var pk = ctx.PrimaryKeyColumn;
                d.PkInfo = pk != null ? $"{pk.ATTRIBUTE_KEY} ({pk.DATA_TYPE})" : null;

                // ── UX_CONFIG ──
                if (def?.IsUxResolved == true)
                {
                    var u = def.UX_CONFIG;
                    if (u.TabColor != null) d.Ux["TabColor"] = u.TabColor;
                    if (u.Direction != null) d.Ux["Direction"] = u.Direction;
                    if (u.FreezePanes != null) d.Ux["FreezePanes"] = u.FreezePanes;
                    if (u.ZoomLevel.HasValue) d.Ux["ZoomLevel"] = u.ZoomLevel.ToString();
                    if (u.ShowGridlines.HasValue) d.Ux["ShowGridlines"] = u.ShowGridlines.ToString();
                }
                d.UxRaw = def?.UX_CONFIG_RAW;

                // ── SYS_CONFIG ──
                if (def?.IsSysResolved == true)
                {
                    var s = def.SYS_CONFIG;
                    if (s.AllowEdit.HasValue) d.Sys["AllowEdit"] = s.AllowEdit.ToString();
                    if (s.ExportMode.HasValue) d.Sys["ExportMode"] = s.ExportMode.ToString();
                }
                d.SysRaw = def?.SYS_CONFIG_RAW;

                // ── Columns ──
                if (ctx.HasColumns)
                    foreach (var col in ctx.Columns.OrderBy(c => c.ORDINAL_POS))
                    {
                        var ci = new ColI
                        {
                            Key = col.ATTRIBUTE_KEY,
                            DType = col.DATA_TYPE.ToString(),
                            Header = col.DISPLAY_HEADER,
                            Ord = col.ORDINAL_POS,
                            Tier = col.LICENSE_TIER.ToString(),
                            Role = col.SEMANTIC_ROLE.ToString(),
                            IsPk = col.IS_PK,
                            IsReq = col.IS_MANDATORY,
                            IsVirt = col.IS_VIRTUAL,
                            IsDeriv = col.IS_DERIVED,
                            IsVis = col.IS_VISIBLE
                        };
                        if (col.IsUxResolved)
                        {
                            var cu = col.UX_CONFIG;
                            if (cu.Width.HasValue) ci.UxD += $"W={cu.Width} ";
                            if (!string.IsNullOrEmpty(cu.Format)) ci.UxD += $"Fmt={cu.Format} ";
                            if (!string.IsNullOrEmpty(cu.Align)) ci.UxD += $"Align={cu.Align} ";
                            if (cu.WrapText == true) ci.UxD += "Wrap ";
                        }
                        if (col.IsLogicResolved)
                        {
                            var lg = col.LOGIC_CONFIG;
                            if (lg.Min.HasValue) ci.LgD += $"Min={lg.Min} ";
                            if (lg.Max.HasValue) ci.LgD += $"Max={lg.Max} ";
                            if (!string.IsNullOrEmpty(lg.Formula)) ci.LgD += $"Formula={lg.Formula} ";
                            if (!string.IsNullOrEmpty(lg.LookupRef)) ci.LgD += $"FK={lg.LookupRef} ";
                            if (!string.IsNullOrEmpty(lg.DefaultVal)) ci.LgD += $"Default={lg.DefaultVal} ";
                        }
                        d.Cols.Add(ci);
                    }

                // ── Sources ──
                if (ctx.Sources != null)
                    foreach (var src in ctx.Sources)
                    {
                        if (sourceFilter != null && !string.Equals(src.SOURCE_KEY, sourceFilter, StringComparison.OrdinalIgnoreCase)) continue;

                        // Profile resolution: 3 cases
                        string resolvedProfile = src.PROFILE_KEY;
                        string profLabel;

                        if (string.IsNullOrWhiteSpace(resolvedProfile))
                        {
                            resolvedProfile = entityKey;
                            profLabel = $"{resolvedProfile} (auto)";
                        }
                        else if (string.Equals(resolvedProfile, "DEFAULT", StringComparison.OrdinalIgnoreCase))
                        {
                            resolvedProfile = entityKey;
                            profLabel = $"{resolvedProfile} (default)";
                        }
                        else
                        {
                            profLabel = resolvedProfile;
                        }

                        var si = new SrcI
                        {
                            Key = src.SOURCE_KEY,
                            Prof = profLabel,
                            Reg = string.IsNullOrEmpty(src.SOURCE_REGION) ? "GLOBAL" : src.SOURCE_REGION,
                            Ver = src.VERSION_TAG,
                            Lic = src.MIN_LICENSE_REQ.ToString(),
                            Active = src.IS_ACTIVE,
                            Label = src.DISPLAY_LABEL ?? src.SOURCE_KEY,
                            SType = src.CONTEXT_PROPS?.SourceType.ToString() ?? "GoogleSheetTsv",
                            Freq = src.CONTEXT_PROPS?.SyncFreq.ToString() ?? "Manual"
                        };
                        if (_db != null)
                            try
                            {
                                var st = _db.GetSyncState(entityKey, src.SOURCE_KEY);
                                if (st != null)
                                {
                                    si.Status = st.SyncStatus;
                                    si.At = st.SyncedAt?.ToString("yyyy-MM-dd HH:mm:ss");
                                    si.Rows = st.RowCount;
                                    si.Hash = st.SchemaHash != null && st.SchemaHash.Length >= 8
                                        ? st.SchemaHash.Substring(0, 8) : null;
                                }
                            }
                            catch { }
                        d.Srcs.Add(si);
                    }
                
                
                // ── Mappings ──
                if (ctx.Maps != null)
                    foreach (var kv in ctx.Maps)
                    {
                        if (kv.Value == null) continue;
                        if (sourceFilter != null)
                        {
                            var ms = d.Srcs.FirstOrDefault(s => s.Key == sourceFilter);
                            if (ms != null && !string.Equals(kv.Key, ms.Prof, StringComparison.OrdinalIgnoreCase)) continue;
                        }
                        foreach (var map in kv.Value)
                        {
                            var col = ctx.GetColumn(map.TARGET_ATTRIBUTE_KEY);
                            d.Maps.Add(new MapI
                            {
                                Prof = kv.Key,
                                Tgt = map.TARGET_ATTRIBUTE_KEY,
                                ST = map.SOURCE_TYPE.ToString(),
                                MM = map.MATCH_MODE.ToString(),
                                Expr = map.SOURCE_EXPRESSION,
                                Chain = map.TRANSFORM_CHAIN,
                                HasChain = map.HasTransform,
                                DT = col?.DATA_TYPE.ToString() ?? "?",
                                IsPk = col?.IS_PK ?? false,
                                IsReq = col?.IS_MANDATORY ?? false,
                                Role = col?.SEMANTIC_ROLE.ToString() ?? "NONE",
                                Null = map.PROCESS_CONFIG?.NullStrategy ?? "Skip",
                                Def = map.PROCESS_CONFIG?.DefaultValue,
                                Err = map.PROCESS_CONFIG?.ErrorStrategy ?? "Skip"
                            });
                        }
                    }

                // ── Pipeline events ──
                if (_pipeLog != null)
                    try
                    {
                        d.Sum = _pipeLog.GetLastSessionSummary(entityKey);
                        var dt = _pipeLog.GetLastSessionEvents(entityKey);
                        if (dt != null)
                            foreach (DataRow row in dt.Rows)
                                d.Evts.Add(new Evt
                                {
                                    Tp = row["EVENT_TYPE"]?.ToString() ?? "",
                                    Sv = row["SEVERITY"]?.ToString() ?? "INFO",
                                    Mg = row["MESSAGE"]?.ToString() ?? "",
                                    Cl = row["COLUMN_KEY"] != DBNull.Value ? row["COLUMN_KEY"]?.ToString() : null,
                                    Rw = row["RAW_VALUE"] != DBNull.Value ? row["RAW_VALUE"]?.ToString() : null,
                                    Rs = row["RESOLVED_VALUE"] != DBNull.Value ? row["RESOLVED_VALUE"]?.ToString() : null,
                                    Rn = row["ROW_COUNT"] != DBNull.Value ? Convert.ToInt32(row["ROW_COUNT"]) : (int?)null,
                                    Ms = row["DURATION_MS"] != DBNull.Value ? Convert.ToInt32(row["DURATION_MS"]) : (int?)null,
                                    Tm = row["CREATED_AT"]?.ToString() ?? ""
                                });
                    }
                    catch { }
            }
            catch (Exception ex) { d.Error = ex.Message; }
            return d;
        }

        // ════════════════════════════════════════════════════════════
        // SECTION 3: VIEW ROUTER
        // ════════════════════════════════════════════════════════════

        private void RenderView()
        {
            if (_data == null) return;

            try
            {
                string body;
                if (_rdFlow.Checked) body = BuildFlowHtml(_data);
                else if (_rdLog.Checked) body = BuildLogHtml(_data);
                else body = BuildInfoHtml(_data);

                string html = "<!DOCTYPE html><html><head>" +
                    "<meta http-equiv='X-UA-Compatible' content='IE=edge'>" +
                    $"<style>{BuildCss()}</style></head><body>{body}</body></html>";

                _browser.DocumentText = html;
            }
            catch (Exception ex)
            {
                // إذا حدث خطأ أثناء الرسم، نعرضه بدلاً من تجميد الشاشة
                _browser.DocumentText = $"<h3 style='color:red;'>UI Rendering Error</h3><p>{ex.Message}</p>";
            }
        }
        // ════════════════════════════════════════════════════════════
        // SECTION 4: CSS (centralized — change look without touching content)
        // ════════════════════════════════════════════════════════════

        private static string BuildCss() => @"
* { box-sizing: border-box; margin: 0; padding: 0; }
body { font-family: 'Segoe UI', sans-serif; font-size: 12px; color: #333; background: #fff; padding: 10px; line-height: 1.5; }
h1 { font-size: 16px; color: #1a73e8; border-bottom: 2px solid #1a73e8; padding-bottom: 6px; margin-bottom: 10px; }
h2 { font-size: 13px; color: #333; margin: 14px 0 6px 0; padding: 4px 8px; background: #f0f4ff; border-left: 3px solid #1a73e8; }
h3 { font-size: 12px; color: #555; margin: 10px 0 4px 0; }

/* Cards */
.card { background: #fff; border: 1px solid #e0e0e0; border-radius: 6px; padding: 10px 12px; margin: 6px 0; }
.card.warn { border-left: 3px solid #f0ad4e; }
.card.err { border-left: 3px solid #d9534f; }
.card.ok { border-left: 3px solid #5cb85c; }
.card.info { border-left: 3px solid #1a73e8; }

/* Rows */
.row { display: flex; padding: 2px 0; }
.row .lbl { width: 90px; color: #888; flex-shrink: 0; }
.row .val { flex: 1; color: #333; }
.row .val.ok { color: #5cb85c; } .row .val.warn { color: #f0ad4e; } .row .val.err { color: #d9534f; }
.row .val.muted { color: #aaa; } .row .val.accent { color: #6a6aaf; }

/* Badges */
.badge { display: inline-block; padding: 1px 6px; border-radius: 3px; font-size: 10px; font-weight: bold; margin: 0 2px; }
.badge.pk { background: #1a73e8; color: #fff; } .badge.req { background: #f0ad4e; color: #fff; }
.badge.eng { background: #5cb85c; color: #fff; } .badge.type { background: #f0f0f0; color: #555; }
.badge.virt { background: #e8e8e8; color: #888; } .badge.hid { background: #ffeeba; color: #856404; }
.badge.ok { background: #d4edda; color: #155724; } .badge.warn-b { background: #fff3cd; color: #856404; }
.badge.err-b { background: #f8d7da; color: #721c24; } .badge.skip { background: #e2e3e5; color: #383d41; }

/* Hints */
.hint { color: #4a8db7; font-style: italic; font-size: 11px; padding: 2px 0 2px 12px; }
.hint::before { content: '\2139\0020'; }

/* Flow */
.flow { position: relative; padding-left: 24px; margin: 8px 0; }
.flow::before { content: ''; position: absolute; left: 11px; top: 0; bottom: 0; width: 2px; background: #1a73e8; }
.node { position: relative; margin-bottom: 12px; }
.node::before { content: ''; position: absolute; left: -19px; top: 8px; width: 10px; height: 10px; border-radius: 50%; border: 2px solid #1a73e8; background: #fff; }
.node.ok::before { background: #5cb85c; border-color: #5cb85c; }
.node.warn::before { background: #f0ad4e; border-color: #f0ad4e; }
.node.err::before { background: #d9534f; border-color: #d9534f; }
.node.skip::before { background: #ccc; border-color: #999; }
.node .card { margin: 0; }

/* Mapping arrows */
.map-row { display: flex; align-items: center; padding: 3px 0; font-size: 11.5px; }
.map-src { color: #888; min-width: 100px; text-align: right; padding-right: 6px; }
.map-arrow { color: #1a73e8; padding: 0 4px; font-weight: bold; }
.map-arrow.fail { color: #d9534f; }
.map-tgt { font-weight: bold; }
.map-detail { color: #888; font-size: 10.5px; padding-left: 110px; }

/* Stats */
.stats { display: flex; gap: 8px; margin: 8px 0; flex-wrap: wrap; }
.stat { text-align: center; padding: 6px 12px; border: 1px solid #e0e0e0; border-radius: 6px; min-width: 60px; background: #fff; }
.stat .n { font-size: 18px; font-weight: bold; }
.stat .l { font-size: 9px; color: #999; }
.stat.green .n { color: #5cb85c; } .stat.orange .n { color: #f0ad4e; } .stat.red .n { color: #d9534f; }

/* Timeline */
.tl { border-left: 2px solid #e0e0e0; margin-left: 6px; padding-left: 14px; }
.tl-item { position: relative; margin-bottom: 8px; }
.tl-item::before { content: ''; position: absolute; left: -19px; top: 5px; width: 8px; height: 8px; border-radius: 50%; background: #1a73e8; }
.tl-item.warn::before { background: #f0ad4e; } .tl-item.err::before { background: #d9534f; }
.tl-item.ok::before { background: #5cb85c; } .tl-item.skip::before { background: #ccc; }
.tl-time { font-size: 10px; color: #aaa; } .tl-type { font-weight: bold; font-size: 11.5px; }
.tl-msg { font-size: 11px; color: #666; } .tl-val { font-size: 10.5px; color: #6a6aaf; font-family: Consolas, monospace; }

/* Color swatch */
.swatch { display: inline-block; width: 12px; height: 12px; border-radius: 2px; vertical-align: middle; margin-right: 4px; border: 1px solid #ccc; }
";

        // ════════════════════════════════════════════════════════════
        // SECTION 5: INFO VIEW
        // ════════════════════════════════════════════════════════════

        private string BuildInfoHtml(Dta d)
        {
            if (!string.IsNullOrEmpty(d.Error))
                return Alert("err", "Error", d.Error);

            var sb = new StringBuilder();
            sb.Append($"<h1>{Esc(d.EntityKey)}</h1>");
            sb.Append($"<div style='color:#888;margin-top:-8px;margin-bottom:10px'>{Esc(d.DisplayName)}</div>");

            // ── Entity Definition ──
            sb.Append("<h2>Entity Definition</h2>");
            sb.Append(Card("info",
                Row("Type", Badge("type", d.EntityType ?? "not set")) +
                (d.EntityType == null ? Hint("No ENTITY_TYPE. Engine will not process this table.") : "") +
                Row("Domain", d.Domain ?? "not set") +
                Row("Strategy", d.Strategy + (d.Strategy == "ReplaceAll" ? " " + Badge("warn-b", "destructive") : "")) +
                (d.Strategy == "ReplaceAll" ? Hint("Deletes ALL rows before each sync.") : "") +
                Row("License", d.LicenseTier) +
                Row("Parent", d.ParentKey ?? "none (root)") +
                (d.ParentKey != null ? Hint("Inherits settings from parent. Child overrides.") : "") +
                Row("Primary Key", d.PkInfo != null ? d.PkInfo : Badge("err-b", "NONE")) +
                (d.PkInfo == null ? Hint("NO PK! MergeUpsert fails \u2014 every sync creates duplicates.") : "") +
                Row("View Mode", d.ViewMode ?? "Table") +
                Row("Columns", d.ColCount.ToString()) +
                Row("Active", d.IsActive ? "\u2705 Yes" : "\u274c No", d.IsActive ? "ok" : "err") +
                (!d.IsActive ? Hint("INACTIVE. Hidden from UI and sync.") : "")
            ));

            // ── Table Config ──
            sb.Append("<h2>Table Config</h2>");
            var cfgHtml = new StringBuilder();

            cfgHtml.Append("<h3>UX_CONFIG</h3>");
            if (d.Ux.Count > 0)
            {
                foreach (var kv in d.Ux)
                {
                    string extra = kv.Key == "TabColor" && kv.Value != null
                        ? $"<span class='swatch' style='background:{kv.Value}'></span>" : "";
                    cfgHtml.Append(Row(kv.Key, extra + Esc(kv.Value)));
                }
            }
            else
                cfgHtml.Append("<div class='hint'>Not configured \u2014 Excel defaults.</div>");

            if (!string.IsNullOrEmpty(d.UxRaw))
                cfgHtml.Append(Row("RAW", $"<span class='val muted'>{Esc(Tr(d.UxRaw, 60))}</span>"));

            cfgHtml.Append("<h3>SYS_CONFIG</h3>");
            if (d.Sys.Count > 0)
                foreach (var kv in d.Sys)
                    cfgHtml.Append(Row(kv.Key, Esc(kv.Value)));
            else
                cfgHtml.Append("<div class='hint'>Not configured \u2014 read-only, no export.</div>");

            if (!string.IsNullOrEmpty(d.SysRaw))
                cfgHtml.Append(Row("RAW", $"<span class='val muted'>{Esc(Tr(d.SysRaw, 60))}</span>"));

            sb.Append(Card("", cfgHtml.ToString()));

            // ── Sources ──
            sb.Append($"<h2>Sources ({d.Srcs.Count})</h2>");
            if (d.Srcs.Count == 0)
                sb.Append(Alert("warn", "No Sources", "Table will be empty after sync. Add row to SYS_DATA_SOURCES."));
            else
                foreach (var s in d.Srcs)
                {
                    string statusBadge = s.Status == "SYNCED" ? Badge("ok", "SYNCED")
                        : s.Status == "NEVER_SYNCED" ? Badge("warn-b", "NEVER") : Badge("skip", s.Status ?? "?");

                    sb.Append(Card(s.Active ? "ok" : "err",
                        $"<strong>{(s.Active ? "\u25cf" : "\u25cb")} {Esc(s.Label)}</strong> {statusBadge}" +
                        Row("Key", s.Key) +
                        Row("Profile", s.Prof) +
                        Row("Region", s.Reg) +
                        Row("Version", s.Ver ?? "not set") +
                        Row("License", s.Lic) +
                        Row("Type", s.SType) +
                        Row("Frequency", s.Freq) +
                        (s.Freq != "Manual" ? Hint("SyncFreq defined but not active in SyncManager yet.") : "") +
                        Row("Last Sync", s.At ?? "Never") +
                        Row("Rows", s.Rows.ToString()) +
                        Row("Schema Hash", s.Hash ?? "\u2014") +
                        (!s.Active ? Hint("Source INACTIVE. SyncManager skips it.") : "")
                    ));
                }

            // ── Schema ──
            sb.Append($"<h2>Schema ({d.Cols.Count} columns)</h2>");
            foreach (var c in d.Cols)
            {
                var badges = new StringBuilder();
                if (c.IsPk) badges.Append(Badge("pk", "PK"));
                if (c.IsReq) badges.Append(Badge("req", "REQ"));
                if (c.Role != "NONE") badges.Append(Badge("eng", c.Role));
                if (c.IsVirt) badges.Append(Badge("virt", "VIRTUAL"));
                if (c.IsDeriv) badges.Append(Badge("virt", "DERIVED"));
                if (!c.IsVis) badges.Append(Badge("hid", "HIDDEN"));
                badges.Append(Badge("type", c.DType));

                var body2 = new StringBuilder();
                body2.Append($"<strong>#{c.Ord} {Esc(c.Key)}</strong> {badges}");
                body2.Append(Row("Header", $"\"{Esc(c.Header)}\""));
                body2.Append(Row("Tier", c.Tier));
                if (!string.IsNullOrEmpty(c.UxD)) body2.Append(Row("UX", $"<span class='val accent'>{Esc(c.UxD.Trim())}</span>"));
                if (!string.IsNullOrEmpty(c.LgD)) body2.Append(Row("Logic", $"<span class='val accent'>{Esc(c.LgD.Trim())}</span>"));
                if (c.IsPk && !c.IsReq) body2.Append(Hint("PK without IS_MANDATORY. Null PKs break MergeUpsert."));
                if (c.IsDeriv && string.IsNullOrEmpty(c.LgD)) body2.Append(Hint("IS_DERIVED but no Formula. Column stays empty."));
                if (c.Role == "PRICE" && c.DType != "DECIMAL") body2.Append(Hint("PRICE column should be DECIMAL."));

                sb.Append(Card(c.IsPk ? "info" : "", body2.ToString()));
            }

            return sb.ToString();
        }

        // ════════════════════════════════════════════════════════════
        // SECTION 6: FLOW VIEW
        // ════════════════════════════════════════════════════════════

        private string BuildFlowHtml(Dta d)
        {
            if (!string.IsNullOrEmpty(d.Error))
                return Alert("err", "Error", d.Error);

            var sb = new StringBuilder();
            sb.Append($"<h1>\u25b6 Pipeline Flow: {Esc(d.EntityKey)}</h1>");
            sb.Append($"<div style='color:#888;margin-bottom:10px'>{Esc(d.DisplayName)} | {d.Strategy} | {d.LicenseTier}</div>");

            // Quick stats
            var end = d.Evts.LastOrDefault(e => e.Tp == "SYNC_END");
            int mapOk = d.Evts.Count(e => e.Tp == "MAP_RESOLVE");
            int mapFail = d.Evts.Count(e => e.Tp == "MAP_FAIL");

            sb.Append("<div class='stats'>");
            sb.Append(Stat(end?.Rn?.ToString() ?? "0", "Rows", "green"));
            sb.Append(Stat((end?.Ms != null ? end.Ms + "ms" : "\u2014"), "Duration", ""));
            sb.Append(Stat(mapOk.ToString(), "Mapped", "green"));
            if (mapFail > 0) sb.Append(Stat(mapFail.ToString(), "Failed", "red"));
            int drops = d.Evts.Count(e => e.Tp == "ROW_DROP");
            if (drops > 0) sb.Append(Stat(drops.ToString(), "Dropped", "orange"));
            sb.Append("</div>");

            sb.Append("<div class='flow'>");

            // ── Node 1: Sources ──
            var srcBody = new StringBuilder();
            foreach (var s in d.Srcs)
                srcBody.Append($"<div>{(s.Active ? "\u25cf" : "\u25cb")} <strong>{Esc(s.Label)}</strong> | {s.Prof} | {s.Reg} | v{s.Ver ?? "?"}</div>");
            sb.Append(FlowNode("ok", "\u2601 Sources", srcBody.ToString()));

            // ── Node 2: Security ──
            var secEvts = d.Evts.Where(e => e.Tp == "ACCESS_BLOCKED" || e.Tp == "REGION_BLOCKED" || e.Tp == "SYNC_SKIP").ToList();
            var secBody = new StringBuilder();
            secBody.Append($"<div>Table License: {Badge("type", d.LicenseTier)}</div>");
            if (secEvts.Count > 0)
                foreach (var e in secEvts)
                    secBody.Append($"<div>{Badge(e.Tp.Contains("BLOCK") ? "warn-b" : "skip", e.Tp)} {Esc(Tr(e.Mg, 70))}</div>");
            else
                secBody.Append("<div>\u2713 All gates passed. Hash changed \u2192 sync needed.</div>");
            sb.Append(FlowNode(secEvts.Count > 0 ? "warn" : "ok", "\uD83D\uDD12 Security + Decision", secBody.ToString()));

            // ── Node 3: Schema ──
            var driftEvts = d.Evts.Where(e => e.Tp == "SCHEMA_DRIFT" || e.Tp == "SCHEMA_CREATE").ToList();
            var schBody = new StringBuilder();
            if (driftEvts.Count > 0)
                foreach (var e in driftEvts)
                    schBody.Append($"<div>{Badge("warn-b", "\u26a1 DRIFT")} {Esc(Tr(e.Mg, 70))}</div>");
            foreach (var c in d.Cols)
            {
                var cb = new StringBuilder();
                if (c.IsPk) cb.Append(Badge("pk", "PK"));
                if (c.IsReq) cb.Append(Badge("req", "REQ"));
                if (c.Role != "NONE") cb.Append(Badge("eng", c.Role));
                schBody.Append($"<div>{Esc(c.Key)} {Badge("type", c.DType)} {cb}</div>");
            }
            sb.Append(FlowNode(driftEvts.Count > 0 ? "warn" : "ok", $"\U0001f4cb Schema ({d.Cols.Count} columns)", schBody.ToString()));

            // ── Node 4: Mapping ──
            var mapBody = new StringBuilder();
            var mapEvts = d.Evts.Where(e => e.Tp == "MAP_RESOLVE" || e.Tp == "MAP_FAIL" || e.Tp == "MAP_CONSTANT").ToList();
            if (mapEvts.Count > 0)
            {
                foreach (var e in mapEvts)
                {
                    if (e.Tp == "MAP_RESOLVE")
                        mapBody.Append(MapRow(Esc(e.Rs ?? e.Rw ?? "?"), "\u2192", Esc(e.Cl ?? "?"), true));
                    else if (e.Tp == "MAP_CONSTANT")
                        mapBody.Append(MapRow($"=\"{Esc(e.Rs ?? "")}\"", "\u2550\u2550\u2192", Esc(e.Cl ?? "?"), true));
                    else
                        mapBody.Append(MapRow(Esc(e.Rw ?? "?"), "\u2717", Esc(e.Cl ?? "?"), false));
                }
            }
            else
            {
                foreach (var m in d.Maps)
                {
                    bool isConst = m.ST == "Constant";
                    string src = isConst ? $"=\"{Esc(m.Expr ?? "")}\"" : $"\"{Esc(m.Expr ?? "")}\"";
                    mapBody.Append(MapRow(src, isConst ? "\u2550\u2550\u2192" : "\u2192", $"{Esc(m.Tgt)} ({m.DT})", true));
                    if (m.HasChain) mapBody.Append($"<div class='map-detail'>\u21b3 {Esc(m.Chain)}</div>");
                }
            }
            sb.Append(FlowNode(mapFail > 0 ? "warn" : "ok", $"\uD83D\uDD17 Mapping ({mapOk} ok, {mapFail} fail)", mapBody.ToString()));

            // ── Node 5: Transforms ──
            int chainCount = d.Maps.Count(m => m.HasChain);
            var txFails = d.Evts.Where(e => e.Tp == "TRANSFORM_FAIL").ToList();
            if (chainCount > 0 || txFails.Count > 0)
            {
                var txBody = new StringBuilder();
                foreach (var m in d.Maps.Where(m => m.HasChain))
                    txBody.Append($"<div><strong>{Esc(m.Tgt)}</strong>: {Esc(m.Chain)}</div>");
                foreach (var e in txFails)
                    txBody.Append($"<div>{Badge("err-b", "\u2717")} {Esc(e.Cl ?? "")}: {Esc(Tr(e.Mg, 60))}</div>");
                sb.Append(FlowNode(txFails.Count > 0 ? "warn" : "ok", $"\u21c4 Transforms ({chainCount} chains)", txBody.ToString()));
            }

            // ── Node 6: Null Handling ──
            var defEvts = d.Evts.Where(e => e.Tp == "DEFAULT_USED" || e.Tp == "NULL_STORED").ToList();
            var dropEvts = d.Evts.Where(e => e.Tp == "ROW_DROP").ToList();
            if (defEvts.Count > 0 || dropEvts.Count > 0)
            {
                var nhBody = new StringBuilder();
                foreach (var e in defEvts)
                    nhBody.Append($"<div>\u2190 <strong>{Esc(e.Cl ?? "")}</strong>: default \"{Esc(e.Rs ?? "")}\" \u2192 {e.Rn} row(s)</div>");
                foreach (var e in dropEvts)
                    nhBody.Append($"<div>{Badge("warn-b", "\u2212 DROP")} {Esc(Tr(e.Mg, 60))}</div>");
                sb.Append(FlowNode(dropEvts.Count > 0 ? "warn" : "ok",
                    $"\u2205 Null Handling ({defEvts.Count} defaults, {dropEvts.Count} drops)", nhBody.ToString()));
            }

            // ── Node 7: Validate ──
            var valEvts = d.Evts.Where(e => e.Tp.StartsWith("VALIDATE")).ToList();
            if (valEvts.Count > 0)
            {
                var vBody = new StringBuilder();
                foreach (var e in valEvts) vBody.Append($"<div>{Esc(Tr(e.Mg, 80))}</div>");
                string vc = valEvts.Any(e => e.Tp == "VALIDATE_FAIL") ? "err" : valEvts.Any(e => e.Sv == "WARN") ? "warn" : "ok";
                sb.Append(FlowNode(vc, "\u2611 Validation", vBody.ToString()));
            }

            // ── Node 8: Write ──
            var ingEvt = d.Evts.LastOrDefault(e => e.Tp == "INGEST");
            if (ingEvt != null)
                sb.Append(FlowNode("ok", $"\U0001f4be Write to SQLite",
                    $"<div><strong>{ingEvt.Rn} rows</strong> via <strong>{d.Strategy}</strong> in <strong>{ingEvt.Ms}ms</strong></div>"));

            // ── Node 9: State ──
            sb.Append(FlowNode("ok", "\U0001f4ca Save State",
                $"<div>_SYS_SYNC_STATE + _SYS_PIPELINE_LOG ({d.Evts.Count} events)</div>"));

            sb.Append("</div>"); // end flow

            return sb.ToString();
        }

        // ════════════════════════════════════════════════════════════
        // SECTION 7: LOG VIEW
        // ════════════════════════════════════════════════════════════

        private string BuildLogHtml(Dta d)
        {
            if (!string.IsNullOrEmpty(d.Error))
                return Alert("err", "Error", d.Error);

            var sb = new StringBuilder();
            sb.Append($"<h1>\U0001f4ca Sync Report: {Esc(d.EntityKey)}</h1>");

            if (d.Evts.Count == 0)
            {
                sb.Append(Alert("info", "No Events", "No pipeline events yet. Run a sync to see the report."));
                sb.Append(Hint("Events are recorded by PipelineLogger during SyncManager.RunAsync()."));
                return sb.ToString();
            }

            // ── Stats ──
            int ni = V(d.Sum, "INFO"), nw = V(d.Sum, "WARN"), ne = V(d.Sum, "ERROR"), nc = V(d.Sum, "CRITICAL");
            var end = d.Evts.LastOrDefault(e => e.Tp == "SYNC_END");

            sb.Append("<div class='stats'>");
            sb.Append(Stat(ni.ToString(), "Info", "green"));
            sb.Append(Stat(nw.ToString(), "Warn", nw > 0 ? "orange" : ""));
            sb.Append(Stat(ne.ToString(), "Error", ne > 0 ? "red" : ""));
            sb.Append(Stat(nc.ToString(), "Critical", nc > 0 ? "red" : ""));
            sb.Append(Stat(end?.Ms != null ? end.Ms + "ms" : "\u2014", "Duration", ""));
            sb.Append(Stat(end?.Rn?.ToString() ?? "\u2014", "Rows", "green"));
            sb.Append("</div>");

            // ── Issues ──
            var issues = d.Evts.Where(e => e.Sv == "WARN" || e.Sv == "ERROR" || e.Sv == "CRITICAL").ToList();
            if (issues.Count > 0)
            {
                sb.Append($"<h2>\u26a0 Issues ({issues.Count})</h2>");
                foreach (var e in issues)
                {
                    string cls = e.Sv == "WARN" ? "warn" : "err";
                    var body2 = new StringBuilder();
                    body2.Append($"<strong>{Esc(e.Tp)}</strong>");
                    if (!string.IsNullOrEmpty(e.Cl)) body2.Append($" <span class='badge type'>{Esc(e.Cl)}</span>");
                    body2.Append($"<div class='tl-msg'>{Esc(Tr(e.Mg, 100))}</div>");
                    if (!string.IsNullOrEmpty(e.Rw))
                        body2.Append($"<div class='tl-val'>Raw: \"{Esc(Tr(e.Rw, 50))}\"</div>");
                    if (!string.IsNullOrEmpty(e.Rs))
                        body2.Append($"<div class='tl-val'>\u2192 \"{Esc(Tr(e.Rs, 50))}\"</div>");
                    sb.Append(Card(cls, body2.ToString()));
                }
            }

            // ── Timeline ──
            sb.Append("<h2>Event Timeline</h2>");
            sb.Append("<div class='tl'>");
            foreach (var e in d.Evts)
            {
                string cls = e.Sv == "ERROR" || e.Sv == "CRITICAL" ? "err"
                    : e.Sv == "WARN" ? "warn"
                    : e.Tp.Contains("INGEST") || e.Tp.Contains("PRESET_OK") ? "ok"
                    : e.Tp.Contains("SKIP") ? "skip" : "";

                string ts = e.Tm.Length > 11 ? e.Tm.Substring(11, Math.Min(8, e.Tm.Length - 11)) : "";
                string extra = "";
                if (e.Rn.HasValue) extra += $" ({e.Rn} rows)";
                if (e.Ms.HasValue) extra += $" [{e.Ms}ms]";

                sb.Append($"<div class='tl-item {cls}'>");
                sb.Append($"<span class='tl-time'>{ts}</span> ");
                sb.Append($"<span class='tl-type'>{Ic(e.Tp, e.Sv)} {Esc(e.Tp)}{extra}</span>");
                if (!string.IsNullOrEmpty(e.Mg))
                    sb.Append($"<div class='tl-msg'>{Esc(Tr(e.Mg, 90))}</div>");
                if (!string.IsNullOrEmpty(e.Rw) || !string.IsNullOrEmpty(e.Rs))
                {
                    var vl = new StringBuilder();
                    if (!string.IsNullOrEmpty(e.Cl)) vl.Append($"[{Esc(e.Cl)}] ");
                    if (!string.IsNullOrEmpty(e.Rw)) vl.Append($"\"{Esc(Tr(e.Rw, 30))}\"");
                    if (!string.IsNullOrEmpty(e.Rs)) vl.Append($" \u2192 \"{Esc(Tr(e.Rs, 30))}\"");
                    sb.Append($"<div class='tl-val'>{vl}</div>");
                }
                sb.Append("</div>");
            }
            sb.Append("</div>");

            return sb.ToString();
        }

        // ════════════════════════════════════════════════════════════
        // SECTION 8: HTML COMPONENTS (reusable)
        // ════════════════════════════════════════════════════════════

        static string Card(string cls, string body) =>
            $"<div class='card {cls}'>{body}</div>";

        static string Row(string label, string value, string valCls = "") =>
            $"<div class='row'><span class='lbl'>{Esc(label)}</span><span class='val {valCls}'>{value}</span></div>";

        static string Badge(string cls, string text) =>
            $"<span class='badge {cls}'>{Esc(text)}</span>";

        static string Hint(string text) =>
            $"<div class='hint'>{Esc(text)}</div>";

        static string Alert(string cls, string title, string msg) =>
            $"<div class='card {cls}'><strong>{Esc(title)}</strong><div>{Esc(msg)}</div></div>";

        static string Stat(string num, string label, string cls) =>
            $"<div class='stat {cls}'><div class='n'>{Esc(num)}</div><div class='l'>{Esc(label)}</div></div>";

        static string FlowNode(string cls, string title, string body) =>
            $"<div class='node {cls}'><div class='card {cls}'><strong>{title}</strong><div style='margin-top:4px'>{body}</div></div></div>";

        static string MapRow(string src, string arrow, string tgt, bool ok) =>
            $"<div class='map-row'><span class='map-src'>{src}</span>" +
            $"<span class='map-arrow{(ok ? "" : " fail")}'>{arrow}</span>" +
            $"<span class='map-tgt'>{tgt}</span></div>";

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

        static string Esc(string s) => System.Net.WebUtility.HtmlEncode(s ?? "\u2014");
        static string Tr(string s, int m) => s == null || s.Length <= m ? s : s.Substring(0, m) + "...";
        static int V(Dictionary<string, int> d, string k) => d != null && d.ContainsKey(k) ? d[k] : 0;

        // ════════════════════════════════════════════════════════════
        // SECTION 9: DATA MODELS
        // ════════════════════════════════════════════════════════════

        sealed class Dta
        {
            public string EntityKey, DisplayName, EntityType, Strategy, LicenseTier;
            public string Domain, PkInfo, ParentKey, Error, ViewMode, UxRaw, SysRaw;
            public bool IsActive; public int ColCount;
            public Dictionary<string, string> Ux = new Dictionary<string, string>();
            public Dictionary<string, string> Sys = new Dictionary<string, string>();
            public List<ColI> Cols = new List<ColI>();
            public List<SrcI> Srcs = new List<SrcI>();
            public List<MapI> Maps = new List<MapI>();
            public List<Evt> Evts = new List<Evt>();
            public Dictionary<string, int> Sum = new Dictionary<string, int>();
        }
        sealed class ColI
        {
            public string Key, DType, Header, Tier, Role, UxD = "", LgD = "";
            public int Ord; public bool IsPk, IsReq, IsVirt, IsDeriv, IsVis;
        }
        sealed class SrcI
        {
            public string Key, Prof, Reg, Ver, Lic, Label, Status, At, Hash, SType, Freq;
            public bool Active; public int Rows;
        }
        sealed class MapI
        {
            public string Prof, Tgt, ST, MM, Expr, Chain, DT, Role, Null, Def, Err;
            public bool HasChain, IsPk, IsReq;
        }
        sealed class Evt
        {
            public string Tp, Sv, Mg, Cl, Rw, Rs, Tm;
            public int? Rn, Ms;
        }
    }
}