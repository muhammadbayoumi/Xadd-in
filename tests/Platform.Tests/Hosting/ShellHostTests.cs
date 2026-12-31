using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.Linq;
using System.Windows.Forms;
using mbi.platform;
using mbi.platform.drawing;
using mbi.platform.editing;
using mbi.platform.hosting;
using mbi.platform.modules;
using mbi.platform.validation;
using mbi.platform.window;
using mbi.window.core;
using Oxygen.Tokens;
using Xunit;

namespace Platform.Tests.Hosting
{
    public class ShellHostTests : IDisposable
    {
        private readonly Form _owner = new Form { ShowInTaskbar = false };
        private readonly Fakes _f = new Fakes();
        private readonly List<string> _trail;
        private readonly ShellHost _host;
        private readonly WorkbookRef _book = new WorkbookRef("wb-1", "Book1.xlsx");

        public ShellHostTests()
        {
            _f.OwnerHandle = _owner.Handle;
            _trail = _f.Trail;
            _host = new ShellHost(_f, _f.Windows, _f, _f, 600, 400, owner => _f.NewWindow(owner));
        }

        public void Dispose()
        {
            foreach (var w in _f.Made) w.Dispose();
            _owner.Dispose();
        }

        private sealed class TestWindow : ShellWindow
        {
            private readonly Fakes _f;

            public TestWindow(Fakes f, IntPtr owner) : base(f.Windows, owner, 600, 400)
            {
                _f = f;
            }

            public bool Shown { get; private set; }

            public void EndMove() => RaiseMoveSizeEnded();

            public void Kill() => DestroyHandle();

            protected override void ShowCore(IWin32Window owner)
            {
                _f.Trail.Add("show");
                _f.OnShow?.Invoke();
                if (_f.ShowThrows) throw new InvalidOperationException("show failed");
                Shown = true;
            }

            private void RaiseMoveSizeEnded()
            {
                var m = Message.Create(Handle, 0x0232, IntPtr.Zero, IntPtr.Zero);
                WndProc(ref m);
            }
        }

        private class Fakes : IHostServices, IAnchorSource, IShellSettingsStore, IDpiApi, IUiDispatcher, IModuleLog
        {
            public readonly List<string> Trail = new List<string>();
            public readonly FakeShellWindowApi Windows = new FakeShellWindowApi();
            public readonly List<TestWindow> Made = new List<TestWindow>();
            public readonly List<Action> Posted = new List<Action>();
            public readonly List<string> Errors = new List<string>();
            public readonly List<string> Infos = new List<string>();
            public readonly List<(string Module, WindowPlacementRecord Record)> Written = new List<(string, WindowPlacementRecord)>();
            public readonly Dictionary<string, WindowPlacementRecord> Saved = new Dictionary<string, WindowPlacementRecord>();
            public bool ReadThrows;
            public bool PostInline;
            public readonly IDialogs Dialogs = new SentinelDialogs();
            public readonly List<IntPtr> DialogOwners = new List<IntPtr>();
            public Action<string> BeforeContentDispose;
            public bool ShowThrows;
            public Action OnShow;
            public bool WriteThrows;
            public AnchorRefusal Refuse = AnchorRefusal.None;
            public readonly List<WorkbookRef> Resolved = new List<WorkbookRef>();
            public int ReleaseAllCalls;

            public IntPtr OwnerHandle;

            public TestWindow NewWindow(IntPtr owner)
            {
                Trail.Add("create");
                var w = new TestWindow(this, owner);
                Made.Add(w);
                return w;
            }

            // IHostServices
            public IModuleLog CreateLog(string sourceName) => new NamedLog(sourceName, this);
            public IContentHasher Hasher => null;
            IAnchorSource IHostServices.Anchors => this;
            public IShellSettingsStore Settings => this;
            public IDialogs DialogsFor(IntPtr owner)
            {
                DialogOwners.Add(owner);
                return Dialogs;
            }
            public ShellAccount AccountNow;
            public bool AccountThrows;
            public int AccountReads;
            public ShellAccount Account
            {
                get
                {
                    AccountReads++;
                    if (AccountThrows) throw new InvalidOperationException("licence");
                    return AccountNow;
                }
            }

            // IAnchorSource
            public AnchorResult Resolve(WorkbookRef workbook)
            {
                Trail.Add("resolve");
                Resolved.Add(workbook);
                return Refuse == AnchorRefusal.None ? AnchorResult.Found(OwnerHandle, workbook) : AnchorResult.Refused(Refuse);
            }

            public void ReleaseAll()
            {
                Trail.Add("release-all");
                ReleaseAllCalls++;
            }

            // IShellSettingsStore
            public WindowPlacementRecord ReadPlacement(string moduleId, string layoutKey)
            {
                if (ReadThrows) throw new System.IO.InvalidDataException("damaged window.json");
                WindowPlacementRecord record;
                return Saved.TryGetValue(moduleId, out record) ? record : null;
            }

            public void WritePlacement(string moduleId, WindowPlacementRecord record)
            {
                if (WriteThrows) throw new System.IO.IOException("disk full");
                Written.Add((moduleId, record));
            }

            // The web window's own: a host of today's windows uses none of them (#1969, 2.11).
            public WindowPlacementRecord ReadWindowPlacement(string layoutKey, string oldModuleId) => throw new NotSupportedException();
            public void WriteWindowPlacement(WindowPlacementRecord record) => throw new NotSupportedException();
            public WindowSettings ReadWindowSettings() => throw new NotSupportedException();
            public void ChangeWindowSettings(Func<WindowSettings, WindowSettings> change) => throw new NotSupportedException();
            public KeptParts ReadParts() => throw new NotSupportedException();
            public void ChangeParts(Func<KeptParts, KeptParts> change) => throw new NotSupportedException();

            // IDpiApi
            public IntPtr ContextOf(DpiAwareness awareness) => new IntPtr(-4);

            public IntPtr SetThreadContext(IntPtr context)
            {
                Trail.Add(context == new IntPtr(-4) ? "enter" : "leave");
                return new IntPtr(-2);
            }

            public int TextSize() => 100;

            // IUiDispatcher
            public bool OnUiThread = true;
            public bool IsUiThread => OnUiThread;
            public bool PostThrows;
            public void Post(Action action)
            {
                if (PostThrows) throw new InvalidOperationException("dispatcher gone");
                if (PostInline) action();
                else Posted.Add(action);
            }

            // IModuleLog
            public void Info(string message) => Infos.Add(message);
            public void Warning(string message) => Infos.Add(message);
            public void Error(string message, Exception exception) => Errors.Add(message);
        }

