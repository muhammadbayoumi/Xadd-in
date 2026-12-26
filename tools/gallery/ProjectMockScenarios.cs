using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;
using mbi.platform.editing;
using mbi.platform.hosting;
using mbi.platform.window;
using mbi.rebarx.ui;
using mbi.window.core;
using mbiXaddin.PlatformBridge;
using Oxygen.Tokens;

namespace mbi.gallery
{
    // MOCK, never merged: the screens of the project-file study, drawn in RebarX's shipped window. One scenario a size, as the
    // host's way to Excel folds into the page's menu where the top row has no room for it.
    public static class ProjectMockScenarios
    {
        public const string Surface = "ProjectFile";
        private static readonly ScenarioSize Wide = ScenarioSize.Logical(1100, 640);
        private static readonly ScenarioSize Small = ScenarioSize.Logical(WindowSizes.MinimumWidth, WindowSizes.MinimumHeight);

        public static IEnumerable<Scenario> All()
        {
            foreach (var pack in new[] { ("clay-light", PackRegistry.ClayLight), ("clay-dark", PackRegistry.ClayDark) })
            {
                WindowTheme theme = WindowTheme.From(pack.Item2);
                foreach (ScenarioSize size in new[] { Wide, Small })
                {
                    bool wide = size == Wide;
                    string n = pack.Item1 + "-";
                    string w = wide ? "" : "-small";
                    yield return Start(n + "01-start" + w, theme, size, excel: true, menu: false);
                    yield return Start(n + "02-start-open" + w, theme, size, excel: true, menu: true);
                    yield return Start(n + "03-start-cad" + w, theme, size, excel: false, menu: false);
                    yield return Project(n + "04-new" + w, theme, size, new State { Name = "Project 1", New = true, Status = "Not saved yet", Dirty = true });
                    yield return Project(n + "05-unsaved" + w, theme, size, new State { Status = "Unsaved changes", Dirty = true });
                    yield return Project(n + "06-saved" + w, theme, size, new State { Status = "Saved 10:42" });
                    yield return Project(n + "07-more" + w, theme, size, new State { Status = "Unsaved changes", Dirty = true, Menu = WindowButtons.MoreId });
                    yield return Project(n + "08-blocked" + w, theme, size, new State { Status = "Unsaved changes", Dirty = true,
                        Banner = new PageBanner("mock.blocked", "Tower A.xlsx is open in Excel. Close it there to save here.", BannerKind.Warning,
                            new[] { ProjectMock.Do("mock.retry", "Save again"), ProjectMock.Do("mock.copy", "Save as\u2026") }) });
                    yield return Project(n + "09-back" + w, theme, size, new State { Status = "Unsaved changes", Dirty = true,
                        Banner = new PageBanner("mock.back", "Read from Excel: 12 values changed in Piles.") });
                    yield return Project(n + "10-back-both" + w, theme, size, new State { Status = "Unsaved changes", Dirty = true,
                        Banner = new PageBanner("mock.both", "P2, Diameter: 900 from Excel replaced 1000 typed here.", BannerKind.Warning,
                            new[] { ProjectMock.Do("mock.mine", "Use 1000") }) });
                    yield return Project(n + "11-back-open" + w, theme, size, new State { Status = "Saved 10:58", Cad = true,
                        Banner = new PageBanner("mock.open", "Tower A.xlsx is still open in Excel. Only its last save is read.", BannerKind.Info,
                            new[] { ProjectMock.Do("mock.again", "Read again") }) });
                    yield return Project(n + "12-three" + w, theme, size, new State { Status = "Unsaved changes", Dirty = true, Others = 2 });
                    yield return Project(n + "13-close-one" + w, theme, size, new State { Status = "Unsaved changes", Dirty = true,
                        Card = new[] { "Save the changes to Tower A?", "If you don\u2019t save them, they are lost.", "Save", "Don\u2019t save" } });
                    yield return Project(n + "14-close-two" + w, theme, size, new State { Status = "Unsaved changes", Dirty = true, Others = 2,
                        Card = new[] { "Save the changes to 2 projects?", "Tower A and Ramp have changes that are not saved. Ramp has no file yet, so you name it next. If you don\u2019t save them, they are lost.", "Save both", "Don\u2019t save" } });
                    yield return Project(n + "16-recovered" + w, theme, size, new State { Status = "Unsaved changes", Dirty = true,
                        Banner = new PageBanner("mock.recovered", "Tower A has unsaved changes from 10:42.", BannerKind.Warning,
                            new[] { ProjectMock.Do("mock.keep", "Save"), ProjectMock.Do("mock.drop", "Discard\u2026") }) });
                    yield return Project(n + "17-newer" + w, theme, size, new State { Status = "Read-only", ReadOnly = true,
                        Banner = new PageBanner("mock.newer", "A newer version saved this file, so it is read-only here. Update the add-in to change it.", BannerKind.StopsWork) });
                    yield return Projects(n + "18-projects" + w, theme, size, null);
                    yield return Projects(n + "19-not-a-project" + w, theme, size,
                        new PageBanner("mock.none", "Budget.xlsx holds no RebarX tables, so there is no project to open in it.", BannerKind.Warning));
                    // The made-up product in Revit, where no Excel is installed: its own page action, and no way to Excel.
                    yield return Duct(n + "20-other-product" + w, theme, size);
                    yield return Project(n + "21-many-both" + w, theme, size, new State { Status = "Unsaved changes", Dirty = true,
                        Banner = new PageBanner("mock.many", "5 values from Excel replaced values typed here: P2, Diameter; P2, Cover; P3, Diameter and 2 more.", BannerKind.Warning,
                            new[] { ProjectMock.Do("mock.typed", "Use the typed values") }) });
                    yield return Project(n + "22-same-names" + w, theme, size, new State { Name = "Tower A (Zone 2)", Status = "Unsaved changes", Dirty = true, Others = 2,
                        Names = new[] { "Northern interchange, ramp C, west approach", "Tower A (Zone 1)" } });
                    yield return Project(n + "23-renamed" + w, theme, size, new State { Status = "Unsaved changes", Dirty = true, Renamed = true,
                        Banner = new PageBanner("mock.renamed", "Excel has no P2 any more, and a new P9 with P2\u2019s old values. You changed P2 here, so both are kept. Both can count in the bar schedule.", BannerKind.Warning,
                            new[] { ProjectMock.Do("mock.keepboth", "Keep both"), ProjectMock.Do("mock.isrenamed", "P9 is P2 renamed") }) });
                }
            }
        }

