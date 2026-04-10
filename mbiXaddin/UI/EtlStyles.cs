/* ========================================================================================================
 * FILE: EtlStyles.cs
 * NAMESPACE: mbiXaddin.UI.TaskPane.Views.EtlInspector
 * --------------------------------------------------------------------------------------------------------
 * Centralized CSS + reusable HTML components for all ETL Inspector views.
 * Fluent Design System inspired — matches Microsoft's modern UI language.
 *
 * USED BY:
 *   EtlDashboardBuilder  → DataTable, HealthBar, StatCard
 *   EtlSummaryBuilder    → Card, Row, Badge, ProgressBar
 *   EtlInfoBuilder       → Card, Row, Badge, Hint, Alert, Swatch
 *   EtlFlowBuilder       → FlowNode, MapRow, Stat
 *   EtlLogBuilder        → Timeline, Alert, Badge, DataTable
 *
 * DESIGN TOKENS (Fluent):
 *   Accent:    #0078D4 (Microsoft Blue)
 *   Success:   #107C10 (Green)
 *   Warning:   #FFB900 (Amber)
 *   Error:     #D13438 (Red)
 *   Neutral:   #F3F3F3 / #E5E5E5 / #D1D1D1
 *   Font:      "Segoe UI", system-ui, sans-serif
 *   Radius:    4px (cards), 2px (badges)
 *   Shadows:   0 1px 2px rgba(0,0,0,0.08)
 * ======================================================================================================== */

using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;

namespace mbiXaddin.UI.TaskPane.Views.EtlInspector
{
    /// <summary>
    /// Static helper — provides CSS and HTML component methods for all ETL Inspector views.
    /// All methods are pure functions (no state, no side effects).
    /// </summary>
    public static class EtlStyles
    {
        // ════════════════════════════════════════════════════════════
        // SECTION 1: CSS
        // ════════════════════════════════════════════════════════════

