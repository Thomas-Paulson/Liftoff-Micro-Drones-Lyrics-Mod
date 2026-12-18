using System;
using System.Collections.Generic;

namespace LiftoffLyrics.Core
{
    /// <summary>One fixed word of the built-in demo timeline.</summary>
    public sealed class DemoWord
    {
        public int Index;
        public double Time;
        public string Text = string.Empty;
        public int Line;
    }

    /// <summary>
    /// The built-in proof demo: twelve fixed timed words over twelve seconds. It is kept
    /// apart from real lyrics and never replaces a song; it only feeds the one-key proof.
    /// </summary>
    public static class DemoTimeline
    {
        public const double DurationSeconds = 12.0;
        public const int WordCount = 12;
        public const int LineCount = 4;
        public const string Notice = "built-in demo timeline (not a real song)";

        private static readonly DemoWord[] DemoWords =
        {
            Make(0, 0.0, "LIFTOFF", 0),
            Make(1, 1.0, "LYRICS", 0),
            Make(2, 2.0, "PROOF", 0),
            Make(3, 3.0, "POLLING", 1),
            Make(4, 4.0, "DRAWS", 1),
            Make(5, 5.0, "WORDS", 1),
            Make(6, 6.0, "CANVAS", 2),
            Make(7, 7.0, "STANDS", 2),
            Make(8, 8.0, "READY", 2),
            Make(9, 9.0, "ONE", 3),
            Make(10, 10.0, "KEY", 3),
            Make(11, 11.0, "PROVES", 3)
        };

        private static DemoWord Make(int index, double time, string text, int line)
        {
            return new DemoWord { Index = index, Time = time, Text = text, Line = line };
        }

        /// <summary>A fresh copy of the fixed list, so callers cannot change the timeline.</summary>
        public static DemoWord[] Words()
        {
            var copy = new DemoWord[DemoWords.Length];
            for (var i = 0; i < DemoWords.Length; i++)
            {
                var word = DemoWords[i];
                copy[i] = new DemoWord
                {
                    Index = word.Index,
                    Time = word.Time,
                    Text = word.Text,
                    Line = word.Line
                };
            }

            return copy;
        }

        public static DemoWord WordAt(int index)
        {
            if (index < 0 || index >= DemoWords.Length)
            {
                return null;
            }

            var word = DemoWords[index];
            return new DemoWord
            {
                Index = word.Index,
                Time = word.Time,
                Text = word.Text,
                Line = word.Line
            };
        }
    }

    /// <summary>
    /// The demo timeline clock and due-word list. No Unity types: the game and the headless
    /// proof both use this exact playback.
    /// </summary>
    public sealed class DemoPlayback
    {
        public const double DurationSeconds = DemoTimeline.DurationSeconds;
        private readonly bool[] _emitted = new bool[DemoTimeline.WordCount];
        private double _startedAt = -1.0;

        public bool Running { get; private set; }

        public bool Finished { get; private set; }

        public int Total
        {
            get { return DemoTimeline.WordCount; }
        }

        public void Start(double now)
        {
            for (var i = 0; i < _emitted.Length; i++)
            {
                _emitted[i] = false;
            }

            _startedAt = now;
            Running = true;
            Finished = false;
        }

        public void Stop()
        {
            Running = false;
        }

        public double Elapsed(double now)
        {
            if (_startedAt < 0.0)
            {
                return 0.0;
            }

            var elapsed = now - _startedAt;
            if (elapsed < 0.0)
            {
                return 0.0;
            }

            return elapsed > DemoTimeline.DurationSeconds ? DemoTimeline.DurationSeconds : elapsed;
        }

        public bool ReachedEnd(double now)
        {
            return _startedAt >= 0.0 && Elapsed(now) >= DemoTimeline.DurationSeconds;
        }

