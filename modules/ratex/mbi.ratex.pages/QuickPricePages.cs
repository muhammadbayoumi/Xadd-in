using System;
using System.Linq;
using mbi.platform.editing;
using mbi.platform.modules;
using mbi.ratex.core;
using mbi.ratex.project;
using mbi.window.core;
using mbi.window.pages;
using static mbi.ratex.project.QuickPriceProduct;

namespace mbi.ratex.pages
{
    public sealed class QuickPricePagesProduct : IPagedProduct
    {
        public QuickPricePagesProduct(Excavation initial, Func<DateTimeOffset> clock)
        {
            Product = new QuickPriceProduct(initial, clock);
        }
        public IProduct Product { get; }
        public IProductPages CreatePages(IProject project, IProductProject open) =>
            new QuickPricePages(project, (QuickPriceProject)open);
    }

    internal sealed class QuickPricePages : IProductPages
    {
        private readonly IProject _project;
        private readonly QuickPriceProject _work;
        private readonly ItemsPanel _items;
        private readonly StatusItem _state = new StatusItem("cost-state", "Quick Price", opensTab: "details");
        private readonly StatusItem _run;
        private readonly WindowPage[] _pages;
        private readonly ButtonAction _calculate;
        private WindowPage _current;
        private ExcavationPrice _price;
        private string _issue, _problemPage;

        public QuickPricePages(IProject project, QuickPriceProject work)
        {
            _project = project;
            _work = work;
            _items = new ItemsPanel(project, () => { BodyChanged?.Invoke(ItemsPage); RefreshDetails(); });
            _calculate = new ButtonAction(Calculate, emphasis: ButtonEmphasis.Primary);
            _run = new StatusItem("run-price", "RateX", action: _calculate);
            _pages = new[] {
                new WindowPage(ItemsPage, "Items", section: "Input", opensWithTab: "details") { Count = 1 },
                new WindowPage(ResourcesPage, "Crew and fuel", section: "Input", opensWithTab: "details"),
                new WindowPage(ProductionPage, "Productivity", section: "Input", opensWithTab: "details"),
                new WindowPage(PricePage, "Price breakdown", section: "Output", opensWithTab: "details")
            };
            _current = _pages[0];
            var element = new PageElement("quick-price", "Quick Price", _pages);
            var product = new PageGroup("ratex", "RateX", PageGroupKind.Module, new[] { element }, "calculator");
            Content = new WindowContent(new[] { product }, new[] {
                new SideTab("details", "Details"), new SideTab("help", "Help"), new SideTab("sources", "Sources")
            }, new[] { _run, _state });
            Refresh();
            _project.Edits.ModelChanged += Edited;
            foreach (var page in _pages) page.Selection.Changed += Selected;
        }

        public WindowContent Content { get; }
        public event Action ContentChanged { add { } remove { } }
        public event Action StatusChanged;
        public event Action<PagePlace> Going;
        public event Action<string> BodyChanged;

        private PageAction Link(string id, string label, string page) => new PageAction(id, label, null,
            new ButtonAction(() => Going?.Invoke(PagePlace.Of(page)), emphasis: ButtonEmphasis.Primary));

        public void Opened(string pageId)
        {
            var page = Content.Page(pageId);
            if (_current == page || page == null) return;
            _current = page;
            RefreshDetails();
        }

        private void Selected(object sender, SelectionChangedEventArgs args)
        {
            if (sender == _current.Selection) RefreshDetails();
        }

        private void RefreshDetails()
        {
            foreach (var tab in Content.Tabs) BodyChanged?.Invoke(tab.Id);
        }

        public void Typing(TypedRow row) { }
        public PagePlace PlaceOf(string tableId, RowSnapshot row) =>
            tableId == Inputs.TableId ? PagePlace.Of(_issue != null ? _problemPage : ItemsPage) : null;

        private PricingInputs Pricing => PricingInputs.Read(_project.Edits.Current);

        public PageData Body(string id)
        {
            if (id == ItemsPage) return _items.Body(_price);
            if (id == ResourcesPage) return QuickPriceTables.Resources(Pricing);
            if (id == ProductionPage) return QuickPriceTables.Production();
            if (id == PricePage)
            {
                if (_issue != null) return new StartBody("Check pricing inputs", _issue,
                    new[] { Link("fix-inputs", "Open " + Content.Page(_problemPage).Title, _problemPage) });
                if (!_work.IsCurrent) return new StartBody("Calculate direct cost", "Press RateX to price the current inputs.",
                    new[] { new PageAction("calculate-price", "RateX", "calculator", _calculate) });
                return new ResultsBody(_project.Results.Sheets.Sheets.Single().Blocks, PriceSheet.Items);
            }
            if (Content.Tab(id) == null) throw new ArgumentException("Unknown RateX page.", nameof(id));
            if (_current.Id == ItemsPage) return _items.Side(id, _price);
            var column = _current.Selection.Current?.Column;
            if (id == "help") return PriceInspector.Help(_current.Id, column, Pricing.Currency);
            if (id == "sources") return PriceInspector.Sources(_current.Id, column, _price, Pricing.Label);
            if (_issue != null) return new FactsBody("Check " + Content.Page(_problemPage).Title, null, _issue);
            return PriceInspector.Details(_current.Id, column, _price, _work.IsCurrent, _project.Results, Pricing.Currency);
        }

        private void Calculate()
        {
            var problem = _work.Calculate();
            Refresh();
            Going?.Invoke(PagePlace.Of(problem == null ? PricePage : _problemPage));
        }

        private void Edited(object sender, ModelChange change) => Refresh();

        private void Refresh()
        {
            _issue = _work.Preview(out _price, out _problemPage);
            _pages[0].Count = _items.Count(_price);
            foreach (var page in _pages)
            {
                page.Close("bad-value");
                if (_issue != null && page.Id == _problemPage)
                    page.Show(new PageBanner("bad-value", _issue, BannerKind.Warning, stays: true));
            }
            _run.Text = _work.IsCurrent ? "RateX · calculated" : _project.Results == null ? "RateX" : "RateX · inputs changed";
            _state.Text = _issue != null ? "Check " + Content.Page(_problemPage).Title : "Direct cost · " + Pricing.Currency;
            _state.Tone = _issue != null ? StatusTone.Error : _work.IsCurrent ? StatusTone.Success : StatusTone.Neutral;
            StatusChanged?.Invoke();
            BodyChanged?.Invoke(ItemsPage);
            BodyChanged?.Invoke(PricePage);
            RefreshDetails();
        }

        public void Dispose()
        {
            _project.Edits.ModelChanged -= Edited;
            foreach (var page in _pages) page.Selection.Changed -= Selected;
        }
    }
}