        private sealed class NamedLog : IModuleLog
        {
            private readonly Fakes _f;

            public NamedLog(string name, Fakes f)
            {
                Name = name;
                _f = f;
            }

            public string Name { get; }

            public void Info(string message) => _f.Info(message);
            public void Warning(string message) => _f.Warning(message);
            public void Error(string message, Exception exception) => _f.Error(message, exception);
        }

        private sealed class SentinelDialogs : IDialogs
        {
            public void Inform(string title, string message) { }
            public void Warn(string title, string message) { }
            public void Error(string title, string message) { }
            public bool Confirm(string title, string message, string confirmLabel) => false;
            public void Success(string title, string message) { }
            public bool Confirm(string title, string message, string confirmLabel, ButtonEmphasis emphasis) => false;
            public string ChooseFolder(string title) => null;
            public string SaveFile(string title, string fileName, string filter) => null;
        }

        private sealed class TestContent : IShellContent
        {
            public Action OnDispose;
            public int Disposed;
            public bool Throws;
            public List<string> Trail;
            public WindowContent Drawn = new WindowContent(new PageGroup[0]);

            public WindowContent Content => Drawn;

            public Control CreatePageBody(string pageId) => null;

            public Control CreateTabBody(string tabId) => null;

            public System.Threading.Tasks.Task<mbi.platform.validation.FindingSet> ValidateAsync(mbi.platform.editing.WorkbookSnapshot snapshot,
                System.Threading.CancellationToken cancellation) => System.Threading.Tasks.Task.FromResult(mbi.platform.validation.FindingSet.Empty);

            public void Dispose()
            {
                Disposed++;
                Trail?.Add("content-dispose");
                OnDispose?.Invoke();
                if (Throws) throw new InvalidOperationException("content dispose failed");
            }
        }

        private sealed class Factory : IShellContentFactory
        {
            private readonly Fakes _f;
            public readonly List<TestContent> Created = new List<TestContent>();
            public IShellContext Context;
            public bool Throws;
            public bool ReturnsNull;
            public bool DrawsNothing;
            public Action<IShellContext> DuringCreate;

            public Factory(Fakes f, string id)
            {
                _f = f;
                ContentId = id;
            }

            public string ContentId { get; }

            public string Glyph { get; set; } = "\u25C6";

            public IShellContent Create(IShellContext context)
            {
                _f.Trail.Add("content");
                Context = context;
                DuringCreate?.Invoke(context);
                if (Throws) throw new FormatException("factory failed");
                if (ReturnsNull) return null;
                var c = new TestContent { Trail = _f.Trail };
                if (DrawsNothing) c.Drawn = null;
                Created.Add(c);
                return c;
            }
        }

        private Factory Open(string module = "stationx", WorkbookRef book = null) => OpenOn(_host, module, book);

        private Factory OpenOn(ShellHost host, string module = "stationx", WorkbookRef book = null)
        {
            var factory = new Factory(_f, module);
            host.ForModule(module, ProductOf(module)).OpenOrActivate(factory, book ?? _book);
            return factory;
        }

        // The host's catalogue name of each test module.
        private static string ProductOf(string module) => module == "rebarx" ? "RebarX" : "StationX";

        private sealed class View : IShellView
        {
            private readonly List<string> _trail;

            public View(List<string> trail, ShellWindow window)
            {
                _trail = trail;
                Window = window;
            }

            public readonly ShellWindow Window;
            public IWindowFrame FrameAtShow;
            public Control RootParentAtShow;
            public bool ShownAtShow;

            public readonly Control RootControl = new Panel();
            public readonly IWindowFrame FrameHook = new NoFrame();
            public bool ShowThrows;
            public Action DuringShow;
            public readonly List<TableSchema> TablesAsked = new List<TableSchema>();
            public readonly List<string> CanvasesAsked = new List<string>();
            public readonly List<string> ChoiceRowsAsked = new List<string>();
            public readonly List<mbi.platform.drawing.DrawingCanvas> CanvasesMade = new List<mbi.platform.drawing.DrawingCanvas>();
            public bool DisposeThrows;
            public int Disposed;
            public WindowContent ShownContent;
            public IShellContent ShownBodies;
            public ShellViewInfo ShownInfo;
            public readonly List<ShellViewInfo> Redraws = new List<ShellViewInfo>();
            public readonly List<string> TabsOpened = new List<string>();
            public readonly List<string> PagesOpened = new List<string>();
            public readonly List<IFindingsView> ListsAsked = new List<IFindingsView>();

            public Control Root => RootControl;

            public void OpenTab(string tabId)
            {
                _trail.Add("view-tab");
                TabsOpened.Add(tabId);
            }

            public void ShowPage(string pageId)
            {
                _trail.Add("view-page");
                PagesOpened.Add(pageId);
            }

            public mbi.platform.window.FindingsList CreateFindingsList(IFindingsView findings, Func<Finding, string> place,
                                                                    mbi.platform.window.FindingsListOptions options)
            {
                ListsAsked.Add(findings);
                return null;
            }

            public readonly List<string> LinksAsked = new List<string>();

            public mbi.platform.window.LinkLine CreateLink(string text)
            {
                LinksAsked.Add(text);
                return null;
            }

            public IWindowFrame Frame => FrameHook;

            public void Show(WindowContent content, IShellContent bodies, ShellViewInfo info)
            {
                _trail.Add("view-show");
                FrameAtShow = Window.Frame;
                RootParentAtShow = RootControl.Parent;
                ShownAtShow = ((TestWindow)Window).Shown;
                DuringShow?.Invoke();
                if (ShowThrows) throw new InvalidOperationException("view show failed");
                ShownContent = content;
                ShownBodies = bodies;
                ShownInfo = info;
            }

            public bool RedrawThrows;

            // The fake records the ask: the table itself is WindowView's (TableViewTests).
            public mbi.platform.window.TableView CreateTable(TableSchema schema)
            {
                _trail.Add("view-table");
                TablesAsked.Add(schema);
                return null;
            }

            // The fake records the ask, as for a table, and makes a canvas of its own: the window's canvas itself is
            // WindowView's (WindowViewCanvasTests).
            public mbi.platform.drawing.DrawingCanvas CreateCanvas(string caption)
            {
                _trail.Add("view-canvas");
                CanvasesAsked.Add(caption);
                var canvas = new mbi.platform.drawing.DrawingCanvas { AccessibleName = caption };
                CanvasesMade.Add(canvas);
                return canvas;
            }

