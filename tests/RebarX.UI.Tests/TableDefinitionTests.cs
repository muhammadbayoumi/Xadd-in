using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using mbi.platform.editing;
using mbi.rebarx.core;
using mbi.rebarx.ui;
using Xunit;

namespace RebarX.UI.Tests
{
    /// <summary>
    /// The six input tables as the owner chose them on the input tables' page, 2026-12-10, whose four answers the record
    /// quotes word for word (#310 issuecomment-7584260191): the names and keys (answer 4); word headers, with the units in the description line (answer 2); the options as a list of words
    /// (answer 3); and creation writing the Settings row with its laps blank (answer 1). The header words and the
    /// description lines are the page's, which the design study settles before publishing (#310, answer 4). R1b moves
    /// them to the concept page's input levels (#310, "Amended 2026-12-15 by the concept page"): the project table is
    /// Settings and holds the cover a type inherits; a type's cover and pile count may be left blank; and a zone's From and To are derived from the lengths above it, so the zone tables hold its Length and are keyed by Type
    /// and No., the zone's number from the top of the cage (#508 issuecomment-7748971714).
    /// </summary>
    public class TableDefinitionTests
    {
        [Fact]
        public void The_ten_tables_have_the_owners_names_sheets_and_keys()
        {
            string[] expected =
            {
                "Settings | RebarX_Settings | RebarX Settings | ",
                "PileTypes | RebarX_PileTypes | RebarX Pile types | Type",
                "LongitudinalZones | RebarX_LongitudinalZones | RebarX Longitudinal zones | Type, No.",
                "SpiralZones | RebarX_SpiralZones | RebarX Spiral zones | Type, No.",
                "RingZones | RebarX_RingZones | RebarX Ring zones | Type, No.",
                "Piles | RebarX_Piles | RebarX Piles | Pile",
                "PileCaps | RebarX_PileCaps | RebarX Pile caps | Cap",
                "Parties | RebarX_Parties | RebarX Parties | Role",
                "Revisions | RebarX_Revisions | RebarX Revisions | Rev",
                "References | RebarX_References | RebarX References | Document no.",
            };

            Assert.Equal(expected, RebarXTables.All.Select(t => t.TableId + " | " + t.DefaultName + " | " + t.Layout.SheetName + " | "
                                                                + string.Join(", ", t.KeyHeaders)));
        }

        [Fact]
        public void Each_sheet_name_keeps_the_designs_limit_and_is_its_title()
        {
            foreach (TableSchema table in RebarXTables.All)
            {
                // STATIONX-DESIGN.md 4.2.4 holds a module's sheet names to 26 characters, under Excel's 31.
                Assert.True(table.Layout.SheetName.Length <= 26, table.Layout.SheetName);
                Assert.Equal(table.Layout.SheetName, table.Layout.Title);
            }
        }