        /// <summary>
        /// Add every word whose time has come and that was not emitted before. The caller
        /// draws those words and decides whether the run is complete.
        /// </summary>
        public void TakeDue(double now, List<DemoWord> output)
        {
            if (output == null)
            {
                return;
            }

            output.Clear();
            if (_startedAt < 0.0)
            {
                return;
            }

            var elapsed = Elapsed(now);
            for (var i = 0; i < DemoTimeline.WordCount; i++)
            {
                if (_emitted[i])
                {
                    continue;
                }

                var word = DemoTimeline.WordAt(i);
                if (word.Time > elapsed)
                {
                    continue;
                }

                _emitted[i] = true;
                output.Add(word);
            }

            if (elapsed >= DemoTimeline.DurationSeconds)
            {
                Finished = true;
                Running = false;
            }
        }

        public void MarkFinished()
        {
            Finished = true;
            Running = false;
        }
    }

    /// <summary>Which part of the one-key proof is running.</summary>
    public enum ProofPhase
    {
        Idle,
        Demo,
        Done
    }

    /// <summary>
    /// The headless proof session used by the plugin and the simulated proof. It owns the
    /// 120-frame idle window, the demo clock, the drawn and word-update counts, frame timing
    /// and the failure/invalid reasons. The runtime only supplies the view, camera, scene
    /// and media facts around it.
    /// </summary>
    public sealed class ProofSession
    {
        public const double DurationSeconds = DemoTimeline.DurationSeconds;
        public const int IdleFrameCount = 120;
        public const double MaxDeltaMs = 0.30;

        private readonly DemoPlayback _playback = new DemoPlayback();
        private double _idleSum;
        private double _demoSum;
        private int _sceneHandle;
        private int _sceneCount;

        public ProofPhase Phase { get; private set; } = ProofPhase.Done;

        public bool Running
        {
            get { return Phase != ProofPhase.Done; }
        }

        public bool InDemo
        {
            get { return Phase == ProofPhase.Demo; }
        }

        public bool IdleDone
        {
            get { return IdleFrames >= IdleFrameCount; }
        }

        public int IdleFrames { get; private set; }

        public int DemoFrames { get; private set; }

        public int Drawn { get; private set; }

        /// <summary>One count per word shown; 12 for a full 12 s demo, never one per frame.</summary>
        public int WordUpdates { get; private set; }

        public int Total
        {
            get { return DemoTimeline.WordCount; }
        }

        /// <summary>The first draw failure reason seen while the demo ran, or empty.</summary>
        public string Failure { get; private set; } = string.Empty;

        /// <summary>Why the timing run is invalid, or empty when the run is valid.</summary>
        public string InvalidReason { get; private set; } = string.Empty;

        public bool Invalid
        {
            get { return InvalidReason.Length > 0; }
        }

        public double IdleAverageMs
        {
            get { return IdleFrames > 0 ? _idleSum / IdleFrames : 0.0; }
        }

        public double DemoAverageMs
        {
            get { return DemoFrames > 0 ? _demoSum / DemoFrames : 0.0; }
        }

        public double DeltaMs
        {
            get { return DemoAverageMs - IdleAverageMs; }
        }

        public bool FramePass
        {
            get { return FramePassFor(Invalid, IdleFrames, DemoFrames, RoundedMs(DeltaMs)); }
        }

        /// <summary>Round a timing number to the 0.01 ms shown in the proof lines.</summary>
        public static double RoundedMs(double value)
        {
            if (double.IsNaN(value) || double.IsInfinity(value))
            {
                return 0.0;
            }

            var rounded = Math.Round(value, 2, MidpointRounding.AwayFromZero);
            return rounded == 0.0 ? 0.0 : rounded;
        }

        /// <summary>
        /// The one pass rule shared by ProofSession and ProofReport: valid, a full 120-frame
        /// idle window, at least one demo frame, and a delta at or below 0.30 ms.
        /// </summary>
        public static bool FramePassFor(bool invalid, int idleFrames, int demoFrames, double deltaMs)
        {
            return !invalid && idleFrames == IdleFrameCount && demoFrames > 0 &&
                   deltaMs <= MaxDeltaMs + 1e-9;
        }

        public void Start(double now)
        {
            Start(now, 0, 1);
        }

