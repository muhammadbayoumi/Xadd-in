using System;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using mbi.platform.editing;
using mbi.platform.modules;
using mbi.platform.projects;
using mbi.platform.validation;
using mbi.project.file;
using mbi.ratex.core;
using mbi.ratex.pages;
using mbi.ratex.project;
using mbi.window.core;
using mbi.window.pages;
using Platform.Tests.Editing;
using Xunit;

namespace RateX.Tests
{
    public class QuickPriceTests : IValidationScheduler, IModuleLog
    {
        public IDisposable After(TimeSpan delay, Action action) => new Nothing();
        public Task<T> Background<T>(Func<Task<T>> work) => Task.Run(work);
        void IModuleLog.Info(string message) { }
        void IModuleLog.Warning(string message) { }
        void IModuleLog.Error(string message, Exception exception) => throw new InvalidOperationException(message, exception);
        private sealed class Nothing : IDisposable { public void Dispose() { } }

        private static QuickPricePagesProduct Product() => new QuickPricePagesProduct(ExcavationTests.Example(), () => DateTimeOffset.Now);

        private Projects Open(IPagedProduct owner) => new Projects(new[] { owner.Product }, new ProjectFiles(),
            Sha256Hasher.Instance, this, this, () => DateTimeOffset.Now, TimeSpan.Zero);

        private static void Change(OpenProject project, string name, double number)
        {
            string table = QuickPriceProduct.Inputs.TableId;
            var row = project.Edits.Current.Tables[table].Rows.Single();
            project.Edits.Submit(new EditBatch("Change " + name).Set(table, new RowRef(row.Key, row.SheetRow), name, CellValue.FromNumber(number)));
        }

        [Fact]
        public void Pricing_setup_requires_consent_for_each_missing_city_and_checks_dates_and_shifts()
        {
            var today = new DateTime(2027, 1, 1);
            var setup = new PricingDraft(today);
            Assert.True(setup.Ready);
            setup.Change("country", "Saudi Arabia");
            Assert.Equal("SAR", setup["currency"]);
            setup.Change("location", "Dammam");
            Assert.True(setup.NeedsConsent);
            Assert.False(setup.Ready);
            setup.Change("consent", "yes");
            setup.Change("source", "Egypt");
            Assert.True(setup.Ready);
            setup.Change("currency", "USD");
            Assert.False(setup.Ready);
            setup.Change("location", "Riyadh");
            Assert.True(setup.Ready);
            Assert.Equal(3.75m, setup.Fx);
            setup.Change("hours", "13");
            setup.Change("shifts", "2");
            Assert.False(setup.Ready);
            setup.Change("hours", "10");
            setup.Change("mode", "Specific date");
            setup.Change("date", "2027-01-02");
            Assert.False(setup.Ready);
            setup.Change("date", "2025-09-01");
            Assert.False(setup.Ready);
            setup.Change("date", "2026-12-31");
            Assert.True(setup.Ready);
            var next = new PricingDraft(today.AddDays(1), setup.Preferences());
            Assert.Equal("2027-01-02", next["date"]);
            Assert.Equal("Today", next["mode"]);
            Assert.Equal("USD", next["currency"]);
            Assert.Equal("Egypt", next["source"]);
            Assert.Equal(20, next.HoursPerDay);
            next.Change("country", "UAE");
            Assert.DoesNotContain("National average", next.Locations);
            next.Change("location", "Al Ain");
            next.Change("consent", "yes");
            Assert.False(next.Ready);
        }