        [Fact]
        public void Each_column_has_the_owners_header_kind_unit_and_choices()
        {
            var expected = new Dictionary<string, string[]>
            {
                [PileTables.Settings] = new[]
                {
                    "Stock length | Number | required | mm",
                    "Longitudinal lap | Number | optional | d",
                    "Spiral lap | Number | optional | d",
                    "Ring lap | Number | optional | d",
                    "Minimum clear spacing | Number | required | mm",
                    "Cover | Number | optional | mm",
                    "Bar past size change | Choice | optional |  | Larger; Smaller",
                    "Added bars start | Choice | optional |  | At zone top; One lap above; At lower cage start",
                    "Lap clear spacing | Choice | optional |  | Pair as one bar; Each bar alone",
                    "Ring distribution | Choice | optional |  | From top with bottom ring; Even with both ends; From top",
                    "Spiral end turns | Choice | optional |  | One and a half; None",
                    "Round as the code says | Boolean | optional | ",
                    "Bar shape reference | Choice | optional |  | BS 8666:2020; BS 8666:2005",
                    "Key plan piles | Choice | optional |  | Type; Project; Chosen piles",
                    "Bar projection | Number | optional | d",
                    "Embedment | Number | optional | mm",
                    "Project | Text | optional | ",
                    "Drawn by | Text | optional | ",
                    "Checked by | Text | optional | ",
                    "Approved by | Text | optional | ",
                    "Project notes | Text | optional | ",
                    "Bar sizes | Text | optional | mm",
                    "Bottom cover | Number | optional | mm",
                    "Bars past zone change | Choice | optional |  | None; One lap; Typed length",
                    "Length past zone change | Number | optional | mm",
                    "Stagger of the laps in a bundle | Choice | optional |  | 1.3 laps; One lap",
                    // #1132's, in the words the owner confirmed (-7983077358).
                    "CSL tube diameter | Number | optional | mm",
                    "CSL tube projection | Number | optional | mm",
                    "Minimum spacers per level | Number | optional | ",
                    "Maximum spacer level spacing | Number | optional | mm",
                    "Over-casting | Number | optional | mm",
                    "Position tolerance | Number | optional | mm",
                    "Verticality tolerance | Number | optional | 1:N",
                    "Concrete grade | Text | optional | ",
                    "Slump | Text | optional | ",
                    "Piling method | Text | optional | ",
                    "Pile tests | Text | optional | ",
                    "Steel grade | Text | optional | ",
                    "Test pile title | Choice | optional |  | TEST PILE TYPE <type>; PILE TYPE <type> (TEST PILE)",
                    "Setting-out piles | Choice | optional |  | Key plan piles; Project; Type",
                    "Coordinate grid | Choice | optional |  | WGS 84 / UTM zone 38N",
                    "Bar projection unit | Choice | optional |  | d; mm",
                    "Maximum aggregate size | Number | optional | mm",
                    "Lap sections | Choice | optional |  | None; Where needed; Every lap",
                    "Maximum lifted cage length | Number | optional | mm",
                    "Spiral at a cage joint | Choice | optional |  | Lap; Closing turns; Lap and closing turns",
                    "Full stock bars | Choice | optional |  | From top; From bottom",
                    "Detailing reference | Choice | optional |  | ACI 318-25",
                    "Spiral into the pile cap | Boolean | optional | ",
                    "Spiral height in the pile cap | Number | optional | mm",
                    "Spiral and rings 75 mm from head | Boolean | optional | ",
                    "Legal owner | Choice | optional |  | Contractor; Contractor's designer; Owner's consultant; Owner's designer; PMO; Owner",
                    "Zone lengths | Choice | optional |  | Beside the line; In a break of the line",
                    "Levels where cut-offs differ | Choice | optional |  | From highest to lowest; Levels at cut-off and toe only; Above or below the cut-off",
                    "Cage sections | Choice | optional |  | Every cage; Same steel once",
                    "Warning choices | Text | optional | ",
                    "Drawing number prefix | Text | optional | ",
                    "Document type | Text | optional | ",
                    "Drawing title | Text | optional | ",
                    "Scale | Text | optional | ",
                    "Note choices | Text | optional | ",
                    "PDF files | Choice | optional |  | One file; One file for each sheet",
                    "CAD drawings | Choice | optional |  | One for each pile type; One for the project",
                    "CAD frame | Choice | optional |  | In its own file; Inside each drawing",
                },
                [PileTables.Types] = new[]
                {
                    "Type | Text | required | ",
                    "Diameter | Number | required | mm",
                    "Cover | Number | optional | mm",
                    "Cage length | Number | required | mm",
                    "Pile count | Number | optional | ",
                    "Bottom cover | Number | optional | mm",
                    "CSL tube count | Number | optional | ",
                    "Test pile | Choice | optional |  | No; Yes",
                },
                [PileTables.Longitudinal] = new[]
                {
                    "Type | Text | required | ", "No. | Number | required | ", "Length | Number | required | mm",
                    "Count | Number | required | ", "Bar | Number | required | mm", "Bars per bundle | Number | optional | ",
                    "Raise lap by | Number | optional | mm",
                },
                [PileTables.Spiral] = new[]
                {
                    "Type | Text | required | ", "No. | Number | required | ", "Length | Number | required | mm",
                    "Bar | Number | required | mm", "Pitch | Number | required | mm",
                },
                [PileTables.Rings] = new[]
                {
                    "Type | Text | required | ", "No. | Number | required | ", "Length | Number | required | mm",
                    "Bar | Number | required | mm", "Spacing | Number | required | mm",
                },
                [PileTables.Piles] = new[]
                {
                    "Pile | Text | required | ", "Type | Text | required | ", "Easting | Number | optional | m",
                    "Northing | Number | optional | m", "Cut-off | Number | optional | m", "Toe | Number | optional | m",
                    "Platform | Number | optional | m", "On key plan | Choice | optional |  | No; Yes", "Cap | Text | optional | ",
                },
                [PileTables.Caps] = new[] { "Cap | Text | required | ", "Thickness | Number | required | mm" },
                [PileTables.Parties] = new[]
                {
                    "Role | Choice | required |  | Contractor; Contractor's designer; Owner's consultant; Owner's designer; PMO; Owner",
                    "Name | Text | required | ", "Arabic name | Text | optional | ", "Address | Text | optional | ",
                },
                [PileTables.Revisions] = new[]
                {
                    "Rev | Text | required | ", "Date | Text | optional | ", "Description | Text | required | ",
                    "By | Text | optional | ", "Checked | Text | optional | ", "Approved | Text | optional | ",
                },
                [PileTables.References] = new[] { "Type | Text | required | ", "Document no. | Text | required | " },
            };

            foreach (TableSchema table in RebarXTables.All)
            {
                Assert.Equal(expected[table.TableId], table.Columns.Select(Describe));

                // The platform writes no unit into the sheet and the owner chose none in the headers, so the units
                // sentence carries them.
                // Bar sizes alone carries a check of RebarX's own: V-01 on its entries (#1301).
                Assert.All(table.Columns.Where(c => c.Header != RebarXTables.HeaderOf(PileTables.Settings, RebarXTables.BarSizes)),
                           c => Assert.Null(c.Check));
            }
        }

