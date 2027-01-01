using System;
using System.Collections.Generic;
using System.Linq;
using mbi.platform;
using mbi.platform.drawing;
using mbi.platform.editing;
using mbi.platform.validation;
using mbi.platform.window;
using mbi.window.core;

namespace mbi.window.pages
{
    /// <summary>
    /// What a page or a side tab holds, as data: one of eight kinds, and no other (#1956, section 5). A window draws each kind once,
    /// for every product. The eight are <see cref="ItemListBody"/>, <see cref="TablesBody"/>, <see cref="RecordBody"/>, <see cref="DrawingBody"/>,
    /// <see cref="ResultsBody"/>, <see cref="FindingsBody"/>, <see cref="FactsBody"/> and <see cref="StartBody"/>.
    /// </summary>
    public abstract class PageData
    {
        // Only this assembly adds a kind, since every window has to draw it.
        internal PageData()
        {
        }

        internal static IReadOnlyList<T> Copy<T>(IEnumerable<T> items, string name)
        {
            if (items == null) return new T[0];
            var copy = items.ToList();
            if (copy.Any(item => item == null)) throw new ArgumentException("An item is missing.", name);
            return copy.AsReadOnly();
        }
    }

    /// <summary>Where the value of a fact stands.</summary>
    public enum FactsLook
    {
        /// <summary>At the end of the line beside its name.</summary>
        Values,
        /// <summary>As a sentence under its name.</summary>
        Words
    }

    /// <summary>A read-only tab of names and values.</summary>
    public sealed class FactsBody : PageData
    {
        /// <summary>Gives the sections in order, or words explaining why there are none.</summary>
        public FactsBody(string title, IEnumerable<FactSection> sections, string none = null, FactsLook look = FactsLook.Values)
        {
            Title = Need(title, nameof(title));
            Sections = Copy(sections, nameof(sections));
            if ((Sections.Count == 0) != (none != null))
                throw new ArgumentException("Give either sections or words for an empty tab.", nameof(sections));
            None = none == null ? null : Need(none, nameof(none));
            Look = look;
        }

        internal static string Need(string text, string name)
            => string.IsNullOrWhiteSpace(text) ? throw new ArgumentException("The words are missing.", name) : text;

        /// <summary>The heading above all the sections.</summary>
        public string Title { get; }
        /// <summary>The sections in display order.</summary>
        public IReadOnlyList<FactSection> Sections { get; }
        /// <summary>Words for an empty tab, otherwise null.</summary>
        public string None { get; }
        /// <summary>Where each value stands.</summary>
        public FactsLook Look { get; }
    }

    /// <summary>
    /// A fixed-size guide to the inputs. One scene unit is one logical pixel, x from 0 to the width and y from 0 at the foot to the
    /// height. So a line stands where it is given, whatever else the sketch leaves out. Its role gives a line its weight, as on a sheet,
    /// and a label takes its size in <see cref="SizeUnit.Device"/>.
    /// </summary>
    public sealed class GuideSketch
    {
        /// <summary>Gives the scene in its frame. Nothing is fitted, centred or zoomed.</summary>
        public GuideSketch(string caption, string says, Scene scene, int width, int height, PrintPalette print)
        {
            Caption = FactsBody.Need(caption, nameof(caption));
            Says = FactsBody.Need(says, nameof(says));
            Scene = scene ?? throw new ArgumentNullException(nameof(scene));
            Print = print ?? throw new ArgumentNullException(nameof(print));
            if (width < 1 || width > 280) throw new ArgumentOutOfRangeException(nameof(width));
            if (height < 1) throw new ArgumentOutOfRangeException(nameof(height));
            var bounds = scene.Extents;
            if (scene.VerticalExaggeration != 1 || (!bounds.IsEmpty && (bounds.MinX < 0 || bounds.MinY < 0 || bounds.MaxX > width || bounds.MaxY > height)))
                throw new ArgumentException("The scene leaves the guide's frame.", nameof(scene));
            Width = width;
            Height = height;
        }

        /// <summary>The heading above the sketch.</summary>
        public string Caption { get; }
        /// <summary>The description for a screen reader.</summary>
        public string Says { get; }
        /// <summary>The lines and labels of the guide.</summary>
        public Scene Scene { get; }
        /// <summary>The scene's print weights.</summary>
        public PrintPalette Print { get; }
        /// <summary>The width in logical pixels, at most 280.</summary>
        public int Width { get; }
        /// <summary>The height in logical pixels.</summary>
        public int Height { get; }
    }

