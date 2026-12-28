using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.CompilerServices;
using System.Runtime.Serialization.Json;
using System.Text;
using System.Xml;
using System.Xml.Linq;
using mbi.platform.editing;
using mbi.platform.hosting;
using mbi.platform.modules;
using mbi.platform.validation;
using mbi.window.core;
using mbi.window.pages;
using mbi.window.web;
using Xunit;

namespace Window.Web.Tests
{
    public sealed class FrameRulesTests : IDisposable
    {
        private readonly WindowRegions regions = new(1100, true, KeptParts.Install, _ => { });
        private readonly Queue<Action> later = new();
        private readonly List<string> sent = new();
        private readonly WindowFrame frame;
        private readonly Project project = new("first", "page");
        private readonly SideTab first = new("first-tab", "First");
        private readonly SideTab second = new("second-tab", "Second");

        public FrameRulesTests() => frame = new WindowFrame(sent.Add, later.Enqueue, regions);
        public void Dispose() => frame.Dispose();

        private string Refresh()
        {
            Assert.NotEmpty(later);
            while (later.Count != 0) later.Dequeue()();
            return sent.Last();
        }

        private void Show(Project source)
        {
            frame.Add(source.Frame);
            frame.ShowPane(true);
            Refresh();
        }

        [Fact]
        public void Content_changed_alone_rereads_the_open_tab()
        {
            project.SetTabs(first);
            Show(project);
            Assert.Equal(new[] { "page", first.Id }, project.Reads);
            project.Reads.Clear();
            project.SetTabs(first, second);
            Refresh();
            Assert.Equal(new[] { "page", first.Id }, project.Reads);
        }

        [Fact]
        public void Content_changed_elsewhere_leaves_both_bodies_fresh()
        {
            project.SetTabs(first);
            Show(project);
            var other = new Project("other", "page");
            frame.Add(other.Frame);
            Refresh();
            project.Reads.Clear();
            other.SetTabs(second);
            Refresh();
            Assert.Empty(project.Reads);
            Assert.Empty(other.Reads);

            Assert.True(frame.Remove(other.Key));
            Refresh();
            other.SetTabs(first);
            Assert.Empty(later);
            frame.Changed();
            Refresh();
            Assert.Empty(project.Reads);
        }

        [Fact]
        public void Closing_the_last_project_clears_the_page_and_pane()
        {
            project.SetTabs(first);
            Show(project);
            Assert.True(regions.SidePaneOpen);
            Assert.True(frame.Remove(project.Key));
            string empty = Refresh();
            Assert.Contains("\"open\":null", empty);
            Assert.Contains("\"page\":null", empty);
            Assert.Contains("\"tabs\":[]", empty);
            Assert.False(regions.SidePaneOpen);
            Assert.False(frame.ShowTab(first.Id));
            frame.Add(new Project("next", "new").Frame);
            Assert.Contains("\"page\":\"new\"", Refresh());
        }

        [Fact]
        public void Opens_with_tab_overrides_the_first_active_tab()
        {
            var named = new Project("named", "page", second.Id, first, second);
            Show(named);
            Assert.Contains("\"tab\":\"second-tab\"", sent.Last());
            Assert.Equal(new[] { "page", second.Id }, named.Reads);
        }

        [Fact]
        public void The_first_active_tab_wins_in_content_order()
        {
            project.SetTabs(new SideTab("off", "Off", inactive: InactiveReason.NotDecided), second, first);
            Show(project);
            Assert.Contains("\"tab\":\"second-tab\"", sent.Last());
            Assert.Equal(new[] { "page", second.Id }, project.Reads);
        }

