using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using mbi.platform.projects;
using mbi.window.core;

namespace mbi.window.pages
{
    public sealed partial class ProjectPlaces
    {
        private readonly List<string> _recentFiles = new List<string>();
        private readonly Dictionary<string, PageAction> _recentButtons = new Dictionary<string, PageAction>();

        private void Remember(OpenProject project)
        {
            string path = project.Path;
            if (path == null) return;
            _recentFiles.RemoveAll(old => StringComparer.OrdinalIgnoreCase.Equals(old, path));
            _recentFiles.Insert(0, path);
            if (_recentFiles.Count > 8) _recentFiles.RemoveAt(8);
        }

        /// <summary>Actual open and recovered projects followed by other files used in this window.</summary>
        public IReadOnlyList<PageAction> Recent
        {
            get
            {
                var items = new List<PageAction>();
                void Add(string id, string label, Action run)
                {
                    if (!_recentButtons.TryGetValue(id, out var button) || button.Label != label)
                        _recentButtons[id] = button = new PageAction(id, label, "folder", new ButtonAction(run));
                    items.Add(button);
                }
                foreach (var item in _all.AsEnumerable().Reverse().Take(8))
                    Add("recent." + item.Project.Key, item.Title, () => _window.Show(item.Project));
                foreach (string path in _recentFiles.Where(path => !_all.Any(p =>
                    StringComparer.OrdinalIgnoreCase.Equals(path, p.Project.Path))).Take(8 - items.Count))
                    Add("recent.file." + path, FileOf(path), () => { Begun(); OpenFile(path); });
                foreach (var id in _recentButtons.Keys.Except(items.Select(i => i.Id)).ToArray()) _recentButtons.Remove(id);
                return items;
            }
        }

        /// <summary>Creates a separate project and presents it only after its starting inputs are ready.</summary>
        public void StartNew(Action<OpenProject> initialize)
        {
            if (_isDisposed) return;
            Begun();
            _asked++;
            var opened = _projects.Make(_projects.Products.First(p => p.Format != null));
            if (opened.Project != null)
            {
                try { initialize(opened.Project); }
                catch (Exception error) when (!(error is OutOfMemoryException))
                {
                    _projects.Close(opened.Project);
                    StartFailed(error.Message);
                    return;
                }
            }
            Told(opened, "");
        }

        /// <summary>Choose a source workbook. Cancellation or failure never opens or changes a project.</summary>
        public void StartFromFile(Func<string, Action<OpenProject>> prepare)
        {
            _window.AskWhatToOpen(path =>
            {
                if (path == null || _isDisposed) return;
                Begun();
                int request = ++_asked;
                var progress = new PageBanner("welcome.reading", "Reading " + FileOf(path) + "…");
                _banners.RemoveAll(b => b.Id == progress.Id);
                _banners.Add(progress);
                Tell();
                Task.Run(() => prepare(path)).ContinueWith(done => _window.Post(() =>
                {
                    if (_isDisposed) return;
                    _banners.Remove(progress);
                    var error = done.Exception?.GetBaseException();
                    if (request != _asked) { Tell(); return; }
                    if (error != null || done.IsCanceled) StartFailed(error?.Message ?? "Reading was cancelled.");
                    else StartNew(done.Result);
                }), TaskScheduler.Default);
            });
        }

        private void StartFailed(string message)
        {
            _banners.Add(new PageBanner(NotOpenedId + "start", message, BannerKind.Warning));
            Tell();
        }
    }
}
