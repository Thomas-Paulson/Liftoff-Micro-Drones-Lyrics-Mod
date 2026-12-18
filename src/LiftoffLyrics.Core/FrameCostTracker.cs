namespace LiftoffLyrics.Core
{
    /// <summary>
    /// Splits a frame's own-work cost between the words-on and words-off meters. A frame in
    /// which the words are toggled is discarded from both windows: it holds the clear or the
    /// first repaint of the transition and would otherwise land in the wrong bucket. The
    /// frame after the toggle starts clean in the new state.
    /// </summary>
    public sealed class FrameCostTracker
    {
        private readonly FrameCostMeter _wordsOn;
        private readonly FrameCostMeter _wordsOff;
        private int _frame = -1;
        private double _frameMs;
        private bool _frameWordsOff;
        private bool _skipFrame;

        public FrameCostTracker()
            : this(new FrameCostMeter(), new FrameCostMeter())
        {
        }

        public FrameCostTracker(FrameCostMeter wordsOn, FrameCostMeter wordsOff)
        {
            _wordsOn = wordsOn ?? new FrameCostMeter();
            _wordsOff = wordsOff ?? new FrameCostMeter();
        }

        public FrameCostMeter WordsOn
        {
            get { return _wordsOn; }
        }

        public FrameCostMeter WordsOff
        {
            get { return _wordsOff; }
        }

        /// <summary>Start a new game frame's cost in the state the words are in now.</summary>
        public void BeginFrame(int frame, bool wordsOff)
        {
            if (frame == _frame)
            {
                return;
            }

            Commit();
            _frame = frame;
            _frameMs = 0.0;
            _frameWordsOff = wordsOff;
            _skipFrame = false;
        }

        /// <summary>Add one measured piece of the mod's own work to a game frame.</summary>
        public void Add(int frame, bool wordsOff, double milliseconds)
        {
            if (double.IsNaN(milliseconds) || double.IsInfinity(milliseconds) || milliseconds < 0.0)
            {
                return;
            }

            if (frame != _frame)
            {
                Commit();
                _frame = frame;
                _frameMs = 0.0;
                _frameWordsOff = wordsOff;
                _skipFrame = false;
            }

            _frameMs += milliseconds;
        }

        /// <summary>
        /// The words changed state during this frame. The whole frame is left out of both
        /// windows; the next frame is measured in the new state.
        /// </summary>
        public void Toggle(int frame, bool wordsOff)
        {
            if (frame == _frame)
            {
                _skipFrame = true;
                return;
            }

            Commit();
        }

        /// <summary>Close the open frame and put it into its state's ring buffer.</summary>
        public void Commit()
        {
            if (_frame < 0)
            {
                return;
            }

            var skip = _skipFrame;
            var ms = _frameMs;
            var wordsOff = _frameWordsOff;
            _frame = -1;
            _frameMs = 0.0;
            _skipFrame = false;
            if (skip)
            {
                return;
            }

            var meter = wordsOff ? _wordsOff : _wordsOn;
            meter.Add(ms);
        }
    }
}