        /// <summary>
        /// The number formats creation sets, as the input tables' page draws them (<c>shown</c> in its template.html): a
        /// pile's coordinates to three decimals of a metre, its levels to two, and no other column's. The names' Text is
        /// <see cref="The_columns_that_hold_a_name_keep_what_is_typed"/>. The design sets
        /// formats once, at creation (4.2.3), so a table created without them would keep none (#335's gate, S3).
        /// </summary>
        [Fact]
        public void Creation_sets_the_number_formats_the_page_draws_and_no_other()
        {
            Assert.Equal(new[] { "Piles Easting 0.000", "Piles Northing 0.000", "Piles Cut-off 0.00", "Piles Toe 0.00", "Piles Platform 0.00" },
                         RebarXTables.All.SelectMany(t => t.Columns.Where(c => c.NumberFormat != null)
                                                                   .Select(c => t.TableId + " " + c.Header + " " + c.NumberFormat)));
        }

        /// <summary>
        /// The columns that hold a name are Excel's Text, so 1-01, 007 and A1-01 stay as typed in the sheet (#1768). A
        /// revision's Date is not one: it takes an Excel date.
        /// </summary>
        [Fact]
        public void The_columns_that_hold_a_name_keep_what_is_typed()
        {
            Assert.Equal(new[]
                         {
                             "Settings Drawing number prefix", "Settings Document type", "Settings Drawing title", "Settings Scale",
                             "PileTypes Type", "LongitudinalZones Type", "SpiralZones Type", "RingZones Type", "Piles Pile", "Piles Type",
                             "Piles Cap", "PileCaps Cap", "Parties Name", "Revisions Rev", "Revisions Description", "References Type",
                             "References Document no.",
                         },
                         RebarXTables.All.SelectMany(t => t.Columns.Where(c => c.KeepsTyped).Select(c => t.TableId + " " + c.Header)));
        }

        /// <summary>
        /// The values that are sentences or lines: Settings wraps them, and typing one moves no column (#1504). Only the notes
        /// hold one item to a line, so only they keep a paste's line breaks.
        /// </summary>
        [Fact]
        public void The_project_its_notes_and_the_pile_tests_are_long_texts_and_only_the_notes_hold_lines()
        {
            IEnumerable<ColumnSpec> columns = RebarXTables.All.SelectMany(t => t.Columns);
            Assert.Equal(new[] { "Project", "Project notes", "Pile tests" }, columns.Where(c => c.LongText).Select(c => c.Header));
            Assert.Equal(new[] { "Project notes" }, columns.Where(c => c.Lines).Select(c => c.Header));
        }

