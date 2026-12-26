using System;
using System.Collections.Generic;

namespace mbi.window.web
{
    /// <summary>
    /// Messages between the window and its page. Each carries its name in <c>t</c> and the protocol in <c>v</c>.
    /// The page's list of the same names is in <c>app/src/host.ts</c>.
    /// </summary>
    public static class WebMessages
    {
        /// <summary>The protocol version shared by the window and the page.</summary>
        public const int Protocol = 1;

        /// <summary>
        /// The page reports its <c>protocol</c> number. A page loaded again sends this again and has lost
        /// everything the window sent it.
        /// </summary>
        public const string Ready = "ready";

        /// <summary>The page reports an error in <c>text</c> and its location in <c>at</c>, both strings.</summary>
        public const string Failed = "failed";

        /// <summary>The string <c>entity</c> names what is picked in the drawing and is empty when nothing is picked.</summary>
        public const string Picked = "picked";

        /// <summary>The window sends a text <c>id</c>, flags <c>dark</c> and <c>contrast</c>, and an object of text <c>values</c>.</summary>
        public const string Theme = "theme";

        /// <summary>The window sends the drawing's <c>caption</c> and <c>svg</c> as text.</summary>
        public const string Drawing = "drawing";

        /// <summary>The window sends words for the page in the string <c>text</c>.</summary>
        public const string Words = "words";

        /// <summary>Message names the page sends to the window.</summary>
        public static readonly IReadOnlyList<string> ToWindow = Array.AsReadOnly(new[] { Ready, Failed, Picked });

        /// <summary>Message names the window sends to the page.</summary>
        public static readonly IReadOnlyList<string> ToPage = Array.AsReadOnly(new[] { Theme, Drawing, Words });

        /// <summary>Writes the theme message, keeping the supplied order of the values.</summary>
        public static string ThemeText(string id, bool dark, bool contrast, IEnumerable<KeyValuePair<string, string>> values)
        {
            if (values == null) throw new ArgumentNullException(nameof(values));
            var entries = new JsonText();
            foreach (var pair in values) entries.Add(pair.Key, pair.Value);
            return Message(Theme).Add("id", id).Add("dark", dark).Add("contrast", contrast).Add("values", entries).ToString();
        }

        /// <summary>Writes the complete drawing message.</summary>
        public static string DrawingText(string caption, string svg) =>
            Message(Drawing).Add("caption", caption).Add("svg", svg).ToString();

        /// <summary>Writes the complete words message.</summary>
        public static string WordsText(string text) => Message(Words).Add("text", text).ToString();

        private static JsonText Message(string name) => new JsonText().Add("t", name).Add("v", Protocol);
    }
}