        [Fact]
        public async Task Pricing_setup_starts_empty_and_round_trips_the_chosen_market_and_source()
        {
            var owner = Product();
            var path = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N") + ".xlsx");
            try
            {
                using (var projects = Open(owner))
                {
                    var project = projects.New(owner.Product);
                    var setup = new PricingDraft(new DateTime(2027, 1, 1));
                    setup.Change("country", "Saudi Arabia");
                    setup.Change("location", "Dammam");
                    setup.Change("currency", "USD");
                    Assert.Throws<InvalidOperationException>(() => WelcomeInputs.StartQuick(project, setup));
                    setup.Change("consent", "yes");
                    setup.Change("profit", "5.25");
                    setup.Change("source", "Egypt");
                    WelcomeInputs.StartQuick(project, setup);
                    Assert.Null(project.Path);
                    Assert.Null(project.Results);
                    using var pages = owner.CreatePages(project, project.Work);
                    var body = Assert.IsType<ItemListBody>(pages.Body("items"));
                    Assert.Empty(body.Items);
                    Assert.Contains("Dammam", body.Caption);
                    Assert.Contains("National average", body.Caption);
                    Assert.Equal("Egypt", body.Picker.PreferredSource);
                    Assert.Null(body.Apply("add", "", _ => "EXC-0001@Egypt@2026|EXC-0001@Saudi Arabia@2025"));
                    Assert.Equal(FileProblem.None, (await projects.SaveAsAsync(project, path, false)).Problem);
                }
                using (var projects = Open(owner))
                {
                    var opened = await projects.OpenAsync(path);
                    Assert.True(opened.Project != null, opened.Reason);
                    var project = opened.Project;
                    using var pages = owner.CreatePages(project, project.Work);
                    var body = Assert.IsType<ItemListBody>(pages.Body("items"));
                    Assert.Contains("USD", body.Caption);
                    Assert.Equal("Egypt", body.Picker.PreferredSource);
                    Assert.Equal(new[] { "4.00", "4.00" }, body.Items.Select(i => i.Rate));
                    Assert.Equal("5.25", PricingInputs.Read(project.Edits.Current)["profit"]);
                }
            }
            finally { if (File.Exists(path)) File.Delete(path); }
        }

        [Fact]
        public void Welcome_starts_a_blank_bill_or_the_roadwork_template_without_changing_the_example()
        {
            var owner = Product();
            using var projects = Open(owner);
            var blank = projects.New(owner.Product);
            var template = projects.New(owner.Product);
            WelcomeInputs.Blank(blank);
            WelcomeInputs.Roadworks(template);
            Assert.Empty(new ItemBook(blank).Lines(null));
            Assert.Equal(new[] { "EXC-0001", "FIL-0001", "BAS-0001", "PRI-0001", "ASP-0001" },
                new ItemBook(template).Lines(null).Select(i => i.Code));
            Assert.Single(new ItemBook(projects.New(owner.Product)).Lines(null));
        }

        [Fact]
        public void Welcome_import_preserves_unpriced_boq_quantities_order_and_arabic_text()
        {
            var format = WelcomeInputs.BillFormat;
            var table = format.Starting(format.Tables.Single());
            var data = new TableContent(table.TableId, table.ExcelName, table.HeaderRow, table.Headers, new[] {
                new[] { CellValue.FromText("E1"), CellValue.FromText("حفر"), CellValue.FromText("m³"), CellValue.FromNumber(9.5) },
                new[] { CellValue.FromText("F2"), CellValue.FromText("Fill"), CellValue.FromText("m³"), CellValue.FromNumber(11) }
            });
            using var file = new MemoryStream(ProjectFileWriter.Write(format, new ProjectFileContent(new[] { data })));
            var owner = Product();
            using var projects = Open(owner);
            var imported = projects.New(owner.Product);
            WelcomeInputs.Import(ProjectFileReader.Read(file, format))(imported);
            var lines = new ItemBook(imported).Lines(null);
            Assert.Equal(new[] { "حفر", "Fill" }, lines.Select(i => i.Description));
            Assert.Equal(new decimal[] { 9.5m, 11 }, lines.Select(i => i.Amount));
            Assert.All(lines, item => Assert.Null(item.Cost));
            Assert.Null(imported.Path);
        }

