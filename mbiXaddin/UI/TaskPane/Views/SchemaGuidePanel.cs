/* ========================================================================================================
 * FILE: SchemaGuidePanel.cs
 * NAMESPACE: mbiXaddin.UI.TaskPane.Views
 * --------------------------------------------------------------------------------------------------------
 * Schema Reference — documents all 5 system tables and their columns.
 * Shows column name, priority, data type, role, and allowed values.
 * Includes interactive workflow diagram for adding a new table.
 *
 * TABLES DOCUMENTED:
 *   1. SYS_DEFINITIONS     — 16 columns (entity registration)
 *   2. SYS_SCHEMA_RULES    — 14 columns (column definitions)
 *   3. SYS_DATA_SOURCES    — 10 columns (where data comes from)
 *   4. SYS_DATA_MAP        —  8 columns (how columns are mapped)
 *   5. SYS_CONFIG_PRESETS   —  7 columns (reusable config blocks)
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

            // ── Workflow banner ──
            var pnlWorkflow = new Panel
            {
                Dock = DockStyle.Top,
                Height = 80,
                BackColor = SystemColors.ControlLightLight,
                Padding = new Padding(12, 8, 12, 8)
            };
            pnlWorkflow.Controls.Add(BuildWorkflowBanner());

            // ── Split: table tabs (top) + detail (bottom) ──
            _split = new SplitContainer
            {
                Dock = DockStyle.Fill,
                Orientation = Orientation.Horizontal,
                SplitterDistance = 300,
                BorderStyle = BorderStyle.None
            };

            // ── Tabs for each system table ──
            _tabs = new TabControl
            {
                Dock = DockStyle.Fill,
                Font = new Font(SystemFonts.MessageBoxFont.FontFamily, 8f),
                Padding = new Point(8, 3)
            };

            _tabs.TabPages.Add(BuildTableTab("Definitions", GetDefinitionColumns()));
            _tabs.TabPages.Add(BuildTableTab("Schema", GetSchemaRuleColumns()));
            _tabs.TabPages.Add(BuildTableTab("Sources", GetDataSourceColumns()));
            _tabs.TabPages.Add(BuildTableTab("Map", GetDataMapColumns()));
            _tabs.TabPages.Add(BuildTableTab("Presets", GetPresetColumns()));

            // ── Detail textbox ──
            var detailHeader = new Panel
            {
                Dock = DockStyle.Top,
                Height = 22,
                BackColor = SystemColors.ControlLight
            };
            detailHeader.Controls.Add(new Label
            {
                Text = "  Column Details — click a row above",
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

            var lbl = new Label
            {
                Dock = DockStyle.Top,
                Height = 18,
                Text = "Adding a New Table — 4 Steps",
                Font = new Font(SystemFonts.MessageBoxFont.FontFamily, 8.5f, FontStyle.Bold),
                ForeColor = SystemColors.ControlText
            };

            // Step boxes
            var flow = new FlowLayoutPanel
            {
                Dock = DockStyle.Fill,
                FlowDirection = FlowDirection.LeftToRight,
                WrapContents = false,
                Padding = new Padding(0, 4, 0, 0)
            };

            var steps = new[]
            {
                ("1", "Define", "SYS_DEFINITIONS"),
                ("2", "Columns", "SYS_SCHEMA_RULES"),
                ("3", "Source", "SYS_DATA_SOURCES"),
                ("4", "Map", "SYS_DATA_MAP")
            };

            foreach (var (num, title, table) in steps)
            {
                var box = new Panel
                {
                    Width = 80,
                    Height = 44,
                    Margin = new Padding(0, 0, 4, 0),
                    BackColor = SystemColors.Window
                };
                box.Paint += (s, e) =>
                {
                    using (var pen = new Pen(SystemColors.Highlight, 1))
                        e.Graphics.DrawRectangle(pen, 0, 0, box.Width - 1, box.Height - 1);
                };

                var lblNum = new Label
                {
                    Text = num,
                    Location = new Point(4, 2),
                    AutoSize = true,
                    Font = new Font(SystemFonts.MessageBoxFont.FontFamily, 12f, FontStyle.Bold),
                    ForeColor = SystemColors.Highlight
                };
                var lblTitle = new Label
                {
                    Text = title,
                    Location = new Point(22, 6),
                    AutoSize = true,
                    Font = new Font(SystemFonts.MessageBoxFont.FontFamily, 8.5f, FontStyle.Bold),
                    ForeColor = SystemColors.ControlText
                };
                var lblTable = new Label
                {
                    Text = table,
                    Location = new Point(4, 26),
                    AutoSize = true,
                    Font = new Font(SystemFonts.MessageBoxFont.FontFamily, 6.5f),
                    ForeColor = SystemColors.GrayText
                };

                box.Controls.Add(lblNum);
                box.Controls.Add(lblTitle);
                box.Controls.Add(lblTable);
                flow.Controls.Add(box);

                // Arrow between steps
                if (num != "4")
                {
                    flow.Controls.Add(new Label
                    {
                        Text = "→",
                        Width = 16,
                        Height = 44,
                        TextAlign = ContentAlignment.MiddleCenter,
                        Font = new Font(SystemFonts.MessageBoxFont.FontFamily, 11f),
                        ForeColor = SystemColors.GrayText
                    });
                }
            }

            panel.Controls.Add(flow);
            panel.Controls.Add(lbl);
            return panel;
        }

        // ════════════════════════════════════════════════════════════
        // BUILD TAB
        // ════════════════════════════════════════════════════════════

        private TabPage BuildTableTab(string title, List<ColDoc> columns)
        {
            var tab = new TabPage(title) { BackColor = SystemColors.Window, Padding = new Padding(0) };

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
                AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.None,
                CellBorderStyle = DataGridViewCellBorderStyle.SingleHorizontal,
                GridColor = SystemColors.ControlLight
            };

            grid.ColumnHeadersDefaultCellStyle = new DataGridViewCellStyle
            {
                BackColor = SystemColors.ControlLight,
                ForeColor = SystemColors.ControlText,
                Font = new Font(SystemFonts.MessageBoxFont, FontStyle.Bold),
                SelectionBackColor = SystemColors.ControlLight,
                Padding = new Padding(3, 0, 0, 0)
            };
            grid.ColumnHeadersHeight = 26;

            grid.DefaultCellStyle = new DataGridViewCellStyle
            {
                BackColor = SystemColors.Window,
                ForeColor = SystemColors.ControlText,
                Font = SystemFonts.MessageBoxFont,
                SelectionBackColor = SystemColors.Highlight,
                SelectionForeColor = SystemColors.HighlightText,
                Padding = new Padding(3, 0, 0, 0)
            };
            grid.RowTemplate.Height = 22;

            grid.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Column", Width = 115 });
            grid.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Req", Width = 35 });
            grid.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Type", Width = 60 });
            grid.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Role", Width = 150 });

            foreach (var col in columns)
            {
                int idx = grid.Rows.Add(col.Name, col.Priority, col.Type, col.ShortDesc);
                var row = grid.Rows[idx];
                row.Tag = col;

                // Color priority
                var cell = row.Cells[1];
                switch (col.Priority)
                {
                    case "🔴": cell.Style.ForeColor = Color.FromArgb(205, 49, 49); break;
                    case "🟠": cell.Style.ForeColor = Color.FromArgb(215, 130, 20); break;
                    case "🟡": cell.Style.ForeColor = Color.FromArgb(180, 150, 20); break;
                    default: cell.Style.ForeColor = SystemColors.GrayText; break;
                }
            }

            grid.SelectionChanged += (s, e) =>
            {
                if (grid.SelectedRows.Count == 0) return;
                var doc = grid.SelectedRows[0].Tag as ColDoc;
                if (doc == null) return;
                _txtDetail.Text =
                    $"{doc.Name}\r\n" +
                    $"{"".PadRight(35, '─')}\r\n" +
                    $"Priority:  {doc.Priority}  {doc.PriorityText}\r\n" +
                    $"Type:      {doc.Type}\r\n" +
                    $"{"".PadRight(35, '─')}\r\n\r\n" +
                    doc.FullDesc.Replace("\n", "\r\n");
            };

            grid.ClearSelection();
            tab.Controls.Add(grid);
            return tab;
        }

        // ════════════════════════════════════════════════════════════
        // DATA: SYS_DEFINITIONS (16 columns)
        // ════════════════════════════════════════════════════════════

        private static List<ColDoc> GetDefinitionColumns() => new List<ColDoc>
        {
            C("ENTITY_KEY", "🔴", "TEXT", "Primary key — unique table ID",
                "The unique identity of this table in the entire system.\nEvery service, query, and UI element references this key.\n\nRules: UPPER_SNAKE_CASE, no spaces, max 100 chars.\nExamples: T_MATERIAL_PRICES, SYS_EXCHANGE_RATES"),
            C("DISPLAY_NAME", "🔴", "TEXT", "Name shown in Ribbon/UI",
                "Human-readable name shown in Ribbon buttons, sheet tabs, and logs.\n\nKeep it short: 2-4 words.\nExamples: \"Material Prices\", \"Exchange Rates\""),
            C("ENTITY_TYPE", "🔴", "ENUM", "How engine processes the table",
                "Determines calculation logic, sync behavior, and UI rendering.\n\nValues:\n  COST — contains prices\n  PERF — productivity rates\n  REF — static lookup data\n  COMP — multi-source comparison\n  CONVERSION — exchange/unit rates\n  COST_ENG — direct engine input\n  AUDIT — operation logs\n  ASSEMBLY — compound item methods"),
            C("LICENSE_TIER", "🔴", "ENUM", "Min license to see/sync",
                "Minimum license required to SEE and SYNC this table.\n\nValues: Free | Standard | Premium | Admin\n\nSecurity rule: parent tier always wins over child."),
            C("IS_ACTIVE", "🔴", "BOOL", "Master on/off switch",
                "false = completely invisible to UI, engine, and sync.\n\nUse to temporarily disable tables during data prep."),
            C("STORAGE_STRATEGY", "🟠", "ENUM", "How new data replaces old",
                "Tells DataIngestionService how to handle incoming data.\n\nReplaceAll — DELETE all, then INSERT fresh\nMergeUpsert — INSERT new, UPDATE existing (default)\nAppend — INSERT only, skip duplicates"),
            C("PARENT_KEY", "🟠", "TEXT", "Inherit settings from parent",
                "Points to a parent entity to inherit: ENTITY_TYPE, BUSINESS_DOMAIN, UI_GROUP, ICON_KEY, LICENSE_TIER, UX_CONFIG, SYS_CONFIG.\n\nCannot point to itself.\nLeave empty for root entities."),
            C("VIEW_MODE", "🟡", "ENUM", "Display mode in Excel",
                "Table (default) | Card | Chart"),
            C("UI_GROUP", "🟡", "TEXT", "Ribbon menu group",
                "Groups related tables under the same Ribbon section.\nExample: \"Prices\", \"References\", \"Finance\""),
            C("UI_ORDER", "🟡", "INT", "Position in group",
                "Lower = appears first. Use gaps: 10, 20, 30."),
            C("ICON_KEY", "🟢", "TEXT", "Ribbon button icon",
                "Key from IconService. If null, default icon used."),
            C("BUSINESS_DOMAIN", "🟡", "ENUM", "Business classification",
                "MATERIAL | LABOR | EQUIPMENT | VENDOR | PROJECT | FINANCE | SYSTEM | GARB"),
            C("PK_TYPE", "🟠", "ENUM", "Primary key data type",
                "TEXT (default) — string PK like \"MAT-001\"\nINT — auto-increment integer\nGUID — globally unique identifier"),
            C("UX_CONFIG", "🟡", "JSON", "Excel sheet appearance",
                "Controls: TabColor, Direction (LTR/RTL), FreezePanes, ZoomLevel, ShowGridlines.\n\nAccepts: {\"$preset\": \"SHEET_COST\"} or direct JSON."),
            C("SYS_CONFIG", "🟢", "JSON", "System behavior",
                "Controls: AllowEdit, ExportMode.\n\nAccepts: {\"$preset\": \"...\"} or direct JSON."),
        };

        // ════════════════════════════════════════════════════════════
        // DATA: SYS_SCHEMA_RULES (14 columns)
        // ════════════════════════════════════════════════════════════

        private static List<ColDoc> GetSchemaRuleColumns() => new List<ColDoc>
        {
            C("ENTITY_KEY", "🔴", "TEXT", "FK → SYS_DEFINITIONS",
                "Links this column to its parent table.\nMust match an existing ENTITY_KEY exactly."),
            C("ATTRIBUTE_KEY", "🔴", "TEXT", "Column identifier (PK)",
                "Unique column name within the table.\nUsed as SQLite column name and TSV header matcher.\n\nRules: UPPER_SNAKE_CASE, max 100 chars.\nExamples: UNIT_PRICE, ITEM_CODE, CURRENCY"),
            C("DISPLAY_HEADER", "🔴", "TEXT", "Excel column header",
                "Text shown in the Excel sheet header row.\nAny language. Example: \"Unit Price\", \"سعر الوحدة\""),
            C("ORDINAL_POS", "🟠", "INT", "Column order (left→right)",
                "Lower = leftmost. Use gaps: 10, 20, 30."),
            C("LICENSE_TIER", "🟠", "ENUM", "Min license for this column",
                "Hides sensitive columns from lower-tier users.\nFree | Standard | Premium | Admin"),
            C("SEMANTIC_ROLE", "🔴", "ENUM", "Meaning for engine",
                "Tells CostEngine what this column represents.\n\nNONE — general data\nPRICE — unit price\nQTY — quantity\nTOTAL — price × qty\nUNIT — unit of measure\nNAME — item name\nCONV_SOURCE/TARGET/FACTOR — conversion columns"),
            C("DATA_TYPE", "🔴", "ENUM", "SQLite type + parsing",
                "TEXT | DECIMAL | INT | BOOL | DATE | DATETIME | GUID | JSON | PERCENTAGE | BLOB\n\nDrives CREATE TABLE schema and SmartConverter parsing."),
            C("IS_PK", "🟠", "BOOL", "Primary key?",
                "Only ONE per table. Cannot be IS_VIRTUAL or IS_DERIVED."),
            C("IS_MANDATORY", "🟡", "BOOL", "Reject null?",
                "true = validation rejects empty values."),
            C("IS_VIRTUAL", "🟡", "BOOL", "Not stored in DB",
                "Virtual columns exist only in the entity class — computed at runtime."),
            C("IS_DERIVED", "🟡", "BOOL", "Calculated, not from TSV",
                "Value comes from LOGIC_CONFIG.Formula.\nExample: TOTAL = PRICE × QTY"),
            C("IS_VISIBLE", "🟡", "BOOL", "Shown in Excel?",
                "false = column in DB but hidden from user.\nUse for internal IDs, timestamps."),
            C("UX_CONFIG", "🟡", "JSON", "Column display settings",
                "Width, Format (#,##0.00), Align, HeaderColor, WrapText.\nAccepts $preset reference."),
            C("LOGIC_CONFIG", "🟠", "JSON", "Validation & calc rules",
                "Min, Max, Formula, LookupRef, DefaultVal.\nAccepts $preset reference."),
        };

        // ════════════════════════════════════════════════════════════
        // DATA: SYS_DATA_SOURCES (10 columns)
        // ════════════════════════════════════════════════════════════

        private static List<ColDoc> GetDataSourceColumns() => new List<ColDoc>
        {
            C("SOURCE_KEY", "🔴", "TEXT", "Primary key",
                "Unique ID for this source record.\nConvention: {ENTITY_KEY}_{PROFILE_KEY}\nExample: T_MATERIAL_PRICES_KSA_2025"),
            C("TARGET_ENTITY_KEY", "🔴", "TEXT", "FK → SYS_DEFINITIONS",
                "Which table this source feeds data into."),
            C("PROFILE_KEY", "🔴", "TEXT", "FK → SYS_DATA_MAP",
                "Which mapping profile to apply.\nExample: DEFAULT, KSA_2025, UAE_2024"),
            C("SOURCE_REGION", "🟢", "TEXT", "Geographic filter",
                "Restricts access by user region.\n2-letter ISO code or GLOBAL.\nExamples: SA, EG, AE, GLOBAL"),
            C("SOURCE_URI", "🔴", "TEXT", "Data URL or file path",
                "Google Sheets TSV URL, local CSV path, or REST API endpoint.\n\nFor Google Sheets: must contain output=tsv and gid= parameters."),
            C("VERSION_TAG", "🟡", "TEXT", "Change detection",
                "SyncManager compares stored vs remote tag.\nIf equal → skip sync (unchanged).\nExamples: 2025-03, v4.2"),
            C("DISPLAY_LABEL", "🟠", "TEXT", "Name in logs/UI",
                "Human-readable label.\nExample: \"KSA Material Prices Q1 2025\""),
            C("MIN_LICENSE_REQ", "🔴", "ENUM", "Min license to sync",
                "Free | Standard | Premium | Admin"),
            C("IS_ACTIVE", "🔴", "BOOL", "Enable/disable source",
                "false = SyncManager skips this source entirely."),
            C("CONTEXT_PROPS", "🟠", "JSON", "Fetch & parse settings",
                "SourceType: GoogleSheetTsv | LocalCsv | RestApi\nSyncFreq: Manual | OnStartup | Daily | Weekly\nSkipRows, Encoding, Delimiter, TimeoutSeconds\n\nAccepts $preset reference."),
        };

        // ════════════════════════════════════════════════════════════
        // DATA: SYS_DATA_MAP (8 columns)
        // ════════════════════════════════════════════════════════════

        private static List<ColDoc> GetDataMapColumns() => new List<ColDoc>
        {
            C("PROFILE_KEY", "🔴", "TEXT", "FK → SYS_DATA_SOURCES",
                "Groups all mappings for one source profile.\nMust match PROFILE_KEY in SYS_DATA_SOURCES."),
            C("TARGET_ATTRIBUTE_KEY", "🔴", "TEXT", "FK → SYS_SCHEMA_RULES",
                "Destination column in SQLite.\nMust match ATTRIBUTE_KEY in SYS_SCHEMA_RULES."),
            C("SOURCE_TYPE", "🔴", "ENUM", "Where value comes from",
                "Header — TSV column (90% of mappings)\nIndex — specific row number\nContext — runtime value (AddinState)\nConstant — hardcoded same for all rows\nFormula — calculated from other columns"),
            C("MATCH_MODE", "🟠", "ENUM", "Header matching strategy",
                "Only used when SOURCE_TYPE=Header.\n\nExact (default) | Contains | StartsWith | Regex | Fuzzy"),
            C("SOURCE_EXPRESSION", "🔴", "TEXT", "Lookup key/value",
                "Meaning depends on SOURCE_TYPE:\n  Header → column header name\n  Index → row number (0-based)\n  Context → property name\n  Constant → literal value\n  Formula → expression"),
            C("TRANSFORM_CHAIN", "🟠", "TEXT", "Data transforms",
                "Pipe-separated: TRIM|TO_DECIMAL|ABS\n\nAvailable: TRIM, UPPER, LOWER, TO_DECIMAL, TO_INT, TO_DATE, TO_BOOL, ABS, SUBSTRING:s:l, JSON_EXTRACT:key"),
            C("PROCESS_CONFIG", "🟡", "JSON", "Null & error handling",
                "NullStrategy: Skip | UseDefault | Fail\nDefaultValue: fallback value\nErrorStrategy: Skip | UseDefault | Fail\nAutoTrim: true/false\n\nAccepts $preset reference."),
        };

        // ════════════════════════════════════════════════════════════
        // DATA: SYS_CONFIG_PRESETS (7 columns)
        // ════════════════════════════════════════════════════════════

        private static List<ColDoc> GetPresetColumns() => new List<ColDoc>
        {
            C("PRESET_KEY", "🔴", "TEXT", "Preset group name (PK)",
                "Shared by all properties in this preset.\nReferenced as: {\"$preset\": \"PRESET_KEY\"}\n\nConvention: PREFIX_NAME\n  COL_ → column UX\n  SHEET_ → table UX\n  MAP_ → mapping config\n  LOGIC_ → validation rules"),
            C("PROP_KEY", "🔴", "TEXT", "Property name (PK)",
                "Must EXACTLY match the C# class property name.\nExamples: Width, Format, TabColor, NullStrategy"),
            C("PROP_VALUE", "🔴", "TEXT", "Property value",
                "Stored as text, cast at runtime by VAL_TYPE.\nExamples: \"#4472C4\", \"90\", \"true\", \"SAR\""),
            C("VAL_TYPE", "🟠", "ENUM", "Cast type",
                "TEXT (default) | INT | DECIMAL | BOOL | JSON\n\nTells PresetResolver how to cast PROP_VALUE."),
            C("TARGET_BAG", "🔴", "TEXT", "Where to inject",
                "UX_CONFIG | SYS_CONFIG | LOGIC_CONFIG | CONTEXT_PROPS | PROCESS_CONFIG"),
            C("CATEGORY", "🟢", "TEXT", "Browsing group",
                "TABLE_UX | COLUMN_UX | MAPPING | LOGIC | SOURCE"),
            C("DESCRIPTION", "🟡", "TEXT", "Inline documentation",
                "Human-readable explanation shown in Google Sheet.\nExample: \"Excel tab color in hex format (#RRGGBB)\""),
        };

        // ════════════════════════════════════════════════════════════
        // HELPER
        // ════════════════════════════════════════════════════════════

        private static ColDoc C(string name, string priority, string type, string shortDesc, string fullDesc)
            => new ColDoc
            {
                Name = name,
                Priority = priority,
                Type = type,
                ShortDesc = shortDesc,
                FullDesc = fullDesc,
                PriorityText = priority == "🔴" ? "CRITICAL" : priority == "🟠" ? "IMPORTANT" : priority == "🟡" ? "USEFUL" : "OPTIONAL"
            };

        private sealed class ColDoc
        {
            public string Name, Priority, PriorityText, Type, ShortDesc, FullDesc;
        }
    }
}