        /// <summary>
        /// Each description line: the page's lead, then its table's units. A lead names a column by the header the table
        /// gives it, so a header the design study renames cannot leave its old words in a line (#335's gate, S6); the
        /// words themselves are pinned by <see cref="Each_column_has_the_owners_header_kind_unit_and_choices"/>.
        /// </summary>
        [Fact]
        public void Each_description_line_names_its_columns_by_their_headers_and_ends_with_its_tables_units()
        {
            string[] expected =
            {
                "The project's values, one row. A pile type takes its " + RebarXTables.HeaderOf(PileTables.Settings, PileTables.Cover)
                    + " and " + RebarXTables.HeaderOf(PileTables.Settings, PileTables.BottomCover) + " unless it gives its own; a blank "
                    + RebarXTables.HeaderOf(PileTables.Settings, PileTables.BottomCover) + " is 75 mm, the side cover's default. The longitudinal bars that reach the cut-off run "
                    + RebarXTables.HeaderOf(PileTables.Settings, PileTables.Projection)
                    + " above it, into the pile cap. Blank uses ACI 318-25 tension development length. Enter 0 for none. Every pile's head enters its cap by the "
                    + RebarXTables.HeaderOf(PileTables.Settings, PileTables.Embedment)
                    + "; a blank one by none. The drawing sheets' title block prints "
                    + RebarXTables.HeaderOf(PileTables.Settings, RebarXTables.ProjectName) + ", Legal owner, "
                    + RebarXTables.HeaderOf(PileTables.Settings, RebarXTables.DrawnBy) + ", "
                    + RebarXTables.HeaderOf(PileTables.Settings, RebarXTables.CheckedBy) + " and "
                    + RebarXTables.HeaderOf(PileTables.Settings, RebarXTables.ApprovedBy)
                    + ". Set Drawing number prefix, Document type, Drawing title and Scale here. Each line of "
                    + RebarXTables.HeaderOf(PileTables.Settings, RebarXTables.Notes)
                    + " prints as one note under the sheet's own notes. Maximum lifted cage length is the longest cage the crane "
                    + "lifts; a blank one takes the Stock length. Cage sections. Draw a section in every cage, or one for all cages with the same steel. "
                    + "Lap sections. Add a section at laps with short spacing or a changed bar count, or at every lap. None by default. The CSL tubes run CSL tube projection above the cut-off, and the "
                    + "concrete is cast Over-casting above it. A blank CSL tube diameter, CSL tube projection, Minimum spacers per level, "
                    + "Maximum spacer level spacing, Over-casting, Position tolerance or Verticality tolerance takes the value a new project "
                    + "starts with. Units: millimetres; laps in bar diameters (d), bar projection in d or mm; 1:N for the verticality tolerance, "
                    + "typed as N: 75 for 1:75.",
                "One row for each pile type. Its " + RebarXTables.HeaderOf(PileTables.Types, PileTables.Type)
                    + " starts every bar mark, such as P1-04. A blank " + RebarXTables.HeaderOf(PileTables.Types, PileTables.Cover)
                    + " or " + RebarXTables.HeaderOf(PileTables.Types, PileTables.BottomCover) + " takes the one in Settings; a blank " + RebarXTables.HeaderOf(PileTables.Types, PileTables.PileCount)
                    + " is counted from Piles. A blank CSL tube count takes one tube per 300 mm of the Diameter, at least 4 and at most 8; "
                    + "a typed count is 0 (none) to 16. Test pile Yes marks a type whose piles are test piles. Units: millimetres.",
                Zones(PileTables.Longitudinal, "longitudinal bars", " Its Count is every bar, bundled or not; Bars per bundle is 2 or 3 where they "
                                                                   + "stand side by side in bundles, and blank for single bars. Raise lap by raises the lap "
                                                                   + "at the end of the zone, where the bar size changes, and is blank to use Settings."),
                Zones(PileTables.Spiral, "spiral"),
                Zones(PileTables.Rings, "rings"),
                "One row for each pile. Each row is one pile of its type: a type with rows here is counted from them, and one "
                    + "with none takes its " + RebarXTables.HeaderOf(PileTables.Types, PileTables.PileCount) + ". Its Platform is the "
                    + "working platform's level; a blank one, none. Its "
                    + RebarXTables.HeaderOf(PileTables.Piles, PileTables.OnKeyPlan) + " is Yes for each pile the key plan shows when Settings' "
                    + RebarXTables.HeaderOf(PileTables.Settings, PileTables.KeyPlanPiles) + " is Chosen piles. Its "
                    + RebarXTables.HeaderOf(PileTables.Piles, PileTables.Cap) + " names the pile cap it stands under, one of RebarX Pile caps'; "
                    + "a blank one, none. Units: metres.",
                "One row for each pile cap: its " + RebarXTables.HeaderOf(PileTables.Caps, PileTables.Cap) + ", which Piles names, and its "
                    + RebarXTables.HeaderOf(PileTables.Caps, PileTables.Thickness) + ", typed once for every pile under it. Units: millimetres.",
            };

            // The three tables of the sheet's blocks (#1264) are pinned by SheetPartiesTests.Descriptions_NameEveryColumn.
            Assert.Equal(expected, RebarXTables.All.Take(7).Select(t => t.Layout.Description));

            string Zones(string table, string bars, string more = "")
                => "Each zone of a type's " + bars + ", numbered from the top of the cage by its " + RebarXTables.HeaderOf(table, RebarXTables.Zone)
                   + ". It runs its " + RebarXTables.HeaderOf(table, RebarXTables.Length)
                   + " down from where the zone above it ended, the first from the top." + more + " Units: millimetres.";
        }

