using System;
using System.Collections.Generic;

namespace mbi.window.core
{
    /// <summary>
    /// One tab a product supplies to the side pane (#306, part 6): its title and its own buttons, which D2 shows
    /// with its title. A tab that works is active. One whose use is not decided yet, or which cannot act now, is
    /// drawn inactive, and the window says its reason in its tooltip. The core holds the tab as data, set and read on
    /// the window's UI thread.
    /// <para>
    /// As for a page, one main button sits beside the tab's title, and the others go in the menu its title's ⌄ opens:
    /// the owner's answer of 2026-12-14 (#306 issuecomment-7708926349).
    /// </para>
    /// </summary>
    public sealed class SideTab
    {
        /// <summary>Makes one tab a product supplies to the side pane.</summary>
        /// <param name="id">The tab's id.</param>
        /// <param name="title">The tab's title, as the side pane shows it.</param>
        /// <param name="buttons">
        /// The tab's own buttons, in order, or null where it has none. D2 draws the main one beside the tab's title, and
        /// the others go in the menu its title's ⌄ opens, in this order.
        /// </param>
        /// <param name="inactive">
        /// Why the window draws the tab inactive, or <see cref="InactiveReason.None"/> for a tab that works.
        /// </param>
        /// <exception cref="ArgumentNullException">
        /// <paramref name="id"/> or <paramref name="title"/> is null.
        /// </exception>
        /// <exception cref="ArgumentException">
        /// <paramref name="id"/> or <paramref name="title"/> is empty or only white space, or <paramref name="buttons"/>
        /// holds a null entry, two buttons with one id, or two main buttons.
        /// </exception>
        /// <exception cref="ArgumentOutOfRangeException">
        /// <paramref name="inactive"/> is not one of <see cref="InactiveReason"/>.
        /// </exception>
        public SideTab(
            string id,
            string title,
            IEnumerable<PageAction> buttons = null,
            InactiveReason inactive = InactiveReason.None)
        {
            CoreText.Require(id, nameof(id), "A tab needs an id that is not empty.");
            CoreText.Require(title, nameof(title), "A tab needs a title that is not empty.");
            if (inactive != InactiveReason.None && inactive != InactiveReason.NotDecided
                && inactive != InactiveReason.CannotActNow)
            {
                throw new ArgumentOutOfRangeException(
                    nameof(inactive), inactive, "A tab is active, its use is not decided yet, or it cannot act now.");
            }

            var copy = new List<PageAction>();
            var others = new List<PageAction>();
            PageAction main = null;
            if (buttons != null)
            {
                var seen = new HashSet<string>(StringComparer.Ordinal);
                foreach (PageAction button in buttons)
                {
                    if (button == null)
                        throw new ArgumentException("A button of a tab is not null.", nameof(buttons));
                    if (!seen.Add(button.Id))
                    {
                        throw new ArgumentException(
                            "Two of a tab's buttons have the id '" + button.Id + "'.", nameof(buttons));
                    }
                    if (!button.IsMain)
                    {
                        others.Add(button);
                    }
                    else if (main == null)
                    {
                        main = button;
                    }
                    else
                    {
                        throw new ArgumentException(
                            "A tab has one main button, beside its title; its other buttons go in the menu its title "
                            + "opens (#306).", nameof(buttons));
                    }
                    copy.Add(button);
                }
            }

            Id = id;
            Title = title;
            Buttons = copy.AsReadOnly();
            MainButton = main;
            OtherButtons = others.AsReadOnly();
            Reason = inactive;
        }

        /// <summary>The tab's id.</summary>
        public string Id { get; }

        /// <summary>The tab's title, as the side pane shows it.</summary>
        public string Title { get; }

        /// <summary>
        /// All the tab's own buttons, in the order given. D2 draws only <see cref="MainButton"/> beside the tab's title;
        /// <see cref="OtherButtons"/> go in the menu its title's ⌄ opens (#413 item 32).
        /// </summary>
        public IReadOnlyList<PageAction> Buttons { get; }

        /// <summary>
        /// The tab's main button, the one whose <see cref="PageAction.IsMain"/> is true, which D2 draws beside its
        /// title, or null where the tab has none.
        /// </summary>
        public PageAction MainButton { get; }

        /// <summary>
        /// The tab's buttons other than its main one, in the order given: the menu its title's ⌄ opens.
        /// </summary>
        public IReadOnlyList<PageAction> OtherButtons { get; }

        /// <summary>
        /// Why the window draws the tab inactive, for its tooltip, or <see cref="InactiveReason.None"/> for a tab that
        /// works.
        /// </summary>
        public InactiveReason Reason { get; }

        /// <summary>
        /// Whether the tab works, so the window draws it active: true exactly while <see cref="Reason"/> is
        /// <see cref="InactiveReason.None"/>.
        /// </summary>
        public bool IsActive
        {
            get { return Reason == InactiveReason.None; }
        }

        /// <summary>
        /// The count D1 shows after the tab's title, such as its number of issues, or null for none (#1438). The product
        /// sets it while the window is open, and the window reads it again when it redraws, as for
        /// <see cref="WindowPage.Count"/>.
        /// </summary>
        /// <exception cref="ArgumentOutOfRangeException">A value below 0 is set.</exception>
        public int? Count
        {
            get { return count; }
            set
            {
                if (value < 0)
                {
                    throw new ArgumentOutOfRangeException(
                        nameof(value), value, "A count a tab shows is 0 or more.");
                }
                count = value;
            }
        }

        private int? count;

        /// <summary>
        /// What <see cref="Count"/> counts, in the words a screen reader says after the tab's title, such as "1 error,
        /// 2 warnings" (#1438); null where the number says it alone. They may stand with no count, such as "issue checks
        /// failed". Set with the count, and read again at a redraw.
        /// </summary>
        public string CountWords { get; set; }
    }
}