        public void Start(double now, int sceneHandle, int sceneCount)
        {
            _playback.Stop();
            Phase = ProofPhase.Idle;
            IdleFrames = 0;
            DemoFrames = 0;
            Drawn = 0;
            WordUpdates = 0;
            _idleSum = 0.0;
            _demoSum = 0.0;
            Failure = string.Empty;
            InvalidReason = string.Empty;
            _sceneHandle = sceneHandle;
            _sceneCount = sceneCount;
        }

        /// <summary>
        /// A game load or a scene change during the run makes the timing invalid. The first
        /// reason is kept, so the proof can name exactly what happened.
        /// </summary>
        public void ObserveWorld(bool loading, int sceneHandle, int sceneCount)
        {
            if (Phase == ProofPhase.Done || Invalid)
            {
                return;
            }

            if (loading)
            {
                Invalidate("game load detected during the proof run");
                return;
            }

            if (sceneHandle != _sceneHandle || sceneCount != _sceneCount)
            {
                Invalidate("scene changed during the proof run");
            }
        }

        public void Invalidate(string reason)
        {
            if (Invalid)
            {
                return;
            }

            var clean = string.IsNullOrEmpty(reason)
                ? "the run was marked invalid"
                : reason.Replace('\r', ' ').Replace('\n', ' ').Trim();
            InvalidReason = clean;
        }

        /// <summary>
        /// One frame of the proof window. Frames with a menu open are skipped, never counted.
        /// A scene change or a game load marks the whole run invalid and stops sampling.
        /// </summary>
        public void SampleFrame(double milliseconds, bool menuOpen, bool loading,
            int sceneHandle, int sceneCount)
        {
            if (Phase == ProofPhase.Done)
            {
                return;
            }

            ObserveWorld(loading, sceneHandle, sceneCount);
            if (Invalid || menuOpen)
            {
                return;
            }

            if (double.IsNaN(milliseconds) || double.IsInfinity(milliseconds) || milliseconds < 0.0)
            {
                return;
            }

            if (Phase == ProofPhase.Idle)
            {
                _idleSum += milliseconds;
                IdleFrames++;
            }
            else if (Phase == ProofPhase.Demo)
            {
                _demoSum += milliseconds;
                DemoFrames++;
            }
        }

        public void BeginDemo(double now)
        {
            if (Phase != ProofPhase.Idle || Invalid)
            {
                return;
            }

            Phase = ProofPhase.Demo;
            _playback.Start(now);
        }

        public void Stop()
        {
            _playback.Stop();
            Phase = ProofPhase.Done;
        }

        public void MarkFinished()
        {
            _playback.MarkFinished();
            Phase = ProofPhase.Done;
        }

        public void RecordFailure(string reason)
        {
            if (string.IsNullOrEmpty(Failure) && !string.IsNullOrEmpty(reason))
            {
                Failure = reason;
            }
        }

        public void TakeDue(double now, List<DemoWord> output)
        {
            if (output != null)
            {
                output.Clear();
            }

            if (Phase == ProofPhase.Demo)
            {
                _playback.TakeDue(now, output);
            }
        }

        /// <summary>
        /// Draw one due word through the supplied draw check. True means it drew and counted;
        /// false keeps the count unchanged. A throw is caught and recorded as the failure reason.
        /// </summary>
        public bool TryDraw(DemoWord word, Func<DemoWord, bool> draw)
        {
            if (word == null || draw == null || Phase != ProofPhase.Demo)
            {
                return false;
            }

            try
            {
                if (!draw(word))
                {
                    return false;
                }
            }
            catch (Exception exception)
            {
                RecordFailure("demo view threw: " + exception.Message.Replace('\r', ' ').Replace('\n', ' ').Trim());
                return false;
            }

            Drawn++;
            WordUpdates++;
            return true;
        }

        /// <summary>True when the demo clock reached its twelve-second end.</summary>
        public bool IsOver(double now)
        {
            return Phase == ProofPhase.Demo && (_playback.ReachedEnd(now) || _playback.Finished);
        }

        public double Elapsed(double now)
        {
            return _playback.Elapsed(now);
        }
    }

}
