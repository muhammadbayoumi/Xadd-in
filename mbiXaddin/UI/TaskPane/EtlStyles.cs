/* ========================================================================================================
 * FILE: EtlStyles.cs
 * NAMESPACE: mbiXaddin.UI.TaskPane.Views.EtlInspector
 * --------------------------------------------------------------------------------------------------------
 * Centralized CSS + reusable HTML components for all ETL Inspector views.
 * Fluent Design System inspired — matches Microsoft's modern UI language.
 *
 * STRUCTURE (each section independently editable):
 *   Section 1:  CSS              — BuildCssInternal() [cached via Lazy<T>]
 *   Section 2:  Page Wrapper     — WrapPage()
 *   Section 3:  Layout           — Card, Section (collapsible), Divider
 *   Section 4:  Key-Value        — KvBegin, Kv, KvEnd (table-based)
 *   Section 5:  Data Display     — Row, DataTable, Badge, Dot, Swatch
 *   Section 6:  Feedback         — Alert, InfoHint, Hint
 *   Section 7:  Metrics          — Stat, StatsRow, ProgressBar, ProgressWithLabel
 *   Section 8:  Pipeline         — FlowNode, MapRow, MapDetail, TimelineItem
 *   Section 9:  Persistent       — PersistentAlert
 *   Section 10: Status           — StatusBadge, EntityStatusDot, EntityStatusIcon, EventIcon
 *   Section 11: Text Helpers     — Esc, Tr, FormatNum
 *
 * DESIGN RULES:
 *   - No emoji — use Dot(), CSS icons, Unicode HTML entities only
 *   - CSS is cached (Lazy<string>) — built once, reused forever
 *   - Colors documented at top of CSS as reference (not CSS variables — IE compat)
 *   - Responsive: adapts to TaskPane width changes
 *
 * COLOR PALETTE (Fluent Design):
 *   Primary:  #0078D4    Success: #107C10    Warning: #FFB900    Error: #D13438
 *   Bg:       #FAFAFA    Card:    #FFFFFF    Border:  #E5E5E5    Muted:  #A0A0A0
 *   Text:     #242424    Label:   #5C5C5C    Subtle:  #707070
 * ======================================================================================================== */

using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using mbiXaddin.Core.Constants;            // SyncStatus token vocabulary
using mbiXaddin.Core.Logging;
using mbiXaddin.Infrastructure.Security;   // LicenseServerTime — the project's InvariantCulture instant parser

namespace mbiXaddin.UI.TaskPane.Views.EtlInspector
{
    public static class EtlStyles
    {
        // ════════════════════════════════════════════════════════════
        // SECTION 1: CSS (cached — built once via Lazy<T>)
        // ════════════════════════════════════════════════════════════

        private static readonly Lazy<string> _cachedCss = new Lazy<string>(() => BuildCssInternal());

        /// <summary>Returns cached CSS string. Built once on first access.</summary>
        public static string BuildCss() => _cachedCss.Value;

