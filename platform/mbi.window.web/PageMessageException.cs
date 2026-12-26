using System;

namespace mbi.window.web
{
    /// <summary>A message from the page that the window refuses. <see cref="Exception.Message"/> says why.</summary>
    public sealed class PageMessageException : Exception
    {
        /// <summary>Makes the refusal.</summary>
        public PageMessageException(string message, Exception inner = null) : base(message, inner)
        {
        }
    }
}
