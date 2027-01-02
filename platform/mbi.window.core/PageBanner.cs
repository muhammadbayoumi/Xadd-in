using System;
using System.Collections.Generic;

namespace mbi.window.core
{
    /// <summary>
    /// One banner at the top of an open page (#306, part 6c2): a window-level message with one or two actions (the
    /// shell design's <c>Banner</c>, docs/stationx/design-shell.md 5.4). An error that stops the work goes in a
    /// banner on the page, and the page's row in B1b only points to it. A product changes what a banner says by
    /// showing one with the same id again (<see cref="WindowPage.Show"/>). The core holds the banner as data, made
    /// on the window's UI thread.
    /// </summary>
    public sealed class PageBanner
    {
        private const string TooManyActionsMessage =
            "A banner has one or two actions (design-shell 5.4); a page's others go in its ⋯ More menu, A2.5.";

        /// <summary>Makes one banner at the top of a page.</summary>
        /// <param name="id">The banner's id, which tells it from the page's other banners, by letter case too.</param>
        /// <param name="text">What the banner says: the product's words, as the page shows them.</param>
        /// <param name="kind">How much the banner holds back the user's work.</param>
        /// <param name="actions">
        /// The banner's buttons, in the order the window draws them, or null where it has none.
        /// </param>
        /// <param name="stays">Whether the user cannot close it: the web window draws no × then.</param>
        /// <exception cref="ArgumentNullException">
        /// <paramref name="id"/> or <paramref name="text"/> is null.
        /// </exception>
        /// <exception cref="ArgumentOutOfRangeException">
        /// <paramref name="kind"/> is not one of <see cref="BannerKind"/>.
        /// </exception>
        /// <exception cref="ArgumentException">
        /// <paramref name="id"/> or <paramref name="text"/> is empty or only white space, or <paramref name="actions"/>
        /// holds a null entry, two actions with one id, more than two actions, or an action that asks first
        /// (<see cref="ButtonAction.Confirm"/>): a banner's buttons run at once (W-S6 part 3, #903).
        /// </exception>
        public PageBanner(
            string id,
            string text,
            BannerKind kind = BannerKind.Info,
            IEnumerable<PageAction> actions = null,
            bool stays = false)
        {
            CoreText.Require(id, nameof(id), "A banner needs an id that is not empty.");
            CoreText.Require(text, nameof(text), "A banner needs words that are not empty.");
            if (!Enum.IsDefined(typeof(BannerKind), kind))
            {
                throw new ArgumentOutOfRangeException(
                    nameof(kind), kind, "A banner is information, a warning, or one that stops the work.");
            }

            var copy = new List<PageAction>();
            if (actions != null)
            {
                var seen = new HashSet<string>(StringComparer.Ordinal);
                foreach (PageAction action in actions)
                {
                    if (action == null)
                    {
                        throw new ArgumentException("An action of a banner is not null.", nameof(actions));
                    }
                    if (!seen.Add(action.Id))
                    {
                        throw new ArgumentException(
                            "Two of a banner's actions have the id '" + action.Id + "'.", nameof(actions));
                    }
                    if (action.AsksFirst)
                    {
                        throw PageAction.AsksFirstIn("A banner", action, nameof(actions));
                    }
                    copy.Add(action);
                    if (copy.Count > 2)
                    {
                        throw new ArgumentException(TooManyActionsMessage, nameof(actions));
                    }
                }
            }

            Id = id;
            Text = text;
            Kind = kind;
            Stays = stays;
            Actions = copy.AsReadOnly();
        }

        /// <summary>
        /// Takes the keys once the user closed the banner with its ×, where the × had them; null, and they go to the next banner or the
        /// page. For a banner that names a key which works in the page alone.
        /// </summary>
        public Action TakeKeys { get; set; }

        /// <summary>Runs after a page closes the banner, for a notice that several pages show. Null runs nothing.</summary>
        public Action Closed { get; set; }

        /// <summary>The banner's id, which tells it from the page's other banners, by letter case too.</summary>
        public string Id { get; }

        /// <summary>What the banner says: the product's words, as the page shows them.</summary>
        public string Text { get; }

        /// <summary>How much the banner holds back the user's work.</summary>
        public BannerKind Kind { get; }

        /// <summary>Whether the user cannot close it, whatever its kind.</summary>
        public bool Stays { get; }

        /// <summary>The banner's buttons, in the order the window draws them: none, one or two.</summary>
        public IReadOnlyList<PageAction> Actions { get; }
    }
}
