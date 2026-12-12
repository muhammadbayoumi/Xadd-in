using System;
using System.Threading;
using System.Threading.Tasks;

namespace mbi.window.core
{
    /// <summary>
    /// What a button does, and how: the one model the owner chose on 2026-12-10 (#262, option B; #306,
    /// issuecomment-7575978973). A place holds one, or none while the button's use is not decided yet. Beside its job
    /// and the condition that says whether the job can act now, it carries what the shell design's ActionDescriptor
    /// added (docs/stationx/design-shell.md 6.3):
    /// <list type="bullet">
    /// <item><description>the words that say why the job cannot act now, for the button's tooltip and its accessible description;</description></item>
    /// <item><description>an emphasis;</description></item>
    /// <item><description>a confirm text, which the window asks before the job runs;</description></item>
    /// <item><description>a shortcut;</description></item>
    /// <item><description>in place of a job, work that runs in the background, with progress and Cancel.</description></item>
    /// </list>
    /// A job runs at once, on the window's thread. Work starts there and returns its task; its long part leaves the thread
    /// through the host's background runner (design-shell 12), never a thread of the core's own (guard G13). Immutable: a
    /// product changes a per-product place by putting another action in it.
    /// </summary>
    public sealed class ButtonAction
    {
        private readonly Action _run;
        private readonly Func<CancellationToken, IProgress<double>, Task> _work;
        private readonly Func<bool> _canRun;
        private readonly Func<string> _whyNot;

        /// <summary>An action whose job runs at once, on the window's thread.</summary>
        /// <param name="run">The job.</param>
        /// <param name="canRun">Whether the job can act now, or null when it always can.</param>
        /// <param name="whyNot">
        /// The words that say why it cannot act now, asked only while it cannot, or null to leave them to the window.
        /// </param>
        /// <param name="emphasis">How strongly the window draws the button.</param>
        /// <param name="confirmText">The question the window asks before the job runs, or null where it runs at once.</param>
        /// <param name="shortcut">The key that presses the button, or null.</param>
        /// <exception cref="ArgumentNullException"><paramref name="run"/> is null.</exception>
        /// <exception cref="ArgumentException">
        /// <paramref name="whyNot"/> is given without a condition, or <paramref name="confirmText"/> is empty or only white
        /// space.
        /// </exception>
        /// <exception cref="ArgumentOutOfRangeException"><paramref name="emphasis"/> is not one of the three.</exception>
        public ButtonAction(Action run, Func<bool> canRun = null, Func<string> whyNot = null,
            ButtonEmphasis emphasis = ButtonEmphasis.Secondary, string confirmText = null, ButtonShortcut shortcut = null)
            : this(run ?? throw new ArgumentNullException(nameof(run)), null, canRun, whyNot, emphasis, confirmText, shortcut)
        {
        }

        /// <summary>An action whose work runs in the background, with progress and Cancel.</summary>
        /// <param name="work">
        /// The work. It starts on the window's thread and returns its task. It stops when its token is cancelled, and it
        /// reports how far it has gone as a fraction from 0 to 1.
        /// </param>
        /// <param name="canRun">Whether the work can start now, or null when it always can.</param>
        /// <param name="whyNot">
        /// The words that say why it cannot start now, asked only while it cannot, or null to leave them to the window.
        /// </param>
        /// <param name="emphasis">How strongly the window draws the button.</param>
        /// <param name="confirmText">The question the window asks before the work starts, or null where it starts at once.</param>
        /// <param name="shortcut">The key that presses the button, or null.</param>
        /// <exception cref="ArgumentNullException"><paramref name="work"/> is null.</exception>
        /// <exception cref="ArgumentException">
        /// <paramref name="whyNot"/> is given without a condition, or <paramref name="confirmText"/> is empty or only white
        /// space.
        /// </exception>
        /// <exception cref="ArgumentOutOfRangeException"><paramref name="emphasis"/> is not one of the three.</exception>
        public ButtonAction(Func<CancellationToken, IProgress<double>, Task> work, Func<bool> canRun = null, Func<string> whyNot = null,
            ButtonEmphasis emphasis = ButtonEmphasis.Secondary, string confirmText = null, ButtonShortcut shortcut = null)
            : this(null, work ?? throw new ArgumentNullException(nameof(work)), canRun, whyNot, emphasis, confirmText, shortcut)
        {
        }

        private ButtonAction(Action run, Func<CancellationToken, IProgress<double>, Task> work, Func<bool> canRun,
            Func<string> whyNot, ButtonEmphasis emphasis, string confirmText, ButtonShortcut shortcut)
        {
            if (whyNot != null && canRun == null)
                throw new ArgumentException("Words that say why a job cannot act need the condition that says so.", nameof(whyNot));
            if (emphasis != ButtonEmphasis.Secondary && emphasis != ButtonEmphasis.Primary && emphasis != ButtonEmphasis.Destructive)
                throw new ArgumentOutOfRangeException(nameof(emphasis), emphasis, "An emphasis is secondary, primary or destructive.");
            // Null is the one way to say a job runs without asking, so a blank question is refused where it is given.
            if (confirmText != null && string.IsNullOrWhiteSpace(confirmText))
                throw new ArgumentException("A confirm text is a question, or null where the job runs at once.", nameof(confirmText));
            _run = run;
            _work = work;
            _canRun = canRun;
            _whyNot = whyNot;
            Emphasis = emphasis;
            ConfirmText = confirmText;
            Shortcut = shortcut;
        }

        /// <summary>How strongly the window draws the button.</summary>
        public ButtonEmphasis Emphasis { get; }

        /// <summary>The question the window asks before the job runs, or null where it runs at once.</summary>
        public string ConfirmText { get; }

        /// <summary>The key that presses the button, or null.</summary>
        public ButtonShortcut Shortcut { get; }

        /// <summary>Whether pressing starts work in the background, rather than a job that runs at once.</summary>
        public bool RunsInBackground
        {
            get { return _work != null; }
        }

        internal bool CanRun()
        {
            return _canRun == null || _canRun();
        }

        internal string WhyNot()
        {
            return _whyNot == null ? null : _whyNot();
        }

        internal void Run()
        {
            _run();
        }

        internal ButtonRun Start()
        {
            return ButtonRun.Start(_work);
        }
    }
}