        private sealed class State
        {
            public string Name = "Tower A", Status, Menu;
            public bool New, Dirty, Cad, ReadOnly, Removes, Renamed;
            public int Others;
            public PageBanner Banner;
            public string[] Card, Names;
        }

        private static ButtonAction Host(string id) => id == WindowButtons.NewId || id == WindowButtons.ProjectsId ? new ButtonAction((Action)(() => { })) : null;

        private static Form Opened(WindowTheme theme, string project, string button, Func<Form> open)
        {
            TopRow.MockProject = project;
            TopRow.MockExcel = button;
            try { return open(); }
            finally { TopRow.MockProject = null; TopRow.MockExcel = null; }
        }

        private static PageChoice OpenChoice(bool excel) => !excel ? null : new PageChoice("mock.open", "Open", null, new[]
        {
            ProjectMock.Do("mock.open.file", "Project file\u2026"),
            ProjectMock.Do("mock.open.book1", "Piles.xlsx, open in Excel"),
            ProjectMock.Do("mock.open.book2", "Bridge piers.xlsx, open in Excel"),
            ProjectMock.Do("mock.open.all", "Both workbooks open in Excel"),
        });

        private static Scenario Start(string state, WindowTheme theme, ScenarioSize size, bool excel, bool menu)
        {
            return new Scenario(Surface, state, new[] { size }, ShowMode.Modeless, () => Opened(theme, null, null, () =>
            {
                var page = new WindowPage(ProjectMock.ProjectsPage, "Projects",
                    emptyText: "Start or open a project",
                    emptyDetail: "Each project is saved as one .xlsx file. Anything else you add to that file is not kept.",
                    emptyAction: ProjectMock.Do("mock.new", "New project", primary: true),
                    emptyChoice: excel ? OpenChoice(true) : new PageChoice("mock.open", "Open\u2026", null, new[] { ProjectMock.Do("mock.open.file", "Project file\u2026") }));
                var content = new WindowContent(new[] { new PageGroup("host.projects", "Projects", PageGroupKind.Tools, new[] { new PageElement("start", "Start", new[] { page }) }) });
                return RebarXScenarios.MockOpen(theme, view => new ProjectMock(null, content), "RebarX", Host);
            }), form => form.Visible, OneMarker, form => { if (menu) Press(form, "C1.choice"); });
        }

        private static IEnumerable<Marker> OneMarker(Form f) => new Marker[0];

        private static void Press(Form form, string name)
        {
            foreach (Control c in Descendants(form))
                if (c.Name == name) { var b = (Button)c; form.Shown += (s, e) => form.BeginInvoke((Action)b.PerformClick); return; }
            throw new InvalidOperationException("No " + name);
        }

        private static IEnumerable<Control> Descendants(Control parent) => parent.Controls.Cast<Control>().SelectMany(c => new[] { c }.Concat(Descendants(c)));