        private static string BuildCssInternal() => @"
/* ═══ Reset ═══ */
* { box-sizing: border-box; margin: 0; padding: 0; }

/* ═══ Base ═══ */
body {
    font-family: 'Segoe UI', system-ui, -apple-system, sans-serif;
    font-size: 12px;
    color: #242424;
    background: #FAFAFA;
    padding: 12px;
    line-height: 1.5;
    -webkit-font-smoothing: antialiased;
}

/* ═══ Typography ═══ */
h1 { font-size: 16px; font-weight: 600; color: #242424; margin-bottom: 4px; }
h1 .accent { color: #0078D4; }
.subtitle { font-size: 12px; color: #707070; margin-bottom: 12px; }

/* ═══ Cards ═══ */
.card {
    background: #FFF;
    border: 1px solid #E5E5E5;
    border-radius: 4px;
    padding: 10px 12px;
    margin: 6px 0;
    box-shadow: 0 1px 2px rgba(0,0,0,0.04);
}
.card:hover { box-shadow: 0 2px 4px rgba(0,0,0,0.08); }
.card.accent  { border-left: 3px solid #0078D4; }
.card.success { border-left: 3px solid #107C10; }
.card.warning { border-left: 3px solid #FFB900; }
.card.error   { border-left: 3px solid #D13438; }
.card.muted   { border-left: 3px solid #D1D1D1; }
.card.clickable { cursor: pointer; }
.card.clickable:hover { background: #F5F5F5; }

.card-header {
    display: flex;
    align-items: center;
    justify-content: space-between;
    margin-bottom: 6px;
}
.card-title { font-weight: 600; font-size: 12px; color: #242424; }

/* ═══ Collapsible Sections ═══ */
.section { margin-bottom: 8px; }

.section-header {
    display: flex;
    align-items: center;
    padding: 8px 10px;
    cursor: pointer;
    user-select: none;
    gap: 6px;
    background: #F3F3F3;
    border: 1px solid #E5E5E5;
    border-radius: 4px 4px 0 0;
}
.section-header:hover { background: #EBEBEB; }

.section.collapsed .section-header {
    border-radius: 4px;
}

.section-toggle {
    width: 16px; height: 16px;
    font-size: 10px; color: #707070;
    display: flex; align-items: center; justify-content: center;
    transition: transform 0.15s ease;
    flex-shrink: 0;
}
.section.collapsed .section-toggle { transform: rotate(-90deg); }

.section-title { font-size: 13px; font-weight: 600; color: #242424; flex: 1; }
.section-count { font-size: 11px; font-weight: 400; color: #707070; }

.section-body {
    padding: 8px 10px 10px 10px;
    background: #FFFFFF;
    border: 1px solid #E5E5E5;
    border-top: none;
    border-radius: 0 0 4px 4px;
}
.section.collapsed .section-body { display: none; }

/* ═══ Key-Value Table ═══ */
.kv-table { width: 100%; border-collapse: collapse; font-size: 11.5px; }
.kv-table tr:first-child { border-top: none; }
.kv-table tr:last-child { border-bottom: none; }
.kv-table td { padding: 5px 0; vertical-align: middle; }
.kv-table td.k {
    width: 110px;
    color: #5C5C5C;
    font-weight: 600;
    padding-right: 12px;
    white-space: nowrap;
}
.kv-table td.v {
    color: #242424;
    word-break: break-word;
    line-height: 1.6;
}
.kv-table td.v.ok    { color: #107C10; }
.kv-table td.v.warn  { color: #C67F00; }
.kv-table td.v.err   { color: #D13438; }
.kv-table td.v.muted { color: #A0A0A0; }
.kv-table td.v.accent{ color: #0078D4; }
.kv-table td.v.code  { font-family: 'Cascadia Code','Consolas',monospace; font-size: 11px; }

/* ═══ Flex Row (legacy — used by Dashboard/Summary) ═══ */
.row { display: flex; padding: 2px 0; font-size: 11.5px; }
.row .lbl { width: 100px; color: #707070; flex-shrink: 0; }
.row .val { flex: 1; color: #242424; }
.row .val.success { color: #107C10; }
.row .val.warning { color: #C67F00; }
.row .val.error   { color: #D13438; }
.row .val.muted   { color: #A0A0A0; }
.row .val.accent  { color: #0078D4; }
.row .val.code    { font-family: 'Cascadia Code','Consolas',monospace; font-size: 11px; }

/* ═══ Badges ═══ */
.badge {
    display: inline-block;
    padding: 2px 8px;
    border-radius: 3px;
    font-size: 10px;
    font-weight: 600;
    margin: 0 2px;
    vertical-align: baseline;
    letter-spacing: 0.2px;
    line-height: 1.4;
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

/* ═══ Status Dot ═══ */
.dot {
    display: inline-block;
    width: 8px; height: 8px;
    border-radius: 50%;
    margin-right: 4px;
    vertical-align: middle;
}
.dot.green { background: #107C10; }
.dot.amber { background: #FFB900; }
.dot.red   { background: #D13438; }
.dot.gray  { background: #A0A0A0; }
.dot.blue  { background: #0078D4; }

/* ═══ Alerts ═══ */
.alert {
    border-radius: 4px;
    padding: 8px 12px;
    margin: 6px 0;
    font-size: 11.5px;
    display: flex;
    align-items: flex-start;
    gap: 8px;
}
.alert .alert-icon {
    width: 18px; height: 18px;
    border-radius: 50%;
    flex-shrink: 0;
    margin-top: 1px;
    display: flex; align-items: center; justify-content: center;
    font-size: 10px; font-weight: 700;
}
.alert .alert-body { flex: 1; }
.alert .alert-title { font-weight: 600; margin-bottom: 2px; }
.alert.info    { background: #EFF6FC; border: 1px solid #BDE0FF; color: #004E8C; }
.alert.info .alert-icon    { background: #0078D4; color: #FFF; }
.alert.success { background: #DFF6DD; border: 1px solid #9BE09B; color: #0E700E; }
.alert.success .alert-icon { background: #107C10; color: #FFF; }
.alert.warning { background: #FFF4CE; border: 1px solid #FFE090; color: #835C00; }
.alert.warning .alert-icon { background: #FFB900; color: #3D3200; }
.alert.error   { background: #FDE7E9; border: 1px solid #F1BBBC; color: #A80000; }
.alert.error .alert-icon   { background: #D13438; color: #FFF; }

/* ═══ Info Hint ═══ */
.info-hint {
    color: #0078D4;
    font-size: 11px;
    padding: 3px 0 3px 22px;
    position: relative;
    line-height: 1.4;
}
.info-hint::before {
    content: 'i';
    position: absolute;
    left: 4px; top: 3px;
    width: 14px; height: 14px;
    border-radius: 50%;
    background: #EFF6FC;
    color: #0078D4;
    font-size: 9px; font-weight: 700;
    text-align: center;
    line-height: 14px;
    border: 1px solid #BDE0FF;
}

/* ═══ Stats ═══ */
.stats { display: flex; gap: 8px; margin: 10px 0; flex-wrap: wrap; }
.stat {
    text-align: center;
    padding: 8px 14px;
    border: 1px solid #E5E5E5;
    border-radius: 4px;
    min-width: 65px;
    background: #FFF;
    box-shadow: 0 1px 2px rgba(0,0,0,0.04);
}
.stat .n { font-size: 20px; font-weight: 700; line-height: 1.2; }
.stat .l { font-size: 9px; color: #707070; text-transform: uppercase; letter-spacing: 0.5px; margin-top: 2px; }
.stat.green .n { color: #107C10; }
.stat.amber .n { color: #C67F00; }
.stat.red .n   { color: #D13438; }
.stat.blue .n  { color: #0078D4; }

/* ═══ Data Table ═══ */
.data-table { width: 100%; border-collapse: collapse; font-size: 11.5px; margin: 8px 0; }
.data-table th {
    text-align: left; padding: 6px 8px;
    background: #F3F3F3; color: #242424;
    font-weight: 600; font-size: 11px;
    border-bottom: 1px solid #E5E5E5;
    white-space: nowrap;
}
.data-table td {
    padding: 5px 8px;
    border-bottom: 1px solid #F0F0F0;
    color: #424242;
    white-space: nowrap;
}
.data-table td:nth-child(2) {
    white-space: normal;
    min-width: 90px;
}
.data-table { table-layout: auto; }
.data-table td:first-child { text-align: center; width: 24px; }
.data-table tr:hover td { background: #F5F5F5; }
.data-table tr.clickable { cursor: pointer; }
.data-table tr.clickable:hover td { background: #EFF6FC; }

/* ═══ Progress Bar ═══ */
.progress-bar { height: 6px; background: #E5E5E5; border-radius: 3px; overflow: hidden; margin: 4px 0; }
.progress-bar .fill { height: 100%; border-radius: 3px; transition: width 0.3s ease; }
.progress-bar .fill.green { background: #107C10; }
.progress-bar .fill.amber { background: #FFB900; }
.progress-bar .fill.red   { background: #D13438; }
.progress-bar .fill.blue  { background: #0078D4; }

/* ═══ Color Swatch ═══ */
.swatch {
    display: inline-block;
    width: 12px; height: 12px;
    border-radius: 2px;
    vertical-align: middle;
    margin-right: 4px;
    border: 1px solid #D1D1D1;
}

/* ═══ Pipeline Flow ═══ */
.flow { position: relative; padding-left: 28px; margin: 10px 0; }
.flow::before {
    content: ''; position: absolute;
    left: 13px; top: 0; bottom: 0;
    width: 2px; background: #E5E5E5;
}
.node { position: relative; margin-bottom: 14px; }
.node::before {
    content: ''; position: absolute;
    left: -21px; top: 10px;
    width: 10px; height: 10px;
    border-radius: 50%;
    border: 2px solid #D1D1D1; background: #FFF;
}
.node.ok::before      { background: #107C10; border-color: #107C10; }
.node.warning::before { background: #FFB900; border-color: #FFB900; }
.node.error::before   { background: #D13438; border-color: #D13438; }
.node.skip::before    { background: #D1D1D1; border-color: #A0A0A0; }
.node.active::before  { background: #0078D4; border-color: #0078D4; }
.node .card { margin: 0; }

/* ═══ Mapping Arrows ═══ */
.map-row { display: flex; align-items: center; padding: 2px 0; font-size: 11px; }
.map-src {
    color: #707070; min-width: 110px; text-align: right; padding-right: 6px;
    font-family: 'Cascadia Code','Consolas',monospace; font-size: 10.5px;
}
.map-arrow { color: #0078D4; padding: 0 4px; font-weight: bold; font-size: 12px; }
.map-arrow.fail { color: #D13438; }
.map-tgt { font-weight: 600; font-size: 11px; }
.map-detail {
    color: #707070; font-size: 10px; padding-left: 120px;
    font-family: 'Cascadia Code','Consolas',monospace;
}

/* ═══ Timeline ═══ */
.timeline { border-left: 2px solid #E5E5E5; margin-left: 8px; padding-left: 16px; }
.tl-item { position: relative; margin-bottom: 10px; padding: 4px 0; }
.tl-item::before {
    content: ''; position: absolute;
    left: -21px; top: 7px;
    width: 8px; height: 8px;
    border-radius: 50%; background: #0078D4;
}
.tl-item.ok::before      { background: #107C10; }
.tl-item.warning::before { background: #FFB900; }
.tl-item.error::before   { background: #D13438; }
.tl-item.skip::before    { background: #D1D1D1; }
.tl-time { font-size: 10px; color: #A0A0A0; font-family: 'Cascadia Code','Consolas',monospace; }
.tl-type { font-weight: 600; font-size: 11px; color: #242424; margin-left: 4px; }
.tl-msg  { font-size: 11px; color: #606060; margin-top: 1px; }
.tl-val  { font-size: 10px; color: #0078D4; font-family: 'Cascadia Code','Consolas',monospace; margin-top: 1px; }

/* ═══ Persistent Alerts ═══ */
.persistent-alert {
    display: flex; align-items: center; gap: 8px;
    padding: 6px 10px; border-radius: 4px;
    font-size: 11px; margin: 3px 0;
}
.persistent-alert.error   { background: #FDE7E9; border: 1px solid #F1BBBC; color: #A80000; }
.persistent-alert.warning { background: #FFF4CE; border: 1px solid #FFE090; color: #835C00; }
.persistent-alert .pa-dot {
    width: 8px; height: 8px; border-radius: 50%; flex-shrink: 0;
}
.persistent-alert.error .pa-dot   { background: #D13438; }
.persistent-alert.warning .pa-dot { background: #FFB900; }
.persistent-alert .since {
    font-size: 9px; color: #A0A0A0; margin-left: auto; white-space: nowrap;
}

/* ═══ Divider ═══ */
.divider { border: none; border-top: 1px solid #E5E5E5; margin: 12px 0; }

/* ═══ Scrollbar ═══ */
::-webkit-scrollbar { width: 6px; }
::-webkit-scrollbar-track { background: transparent; }
::-webkit-scrollbar-thumb { background: #C8C8C8; border-radius: 3px; }
::-webkit-scrollbar-thumb:hover { background: #A0A0A0; }

/* ═══ Selection ═══ */
::selection { background: #B4D6FA; color: #000; }

/* ═══ Responsive ═══ */
@media (max-width: 420px) {
    .data-table td:nth-child(4),
    .data-table th:nth-child(4),
    .data-table td:nth-child(8),
    .data-table th:nth-child(8) {
        display: none;
    }
}
@media (max-width: 320px) {
    .stats { flex-direction: column; }
    .stat { min-width: 100%; }
    .data-table { font-size: 10.5px; }
    .data-table th, .data-table td { padding: 3px 4px; }
    .kv-table td.k { width: 90px; font-size: 11px; }
}
@media (max-width: 250px) {
    body { padding: 6px; font-size: 11px; }
    h1 { font-size: 14px; }
    .badge { font-size: 9px; padding: 1px 4px; }
}
";

        // ════════════════════════════════════════════════════════════
        // SECTION 2: PAGE WRAPPER
        // ════════════════════════════════════════════════════════════

        private static readonly Lazy<string> _cachedPageHead = new Lazy<string>(() =>
            "<!DOCTYPE html><html><head>" +
            "<meta http-equiv='X-UA-Compatible' content='IE=edge'>" +
            "<meta charset='utf-8'>" +
            $"<style>{BuildCss()}</style>" +
            "</head><body>");

        private const string PageFoot =
            "<script>" +
            "function toggleSection(id){var el=document.getElementById('sec_'+id);if(el)el.classList.toggle('collapsed');}" +
            "function sendPrompt(t){window.location.href=t;}" +
            "</script></body></html>";

        public static string WrapPage(string bodyHtml) =>
            _cachedPageHead.Value + bodyHtml + PageFoot;

        // ════════════════════════════════════════════════════════════
        // SECTION 3: LAYOUT — Card, Section, Divider
        // ════════════════════════════════════════════════════════════

        /// <summary>Card. cls: accent, success, warning, error, muted.</summary>
        public static string Card(string cls, string body) =>
            $"<div class='card {cls}'>{body}</div>";

        /// <summary>Clickable card.</summary>
        public static string ClickableCard(string cls, string body, string onClick = "") =>
            $"<div class='card clickable {cls}' onclick=\"{onClick}\">{body}</div>";

        /// <summary>Card with header row.</summary>
        public static string CardWithHeader(string cls, string title, string rightContent, string body) =>
            $"<div class='card {cls}'>" +
            $"<div class='card-header'><span class='card-title'>{title}</span>{rightContent}</div>" +
            $"{body}</div>";

        /// <summary>Collapsible section with toggle arrow.</summary>
        public static string Section(string id, string title, string body,
            int? count = null, bool collapsed = false)
        {
            string cls = collapsed ? "section collapsed" : "section";
            string countHtml = count.HasValue
                ? $"<span class='section-count'>({count})</span>" : "";
            return $"<div class='{cls}' id='sec_{id}'>" +
                   $"<div class='section-header' onclick=\"toggleSection('{id}')\">" +
                   "<span class='section-toggle'>&#9660;</span>" +
                   $"<span class='section-title'>{title}</span>{countHtml}" +
                   "</div>" +
                   $"<div class='section-body'>{body}</div></div>";
        }

        /// <summary>Horizontal divider.</summary>
        public static string Divider() => "<hr class='divider'>";

        // ════════════════════════════════════════════════════════════
        // SECTION 4: KEY-VALUE TABLE
        // ════════════════════════════════════════════════════════════

        /// <summary>Opens a key-value table.</summary>
        public static string KvBegin() => "<table class='kv-table'>";

        /// <summary>Closes a key-value table.</summary>
        public static string KvEnd() => "</table>";

        /// <summary>Key-value row. valCls: ok, warn, err, muted, accent, code.</summary>
        public static string Kv(string key, string value, string valCls = "") =>
            $"<tr><td class='k'>{Esc(key)}</td><td class='v {valCls}'>{value}</td></tr>";

        // ════════════════════════════════════════════════════════════
        // SECTION 5: DATA DISPLAY — Row, DataTable, Badge, Dot, Swatch
        // ════════════════════════════════════════════════════════════

        /// <summary>Flex row (legacy). valCls: success, warning, error, muted, accent, code.</summary>
        public static string Row(string label, string value, string valCls = "") =>
            $"<div class='row'><span class='lbl'>{Esc(label)}</span><span class='val {valCls}'>{value}</span></div>";

        /// <summary>Badge. cls: pk, req, engine, type, hidden, virtual, derived, ok, warn, err, skip, info, teaser.</summary>
        public static string Badge(string cls, string text) =>
            $"<span class='badge {cls}'>{Esc(text)}</span>";

        /// <summary>CSS dot. color: green, amber, red, gray, blue.</summary>
        public static string Dot(string color) =>
            $"<span class='dot {color}'></span>";

        /// <summary>Inline color swatch.</summary>
        public static string Swatch(string hexColor) =>
            !string.IsNullOrEmpty(hexColor)
                ? $"<span class='swatch' style='background:{hexColor}'></span>"
                : "";

        /// <summary>Data table from headers + rows.</summary>
        public static string DataTable(string[] headers, List<string[]> rows, bool clickable = false)
        {
            var sb = new StringBuilder(rows.Count * 100 + 200);
            sb.Append("<table class='data-table'><thead><tr>");
            foreach (var h in headers)
                sb.Append($"<th>{Esc(h)}</th>");
            sb.Append("</tr></thead><tbody>");
            foreach (var row in rows)
            {
                sb.Append(clickable ? "<tr class='clickable'>" : "<tr>");
                foreach (var cell in row)
                    sb.Append($"<td>{cell}</td>");
                sb.Append("</tr>");
            }
            sb.Append("</tbody></table>");
            return sb.ToString();
        }

        // ════════════════════════════════════════════════════════════
        // SECTION 6: FEEDBACK — Alert, InfoHint, Hint
        // ════════════════════════════════════════════════════════════

        /// <summary>Alert banner (CSS icon, no emoji). cls: info, success, warning, error.</summary>
        public static string Alert(string cls, string title, string message)
        {
            string iconChar;
            switch (cls)
            {
                case "error": iconChar = "!"; break;
                case "warning": iconChar = "!"; break;
                case "success": iconChar = "&#10003;"; break;
                default: iconChar = "i"; break;
            }
            return $"<div class='alert {cls}' role='alert'>" +
                   $"<span class='alert-icon'>{iconChar}</span>" +
                   $"<div class='alert-body'><div class='alert-title'>{Esc(title)}</div>{Esc(message)}</div>" +
                   "</div>";
        }

        /// <summary>Info hint with CSS circle icon.</summary>
        public static string InfoHint(string text) =>
            $"<div class='info-hint'>{Esc(text)}</div>";

        /// <summary>Alias for InfoHint (backward compat).</summary>
        public static string Hint(string text) =>
            $"<div class='info-hint'>{Esc(text)}</div>";

        // ════════════════════════════════════════════════════════════
        // SECTION 7: METRICS — Stat, StatsRow, ProgressBar
        // ════════════════════════════════════════════════════════════

        /// <summary>Stat card. cls: green, amber, red, blue.</summary>
        public static string Stat(string number, string label, string cls = "") =>
            $"<div class='stat {cls}'><div class='n'>{Esc(number)}</div><div class='l'>{Esc(label)}</div></div>";

        /// <summary>Stats flex container.</summary>
        public static string StatsRow(params string[] stats) =>
            $"<div class='stats'>{string.Join("", stats)}</div>";

        /// <summary>Progress bar. colorCls: green, amber, red, blue.</summary>
        public static string ProgressBar(int percent, string colorCls = "blue") =>
            $"<div class='progress-bar'><div class='fill {colorCls}' style='width:{Math.Max(0, Math.Min(100, percent))}%'></div></div>";

        /// <summary>Progress bar with label.</summary>
        public static string ProgressWithLabel(int current, int total, string label)
        {
            int pct = total > 0 ? (current * 100 / total) : 0;
            string colorCls = pct >= 80 ? "green" : pct >= 50 ? "amber" : "red";
            return $"<div style='font-size:11px;color:#606060'>{current}/{total} {Esc(label)} ({pct}%)</div>" +
                   ProgressBar(pct, colorCls);
        }

        // ════════════════════════════════════════════════════════════
        // SECTION 8: PIPELINE — FlowNode, MapRow, Timeline
        // ════════════════════════════════════════════════════════════

        /// <summary>Flow node. cls: ok, warning, error, skip, active.</summary>
        public static string FlowNode(string cls, string title, string body) =>
            $"<div class='node {cls}'>" +
            $"<div class='card {cls}'>" +
            $"<div class='card-title'>{title}</div>" +
            $"<div style='margin-top:4px'>{body}</div>" +
            "</div></div>";

        /// <summary>Mapping arrow row.</summary>
        public static string MapRow(string src, string arrow, string tgt, bool ok) =>
            $"<div class='map-row'>" +
            $"<span class='map-src'>{src}</span>" +
            $"<span class='map-arrow{(ok ? "" : " fail")}'>{arrow}</span>" +
            $"<span class='map-tgt'>{tgt}</span></div>";

        /// <summary>Map detail (indented).</summary>
        public static string MapDetail(string text) =>
            $"<div class='map-detail'>&#8627; {Esc(text)}</div>";

        /// <summary>Timeline item.</summary>
        public static string TimelineItem(string cls, string time, string type, string message,
            string extra = null, string rawValue = null, string resolvedValue = null)
        {
            var sb = new StringBuilder(256);
            sb.Append($"<div class='tl-item {cls}'>");
            sb.Append($"<span class='tl-time'>{Esc(time)}</span>");
            sb.Append($"<span class='tl-type'>{EventIcon(type, cls)} {Esc(type)}");
            if (extra != null) sb.Append($" {Esc(extra)}");
            sb.Append("</span>");
            if (!string.IsNullOrEmpty(message))
                sb.Append($"<div class='tl-msg'>{Esc(Tr(message, 100))}</div>");
            if (!string.IsNullOrEmpty(rawValue) || !string.IsNullOrEmpty(resolvedValue))
            {
                sb.Append("<div class='tl-val'>");
                if (!string.IsNullOrEmpty(rawValue))
                    sb.Append($"\"{Esc(Tr(rawValue, 40))}\"");
                if (!string.IsNullOrEmpty(resolvedValue))
                    sb.Append($" &#8594; \"{Esc(Tr(resolvedValue, 40))}\"");
                sb.Append("</div>");
            }
            sb.Append("</div>");
            return sb.ToString();
        }

        // ════════════════════════════════════════════════════════════
        // SECTION 9: PERSISTENT ALERTS
        // ════════════════════════════════════════════════════════════

        /// <summary>Persistent alert banner (CSS dot, no emoji).</summary>
        public static string PersistentAlert(string cls, string message, string since, int occurrences = 1)
        {
            string countBadge = occurrences > 1 ? $" {Badge("skip", $"x{occurrences}")}" : "";
            return $"<div class='persistent-alert {cls}'>" +
                   $"<span class='pa-dot'></span> {Esc(message)}{countBadge}" +
                   $"<span class='since'>Since {Esc(since)}</span>" +
                   "</div>";
        }

        // ════════════════════════════════════════════════════════════
        // SECTION 10: STATUS HELPERS
        // ════════════════════════════════════════════════════════════

        // One status → visual table (Q2), replacing three parallel switches that were hand-keyed on the
        // same token set. Keyed by the SyncStatus vocabulary (case-insensitive). Each row carries every
        // presentation the three helpers below need, so adding a status is a single edit and a producer's
        // token can never silently disagree with the display. Outputs are byte-for-byte the prior switches.
        private sealed class StatusVisual
        {
            public readonly string BadgeClass;
            public readonly string BadgeText;
            public readonly string DotColor;
            public readonly string IconHtml;
            public StatusVisual(string badgeClass, string badgeText, string dotColor, string iconHtml)
            {
                BadgeClass = badgeClass; BadgeText = badgeText; DotColor = dotColor; IconHtml = iconHtml;
            }
        }

        private const string UnknownIconHtml = "&#9679;";

        private static readonly IReadOnlyDictionary<string, StatusVisual> StatusVisuals =
            new Dictionary<string, StatusVisual>(StringComparer.OrdinalIgnoreCase)
            {
                [SyncStatus.Synced]        = new StatusVisual("ok",     "SYNCED",  "green", "<span style='color:#107C10'>&#9679;</span>"),
                [SyncStatus.SchemaRebuilt] = new StatusVisual("warn",   "REBUILT", "gray",  UnknownIconHtml),
                [SyncStatus.SchemaCreated] = new StatusVisual("info",   "NEW",     "gray",  UnknownIconHtml),
                [SyncStatus.Teaser]        = new StatusVisual("teaser", "TEASER",  "gray",  "<span style='color:#A0A0A0'>&#9679;</span>"),
                [SyncStatus.NeverSynced]   = new StatusVisual("skip",   "NEVER",   "blue",  "<span style='color:#0078D4'>&#9675;</span>"),
                [SyncStatus.Partial]       = new StatusVisual("warn",   "PARTIAL", "amber", "<span style='color:#FFB900'>&#9679;</span>"),
                [SyncStatus.Failed]        = new StatusVisual("err",    "FAILED",  "red",   "<span style='color:#D13438'>&#9679;</span>"),
            };

        private static StatusVisual Lookup(string status)
            => status != null && StatusVisuals.TryGetValue(status, out var v) ? v : null;

        /// <summary>Status badge from a sync-status string. Unknown statuses render their raw token.</summary>
        public static string StatusBadge(string status)
        {
            var v = Lookup(status);
            return v != null ? Badge(v.BadgeClass, v.BadgeText) : Badge("skip", status ?? "UNKNOWN");
        }

        /// <summary>Entity status dot (CSS only). A null status reads as never-synced (as before).</summary>
        public static string EntityStatusDot(string status, bool isActive)
        {
            if (!isActive) return Dot("gray");
            var v = Lookup(status ?? SyncStatus.NeverSynced);
            return Dot(v?.DotColor ?? "gray");
        }

        /// <summary>Entity status icon for grid (Unicode, no emoji). A null status reads as never-synced.</summary>
        public static string EntityStatusIcon(string status, bool isActive)
        {
            if (!isActive) return "&#9675;";
            var v = Lookup(status ?? SyncStatus.NeverSynced);
            return v?.IconHtml ?? UnknownIconHtml;
        }

        // Pipeline event-type → icon (Unicode HTML entity), case-insensitive. Unknown types render a
        // neutral bullet. Severity (error/warning) is handled separately at the top of EventIcon.
        private static readonly Dictionary<string, string> EventTypeIcons =
            new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
            {
                ["SYNC_START"] = "&#9654;",
                ["SYNC_END"] = "&#9632;",
                ["SYNC_SKIP"] = "&#9654;&#9654;",
                ["INGEST"] = "<span style='color:#107C10'>&#10004;</span>",
                ["MAP_RESOLVE"] = "&#8594;",
                ["MAP_FAIL"] = "<span style='color:#D13438'>&#10007;</span>",
                ["MAP_CONSTANT"] = "&#9552;",
                ["PRESET_OK"] = "&#10003;",
                ["SCHEMA_DRIFT"] = "&#9889;",
                ["SCHEMA_CREATE"] = "&#43;",
                ["DEFAULT_USED"] = "&#8592;",
                ["NULL_STORED"] = "&#8709;",
                ["ROW_DROP"] = "&#8722;",
                ["VALIDATE"] = "&#9745;",
                ["VALIDATE_FAIL"] = "&#9746;",
                ["ACCESS_BLOCKED"] = "&#9632;",
                ["REGION_BLOCKED"] = "&#9679;",
                ["TRANSFORM_FAIL"] = "&#9881;",
            };

        /// <summary>Pipeline event icon (Unicode, no emoji).</summary>
        public static string EventIcon(string eventType, string severity = "")
        {
            // The 'severity' param is loosely typed: callers pass either a
            // severity string (ERROR/WARN/INFO/CRITICAL) or a CSS class name
            // (error/warning/ok/skip/""). Only react to values that explicitly
            // mean error or warning — everything else (ok/skip/empty/info)
            // falls through to the event-type switch below.
            //
            // Previously, inline string compares missed CRITICAL when passed
            // in lowercase and missed WARNING with the long form. The explicit
            // check below covers all common variants without going through
            // SeverityMapper (which would mis-bucket "ok"/"skip" as warnings
            // because Normalize defaults unknown values to WARN).
            if (!string.IsNullOrEmpty(severity))
            {
                string s = severity.Trim();
                bool isError =
                    string.Equals(s, "error", StringComparison.OrdinalIgnoreCase) ||
                    string.Equals(s, "ERROR", StringComparison.Ordinal) ||
                    string.Equals(s, "CRITICAL", StringComparison.OrdinalIgnoreCase) ||
                    string.Equals(s, "FATAL", StringComparison.OrdinalIgnoreCase);
                if (isError)
                    return "<span style='color:#D13438'>&#10008;</span>";

                bool isWarning =
                    string.Equals(s, "warning", StringComparison.OrdinalIgnoreCase) ||
                    string.Equals(s, "WARN", StringComparison.Ordinal);
                if (isWarning)
                    return "<span style='color:#C67F00'>&#9888;</span>";
                // For anything else (ok / skip / info / empty / unknown CSS
                // class), fall through to the event-type switch — the caller
                // is signalling "neutral, pick by event type".
            }

            if (eventType != null && EventTypeIcons.TryGetValue(eventType, out var icon))
                return icon;
            return "&#8226;";
        }

        /// <summary>Canonical severity word → semantic CSS class (error/warning/info), via the canonical
        /// <see cref="SeverityConvert"/> — the replacement for SeverityMapper.ToCssClass in new builders.
        /// Unknown words surface as "warning" so nothing silently renders as benign info.</summary>
        public static string SevCss(string severity)
        {
            var s = SeverityConvert.FromText(severity, Severity.Warn);
            return s >= Severity.Error ? "error" : s == Severity.Warn ? "warning" : "info";
        }

        /// <summary>Canonical severity word → Badge style token ("err"/"warn"/"info"), via
        /// <see cref="SeverityConvert"/>. Unknown words surface as "warn".</summary>
        public static string SevBadgeStyle(string severity)
        {
            var s = SeverityConvert.FromText(severity, Severity.Warn);
            return s >= Severity.Error ? "err" : s == Severity.Warn ? "warn" : "info";
        }

        // ════════════════════════════════════════════════════════════
        // SECTION 11: TEXT HELPERS
        // ════════════════════════════════════════════════════════════

        /// <summary>HTML-escape. Returns em-dash for null.</summary>
        public static string Esc(string s) =>
            System.Net.WebUtility.HtmlEncode(s ?? "\u2014");

        /// <summary>Truncate with ellipsis.</summary>
        public static string Tr(string s, int maxLen)
        {
            if (s == null || s.Length <= maxLen) return s;
            return s.Substring(0, maxLen) + "\u2026";
        }

        /// <summary>Format int with thousands separator.</summary>
        public static string FormatNum(int? value) =>
            value.HasValue ? value.Value.ToString("N0") : "\u2014";

        /// <summary>Format long with thousands separator.</summary>
        public static string FormatNum(long? value) =>
            value.HasValue ? value.Value.ToString("N0") : "\u2014";

        /// <summary>Human-friendly "time ago" for an ISO date string. Empty \u2192 "?"; unparseable \u2192 the
        /// raw input. Consolidated from the per-builder copies (Log/Dashboard) \u2014 one formatter (DRY).
        /// Q4: parse via the project's InvariantCulture + RoundtripKind instant parser (LicenseServerTime)
        /// so a Gregorian ISO date does not fail under a non-Gregorian default calendar (e.g. ar-SA
        /// Umm al-Qura), and compare in UTC so a just-synced row never renders a negative "time ago".</summary>
        public static string RelativeDate(string isoDate)
        {
            if (string.IsNullOrEmpty(isoDate)) return "?";
            if (!LicenseServerTime.TryParseInstant(isoDate, out var parsed)) return isoDate;

            DateTime utc = parsed.ToUniversalTime();
            var elapsed = DateTime.UtcNow - utc;
            if (elapsed.TotalHours < 1) return "< 1h ago";
            if (elapsed.TotalHours < 24) return $"{(int)elapsed.TotalHours}h ago";
            if (elapsed.TotalDays < 7) return $"{(int)elapsed.TotalDays}d ago";
            return utc.ToLocalTime().ToString("dd MMM yyyy", CultureInfo.InvariantCulture);
        }

        /// <summary>License-tier badge (Free/Standard/Premium/Admin). Consolidated from the
        /// EtlInfoBuilder/EtlConsoleBuilder copies \u2014 one mapping (DRY).</summary>
        public static string TierBadge(string tier)
        {
            switch (tier?.ToUpperInvariant())
            {
                case "FREE": return Badge("ok", "Free");
                case "STANDARD": return Badge("info", "Standard");
                case "PREMIUM": return Badge("warn", "Premium");
                case "ADMIN": return Badge("pk", "Admin");
                default: return Badge("skip", tier ?? "?");
            }
        }

        /// <summary>Section title (legacy — prefer Section() instead).</summary>
        public static string SectionTitle(string icon, string title, int? count = null) =>
            $"<h2>{icon} {Esc(title)}" +
            (count.HasValue ? $" <span class='count'>({count})</span>" : "") +
            "</h2>";
    }
}