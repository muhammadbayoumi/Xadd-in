using System;

namespace mbi.window.web
{
    internal enum FrameAnswer { NotMine, Done, Dropped }

    internal static class FrameAnswerLog
    {
        // Only the window, after asking all its lanes, knows the final answer.
        internal static void Log(this FrameAnswer answer, PageMessage message, Action<string> info)
        {
            if (answer == FrameAnswer.NotMine)
                info($"The page sent \"{message.Name}\", and nothing here takes it.");
            else if (answer == FrameAnswer.Dropped)
                info($"The window dropped the page's \"{message.Name}\" message.");
        }
    }
}
