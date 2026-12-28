using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using mbi.platform.editing;
using mbi.platform.projects;
using mbi.project.file;
using mbi.rebarx.pages;
using mbi.rebarx.project;
using mbi.rebarx.ui;
using mbi.window.pages;
using RebarX.Tests;
using RebarX.UI.Tests;
using Xunit;
using static RebarX.UI.Tests.Sheet;

namespace RebarX.Pages.Tests
{
    public class CageZonesTests
    {
        private static readonly TableSchema Types = RebarXTables.PileTypes, Spiral = RebarXTables.SpiralZones;
        private static readonly NumberFormatInfo Numbers = NumberFormatInfo.InvariantInfo;

        [Fact]
        public void The_first_spelling_stays_and_a_refused_read_does_not_forget_the_choice()
        {
            var types = ReadResult.Of(Read(Types, Row("P1"), Row("P2"), Row("", 800), Row("p1")));
            var cage = new CageZones(schema => types);
            Assert.Equal(new[] { "P1", "P2" }, cage.CageTypes());
            cage.ChooseCageType(" p2 ");
            var show = cage.ZonesOf(Spiral);
            var row = new Dictionary<string, CellValue> { ["Type"] = CellValue.FromText("P1") };
            Assert.False(show(row));
            Assert.True(cage.IsChosenType(CellValue.FromText(" p2 ")));
            Assert.Equal("No spiral zones for P2 yet.", cage.EmptyWords(Spiral, RebarXWords.Of(Spiral.TableId)));
            Assert.Throws<ArgumentNullException>(() => cage.ChooseCageType(null));
            Assert.Throws<ArgumentException>(() => cage.ChooseCageType("P9"));
            var saved = types;
            types = ReadResult.Fail(WriteOutcome.Busy, null);
            Assert.True(cage.KeepCageType());
            Assert.Null(cage.CageType);
            Assert.False(cage.CageHasNoType());
            types = saved;
            Assert.True(cage.KeepCageType());
            Assert.Equal("P2", cage.CageType);
            types = ReadResult.Of(Read(Types, Row("P1")));
            cage.KeepCageType();
            Assert.Equal("P1", cage.CageType);
            Assert.True(show(row));
        }

        [Fact]
        public void With_no_type_the_table_shows_every_row_and_leaves_the_numbers_to_the_user()
        {
            var types = ReadResult.Of(Read(Types, Row("P1")));
            var cage = new CageZones(schema => types);
            cage.KeepCageType();
            Assert.True(cage.Fills(Spiral));
            Assert.False(cage.Fills(Types));
            Assert.Null(cage.ZoneNumbersOf(Types));
            types = ReadResult.Of(Read(Types));
            cage.KeepCageType();
            Assert.True(cage.CageHasNoType());
            Assert.Null(cage.CageType);
            Assert.True(cage.ZonesOf(Spiral)(new Dictionary<string, CellValue> { ["Type"] = CellValue.FromText("P2") }));
            Assert.False(cage.Fills(Spiral));
            Assert.Null(cage.ZoneNumbersOf(Spiral));
            types = ReadResult.Of(Read(Types, Row("P1")));
            cage.KeepCageType();
            Assert.Equal("P1", cage.CageType);
        }

        [Fact]
        public void The_first_complete_type_is_ready_only_while_all_three_zone_tables_are_empty()
        {
            var types = Read(Types, Row("P1"), Row("P2", 900, null, 9000));
            var spiral = Read(Spiral);
            var cage = new CageZones(s => ReadResult.Of(s == Types ? types : s == Spiral ? spiral : Read(s)));
            Assert.Equal("P2", cage.TypeForItsCage());
            spiral = Read(Spiral, Row("P1", 1));
            Assert.Null(cage.TypeForItsCage());
        }

        [Fact]
        public void Settings_gives_the_list_and_the_words_for_other_sizes()
        {
            var row = RebarXTables.Settings.Columns.Select(c => c.Header == "Bar sizes" ? (object)"16, 20" : null).ToArray();
            var cage = new CageZones(schema => ReadResult.Of(Read(schema, row)));
            var list = cage.BarSizes(Spiral, Numbers);
            Assert.Equal("Bar", list.Header);
            Assert.Equal(new[] { "16", "20" }, list.Items);
            Assert.Equal("18 is not one of Settings' Bar sizes.", list.OffList("18"));
        }

        // Case 12 has P1, P2 and P3, with one spiral zone each. Go through the project's edits and the window's own
        // table session so the choice, earlier rows of a paste, deleted rows and rekeys travel as they do in a window.
        private static void Open(Action<EditService, CageZones> test)
        {
            string path = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N") + ".xlsx");
            var host = new NoHost();
            try
            {
                using (var from = typeof(CageZonesTests).Assembly.GetManifestResourceStream("Cases/12-three-types.xlsx"))
                using (var to = File.Create(path)) from.CopyTo(to);
                var product = new RebarXProduct(() => DateTimeOffset.Now, SheetFontOfWindows.Read);
                using var projects = new Projects(new[] { product }, new ProjectFiles(), TextHasher.Instance, host, host, () => DateTimeOffset.Now, TimeSpan.Zero);
                var edits = projects.OpenAsync(path).Result.Project.Edits;
                var cage = new CageZones(schema => ReadResult.Of(edits.Current.Tables[schema.TableId]));
                cage.KeepCageType();
                edits.ModelChanged += (sender, change) => cage.KeepCageType(change.Rekeyed);
                test(edits, cage);
            }
            finally { File.Delete(path); }
        }