    /// <summary>One group of sketches, facts and a note.</summary>
    public sealed class FactSection
    {
        /// <summary>Groups at least one sketch, fact or note under an optional heading.</summary>
        public FactSection(string title, IEnumerable<Fact> facts = null, bool card = false, string note = null,
                           IEnumerable<GuideSketch> sketches = null, FactsLook? look = null)
        {
            Title = title == null ? null : FactsBody.Need(title, nameof(title));
            Facts = PageData.Copy(facts, nameof(facts));
            Sketches = PageData.Copy(sketches, nameof(sketches));
            if (Facts.Count == 0 && Sketches.Count == 0 && string.IsNullOrWhiteSpace(note))
                throw new ArgumentException("A section needs a sketch, a fact or a note.");
            Look = look;
            Card = card;
            Note = note;
        }

        /// <summary>The heading, or null for none.</summary>
        public string Title { get; }
        /// <summary>The sketches above the facts, in display order.</summary>
        public IReadOnlyList<GuideSketch> Sketches { get; }
        /// <summary>Where each value stands, or null to follow the body.</summary>
        public FactsLook? Look { get; }
        /// <summary>The facts in display order.</summary>
        public IReadOnlyList<Fact> Facts { get; }
        /// <summary>Whether the section has a frame.</summary>
        public bool Card { get; }
        /// <summary>A line under the facts, or null.</summary>
        public string Note { get; }
    }

    /// <summary>One name and its value or explanation.</summary>
    public sealed class Fact
    {
        /// <summary>Gives the two texts and whether the cursor is here.</summary>
        public Fact(string name, string value, bool current = false)
        {
            Name = FactsBody.Need(name, nameof(name));
            Value = FactsBody.Need(value, nameof(value));
            Current = current;
        }

        /// <summary>What the value describes.</summary>
        public string Name { get; }
        /// <summary>The value as text.</summary>
        public string Value { get; }
        /// <summary>Whether the cursor is on this fact.</summary>
        public bool Current { get; }
    }

    /// <summary>A foldable scene above tables when its side tab is out of sight.</summary>
    public sealed class TableSketch
    {
        /// <summary>Specifies the tab, heading, accessible name and logical pixel frame.</summary>
        public TableSketch(string tab, string caption, string says, Scene scene, int width, int height, PrintPalette print,
                           IReadOnlyDictionary<EntityRef, PageSelection> links = null)
        {
            Links = links == null ? new Dictionary<EntityRef, PageSelection>() : links.ToDictionary(l => l.Key, l => l.Value);
            Tab = FactsBody.Need(tab, nameof(tab));
            Caption = FactsBody.Need(caption, nameof(caption));
            Says = FactsBody.Need(says, nameof(says));
            if (width < 1) throw new ArgumentOutOfRangeException(nameof(width));
            if (height < 1) throw new ArgumentOutOfRangeException(nameof(height));
            if (print == null) throw new ArgumentNullException(nameof(print));
            Scene = scene ?? throw new ArgumentNullException(nameof(scene));
            Width = width;
            Height = height;
            Print = print;
        }

        /// <summary>Cells to visit when their shapes are pressed.</summary>
        public IReadOnlyDictionary<EntityRef, PageSelection> Links { get; }
        /// <summary>The tab this sketch stands in for.</summary>
        public string Tab { get; }
        /// <summary>The fold button's text.</summary>
        public string Caption { get; }
        /// <summary>The accessible name of the picture.</summary>
        public string Says { get; }
        /// <summary>The picture in logical pixels.</summary>
        public Scene Scene { get; }
        /// <summary>The width in logical pixels.</summary>
        public int Width { get; }
        /// <summary>The height in logical pixels.</summary>
        public int Height { get; }
        /// <summary>The scene's print weights.</summary>
        public PrintPalette Print { get; }
    }

    /// <summary>One or more tables the user types in, in the order the page shows them.</summary>
    public sealed class TablesBody : PageData
    {
        /// <summary>Creates the body of a page of tables.</summary>
        /// <exception cref="ArgumentException">There is no table, one is null, or two are of one table.</exception>
        public TablesBody(params TablePart[] tables)
            : this(null, tables)
        {
        }

