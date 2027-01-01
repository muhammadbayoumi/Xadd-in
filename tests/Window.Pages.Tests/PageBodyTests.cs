using System;
using System.Collections.Generic;
using System.Linq;
using mbi.platform;
using mbi.platform.drawing;
using mbi.platform.editing;
using mbi.platform.validation;
using mbi.platform.window;
using mbi.samples;
using mbi.window.pages;
using Xunit;

namespace Window.Pages.Tests
{
    /// <summary>The seven kinds of page body (#1956, section 5): a closed list, each refusing what no window could draw.</summary>
    public class PageBodyTests
    {
        private static readonly TablePart Ducts = new TablePart(DuctX.Ducts), Sizes = new TablePart(DuctX.Sizes);

        [Fact]
        public void Table_sketch_keeps_its_caption_description_and_alternative_tab()
        {
            var guide = DuctX.SizeGuide();
            var sketch = new TableSketch("drawing", guide.Caption, guide.Says, guide.Scene, 480, 128, guide.Print);
            var body = new TablesBody(null, new[] { Ducts }, () => sketch);
            Assert.True(body.Sketch?.Invoke() == sketch, "The table lost its sketch");
            Assert.Equal(("drawing", guide.Caption, guide.Says), (sketch.Tab, sketch.Caption, sketch.Says));
            Assert.Null(new TablesBody(Ducts).Sketch);
            Assert.Throws<ArgumentException>(() => new TableSketch("", guide.Caption, guide.Says, guide.Scene, 480, 128, guide.Print));
        }

        [Fact]
        public void A_guide_needs_two_names_and_room_for_its_scene()
        {
            var scene = DuctX.SizeGuide().Scene;
            Assert.Throws<ArgumentException>(() => new GuideSketch(" ", "Read", scene, 240, 128, PrintPalette.Default));
            Assert.Throws<ArgumentException>(() => new GuideSketch("Size", null, scene, 240, 128, PrintPalette.Default));
            Assert.Throws<ArgumentNullException>(() => new GuideSketch("Size", "Read", scene, 280, 128, null));
            Assert.Throws<ArgumentNullException>(() => new GuideSketch("Size", "Read", null, 240, 128, PrintPalette.Default));
            Assert.Throws<ArgumentOutOfRangeException>(() => new GuideSketch("Size", "Read", scene, 281, 128, PrintPalette.Default));
            Assert.Throws<ArgumentOutOfRangeException>(() => new GuideSketch("Size", "Read", scene, 280, 0, PrintPalette.Default));
            Assert.Throws<ArgumentException>(() => new GuideSketch("Size", "Read", scene, 206, 128, PrintPalette.Default));
            Assert.Throws<ArgumentException>(() => new GuideSketch("Size", "Read", scene, 280, 105, PrintPalette.Default));
            Assert.Equal(280, new GuideSketch("Size", "Read", scene, 280, 128, PrintPalette.Default).Width);
            Scene Point(double x, double y, double up = 1) => new Scene(default, new[] { new Layer("at", "at",
                new Primitive[] { new Label(default, new Point2(x, y), "A", 9, SizeUnit.Device, LabelAlignment.Centre, 0, "drawing.structure") }, 0) }, up, "at");
            Assert.Equal(128, new GuideSketch("Size", "Read", Point(0, 0), 240, 128, PrintPalette.Default).Height);
            Assert.Throws<ArgumentException>(() => new GuideSketch("Size", "Read", Point(-1, 0), 240, 128, PrintPalette.Default));
            Assert.Throws<ArgumentException>(() => new GuideSketch("Size", "Read", Point(0, -1), 240, 128, PrintPalette.Default));
            Assert.Throws<ArgumentException>(() => new GuideSketch("Size", "Read", Point(0, 0, 2), 240, 128, PrintPalette.Default));
        }

