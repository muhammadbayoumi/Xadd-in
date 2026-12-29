using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using System.Windows.Forms;
using mbi.window.webview;

namespace Window.WebView.Tests
{
    /// <summary>A browser of the tests' own: it remembers what it was told, and says what a test gives it.</summary>
    internal sealed class FakeBrowser : IPageBrowser
    {
        private readonly FakeWindows _windows;
        private readonly Func<Task> _opening;
        private readonly Func<Exception> _refusal;

        public FakeBrowser(FakeWindows windows, Func<Task> opening = null, Func<Exception> refusal = null)
        {
            _windows = windows;
            _opening = opening ?? (() => Task.CompletedTask);
            _refusal = refusal ?? (() => null);
            windows.Ask("Make");
        }

        public List<string> Did { get; } = new List<string>();

        public Control Control { get; } = new TextBox();

        public event Action<string, string> Sent;

        public event Action<PageRepair> Ended;

        public Task OpenAsync()
        {
            _windows.Ask("Open");
            Did.Add("open");
            return _opening();
        }

        public int Asked { get; private set; }

        public void Ask() => Asked++;

        /// <summary>It has hung since its last answer.</summary>
        public bool HungSince { get; set; }

        public void AskAnew()
        {
            Asked++;
            if (HungSince) Answered = false;
        }

        public bool Answered { get; set; } = true;

        public int PageAsked { get; private set; }

        /// <summary>The page's script never ends, so it answers no question from here on.</summary>
        public bool PageHangs { get; set; }

        public void AskPage()
        {
            PageAsked++;
            PageAnswered = !PageHangs;
        }

        public bool PageAnswered { get; private set; } = true;

        public void AnswerPage() => PageAnswered = true;

        public bool Hangs { get; set; }

        public bool HasGone { get; set; }

        public void TakeAsHung() => Did.Add("hung");

        public void Reload() => Take("reload");

        public void Post(string message) => Take(message);

        private void Take(string what)
        {
            if (_refusal() != null) throw _refusal();
            Did.Add(what);
        }

        public void Dispose()
        {
            if (_refusal() != null) throw _refusal();
            Did.Add("dispose");
            Control.Dispose();
        }

        public void Send(string json, string source = "https://mbi-window.invalid/index.html") => Sent(source, json);

        public void End(PageRepair repair) => Ended(repair);
    }
}