        /// <summary>Creates the body of a page of tables that show what is chosen in the row over them.</summary>
        /// <param name="choice">The row of choices, or null for none.</param>
        /// <param name="tables">The tables, in the page's order.</param>
        /// <exception cref="ArgumentException">There is no table, one is null, or two are of one table.</exception>
        public TablesBody(RowChoice choice, params TablePart[] tables)
        {
            Choice = choice;
            Tables = Copy(tables, nameof(tables));
            if (Tables.Count == 0) throw new ArgumentException("A page of tables has at least one.", nameof(tables));
            if (Tables.Select(t => t.Schema.TableId).Distinct(StringComparer.Ordinal).Count() != Tables.Count)
                throw new ArgumentException("A page shows a table once.", nameof(tables));
        }

        /// <summary>Creates a page with a sketch read alongside the current table values.</summary>
        public TablesBody(RowChoice choice, TablePart[] tables, Func<TableSketch> sketch) : this(choice, tables)
        {
            Sketch = sketch;
        }

        /// <summary>Reads the optional sketch above the tables.</summary>
        public Func<TableSketch> Sketch { get; }

        /// <summary>The row of choices over the tables, or null.</summary>
        public RowChoice Choice { get; }

        /// <summary>The tables, in the page's order.</summary>
        public IReadOnlyList<TablePart> Tables { get; }
    }

    /// <summary>A table of one row, such as a project's settings, arranged in topics.</summary>
    public sealed class RecordBody : PageData
    {
        /// <summary>Creates the body of a record.</summary>
        /// <param name="table">The table whose one row it is, with its lists and what a blank cell shows.</param>
        /// <param name="topics">The topics in display order, grouped together.</param>
        /// <param name="opening">The id of the topic shown first.</param>
        /// <param name="faultsTab">The tab a row's finding opens, or null for plain text.</param>
        /// <param name="onlyRecordTabs">Limit the docked pane to this record's Help and findings.</param>
        /// <exception cref="ArgumentNullException"><paramref name="table"/> is null.</exception>
        /// <exception cref="ArgumentException">Topics are missing, repeat an id, split a group, name an unknown column or omit the opening topic.</exception>
        public RecordBody(TablePart table, IEnumerable<RecordTopic> topics, string opening, string faultsTab = null, bool onlyRecordTabs = false)
        {
            Table = table ?? throw new ArgumentNullException(nameof(table));
            Topics = Copy(topics, nameof(topics));
            if (Topics.Count == 0) throw new ArgumentException("A record has at least one topic.", nameof(topics));
            var ids = new HashSet<string>(StringComparer.Ordinal);
            var groups = new HashSet<string>(StringComparer.Ordinal);
            string previous = null;
            foreach (RecordTopic topic in Topics)
            {
                if (!ids.Add(topic.Id)) throw new ArgumentException("Topic ids must be unique.", nameof(topics));
                if (topic.Group != previous && !groups.Add(topic.Group))
                    throw new ArgumentException("Topics of a group must be together.", nameof(topics));
                previous = topic.Group;
                foreach (RecordSetting setting in topic.Settings)
                {
                    RecordRow row = setting.Row;
                    if (!row.IsFixed) table.Need(row.Header, nameof(topics));
                    if (row.UnitHeader != null) table.Need(row.UnitHeader, nameof(topics));
                }
                if (topic.Choices != null) table.Need(topic.Choices.Header, nameof(topics));
            }
            if (!ids.Contains(opening)) throw new ArgumentException("The opening topic must be in the record.", nameof(opening));
            Opening = opening;
            FaultsTab = faultsTab;
            OnlyRecordTabs = onlyRecordTabs;
        }

        /// <summary>The table whose one row it is.</summary>
        public TablePart Table { get; }

        /// <summary>The topics in display order.</summary>
        public IReadOnlyList<RecordTopic> Topics { get; }

        /// <summary>The id of the topic shown first.</summary>
        public string Opening { get; }

        /// <summary>The id of the tab that lists the record's findings, or null.</summary>
        public string FaultsTab { get; }

        /// <summary>Whether the docked pane offers only this table's Help and findings.</summary>
        public bool OnlyRecordTabs { get; }

        /// <summary>Keep the findings available until checks succeed with nothing to review.</summary>
        public static bool ShowFindings(FindingSet set) =>
            set.ChecksFailed || set.InputFingerprint == null || set.Findings.Count > 0;
    }

