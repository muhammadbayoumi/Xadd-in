/* ========================================================================================================
 * FILE: SchemaGuidePanel.cs
 * NAMESPACE: mbiXaddin.UI.TaskPane.Views
 * --------------------------------------------------------------------------------------------------------
 * Schema Reference — comprehensive documentation for all 5 system tables.
 *
 * FEATURES:
 *   - 5 tabs: one per system table
 *   - Interactive workflow banner (4 steps to add a new table)
 *   - Column grid: Name, Priority, Type, Role
 *   - Rich detail panel: description, allowed values, examples, defaults,
 *     code usage, warnings (empty/duplicate/wrong), future roadmap
 *   - Color-coded priorities
 *
 * TABLES DOCUMENTED:
 *   1. SYS_DEFINITIONS     — 15 columns (PK_TYPE removed per TASK-001)
 *   2. SYS_SCHEMA_RULES    — 14 columns
 *   3. SYS_DATA_SOURCES    — 10 columns
 *   4. SYS_DATA_MAP        —  7 columns
 *   5. SYS_CONFIG_PRESETS   —  7 columns
 * ======================================================================================================== */

using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;

namespace mbiXaddin.UI.TaskPane.Views
{
    public sealed class SchemaGuidePanel : UserControl
    {
        private readonly TabControl _tabs;
        private readonly TextBox _txtDetail;
        private readonly SplitContainer _split;

        public SchemaGuidePanel()
        {
            SuspendLayout();
            Dock = DockStyle.Fill;
            BackColor = SystemColors.Window;

            var pnlWorkflow = new Panel
            {
                Dock = DockStyle.Top,
                Height = 80,
                BackColor = SystemColors.ControlLightLight,
                Padding = new Padding(12, 8, 12, 8)
            };
            pnlWorkflow.Controls.Add(BuildWorkflowBanner());

            _split = new SplitContainer
            {
                Dock = DockStyle.Fill,
                Orientation = Orientation.Horizontal,
                SplitterDistance = 300,
                BorderStyle = BorderStyle.None
            };

            _tabs = new TabControl
            {
                Dock = DockStyle.Fill,
                Font = new Font(SystemFonts.MessageBoxFont.FontFamily, 8f),
                Padding = new Point(8, 3)
            };

            _tabs.TabPages.Add(BuildTableTab("Definitions", BuildDefinitions()));
            _tabs.TabPages.Add(BuildTableTab("Schema", BuildSchemaRules()));
            _tabs.TabPages.Add(BuildTableTab("Sources", BuildDataSources()));
            _tabs.TabPages.Add(BuildTableTab("Map", BuildDataMap()));
            _tabs.TabPages.Add(BuildTableTab("Presets", BuildPresets()));

            var detailHeader = new Panel { Dock = DockStyle.Top, Height = 22, BackColor = SystemColors.ControlLight };
            detailHeader.Controls.Add(new Label
            {
                Text = "  Column Details \u2014 click a row above",
                Dock = DockStyle.Fill,
                Font = new Font(SystemFonts.MessageBoxFont, FontStyle.Bold),
                ForeColor = SystemColors.ControlText,
                TextAlign = ContentAlignment.MiddleLeft
            });

            _txtDetail = new TextBox
            {
                Dock = DockStyle.Fill,
                Multiline = true,
                ReadOnly = true,
                ScrollBars = ScrollBars.Vertical,
                WordWrap = true,
                BackColor = SystemColors.Window,
                ForeColor = SystemColors.ControlText,
                Font = new Font("Consolas", 8.75f),
                BorderStyle = BorderStyle.None
            };

            _split.Panel1.Controls.Add(_tabs);
            _split.Panel2.Controls.Add(_txtDetail);
            _split.Panel2.Controls.Add(detailHeader);

            Controls.Add(_split);
            Controls.Add(pnlWorkflow);
            ResumeLayout(true);
        }

        // ════════════════════════════════════════════════════════════
        // WORKFLOW BANNER
        // ════════════════════════════════════════════════════════════

