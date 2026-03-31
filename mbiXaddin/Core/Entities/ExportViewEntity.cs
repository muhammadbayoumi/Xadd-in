using Newtonsoft.Json;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace mbiXaddin.Core.Entities
{
    public sealed class ExportViewEntity
    {
        public string VIEW_KEY { get; set; }
        public string ENTITY_KEY { get; set; }
        public string LABEL { get; set; }
        public string SCREEN_TIP { get; set; }
        public string SUPER_TIP { get; set; }
        public string ICON { get; set; }
        public string COLUMNS { get; set; }          // comma-separated
        public string ALIASES_RAW { get; set; }       // JSON
        public string WHERE_FILTER { get; set; }
        public string SORT_BY { get; set; }
        public string EXPORT_STYLE { get; set; }
        public string FOOTER_TEXT { get; set; }
        public string GROUP_NAME { get; set; }
        public int SORT_ORDER { get; set; }
        public bool IS_ACTIVE { get; set; } = true;
        public string LINKED_VIEWS_RAW { get; set; }  // JSON

        // ── Parsed ──
        public List<string> ColumnList =>
            string.IsNullOrEmpty(COLUMNS) ? null
            : COLUMNS.Split(',').Select(c => c.Trim()).ToList();

        public Dictionary<string, string> Aliases =>
            string.IsNullOrEmpty(ALIASES_RAW) ? null
            : JsonConvert.DeserializeObject<Dictionary<string, string>>(ALIASES_RAW);

        public List<LinkedEntityRef> LinkedViews =>
            string.IsNullOrEmpty(LINKED_VIEWS_RAW) ? null
            : JsonConvert.DeserializeObject<List<LinkedEntityRef>>(LINKED_VIEWS_RAW);

        public bool ShowAllColumns => string.IsNullOrEmpty(COLUMNS);
    }
    public sealed class ExportConfig
    {
        [JsonProperty("LinkedEntities")]
        public List<LinkedEntityRef> LinkedEntities { get; set; }

        [JsonProperty("FooterText")]
        public string FooterText { get; set; }

        [JsonProperty("FooterStyle")]
        public string FooterStyle { get; set; }  // Note, Source, Warning, Marketing

        public bool HasLinkedEntities => LinkedEntities != null && LinkedEntities.Count > 0;
    }

    public sealed class LinkedEntityRef
    {
        [JsonProperty("EntityKey")] public string EntityKey { get; set; }
        [JsonProperty("ViewKey")] public string ViewKey { get; set; }

        public bool HasView => !string.IsNullOrEmpty(ViewKey);
    }

}