        [Fact]
        public void Dispose_removes_project_and_region_listeners()
        {
            var other = new Project("other", "page");
            var disposed = ListenThenDispose(regions, project, other);
            Assert.Equal(0, project.Listeners);
            Assert.Equal(0, other.Listeners);
            // A remaining Changed handler would keep the frame alive through regions.
            GC.Collect();
            Assert.False(disposed.IsAlive);
            GC.KeepAlive(regions);
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        private static WeakReference ListenThenDispose(WindowRegions regions, params Project[] projects)
        {
            using var listening = new WindowFrame(_ => { }, _ => { }, regions);
            foreach (var source in projects)
            {
                listening.Add(source.Frame);
                Assert.Equal(4, source.Listeners);
            }
            return new WeakReference(listening);
        }

        [Fact]
        public void A_missing_choice_stays_forgotten_when_the_tab_returns()
        {
            project.SetTabs(first, second);
            Show(project);
            Assert.True(frame.ShowTab(second.Id));
            Assert.Contains("\"tab\":\"second-tab\"", Refresh());
            project.SetTabs(first);
            Assert.Contains("\"tab\":\"first-tab\"", Refresh());
            project.SetTabs(first, second);
            Assert.Contains("\"tab\":\"first-tab\"", Refresh());
        }

        [Fact]
        public void Returning_to_content_reads_the_page_again()
        {
            frame.Add(project.Frame);
            Refresh();
            Assert.Single(project.Reads);
            project.SetState(PageState.Empty);
            Refresh();
            Assert.Single(project.Reads);
            project.SetState(PageState.Content);
            Refresh();
            Assert.Equal(new[] { "page", "page" }, project.Reads);
        }

        [Fact]
        public void Remove_leaves_disposal_to_the_owner()
        {
            frame.Add(project.Frame);
            Refresh();
            Assert.True(frame.Remove(project.Key));
            Refresh();
            Assert.False(project.Disposed);
        }

        [Fact]
        public void History_distinguishes_two_splits_of_the_same_text()
        {
            // Both pairs give a::c when joined, and a:::c with a colon between the ids.
            var left = new Project("a", "::c");
            var right = new Project("a:", ":c");
            frame.Add(left.Frame);
            frame.Add(right.Frame);
            Assert.Contains("\"project\":\"a\",\"page\":\"::c\"", Refresh());
            Assert.True(frame.Open(right.Key, ":c"));
            string json = Refresh();
            Assert.Contains("\"project\":\"a:\",\"page\":\":c\"", json);
            using var reader = JsonReaderWriterFactory.CreateJsonReader(Encoding.UTF8.GetBytes(json), XmlDictionaryReaderQuotas.Max);
            int back = (int)XElement.Load(reader).Element("back").Element("press");
            Assert.Equal(FrameAnswer.Done, frame.Receive(PageMessage.Read(
                WebMessages.Message("press").Add("button", back).Add("confirmed", false).ToString())));
            Assert.Contains("\"project\":\"a\",\"page\":\"::c\"", Refresh());
        }

        private sealed class Project : IProject, IProductPages
        {
            private readonly WindowPage page;
            public Project(string key, string id, string opensWithTab = null, params SideTab[] tabs)
            {
                Key = key;
                page = new WindowPage(id, "Page", opensWithTab: opensWithTab);
                SetTabs(tabs);
                Frame = new FrameProject(this, this, Array.Empty<string>());
            }

            public FrameProject Frame { get; }
            public WindowContent Content { get; private set; }
            public List<string> Reads { get; } = new();
            public bool Disposed { get; private set; }
            public event Action ContentChanged;
            public event Action StatusChanged;
            public event Action<PagePlace> Going;
            public event Action<string> BodyChanged;
            public int Listeners => new Delegate[] { ContentChanged, StatusChanged, Going, BodyChanged }
                .Sum(handler => handler?.GetInvocationList().Length ?? 0);

            public void SetTabs(params SideTab[] tabs)
            {
                Content = new WindowContent(new[] { new PageGroup("group", "Group", PageGroupKind.Module,
                    new[] { new PageElement("element", "Element", new[] { page }) }) }, tabs);
                ContentChanged?.Invoke();
            }

            public void SetState(PageState state)
            {
                page.State = state;
                StatusChanged?.Invoke();
            }

            public PageData Body(string id)
            {
                Reads.Add(id);
                return new StartBody("Body");
            }

            public void Dispose() => Disposed = true;
            public PagePlace PlaceOf(string tableId, RowSnapshot row) => null;
            public void Opened(string pageId) { }
            public void Typing(TypedRow row) { }
            public string Key { get; }
            public string Name => Key;
            public string ReadOnlyReason => null;
            public EditService Edits => throw new NotSupportedException();
            public IContentHasher Hasher => throw new NotSupportedException();
            public IFindingsView Findings => throw new NotSupportedException();
            public void Check() => throw new NotSupportedException();
            public mbi.platform.projects.ProjectFileResults Results => throw new NotSupportedException();
            public ReadResult ReadResults(TableSchema schema) => throw new NotSupportedException();
            public ResultSheetsWrite WriteResults(ResultSheetSet results, string inputFingerprint) => throw new NotSupportedException();
        }
    }
}
