using System.Linq;
using System.Text.RegularExpressions;
using Xunit;
using mbiXaddin.Core.Entities;
using mbiXaddin.Infrastructure.Database;
using mbiXaddin.Infrastructure.Services;

namespace Core.Tests
{
    /// <summary>
    /// #702 item 1: a key that repeats in config tab 2, 4, 5 or 6 keeps its first row everywhere (the owner,
    /// 2026-12-19: «First row, everywhere»), and one Warn line per key names the key, its sheet rows and the
    /// row kept. Rows are parsed by TsvParser, so the sheet rows are the ones the owner sees.
    /// </summary>
    public class ConfigKeyRepeatsTests
    {
        private static FetchResult<SchemaRuleEntity> Rules(params string[] rows) =>
            TsvParser.Parse<SchemaRuleEntity>("ENTITY_KEY\tATTRIBUTE_KEY\tDISPLAY_HEADER\n" + string.Join("\n", rows));

        [Fact]
        public void NoRepeat_KeepsEveryRow_AndSaysNothing()
        {
            var tab = Rules("T_A\tCODE\tCode", "T_A\tNAME\tName", "T_B\tCODE\tCode");

            Assert.Empty(ConfigKeyRepeats.KeepFirst(tab));
            Assert.Equal(3, tab.Valid.Count);
        }

        [Fact]
        public void SchemaRule_RepeatedColumn_KeepsTheFirstRow_AndNamesBothSheetRows()
        {
            // Sheet rows: header 1, then 2, 3, 4. Rows 2 and 4 repeat T_A/CODE.
            var tab = Rules("T_A\tCODE\tFirst", "T_A\tNAME\tName", "T_A\tCODE\tSecond");

            var lines = ConfigKeyRepeats.KeepFirst(tab);

            var line = Assert.Single(lines);
            Assert.Equal(
                "SYS_SCHEMA_RULES: 'T_A/CODE' ENTITY_KEY + ATTRIBUTE_KEY → the key is on 2 rows: sheet rows 2, 4. " +
                "Row 2 is kept; row 4 is left out (not saved, not registered). " +
                "Fix: give each row its own ENTITY_KEY + ATTRIBUTE_KEY in the sheet (CFG_DUPLICATE_KEY)", line);
            Assert.Equal(new[] { "First", "Name" }, tab.Valid.Select(r => r.DISPLAY_HEADER).ToArray());
        }

        [Fact]
        public void KeysDifferingOnlyInCase_AreOneKey_AsTheRegistryLooksThemUp()
        {
            var tab = Rules("T_A\tCode\tFirst", "t_a\tCODE\tSecond");

            var line = Assert.Single(ConfigKeyRepeats.KeepFirst(tab));
            Assert.Contains("'T_A/Code'", line);
            Assert.Equal("First", Assert.Single(tab.Valid).DISPLAY_HEADER);
        }

        [Fact]
        public void ThreeCasingsOfOneKey_AreOneLine_WithEveryRowCounted()
        {
            var tab = Rules("T_A\tCode\t1", "t_a\tCODE\t2", "T_a\tcode\t3");

            var line = Assert.Single(ConfigKeyRepeats.KeepFirst(tab));
            Assert.Contains("the key is on 3 rows: sheet rows 2, 3, 4. Row 2 is kept; rows 3, 4 are left out", line);
            Assert.Equal("1", Assert.Single(tab.Valid).DISPLAY_HEADER);
        }

        [Fact]
        public void EachTabNamesItself_InItsLines()
        {
            Assert.StartsWith("SYS_SCHEMA_RULES: ", ConfigKeyRepeats.KeepFirst(Rules("A\tB\tx", "A\tB\ty"))[0]);
            Assert.StartsWith("SYS_DATA_MAP: ", ConfigKeyRepeats.KeepFirst(TsvParser.Parse<DataMapEntity>(
                "PROFILE_KEY\tTARGET_ATTRIBUTE_KEY\nP\tC\nP\tC"))[0]);
            Assert.StartsWith("SYS_EXPORT_VIEWS: ", ConfigKeyRepeats.KeepFirst(TsvParser.Parse<ExportViewEntity>(
                "VIEW_KEY\tENTITY_KEY\nV\tT\nV\tT"))[0]);
            Assert.StartsWith("SYS_RIBBON_CONTROLS: ", ConfigKeyRepeats.KeepFirst(TsvParser.Parse<RibbonControlEntity>(
                "ITEM_KEY\nI\nI"))[0]);
        }

