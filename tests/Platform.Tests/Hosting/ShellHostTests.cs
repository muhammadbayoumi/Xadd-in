using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;
using mbi.platform;
using mbi.platform.hosting;
using mbi.platform.modules;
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

        private sealed class Fakes : IHostServices, IAnchorSource, IShellSettingsStore, IDpiApi, IUiDispatcher, IModuleLog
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

            // IAnchorSource
            public AnchorResult Resolve(WorkbookRef workbook)
            {
                Trail.Add("resolve");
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

            // IDpiApi
            public IntPtr ContextOf(DpiAwareness awareness) => new IntPtr(-4);

            public IntPtr SetThreadContext(IntPtr context)
            {
                Trail.Add(context == new IntPtr(-4) ? "enter" : "leave");
                return new IntPtr(-2);
            }

            // IUiDispatcher
            public bool IsUiThread => true;
            public void Post(Action action)
            {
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
        }

        private sealed class Content : IShellContent
        {
            public Action OnDispose;
            public int Disposed;
            public bool Throws;

            public void Dispose()
            {
                Disposed++;
                OnDispose?.Invoke();
                if (Throws) throw new InvalidOperationException("content dispose failed");
            }
        }

        private sealed class Factory : IShellContentFactory
        {
            private readonly Fakes _f;
            public readonly List<Content> Created = new List<Content>();
            public IShellContext Context;
            public bool Throws;
            public bool ReturnsNull;

            public Factory(Fakes f, string id)
            {
                _f = f;
                ContentId = id;
            }

            public string ContentId { get; }

            public IShellContent Create(IShellContext context)
            {
                _f.Trail.Add("content");
                Context = context;
                if (Throws) throw new FormatException("factory failed");
                if (ReturnsNull) return null;
                var c = new Content();
                Created.Add(c);
                return c;
            }
        }

        private Factory Open(string module = "stationx", WorkbookRef book = null)
        {
            var factory = new Factory(_f, module);
            _host.ForModule(module).OpenOrActivate(factory, book ?? _book);
            return factory;
        }

        [Fact]
        public void The_constructor_refuses_bad_arguments()
        {
            Assert.Throws<ArgumentNullException>(() => new ShellHost(null, _f.Windows, _f, _f, 600, 400));
            Assert.Throws<ArgumentNullException>(() => new ShellHost(_f, null, _f, _f, 600, 400));
            Assert.Throws<ArgumentNullException>(() => new ShellHost(_f, _f.Windows, null, _f, 600, 400));
            Assert.Throws<ArgumentNullException>(() => new ShellHost(_f, _f.Windows, _f, null, 600, 400));
            Assert.Throws<ArgumentOutOfRangeException>(() => new ShellHost(_f, _f.Windows, _f, _f, 0, 400));
            Assert.Throws<ArgumentOutOfRangeException>(() => new ShellHost(_f, _f.Windows, _f, _f, 600, 0));
            Assert.Throws<ArgumentException>(() => _host.ForModule(""));
        }

        [Fact]
        public void The_facade_checks_its_arguments_and_the_content_id()
        {
            var shell = _host.ForModule("stationx");
            Assert.Throws<ArgumentNullException>(() => shell.OpenOrActivate(null, _book));
            Assert.Throws<ArgumentNullException>(() => shell.OpenOrActivate(new Factory(_f, "stationx"), null));
            Assert.Throws<ArgumentException>(() => shell.OpenOrActivate(new Factory(_f, "rebarx"), _book));
            Assert.Throws<ArgumentException>(() => shell.OpenOrActivate(new Factory(_f, "StationX"), _book));
            Assert.Empty(_f.Made);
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

        [Fact]
        public void A_failing_factory_leaves_nothing_open_and_the_block_left()
        {
            var factory = new Factory(_f, "stationx") { Throws = true };

            Assert.Throws<FormatException>(() => _host.ForModule("stationx").OpenOrActivate(factory, _book));

            Assert.Equal("leave", _trail.Last());
            Assert.True(_f.Made.Single().IsDisposed);
            Assert.Equal(0, _host.Count);
        }

        [Fact]
        public void A_factory_with_no_content_is_refused()
        {
            var factory = new Factory(_f, "stationx") { ReturnsNull = true };

            Assert.Throws<InvalidOperationException>(() => _host.ForModule("stationx").OpenOrActivate(factory, _book));

            Assert.True(_f.Made.Single().IsDisposed);
            Assert.Equal(0, _host.Count);
        }

        [Fact]
        public void A_failing_show_disposes_the_content_and_the_window()
        {
            _f.ShowThrows = true;
            var factory = new Factory(_f, "stationx");

            Assert.Throws<InvalidOperationException>(() => _host.ForModule("stationx").OpenOrActivate(factory, _book));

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
            Assert.Equal(new[] { normal, first }, _f.Windows.Placed);
        }

        [Fact]
        public void Without_a_remembered_placement_the_window_opens_at_the_first_open_place()
        {
            Open();

            var first = PlacementRules.FirstOpen(_f.Windows.MonitorList[0], _f.Windows.PrimaryWorkAreaOrigin(), 600, 400);
            Assert.Equal(new[] { first }, _f.Windows.Placed);
        }

        [Fact]
        public void A_store_that_fails_to_read_opens_at_the_first_open_place_and_is_logged()
        {
            _f.ReadThrows = true;

            Open();

            var first = PlacementRules.FirstOpen(_f.Windows.MonitorList[0], _f.Windows.PrimaryWorkAreaOrigin(), 600, 400);
            Assert.Equal(new[] { first }, _f.Windows.Placed);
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
    }
}
