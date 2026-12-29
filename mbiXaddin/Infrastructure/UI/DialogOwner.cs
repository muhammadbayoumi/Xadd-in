using System.Collections.Generic;

namespace mbiXaddin.Infrastructure.UI
{
    internal static class DialogOwner
    {
        internal static T Choose<T>(T active, IEnumerable<(T window, bool shown, bool minimized, bool closing)> open, T excel, bool excelMinimized)
        {
            // OpenForms lists the oldest first. With another program in front, a box about Excel itself stays over Excel
            // while the user can see it; only where Excel is minimized does the newest window of ours take it.
            T owner = excel;
            foreach (var form in open)
            {
                if (!form.shown || form.minimized || form.closing) continue;
                if (EqualityComparer<T>.Default.Equals(form.window, active)) return form.window;
                if (excelMinimized) owner = form.window;
            }
            return owner;
        }
    }
}
