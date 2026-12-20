using System;

namespace mbi.window.core
{
    /// <summary>
    /// A banner's "Close after" time (W-S6 part 5b, #961): where the Banners row of the Settings sheet (F) is "Close
    /// after 8 s" (<see cref="BannerTime.CloseByItself"/>), an Info or Warning banner without buttons closes by itself
    /// after <see cref="WindowSettings.BannerCloseSeconds"/> seconds. Its time pauses while the pointer is over the
    /// banner or the focus is in it (WCAG 2.2.1 and 2.2.2). A pause keeps what is left and does not start again from
    /// the whole time: "the timer pauses" (the coordinator's ruling D6, #961 -7884136122). It reads no clock and has no
    /// timer of its own: the caller gives every moment in milliseconds, from whatever clock it has. Nothing uses it
    /// yet: the banners take it in a later task. Not thread-safe: it is started, paused, resumed and read from one
    /// thread.
    /// </summary>
    public sealed class BannerCountdown
    {
        // What is left at _since: the whole time at the start, and what a pause kept once the time resumes. While
        // paused, _since is not read, and _left is what the pause kept.
        private long _left;
        private long _since;
        private bool _paused;

        /// <summary>
        /// Starts the time, which counts down from <paramref name="duration"/> at <paramref name="now"/>.
        /// </summary>
        /// <param name="duration">How long the banner stays, in milliseconds.</param>
        /// <param name="now">The moment the time starts, in milliseconds.</param>
        /// <exception cref="ArgumentOutOfRangeException"><paramref name="duration"/> is under 1.</exception>
        public BannerCountdown(long duration, long now)
        {
            if (duration < 1)
                throw new ArgumentOutOfRangeException(nameof(duration), duration,
                    "A banner's time is at least 1 millisecond.");
            _left = duration;
            _since = now;
        }

        /// <summary>Whether the time is paused. It is not at the start.</summary>
        public bool Paused => _paused;

        /// <summary>
        /// The time left at <paramref name="now"/>, in milliseconds: never under 0, and never over the time it started
        /// with. While running, it is what was left when the time last started or resumed, less the time gone since,
        /// and a <paramref name="now"/> from before that moment counts as no time gone. While paused, it is what the
        /// pause kept, whatever <paramref name="now"/> is.
        /// </summary>
        /// <param name="now">The moment asked about, in milliseconds.</param>
        public long Left(long now)
        {
            if (_paused || now <= _since)
                return _left;
            long gone = now - _since;
            // Gone is under 0 only where it wrapped, after more than long.MaxValue: the time is over then.
            if (gone < 0 || gone >= _left)
                return 0;
            return _left - gone;
        }

        /// <summary>Whether the time is over at <paramref name="now"/>: <see cref="Left"/> is 0.</summary>
        /// <param name="now">The moment asked about, in milliseconds.</param>
        public bool Due(long now)
        {
            return Left(now) == 0;
        }

        /// <summary>
        /// Pauses the time, which keeps what is left at <paramref name="now"/> and stops counting. It does nothing
        /// while paused.
        /// </summary>
        /// <param name="now">The moment of the pause, in milliseconds.</param>
        public void Pause(long now)
        {
            if (_paused)
                return;
            _left = Left(now);
            _paused = true;
        }

        /// <summary>
        /// Ends a pause: the time counts again from <paramref name="now"/>, from what the pause kept. It does nothing
        /// while running.
        /// </summary>
        /// <param name="now">The moment of the resume, in milliseconds.</param>
        public void Resume(long now)
        {
            if (!_paused)
                return;
            _since = now;
            _paused = false;
        }
    }
}
