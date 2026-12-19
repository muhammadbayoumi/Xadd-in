using System;
using System.Collections.Generic;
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
    /// <summary>
    /// A module's table in the window (R4, #310; IShellContext.CreateTable): the shipped WindowView, mounted as ShellHost
    /// mounts it, whose page bodies are tables the view makes. RebarX's Piles with rows, and its Pile types with none, which
    /// shows the shell's empty state under the headers (#915); in Clay light and Clay dark, and after the theme changes
    /// while the window is open, which is what Office's theme change will call (#717). The rows are the gallery's samples.
    /// </summary>
    public static class TableViewScenarios
    {
        public const string Surface = "TableView";

        private static readonly ScenarioSize[] Sizes = { ScenarioSize.Logical(700, 480), ScenarioSize.Logical(1100, 600) };

        public static IEnumerable<Scenario> All()
        {
            foreach (var pack in new[] { ("clay-light", PackRegistry.ClayLight, PackRegistry.ClayDark), ("clay-dark", PackRegistry.ClayDark, PackRegistry.ClayLight) })
            {
                WindowTheme theme = WindowTheme.From(pack.Item2);
                WindowTheme other = WindowTheme.From(pack.Item3);
                yield return Make(pack.Item1 + "-rows", () => Open(theme, emptyFirst: false), null);
                yield return Make(pack.Item1 + "-empty", () => Open(theme, emptyFirst: true), null);
                // Drawn in the other pack first, then changed to this one while open: what Office's change does (#717).
                string from = pack.Item3 == PackRegistry.ClayDark ? "dark" : "light";
                yield return Make(pack.Item1 + "-rows-after-change-from-" + from, () => Open(other, emptyFirst: false), form => Change(form, theme));
                yield return Make(pack.Item1 + "-empty-after-change-from-" + from, () => Open(other, emptyFirst: true), form => Change(form, theme));
            }
        }

        private static Scenario Make(string state, Func<Form> open, Action<Form> arrange) =>
            new Scenario(Surface, state, Sizes, ShowMode.Modeless, open, form => form.Visible, Markers, arrange);

        private static void Change(Form form, WindowTheme theme) => ((WindowView)form.Tag).ApplyTheme(theme);

        private static Form Open(WindowTheme theme, bool emptyFirst)
        {
            var owner = new Form { ShowInTaskbar = false };
            ShellWindow window = null;
            WindowView view = null;
            try
            {
                using (DpiContext.Enter(DpiAwareness.PerMonitorV2, NativeDpiApi.Instance))
                {
                    window = new ShellWindow(NativeShellWindowApi.Instance, owner.Handle, WindowSizes.MinimumWidth, WindowSizes.MinimumHeight);
                    IntPtr unused = window.Handle;
                    view = new WindowView(window, theme, NativeWindowFrameApi.Instance, NativeControlThemeApi.Instance);
                    var piles = new WindowPage("rebarx.piles.table", "Piles") { Count = TableEditorSamples.PilesRows().Count };
                    var types = new WindowPage("rebarx.piles.types", "Pile types");
                    WindowPage[] pages = emptyFirst ? new[] { types, piles } : new[] { piles, types };
                    var content = new WindowContent(new[]
                    {
                        new PageGroup("rebarx", "RebarX", PageGroupKind.Module, new[] { new PageElement("rebarx.piles", "Piles", pages) }),
                    });
                    ShellViews.Mount(window, view, content, new TableBodies(content, view), new ShellViewInfo("RebarX", null, "Piles.xlsx", WindowScenarios.FixtureAccount));
                    window.Tag = view;
                }
                WindowView shown = view;
                window.Disposed += (s, e) =>
                {
                    shown.Dispose();
                    owner.Dispose();
                };
                return window;
            }
            catch
            {
                view?.Dispose();
                window?.Dispose();
                owner.Dispose();
                throw;
            }
        }

        private static IEnumerable<Marker> Markers(Form form)
        {
            yield return new Marker("The window", form);
            foreach (Control part in Descendants(form))
            {
                if (part is TableView table)
                {
                    yield return new Marker("TableView", table);
                    if (!table.ShowsEmpty) continue;
                    foreach (Control child in table.Controls)
                        if (child.GetType().Name == "EmptyState") yield return new Marker("EmptyState under the headers", child);
                }
            }
        }

        private static IEnumerable<Control> Descendants(Control parent)
        {
            foreach (Control child in parent.Controls)
            {
                yield return child;
                foreach (Control grandchild in Descendants(child)) yield return grandchild;
            }
        }

        /// <summary>Each page's body is a table the view makes, as a module's content asks through IShellContext.CreateTable.</summary>
        private sealed class TableBodies : IShellContent
        {
            private readonly WindowContent _content;
            private readonly WindowView _view;

            public TableBodies(WindowContent content, WindowView view)
            {
                _content = content;
                _view = view;
            }

            public WindowContent Content => _content;

            public Control CreatePageBody(string pageId)
            {
                if (pageId == "rebarx.piles.table")
                {
                    TableView piles = _view.CreateTable(RebarXTables.Piles);
                    piles.Editor.NumberFormat = TableEditorSamples.ExcelNumbers;
                    piles.Bind(TableEditorSamples.Read(RebarXTables.Piles, TableEditorSamples.PilesRows()));
                    return piles;
                }
                if (pageId == "rebarx.piles.types")
                {
                    TableView types = _view.CreateTable(RebarXTables.PileTypes);
                    types.SetEmpty("Fixture: No pile types yet.", null,
                        new PageAction("rebarx.types.add", "Fixture: Add pile type", null, new ButtonAction(() => { })));
                    types.Bind(TableEditorSamples.Read(RebarXTables.PileTypes, new CellValue[0][]));
                    return types;
                }
                return null;
            }

            public Control CreateTabBody(string tabId) => null;

            public System.Threading.Tasks.Task<mbi.platform.validation.FindingSet> ValidateAsync(WorkbookSnapshot snapshot,
                System.Threading.CancellationToken cancellation) => System.Threading.Tasks.Task.FromResult(mbi.platform.validation.FindingSet.Empty);

            public void Dispose()
            {
            }
        }
    }
}