        private static Scenario Project(string state, WindowTheme theme, ScenarioSize size, State s)
        {
            var opened = new ContextMenuStrip[1];
            var card = new Form[2];
            bool wide = size == Wide;
            return new Scenario(Surface, state, new[] { size }, ShowMode.Modeless,
                () => Opened(theme, s.Name, wide ? "Open in Excel" : null, () => RebarXScenarios.MockProject(theme, s.New, s.ReadOnly, Host, inner => Wrap(inner, s, wide), s.Renamed)),
                form => form.Visible && (s.Menu == null || (opened[0] != null && opened[0].Visible)) && (s.Card == null || (card[1] != null && card[1].Visible)),
                OneMarker,
                form =>
                {
                    opened[0] = null; card[0] = card[1] = null;
                    RebarXScenarios.MockPick(form, RebarXContent.PileTypesPage);
                    foreach (TreeNode n in Descendants(form).OfType<TreeView>().First().Nodes) if (n.Name.StartsWith("fold.")) n.Collapse();
                    if (s.Menu != null) form.Shown += (x, e) => form.BeginInvoke((Action)(() => opened[0] = ((WindowView)form.Tag).ShowMenu(s.Menu, stayOpen: true)));
                    if (s.Card != null) form.Shown += (x, e) => form.BeginInvoke((Action)(() => Ask(form, theme, s.Card, card, s.Removes)));
                });
        }

        // The window's own card, as AlertCard.AskOver places it over the dimmed window, with its second answer.
        private static void Ask(Form form, WindowTheme theme, string[] words, Form[] kept, bool removes)
        {
            Rectangle client = form.RectangleToScreen(form.ClientRectangle);
            var dim = new Form { FormBorderStyle = FormBorderStyle.None, ShowInTaskbar = false, StartPosition = FormStartPosition.Manual, Bounds = client, BackColor = Color.Black, Opacity = 0.4, Owner = form };
            var card = new AlertCard(theme, ((ShellWindow)form).Dpi, words[0], words[1], words[2], removes ? ButtonEmphasis.Destructive : ButtonEmphasis.Primary, words[3], NativeWindowFrameApi.Instance, client.Height);
            dim.Show();
            dim.Bounds = client;
            card.Location = new Point(client.Left + (client.Width - card.Width) / 2, client.Top + (client.Height - card.Height) / 2);
            card.Show(dim);
            kept[0] = dim; kept[1] = card;
            form.FormClosed += (s, e) => { card.Dispose(); dim.Dispose(); };
        }

        private static ProjectMock Wrap(RebarXContent inner, State s, bool wide)
        {
            PageGroup made = inner.Content.Groups[0];
            WindowPage Copy(WindowPage p)
            {
                var actions = new List<PageAction>();
                var save = ProjectMock.Do("mock.save", "Save", on: s.Dirty, primary: true);
                if (wide) actions.Add(save);
                else actions.Add(ProjectMock.Do("mock.save", "Save", on: s.Dirty));
                if (!wide) actions.Add(ProjectMock.Do("mock.excel", "Open in Excel"));
                actions.Add(ProjectMock.Do("mock.saveas", "Save as\u2026"));
                actions.Add(ProjectMock.Do("mock.close", "Close project"));
                var page = new WindowPage(p.Id, p.Title, actions, p.OpensWithTab, p.EmptyText, p.EmptyAction, p.EmptyChoice, p.Section, p.EmptyDetail, p.Export) { Count = p.Count };
                if (s.Banner != null) page.Show(s.Banner);
                return page;
            }
            var groups = new List<PageGroup>();
            string[] names = s.Names ?? new[] { "Bridge piers", "Ramp" };
            for (int i = 0; i < s.Others; i++)
            {
                string id = "fold.p" + (i + 2);
                groups.Add(new PageGroup(id, names[i], PageGroupKind.Module, new[] { new PageElement(id + "-e", "Piles", new[] { new WindowPage(id + "-types", "Pile types") }) }, made.Glyph));
            }
            groups.Add(new PageGroup("tower-a", s.Name, PageGroupKind.Module, made.Elements.Select(e => new PageElement(e.Id, e.Title, e.Pages.Select(Copy).ToArray())), made.Glyph));
            var items = new List<StatusItem>
            {
                s.Dirty ? new StatusItem("mock.state", (wide ? "" : s.Name + " \u00b7 ") + s.Status, StatusTone.Warning, action: new ButtonAction((Action)(() => { }))) : new StatusItem("mock.state", (wide ? "" : s.Name + " \u00b7 ") + s.Status),
            };
            // Save calculates first, so a saved project and an opened one never say that the inputs changed.
            items.AddRange(s.Dirty ? inner.Content.StatusItems : new[] { new StatusItem("mock.calc", "Calculated") });
            return new ProjectMock(inner, new WindowContent(groups, inner.Content.Tabs, items));
        }