    /// <summary>Drawings the user looks at and picks from: scenes, sheets, or both, each one view of the page.</summary>
    public sealed class DrawingBody : PageData
    {
        /// <summary>Creates the body of a drawing.</summary>
        /// <param name="views">The views, in the order their choices stand.</param>
        /// <param name="shown">The id of the view shown now, which has to be made (<see cref="DrawingView.IsMade"/>).</param>
        /// <param name="show">Tells the product that the user chose another view, by its id; null where there is one view.</param>
        /// <param name="choice">The row of choices over the drawing, such as the pile type drawn, or null.</param>
        /// <param name="notes">Lines over the drawing, or null for none.</param>
        /// <param name="marked">What is marked in the view, such as the shapes of the selected row, or null for nothing.</param>
        /// <param name="range">Optional selection in the main part's scene coordinates.</param>
        /// <param name="firstGroup">Group to show on the first visit.</param>
        /// <param name="mainPart">Part to measure the range and available height against. Defaults to the first.</param>
        /// <param name="picked">Where a press on a shape goes, from what the shape draws, or null where a press goes nowhere.</param>
        /// <exception cref="ArgumentException">
        /// There is no view, one is null, two have one id, none is <paramref name="shown"/>, the one shown is not made, or there are
        /// several and no <paramref name="show"/>.
        /// </exception>
        public DrawingBody(IEnumerable<DrawingView> views, string shown, Action<string> show = null, RowChoice choice = null,
                           IEnumerable<BodyNote> notes = null, IEnumerable<EntityRef> marked = null, Func<EntityRef, PagePlace> picked = null, Bounds? range = null,
                           string firstGroup = null, DrawingPart mainPart = null)
        {
            Views = Copy(views, nameof(views));
            if (Views.Count == 0) throw new ArgumentException("A drawing has at least one view.", nameof(views));
            if (Views.Select(v => v.Id).Distinct(StringComparer.Ordinal).Count() != Views.Count)
                throw new ArgumentException("Two views have one id.", nameof(views));
            Shown = Views.FirstOrDefault(v => string.Equals(v.Id, shown, StringComparison.Ordinal))
                    ?? throw new ArgumentException("No view has the id shown.", nameof(shown));
            if (!Shown.IsMade) throw new ArgumentException("The view shown is not made.", nameof(shown));
            if (Views.Count > 1 && show == null) throw new ArgumentException("Nobody hears which of the views the user chooses.", nameof(show));
            Show = show;
            Choice = choice;
            Notes = Copy(notes, nameof(notes));
            Marked = (marked ?? Enumerable.Empty<EntityRef>()).Where(e => !e.IsEmpty).Distinct().ToList().AsReadOnly();
            if (mainPart != null && !Shown.Parts.Contains(mainPart)) throw new ArgumentException("Part outside the view.", nameof(mainPart));
            MainPart = mainPart ?? Shown.Parts.FirstOrDefault();
            FirstGroup = firstGroup;
            Range = range;
            Picked = picked;
        }

        /// <summary>The views, in the order their choices stand.</summary>
        public IReadOnlyList<DrawingView> Views { get; }

        /// <summary>The view shown now, one of <see cref="Views"/>, and always one that is made.</summary>
        public DrawingView Shown { get; }

        /// <summary>
        /// Tells the product that the user chose another view, by its id. The product keeps the choice, makes the view, and raises
        /// <see cref="IProductPages.BodyChanged"/>; its export goes by the same choice. Null where there is one view.
        /// </summary>
        public Action<string> Show { get; }

        /// <summary>The row of choices over the drawing, or null.</summary>
        public RowChoice Choice { get; }

        /// <summary>Lines over the drawing, whether something is drawn or not, such as what is left out and why.</summary>
        public IReadOnlyList<BodyNote> Notes { get; }

        /// <summary>
        /// What is marked now. A body whose view holds the same scene or sheet as the one before is the same drawing: the window
        /// keeps its zoom, and draws the marks alone again. So a product keeps a scene until something it draws changes.
        /// </summary>
        public IReadOnlyList<EntityRef> Marked { get; }

        /// <summary>The group to show before the window has a place for this tab.</summary>
        public string FirstGroup { get; }

        /// <summary>The part that uses the available height and carries the range.</summary>
        public DrawingPart MainPart { get; }

        /// <summary>The range to light instead of marking shapes in the main part, in scene metres.</summary>
        public Bounds? Range { get; }

