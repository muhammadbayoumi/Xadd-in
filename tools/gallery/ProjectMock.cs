using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;
using mbi.platform.editing;
using mbi.platform.hosting;
using mbi.platform.validation;
using mbi.window.core;

namespace mbi.gallery
{
    /// <summary>
    /// MOCK, never merged: RebarX's shipped content shown as one project among others, with the host's places (New, Projects,
    /// Save, Open in Excel) in the window's own parts. The pages, tables and drawing are RebarX's own; only the frame around
    /// them is the study's.
    /// </summary>
    internal sealed class ProjectMock : IShellContent
    {
        internal const string ProjectsPage = "projects";
        private readonly IShellContent _inner;
        private readonly Func<Control> _projects;
        private readonly Func<string, Control> _body;

        public ProjectMock(IShellContent inner, WindowContent content, Func<Control> projects = null, Func<string, Control> body = null)
        {
            _inner = inner;
            Content = content;
            _projects = projects;
            _body = body;
        }

        public WindowContent Content { get; }

        public Control CreatePageBody(string pageId) =>
            pageId == ProjectsPage ? _projects?.Invoke() : _body != null ? _body(pageId) : _inner?.CreatePageBody(pageId);

        public Control CreateTabBody(string tabId) => _inner?.CreateTabBody(tabId);

        public Task<FindingSet> ValidateAsync(WorkbookSnapshot snapshot, CancellationToken cancellation) =>
            _inner == null ? Task.FromResult(FindingSet.Empty) : _inner.ValidateAsync(snapshot, cancellation);

        public void Dispose() => _inner?.Dispose();

        internal static PageAction Do(string id, string label, string glyph = null, bool on = true, bool primary = false) =>
            new PageAction(id, label, glyph, new ButtonAction((Action)(() => { }), () => on, emphasis: primary ? ButtonEmphasis.Primary : ButtonEmphasis.Secondary));
    }
}
