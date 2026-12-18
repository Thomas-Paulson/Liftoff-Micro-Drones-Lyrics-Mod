using System;

namespace LiftoffLyrics.Core
{
    public enum WordLodLevel
    {
        Close = 0,
        Mid = 1,
        Far = 2
    }

    /// <summary>
    /// Chooses one of three mesh levels from the distance and the share of the view height
    /// the word covers. Hysteresis keeps a word at its threshold from flipping each frame.
    /// </summary>
    public static class WordLod
    {
        public const double CloseDistance = 10.0;
        public const double FarDistance = 22.0;
        public const double CloseScreenShare = 0.060;
        public const double FarScreenShare = 0.050;
        public const double DistanceHysteresis = 1.5;
        public const double ScreenHysteresis = 0.004;

        public static WordLodLevel Choose(double distanceMetres, double screenShare, WordLodLevel current)
        {
            if (double.IsNaN(distanceMetres) || distanceMetres < 0.0)
            {
                distanceMetres = 0.0;
            }

            if (double.IsNaN(screenShare) || screenShare < 0.0)
            {
                screenShare = 0.0;
            }

            // Past 10 m the word uses the simpler mesh unless it fills enough of the view.
            // Mid words move close only after they clearly come inside the close range.
            if (current == WordLodLevel.Close)
            {
                if (distanceMetres <= CloseDistance ||
                    screenShare >= CloseScreenShare - ScreenHysteresis)
                {
                    return WordLodLevel.Close;
                }
            }
            else
            {
                if (distanceMetres <= CloseDistance - DistanceHysteresis ||
                    screenShare >= CloseScreenShare + ScreenHysteresis)
                {
                    return WordLodLevel.Close;
                }
            }

            // Far words stay far until distance or screen size clearly comes back. Mid words
            // move far only after both are clearly in the far range.
            if (current == WordLodLevel.Far)
            {
                if (distanceMetres >= FarDistance - DistanceHysteresis &&
                    screenShare <= FarScreenShare + ScreenHysteresis)
                {
                    return WordLodLevel.Far;
                }
            }
            else
            {
                if (distanceMetres >= FarDistance + DistanceHysteresis &&
                    screenShare <= FarScreenShare - ScreenHysteresis)
                {
                    return WordLodLevel.Far;
                }
            }

            return WordLodLevel.Mid;
        }
    }

    /// <summary>At most a fixed number of word level builds in one frame.</summary>
    public sealed class WordLodBudget
    {
        public const int DefaultPerFrame = 2;

        private readonly int _perFrame;
        private int _frame = int.MinValue;
        private int _reserved;

        public WordLodBudget()
            : this(DefaultPerFrame)
        {
        }

        public WordLodBudget(int perFrame)
        {
            _perFrame = perFrame < 1 ? 1 : perFrame;
        }

        public int PerFrame
        {
            get { return _perFrame; }
        }

        public int Reserved
        {
            get { return _reserved; }
        }

        public int Remaining
        {
            get
            {
                var left = _perFrame - _reserved;
                return left < 0 ? 0 : left;
            }
        }

        public int Refused { get; private set; }

        public void BeginFrame(int frame)
        {
            if (frame == _frame)
            {
                return;
            }

            _frame = frame;
            _reserved = 0;
        }

        public bool CanReserve(int count)
        {
            return count >= 0 && _reserved + count <= _perFrame;
        }

        public bool TryReserve(int count)
        {
            if (count < 0)
            {
                return false;
            }

            if (!CanReserve(count))
            {
                Refused++;
                return false;
            }

            _reserved += count;
            return true;
        }

        public bool TryReserve()
        {
            return TryReserve(1);
        }
    }

    /// <summary>Tracks one word's level, so it rebuilds only when the level really changes.</summary>
    public sealed class WordLodTracker
    {
        public WordLodLevel Level { get; private set; }
        public int Rebuilds { get; private set; }
        public int Refused { get; private set; }

        public WordLodTracker()
        {
            Level = WordLodLevel.Close;
        }

        public void Reset(WordLodLevel level)
        {
            Level = level;
            Rebuilds = 0;
            Refused = 0;
        }

        public void NoteInitial(WordLodLevel level)
        {
            Level = level;
        }

        public WordLodLevel Next(double distanceMetres, double screenShare)
        {
            return WordLod.Choose(distanceMetres, screenShare, Level);
        }

        public bool Update(double distanceMetres, double screenShare, WordLodBudget budget)
        {
            var next = WordLod.Choose(distanceMetres, screenShare, Level);
            if (next == Level)
            {
                return false;
            }

            if (budget != null && !budget.TryReserve())
            {
                Refused++;
                return false;
            }

            Level = next;
            Rebuilds++;
            return true;
        }
    }
}