        /// <summary>
        /// Where a press on a shape goes: the place, or null where this shape goes nowhere; null itself where no shape does. Asked
        /// on a press alone, since the product may show what the place needs before it answers.
        /// </summary>
        public Func<EntityRef, PagePlace> Picked { get; }
    }

    /// <summary>A line over a drawing, and where a press on it goes, if anywhere.</summary>
    public sealed class BodyNote
    {
        /// <summary>Creates a line.</summary>
        /// <param name="text">Its words, such as "Not drawn: P3 (no cage length)".</param>
        /// <param name="goTo">Where a press on it goes, or null for words alone.</param>
        /// <exception cref="ArgumentException"><paramref name="text"/> is blank.</exception>
        public BodyNote(string text, Func<PagePlace> goTo = null)
        {
            Text = string.IsNullOrWhiteSpace(text) ? throw new ArgumentException("The words are missing.", nameof(text)) : text;
            GoTo = goTo;
        }

        /// <summary>Its words.</summary>
        public string Text { get; }

        /// <summary>Where a press on it goes, asked on the press alone; null for words alone.</summary>
        public Func<PagePlace> GoTo { get; }
    }

    /// <summary>One drawing or explanation in a view.</summary>
    public sealed class DrawingPart
    {
        /// <summary>Creates a drawing with its own caption, height and optional count of crowded names.</summary>
        public DrawingPart(string caption, Scene scene, int height, PrintPalette print, string hidden = null, AnnotationLayout layout = null,
                           string group = null, string groupTitle = null, bool secondColumn = false)
            : this(caption, group, groupTitle, secondColumn)
        {
            if (height < 0) throw new ArgumentOutOfRangeException(nameof(height));
            if (hidden != null && string.IsNullOrWhiteSpace(hidden)) throw new ArgumentException("The count is blank.", nameof(hidden));
            Scene = scene ?? throw new ArgumentNullException(nameof(scene));
            Print = print ?? throw new ArgumentNullException(nameof(print));
            Height = height;
            Hidden = hidden;
            Layout = layout;
        }

        /// <summary>Shows a drawing at its own paper proportions.</summary>
        public DrawingPart(string caption, Viewport viewport, PrintPalette print, string group = null, string groupTitle = null, bool secondColumn = false)
            : this(caption, group, groupTitle, secondColumn)
        {
            Viewport = viewport ?? throw new ArgumentNullException(nameof(viewport));
            Print = print ?? throw new ArgumentNullException(nameof(print));
        }

        /// <summary>Explains why a drawing is absent.</summary>
        public DrawingPart(string caption, string words, string group, string groupTitle, bool secondColumn = false)
            : this(caption, group, groupTitle, secondColumn)
        {
            Words = string.IsNullOrWhiteSpace(words) ? throw new ArgumentException("Missing words.", nameof(words)) : words;
            Height = 120;
        }

        private DrawingPart(string caption, string group, string groupTitle, bool secondColumn)
        {
            if (string.IsNullOrWhiteSpace(caption)) throw new ArgumentException("The caption is missing.", nameof(caption));
            if ((group != null || groupTitle != null) && (string.IsNullOrWhiteSpace(group) || string.IsNullOrWhiteSpace(groupTitle)))
                throw new ArgumentException("A group needs an id and a title.", nameof(group));
            Caption = caption;
            Group = group;
            GroupTitle = groupTitle;
            SecondColumn = secondColumn;
        }

        /// <summary>Group id for navigation, or null.</summary>
        public string Group { get; }
        /// <summary>Group button text.</summary>
        public string GroupTitle { get; }
        /// <summary>Whether this part belongs in the second column when expanded.</summary>
        public bool SecondColumn { get; }
        /// <summary>Paper to scale as a whole, if any.</summary>
        public Viewport Viewport { get; }
        /// <summary>Explanation in place of a drawing, if any.</summary>
        public string Words { get; }

        /// <summary>Optional annotation placement for this part at the current pane size.</summary>
        public AnnotationLayout Layout { get; }

        /// <summary>The drawing's name.</summary>
        public string Caption { get; }

        /// <summary>The scene to fit.</summary>
        public Scene Scene { get; }
        /// <summary>The drawing's print weights; null for words.</summary>
        public PrintPalette Print { get; }

        /// <summary>Logical pixels, or zero for all the available height.</summary>
        public int Height { get; }

