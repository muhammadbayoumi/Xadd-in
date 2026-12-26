using System;
using System.Collections.Generic;
using System.Linq;
using mbi.platform;
using mbi.platform.drawing;
using mbi.platform.editing;
using mbi.platform.window;
using mbi.samples;
using mbi.window.pages;
using Xunit;

namespace Window.Pages.Tests
{
    /// <summary>The six kinds of page body (#1956, section 5): a closed list, each refusing what no window could draw.</summary>
    public class PageBodyTests
    {
        private static readonly TablePart Ducts = new TablePart(DuctX.Ducts), Sizes = new TablePart(DuctX.Sizes);

        [Fact]
        public void The_kinds_are_these_six_and_no_other_assembly_adds_one()
        {
            Type[] kinds = typeof(PageBody).Assembly.GetTypes().Where(t => t.IsSubclassOf(typeof(PageBody))).ToArray();

            Assert.Equal(new[] { nameof(DrawingBody), nameof(FindingsBody), nameof(RecordBody), nameof(ResultsBody), nameof(StartBody), nameof(TablesBody) },
                         kinds.Select(t => t.Name).OrderBy(n => n, StringComparer.Ordinal));
            Assert.All(kinds, kind => Assert.True(kind.IsSealed, kind.Name + " can be inherited."));
            Assert.All(typeof(PageBody).GetConstructors(System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Public),
                       made => Assert.True(made.IsAssembly, "Another assembly could add a kind of body."));
        }

        [Fact]
        public void A_page_of_tables_keeps_their_order_and_shows_each_once()
        {
            Assert.Equal(new[] { "ducts", "sizes" }, new TablesBody(Ducts, Sizes).Tables.Select(t => t.Schema.TableId));
            Assert.Throws<ArgumentException>(() => new TablesBody());
            Assert.Throws<ArgumentException>(() => new TablesBody(Ducts, null));
            Assert.Throws<ArgumentException>(() => new TablesBody(Ducts, Ducts.WithCaption("again")));
        }

        [Fact]
        public void A_record_needs_a_table_and_a_section()
        {
            var section = new RecordSection("Project", null, new[] { RecordRow.Column("Project name", null) });
            Assert.Same(section, Assert.Single(new RecordBody(Ducts, new[] { section }).Sections));
            Assert.Throws<ArgumentNullException>(() => new RecordBody(null, new[] { section }));
            Assert.Throws<ArgumentException>(() => new RecordBody(Ducts, new RecordSection[0]));
        }

        [Fact]
        public void A_drawing_shows_one_of_its_views()
        {
            var scene = new Scene(new Point2(0, 0), new Layer[0], 1, "v1");
            DrawingView one = DrawingView.Of("1", "Drawing", scene), two = DrawingView.None("2", "Sheet 2", "This type has no cage yet.");
            var body = new DrawingBody(new[] { one, two }, "2");

            Assert.Same(two, body.Shown);
            Assert.Equal("This type has no cage yet.", two.WhyNone);
            Assert.Null(two.Scene);
            Assert.Null(one.WhyNone);
            Assert.Throws<ArgumentException>(() => new DrawingBody(new[] { one, two }, "3"));
            Assert.Throws<ArgumentException>(() => new DrawingBody(new[] { one, DrawingView.Of("1", "Again", scene) }, "1"));
            Assert.Throws<ArgumentException>(() => new DrawingBody(new DrawingView[0], null));
            Assert.Throws<ArgumentException>(() => DrawingView.None("2", "Sheet 2", " "));   // nothing to draw always says why

            EntityRef pile = TableEntities.Row("piles", "P1");
            Assert.Equal(new[] { pile }, new DrawingBody(new[] { one }, "1", new[] { pile, default(EntityRef), pile }).Marked);
            Assert.Null(body.Picked);
            Assert.Empty(body.Marked);
        }

        [Fact]
        public void A_place_names_a_page_and_what_is_on_it()
        {
            Assert.Throws<ArgumentException>(() => new PagePlace(" ", TableEntities.Row("piles", "P1")));
            Assert.Throws<ArgumentException>(() => new PagePlace("piles", default(EntityRef)));
        }

        [Fact]
        public void Results_say_what_to_do_while_there_are_none_and_take_their_own_rows_only()
        {
            Assert.Null(new ResultsBody(DuctX.Losses, null, "Nothing yet.").Table);
            Assert.Throws<ArgumentException>(() => new ResultsBody(DuctX.Losses, null, ""));
            using (SampleProject project = DuctX.Sample(new Clock()))
                Assert.Throws<ArgumentException>(() => new ResultsBody(DuctX.Losses, project.Edits.Current.Tables["ducts"], "Nothing yet."));
        }

        [Fact]
        public void A_part_is_never_changed_by_what_is_made_from_it()
        {
            var plain = new TablePart(DuctX.Ducts);
            Func<IReadOnlyDictionary<string, CellValue>, bool> shows = row => true;
            TablePart full = plain.WithCaption("Ducts").WithNoRows("The table is gone.").WithWords(new TablePartWords("Add duct", "New duct", "No ducts.", rowMarks: true))
                .WithLists(new PickList("Size", new[] { "A" })).Showing(shows).WithNewRow(read => null).WithAfterDelete(deleted => null)
                .WithRefusalWords((ticket, table) => null).WithFaultsInFindings();

            Assert.Equal(("Ducts", "The table is gone.", "Add duct", true, 1), (full.Caption, full.WhyNoRows, full.Words.Add, full.Words.RowMarks, full.Lists.Count));
            Assert.Same(shows, full.Shows);
            Assert.True(full.NewRow != null && full.AfterDelete != null && full.RefusalWords != null && full.FaultsInFindings);
            Assert.True(plain.Caption == null && plain.WhyNoRows == null && plain.Words == null && plain.Lists.Count == 0 && plain.Shows == null
                        && plain.NewRow == null && plain.AfterDelete == null && plain.RefusalWords == null && !plain.FaultsInFindings);
        }

        [Fact]
        public void A_blank_list_offers_nothing_and_missing_words_are_refused()
        {
            Assert.Empty(new PickList("Size", new string[0]).Items);
            Assert.Throws<ArgumentNullException>(() => new PickList("Size", null));
            Assert.Throws<ArgumentException>(() => new TablePartWords("Add", " ", "None"));
            Assert.Throws<ArgumentException>(() => new StartBody(" "));
            Assert.Throws<ArgumentNullException>(() => new TypedRow(null, 5));
            Assert.Throws<ArgumentOutOfRangeException>(() => new TypedRow("ducts", -1));
        }
    }
}