        private Control BuildWorkflowBanner()
        {
            var panel = new Panel { Dock = DockStyle.Fill };
            panel.Controls.Add(new Label
            {
                Dock = DockStyle.Top,
                Height = 18,
                Text = "Adding a New Table \u2014 4 Steps",
                Font = new Font(SystemFonts.MessageBoxFont.FontFamily, 8.5f, FontStyle.Bold),
                ForeColor = SystemColors.ControlText
            });

            var flow = new FlowLayoutPanel
            {
                Dock = DockStyle.Fill,
                FlowDirection = FlowDirection.LeftToRight,
                WrapContents = false,
                Padding = new Padding(0, 22, 0, 0)
            };

            var steps = new[] {
                ("1","Define","SYS_DEFINITIONS"), ("2","Columns","SYS_SCHEMA_RULES"),
                ("3","Source","SYS_DATA_SOURCES"), ("4","Map","SYS_DATA_MAP")
            };

            foreach (var (num, title, table) in steps)
            {
                var box = new Panel { Width = 80, Height = 44, Margin = new Padding(0, 0, 4, 0), BackColor = SystemColors.Window };
                box.Paint += (s, e) => { using (var pen = new Pen(SystemColors.Highlight, 1)) e.Graphics.DrawRectangle(pen, 0, 0, box.Width - 1, box.Height - 1); };
                box.Controls.Add(new Label { Text = num, Location = new Point(4, 2), AutoSize = true, Font = new Font(SystemFonts.MessageBoxFont.FontFamily, 12f, FontStyle.Bold), ForeColor = SystemColors.Highlight });
                box.Controls.Add(new Label { Text = title, Location = new Point(22, 6), AutoSize = true, Font = new Font(SystemFonts.MessageBoxFont.FontFamily, 8.5f, FontStyle.Bold), ForeColor = SystemColors.ControlText });
                box.Controls.Add(new Label { Text = table, Location = new Point(4, 26), AutoSize = true, Font = new Font(SystemFonts.MessageBoxFont.FontFamily, 6.5f), ForeColor = SystemColors.GrayText });
                flow.Controls.Add(box);
                if (num != "4") flow.Controls.Add(new Label { Text = "\u2192", Width = 16, Height = 44, TextAlign = ContentAlignment.MiddleCenter, Font = new Font(SystemFonts.MessageBoxFont.FontFamily, 11f), ForeColor = SystemColors.GrayText });
            }

            panel.Controls.Add(flow);
            return panel;
        }

        // ════════════════════════════════════════════════════════════
        // BUILD TAB
        // ════════════════════════════════════════════════════════════

        private TabPage BuildTableTab(string title, List<Col> columns)
        {
            var tab = new TabPage(title) { BackColor = SystemColors.Window };
            var grid = new DataGridView
            {
                Dock = DockStyle.Fill,
                ReadOnly = true,
                AllowUserToAddRows = false,
                AllowUserToResizeRows = false,
                SelectionMode = DataGridViewSelectionMode.FullRowSelect,
                MultiSelect = false,
                RowHeadersVisible = false,
                BackgroundColor = SystemColors.Window,
                BorderStyle = BorderStyle.None,
                EnableHeadersVisualStyles = false,
                CellBorderStyle = DataGridViewCellBorderStyle.SingleHorizontal,
                GridColor = SystemColors.ControlLight
            };
            grid.ColumnHeadersDefaultCellStyle = new DataGridViewCellStyle { BackColor = SystemColors.ControlLight, ForeColor = SystemColors.ControlText, Font = new Font(SystemFonts.MessageBoxFont, FontStyle.Bold), SelectionBackColor = SystemColors.ControlLight };
            grid.ColumnHeadersHeight = 26;
            grid.DefaultCellStyle = new DataGridViewCellStyle { BackColor = SystemColors.Window, ForeColor = SystemColors.ControlText, Font = SystemFonts.MessageBoxFont, SelectionBackColor = SystemColors.Highlight, SelectionForeColor = SystemColors.HighlightText };
            grid.RowTemplate.Height = 22;
            grid.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Column", Width = 115 });
            grid.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Req", Width = 35 });
            grid.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Type", Width = 60 });
            grid.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Role", Width = 150 });

            foreach (var c in columns)
            {
                int idx = grid.Rows.Add(c.Name, c.Prio, c.Type, c.Short);
                grid.Rows[idx].Tag = c;
                var cell = grid.Rows[idx].Cells[1];
                if (c.Prio == "R") cell.Style.ForeColor = Color.FromArgb(205, 49, 49);
                else if (c.Prio == "I") cell.Style.ForeColor = Color.FromArgb(215, 130, 20);
                else if (c.Prio == "U") cell.Style.ForeColor = Color.FromArgb(180, 150, 20);
                else cell.Style.ForeColor = SystemColors.GrayText;
            }

            grid.SelectionChanged += (s, e) =>
            {
                if (grid.SelectedRows.Count == 0) return;
                var c = grid.SelectedRows[0].Tag as Col;
                if (c != null) _txtDetail.Text = c.Detail();
            };
            grid.ClearSelection();
            tab.Controls.Add(grid);
            return tab;
        }

        // ════════════════════════════════════════════════════════════
        // COL HELPER
        // ════════════════════════════════════════════════════════════

        private sealed class Col
        {
            public string Name, Prio, Type, Short, Desc, Vals, Ex, Def, Used, Empty, Dup, Wrong, Future;
            public string PrioFull => Prio == "R" ? "CRITICAL" : Prio == "I" ? "IMPORTANT" : Prio == "U" ? "USEFUL" : "OPTIONAL";