        /// <summary>
        /// Done item 2 of #310: the tables' names and columns come from the core's, so a test fails if they drift. Every
        /// table is one of the core's, every column carries the core's name of it, and every name the core gives a
        /// column is in a table, but From and To, which the reading derives from the lengths (R1b). The zones' No. and Length
    /// are the reading's own names, which the core never reads.
        /// </summary>
        [Fact]
        public void Every_table_and_column_is_named_from_the_cores_names()
        {
            string[] tables = { PileTables.Settings, PileTables.Types, PileTables.Longitudinal, PileTables.Spiral, PileTables.Rings, PileTables.Piles,
                                PileTables.Caps, PileTables.Parties, PileTables.Revisions, PileTables.References };
            Assert.Equal(tables, RebarXTables.All.Select(t => t.TableId));

            var used = new HashSet<string>(StringComparer.Ordinal);
            foreach (TableSchema table in RebarXTables.All)
            {
                IReadOnlyList<string> core = RebarXTables.CoreColumns(table.TableId);
                Assert.Equal(table.Columns.Select(c => c.Header), core.Select(column => RebarXTables.HeaderOf(table.TableId, column)));
                Assert.Equal(table.KeyHeaders.Count, table.KeyHeaders.Distinct().Count());
                used.UnionWith(core.Except(new[]
                {
                    RebarXTables.Zone, RebarXTables.Length, RebarXTables.LegalOwner, RebarXTables.WarningChoices, RebarXTables.NoteChoices, "PdfFiles", "CadDrawings", "CadFrame", RebarXTables.DrawnBy, RebarXTables.CheckedBy,
                    RebarXTables.ApprovedBy, RebarXTables.Notes, RebarXTables.BarSizes,
                    RebarXTables.DrawingNumberPrefix, RebarXTables.DocumentType, RebarXTables.DrawingTitle, RebarXTables.Scale,
                }));
            }

            var coreColumns = typeof(PileTables).GetFields(BindingFlags.Public | BindingFlags.Static)
                .Where(f => f.IsLiteral && f.FieldType == typeof(string))
                .Select(f => (string)f.GetRawConstantValue())
                .Except(tables)
                .Except(new[] { PileTables.From, PileTables.To })
                .OrderBy(n => n, StringComparer.Ordinal);
            Assert.Equal(coreColumns, used.OrderBy(n => n, StringComparer.Ordinal));
        }