        /// <summary>Words with {shown} and {all}, or null to keep every name.</summary>
        public string Hidden { get; }
    }

    /// <summary>One view holds independently scaled scenes, a sheet, or the reason there is nothing to draw.</summary>
    public sealed class DrawingView
    {
        private DrawingView(string id, string title, IReadOnlyList<DrawingPart> parts, Sheet sheet, string whyNone)
        {
            Id = Need(id, nameof(id));
            Title = Need(title, nameof(title));
            Parts = parts ?? Array.Empty<DrawingPart>();
            Sheet = sheet;
            WhyNone = whyNone;
        }

        /// <summary>A view of a scene, drawn on the pack's paper and zoomed freely.</summary>
        /// <exception cref="ArgumentNullException"><paramref name="scene"/> is null.</exception>
        public static DrawingView Of(string id, string title, Scene scene, PrintPalette print)
            => Of(id, title, new[] { new DrawingPart(title, scene, 0, print) });

        /// <summary>A view of one or more drawings, each at its own scale.</summary>
        public static DrawingView Of(string id, string title, IEnumerable<DrawingPart> parts)
        {
            var copy = PageData.Copy(parts, nameof(parts));
            if (copy.Count == 0) throw new ArgumentException("A view needs a drawing.", nameof(parts));
            return new DrawingView(id, title, copy, null, null);
        }

        /// <summary>A view of a sheet, drawn as it prints.</summary>
        /// <exception cref="ArgumentNullException"><paramref name="sheet"/> is null.</exception>
        public static DrawingView Of(string id, string title, Sheet sheet)
            => new DrawingView(id, title, null, sheet ?? throw new ArgumentNullException(nameof(sheet)), null);

        /// <summary>
        /// A view the product has not made yet, since nobody looks at it: its choice stands, and it is made once the user chooses
        /// it (<see cref="DrawingBody.Show"/>). So an edit makes the drawing on the screen, and no other.
        /// </summary>
        public static DrawingView NotMade(string id, string title) => new DrawingView(id, title, null, null, null);

        /// <summary>A view with nothing to draw, and why, in the user's words.</summary>
        /// <exception cref="ArgumentException"><paramref name="whyNone"/> is blank.</exception>
        public static DrawingView None(string id, string title, string whyNone)
            => new DrawingView(id, title, null, null, Need(whyNone, nameof(whyNone)));

        /// <summary>The view's id, unique in its drawing.</summary>
        public string Id { get; }

        /// <summary>The words of its choice, such as "Sheet 2".</summary>
        public string Title { get; }

        /// <summary>The drawings in order, empty for a sheet or a view without a scene.</summary>
        public IReadOnlyList<DrawingPart> Parts { get; }

        /// <summary>The sheet, or null.</summary>
        public Sheet Sheet { get; }

        /// <summary>Whether it holds a scene, a sheet, or the reason there is none.</summary>
        public bool IsMade => Parts.Count != 0 || Sheet != null || WhyNone != null;

        /// <summary>Why there is nothing to draw, or null where there is, and in a view not made yet.</summary>
        public string WhyNone { get; }

        private static string Need(string text, string name)
            => string.IsNullOrWhiteSpace(text) ? throw new ArgumentException("The words are missing.", name) : text;
    }

    /// <summary>The lines and tables of a calculation, in the order of its result sheet.</summary>
    public sealed class ResultsBody : PageData
    {
        /// <summary>Creates a page from the blocks of a result sheet.</summary>
        /// <exception cref="ArgumentException">A block is missing, a table name repeats or the last block has no table.</exception>
        public ResultsBody(IEnumerable<ResultBlock> blocks) : this(blocks, null)
        {
        }

        /// <summary>Creates a page from the blocks of a result sheet, with a Copy button over one of its tables.</summary>
        /// <param name="blocks">The blocks, in their order; the last one has a table.</param>
        /// <param name="copy">The name of the table whose heading gets a Copy button, which has to be one of them; null for none.</param>
        /// <exception cref="ArgumentException">
        /// A block is missing, a table name repeats, the last block has no table, or no table of the blocks is the one to copy.
        /// </exception>
        public ResultsBody(IEnumerable<ResultBlock> blocks, string copy)
        {
            Blocks = Copy(blocks, nameof(blocks));
            if (Blocks.Count == 0) throw new ArgumentException("Results need at least one block.", nameof(blocks));
            if (Blocks.Last().Table == null) throw new ArgumentException("The last block needs a table.", nameof(blocks));
            var names = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (ResultBlock block in Blocks)
                if (block.Table != null && !names.Add(block.Table.Name))
                    throw new ArgumentException("A table name repeats.", nameof(blocks));
            if (copy != null && !names.Contains(copy))
                throw new ArgumentException("No table of the results is named \"" + copy + "\".", nameof(copy));
            Copy = copy;
        }

