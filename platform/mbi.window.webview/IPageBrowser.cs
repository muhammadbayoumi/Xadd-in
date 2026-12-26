using System;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace mbi.window.webview
{
    /// <summary>One browser that shows the page, as <see cref="WebPage"/> needs it. Its events can come from inside the browser's own call.</summary>
    internal interface IPageBrowser : IDisposable
    {
        /// <summary>What is put in the window.</summary>
        Control Control { get; }

        /// <summary>The page sent something: the address of the document that sent it, and the JSON text.</summary>
        event Action<string, string> Sent;

        /// <summary>A process ended, and this brings the page back. Never <see cref="PageRepair.None"/>.</summary>
        event Action<PageRepair> Ended;

        /// <summary>Starts the browser and loads the page from its start address. It fails where the browser cannot start.</summary>
        Task OpenAsync();

        /// <summary>Loads the page again.</summary>
        void Reload();

        /// <summary>Sends the page a message, one JSON object.</summary>
        void Post(string message);
    }
}