        [Fact]
        public void TheCapsAreThoseOf951()
        {
            Assert.Equal(PrimaryKeyRepeatTracker.MaxKeysNamed, ConfigKeyRepeats.MaxKeysNamed);
            Assert.Equal(PrimaryKeyRepeatTracker.MaxRowsListed, ConfigKeyRepeats.MaxRowsListed);
        }

        [Fact]
        public void Exactly20RepeatedKeys_AllNamed_NoCountLine()
        {
            var rows = Enumerable.Range(1, 20).SelectMany(i => new[] { $"T_A\tC{i}\tx", $"T_A\tC{i}\ty" }).ToArray();

            var lines = ConfigKeyRepeats.KeepFirst(Rules(rows));

            Assert.Equal(20, lines.Count);
            Assert.All(lines, l => Assert.Contains(" → the key is on 2 rows", l));
        }

        [Fact]
        public void PartsAreKeptApart_ABAndC_IsNotAAndBC()
        {
            // Joined with nothing, the first pair would meet; joined with the display's '/', the second.
            var tab = Rules("AB\tC\tx", "A\tBC\ty", "A/B\tC\tx", "A\tB/C\ty");

            Assert.Empty(ConfigKeyRepeats.KeepFirst(tab));
            Assert.Equal(4, tab.Valid.Count);
        }

        [Fact]
        public void ARowWithAnEmptyKeyPart_IsNotChecked()
        {
            var tab = Rules("T_A\t\tx", "T_A\t\ty");

            Assert.Empty(ConfigKeyRepeats.KeepFirst(tab));
            Assert.Equal(2, tab.Valid.Count);
        }

        [Fact]
        public void ThreeRows_ListsTheTwoLeftOut()
        {
            var tab = Rules("T_A\tCODE\t1", "T_A\tCODE\t2", "T_A\tCODE\t3");

            var line = Assert.Single(ConfigKeyRepeats.KeepFirst(tab));
            Assert.Contains("the key is on 3 rows: sheet rows 2, 3, 4. Row 2 is kept; rows 3, 4 are left out", line);
            Assert.Single(tab.Valid);
        }

        [Fact]
        public void TenRowsListsAll_ElevenRowsCuts()
        {
            var ten = Rules(Enumerable.Range(1, 10).Select(i => $"T_A\tCODE\t{i}").ToArray());
            Assert.Contains("sheet rows 2, 3, 4, 5, 6, 7, 8, 9, 10, 11. Row 2 is kept; rows 3, 4, 5, 6, 7, 8, 9, 10, 11 are left out",
                ConfigKeyRepeats.KeepFirst(ten)[0]);

            var many = Rules(Enumerable.Range(1, 500).Select(i => $"T_A\tCODE\t{i}").ToArray());
            var line = ConfigKeyRepeats.KeepFirst(many)[0];
            Assert.Contains("sheet rows 2, 3, 4, 5, 6, 7, 8, 9, 10, 11 ... row 501 (500 in all). Row 2 is kept; the other 499 rows are left out", line);
            Assert.True(line.Length < 400, $"one line is {line.Length} characters");
            Assert.Single(many.Valid);
        }

        [Fact]
        public void ManyRepeatedKeys_NamesTheFirst20_ThenCountsTheRest()
        {
            // Key C1 is on three rows, so the rows left out (26) differ from the keys (25).
            var rows = Enumerable.Range(1, 25).SelectMany(i => new[] { $"T_A\tC{i}\tx", $"T_A\tC{i}\ty" })
                .Concat(new[] { "T_A\tC1\tz" }).ToArray();
            var tab = Rules(rows);

            var lines = ConfigKeyRepeats.KeepFirst(tab);

            Assert.Equal(21, lines.Count);
            Assert.Equal("SYS_SCHEMA_RULES: 5 more repeated key(s) not named above; 26 row(s) left out in all (CFG_DUPLICATE_KEY)", lines[20]);
            Assert.Equal(25, tab.Valid.Count);
        }