        [Fact]
        public async Task Welcome_copies_a_file_as_new_without_binding_or_writing_the_source()
        {
            var owner = Product();
            using var projects = Open(owner);
            var original = projects.New(owner.Product);
            Change(original, QuickPriceProduct.Quantity, 45);
            WelcomeInputs.Roadworks(original);
            var path = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N") + ".xlsx");
            try
            {
                Assert.Equal(FileProblem.None, (await projects.SaveAsAsync(original, path, false)).Problem);
                var before = File.ReadAllBytes(path);
                var copy = projects.New(owner.Product);
                using var stream = File.OpenRead(path);
                WelcomeInputs.Copy(ProjectFileReader.Read(stream, owner.Product.Format))(copy);
                Assert.Null(copy.Path);
                Assert.Equal(5, new ItemBook(copy).Lines(null).Count);
                Assert.Equal(45, copy.Edits.Current.Tables["excavation"].Rows.Single()[QuickPriceProduct.Quantity].Number);
                Assert.Equal(before, File.ReadAllBytes(path));
            }
            finally { File.Delete(path); }
        }

        [Fact]
        public void Window_flags_edits_before_recalculation()
        {
            var owner = Product();
            using var projects = Open(owner);
            var project = projects.New(owner.Product);
            Assert.Null(project.Work.Calculate());
            using var pages = owner.CreatePages(project, project.Work);
            Assert.Equal(new[] { "Details", "Help", "Sources" }, pages.Content.Tabs.Select(t => t.Title));
            foreach (var tab in pages.Content.Tabs)
                Assert.NotEmpty(Assert.IsType<FactsBody>(pages.Body(tab.Id)).Sections);
            Assert.Equal(25, Assert.IsType<ResultsBody>(pages.Body("pricing")).Blocks[0].Table.Rows.Single()[3].Number);
            Change(project, QuickPriceProduct.Output, 75);
            Assert.False(((QuickPriceProject)project.Work).IsCurrent);
            Assert.IsType<StartBody>(pages.Body("pricing"));
            Assert.Null(project.Work.Calculate());
            Assert.Equal(30, Assert.IsType<ResultsBody>(pages.Body("pricing")).Blocks[0].Table.Rows.Single()[3].Number);
            Change(project, QuickPriceProduct.Cycle, 0);
            Assert.NotNull(project.Work.Calculate());
            Assert.IsType<StartBody>(pages.Body("pricing"));
        }

        [Fact]
        public void Pricing_tree_has_one_place_for_each_input_and_a_single_report()
        {
            var owner = Product();
            using var projects = Open(owner);
            var project = projects.New(owner.Product);
            Assert.Null(project.Work.Calculate());
            using var pages = owner.CreatePages(project, project.Work);
            var element = pages.Content.Groups.Single().Elements.Single();
            Assert.Equal("Quick Price", element.Title);
            Assert.Equal(new[] { "Items", "Crew and fuel", "Productivity", "Price breakdown" },
                element.Pages.Select(p => p.Title));
            Assert.Equal(new[] { "Input", "Input", "Input", "Output" }, element.Pages.Select(p => p.Section));
            Assert.Null(pages.Content.Page("items").MainAction);
            Assert.NotNull(pages.Content.Status("run-price").Action);
            var output = Assert.IsType<ResultsBody>(pages.Body("pricing"));
            Assert.Equal(3, output.Blocks.Count);
            var fields = element.Pages.Where(p => p.Section == "Input" && p.Id != "items")
                .SelectMany(p => Assert.IsType<TablesBody>(pages.Body(p.Id)).Tables)
                .SelectMany(t => t.Schema.Columns.Select(c => c.Header)).Prepend(QuickPriceProduct.Quantity);
            Assert.Equal(QuickPriceProduct.Inputs.Columns.Select(c => c.Header).OrderBy(h => h), fields.OrderBy(h => h));
        }