            public string Detail()
            {
                var sb = new System.Text.StringBuilder();
                sb.AppendLine(Name);
                sb.AppendLine(new string('\u2500', 45));
                sb.AppendLine($"Priority:  {PrioFull}");
                sb.AppendLine($"Type:      {Type}");
                sb.AppendLine(new string('\u2500', 45));
                Sec(sb, "DESCRIPTION", Desc);
                Sec(sb, "ALLOWED VALUES", Vals);
                Sec(sb, "EXAMPLES", Ex);
                Sec(sb, "DEFAULT", Def);
                Sec(sb, "USED IN CODE", Used);
                sb.AppendLine(); sb.AppendLine(new string('\u2500', 45));
                sb.AppendLine("WHAT HAPPENS WHEN..."); sb.AppendLine(new string('\u2500', 45));
                Sec(sb, "IF EMPTY", Empty);
                Sec(sb, "IF DUPLICATE", Dup);
                Sec(sb, "IF WRONG VALUE", Wrong);
                if (!string.IsNullOrEmpty(Future)) { sb.AppendLine(); sb.AppendLine(new string('\u2500', 45)); Sec(sb, "FUTURE / ROADMAP", Future); }
                return sb.ToString().Replace("\n", "\r\n");
            }
            static void Sec(System.Text.StringBuilder sb, string h, string v) { if (!string.IsNullOrEmpty(v)) { sb.AppendLine(); sb.AppendLine($"{h}:"); sb.AppendLine(v); } }
        }

        static Col C(string n, string p, string t, string s, string desc, string vals, string ex, string def, string used, string empty, string dup, string wrong, string future = "")
            => new Col { Name = n, Prio = p, Type = t, Short = s, Desc = desc, Vals = vals, Ex = ex, Def = def, Used = used, Empty = empty, Dup = dup, Wrong = wrong, Future = future };

        // ════════════════════════════════════════════════════════════
        // SYS_DEFINITIONS (15 columns)
        // ════════════════════════════════════════════════════════════

