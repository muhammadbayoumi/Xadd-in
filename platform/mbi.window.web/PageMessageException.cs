using System;

namespace mbi.window.web
{
    /// <summary>Explains why the window refused a message or a field from the page.</summary>
    public sealed class PageMessageException : Exception
    {
        /// <summary>Keeps the reader's original exception when it could not read the message.</summary>
        public PageMessageException(string message, Exception inner = null) : base(message, inner) { }
    }
}