            // The fake records the ask, as for a canvas, and makes a row of its own: the window's row itself is WindowView's
            // (ChoiceRowTests).
            public mbi.platform.window.ChoiceRow CreateChoiceRow(string label)
            {
                _trail.Add("view-choice-row");
                ChoiceRowsAsked.Add(label);
                return new mbi.platform.window.ChoiceRow(label);
            }

            public void Redraw(ShellViewInfo info)
            {
                if (RedrawThrows) throw new InvalidOperationException("redraw");
                _trail.Add("view-redraw");
                Redraws.Add(info);
            }

            public void Dispose()
            {
                Disposed++;
                _trail.Add("view-dispose");
                RootControl.Dispose();
                // The canvases it made go with it, as a view's do when it is disposed.
                foreach (var canvas in CanvasesMade) canvas.Dispose();
                if (DisposeThrows) throw new InvalidOperationException("view dispose failed");
            }
        }

        private sealed class NoFrame : IWindowFrame
        {
            public bool TryNcCalcSize(ref Message m) => false;

            public bool TryNcHitTest(ref Message m) => false;

            public bool TryNonClientMessage(ref Message m) => false;
        }

        private readonly List<View> _views = new List<View>();

        private ShellHost HostWithViews(Action<View> configure = null, bool nullView = false)
            => new ShellHost(_f, _f.Windows, _f, _f, 600, 400, owner => _f.NewWindow(owner), window =>
            {
                _f.Trail.Add("view");
                if (nullView) return null;
                var v = new View(_f.Trail, window);
                configure?.Invoke(v);
                _views.Add(v);
                return v;
            });

        [Fact]
        public void The_constructor_refuses_bad_arguments()
        {
            Assert.Throws<ArgumentNullException>(() => new ShellHost(null, _f.Windows, _f, _f, 600, 400));
            Assert.Throws<ArgumentNullException>(() => new ShellHost(_f, null, _f, _f, 600, 400));
            Assert.Throws<ArgumentNullException>(() => new ShellHost(_f, _f.Windows, null, _f, 600, 400));
            Assert.Throws<ArgumentNullException>(() => new ShellHost(_f, _f.Windows, _f, null, 600, 400));
            Assert.Throws<ArgumentOutOfRangeException>(() => new ShellHost(_f, _f.Windows, _f, _f, 0, 400));
            Assert.Throws<ArgumentOutOfRangeException>(() => new ShellHost(_f, _f.Windows, _f, _f, 600, 0));
            Assert.Throws<ArgumentException>(() => _host.ForModule("", "StationX"));
            Assert.Throws<ArgumentException>(() => _host.ForModule(null, "StationX"));
            Assert.Throws<ArgumentException>(() => _host.ForModule("stationx", null));
            Assert.Throws<ArgumentException>(() => _host.ForModule("stationx", ""));
            Assert.Throws<ArgumentException>(() => _host.ForModule("stationx", " "));
        }

        [Fact]
        public void The_facade_checks_its_arguments_and_the_content_id()
        {
            var shell = _host.ForModule("stationx", ProductOf("stationx"));
            Assert.Throws<ArgumentNullException>(() => shell.OpenOrActivate(null, _book));
            Assert.Throws<ArgumentException>(() => shell.OpenOrActivate(new Factory(_f, "rebarx"), _book));
            Assert.Throws<ArgumentException>(() => shell.OpenOrActivate(new Factory(_f, "StationX"), _book));
            Assert.Empty(_f.Made);
        }

        /// <summary>The host's services with a validation scheduler (#870 part 1), in the one test that needs them.</summary>
        private sealed class ValidatingFakes : Fakes, IHostValidation
        {
            public IValidationScheduler Scheduler { get; } = new NoScheduler();
        }

        /// <summary>A scheduler the content is only handed; nothing runs on it.</summary>
        private sealed class NoScheduler : IValidationScheduler
        {
            public IDisposable After(TimeSpan delay, Action action) => throw new NotSupportedException();

            public System.Threading.Tasks.Task<T> Background<T>(Func<System.Threading.Tasks.Task<T>> work) => throw new NotSupportedException();
        }

        [Fact]
        public void Context_GivesTheHostsScheduler()
        {
            var f = new ValidatingFakes { OwnerHandle = _owner.Handle };
            var host = new ShellHost(f, f.Windows, f, f, 600, 400, owner => f.NewWindow(owner));
            try
            {
                var factory = new Factory(f, "rebarx");
                host.ForModule("rebarx", ProductOf("rebarx")).OpenOrActivate(factory, _book);

                Assert.NotNull(factory.Context.ValidationScheduler());
                Assert.Same(f.Scheduler, factory.Context.ValidationScheduler());
            }
            finally
            {
                foreach (var w in f.Made) w.Dispose();
            }
        }

        [Fact]
        public void Context_WithoutHostValidation_GivesNull()
        {
            var factory = Open();

            Assert.NotNull(factory.Context);
            Assert.Null(factory.Context.ValidationScheduler());
            Assert.Null(ShellContextValidation.ValidationScheduler(null));
        }

        [Fact]
        public void Debounce_Is300ms()
        {
            Assert.Equal(TimeSpan.FromMilliseconds(300), ShellContextValidation.Debounce);
        }

        [Fact]
        public void A_press_creates_everything_inside_the_dpi_block_then_holds_the_window()
        {
            var factory = Open();

            Assert.Equal(new[] { "resolve", "enter", "create", "content", "show", "leave" }, _trail);
            var w = Assert.Single(_f.Made);
            Assert.True(w.Shown);
            Assert.Equal(_owner.Handle, w.OwnerHandle);
            Assert.Equal(1, _host.Count);
            Assert.Same(_book, factory.Context.Workbook);
            Assert.Same(w, factory.Context.Dispatcher);
            Assert.Same(_f.Dialogs, factory.Context.Dialogs);
            Assert.Equal(new[] { w.Handle }, _f.DialogOwners);
            Assert.Equal("stationx", ((NamedLog)factory.Context.Log).Name);
            Assert.Equal(new[] { _owner.Handle }, _f.Windows.MonitorAsked);
        }

        [Fact]
        public void The_window_is_held_only_after_it_is_shown()
        {
            int heldAtShow = -1;
            _f.OnShow = () => heldAtShow = _host.Count;

            Open();

            Assert.Equal(0, heldAtShow);
            Assert.Equal(1, _host.Count);
        }

        [Fact]
        public void A_second_press_activates_the_window_and_creates_nothing()
        {
            Open();
            _trail.Clear();

            Open();

            Assert.Empty(_trail);
            Assert.Single(_f.Made);
            Assert.Equal(1, _host.Count);
            Assert.Equal(new[] { _f.Made[0].Handle }, _f.Windows.Activated);
            Assert.Empty(_f.Windows.Restored);
        }