        [Fact]
        public void DataMap_ExportViews_RibbonControls_UseTheirSqliteKey()
        {
            // DATA_MAP: the same profile and target with another expression is still one key (SQLite keeps one).
            var maps = TsvParser.Parse<DataMapEntity>(
                "PROFILE_KEY\tTARGET_ATTRIBUTE_KEY\tSOURCE_EXPRESSION\nP\tCODE\tColA\nP\tCODE\tColB");
            Assert.Contains("'P/CODE' PROFILE_KEY + TARGET_ATTRIBUTE_KEY", Assert.Single(ConfigKeyRepeats.KeepFirst(maps)));
            Assert.Equal("ColA", Assert.Single(maps.Valid).SOURCE_EXPRESSION);

            // EXPORT_VIEWS: VIEW_KEY alone, though ENTITY_KEY is a [ConfigKey] too.
            var views = TsvParser.Parse<ExportViewEntity>(
                "VIEW_KEY\tENTITY_KEY\tLABEL\nV1\tT_A\tFirst\nV1\tT_B\tSecond");
            Assert.Contains("'V1' VIEW_KEY", Assert.Single(ConfigKeyRepeats.KeepFirst(views)));
            Assert.Equal("First", Assert.Single(views.Valid).LABEL);

            var ribbon = TsvParser.Parse<RibbonControlEntity>(
                "ITEM_KEY\tCONTROL_KEY\tORDER\nI1\tmnuA\t1\nI1\tmnuB\t2");
            Assert.Contains("'I1' ITEM_KEY", Assert.Single(ConfigKeyRepeats.KeepFirst(ribbon)));
            Assert.Equal("mnuA", Assert.Single(ribbon.Valid).CONTROL_KEY);
        }

        [Theory]
        [InlineData("_SYS_DEFINITIONS", "ENTITY_KEY")]
        [InlineData("_SYS_DATA_SOURCES", "SOURCE_KEY")]
        [InlineData("_SYS_SCHEMA_RULES", "ENTITY_KEY, ATTRIBUTE_KEY")]
        [InlineData("_SYS_DATA_MAP", "PROFILE_KEY, TARGET_ATTRIBUTE_KEY")]
        [InlineData("_SYS_EXPORT_VIEWS", "VIEW_KEY")]
        [InlineData("_SYS_RIBBON_CONTROLS", "ITEM_KEY")]
        public void TheKeysAreTheTablesSqlitePrimaryKeys(string table, string expected)
        {
            string ddl = SqlBuilderService.BuildTier1Setup();
            var m = Regex.Match(ddl, @"CREATE TABLE IF NOT EXISTS \[" + table + @"\] \((.*?)\n\);", RegexOptions.Singleline);
            Assert.True(m.Success, table + " not found in the DDL");
            string body = m.Groups[1].Value;
            var composite = Regex.Match(body, @"PRIMARY KEY \(([^)]*)\)");
            string pk = composite.Success
                ? composite.Groups[1].Value
                : Regex.Match(body, @"^\s*(\w+)\s+TEXT PRIMARY KEY", RegexOptions.Multiline).Groups[1].Value;
            Assert.Equal(expected, pk);

            string[] ours = table == "_SYS_DEFINITIONS" ? ConfigKeyRepeats.DefinitionsKey
                : table == "_SYS_DATA_SOURCES" ? ConfigKeyRepeats.DataSourcesKey
                : table == "_SYS_SCHEMA_RULES" ? ConfigKeyRepeats.SchemaRulesKey
                : table == "_SYS_DATA_MAP" ? ConfigKeyRepeats.DataMapKey
                : table == "_SYS_EXPORT_VIEWS" ? ConfigKeyRepeats.ExportViewsKey
                : ConfigKeyRepeats.RibbonControlsKey;
            Assert.Equal(expected, string.Join(", ", ours));
        }
    }
}