        static List<Col> BuildDefinitions() => new List<Col>
        {
            C("ENTITY_KEY","R","TEXT","Primary key \u2014 unique table ID",
              "The unique identity of this table in the entire system. Every service, query, and UI element references this key.",
              "UPPER_SNAKE_CASE, no spaces, max 100 chars","T_MATERIAL_PRICES, SYS_EXCHANGE_RATES, REF_COUNTRY_LIST","No default \u2014 mandatory",
              "MetadataOrchestrator.BuildContextGraph(), SqlBuilderService, SyncManager, SecurityContext, DiagnosticsPanel, EtlInspectorView, DataExplorerPanel, _SYS_SYNC_STATE",
              "CRITICAL: Row is completely ignored. Validate() stops all further checks.","Last occurrence wins silently \u2014 first row is lost. TASK-002 adds duplicate detection warning.",
              "Any text accepted. But if it doesn't match SYS_SCHEMA_RULES.ENTITY_KEY, the table will have zero columns."),
            C("DISPLAY_NAME","R","TEXT","Name shown in Ribbon/UI",
              "Human-readable name shown in Ribbon buttons, sheet tabs, sync logs, and progress bars.","Free text, any language, 2-4 words recommended",
              "\"Material Prices\", \"Exchange Rates\"","\"\" (empty string)",
              "DataMenuBuilder (future), EtlInspectorView, SyncManager logs, Excel sheet tab","Validate() warns (Fail). Entity is built but ENTITY_KEY shown in UI instead.",
              "Allowed \u2014 two tables can share the same display name.","Any text accepted.","FUTURE: DISPLAY_NAME_AR for bilingual headers."),
            C("ENTITY_TYPE","R","ENUM","How engine processes the table",
              "Tells the engine HOW to process this table. Currently used only for filtering \u2014 actual engine processing built with CostEngine.",
              "COST | PERF | REF | COMP | CONVERSION | COST_ENG | AUDIT | ASSEMBLY","COST for prices, REF for lookups, CONVERSION for exchange rates","null \u2014 Validate() warns but entity is built",
              "MetadataRegistry.GetByType(), GetCostTables(), GetConversionTables(), IsCostRelated, IsConversionTable",
              "Validate() warns. Entity works for sync but engine ignores it.","Allowed \u2014 multiple tables can be COST.",
              "DANGER (pre TASK-004): typo 'COSTT' silently becomes COST (enum 0). After TASK-004: typo becomes null, default applies.",
              "FUTURE: TENDER, TEMPLATE, DIRECTORY, MARKET, BUDGET \u2014 add when CostEngine is built."),
            C("LICENSE_TIER","R","ENUM","Min license to see/sync",
              "Minimum license required to SEE and SYNC this table. Security escalation: parent tier always wins during inheritance.",
              "Free (0) | Standard (1) | Premium (2) | Admin (99)","Free for public, Standard for paid, Admin for internal","Free",
              "SecurityContext.CanAccess(), MetadataRegistry.GetVisible(), MergeWithParent() escalation",
              "Takes Free \u2014 table visible to everyone.","Allowed.",
              "DANGER (pre TASK-004): typo becomes Free (enum 0) \u2014 opens access. After fix: takes Free default.",
              "FUTURE: Enterprise tier (3). Teaser marketing (TASK-006) uses this for partial data."),
            C("IS_ACTIVE","R","BOOL","Master on/off switch",
              "false = completely invisible to UI, engine, and sync. Entity is skipped in BuildContextGraph() and never registered.",
              "true | false (also: 1/0, yes/no, y/n)","false to hide tables under development","true",
              "MetadataOrchestrator.BuildContextGraph() \u2014 filters inactive before building contexts",
              "Takes true \u2014 entity stays active.","N/A.","Unrecognized value defaults to true."),
            C("STORAGE_STRATEGY","I","ENUM","How new data replaces old",
              "Tells DataIngestionService how to handle incoming data. THE MOST DANGEROUS ENUM \u2014 wrong value DELETES ALL DATA.",
              "ReplaceAll | MergeUpsert | Append","ReplaceAll for reference, MergeUpsert for prices, Append for logs","MergeUpsert",
              "DataIngestionService.IngestAsync() \u2014 decides DELETE/MERGE/APPEND strategy",
              "Takes MergeUpsert \u2014 safe.","Allowed.",
              "EXTREME DANGER (pre TASK-004): typo 'MergeUpsrt' silently becomes ReplaceAll (enum 0) \u2014 DELETES ALL DATA! After TASK-004: null \u2192 MergeUpsert default."),
            C("PARENT_KEY","I","TEXT","Inherit settings from parent",
              "Points to parent entity. Inherits: ENTITY_TYPE, BUSINESS_DOMAIN, UI_GROUP, ICON_KEY, UI_ORDER, LICENSE_TIER (escalation), UX_CONFIG, SYS_CONFIG.",
              "Any existing ENTITY_KEY, or empty","Parent: T_PRICES_BASE, Children: T_PRICES_KSA, T_PRICES_UAE","null \u2014 root entity",
              "MetadataOrchestrator \u2192 MergeWithParent(). Validate() checks circular reference.",
              "Root entity \u2014 no inheritance.","N/A.",
              "Points to self: Critical \u2014 circular inheritance. Non-existent key: warning, treated as root. Inactive entity: inheritance skipped.",
              "FUTURE: Multi-level inheritance (grandparent \u2192 parent \u2192 child)."),
            C("VIEW_MODE","U","ENUM","Display mode in Excel","How ExportService renders the table. Currently not used.","Table | Card | Chart","Table for grids","Table",
              "Future: DataMenuBuilder reads this.","Takes Table.","Allowed.","Safe \u2014 defaults to Table.","FUTURE: Pivot, TreeGrid."),
            C("UI_GROUP","U","TEXT","Ribbon menu group","Groups related tables under same Ribbon section.","Free text","\"Prices\", \"References\", \"Finance\"","null",
              "MetadataRegistry.GetByGroup(), GetVisible() orders by group","No group \u2014 standalone.","Expected.","Any text.","Inherited from parent if empty."),
            C("UI_ORDER","U","INT","Position in group","Lower = first. Use gaps: 10, 20, 30.","Integer >= 0","10, 20, 30","0",
              "MetadataRegistry.GetVisible() \u2192 OrderBy","Takes 0 \u2014 appears first.","Same order = undefined sequence.","Negative: warned, 0 used."),
            C("ICON_KEY","O","TEXT","Ribbon button icon","Must match IconService manifest key.","Any IconService key","\"TableExcel\"","null \u2014 default icon",
              "Future: DataMenuBuilder","Default icon used.","Allowed.","Key not found: default icon, no crash."),
            C("BUSINESS_DOMAIN","U","ENUM","Business classification","Classifies table by business area for Ribbon filtering.",
              "MATERIAL | LABOR | EQUIPMENT | VENDOR | PROJECT | FINANCE | SYSTEM | GARB","MATERIAL for raw materials, SYSTEM for internal","null \u2014 no classification",
              "MetadataRegistry.GetByDomain()","Appears in all filters.","Expected.",
              "DANGER (pre TASK-004): typo becomes MATERIAL (enum 0). After fix: null.",
              "FUTURE: LOGISTICS, COMPLIANCE, TENDER. Inherited from parent."),
            C("UX_CONFIG","U","JSON","Excel sheet appearance",
              "Controls sheet look: TabColor, Direction, FreezePanes, ZoomLevel, ShowGridlines. Resolved by PresetResolver but NOT applied yet \u2014 ExportService (TASK-005) will apply.",
              "JSON or {\"$preset\":\"SHEET_COST\"} or mixed","{\"$preset\":\"SHEET_COST\",\"ZoomLevel\":90}","null \u2014 Excel defaults",
              "PresetResolver \u2192 TableUxConfig. Future: ExportService applies them.","Excel defaults.","N/A.","Invalid JSON: warning, ignored. Missing preset: warning, defaults.",
              "FUTURE: AutoFilter, HeaderColor, PrintArea, DefaultRowHeight. Inherited via Merge()."),
            C("SYS_CONFIG","O","JSON","System behavior",
              "Controls: AllowEdit, ExportMode. Resolved but NOT applied yet.","JSON or {\"$preset\":\"TABLE_SYS\"}","{\"AllowEdit\":true}","null \u2014 read-only, no export",
              "PresetResolver \u2192 TableSysConfig. Future: ExportService.","Default behavior.","N/A.","Same as UX_CONFIG.",
              "FUTURE: MaxRows, AutoRefresh, CreateAsTable, TableStyle, ShowRowNumbers, CacheExpiry."),
        };

        // ════════════════════════════════════════════════════════════
        // SYS_SCHEMA_RULES (14 columns)
        // ════════════════════════════════════════════════════════════

