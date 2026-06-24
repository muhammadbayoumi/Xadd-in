/* ========================================================================================================
 * FILE: EtlLogExplorerBuilder.cs
 * NAMESPACE: mbiXaddin.UI.TaskPane.Views.EtlInspector
 * --------------------------------------------------------------------------------------------------------
 * The "Log" tab (observability rebuild — phase L): a forensic explorer over _SYS_PIPELINE_LOG.
 *
 *   - Server-side facet: scoped by the selected entity (null = all entities) via PipelineLogger.QueryLog
 *     (R3), which returns the FULL forensic column set (incl. RAW/RESOLVED + DETAILS_JSON).
 *   - Client-side refine: a free-text filter over the loaded rows.
 *   - Row detail: clicking a row expands its full message, the RAW -> RESOLVED transition, and
 *     DETAILS_JSON — the structured detail the old Raw Log grid never showed.
 *
 * Replaces the old EtlRawLogBuilder; both coexist until phase X retires the old tab.
 * ======================================================================================================== */

using mbiXaddin.Core.Models;
using mbiXaddin.Infrastructure.Pipeline;
using System.Data;
using System.Text;

namespace mbiXaddin.UI.TaskPane.Views.EtlInspector
{
    public static class EtlLogExplorerBuilder
    {
        private const int MaxRows = 500;

        public static string Build(TableMetadataContext ctx, PipelineLogger pipeLog)
        {
            string entityKey = ctx?.EntityKey; // null = all entities

            var sb = new StringBuilder(16384);
            sb.Append("<h1><span class='accent'>Log Explorer</span></h1>");
            sb.Append("<div class='subtitle'>_SYS_PIPELINE_LOG &mdash; " +
                      $"{(string.IsNullOrEmpty(entityKey) ? "all entities" : EtlStyles.Esc(entityKey))} " +
                      $"(latest {MaxRows})</div>");

            DataTable dt = pipeLog?.QueryLog(entityKey: entityKey, limit: MaxRows);
            if (dt == null || dt.Rows.Count == 0)
                return sb.Append(EtlStyles.Alert("info", "No Events",
                    "No pipeline events recorded yet. Run a sync to populate the log.")).ToString();

            // Client-side free-text filter (the WebBrowser runs scripts — see filterLog below).
            sb.Append("<input id='logFilter' onkeyup='filterLog()' placeholder='Filter events…' " +
                      "style='width:100%;padding:6px 8px;margin:6px 0;border:1px solid #E5E5E5;" +
                      "border-radius:4px;font-size:11.5px'>");

            sb.Append("<table class='data-table' id='logTable'><thead><tr>");
            foreach (var h in new[] { "Time", "Entity", "Source", "Event", "Severity", "Column", "Message" })
                sb.Append($"<th>{h}</th>");
            sb.Append("</tr></thead><tbody>");

            int i = 0;
            foreach (DataRow r in dt.Rows)
            {
                string sev = Val(r, "SEVERITY");
                string created = Val(r, "CREATED_AT");
                string entity = Val(r, "ENTITY_KEY");
                string source = Val(r, "SOURCE_KEY");
                string evt = Val(r, "EVENT_TYPE");
                string colk = Val(r, "COLUMN_KEY");
                string msg = Val(r, "MESSAGE");
                string raw = Val(r, "RAW_VALUE");
                string resolved = Val(r, "RESOLVED_VALUE");
                string details = Val(r, "DETAILS_JSON");

                // Main row — clicking toggles the detail row below it.
                sb.Append($"<tr class='clickable' onclick=\"toggleDetail({i})\">");
                sb.Append($"<td>{EtlStyles.Esc(created)}</td>");
                sb.Append($"<td>{EtlStyles.Esc(entity)}</td>");
                sb.Append($"<td>{EtlStyles.Esc(source)}</td>");
                sb.Append($"<td>{EtlStyles.Badge("type", evt)}</td>");
                sb.Append($"<td>{EtlStyles.Badge(EtlStyles.SevBadgeStyle(sev), sev)}</td>");
                sb.Append($"<td>{EtlStyles.Esc(colk)}</td>");
                sb.Append($"<td>{EtlStyles.Esc(EtlStyles.Tr(msg, 140))}</td>");
                sb.Append("</tr>");

                // Detail row (hidden until the main row is clicked).
                bool hasDetail = !string.IsNullOrEmpty(raw) || !string.IsNullOrEmpty(resolved) || !string.IsNullOrEmpty(details);
                sb.Append($"<tr id='det{i}' style='display:none'><td></td>");
                sb.Append("<td colspan='6' style='white-space:normal'>");
                sb.Append($"<div style='font-size:11px;color:#606060'>{EtlStyles.Esc(msg)}</div>");
                if (!string.IsNullOrEmpty(raw) || !string.IsNullOrEmpty(resolved))
                {
                    sb.Append("<div style='font-family:Consolas,monospace;font-size:10px;color:#0078D4;margin-top:3px'>");
                    if (!string.IsNullOrEmpty(raw)) sb.Append($"\"{EtlStyles.Esc(raw)}\"");
                    if (!string.IsNullOrEmpty(resolved)) sb.Append($" &#8594; \"{EtlStyles.Esc(resolved)}\"");
                    sb.Append("</div>");
                }
                if (!string.IsNullOrEmpty(details))
                    sb.Append("<div style='font-family:Consolas,monospace;font-size:10px;color:#909090;margin-top:3px'>" +
                              $"{EtlStyles.Esc(details)}</div>");
                if (!hasDetail)
                    sb.Append("<div style='font-size:10px;color:#A0A0A0'>No extra detail recorded.</div>");
                sb.Append("</td></tr>");
                i++;
            }
            sb.Append("</tbody></table>");

            // Free-text filter skips detail rows; row click toggles its detail row.
            sb.Append("<script>" +
                "function filterLog(){var q=document.getElementById('logFilter').value.toLowerCase();" +
                "var t=document.getElementById('logTable').getElementsByTagName('tbody')[0].rows;" +
                "for(var i=0;i<t.length;i++){if(t[i].id&&t[i].id.indexOf('det')==0)continue;" +
                "t[i].style.display=t[i].innerText.toLowerCase().indexOf(q)>-1?'':'none';}}" +
                "function toggleDetail(i){var d=document.getElementById('det'+i);" +
                "if(d)d.style.display=(d.style.display=='none')?'':'none';}" +
                "</script>");

            return sb.ToString();
        }

        private static string Val(DataRow r, string col) =>
            r.Table.Columns.Contains(col) && r[col] != System.DBNull.Value ? r[col].ToString() : "";
    }
}
