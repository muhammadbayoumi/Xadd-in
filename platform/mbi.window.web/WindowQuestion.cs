using System;

namespace mbi.window.web
{
    internal enum CardAnswer { Cancel, Second, Action }

    internal sealed class WindowQuestion
    {
        internal WindowQuestion(string title, string text, string cancel, string second, string action, Action<CardAnswer> answer)
        {
            Title = title ?? throw new ArgumentNullException(nameof(title));
            Text = text;
            Cancel = cancel ?? throw new ArgumentNullException(nameof(cancel));
            Second = second;
            Action = action ?? throw new ArgumentNullException(nameof(action));
            Answer = answer ?? throw new ArgumentNullException(nameof(answer));
        }

        internal string Title { get; }
        internal string Text { get; }
        internal string Cancel { get; }
        internal string Second { get; }
        internal string Action { get; }
        internal Action<CardAnswer> Answer { get; }
    }
}
