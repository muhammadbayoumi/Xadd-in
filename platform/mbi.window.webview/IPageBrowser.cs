using System;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace mbi.window.webview
{
    /// <summary>
    /// One browser that shows the page, as <see cref="WebPage"/> needs it. <see cref="Sent"/> can come from inside the
    /// browser's own call. Work done in there can block the browser, so <see cref="WebPage"/> always posts it to the window
    /// first.
    /// </summary>
    internal interface IPageBrowser : IDisposable
    {
        /// <summary>What is put in the window.</summary>
        Control Control { get; }

        /// <summary>The page sent something: the address of the document that sent it, and the JSON text.</summary>
        event Action<string, string> Sent;

        /// <summary>Starts the browser and loads the page from its start address.</summary>
        Task OpenAsync();

        /// <summary>Sends the page a message, one JSON object.</summary>
        void Post(string message);
    }
}