        [Fact]
        public void A_section_can_hold_just_a_guide_or_a_note()
        {
            var guides = new[] { DuctX.SizeGuide() };
            var section = new FactSection(null, sketches: guides, look: FactsLook.Words);
            guides[0] = null;
            Assert.Equal("Duct section", Assert.Single(section.Sketches).Caption);
            Assert.Empty(section.Facts);
            Assert.Equal(FactsLook.Words, section.Look);
            var note = new FactSection(null, note: "Choose a row.");
            Assert.Empty(note.Sketches);
            Assert.Null(note.Look);
            Assert.Throws<ArgumentException>(() => new FactSection(null, sketches: guides));
            Assert.Throws<ArgumentException>(() => new FactSection(null, note: " "));
        }

        [Fact]
        public void The_kinds_are_these_eight_and_no_other_assembly_adds_one()
        {
            Type[] kinds = typeof(PageData).Assembly.GetTypes().Where(t => t.IsSubclassOf(typeof(PageData))).ToArray();

            Assert.Equal(new[] { nameof(DrawingBody), nameof(FactsBody), nameof(FindingsBody), nameof(ItemListBody), nameof(RecordBody), nameof(ResultsBody), nameof(StartBody), nameof(TablesBody) },
                         kinds.Select(t => t.Name).OrderBy(n => n, StringComparer.Ordinal));
            Assert.All(kinds, kind => Assert.True(kind.IsSealed, kind.Name + " can be inherited."));
            Assert.All(typeof(PageData).GetConstructors(System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Public),
                       made => Assert.True(made.IsAssembly, "Another assembly could add a kind of body."));
        }