        [Fact]
        public void Items_offers_five_library_choices_and_mixed_units()
        {
            var owner = Product();
            using var projects = Open(owner);
            var project = projects.New(owner.Product);
            Assert.Null(project.Work.Calculate());
            using var pages = owner.CreatePages(project, project.Work);
            var body = Assert.IsType<ItemListBody>(pages.Body("items"));
            Assert.Equal("Egypt · EGP · Illustrative rates", body.Caption);
            var item = body.Items.Single();
            Assert.Equal(new[] { "EXC-0001", "Mechanical excavation and loading", "m³", "25.00", "1", "25.00" },
                new[] { item.Code, item.Description, item.Unit, item.Rate, item.Quantity, item.Total });
            Assert.Equal(new[] { "25.00", "165.00", "720.00", "48.00", "390.00" }, body.Library.Select(l => l.Rate));
            Assert.Null(body.Apply("add", "", field => "FIL-0001|PRI-0001"));
            var rows = Assert.IsType<ItemListBody>(pages.Body("items")).Items;
            Assert.Equal(new[] { "EXC-0001", "FIL-0001", "PRI-0001" }, rows.Select(l => l.Code));
            Assert.Equal("m²", rows.Last().Unit);
        }

        [Fact]
        public async Task Independent_lines_and_project_favorites_survive_save_and_reopen()
        {
            var owner = Product();
            string path = Path.Combine(Path.GetTempPath(), "ratex-" + Guid.NewGuid().ToString("N") + ".xlsx");
            try
            {
                using (var projects = Open(owner))
                {
                    var project = projects.New(owner.Product);
                    using var pages = owner.CreatePages(project, project.Work);
                    ItemListBody Body() => Assert.IsType<ItemListBody>(pages.Body("items"));
                    var first = Body().Items.Single();
                    Assert.Null(Body().Apply("duplicate", first.Key, _ => ""));
                    var copy = Body().Items.Last();
                    Assert.NotEqual(first.Key, copy.Key);
                    Assert.Equal(first.Code, copy.Code);
                    Assert.NotNull(Body().Apply("quantity", copy.Key, _ => "-1"));
                    Assert.Null(Body().Apply("quantity", copy.Key, _ => "2.5"));
                    var fields = copy.Settings.ToArray();
                    fields[1] = "5";
                    Assert.Null(Body().Apply("settings", copy.Key, f => fields[int.Parse(f.Substring(5))]));
                    Assert.Equal("25.00", Body().Items.First().Rate);
                    Assert.Equal("30.00", Body().Items.Last().Rate);
                    Assert.Equal("75.00", Body().Items.Last().Total);
                    Assert.Null(Body().Apply("favorite", copy.Key, _ => ""));
                    Assert.Null(Body().Apply("replace", copy.Key, _ => "ASP-0001"));
                    Assert.Equal("975.00", Body().Items.Last().Total);
                    Assert.Equal("2.5", Body().Items.Last().Quantity);
                    Assert.Null(Body().Apply("add", "", _ => Body().Favorites.Single().Key));
                    Assert.Equal("30.00", Body().Items.Last().Rate);
                    Assert.Equal(FileProblem.None, (await projects.SaveAsAsync(project, path, false)).Problem);
                }
                using (var projects = Open(owner))
                {
                    var opened = await projects.OpenAsync(path);
                    Assert.True(opened.Project != null, opened.Reason);
                    using var pages = owner.CreatePages(opened.Project, opened.Project.Work);
                    var body = Assert.IsType<ItemListBody>(pages.Body("items"));
                    Assert.Equal(new[] { "25.00", "975.00", "30.00" }, body.Items.Select(i => i.Total));
                    Assert.Equal("30.00", body.Favorites.Single().Rate);
                    foreach (var item in body.Items) Assert.Null(body.Apply("remove", item.Key, _ => ""));
                    Assert.Empty(Assert.IsType<ItemListBody>(pages.Body("items")).Items);
                    Assert.Null(body.Apply("custom", "", f => f switch {
                        "code" => "TEST", "description" => "Local quote", "unit" => "t", "field0" => "Supply",
                        "field1" => "12.5", "field5" => "1", _ => "0" }));
                    Assert.Equal("12.50", Assert.IsType<ItemListBody>(pages.Body("items")).Items.Single().Rate);
                }
            }
            finally { File.Delete(path); }
        }