        [Fact]
        public void A_header_is_found_from_the_cores_names_and_nothing_else()
        {
            Assert.Equal("Cage length", RebarXTables.HeaderOf(PileTables.Types, PileTables.CageLength));
            Assert.Equal("Longitudinal lap", RebarXTables.HeaderOf(PileTables.Settings, PileTables.LapLongitudinal));
            Assert.Equal("Easting", RebarXTables.HeaderOf(PileTables.Piles, PileTables.X));

            // A column of another table, a header's words and a table of nobody's are the caller's mistake.
            Assert.Throws<KeyNotFoundException>(() => RebarXTables.HeaderOf(PileTables.Types, PileTables.Pitch));
            Assert.Throws<KeyNotFoundException>(() => RebarXTables.HeaderOf(PileTables.Types, "Cage length"));
            Assert.Throws<KeyNotFoundException>(() => RebarXTables.HeaderOf("Types", PileTables.Type));
            Assert.Throws<KeyNotFoundException>(() => RebarXTables.CoreColumns("Types"));
            Assert.Null(RebarXTables.Find("Types"));
            Assert.Same(RebarXTables.PileTypes, RebarXTables.Find(PileTables.Types));
        }

        /// <summary>
        /// Each option offers one choice for each of the core's numbers of it, 0 first, so the first choice is the default
        /// (#231 issuecomment-7517656844 and issuecomment-7550283817). Which word reads as which number is the reader's
        /// test (InputReadingTests).
        /// </summary>
        [Fact]
        public void Each_option_offers_one_choice_for_each_of_the_cores_numbers()
        {
            foreach (KeyValuePair<string, Type> option in Options.All)
            {
                ColumnSpec column = RebarXTables.Settings.FindColumn(RebarXTables.HeaderOf(PileTables.Settings, option.Key));
                IEnumerable<int> numbers = Enum.GetValues(option.Value).Cast<object>().Select(Convert.ToInt32);
                Assert.Equal(Enumerable.Range(0, column.Choices.Count), numbers);
            }
        }

