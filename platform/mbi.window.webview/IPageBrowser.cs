using System;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace mbi.window.webview
{
    /// <summary>
    /// One browser that shows the page, as <see cref="WebPage"/> needs it. Its events can come from inside the
    /// browser's own call. Work done in there can block the browser, so <see cref="WebPage"/> always posts it to the window
    /// first.
    /// </summary>
    internal interface IPageBrowser : IDisposable
    {
        /// <summary>What is put in the window.</summary>
        Control Control { get; }

        /// <summary>The page sent something: the address of the document that sent it, and the JSON text.</summary>
        event Action<string, string> Sent;

        /// <summary>A process ended, and this brings the page back. Never <see cref="PageRepair.None"/>.</summary>
        event Action<PageRepair> Ended;

        /// <summary>Starts the browser and loads the page from its start address.</summary>
        Task OpenAsync();

        /// <summary>Loads the page again from its start address, also where its process ended before it had loaded.</summary>
        void Reload();

        /// <summary>Asks the browser whether it still answers, at each turn of the wait for the page. It never waits for the answer.</summary>
        void Ask();

        /// <summary>
        /// Asks with a question of its own, also while an older one is open: from here <see cref="Answered"/> speaks of this one. The answer
        /// to an older one can be under way still from a browser that has hung since.
        /// </summary>
        void AskAnew();

        /// <summary>Whether the last question was answered; true where none was asked, as before the browser has opened.</summary>
        bool Answered { get; }

        /// <summary>
        /// Asks the page itself whether its script still runs. The browser answers for itself alone: it does so too while a script of the page
        /// never ends. It never waits for the answer.
        /// </summary>
        void AskPage();

        /// <summary>Whether the last question to the page was answered; true where none was asked.</summary>
        bool PageAnswered { get; }

        /// <summary>
        /// Whether its process has ended. <see cref="Ended"/> tells that too, but on a busy computer WebView2 raises it as late as a minute after.
        /// </summary>
        bool HasGone { get; }

        /// <summary>Whether it has missed five turns, and still has not answered.</summary>
        bool Hangs { get; }

        /// <summary>The browser was waited for long enough: disposing it ends its process first, unless it answers by then.</summary>
        void TakeAsHung();

        /// <summary>Sends the page a message, one JSON object.</summary>
        void Post(string message);
    }
}