        [Fact]
        public async Task Catalogue_wordings_share_one_rate_and_the_project_keeps_the_selected_source()
        {
            var owner = Product();
            string path = Path.Combine(Path.GetTempPath(), "ratex-picker-" + Guid.NewGuid().ToString("N") + ".xlsx");
            try
            {
                using (var projects = Open(owner))
                {
                    var project = projects.New(owner.Product);
                    using var pages = owner.CreatePages(project, project.Work);
                    ItemListBody Body() => Assert.IsType<ItemListBody>(pages.Body("items"));
                    var picker = Body().Picker;
                    Assert.Equal("Egypt · EGP", picker.Pricing);
                    Assert.Equal(10, picker.Entries.Select(i => i.Key).Distinct().Count());
                    var item = picker.Entries.Single(i => i.Key == "EXC-0001");
                    Assert.Equal(new[] { "Roads", "Earthworks", "Excavation" }, item.Category);
                    Assert.Contains("حفر بالبوكلين", item.Aliases);
                    Assert.Contains("loading", item.Included);
                    Assert.Contains("Haulage", item.Excluded);
                    Assert.Equal(new[] { "EXC-0001", "2-1-1", "203.01", "EW-102", "E-210", "CIV-001" },
                        item.Variants.Select(v => v.Code));
                    var sa = item.Variants.Single(v => v.Code == "203.01");
                    Assert.Equal("Saudi Arabia", sa.Country);
                    Assert.Null(Body().Apply("pin", sa.Key, _ => ""));
                    Assert.Null(Body().Apply("pin", sa.Key, _ => ""));
                    Assert.Single(Body().Items);
                    Assert.Equal("203.01", Body().Favorites.Single().Code);
                    Assert.Null(Body().Apply("unpin", Body().Favorites.Single().Key, _ => ""));
                    Assert.Empty(Body().Favorites);
                    Assert.Null(Body().Apply("pin", sa.Key, _ => ""));
                    Assert.NotNull(Body().Apply("add", "", _ => sa.Key + "|EXC-0001@wrong@1900"));
                    Assert.Single(Body().Items);
                    Assert.Null(Body().Apply("add", "", _ => string.Join("|", item.Variants.Select(v => v.Key))));
                    Assert.Equal(item.Variants.Select(v => v.Code), Body().Items.Skip(1).Select(v => v.Code));
                    Assert.All(Body().Items, line => Assert.Equal("25.00", line.Rate));
                    Assert.Equal(sa.Text, Body().Items.Single(l => l.Code == "203.01").Description);
                    var unpriced = picker.Entries.Single(i => i.Key == "EXC-0003").Variants[0];
                    Assert.Null(Body().Apply("add", "", _ => unpriced.Key));
                    Assert.Equal("—", Body().Items.Last().Rate);
                    Assert.Equal("—", Body().Items.Last().Total);
                    Assert.Equal(FileProblem.None, (await projects.SaveAsAsync(project, path, false)).Problem);
                }
                using (var projects = Open(owner))
                {
                    var opened = await projects.OpenAsync(path);
                    Assert.True(opened.Project != null, opened.Reason);
                    using var pages = owner.CreatePages(opened.Project, opened.Project.Work);
                    var body = Assert.IsType<ItemListBody>(pages.Body("items"));
                    var sa = body.Items.Single(l => l.Code == "203.01");
                    Assert.Equal("EXC-0001@Saudi Arabia@2025", sa.DescriptionKey);
                    Assert.Equal("حفر التربة العادية وتحميل ناتج الحفر", sa.Description);
                    Assert.Equal("25.00", sa.Rate);
                    Assert.Equal(sa.DescriptionKey, body.Favorites.Single().DescriptionKey);
                    Assert.Equal("—", body.Items.Last().Rate);
                    Assert.Equal("Egypt · EGP", body.Picker.Pricing);
                }
            }
            finally { File.Delete(path); }
        }