        [Fact]
        public void Creation_writes_the_preferences_row_with_its_laps_blank_the_projection_at_40_the_cover_at_75_and_the_embedment_at_100()
        {
            IReadOnlyDictionary<string, CellValue> row = RebarXTables.StartingSettingsRow();

            // Looked up by header in the table's column order: a dictionary promises no order of its own.
            Assert.Equal(RebarXTables.Settings.Columns.Count, row.Count);
            Assert.Equal(new[]
            {
                CellValue.FromNumber(PilePreferences.DefaultStockLength), CellValue.Empty, CellValue.Empty, CellValue.Empty,
                CellValue.FromNumber(PilePreferences.DefaultMinClearSpacing), CellValue.FromNumber(PilePreferences.DefaultCover), CellValue.FromText("Larger"),
                CellValue.FromText("At zone top"), CellValue.FromText("Pair as one bar"), CellValue.FromText("From top with bottom ring"),
                CellValue.FromText("One and a half"),
                CellValue.FromBoolean(true),              // a new project rounds as the code says (#1556, «مُعلَّمة (مُوصى به)»)
                CellValue.FromText("BS 8666:2020"),       // a new project's bar-shapes reference (#669; #1555 -7963703376)
                CellValue.FromText("Type"),               // the key plan shows the type's own piles (#736, «النوع (مُوصى به)»)
                CellValue.FromNumber(PilePreferences.DefaultProjection),     // 40 bar diameters into the cap (#788, #660)
                CellValue.FromNumber(PilePreferences.DefaultEmbedment),      // 100 mm into the cap (#1635 -7967481323)
                // The drawing sheet's values (#755, #681), all blank.
                CellValue.Empty, CellValue.Empty, CellValue.Empty, CellValue.Empty, CellValue.Empty,
                CellValue.FromText(RebarXTables.DefaultBarSizes),     // BS 4449's preferred sizes, the project's bar list (#1301)
                CellValue.FromNumber(PilePreferences.DefaultBottomCover),    // 75 mm below the cage (#1304)
                CellValue.FromText("None"),     // the bars that stop end at their zone (#1494, #1500)
                CellValue.Empty,                // no length past it
                CellValue.FromText("1.3 laps"), // a bundle's laps, EN 1992-1-1's (#1494 -7955087371, #1501)
                // #1132's: the tubes' diameter and projection, the spacers, the over-casting and the two tolerances.
                CellValue.FromNumber(50), CellValue.FromNumber(1000), CellValue.FromNumber(4), CellValue.FromNumber(2400),
                CellValue.FromNumber(1000), CellValue.FromNumber(75), CellValue.FromNumber(75),
                // The concrete, its slump, the method and the tests, blank; then the steel and the sheet's three choices.
                CellValue.Empty, CellValue.Empty, CellValue.Empty, CellValue.Empty, CellValue.FromText("B500B"),
                CellValue.FromText("TEST PILE TYPE <type>"), CellValue.FromText("Key plan piles"), CellValue.FromText("WGS 84 / UTM zone 38N"),
                CellValue.FromText("d"),
                CellValue.Empty,   // Maximum aggregate size
                CellValue.FromText("None"),  // Lap sections
                CellValue.Empty,     // the crane's limit, blank for the stock length (#1222)
                CellValue.FromText("Lap"), CellValue.FromText("From top"),     // the spiral at a joint between cages
                CellValue.FromText("ACI 318-25"),   // the code a cage is checked against (#1522)
                CellValue.FromBoolean(false), CellValue.Empty, CellValue.FromBoolean(true),
                CellValue.FromText("Contractor"),   // the title block's legal owner (#1557)
                CellValue.FromText("Beside the line"),   // the elevation's zone lengths (#2520)
                CellValue.FromText("From highest to lowest"),   // the levels where cut-offs differ (#1739)
                CellValue.FromText("Every cage"),
                CellValue.Empty,   // Warning choices
                CellValue.Empty, CellValue.Empty, CellValue.Empty, CellValue.Empty, // Title block
                CellValue.Empty,   // Note choices
                CellValue.FromText("One file"),
                CellValue.FromText("One for each pile type"),
                CellValue.FromText("In its own file"),
            }, RebarXTables.Settings.Columns.Select(c => row[c.Header]));
            Assert.Equal(12000, PilePreferences.DefaultStockLength);
            Assert.Equal(100, PilePreferences.DefaultMinClearSpacing);
            Assert.Equal(75, PilePreferences.DefaultCover);
            Assert.Equal(40, PilePreferences.DefaultProjection);
            Assert.Equal(100, PilePreferences.DefaultEmbedment);
            Assert.Equal(75, PilePreferences.DefaultBottomCover);
        }

        /// <summary>
        /// A blank lap takes the code's (#1368, the owner's ruling of 2026-12-21, which replaces answer 1 for the laps), so the
        /// read that ends the creation reports nothing on Settings: neither the platform nor the core.
        /// </summary>
        [Fact]
        public void The_read_after_creation_reports_nothing_on_Settings()
        {
            IReadOnlyDictionary<string, CellValue> start = RebarXTables.StartingSettingsRow();
            TableSnapshot read = Sheet.Read(RebarXTables.Settings, RebarXTables.Settings.Columns.Select(c => Value2(start[c.Header])).ToArray());
            PileInput input = PileInput.Read(Sheet.Workbook(read));
            IReadOnlyList<Issue> issues = PileSchedule.Build(input.Project).Issues
                                                      .Where(i => i.Cells.Any(c => c.Table == PileTables.Settings)).ToList();

            Assert.True(double.IsNaN(input.Project.Preferences.LapLongitudinal));
            Assert.Empty(read.Problems);
            Assert.Empty(issues);
        }

        private static string Describe(ColumnSpec column)
        {
            string line = column.Header + " | " + column.Type + " | " + (column.Required ? "required" : "optional") + " | " + column.Unit;
            return column.Choices.Count == 0 ? line : line + " | " + string.Join("; ", column.Choices);
        }

        /// <summary>A cell as Excel's Value2 gives it back after the value was written.</summary>
        private static object Value2(CellValue cell)
        {
            switch (cell.Kind)
            {
                case CellKind.Number: return cell.Number;
                case CellKind.Text: return cell.Text;
                case CellKind.Boolean: return cell.Boolean;
                default: return null;
            }
        }
    }
}
