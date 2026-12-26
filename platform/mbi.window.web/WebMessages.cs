using System;
using System.Collections.Generic;

namespace mbi.window.web
{
    /// <summary>
    /// The messages the web window and its page send each other: one JSON object each, with its name in "t" and
    /// <see cref="Protocol"/> in "v". app/src/host.ts holds the same names.
    /// </summary>
    public static class WebMessages
    {
        /// <summary>The number both sides must share, in every message's "v".</summary>
        public const int Protocol = 1;

        /// <summary>From the page: it has loaded and can take messages. A page that is loaded again says it again, and has then lost everything it was sent. Field: protocol (number).</summary>
        public const string Ready = "ready";

        /// <summary>From the page: its own code failed. Fields: text, at (texts).</summary>
        public const string Failed = "failed";

        /// <summary>From the page: the user picked a shape. Field: entity (text, empty when nothing is picked).</summary>
        public const string Picked = "picked";

        /// <summary>To the page: the colours to draw in. <see cref="ThemeText"/> writes it.</summary>
        public const string Theme = "theme";

        /// <summary>To the page: the drawing to show. <see cref="DrawingText"/> writes it.</summary>
        public const string Drawing = "drawing";

        /// <summary>To the page: the words to show in place of a drawing. <see cref="WordsText"/> writes it.</summary>
        public const string Words = "words";

        /// <summary>The names of the messages the page sends.</summary>
        public static readonly IReadOnlyList<string> ToWindow = Array.AsReadOnly(new[] { Ready, Failed, Picked });

        /// <summary>The names of the messages the window sends.</summary>
        public static readonly IReadOnlyList<string> ToPage = Array.AsReadOnly(new[] { Theme, Drawing, Words });

        /// <summary>The message <see cref="Theme"/>.</summary>
        /// <param name="id">The pack's id.</param>
        /// <param name="dark">Whether the pack is a dark one.</param>
        /// <param name="contrast">Whether Windows' contrast theme is on.</param>
        /// <param name="values">Each CSS variable's name, with its two hyphens, and its value.</param>
        public static string ThemeText(string id, bool dark, bool contrast, IEnumerable<KeyValuePair<string, string>> values)
        {
            if (values == null) throw new ArgumentNullException(nameof(values));
            var variables = new JsonText();
            foreach (KeyValuePair<string, string> value in values)
                variables.Add(value.Key, value.Value);
            return Message(Theme).Add("id", id).Add("dark", dark).Add("contrast", contrast).Add("values", variables).ToString();
        }

        /// <summary>The message <see cref="Drawing"/>.</summary>
        /// <param name="caption">The drawing's caption.</param>
        /// <param name="svg">The drawing: one svg element.</param>
        public static string DrawingText(string caption, string svg)
            => Message(Drawing).Add("caption", caption).Add("svg", svg).ToString();

        /// <summary>The message <see cref="Words"/>.</summary>
        /// <param name="text">The words.</param>
        public static string WordsText(string text) => Message(Words).Add("text", text).ToString();

        private static JsonText Message(string name) => new JsonText().Add("t", name).Add("v", Protocol);
    }
}