        [Fact]
        public void A_second_press_restores_a_minimised_window_then_activates_it()
        {
            Open();
            var w = _f.Made.Single();
            w.WindowState = FormWindowState.Minimized;

            Open();

            Assert.Equal(new[] { w.Handle }, _f.Windows.Restored);
            Assert.Equal(new[] { w.Handle }, _f.Windows.Activated);
        }

        [Fact]
        public void Two_modules_or_two_workbooks_get_two_windows()
        {
            Open("stationx");
            Open("rebarx");
            Open("stationx", new WorkbookRef("wb-2", "Book2.xlsx"));

            Assert.Equal(3, _f.Made.Count);
            Assert.Equal(3, _host.Count);
        }

        [Theory]
        [InlineData(AnchorRefusal.NoWorkbook)]
        [InlineData(AnchorRefusal.ProtectedView)]
        [InlineData(AnchorRefusal.SharedWorkbook)]
        public void A_refused_workbook_throws_its_reason_and_creates_nothing(AnchorRefusal refusal)
        {
            _f.Refuse = refusal;

            var ex = Assert.Throws<AnchorRefusedException>(() => Open());

            Assert.Equal(refusal, ex.Refusal);
            Assert.Empty(_f.Made);
            Assert.DoesNotContain("enter", _trail);
        }

        // #643 gate: a press with no workbook (none open, or Protected View in front) carries null; the anchor source
        // decides which refusal it is, so the module's entry fails as an anchor refusal, not as a bad argument.
        [Theory]
        [InlineData(AnchorRefusal.NoWorkbook)]
        [InlineData(AnchorRefusal.ProtectedView)]
        public void A_null_workbook_goes_to_the_anchor_source_and_is_refused_with_its_reason(AnchorRefusal refusal)
        {
            Open();
            _f.Refuse = refusal;
            _trail.Clear();
            _f.Resolved.Clear();

            var ex = Assert.Throws<AnchorRefusedException>(
                () => _host.ForModule("stationx", ProductOf("stationx")).OpenOrActivate(new Factory(_f, "stationx"), null));

            Assert.Equal(refusal, ex.Refusal);
            Assert.Null(Assert.Single(_f.Resolved));
            Assert.Equal(new[] { "resolve" }, _trail);
            Assert.Single(_f.Made);
            Assert.Equal(1, _host.Count);
        }

        [Fact]
        public void A_failing_factory_leaves_nothing_open_and_the_block_left()
        {
            var factory = new Factory(_f, "stationx") { Throws = true };

            Assert.Throws<FormatException>(() => _host.ForModule("stationx", ProductOf("stationx")).OpenOrActivate(factory, _book));

            Assert.Equal("leave", _trail.Last());
            Assert.True(_f.Made.Single().IsDisposed);
            Assert.Equal(0, _host.Count);
        }

        [Fact]
        public void A_factory_with_no_content_is_refused()
        {
            var factory = new Factory(_f, "stationx") { ReturnsNull = true };

            Assert.Throws<InvalidOperationException>(() => _host.ForModule("stationx", ProductOf("stationx")).OpenOrActivate(factory, _book));

            Assert.True(_f.Made.Single().IsDisposed);
            Assert.Equal(0, _host.Count);
        }

        [Fact]
        public void A_failing_show_disposes_the_content_and_the_window()
        {
            _f.ShowThrows = true;
            var factory = new Factory(_f, "stationx");

            Assert.Throws<InvalidOperationException>(() => _host.ForModule("stationx", ProductOf("stationx")).OpenOrActivate(factory, _book));

            Assert.Equal(1, factory.Created.Single().Disposed);
            Assert.True(_f.Made.Single().IsDisposed);
            Assert.Equal(0, _host.Count);
            _f.ShowThrows = false;
            Open();
            Assert.Equal(1, _host.Count);
        }

        [Fact]
        public void A_remembered_placement_under_this_layout_is_used()
        {
            string layout = MonitorLayout.KeyOf(_f.Windows.MonitorList);
            var normal = new Rectangle(50, 60, 900, 700);
            _f.Saved["stationx"] = new WindowPlacementRecord(layout, normal, false, 96);

            Open();
            Open("rebarx");

            var first = PlacementRules.FirstOpen(_f.Windows.MonitorList[0], _f.Windows.PrimaryWorkAreaOrigin(), 600, 400);
            Assert.Equal(new[] { normal, first }, _f.Windows.Placed.Distinct());
        }

        [Fact]
        public void Without_a_remembered_placement_the_window_opens_at_the_first_open_place()
        {
            Open();

            var first = PlacementRules.FirstOpen(_f.Windows.MonitorList[0], _f.Windows.PrimaryWorkAreaOrigin(), 600, 400);
            Assert.Equal(new[] { first }, _f.Windows.Placed.Distinct());
        }

        [Fact]
        public void A_store_that_fails_to_read_opens_at_the_first_open_place_and_is_logged()
        {
            _f.ReadThrows = true;

            Open();

            var first = PlacementRules.FirstOpen(_f.Windows.MonitorList[0], _f.Windows.PrimaryWorkAreaOrigin(), 600, 400);
            Assert.Equal(new[] { first }, _f.Windows.Placed.Distinct());
            Assert.Single(_f.Errors);
            Assert.Equal(1, _host.Count);
        }

        [Fact]
        public void Without_a_ui_context_a_destroyed_window_is_not_disposed_inside_its_own_destroy()
        {
            _f.PostInline = true;
            var factory = Open();
            var w = _f.Made.Single();

            w.Kill();

            Assert.False(w.IsDisposed);
            Assert.Equal(0, _host.Count);
            Assert.Equal(1, factory.Created.Single().Disposed);
            Assert.Empty(_f.Errors);
        }

        [Fact]
        public void The_end_of_a_move_saves_the_placement_and_a_failing_store_is_logged()
        {
            Open();
            var w = _f.Made.Single();

            w.EndMove();

            var saved = Assert.Single(_f.Written);
            Assert.Equal("stationx", saved.Module);
            Assert.Equal(MonitorLayout.KeyOf(_f.Windows.MonitorList), saved.Record.LayoutKey);

            _f.WriteThrows = true;
            w.EndMove();
            Assert.Single(_f.Errors);
        }

        [Fact]
        public void A_destroyed_window_is_cleaned_up_once_and_its_dispose_is_posted()
        {
            var factory = Open();
            var w = _f.Made.Single();

            w.Kill();

            Assert.Equal(0, _host.Count);
            Assert.Equal(1, factory.Created.Single().Disposed);
            var post = Assert.Single(_f.Posted);
            Assert.False(w.IsDisposed);
            post();
            Assert.True(w.IsDisposed);
            Assert.Equal(1, factory.Created.Single().Disposed);

            Open();
            Assert.Equal(2, _f.Made.Count);
        }