        /// <summary>
        /// Returns the complete CSS for ETL Inspector views.
        /// Fluent Design tokens: Segoe UI, rounded corners, subtle shadows, accent colors.
        /// </summary>
        public static string BuildCss() => @"
/* ── Reset ── */
* { box-sizing: border-box; margin: 0; padding: 0; }

/* ── Base ── */
body {
    font-family: 'Segoe UI', system-ui, -apple-system, sans-serif;
    font-size: 12px;
    color: #242424;
    background: #FAFAFA;
    padding: 12px;
    line-height: 1.5;
    -webkit-font-smoothing: antialiased;
}

/* ── Typography ── */
h1 {
    font-size: 16px;
    font-weight: 600;
    color: #242424;
    margin-bottom: 4px;
}
h1 .accent { color: #0078D4; }

h2 {
    font-size: 13px;
    font-weight: 600;
    color: #242424;
    margin: 16px 0 8px 0;
    padding: 0;
    display: flex;
    align-items: center;
    gap: 6px;
}
h2 .count {
    font-weight: 400;
    color: #707070;
    font-size: 12px;
}

.subtitle {
    font-size: 12px;
    color: #707070;
    margin-bottom: 12px;
}

/* ── Cards (Fluent) ── */
.card {
    background: #FFFFFF;
    border: 1px solid #E5E5E5;
    border-radius: 4px;
    padding: 10px 12px;
    margin: 6px 0;
    box-shadow: 0 1px 2px rgba(0,0,0,0.04);
    transition: box-shadow 0.15s ease;
}
.card:hover {
    box-shadow: 0 2px 4px rgba(0,0,0,0.08);
}
.card.accent  { border-left: 3px solid #0078D4; }
.card.success { border-left: 3px solid #107C10; }
.card.warning { border-left: 3px solid #FFB900; }
.card.error   { border-left: 3px solid #D13438; }
.card.muted   { border-left: 3px solid #D1D1D1; }
.card.clickable { cursor: pointer; }
.card.clickable:hover { background: #F5F5F5; }

/* ── Card Header ── */
.card-header {
    display: flex;
    align-items: center;
    justify-content: space-between;
    margin-bottom: 6px;
}
.card-title {
    font-weight: 600;
    font-size: 12px;
    color: #242424;
}

/* ── Key-Value Rows ── */
.row {
    display: flex;
    padding: 2px 0;
    font-size: 11.5px;
}
.row .lbl {
    width: 100px;
    color: #707070;
    flex-shrink: 0;
    font-weight: 400;
}
.row .val {
    flex: 1;
    color: #242424;
    font-weight: 400;
}
.row .val.success { color: #107C10; }
.row .val.warning { color: #C67F00; }
.row .val.error   { color: #D13438; }
.row .val.muted   { color: #A0A0A0; }
.row .val.accent  { color: #0078D4; }
.row .val.code    { font-family: 'Cascadia Code', 'Consolas', monospace; font-size: 11px; }

/* ── Badges (Fluent Pill) ── */
.badge {
    display: inline-block;
    padding: 1px 8px;
    border-radius: 10px;
    font-size: 10px;
    font-weight: 600;
    margin: 0 2px;
    vertical-align: middle;
    letter-spacing: 0.2px;
}
.badge.pk      { background: #0078D4; color: #FFF; }
.badge.req     { background: #FFB900; color: #3D3200; }
.badge.engine  { background: #107C10; color: #FFF; }
.badge.type    { background: #F0F0F0; color: #505050; }
.badge.hidden  { background: #FFF3CD; color: #856404; }
.badge.virtual { background: #E8E8E8; color: #707070; }
.badge.derived { background: #E0F0FF; color: #004E8C; }
.badge.ok      { background: #DFF6DD; color: #0E700E; }
.badge.warn    { background: #FFF4CE; color: #835C00; }
.badge.err     { background: #FDE7E9; color: #A80000; }
.badge.skip    { background: #F0F0F0; color: #707070; }
.badge.info    { background: #E0F0FF; color: #004E8C; }
.badge.teaser  { background: #F3E8FF; color: #5C2D91; }

/* ── Alerts ── */
.alert {
    border-radius: 4px;
    padding: 8px 12px;
    margin: 6px 0;
    font-size: 11.5px;
    display: flex;
    align-items: flex-start;
    gap: 8px;
}
.alert .alert-icon { font-size: 14px; flex-shrink: 0; margin-top: 1px; }
.alert .alert-body { flex: 1; }
.alert .alert-title { font-weight: 600; margin-bottom: 2px; }
.alert.info    { background: #EFF6FC; border: 1px solid #BDE0FF; color: #004E8C; }
.alert.success { background: #DFF6DD; border: 1px solid #9BE09B; color: #0E700E; }
.alert.warning { background: #FFF4CE; border: 1px solid #FFE090; color: #835C00; }
.alert.error   { background: #FDE7E9; border: 1px solid #F1BBBC; color: #A80000; }

/* ── Hints ── */
.hint {
    color: #0078D4;
    font-size: 11px;
    padding: 2px 0 2px 16px;
    position: relative;
}
.hint::before {
    content: 'ℹ';
    position: absolute;
    left: 0;
    font-size: 11px;
}

/* ── Stats Grid ── */
.stats {
    display: flex;
    gap: 8px;
    margin: 10px 0;
    flex-wrap: wrap;
}
.stat {
    text-align: center;
    padding: 8px 14px;
    border: 1px solid #E5E5E5;
    border-radius: 4px;
    min-width: 65px;
    background: #FFFFFF;
    box-shadow: 0 1px 2px rgba(0,0,0,0.04);
}
.stat .n {
    font-size: 20px;
    font-weight: 700;
    line-height: 1.2;
}
.stat .l {
    font-size: 9px;
    color: #707070;
    text-transform: uppercase;
    letter-spacing: 0.5px;
    margin-top: 2px;
}
.stat.green .n  { color: #107C10; }
.stat.amber .n  { color: #C67F00; }
.stat.red .n    { color: #D13438; }
.stat.blue .n   { color: #0078D4; }

/* ── Data Table (Fluent) ── */
.data-table {
    width: 100%;
    border-collapse: collapse;
    font-size: 11.5px;
    margin: 8px 0;
}
.data-table th {
    text-align: left;
    padding: 6px 8px;
    background: #F3F3F3;
    color: #242424;
    font-weight: 600;
    font-size: 11px;
    border-bottom: 1px solid #E5E5E5;
    white-space: nowrap;
}
.data-table td {
    padding: 5px 8px;
    border-bottom: 1px solid #F0F0F0;
    color: #424242;
}
.data-table tr:hover td {
    background: #F5F5F5;
}
.data-table tr.clickable {
    cursor: pointer;
}
.data-table tr.clickable:hover td {
    background: #EFF6FC;
}

/* ── Progress Bar ── */
.progress-bar {
    height: 6px;
    background: #E5E5E5;
    border-radius: 3px;
    overflow: hidden;
    margin: 4px 0;
}
.progress-bar .fill {
    height: 100%;
    border-radius: 3px;
    transition: width 0.3s ease;
}
.progress-bar .fill.green  { background: #107C10; }
.progress-bar .fill.amber  { background: #FFB900; }
.progress-bar .fill.red    { background: #D13438; }
.progress-bar .fill.blue   { background: #0078D4; }

/* ── Color Swatch ── */
.swatch {
    display: inline-block;
    width: 12px;
    height: 12px;
    border-radius: 2px;
    vertical-align: middle;
    margin-right: 4px;
    border: 1px solid #D1D1D1;
}

/* ── Pipeline Flow ── */
.flow {
    position: relative;
    padding-left: 28px;
    margin: 10px 0;
}
.flow::before {
    content: '';
    position: absolute;
    left: 13px;
    top: 0;
    bottom: 0;
    width: 2px;
    background: #E5E5E5;
}

.node {
    position: relative;
    margin-bottom: 14px;
}
.node::before {
    content: '';
    position: absolute;
    left: -21px;
    top: 10px;
    width: 10px;
    height: 10px;
    border-radius: 50%;
    border: 2px solid #D1D1D1;
    background: #FFF;
}
.node.ok::before      { background: #107C10; border-color: #107C10; }
.node.warning::before { background: #FFB900; border-color: #FFB900; }
.node.error::before   { background: #D13438; border-color: #D13438; }
.node.skip::before    { background: #D1D1D1; border-color: #A0A0A0; }
.node.active::before  { background: #0078D4; border-color: #0078D4; animation: pulse 1.5s infinite; }

@keyframes pulse {
    0%, 100% { box-shadow: 0 0 0 0 rgba(0,120,212,0.3); }
    50% { box-shadow: 0 0 0 4px rgba(0,120,212,0); }
}

.node .card { margin: 0; }

/* ── Mapping Arrows ── */
.map-row {
    display: flex;
    align-items: center;
    padding: 2px 0;
    font-size: 11px;
}
.map-src {
    color: #707070;
    min-width: 110px;
    text-align: right;
    padding-right: 6px;
    font-family: 'Cascadia Code', 'Consolas', monospace;
    font-size: 10.5px;
}
.map-arrow {
    color: #0078D4;
    padding: 0 4px;
    font-weight: bold;
    font-size: 12px;
}
.map-arrow.fail { color: #D13438; }
.map-tgt {
    font-weight: 600;
    font-size: 11px;
}
.map-detail {
    color: #707070;
    font-size: 10px;
    padding-left: 120px;
    font-family: 'Cascadia Code', 'Consolas', monospace;
}

/* ── Timeline (Fluent) ── */
.timeline {
    border-left: 2px solid #E5E5E5;
    margin-left: 8px;
    padding-left: 16px;
}
.tl-item {
    position: relative;
    margin-bottom: 10px;
    padding: 4px 0;
}
.tl-item::before {
    content: '';
    position: absolute;
    left: -21px;
    top: 7px;
    width: 8px;
    height: 8px;
    border-radius: 50%;
    background: #0078D4;
}
.tl-item.ok::before      { background: #107C10; }
.tl-item.warning::before { background: #FFB900; }
.tl-item.error::before   { background: #D13438; }
.tl-item.skip::before    { background: #D1D1D1; }

.tl-time {
    font-size: 10px;
    color: #A0A0A0;
    font-family: 'Cascadia Code', 'Consolas', monospace;
}
.tl-type {
    font-weight: 600;
    font-size: 11px;
    color: #242424;
    margin-left: 4px;
}
.tl-msg {
    font-size: 11px;
    color: #606060;
    margin-top: 1px;
}
.tl-val {
    font-size: 10px;
    color: #0078D4;
    font-family: 'Cascadia Code', 'Consolas', monospace;
    margin-top: 1px;
}

/* ── Persistent Alert Banner ── */
.persistent-alert {
    display: flex;
    align-items: center;
    gap: 8px;
    padding: 6px 10px;
    border-radius: 4px;
    font-size: 11px;
    margin: 3px 0;
}
.persistent-alert.error {
    background: #FDE7E9;
    border: 1px solid #F1BBBC;
    color: #A80000;
}
.persistent-alert.warning {
    background: #FFF4CE;
    border: 1px solid #FFE090;
    color: #835C00;
}
.persistent-alert .since {
    font-size: 9px;
    color: #A0A0A0;
    margin-left: auto;
    white-space: nowrap;
}

/* ── Section Divider ── */
.divider {
    border: none;
    border-top: 1px solid #E5E5E5;
    margin: 12px 0;
}

/* ── Scrollbar (Fluent thin) ── */
::-webkit-scrollbar { width: 6px; }
::-webkit-scrollbar-track { background: transparent; }
::-webkit-scrollbar-thumb { background: #C8C8C8; border-radius: 3px; }
::-webkit-scrollbar-thumb:hover { background: #A0A0A0; }

/* ── Selection ── */
::selection { background: #B4D6FA; color: #000; }
";

        // ════════════════════════════════════════════════════════════
        // SECTION 2: PAGE WRAPPER
        // ════════════════════════════════════════════════════════════

        /// <summary>
        /// Wraps HTML body content in a complete page with DOCTYPE, meta, and CSS.
        /// </summary>
        public static string WrapPage(string bodyHtml)
        {
            return "<!DOCTYPE html><html><head>" +
                   "<meta http-equiv='X-UA-Compatible' content='IE=edge'>" +
                   "<meta charset='utf-8'>" +
                   $"<style>{BuildCss()}</style>" +
                   $"</head><body>{bodyHtml}</body></html>";
        }

        // ════════════════════════════════════════════════════════════
        // SECTION 3: HTML COMPONENTS
        // ════════════════════════════════════════════════════════════

        // ── Cards ──

        /// <summary>Card with optional accent border class: accent, success, warning, error, muted.</summary>
        public static string Card(string cls, string body) =>
            $"<div class='card {cls}'>{body}</div>";

        /// <summary>Clickable card (triggers JavaScript sendPrompt or navigation).</summary>
        public static string ClickableCard(string cls, string body, string onClick = "") =>
            $"<div class='card clickable {cls}' onclick=\"{onClick}\">{body}</div>";

        /// <summary>Card with a header row (title + right-side content).</summary>
        public static string CardWithHeader(string cls, string title, string rightContent, string body) =>
            $"<div class='card {cls}'>" +
            $"<div class='card-header'><span class='card-title'>{title}</span>{rightContent}</div>" +
            $"{body}</div>";

        // ── Key-Value Rows ──

        /// <summary>Key-value row. valCls: success, warning, error, muted, accent, code.</summary>
        public static string Row(string label, string value, string valCls = "") =>
            $"<div class='row'><span class='lbl'>{Esc(label)}</span><span class='val {valCls}'>{value}</span></div>";

        // ── Badges ──

        /// <summary>Pill badge. cls: pk, req, engine, type, hidden, virtual, derived, ok, warn, err, skip, info, teaser.</summary>
        public static string Badge(string cls, string text) =>
            $"<span class='badge {cls}'>{Esc(text)}</span>";

        // ── Alerts ──

        /// <summary>Alert banner. cls: info, success, warning, error.</summary>
        public static string Alert(string cls, string title, string message)
        {
            string icon;
            switch (cls)
            {
                case "error": icon = "🔴"; break;
                case "warning": icon = "🟡"; break;
                case "success": icon = "🟢"; break;
                default: icon = "🔵"; break;
            }
            return $"<div class='alert {cls}'>" +
                   $"<span class='alert-icon'>{icon}</span>" +
                   $"<div class='alert-body'><div class='alert-title'>{Esc(title)}</div>{Esc(message)}</div>" +
                   $"</div>";
        }

        // ── Hints ──

        /// <summary>Informational hint with ℹ prefix.</summary>
        public static string Hint(string text) =>
            $"<div class='hint'>{Esc(text)}</div>";

        // ── Stats ──

        /// <summary>Stat card for dashboards. cls: green, amber, red, blue.</summary>
        public static string Stat(string number, string label, string cls = "") =>
            $"<div class='stat {cls}'><div class='n'>{Esc(number)}</div><div class='l'>{Esc(label)}</div></div>";

        /// <summary>Stats container (flex row).</summary>
        public static string StatsRow(params string[] stats) =>
            $"<div class='stats'>{string.Join("", stats)}</div>";

        // ── Progress Bar ──

        /// <summary>Progress bar. colorCls: green, amber, red, blue.</summary>
        public static string ProgressBar(int percent, string colorCls = "blue") =>
            $"<div class='progress-bar'><div class='fill {colorCls}' style='width:{Math.Max(0, Math.Min(100, percent))}%'></div></div>";

        /// <summary>Progress bar with label: "8/10 columns mapped (80%)"</summary>
        public static string ProgressWithLabel(int current, int total, string label)
        {
            int pct = total > 0 ? (current * 100 / total) : 0;
            string colorCls = pct >= 80 ? "green" : pct >= 50 ? "amber" : "red";
            return $"<div style='font-size:11px;color:#606060'>{current}/{total} {Esc(label)} ({pct}%)</div>" +
                   ProgressBar(pct, colorCls);
        }

        // ── Color Swatch ──

        /// <summary>Inline color swatch (12x12 px).</summary>
        public static string Swatch(string hexColor) =>
            !string.IsNullOrEmpty(hexColor)
                ? $"<span class='swatch' style='background:{hexColor}'></span>"
                : "";

        // ── Data Table ──

        /// <summary>Builds an HTML data table from headers and rows.</summary>
        public static string DataTable(string[] headers, List<string[]> rows, bool clickable = false)
        {
            var sb = new StringBuilder();
            sb.Append("<table class='data-table'><thead><tr>");
            foreach (var h in headers)
                sb.Append($"<th>{Esc(h)}</th>");
            sb.Append("</tr></thead><tbody>");

            foreach (var row in rows)
            {
                sb.Append(clickable ? "<tr class='clickable'>" : "<tr>");
                foreach (var cell in row)
                    sb.Append($"<td>{cell}</td>"); // cell may contain HTML (badges)
                sb.Append("</tr>");
            }

            sb.Append("</tbody></table>");
            return sb.ToString();
        }

        // ── Pipeline Flow ──

        /// <summary>Flow node for pipeline visualization. cls: ok, warning, error, skip, active.</summary>
        public static string FlowNode(string cls, string title, string body) =>
            $"<div class='node {cls}'>" +
            $"<div class='card {cls}'>" +
            $"<div class='card-title'>{title}</div>" +
            $"<div style='margin-top:4px'>{body}</div>" +
            $"</div></div>";

        /// <summary>Mapping arrow row: source → target.</summary>
        public static string MapRow(string src, string arrow, string tgt, bool ok) =>
            $"<div class='map-row'>" +
            $"<span class='map-src'>{src}</span>" +
            $"<span class='map-arrow{(ok ? "" : " fail")}'>{arrow}</span>" +
            $"<span class='map-tgt'>{tgt}</span>" +
            $"</div>";

        /// <summary>Map detail line (indented, monospace).</summary>
        public static string MapDetail(string text) =>
            $"<div class='map-detail'>↳ {Esc(text)}</div>";

        // ── Timeline ──

        /// <summary>Timeline item. cls: ok, warning, error, skip.</summary>
        public static string TimelineItem(string cls, string time, string type, string message,
            string extra = null, string rawValue = null, string resolvedValue = null)
        {
            var sb = new StringBuilder();
            sb.Append($"<div class='tl-item {cls}'>");
            sb.Append($"<span class='tl-time'>{Esc(time)}</span>");
            sb.Append($"<span class='tl-type'>{EventIcon(type, cls)} {Esc(type)}{(extra != null ? $" {Esc(extra)}" : "")}</span>");

            if (!string.IsNullOrEmpty(message))
                sb.Append($"<div class='tl-msg'>{Esc(Tr(message, 100))}</div>");

            if (!string.IsNullOrEmpty(rawValue) || !string.IsNullOrEmpty(resolvedValue))
            {
                sb.Append("<div class='tl-val'>");
                if (!string.IsNullOrEmpty(rawValue))
                    sb.Append($"\"{Esc(Tr(rawValue, 40))}\"");
                if (!string.IsNullOrEmpty(resolvedValue))
                    sb.Append($" → \"{Esc(Tr(resolvedValue, 40))}\"");
                sb.Append("</div>");
            }

            sb.Append("</div>");
            return sb.ToString();
        }

        // ── Persistent Alerts ──

        /// <summary>Persistent alert banner with "since" date.</summary>
        public static string PersistentAlert(string cls, string message, string since, int occurrences = 1)
        {
            string icon = cls == "error" ? "🔴" : "🟡";
            string countBadge = occurrences > 1 ? $" <span class='badge skip'>×{occurrences}</span>" : "";
            return $"<div class='persistent-alert {cls}'>" +
                   $"{icon} {Esc(message)}{countBadge}" +
                   $"<span class='since'>Since {Esc(since)}</span>" +
                   $"</div>";
        }

        // ── Section Helpers ──

        /// <summary>Section title: "📋 Schema (12 columns)"</summary>
        public static string SectionTitle(string icon, string title, int? count = null) =>
            $"<h2>{icon} {Esc(title)}" +
            (count.HasValue ? $" <span class='count'>({count})</span>" : "") +
            "</h2>";

        /// <summary>Horizontal divider line.</summary>
        public static string Divider() => "<hr class='divider'>";

        // ════════════════════════════════════════════════════════════
        // SECTION 4: EVENT ICONS
        // ════════════════════════════════════════════════════════════

        /// <summary>
        /// Returns an icon character for a pipeline event type.
        /// </summary>
        public static string EventIcon(string eventType, string severity = "")
        {
            if (severity == "error" || severity == "ERROR" || severity == "CRITICAL") return "✘";
            if (severity == "warning" || severity == "WARN") return "⚠";

            switch (eventType?.ToUpperInvariant())
            {
                case "SYNC_START": return "▶";
                case "SYNC_END": return "■";
                case "SYNC_SKIP": return "⏭";
                case "INGEST": return "✔";
                case "MAP_RESOLVE": return "→";
                case "MAP_FAIL": return "✗";
                case "MAP_CONSTANT": return "═";
                case "PRESET_OK": return "✓";
                case "SCHEMA_DRIFT": return "⚡";
                case "SCHEMA_CREATE": return "🆕";
                case "DEFAULT_USED": return "←";
                case "NULL_STORED": return "∅";
                case "ROW_DROP": return "−";
                case "VALIDATE": return "☑";
                case "VALIDATE_FAIL": return "☒";
                case "ACCESS_BLOCKED": return "🔒";
                case "REGION_BLOCKED": return "🌍";
                case "TRANSFORM_FAIL": return "⚙";
                default: return "•";
            }
        }

        // ════════════════════════════════════════════════════════════
        // SECTION 5: STATUS HELPERS
        // ════════════════════════════════════════════════════════════

        /// <summary>Returns a status badge based on sync status string.</summary>
        public static string StatusBadge(string status)
        {
            switch (status?.ToUpperInvariant())
            {
                case "SYNCED": return Badge("ok", "SYNCED");
                case "SCHEMA_REBUILT": return Badge("warn", "REBUILT");
                case "SCHEMA_CREATED": return Badge("info", "NEW");
                case "TEASER": return Badge("teaser", "TEASER");
                case "NEVER_SYNCED": return Badge("skip", "NEVER");
                case "PARTIAL": return Badge("warn", "PARTIAL");
                case "FAILED": return Badge("err", "FAILED");
                default: return Badge("skip", status ?? "UNKNOWN");
            }
        }

        /// <summary>Returns a colored entity status icon.</summary>
        public static string EntityStatusIcon(string status, bool isActive)
        {
            if (!isActive) return "○";
            switch (status?.ToUpperInvariant())
            {
                case "SYNCED": return "✅";
                case "PARTIAL": return "🟡";
                case "FAILED": return "❌";
                case "TEASER": return "🔒";
                case null:
                case "NEVER_SYNCED": return "⏳";
                default: return "●";
            }
        }

        // ════════════════════════════════════════════════════════════
        // SECTION 6: TEXT HELPERS
        // ════════════════════════════════════════════════════════════

        /// <summary>HTML-escapes a string. Returns "—" for null.</summary>
        public static string Esc(string s) =>
            System.Net.WebUtility.HtmlEncode(s ?? "—");

        /// <summary>Truncates a string with "..." suffix.</summary>
        public static string Tr(string s, int maxLen)
        {
            if (s == null || s.Length <= maxLen) return s;
            return s.Substring(0, maxLen) + "…";
        }

        /// <summary>Formats a nullable int with thousands separator.</summary>
        public static string FormatNum(int? value) =>
            value.HasValue ? value.Value.ToString("N0") : "—";

        /// <summary>Formats a nullable long with thousands separator.</summary>
        public static string FormatNum(long? value) =>
            value.HasValue ? value.Value.ToString("N0") : "—";
    }
}