        /// <summary>The titles, lines and tables to show, including their totals.</summary>
        public IReadOnlyList<ResultBlock> Blocks { get; }

        /// <summary>
        /// The name of the table whose heading has a Copy button, which puts the whole table on the clipboard as Ctrl+A and
        /// Ctrl+C do, or null for none. The words of the button are the window's.
        /// </summary>
        public string Copy { get; }
    }

    /// <summary>The findings of the project's checks, each with its way to the cell it is about.</summary>
    public sealed class FindingsBody : PageData
    {
        /// <summary>Creates the body of a list of findings.</summary>
        /// <param name="place">Where a finding is, in the user's words, such as "Piles · P1".</param>
        /// <param name="goTo">Where a press on a finding goes, or null for one that goes nowhere.</param>
        /// <param name="unreached">What the list says where the window could not reach that place, from how it ended.</param>
        /// <param name="options">Which rows go somewhere, the words of the list's states, and how the checks run again.</param>
        /// <param name="notice">Information that stays visible independently of a navigation error.</param>
        /// <param name="action">An explicit action label for a guided finding, or null for an ordinary row.</param>
        /// <exception cref="ArgumentNullException">An argument is null.</exception>
        public FindingsBody(Func<Finding, string> place, Func<Finding, PagePlace> goTo, Func<Finding, TableGoTo, string> unreached,
            FindingsListOptions options, Func<string> notice = null, Func<Finding, string> action = null)
        {
            Place = place ?? throw new ArgumentNullException(nameof(place));
            GoTo = goTo ?? throw new ArgumentNullException(nameof(goTo));
            Unreached = unreached ?? throw new ArgumentNullException(nameof(unreached));
            Options = options ?? throw new ArgumentNullException(nameof(options));
            Notice = notice;
            Action = action;
        }

        /// <summary>Information about the current checks that is independent of navigation.</summary>
        public Func<string> Notice { get; }

        /// <summary>The action label for a guided row. Other rows keep the ordinary presentation.</summary>
        public Func<Finding, string> Action { get; }

        /// <summary>Where a finding is, in the user's words.</summary>
        public Func<Finding, string> Place { get; }

        /// <summary>
        /// Where a press on a finding goes, or null for one that goes nowhere. Asked on a press alone; which rows go somewhere is
        /// <see cref="FindingsListOptions.CanGoTo"/>'s to say.
        /// </summary>
        public Func<Finding, PagePlace> GoTo { get; }

        /// <summary>What the list says where the window could not reach the place. Never asked for one it reached.</summary>
        public Func<Finding, TableGoTo, string> Unreached { get; }

        /// <summary>The list's words and choices.</summary>
        public FindingsListOptions Options { get; }
    }

    /// <summary>A page with nothing of its own yet: a title, what it says, and what the user can do there.</summary>
    public sealed class StartBody : PageData
    {
        /// <summary>Creates the body of a start page or an empty one.</summary>
        /// <param name="title">The page's few large words.</param>
        /// <param name="text">What it says under them, or null.</param>
        /// <param name="actions">Its buttons, the main one first, or null for none.</param>
        /// <param name="notice">A line that always stands there, such as what a file keeps, or null.</param>
        /// <exception cref="ArgumentException"><paramref name="title"/> is blank, or an action is null.</exception>
        public StartBody(string title, string text = null, IEnumerable<PageAction> actions = null, string notice = null)
        {
            if (string.IsNullOrWhiteSpace(title)) throw new ArgumentException("The words are missing.", nameof(title));
            Title = title;
            Text = text;
            Actions = Copy(actions, nameof(actions));
            Notice = notice;
        }

        /// <summary>The page's few large words.</summary>
        public string Title { get; }

        /// <summary>What it says under them, or null.</summary>
        public string Text { get; }

        /// <summary>Its buttons, the main one first.</summary>
        public IReadOnlyList<PageAction> Actions { get; }

        /// <summary>A line that always stands there, or null.</summary>
        public string Notice { get; }
    }
}