        [Fact]
        public void Facts_need_names_values_and_either_sections_or_words_for_an_empty_tab()
        {
            var facts = new[] { new Fact("Type", "P1") };
            var sections = new[] { new FactSection(null, facts) };
            var body = new FactsBody("Details", sections);
            Assert.Throws<ArgumentException>(() => new Fact(" ", "P1"));
            Assert.Throws<ArgumentException>(() => new Fact("Type", " "));
            Assert.Throws<ArgumentException>(() => new Fact("Type", null));
            Assert.Throws<ArgumentException>(() => new FactSection(" ", facts));
            Assert.Throws<ArgumentException>(() => new FactSection(null, Array.Empty<Fact>()));
            Assert.Throws<ArgumentException>(() => new FactSection(null, new Fact[] { null }));
            Assert.Throws<ArgumentException>(() => new FactsBody(" ", sections));
            Assert.Throws<ArgumentException>(() => new FactsBody("Details", new FactSection[] { null }));
            Assert.Throws<ArgumentException>(() => new FactsBody("Details", Array.Empty<FactSection>()));
            Assert.Throws<ArgumentException>(() => new FactsBody("Details", null, " "));
            Assert.Throws<ArgumentException>(() => new FactsBody("Details", sections, "None"));
            facts[0] = null;
            sections[0] = null;
            Assert.Equal("P1", Assert.Single(Assert.Single(body.Sections).Facts).Value);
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
        public void A_record_opens_one_of_its_topics_and_keeps_groups_together()
        {
            RecordTopic Topic(string id, string group) => new RecordTopic(id, group, id, new[] { "circle 12 12 8" },
                new[] { new RecordSetting(RecordRow.Column("Length", null)), new RecordSetting(RecordRow.Fixed("Unit", "mm", null, null)) });
            var first = Topic("a", "Project");
            var second = Topic("b", "Project");
            var third = Topic("c", "Other");
            var topics = new[] { first, second, third };
            var body = new RecordBody(Ducts, topics, "b");
            Assert.Same(Ducts, body.Table);
            Assert.Equal(topics, body.Topics);
            Assert.Equal("b", body.Opening);
            Assert.Null(body.FaultsTab);
            Assert.Equal("checks", new RecordBody(Ducts, topics, "b", faultsTab: "checks").FaultsTab);

            Assert.Throws<ArgumentNullException>("table", () => new RecordBody(null, topics, "a"));
            Assert.Throws<ArgumentException>("topics", () => new RecordBody(Ducts, null, "a"));
            Assert.Throws<ArgumentException>("topics", () => new RecordBody(Ducts, Array.Empty<RecordTopic>(), "a"));
            Assert.Throws<ArgumentException>("topics", () => new RecordBody(Ducts, new[] { first, null }, "a"));
            Assert.Throws<ArgumentException>("topics", () => new RecordBody(Ducts, new[] { first, Topic("a", "Other") }, "a"));
            Assert.Throws<ArgumentException>("topics", () => new RecordBody(Ducts, new[] { first, third, second }, "a"));
            Assert.Throws<ArgumentException>("opening", () => new RecordBody(Ducts, topics, "missing"));
            Assert.Throws<ArgumentException>("opening", () => new RecordBody(Ducts, topics, null));
        }

        [Fact]
        public void A_record_checks_the_columns_of_rows_units_and_choices()
        {
            var icon = new[] { "circle 12 12 8" };
            RecordTopic Row(string header, string unit = null) => new RecordTopic("row", "Project", "Row", icon,
                new[] { new RecordSetting(RecordRow.Column(header, null, unitHeader: unit)) });
            RecordTopic Choices(string header) => new RecordTopic("list", "Project", "List", icon,
                new RecordChoices(header, new RecordChoiceWords("Kind", "Size", "A", "Duct", "Ducts", "Fittings"),
                    new[] { new RecordChoice("a", "Ducts", "Size", "Duct size", new[] { "A", "B" }, 0) },
                    (cell, id) => 0, (cell, id, index) => "", cell => ""));

            Assert.Equal(2, new RecordBody(Ducts, new[] { Row("Length", "Size"), Choices("Mark") }, "row").Topics.Count);
            foreach (var topic in new[] { Row("Missing"), Row("Length", "Missing"), Choices("Missing") })
                Assert.Throws<ArgumentException>("topics", () => new RecordBody(Ducts, new[] { topic }, topic.Id));
        }

        [Fact]
        public void A_group_can_mix_paper_and_an_explanation()
        {
            var scene = new Scene(default, new Layer[0], 1, "v");
            var paper = Viewport.PaperSpace("paper", scene, SheetSize.A4);
            var part = new DrawingPart("Detail", paper, PrintPalette.Default, "details", "Details", secondColumn: true);
            var words = new DrawingPart("Other", "Nothing here", "details", "Details", secondColumn: true);
            var view = DrawingView.Of("v", "View", new[] { words, part });
            var body = new DrawingBody(new[] { view }, "v", firstGroup: "details", mainPart: part);
            Assert.Same(part, body.MainPart);
            Assert.Same(paper, part.Viewport);
            Assert.Equal(body.FirstGroup, words.Group);
            Assert.Equal("Nothing here", words.Words);
            Assert.True(part.SecondColumn);
            Assert.Throws<ArgumentException>(() => new DrawingPart("Bad", scene, 20, PrintPalette.Default, group: "missingTitle"));
            Assert.Throws<ArgumentNullException>(() => new DrawingPart("Bad", paper, null));
        }

        [Fact]
        public void A_drawing_shows_one_of_its_views_and_that_one_is_made()
        {
            var scene = new Scene(new Point2(0, 0), new Layer[0], 1, "v1");
            var sheet = new Sheet(SheetSize.A4, new[] { Viewport.PaperSpace("paper", new Scene(new Point2(0, 0), new[] { SheetFrame.Build(SheetSize.A4, SheetFrame.DefaultMarginMm) }, 1, "p"), SheetSize.A4) }, PrintPalette.Default);
            DrawingView one = DrawingView.Of("1", "Drawing", scene, PrintPalette.Default), two = DrawingView.None("2", "Sheet 2", "This type has no cage yet."),
                        three = DrawingView.Of("3", "Sheet 3", sheet), later = DrawingView.NotMade("4", "Sheet 4");
            Action<string> show = id => { };
            var body = new DrawingBody(new[] { one, two, three, later }, "2", show);

            Assert.Same(two, body.Shown);
            Assert.Same(show, body.Show);
            Assert.Equal(("This type has no cage yet.", 0, null, true), (two.WhyNone, two.Parts.Count, two.Sheet, two.IsMade));
            Assert.True(ReferenceEquals(sheet, three.Sheet) && three.Parts.Count == 0 && three.WhyNone == null && three.IsMade);
            Assert.True(ReferenceEquals(scene, Assert.Single(one.Parts).Scene) && one.Sheet == null && one.WhyNone == null);
            Assert.False(later.IsMade);
            Assert.Equal(("Drawing", 0, (string)null), (one.Parts[0].Caption, one.Parts[0].Height, one.Parts[0].Hidden));
            Assert.Throws<ArgumentException>(() => DrawingView.Of("1", "Plan", Array.Empty<DrawingPart>()));
            Assert.Throws<ArgumentException>(() => DrawingView.Of("1", "Plan", new DrawingPart[] { null }));
            Assert.Throws<ArgumentException>(() => new DrawingPart(" ", scene, 0, PrintPalette.Default));
            Assert.Throws<ArgumentNullException>(() => new DrawingPart("Plan", scene, 0, null));
            Assert.Throws<ArgumentNullException>(() => new DrawingPart("Plan", null, 0, PrintPalette.Default));
            Assert.Throws<ArgumentOutOfRangeException>(() => new DrawingPart("Plan", scene, -1, PrintPalette.Default));
            Assert.Throws<ArgumentException>(() => new DrawingPart("Plan", scene, 0, PrintPalette.Default, " "));
            Assert.Throws<ArgumentException>(() => new DrawingBody(new[] { one, two }, "3", show));
            Assert.Throws<ArgumentException>(() => new DrawingBody(new[] { one, later }, "4", show));   // it would show nothing, and not say why
            Assert.Throws<ArgumentException>(() => new DrawingBody(new[] { one, two }, "1"));           // a choice that nobody hears
            Assert.Throws<ArgumentException>(() => new DrawingBody(new[] { one, DrawingView.Of("1", "Again", scene, PrintPalette.Default) }, "1", show));
            Assert.Throws<ArgumentException>(() => new DrawingBody(new DrawingView[0], null));
            Assert.Throws<ArgumentException>(() => DrawingView.None("2", "Sheet 2", " "));

            EntityRef pile = TableEntities.Row("piles", "P1");
            var single = new DrawingBody(new[] { one }, "1", marked: new[] { pile, default(EntityRef), pile });
            Assert.Equal(new[] { pile }, single.Marked);
            Assert.True(single.Picked == null && single.Show == null && single.Choice == null && single.Notes.Count == 0);
        }

        [Fact]
        public void A_place_names_a_page_and_what_is_on_it()
        {
            EntityRef pile = TableEntities.Row("piles", "P1");
            var finding = new Finding("X-1", Severity.Warning, "x", null, null, new[] { pile }, null, null);
            PagePlace page = PagePlace.Of("cage"), row = PagePlace.Of("piles", pile), added = PagePlace.NewRow("piles", "piles"), issue = PagePlace.Of("issues", finding);

            Assert.True(page.PageOrTabId == "cage" && page.Entity.IsEmpty && page.NewRowOf == null && page.Finding == null);
            Assert.True(row.Entity.Equals(pile) && row.NewRowOf == null && added.NewRowOf == "piles" && added.Entity.IsEmpty);
            Assert.Same(finding, issue.Finding);
            Assert.Throws<ArgumentException>(() => PagePlace.Of(" "));
            Assert.Throws<ArgumentException>(() => PagePlace.Of("piles", default(EntityRef)));
            Assert.Throws<ArgumentException>(() => PagePlace.NewRow("piles", ""));
            Assert.Throws<ArgumentNullException>(() => PagePlace.Of("issues", (Finding)null));
        }

        [Fact]
        public void A_row_of_choices_has_one_chosen_and_somebody_who_hears_the_next()
        {
            ChoiceRowItem p1 = new ChoiceRowItem("P1"), p2 = new ChoiceRowItem("P2", "It has no cage length.");
            Action<string> choose = type => { };
            var choice = new RowChoice("Pile type", new[] { p1, p2 }, "P2", choose, new[] { new ChoiceRowRun("P2") });

            Assert.Equal(("Pile type", "P2", 2, 1), (choice.Label, choice.Chosen, choice.Items.Count, choice.Line.Count));
            Assert.Same(choice, new TablesBody(choice, Ducts).Choice);
            Assert.Null(new TablesBody(Ducts).Choice);
            Assert.Throws<ArgumentException>(() => new RowChoice("Pile type", new[] { p1, p2 }, "P3", choose));
            Assert.Throws<ArgumentException>(() => new RowChoice("Pile type", new[] { p1, new ChoiceRowItem("P1") }, "P1", choose));
            Assert.Throws<ArgumentException>(() => new RowChoice("Pile type", new ChoiceRowItem[0], null, choose));
            Assert.Throws<ArgumentNullException>(() => new RowChoice("Pile type", new[] { p1 }, "P1", null));
        }

        [Fact]
        public void Results_refuse_incomplete_or_repeated_blocks()
        {
            var table = new ResultTable("DuctSchedule", new[] { new ResultColumn("Mark", ResultColumnKind.Text) }, Array.Empty<CellValue[]>());
            var schedule = new ResultBlock("Schedule", table: table);
            Assert.Throws<ArgumentException>(() => new ResultsBody(Array.Empty<ResultBlock>()));
            Assert.Throws<ArgumentException>(() => new ResultsBody(new[] { null, schedule }));
            Assert.Throws<ArgumentException>(() => new ResultsBody(new[] { schedule, new ResultBlock("End", new[] { "Done" }) }));
            Assert.Throws<ArgumentException>(() => new ResultsBody(new[] { schedule, new ResultBlock("Again", table: table) }));
        }

        [Fact]
        public void A_part_is_never_changed_by_what_is_made_from_it()
        {
            var plain = new TablePart(DuctX.Ducts);
            Func<IReadOnlyDictionary<string, CellValue>, bool> shows = row => true;
            var volume = new DerivedColumn("Volume", "Length", rows => null);
            var usual = new BlankFallback("Length", row => CellValue.FromNumber(1), "The usual length.");
            TablePart full = plain.WithCaption("Ducts").WithNoRows("The table is gone.").WithWords(new TablePartWords("Add duct", "New duct", "No ducts.", rowMarks: true))
                .WithDerived(new[] { volume }).WithFallbacks(new[] { usual }).WithLists(new PickList("Size", new[] { "A" })).Showing(shows)
                .WithNewRow(read => null, "Mark").WithAfterDelete(deleted => null).WithRefusalWords((ticket, table) => null).WithFaultsInFindings().WithAddCopyingLast()
                .WithCaption("Ducts");   // every one of them survives one more change

            Assert.Equal(("Ducts", "The table is gone.", "Add duct", true, 1), (full.Caption, full.WhyNoRows, full.Words.Add, full.Words.RowMarks, full.Lists.Count));
            Assert.Same(volume, Assert.Single(full.Derived));
            Assert.Same(usual, Assert.Single(full.Fallbacks));
            Assert.Equal(new[] { "Mark" }, full.Filled);
            Assert.Same(shows, full.Shows);
            Assert.True(full.NewRow != null && full.AfterDelete != null && full.RefusalWords != null && full.FaultsInFindings && full.AddCopiesLast);
            Assert.True(plain.Caption == null && plain.WhyNoRows == null && plain.Words == null && plain.Lists.Count == 0 && plain.Shows == null
                        && plain.Derived.Count == 0 && plain.Fallbacks.Count == 0 && plain.Filled.Count == 0
                        && plain.NewRow == null && plain.AfterDelete == null && plain.RefusalWords == null && !plain.FaultsInFindings && !plain.AddCopiesLast);
        }

        [Fact]
        public void An_added_row_starts_with_the_last_ones_values_but_its_key()
        {
            TablePart copies = new TablePart(DuctX.Ducts).WithAddCopyingLast();
            Dictionary<string, CellValue> Last(CellValue length) => new Dictionary<string, CellValue>
            {
                ["Mark"] = CellValue.FromText("D-02"), ["Size"] = CellValue.FromText("A"), ["Length"] = length,
            };

            IReadOnlyDictionary<string, CellValue> added = copies.AddedRow(Last(CellValue.FromNumber(4200)));
            Assert.Equal(new[] { ("Length", CellValue.FromNumber(4200)), ("Size", CellValue.FromText("A")) }, added.OrderBy(v => v.Key).Select(v => (v.Key, v.Value)));
            Assert.Equal(new[] { "Size" }, copies.AddedRow(Last(CellValue.FromError(2042))).Keys);
            Assert.Equal(new[] { "Size" }, copies.AddedRow(Last(CellValue.Empty)).Keys);
            Assert.Empty(copies.AddedRow(null));
            Assert.Empty(new TablePart(DuctX.Ducts).AddedRow(Last(CellValue.FromNumber(4200))));
        }

        [Fact]
        public void A_column_the_table_does_not_have_is_refused_as_the_part_is_made()
        {
            Assert.Throws<ArgumentException>(() => Ducts.WithLists(new PickList("Sise", new[] { "A" })));
            Assert.Throws<ArgumentException>(() => Ducts.WithLists(new PickList("Size", new[] { "A" }), new PickList(" size ", new[] { "B" })));
            Assert.Throws<ArgumentException>(() => Ducts.WithNewRow(read => null, "Number"));
            Assert.Throws<ArgumentException>(() => Ducts.WithDerived(new[] { new DerivedColumn("Volume", "Lenght", rows => null) }));
            // A window finds a column by its header, so no two have one.
            Assert.Throws<ArgumentException>(() => Ducts.WithDerived(new[] { new DerivedColumn(" length ", "Length", rows => null) }));
            Assert.Throws<ArgumentException>(() => Ducts.WithDerived(new[] { new DerivedColumn("Volume", "Length", rows => null), new DerivedColumn("volume", "Mark", rows => null) }));
            // Named as the table names it, however it was typed.
            Assert.Equal(new[] { "Mark" }, Ducts.WithNewRow(read => null, " mark ").Filled);
            Assert.Throws<ArgumentException>(() => Ducts.WithFallbacks(new[] { new BlankFallback("Lenght", row => CellValue.Empty, "x") }));
        }

        [Fact]
        public void A_blank_list_offers_nothing_and_missing_words_are_refused()
        {
            Assert.Empty(new PickList("Size", new string[0]).Items);
            Assert.Equal("C is off the list.", new PickList("Size", new[] { "A" }, v => v + " is off the list.").OffList("C"));
            var start = new StartBody("Start", "Type.", null, "It keeps its own tables only.");
            Assert.Equal(("Start", "Type.", "It keeps its own tables only.", 0), (start.Title, start.Text, start.Notice, start.Actions.Count));
            Assert.Throws<ArgumentException>(() => new BodyNote(" "));
            Assert.Throws<ArgumentNullException>(() => new PickList("Size", null));
            Assert.Throws<ArgumentException>(() => new TablePartWords("Add", " ", "None"));
            Assert.Throws<ArgumentException>(() => new StartBody(" "));
            Assert.Throws<ArgumentNullException>(() => new TypedRow(null, 5));
            Assert.Throws<ArgumentOutOfRangeException>(() => new TypedRow("ducts", -1));
        }
    }
}