        // The Projects page with projects open: the shipped table view over the host's own list.
        private static Scenario Projects(string state, WindowTheme theme, ScenarioSize size, PageBanner banner) =>
            new Scenario(Surface, state, new[] { size }, ShowMode.Modeless, () => Opened(theme, null, null, () =>
            {
                var schema = new TableSchema("host-projects", "Host_Projects", new[] { "Project" }, new[]
                {
                    new ColumnSpec("Project", ColumnType.Text, true, width: 18), new ColumnSpec("Product", ColumnType.Text, false, width: 12),
                    new ColumnSpec("File", ColumnType.Text, false, width: 44), new ColumnSpec("State", ColumnType.Text, false, width: 22),
                }, new TableSheetLayout("Projects", "Projects", "The projects open in this window."));
                CellValue T(string v) => CellValue.FromText(v);
                var rows = new[]
                {
                    new[] { T("Bridge piers"), T("RebarX"), T(@"D:\Jobs\Bridge\Bridge piers.xlsx"), T("Saved 09:15") },
                    new[] { T("Ramp"), T("RebarX"), CellValue.Empty, T("Not saved yet") },
                    new[] { T("Tower A"), T("RebarX"), T(@"D:\Jobs\Tower\Tower A.xlsx"), T("Unsaved changes") },
                };
                var page = new WindowPage(ProjectMock.ProjectsPage, "Projects", new[] { ProjectMock.Do("mock.open.file", "Open  \u25BE", primary: true) });
                if (banner != null) page.Show(banner);
                PageGroup Other(string id, string name) => new PageGroup("fold." + id, name, PageGroupKind.Module, new[] { new PageElement(id + "-e", "Piles", new[] { new WindowPage(id + "-types", "Pile types") }) }, "rebarx");
                var content = new WindowContent(new[]
                {
                    new PageGroup("host.projects", "Projects", PageGroupKind.Tools, new[] { new PageElement("start", "Start", new[] { page }) }),
                    Other("a", "Bridge piers"), Other("b", "Ramp"), Other("c", "Tower A"),
                });
                return RebarXScenarios.MockOpen(theme, view => new ProjectMock(null, content, () =>
                {
                    TableView table = view.CreateTable(schema);
                    table.SetAdd("New project");
                    table.Bind(TableEditorSamples.Read(schema, rows));
                    return table;
                }), "RebarX", Host);
            }), form => form.Visible, OneMarker, null);

        private static Scenario Duct(string state, WindowTheme theme, ScenarioSize size) =>
            new Scenario(Surface, state, new[] { size }, ShowMode.Modeless, () => Opened(theme, "Level 3 ducts", size == Wide ? "Save" : null, () =>
            {
                var schema = new TableSchema("ductx-ducts", "DuctX_Ducts", new[] { "Mark" }, new[]
                {
                    new ColumnSpec("Mark", ColumnType.Text, true), new ColumnSpec("Width", ColumnType.Number, true, "mm"), new ColumnSpec("Height", ColumnType.Number, true, "mm"),
                    new ColumnSpec("Length", ColumnType.Number, true, "mm"), new ColumnSpec("Air flow", ColumnType.Number, false, "L/s"),
                }, new TableSheetLayout("Ducts", "Ducts", "The ducts of the project."));
                CellValue N(double v) => CellValue.FromNumber(v);
                var rows = new[]
                {
                    new[] { CellValue.FromText("D-01"), N(600), N(300), N(4200), N(850) },
                    new[] { CellValue.FromText("D-02"), N(400), N(250), N(3100), N(420) },
                };
                var ducts = new WindowPage("ducts", "Ducts", size == Wide ? new[] { ProjectMock.Do("mock.model", "Read from the model", primary: true), ProjectMock.Do("mock.saveas", "Save as\u2026"), ProjectMock.Do("mock.close", "Close project") }
                    : new[] { ProjectMock.Do("mock.save", "Save"), ProjectMock.Do("mock.model", "Read from the model", primary: true), ProjectMock.Do("mock.close", "Close project") }, section: "Input") { Count = 2 };
                var content = new WindowContent(new[]
                {
                    new PageGroup("ductx", "Level 3 ducts", PageGroupKind.Module, new[] { new PageElement("d", "Ducts", new[] { ducts, new WindowPage("sizes", "Duct sizes", section: "Input"), new WindowPage("pressure", "Pressure loss", section: "Output") }) }),
                }, statusItems: new[] { new StatusItem("mock.state", (size == Wide ? "" : "Level 3 ducts \u00b7 ") + "Unsaved changes", StatusTone.Warning, action: new ButtonAction((Action)(() => { }))) });
                return RebarXScenarios.MockOpen(theme, view => new ProjectMock(null, content, () => null, id =>
                {
                    if (id != "ducts") return null;
                    TableView table = view.CreateTable(schema);
                    table.Bind(TableEditorSamples.Read(schema, rows));
                    return table;
                }), "DuctX", Host);
            }), form => form.Visible, OneMarker, null);
    }
}
