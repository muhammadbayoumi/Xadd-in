/* ========================================================================================================
 * FILE: EtlRawLogBuilder.cs
 * NAMESPACE: mbiXaddin.UI.TaskPane.Views.EtlInspector
 * --------------------------------------------------------------------------------------------------------
 * The "Raw Log" tab (pipeline-observability roadmap P8.3): the most-recent raw _SYS_PIPELINE_LOG rows
 * for the selected entity, as a client-side-filterable table. Absorbs the value of the standalone
 * PipelineLogViewer window into the canonical EtlInspector surface (the separate window is retired in
 * a follow-up once this is confirmed live).
 * ======================================================================================================== */

using mbiXaddin.Core.Models;
using mbiXaddin.Infrastructure.Pipeline;
using System.Data;
using System.Text;

namespace mbiXaddin.UI.TaskPane.Views.EtlInspector
{
    public static class EtlRawLogBuilder
    {
        private const int MaxRows = 500;

        public static string Build(TableMetadataContext ctx, PipelineLogger pipeLog)
        {
            string entityKey = ctx?.EntityKey;

            var sb = new StringBuilder(8192);
            sb.Append("<h1><span class='accent'>Raw Log</span></h1>");
            sb.Append($"<div class='subtitle'>_SYS_PIPELINE_LOG &mdash; " +
                      $"{(string.IsNullOrEmpty(entityKey) ? "all entities" : EtlStyles.Esc(entityKey))} (latest {MaxRows})</div>");

            DataTable dt = pipeLog?.GetRecentLog(entityKey, MaxRows);
            if (dt == null || dt.Rows.Count == 0)
                return sb.Append(EtlStyles.Alert("info", "No Events",
                    "No pipeline events recorded yet. Run a sync to populate the log.")).ToString();

            // Client-side filter box (the WebBrowser runs scripts — see filterRaw below).
            sb.Append("<input id='rawFilter' onkeyup='filterRaw()' placeholder='Filter rows…' " +
                      "style='width:100%;padding:6px 8px;margin:6px 0;border:1px solid #E5E5E5;" +
                      "border-radius:4px;font-size:11.5px'>");

            sb.Append("<table class='data-table' id='rawTable'><thead><tr>");
            foreach (var h in new[] { "Time", "Entity", "Source", "Event", "Severity", "Column", "Message" })
                sb.Append($"<th>{h}</th>");
            sb.Append("</tr></thead><tbody>");

            foreach (DataRow r in dt.Rows)
            {
                string sev = r["SEVERITY"]?.ToString() ?? "";
                string sevCls = SeverityMapper.ToCssClass(sev);                 // error / warning / info
                string sevBadge = sevCls == "error" ? "err" : sevCls == "warning" ? "warn" : "info";

                sb.Append("<tr>");
                sb.Append($"<td>{EtlStyles.Esc(r["CREATED_AT"]?.ToString())}</td>");
                sb.Append($"<td>{EtlStyles.Esc(r["ENTITY_KEY"]?.ToString())}</td>");
                sb.Append($"<td>{EtlStyles.Esc(Val(r, "SOURCE_KEY"))}</td>");
                sb.Append($"<td>{EtlStyles.Badge("type", r["EVENT_TYPE"]?.ToString() ?? "")}</td>");
                sb.Append($"<td>{EtlStyles.Badge(sevBadge, sev)}</td>");
                sb.Append($"<td>{EtlStyles.Esc(Val(r, "COLUMN_KEY"))}</td>");
                sb.Append($"<td>{EtlStyles.Esc(EtlStyles.Tr(r["MESSAGE"]?.ToString(), 160))}</td>");
                sb.Append("</tr>");
            }
            sb.Append("</tbody></table>");

            sb.Append("<script>function filterRaw(){" +
                      "var q=document.getElementById('rawFilter').value.toLowerCase();" +
                      "var t=document.getElementById('rawTable').getElementsByTagName('tbody')[0].rows;" +
                      "for(var i=0;i<t.length;i++){t[i].style.display=" +
                      "t[i].innerText.toLowerCase().indexOf(q)>-1?'':'none';}}</script>");

            return sb.ToString();
        }

        private static string Val(DataRow r, string col) =>
            r[col] != System.DBNull.Value ? r[col]?.ToString() : "";
    }
}