        static List<Col> BuildSchemaRules() => new List<Col>
        {
            C("ENTITY_KEY","R","TEXT","FK \u2192 SYS_DEFINITIONS","Links column to parent table.","Must match SYS_DEFINITIONS.ENTITY_KEY","\"T_MATERIALS\"","Mandatory",
              "MetadataOrchestrator \u2192 colsByEntity, SqlBuilderService, DataIngestionService","CRITICAL: Column ignored \u2014 belongs to no table.","Expected \u2014 all columns share ENTITY_KEY.",
              "Non-existent key: column lost silently. Cross-ref warning added in MetadataOrchestrator."),
            C("ATTRIBUTE_KEY","R","TEXT","Column identifier (PK)","Unique column name. Used as SQLite column name and SYS_DATA_MAP.TARGET_ATTRIBUTE_KEY matching key.",
              "UPPER_SNAKE_CASE, max 100 chars, unique within ENTITY_KEY","UNIT_PRICE, ITEM_CODE, CURRENCY","Mandatory",
              "SqlBuilderService CREATE TABLE, DataIngestionService mapping, DiagnosticsPanel drift check","CRITICAL: Column ignored.",
              "Same ENTITY_KEY: last wins silently. Different entities: allowed.","Over 100 chars: warned but built. No matching DATA_MAP entry: column stays empty (unless IS_DERIVED/IS_VIRTUAL)."),
            C("DISPLAY_HEADER","R","TEXT","Excel column header","Text shown in header row.","Free text, any language","\"Unit Price\", \"\u0633\u0639\u0631 \u0627\u0644\u0648\u062d\u062f\u0629\"","\"\" (empty)",
              "Future: ExportService header row","Warned. ATTRIBUTE_KEY used as fallback.","Allowed but confusing.","Any text.","FUTURE: DISPLAY_HEADER_AR for bilingual."),
            C("ORDINAL_POS","I","INT","Column order (left\u2192right)","Lower = leftmost. Use gaps: 10, 20, 30.","Integer >= 0","ITEM_CODE=10, UNIT_PRICE=40","0",
              "EtlInspectorView OrderBy, future ExportService","Takes 0 \u2014 first position. All zeros: random order.","Same position: undefined order.","Negative: warned, 0 used."),
            C("LICENSE_TIER","I","ENUM","Min license for column","Hides sensitive columns from lower-tier users. Independent from table tier.",
              "Free | Standard | Premium | Admin","Admin for internal IDs, Premium for margins","Free",
              "Future: ExportService filters, Teaser (TASK-006) shows \"\U0001f512\"","Takes Free \u2014 visible to all.","Allowed.",
              "Pre TASK-004: typo becomes Free. No inheritance from table tier."),
            C("SEMANTIC_ROLE","R","ENUM","Meaning for engine","Tells CostEngine what column represents. CRITICAL for engine columns, OPTIONAL for general data.",
              "NONE | PRICE | QTY | TOTAL | UNIT | NAME | CONV_SOURCE | CONV_TARGET | CONV_FACTOR | CONV_DATE_START | CONV_DATE_END",
              "PRICE on unit price, NONE on everything else","NONE \u2014 engine ignores",
              "IsConversionColumn, IsPriceColumn, EtlInspectorView Engine Columns, Validate() checks DATA_TYPE compatibility",
              "Takes NONE \u2014 safe.","DANGER: Two PRICE in same table \u2014 engine confused. No warning currently.",
              "Validate() checks: CONV_FACTOR must be DECIMAL, CONV_DATE must be DATE, PRICE/QTY/TOTAL should be DECIMAL/INT.",
              "FUTURE: WEIGHT, VOLUME, CODE, CATEGORY, STATUS, SUPPLIER, CURRENCY, DATE_EFFECTIVE."),
            C("DATA_TYPE","R","ENUM","SQLite type + parsing","Drives CREATE TABLE and SmartConverter parsing.",
              "TEXT | DECIMAL | INT | BOOL | DATE | DATETIME | GUID | JSON | PERCENTAGE | BLOB","DECIMAL for prices, TEXT for codes, DATE for dates","TEXT",
              "SqlBuilderService.MapToSqliteType(), SmartConverter.Convert()","Takes TEXT \u2014 no conversion. Prices stored as text can't be summed.","Allowed.",
              "Mismatch (DATA_TYPE=INT, data=\"ABC\"): SmartConverter fails \u2192 NULL stored.","FUTURE: CURRENCY, EMAIL, URL, PHONE."),
            C("IS_PK","I","BOOL","Primary key?","Marks column as PK. Used in CREATE TABLE and MergeUpsert. Only ONE per table.",
              "true | false","true on ITEM_CODE","false",
              "PrimaryKeyColumn, SqlBuilderService PRIMARY KEY, DataIngestionService MergeUpsert, DiagnosticsPanel",
              "Not PK. NO PK in table: Critical warning, MergeUpsert broken \u2014 duplicates on every sync.","Multiple: first wins, others ignored.",
              "IS_PK+IS_VIRTUAL: Fail. IS_PK+IS_DERIVED: Fail. IS_PK without IS_MANDATORY: warned.",
              "FUTURE: Composite PK, IS_AUTO_GENERATED for auto-increment."),
            C("IS_MANDATORY","U","BOOL","Reject null?","true = validation rejects empty values.","true | false","true on ITEM_CODE, UNIT_PRICE","false",
              "DiagnosticsPanel checks NULL count. Future: DataIngestionService rejects.","Accepts null \u2014 no validation.","N/A.",
              "Currently warning only \u2014 data still inserted. IS_PK should imply IS_MANDATORY."),
            C("IS_VIRTUAL","U","BOOL","Not stored in DB","Virtual columns never appear in SQLite. Computed at runtime only.","true | false","true on computed FullName","false",
              "ShouldPersist, SqlBuilderService skips","Stored in DB normally.","N/A.",
              "IS_VIRTUAL+IS_PK: Fail. IS_VIRTUAL+IS_DERIVED: warned (VIRTUAL wins).",
              "Currently no engine computes virtual values \u2014 structurally ready."),
            C("IS_DERIVED","U","BOOL","Calculated, not from TSV","Stored in DB but value from LOGIC_CONFIG.Formula, not from source.",
              "true | false","true on TOTAL_PRICE with Formula","false",
              "DataIngestionService skips mapping. Future: ExportService applies Formula.","Mapped from source normally.","N/A.",
              "IS_DERIVED without Formula: warned \u2014 column stays empty forever. IS_DERIVED+IS_PK: Fail."),
            C("IS_VISIBLE","U","BOOL","Shown in Excel?","false = in DB but hidden from user.","true | false","false on SYNC_TIMESTAMP","true",
              "Future: ExportService Where(IS_VISIBLE)","Shown in Excel.","N/A.","Any value accepted.",
              "Difference: IS_VISIBLE=false \u2192 IN DB, hidden. IS_VIRTUAL=true \u2192 NOT in DB."),
            C("UX_CONFIG","U","JSON","Column display settings","Width, Format, Align, HeaderColor, WrapText. Resolved but not applied yet.",
              "JSON or {\"$preset\":\"COL_PRICE\"} or mixed","{\"$preset\":\"COL_PRICE\",\"Width\":20}","null \u2014 Excel defaults",
              "PresetResolver \u2192 ColumnUxConfig. Future: ExportService.","Excel defaults.","N/A.","Invalid JSON: warned, ignored.",
              "FUTURE: FontColor, BackColor, Locked, Hidden, ConditionalFormat, NumberPrefix, NumberSuffix."),
            C("LOGIC_CONFIG","I","JSON","Validation & calc rules","Min, Max, Formula, LookupRef, DefaultVal. Important for engines.",
              "JSON or {\"$preset\":\"LOGIC_POSITIVE\"} or mixed","{\"Min\":0,\"Max\":1000000,\"DefaultVal\":\"0\"}","null \u2014 no rules",
              "PresetResolver \u2192 ColumnLogicConfig. Future: ExportService, DataIngestionService.","No validation.","N/A.",
              "Invalid JSON: warned. Formula referencing non-existent column: not validated \u2014 fails at runtime. Min>Max: not checked.",
              "FUTURE: Regex, UniqueInTable, RoundTo, Aggregate. LookupRef \u2192 FK_REF column."),
        };