        [Fact]
        public void A_content_that_throws_on_dispose_is_logged_and_cleanup_goes_on()
        {
            var factory = Open();
            factory.Created.Single().Throws = true;

            _f.Made.Single().Kill();

            Assert.Equal(0, _host.Count);
            Assert.Single(_f.Errors);
            Assert.Single(_f.Posted);
        }

        [Fact]
        public void CloseAll_closes_only_its_module_and_logs_the_reason()
        {
            Open("stationx");
            Open("rebarx");

            _host.CloseAll("stationx", "switched off");

            Assert.Equal(1, _host.Count);
            Assert.False(_f.Made[0].IsHandleCreated);
            Assert.False(_f.Made[1].IsDisposed);
            Assert.Single(_f.Posted);
            Assert.Contains(_f.Infos, i => i.Contains("switched off"));
        }

        [Fact]
        public void A_content_that_closes_another_window_during_shutdown_leaves_each_content_disposed_once()
        {
            var a = Open("stationx");
            var b = Open("rebarx");
            a.Created.Single().OnDispose = () => _f.Made[1].Kill();

            _host.Shutdown();

            Assert.Equal(1, a.Created.Single().Disposed);
            Assert.Equal(1, b.Created.Single().Disposed);
            Assert.Equal(0, _host.Count);
        }

        [Fact]
        public void Shutdown_disposes_every_window_releases_the_workbooks_last_and_runs_once()
        {
            var a = Open("stationx");
            var b = Open("rebarx");
            b.Created.Single().Throws = true;

            _host.Shutdown();

            Assert.All(_f.Made, w => Assert.True(w.IsDisposed));
            Assert.Equal(1, a.Created.Single().Disposed);
            Assert.Equal(1, b.Created.Single().Disposed);
            Assert.Equal("release-all", _trail.Last());
            Assert.Equal(0, _host.Count);
            Assert.Empty(_f.Posted);
            Assert.Contains(_f.Infos, i => i.Contains("2 shell window") && i.Contains("0 waiting edit"));

            _host.Shutdown();
            Assert.Equal(1, _f.ReleaseAllCalls);
            Assert.Throws<InvalidOperationException>(() => Open());
        }

        [Fact]
        public void With_a_view_the_content_reaches_the_parts_inside_the_block_before_the_window_is_shown()
        {
            var host = HostWithViews();

            var factory = OpenOn(host);

            Assert.Equal(new[] { "resolve", "enter", "create", "content", "view", "view-show", "show", "leave" }, _trail);
            var view = Assert.Single(_views);
            var w = _f.Made.Single();
            Assert.Same(w, view.Window);
            // The frame and the root are on the window before the view shows the content, and both before the window shows.
            Assert.Same(view.FrameHook, view.FrameAtShow);
            Assert.Same(w, view.RootParentAtShow);
            Assert.False(view.ShownAtShow);
            Assert.Same(view.FrameHook, w.Frame);
            Assert.Same(w, view.RootControl.Parent);
            Assert.Equal(DockStyle.Fill, view.RootControl.Dock);
            var content = factory.Created.Single();
            Assert.Same(content.Drawn, view.ShownContent);
            Assert.Same(content, view.ShownBodies);
            Assert.Equal("StationX", view.ShownInfo.ProductName);
            Assert.Equal("\u25C6", view.ShownInfo.Glyph);
            Assert.Equal("Book1.xlsx", view.ShownInfo.WorkbookName);
            Assert.Equal(1, host.Count);
        }

        [Fact]
        public void A_factory_with_no_glyph_shows_none_and_the_catalogue_names_the_product()
        {
            var host = HostWithViews();
            var factory = new Factory(_f, "rebarx") { Glyph = null };

            host.ForModule("rebarx", ProductOf("rebarx")).OpenOrActivate(factory, _book);

            Assert.Null(_views.Single().ShownInfo.Glyph);
            Assert.Equal("RebarX", _views.Single().ShownInfo.ProductName);
        }

        private static readonly TableSchema Piles = new TableSchema("piles", "Piles", new[] { "Pile" }, new[]
        {
            new ColumnSpec("Pile", ColumnType.Text, true),
        }, new TableSheetLayout("Piles"));

        [Fact]
        public void A_table_is_asked_of_the_view_from_its_show_on_before_the_session_is_held()
        {
            // The ordering trap (R4, #310): the content is made before the view, and the view's Show makes the first page's
            // body before the window is held; the context reaches the view from the moment it is made.
            Factory factory = null;
            var host = HostWithViews(v => v.DuringShow = () => factory.Context.CreateTable(Piles));
            factory = new Factory(_f, "rebarx");

            host.ForModule("rebarx", ProductOf("rebarx")).OpenOrActivate(factory, _book);

            Assert.Same(Piles, _views.Single().TablesAsked.Single());
            Assert.True(_f.Trail.IndexOf("view-table") > _f.Trail.IndexOf("view-show"));
            factory.Context.CreateTable(Piles);
            Assert.Equal(2, _views.Single().TablesAsked.Count);
            Assert.Throws<ArgumentNullException>(() => factory.Context.CreateTable(null));
        }

        [Fact]
        public void A_table_asked_while_the_content_is_made_is_refused_as_the_view_is_not_made_yet()
        {
            var host = HostWithViews();
            Exception refused = null;
            var factory = new Factory(_f, "rebarx")
            {
                DuringCreate = c => refused = Record.Exception(() => c.CreateTable(Piles)),
            };

            host.ForModule("rebarx", ProductOf("rebarx")).OpenOrActivate(factory, _book);

            Assert.IsType<InvalidOperationException>(refused);
            Assert.Empty(_views.Single().TablesAsked);
        }

        [Fact]
        public void Without_a_view_a_table_is_refused()
        {
            var factory = Open();

            Assert.Throws<InvalidOperationException>(() => factory.Context.CreateTable(Piles));
        }

        private sealed class NumbersFakes : Fakes, IHostTableNumbers
        {
            public TableNumberFormat TableNumbers { get; set; }
        }