        [Fact]
        public void A_chosen_type_follows_a_rename() => Open((edits, cage) =>
        {
            cage.ChooseCageType("P2");
            var row = edits.Current.Tables[Types.TableId].Rows.Single(r => r.Key == "P2");
            Assert.Equal(EditStatus.Written, edits.Submit(new EditBatch("Rename").Set(Types.TableId,
                new RowRef(row.Key, row.SheetRow), "Type", CellValue.FromText("P7"))).Status);
            Assert.Equal("P7", cage.CageType);
        });

        [Fact]
        public void A_refused_read_does_not_forget_the_name_the_chosen_type_was_given() => Open((edits, opened) =>
        {
            bool refused = false;
            var cage = new CageZones(schema => refused ? ReadResult.Fail(WriteOutcome.Busy, null) : ReadResult.Of(edits.Current.Tables[schema.TableId]));
            cage.ChooseCageType("P2");
            edits.ModelChanged += (sender, change) => cage.KeepCageType(change.Rekeyed);
            var row = edits.Current.Tables[Types.TableId].Rows.Single(r => r.Key == "P2");
            edits.Submit(new EditBatch("Rename").Set(Types.TableId, new RowRef(row.Key, row.SheetRow), "Type", CellValue.FromText("P7")));
            refused = true;
            cage.KeepCageType();
            Assert.Null(cage.CageType);
            refused = false;
            cage.KeepCageType();
            Assert.Equal("P7", cage.CageType);
        });

        private static TablePart Part(CageZones cage)
        {
            string chosen = cage.CageType;
            return new TablePart(Spiral).WithWords(RebarXWords.Of(Spiral.TableId))
                .WithNewRow(read => CageZones.ZoneFill(Spiral, chosen, read), "Type", "No.")
                .WithAfterDelete(cage.ZoneNumbersOf(Spiral));
        }

        private static void Zones(int last, Action<TableSession, CageZones> send, Action<IReadOnlyList<RowSnapshot>> check) => Open((edits, cage) =>
        {
            var batch = new EditBatch("Two more zones of P2");
            // The largest number is not the last row. The new number follows the largest, its place follows the last.
            foreach (int no in new[] { last, 2 })
                batch.InsertRow(Spiral.TableId, 2, new Dictionary<string, CellValue>
                {
                    ["Type"] = CellValue.FromText("P2"), ["No."] = CellValue.FromNumber(no), ["Length"] = CellValue.FromNumber(3000)
                });
            Assert.Equal(EditStatus.Written, edits.Submit(batch).Status);
            cage.ChooseCageType("P2");
            var later = new Queue<Action>();
            using var session = new TableSession(edits, Part(cage), new EditNumbers(), Numbers, later: later.Enqueue);
            send(session, cage);
            while (later.Count != 0) later.Dequeue()();
            check(edits.Current.Tables[Spiral.TableId].Rows);
        });

        [Fact]
        public void A_zone_goes_after_the_last_row_of_its_type() => Zones(4,
            (session, cage) => session.Type(1, -1, "Length", "1000"),
            rows =>
            {
                Assert.Equal(6, rows.Count);
                Assert.Equal(("P2", 5d, "P3"), (rows[4]["Type"].Text, rows[4]["No."].Number, rows[5]["Type"].Text));
            });

        [Fact]
        public void Two_zones_in_one_paste_follow_the_last_zone_of_their_type() => Zones(4,
            (session, cage) =>
            {
                // The part still belongs to P2. Both the read and the rows already sent count towards its next number.
                cage.ChooseCageType("P1");
                session.Paste(1, new[] { -1 }, new[] { "Length" }, new CopiedText("1000\n2000", null, false, false));
            },
            rows =>
            {
                Assert.Equal(new[] { 1d, 1, 4, 2, 5, 6, 1 }, rows.Select(r => r["No."].Number));
                Assert.Equal(new[] { "P2", "P2", "P3" }, rows.Skip(4).Select(r => r["Type"].Text));
            });

        [Theory]
        [InlineData(3)]
        [InlineData(4)]
        public void A_delete_closes_gaps_in_the_affected_type(int last) => Zones(last,
            (session, cage) => session.Delete(1, new[] { session.Rows[1] }),
            rows => Assert.Equal(new[] { ("P1", 1d), ("P2", 2d), ("P2", 1d), ("P3", 1d) }, rows.Select(r => (r["Type"].Text, r["No."].Number))));

        [Fact]
        public void A_row_belongs_to_the_type_of_the_part_that_began_it() => Zones(4, (session, cage) =>
        {
            cage.ChooseCageType("P1");
            session.Take(Part(cage));
            session.Draft(-1, "Length", "900");
            cage.ChooseCageType("P2");
            session.Take(Part(cage));
            session.Type(1, -1, "Length", "900");
        }, rows =>
        {
            Assert.Equal(6, rows.Count);
            Assert.Equal(("P1", 2d, 900d), (rows[1]["Type"].Text, rows[1]["No."].Number, rows[1]["Length"].Number));
        });
    }
}