        // ════════════════════════════════════════════════════════════
        // SYS_DATA_SOURCES (10 columns)
        // ════════════════════════════════════════════════════════════

        static List<Col> BuildDataSources() => new List<Col>
        {
            C("SOURCE_KEY","R","TEXT","Primary key","Unique source ID. Convention: {ENTITY}_{PROFILE}",
              "UPPER_SNAKE_CASE","T_MATERIALS_KSA_2025","Mandatory",
              "SyncManager, _SYS_SYNC_STATE, EtlInspectorView","CRITICAL: Source ignored.","Last wins silently.","Any text."),
            C("TARGET_ENTITY_KEY","R","TEXT","FK \u2192 SYS_DEFINITIONS","Which table receives this data.","Must match SYS_DEFINITIONS.ENTITY_KEY","\"T_MATERIALS\"","Mandatory",
              "MetadataOrchestrator sourcesByEntity, SyncManager, SecurityContext","CRITICAL: Data has nowhere to go.",
              "Expected \u2014 multi-source pattern.","Non-existent: source lost. Cross-ref warning added. Inactive entity: warned."),
            C("PROFILE_KEY","R","TEXT","FK \u2192 SYS_DATA_MAP","Which mapping set to use.","Must match SYS_DATA_MAP.PROFILE_KEY","DEFAULT, KSA_2025","Mandatory",
              "MetadataOrchestrator mapsByProfile, DataIngestionService","Fail. Zero mappings \u2192 empty table.",
              "Expected \u2014 multiple sources can share profile.","No matching profile in DATA_MAP: zero mappings. Cross-ref warning added."),
            C("SOURCE_REGION","O","TEXT","Geographic filter","Restricts sync by user region.","2-letter ISO (SA, EG) or GLOBAL or empty","SA, GLOBAL","\"\" \u2192 GLOBAL",
              "SecurityContext.CanSyncSource(), SyncManager","GLOBAL \u2014 all users.","Expected.","Unknown code: warned, rejected for all users."),
            C("SOURCE_URI","R","TEXT","Data URL / file path","Where data is fetched. SECURITY: NEVER stored in SQLite.",
              "https:// URL or local path","https://docs.google.com/.../export?format=tsv&gid=12345","Mandatory",
              "SyncManager \u2192 HttpClient.DownloadStringAsync. Excluded from SQLite via SourceExcludeCols.",
              "CRITICAL: No data fetched.","N/A.","Not URL/path: Fail. Google without output=tsv: Fail. Without gid: warned.",
              "FUTURE: Parameterized URI {YEAR}/{REGION}."),
            C("VERSION_TAG","U","TEXT","Change detection","SyncManager compares stored vs current tag. Equal = skip sync.",
              "Any text \u2014 date, version, hash","v1.0, 2025-03, Q1-2025","null \u2014 sync every time",
              "SyncManager.ShouldSync(), _SYS_SYNC_STATE","Sync every time \u2014 no optimization.","N/A.","Any text."),
            C("DISPLAY_LABEL","I","TEXT","Name in logs/UI","Shown in progress bars and error messages.","Free text","\"Building Materials 2025\"","\"\" \u2192 SOURCE_KEY used",
              "SyncManager progress, EtlInspectorView","Warned. SOURCE_KEY shown \u2014 less readable.","Allowed.","Any text."),
            C("MIN_LICENSE_REQ","R","ENUM","Min license to sync","Works IN ADDITION to table LICENSE_TIER.","Free | Standard | Premium | Admin","Same as table tier","Free",
              "SecurityContext.CanSyncSource()","Takes Free.","Allowed.",
              "Pre TASK-004: typo becomes Free. Should be >= table tier. Lower: user sees empty table. Higher: user can't sync."),
            C("IS_ACTIVE","R","BOOL","Enable/disable source","false = SyncManager skips entirely.","true | false","false on old year sources","true",
              "SyncManager filter, HasActiveSources, DiagnosticsPanel","Stays active.","N/A.","Unrecognized \u2192 true. All inactive: table empty, DiagnosticsPanel warns."),
            C("CONTEXT_PROPS","I","JSON","Fetch & parse settings","SourceType, SyncFreq, SkipRows, Encoding, Delimiter, Timeout. Note: SourceType/SyncFreq not actively used yet.",
              "JSON or {\"$preset\":\"SRC_GOOGLE_TSV\"}","{\"$preset\":\"SRC_GOOGLE_TSV\",\"TimeoutSeconds\":60}","null \u2014 GoogleSheetTsv, Manual, UTF-8, 30s",
              "PresetResolver \u2192 SourceContextProps","Defaults \u2014 works for Google Sheets.","N/A.","Invalid JSON: warned, defaults.",
              "FUTURE: AuthHeader, RetryCount, ProxyUri. SyncFreq activation in SyncManager."),
        };