        [Fact]
        public void A_window_s_tables_read_and_show_numbers_with_the_host_s_signs()
        {
            // Signs no culture has, so that Windows' own never pass for the host's.
            var signs = new NumberFormatInfo { NumberDecimalSeparator = "|", NumberGroupSeparator = "~" };
            var f = new NumbersFakes { OwnerHandle = _owner.Handle, TableNumbers = new TableNumberFormat(() => signs) };
            var host = new ShellHost(f, f.Windows, f, f, 600, 400, owner => f.NewWindow(owner),
                window => new WindowView(window, WindowTheme.From(PackRegistry.ClayLight), new Window.DrawnFrameTests.FakeApi()));
            var factory = new Factory(f, "rebarx");
            try
            {
                host.ForModule("rebarx", ProductOf("rebarx")).OpenOrActivate(factory, _book);

                Assert.Same(signs, factory.Context.CreateTable(Piles).NumberFormat);
            }
            finally
            {
                foreach (var w in f.Made) w.Dispose();
            }
        }

        [Fact]
        public void CreateCanvas_forwards_to_the_view()
        {
            // The ordering trap, as a table's: the view's Show makes the first page's body, which may ask for a canvas.
            Factory factory = null;
            var host = HostWithViews(v => v.DuringShow = () => factory.Context.CreateCanvas("Cage"));
            factory = new Factory(_f, "rebarx");

            host.ForModule("rebarx", ProductOf("rebarx")).OpenOrActivate(factory, _book);

            View view = _views.Single();
            Assert.Equal(new[] { "Cage" }, view.CanvasesAsked);
            Assert.True(_f.Trail.IndexOf("view-canvas") > _f.Trail.IndexOf("view-show"));
            // The context hands back the view's own canvas, and asks with the caption it was given.
            DrawingCanvas canvas = factory.Context.CreateCanvas("Piles");
            Assert.Same(view.CanvasesMade.Last(), canvas);
            Assert.Equal(new[] { "Cage", "Piles" }, view.CanvasesAsked);
            Assert.Throws<ArgumentNullException>(() => factory.Context.CreateCanvas(null));
            Assert.Equal(2, view.CanvasesAsked.Count);
        }

        [Fact]
        public void CreateCanvas_without_a_view_throws_InvalidOperationException()
        {
            var factory = Open();

            Assert.Throws<InvalidOperationException>(() => factory.Context.CreateCanvas("Cage"));

            // Nor while the content is made, before the view is: a canvas is asked for from a page's or a tab's body.
            Exception refused = null;
            var host = HostWithViews();
            host.ForModule("rebarx", ProductOf("rebarx")).OpenOrActivate(
                new Factory(_f, "rebarx") { DuringCreate = c => refused = Record.Exception(() => c.CreateCanvas("Cage")) }, _book);

            Assert.IsType<InvalidOperationException>(refused);
            Assert.Empty(_views.Single().CanvasesAsked);
        }

        [Fact]
        public void Without_a_view_the_window_opens_empty_and_a_redraw_does_nothing()
        {
            var factory = Open();

            Assert.Empty(_f.Made.Single().Controls);
            Assert.Null(_f.Made.Single().Frame);
            factory.Context.Redraw();
            Assert.Equal(1, _host.Count);
        }

        [Fact]
        public void A_content_with_nothing_to_draw_is_refused_and_nothing_is_left_open()
        {
            var host = HostWithViews();
            var factory = new Factory(_f, "stationx") { DrawsNothing = true };

            Assert.Throws<InvalidOperationException>(() => host.ForModule("stationx", ProductOf("stationx")).OpenOrActivate(factory, _book));

            Assert.Empty(_views);
            Assert.Equal(1, factory.Created.Single().Disposed);
            Assert.True(_f.Made.Single().IsDisposed);
            Assert.True(_trail.IndexOf("leave") < _trail.IndexOf("content-dispose"));
            Assert.Equal(0, host.Count);
        }

        [Fact]
        public void Without_a_view_a_content_with_nothing_to_draw_is_still_refused()
        {
            var factory = new Factory(_f, "stationx") { DrawsNothing = true };

            Assert.Throws<InvalidOperationException>(() => _host.ForModule("stationx", "StationX").OpenOrActivate(factory, _book));

            Assert.Equal(1, factory.Created.Single().Disposed);
            Assert.True(_f.Made.Single().IsDisposed);
            Assert.DoesNotContain("show", _trail);
            Assert.Equal(0, _host.Count);
        }

        [Theory]
        [InlineData(null, "g", "Book1.xlsx")]
        [InlineData("", "g", "Book1.xlsx")]
        [InlineData(" ", "g", "Book1.xlsx")]
        [InlineData("StationX", "", "Book1.xlsx")]
        [InlineData("StationX", " ", "Book1.xlsx")]
        [InlineData("StationX", "g", null)]
        [InlineData("StationX", "g", "")]
        [InlineData("StationX", "g", " ")]
        public void The_window_s_names_refuse_an_empty_name_or_glyph(string product, string glyph, string workbook)
        {
            Assert.Throws<ArgumentException>(() => new ShellViewInfo(product, glyph, workbook));
        }

        [Fact]
        public void The_window_s_names_keep_what_they_are_given_and_a_glyph_may_be_null()
        {
            var info = new ShellViewInfo("StationX", null, "Book1.xlsx");

            Assert.Equal("StationX", info.ProductName);
            Assert.Null(info.Glyph);
            Assert.Equal("Book1.xlsx", info.WorkbookName);
            Assert.Equal("g", new ShellViewInfo("StationX", "g", "Book1.xlsx").Glyph);
        }

        [Fact]
        public void A_view_factory_that_makes_no_view_is_refused_and_nothing_is_left_open()
        {
            var host = HostWithViews(nullView: true);
            var factory = new Factory(_f, "stationx");

            Assert.Throws<InvalidOperationException>(() => host.ForModule("stationx", ProductOf("stationx")).OpenOrActivate(factory, _book));

            Assert.Equal(1, factory.Created.Single().Disposed);
            Assert.True(_f.Made.Single().IsDisposed);
            Assert.Equal(0, host.Count);
        }

        [Fact]
        public void A_view_that_fails_to_show_is_disposed_before_the_content_and_nothing_is_left_open()
        {
            var host = HostWithViews(v => v.ShowThrows = true);
            var factory = new Factory(_f, "stationx");

            Assert.Throws<InvalidOperationException>(() => host.ForModule("stationx", ProductOf("stationx")).OpenOrActivate(factory, _book));

            Assert.Equal(1, _views.Single().Disposed);
            Assert.Equal(1, factory.Created.Single().Disposed);
            Assert.True(_trail.IndexOf("view-dispose") < _trail.IndexOf("content-dispose"));
            Assert.DoesNotContain("show", _trail);
            Assert.True(_f.Made.Single().IsDisposed);
            Assert.Equal(0, host.Count);
        }