        [Fact]
        public void Grid_edits_keep_inputs_from_other_pages_and_reprice_the_same_project()
        {
            var owner = Product();
            using var projects = Open(owner);
            var project = projects.New(owner.Product);
            using var pages = owner.CreatePages(project, project.Work);
            void Enter(string page, string column, string value)
            {
                var part = Assert.IsType<TablesBody>(pages.Body(page)).Tables.Single();
                using var grid = new TableSession(project.Edits, part, new EditNumbers(),
                    System.Globalization.NumberFormatInfo.InvariantInfo, later: action => action());
                grid.Type(1, grid.Rows.Single(), column, value);
            }
            var list = Assert.IsType<ItemListBody>(pages.Body("items"));
            Assert.Null(list.Apply("quantity", list.Selected, _ => "20"));
            Enter("resources", QuickPriceProduct.Diesel, "18");
            Enter("production", QuickPriceProduct.Output, "75");
            Assert.Null(project.Work.Calculate());
            var row = Assert.IsType<ResultsBody>(pages.Body("pricing")).Blocks[0].Table.Rows.Single();
            Assert.Equal(20, row[2].Number);
            Assert.Equal(30.80, row[3].Number);
            Assert.Equal(616, row[4].Number);
        }

        [Fact]
        public void Details_follow_the_current_page_and_column_even_if_the_tab_stays_open()
        {
            var owner = Product();
            using var projects = Open(owner);
            var project = projects.New(owner.Product);
            Assert.Null(project.Work.Calculate());
            using var pages = owner.CreatePages(project, project.Work);
            int changes = 0;
            pages.BodyChanged += id => { if (id == "details") changes++; };
            pages.Opened("resources");
            var selection = pages.Content.Page("resources").Selection;
            void Choose(string name) => selection.Select(new PageSelection("excavation", null, 2, name), SelectionSource.Page);
            Choose(QuickPriceProduct.Diesel);
            var diesel = Assert.IsType<FactsBody>(pages.Body("details"));
            Assert.Contains(diesel.Sections.SelectMany(s => s.Facts), f => f.Current && f.Name == "Diesel");
            Assert.Contains("Diesel price", Assert.IsType<FactsBody>(pages.Body("help")).Title);
            int before = changes;
            Choose(QuickPriceProduct.Workers);
            Assert.True(changes > before);
            Assert.Contains(Assert.IsType<FactsBody>(pages.Body("details")).Sections.SelectMany(s => s.Facts),
                f => f.Current && f.Name == "Labour");
            pages.Opened("production");
            Assert.Contains("Productivity", Assert.IsType<FactsBody>(pages.Body("details")).Title);
            before = changes;
            Choose(QuickPriceProduct.Hire);
            Assert.Equal(before, changes);
            Change(project, QuickPriceProduct.Output, 75);
            var preview = Assert.IsType<FactsBody>(pages.Body("details"));
            Assert.Contains(preview.Sections.SelectMany(s => s.Facts), f => f.Name == "New rate" && f.Value.StartsWith("30"));
        }

        [Fact]
        public async Task Workbook_reopens_with_the_edited_parameters()
        {
            var owner = Product();
            string path = Path.Combine(Path.GetTempPath(), "ratex-" + Guid.NewGuid().ToString("N") + ".xlsx");
            try
            {
                using (var projects = Open(owner))
                {
                    var project = projects.New(owner.Product);
                    Change(project, QuickPriceProduct.Output, 75);
                    Change(project, QuickPriceProduct.Quantity, 20);
                    Assert.Null(project.Work.Calculate());
                    var saved = await projects.SaveAsAsync(project, path, false);
                    Assert.Equal(FileProblem.None, saved.Problem);
                }
                using (var projects = Open(owner))
                {
                    var opened = await projects.OpenAsync(path);
                    Assert.True(opened.Project != null, opened.Reason);
                    var price = opened.Project.Results.Sheets.Sheets.Single().Blocks[0].Table.Rows.Single();
                    Assert.Equal(30, price[3].Number);
                    Assert.Equal(600, price[4].Number);
                }
            }
            finally { File.Delete(path); }
        }
    }
}