        // ════════════════════════════════════════════════════════════
        // SYS_DATA_MAP (7 columns)
        // ════════════════════════════════════════════════════════════

        static List<Col> BuildDataMap() => new List<Col>
        {
            C("PROFILE_KEY","R","TEXT","FK \u2192 SYS_DATA_SOURCES","Groups mappings for one profile.","Must match source PROFILE_KEY","DEFAULT, KSA_2025","Mandatory",
              "MetadataOrchestrator mapsByProfile, DataIngestionService","CRITICAL: Mapping ignored.","Expected.","No matching source: mappings unused."),
            C("TARGET_ATTRIBUTE_KEY","R","TEXT","FK \u2192 SYS_SCHEMA_RULES","Destination SQLite column.","Must match ATTRIBUTE_KEY","UNIT_PRICE, ITEM_CODE","Mandatory",
              "DataIngestionService writes mapped value","CRITICAL: Value lost.","Same profile: last wins.","Non-existent column: INSERT fails for that column."),
            C("SOURCE_TYPE","R","ENUM","Where value comes from","Header (90%), Index, Context, Constant, Formula.",
              "Header | Index | Context | Constant | Formula","Header for TSV, Constant for \"SAR\"","Header",
              "DataIngestionService source reading","Takes Header. If expression doesn't match TSV header: NULL.","Allowed.",
              "Pre TASK-004: typo becomes Header. Index with non-integer: Fail.",
              "FUTURE: JsonPath, Lookup, Composite."),
            C("MATCH_MODE","I","ENUM","Header matching","Only for SOURCE_TYPE=Header.","Exact | Contains | StartsWith | Regex | Fuzzy",
              "Contains to match \"Unit Price (SAR)\" with \"Unit Price\"","Exact",
              "DataIngestionService header matching","Exact match required.","Allowed.",
              "Set on non-Header: warned. Fuzzy may match wrong columns."),
            C("SOURCE_EXPRESSION","R","TEXT","Lookup key/value","Meaning depends on SOURCE_TYPE: header name, row index, property, literal, or formula.",
              "Header: name. Index: int. Context: property. Constant: value. Formula: expression.",
              "Header: \"Unit Price\". Constant: \"SAR\". Formula: \"UNIT_PRICE*1.15\"","Mandatory",
              "DataIngestionService value extraction","Fail. Column stays NULL.","Allowed.","Index non-integer: Fail. Header not found: NULL."),
            C("TRANSFORM_CHAIN","I","TEXT","Data transforms","Pipe-separated transforms applied in order after reading source value.",
              "TRIM|TO_DECIMAL|ABS etc.","Price: \"TRIM|TO_DECIMAL\". Code: \"TRIM|UPPER\"","null \u2014 raw value stored",
              "DataSanitizer.ApplyTransformChain(), EtlInspectorView","Raw value stored. Numbers as text (\"1,234.50\" not 1234.5).","N/A.",
              "Unknown command: warned but chain runs. Available: TRIM, UPPER, LOWER, TO_DECIMAL, TO_INT, TO_DATE, TO_BOOL, ABS, SUBSTRING, JSON_EXTRACT.",
              "FUTURE: ROUND:N, REPLACE, MULTIPLY:N, DIVIDE:N, SPLIT, COALESCE, LOOKUP, MAP."),
            C("PROCESS_CONFIG","U","JSON","Null & error handling","NullStrategy, DefaultValue, ErrorStrategy, AutoTrim.",
              "JSON or {\"$preset\":\"MAP_DECIMAL\"}","{\"NullStrategy\":\"UseDefault\",\"DefaultValue\":\"0\"}","null \u2014 Skip nulls, Skip errors, AutoTrim=true",
              "PresetResolver \u2192 MapProcessConfig, DataIngestionService","Defaults: NULL stored, errors skipped.","N/A.","Invalid JSON: warned, defaults.",
              "FUTURE: LogOnNull, StrictType, MaxLength. PipelineLogger integration."),
        };