        [Fact]
        public void A_destroyed_window_disposes_its_view_then_its_content_once()
        {
            var host = HostWithViews();
            var factory = OpenOn(host);

            _f.Made.Single().Kill();

            Assert.Equal(1, _views.Single().Disposed);
            Assert.Equal(1, factory.Created.Single().Disposed);
            Assert.Equal(new[] { "view-dispose", "content-dispose" }, _trail.Skip(_trail.IndexOf("view-dispose")).Take(2));
            Assert.Equal(0, host.Count);
        }

        [Fact]
        public void A_view_that_throws_on_dispose_is_logged_and_the_content_is_still_disposed()
        {
            var host = HostWithViews(v => v.DisposeThrows = true);
            var factory = OpenOn(host);

            host.Shutdown();

            Assert.Equal(1, _views.Single().Disposed);
            Assert.Equal(1, factory.Created.Single().Disposed);
            Assert.True(_trail.IndexOf("view-dispose") < _trail.IndexOf("content-dispose"));
            Assert.Contains(_f.Errors, e => e.Contains("the view"));
            Assert.Equal("release-all", _trail.Last());
        }

        [Fact]
        public void A_redraw_reaches_only_its_own_held_view_inside_the_dpi_block_with_the_open_time_names()
        {
            var host = HostWithViews();
            var early = new List<Exception>();
            var a = new Factory(_f, "stationx") { DuringCreate = c => { try { c.Redraw(); } catch (Exception ex) { early.Add(ex); } } };
            host.ForModule("stationx", ProductOf("stationx")).OpenOrActivate(a, _book);
            var b = OpenOn(host, "rebarx");

            Assert.Empty(early);
            Assert.Empty(_views[0].Redraws);

            a.Context.Redraw();

            Assert.Equal(new[] { "enter", "view-redraw", "leave" }, _trail.Skip(_trail.Count - 3));
            var info = Assert.Single(_views[0].Redraws);
            Assert.Equal("StationX", info.ProductName);
            Assert.Equal("\u25C6", info.Glyph);
            Assert.Equal("Book1.xlsx", info.WorkbookName);
            Assert.Empty(_views[1].Redraws);

            _f.Made[0].Kill();
            a.Context.Redraw();
            Assert.Single(_views[0].Redraws);
            b.Context.Redraw();
            Assert.Single(_views[1].Redraws);
        }

        [Fact]
        public void A_tab_asked_for_opens_only_on_its_own_held_view_inside_the_dpi_block()
        {
            // #1318's gate, tests SHOULD-5 (#1287): the shell's context shows a content's tab through its own view, as Redraw.
            var host = HostWithViews();
            var a = OpenOn(host, "stationx");
            var b = OpenOn(host, "rebarx");

            IShellTabs tabs = Assert.IsAssignableFrom<IShellTabs>(a.Context);
            a.Context.ShowTab("drawing");

            Assert.Equal(new[] { "enter", "view-tab", "leave" }, _trail.Skip(_trail.Count - 3));
            Assert.Equal(new[] { "drawing" }, _views[0].TabsOpened);
            Assert.Empty(_views[1].TabsOpened);

            // No tab named opens nothing.
            tabs.ShowTab(null);
            Assert.Single(_views[0].TabsOpened);

            // A window no longer held opens nothing; the other still opens its own.
            _f.Made[0].Kill();
            tabs.ShowTab("drawing");
            Assert.Single(_views[0].TabsOpened);
            b.Context.ShowTab("drawing");
            Assert.Equal(new[] { "drawing" }, _views[1].TabsOpened);
        }

        [Fact]
        public void A_link_asked_for_is_made_by_the_windows_own_view()
        {
            // #1439: without it a content's link falls back to plain words, and nothing says so.
            var host = HostWithViews();
            var a = OpenOn(host, "stationx");
            OpenOn(host, "rebarx");

            Assert.IsAssignableFrom<IShellLinks>(a.Context);
            a.Context.CreateLink("Not drawn: P1 (Error)");

            Assert.Equal(new[] { "Not drawn: P1 (Error)" }, _views[0].LinksAsked);
            Assert.Empty(_views[1].LinksAsked);
            Assert.Throws<ArgumentException>(() => a.Context.CreateLink(" "));
        }

        [Fact]
        public void A_page_asked_for_opens_only_on_its_own_held_view_inside_the_dpi_block()
        {
            // As a tab: an Issues row's press opens its finding's page through its own window (#1438).
            var host = HostWithViews();
            var a = OpenOn(host, "stationx");
            var b = OpenOn(host, "rebarx");

            IShellPages pages = Assert.IsAssignableFrom<IShellPages>(a.Context);
            a.Context.ShowPage("piles");
            Assert.Equal(new[] { "enter", "view-page", "leave" }, _trail.Skip(_trail.Count - 3));
            Assert.Equal(new[] { "piles" }, _views[0].PagesOpened);
            Assert.Empty(_views[1].PagesOpened);

            // No page named opens nothing, nor does a window no longer held; the other still opens its own.
            pages.ShowPage(null);
            _f.Made[0].Kill();
            pages.ShowPage("piles");
            Assert.Single(_views[0].PagesOpened);
            b.Context.ShowPage("cage");
            Assert.Equal(new[] { "cage" }, _views[1].PagesOpened);
        }

        [Fact]
        public void The_account_is_read_from_the_host_at_the_open_and_again_at_each_redraw()
        {
            // B2 (#807): the open shows who is signed in then, and a redraw shows who is signed in now.
            var host = HostWithViews();
            _f.AccountNow = new ShellAccount("Fixture User", "Premium");
            var factory = OpenOn(host);

            var shown = _views.Single().ShownInfo.Account;
            Assert.Equal("Fixture User", shown.Name);
            Assert.Equal("Premium", shown.Plan);

            // A different account, so a redraw that read the host but dropped what it read would show (tests SHOULD-3).
            _f.AccountNow = new ShellAccount("Fixture User", "Premium (Grace)");
            factory.Context.Redraw();

            Assert.Equal("Premium (Grace)", Assert.Single(_views.Single().Redraws).Account.Plan);
            Assert.Equal(2, _f.AccountReads);

            _f.AccountNow = null;
            factory.Context.Redraw();
            Assert.Null(_views.Single().Redraws.Last().Account);
        }

        [Fact]
        public void An_account_read_that_throws_is_logged_and_the_window_opens_with_nobody_signed_in()
        {
            var host = HostWithViews();
            _f.AccountThrows = true;

            OpenOn(host);

            Assert.Null(_views.Single().ShownInfo.Account);
            Assert.Equal(1, host.Count);
            Assert.Contains(_f.Errors, e => e.Contains("signed in"));
        }