        // ════════════════════════════════════════════════════════════
        // SYS_CONFIG_PRESETS (7 columns)
        // ════════════════════════════════════════════════════════════

        static List<Col> BuildPresets() => new List<Col>
        {
            C("PRESET_KEY","R","TEXT","Preset group name (PK)","Shared by all properties in this preset. Referenced as {\"$preset\":\"KEY\"}.",
              "UPPER_SNAKE_CASE. Convention: COL_, SHEET_, MAP_, LOGIC_, SRC_","COL_PRICE, SHEET_COST, MAP_DECIMAL","Mandatory",
              "PresetResolver.ResolveAll(), CollectPresets()","CRITICAL: Row ignored.","Expected \u2014 all props share key.",
              "Referenced but not found: PresetResolver warns, defaults used.",
              "FUTURE: Preset inheritance ($extends), validation (check PROP_KEY matches C# property), orphan detection."),
            C("PROP_KEY","R","TEXT","Property name (PK)","Must EXACTLY match C# class property name.","Exact property name","Width, Format, TabColor, NullStrategy","Mandatory",
              "PresetResolver sets property via JSON deserialization","CRITICAL: Row ignored.","Same PRESET_KEY: last wins.",
              "Typo (\"Wdith\"): silently ignored \u2014 property never set. No warning currently. FUTURE: validate against C# class."),
            C("PROP_VALUE","R","TEXT","Property value","Stored as text, cast at runtime by VAL_TYPE.","Any text","\"#4472C4\", \"90\", \"true\", \"SAR\"","Mandatory",
              "PresetResolver \u2192 TypedValue casts by VAL_TYPE","Fail. Property has no value.","N/A.",
              "Cannot cast to VAL_TYPE: warned, TypedValue returns null, property keeps default."),
            C("VAL_TYPE","I","ENUM","Cast type","Tells PresetResolver how to cast PROP_VALUE.",
              "TEXT | INT | DECIMAL | BOOL | JSON","INT for Width, BOOL for flags, TEXT for colors","TEXT \u2014 no casting",
              "ConfigPresetEntity.TypedValue","Takes TEXT \u2014 may cause type mismatch.","Allowed.",
              "Pre TASK-004: typo becomes TEXT. Value used as string, may fail on int/bool property.",
              "FUTURE: COLOR (hex validation), ENUM, EXPRESSION."),
            C("TARGET_BAG","R","TEXT","Where to inject","Routes value to correct config class.","UX_CONFIG | SYS_CONFIG | LOGIC_CONFIG | CONTEXT_PROPS | PROCESS_CONFIG",
              "UX_CONFIG for display, LOGIC_CONFIG for validation","Mandatory",
              "PresetResolver routing","Warned. Value may not be injected correctly.","N/A.","Unknown bag: warned, value may be lost.",
              "One preset can only target ONE bag \u2014 split into two presets if needed."),
            C("CATEGORY","O","TEXT","Browsing group","Organization only \u2014 no effect on code.","TABLE_UX, COLUMN_UX, MAPPING, LOGIC, SOURCE",
              "TABLE_UX for sheet presets","null","Not used in code","No effect.","N/A.","Any text."),
            C("DESCRIPTION","U","TEXT","Inline documentation","Documentation for data entry team in Google Sheet.","Free text",
              "\"Excel tab color in hex format (#RRGGBB)\"","null","Not used in code","No inline docs \u2014 team may not understand the property.","N/A.","Any text."),
        };
    }
}