        [Fact]
        public void A_changed_account_redraws_every_open_window_with_it()
        {
            // The #922 gate: B2 follows the licence as the ribbon does, not only the account read at the open.
            var host = HostWithViews();
            _f.AccountNow = new ShellAccount("Fixture User", "Checking\u2026");
            OpenOn(host, "stationx");
            OpenOn(host, "rebarx");
            _f.AccountNow = new ShellAccount("Fixture User", "Premium");

            host.AccountChanged();

            Assert.Equal(2, _views.Count);
            Assert.All(_views, v => Assert.Equal("Premium", Assert.Single(v.Redraws).Account.Plan));
        }

        [Fact]
        public void A_window_redrawn_since_the_change_does_not_hide_it_from_the_others()
        {
            // The #922 gate, round 2: the shown account is each window's, so one window drawn after the licence moved
            // leaves the others still to be redrawn.
            var host = HostWithViews();
            _f.AccountNow = new ShellAccount("Fixture User", "Checking\u2026");
            var first = OpenOn(host, "stationx");
            OpenOn(host, "rebarx");
            _f.AccountNow = new ShellAccount("Fixture User", "Premium");
            first.Context.Redraw();

            host.AccountChanged();

            Assert.Single(_views[0].Redraws);
            Assert.Equal("Premium", Assert.Single(_views[1].Redraws).Account.Plan);
        }

        [Fact]
        public void Another_name_on_the_same_plan_is_a_change()
        {
            // Tests round 2, SHOULD-3: another user signing in on the same plan is redrawn, not taken for the same account.
            var host = HostWithViews();
            _f.AccountNow = new ShellAccount("Fixture User", "Premium");
            OpenOn(host);
            _f.AccountNow = new ShellAccount("Second Fixture", "Premium");

            host.AccountChanged();

            Assert.Equal("Second Fixture", Assert.Single(_views.Single().Redraws).Account.Name);
        }

        [Fact]
        public void A_window_whose_redraw_throws_is_logged_and_the_others_are_still_redrawn()
        {
            // Tests round 2, SHOULD-2: AccountChanged never throws, and one failing window does not stop the rest.
            var host = HostWithViews();
            _f.AccountNow = new ShellAccount("Fixture User", "Checking\u2026");
            OpenOn(host, "stationx");
            OpenOn(host, "rebarx");
            _views[0].RedrawThrows = true;
            _f.AccountNow = new ShellAccount("Fixture User", "Premium");

            host.AccountChanged();

            Assert.Empty(_views[0].Redraws);
            Assert.Equal("Premium", Assert.Single(_views[1].Redraws).Account.Plan);
            Assert.Contains(_f.Errors, e => e.Contains("'stationx'") && e.Contains("new account"));

            // It kept its old account, so the next change tries it again.
            _views[0].RedrawThrows = false;
            host.AccountChanged();
            Assert.Equal("Premium", Assert.Single(_views[0].Redraws).Account.Plan);
        }

        [Fact]
        public void An_account_change_whose_post_fails_is_logged_and_never_throws()
        {
            var host = HostWithViews();
            OpenOn(host);
            _f.OnUiThread = false;
            _f.PostThrows = true;

            host.AccountChanged();

            Assert.Contains(_f.Errors, e => e.Contains("Following a new account failed"));
        }

        [Fact]
        public void An_account_that_has_not_changed_redraws_nothing()
        {
            var host = HostWithViews();
            _f.AccountNow = new ShellAccount("Fixture User", "Premium");
            OpenOn(host);
            _f.AccountNow = new ShellAccount("Fixture User", "Premium");

            host.AccountChanged();

            Assert.Empty(_views.Single().Redraws);
        }

        [Fact]
        public void A_signed_out_account_redraws_the_window_with_nobody()
        {
            var host = HostWithViews();
            _f.AccountNow = new ShellAccount("Fixture User", "Premium");
            OpenOn(host);
            _f.AccountNow = null;

            host.AccountChanged();

            Assert.Null(Assert.Single(_views.Single().Redraws).Account);
        }

        [Fact]
        public void An_account_change_off_the_UI_thread_is_posted_there_first()
        {
            var host = HostWithViews();
            _f.AccountNow = new ShellAccount("Fixture User", "Premium");
            OpenOn(host);
            _f.AccountNow = new ShellAccount("Fixture User", "Offline");
            _f.PostInline = false;
            _f.Posted.Clear();
            _f.OnUiThread = false;

            host.AccountChanged();

            Assert.Empty(_views.Single().Redraws);
            Assert.Single(_f.Posted);
            _f.OnUiThread = true;
            _f.Posted.Single()();
            Assert.Equal("Offline", Assert.Single(_views.Single().Redraws).Account.Plan);
        }

        [Fact]
        public void An_account_change_with_no_window_open_or_after_the_shutdown_reads_nothing()
        {
            var host = HostWithViews();
            host.AccountChanged();
            Assert.Equal(0, _f.AccountReads);

            OpenOn(host);
            host.Shutdown();
            int reads = _f.AccountReads;
            _f.AccountNow = new ShellAccount("Fixture User", "Premium");
            host.AccountChanged();
            Assert.Equal(reads, _f.AccountReads);
        }

        [Fact]
        public void An_account_change_whose_read_throws_never_throws_and_shows_nobody()
        {
            var host = HostWithViews();
            _f.AccountNow = new ShellAccount("Fixture User", "Premium");
            OpenOn(host);
            _f.AccountThrows = true;

            host.AccountChanged();

            Assert.Null(Assert.Single(_views.Single().Redraws).Account);
            Assert.Contains(_f.Errors, e => e.Contains("signed in"));
        }

        [Theory]
        [InlineData(null, "Premium")]
        [InlineData("", "Premium")]
        [InlineData(" ", "Premium")]
        [InlineData("Fixture User", "")]
        [InlineData("Fixture User", " ")]
        public void An_account_refuses_an_empty_name_or_plan(string name, string plan)
        {
            Assert.Throws<ArgumentException>(() => new ShellAccount(name, plan));
        }

        [Fact]
        public void An_account_keeps_its_words_trimmed_and_a_plan_may_be_null()
        {
            var account = new ShellAccount("  Fixture User ", " Premium (Grace) ");

            Assert.Equal("Fixture User", account.Name);
            Assert.Equal("Premium (Grace)", account.Plan);
            Assert.Null(new ShellAccount("Fixture User", null).Plan);
            Assert.Null(new ShellViewInfo("StationX", null, "Book1.xlsx").Account);
            Assert.Same(account, new ShellViewInfo("StationX", null, "Book1.xlsx", account).Account);
        }
    }
}
