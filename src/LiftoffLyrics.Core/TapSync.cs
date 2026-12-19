using System;
using System.Collections.Generic;

namespace LiftoffLyrics.Core
{
    /// <summary>
    /// Tap sync: he presses one key on the beat of a line, and the words move to match.
    /// A press only counts when it lands near a cue start. The shift is measured against the
    /// unshifted song position, so several presses average into one number instead of chasing
    /// each other, and it replaces the manual F5/F12 offset for that song.
    /// </summary>
    public sealed class TapSync
    {
        /// <summary>How far from a cue start a press may land and still count, in seconds.</summary>
        public const double DefaultWindow = 0.9;

        private double _sum;

        public TapSync()
        {
            Window = DefaultWindow;
        }

        /// <summary>Off until he turns it on: no press is read while it is off.</summary>
        public bool Enabled;

        /// <summary>Half width of the accepted window, in seconds.</summary>
        public double Window;

        /// <summary>Presses accepted for this song.</summary>
        public int Taps { get; private set; }

        /// <summary>The shift the words follow: the mean of the accepted presses.</summary>
        public double Offset { get; private set; }

        public bool HasShift
        {
            get { return Taps > 0; }
        }

        /// <summary>
        /// One press. <paramref name="songPosition"/> is the song position without any shift,
        /// and <paramref name="cueTimes"/> are the cue starts of the lines near this moment.
        /// False when the press is too far from every cue, or tap sync is off.
        /// </summary>
        public bool Tap(double songPosition, IList<double> cueTimes, out double delta)
        {
            delta = 0.0;
            if (!Enabled || cueTimes == null || cueTimes.Count == 0)
            {
                return false;
            }

            var best = double.MaxValue;
            var nearest = 0.0;
            for (var i = 0; i < cueTimes.Count; i++)
            {
                var distance = Math.Abs(songPosition - cueTimes[i]);
                if (distance < best)
                {
                    best = distance;
                    nearest = cueTimes[i];
                }
            }

            if (best > Math.Max(0.05, Window))
            {
                return false;
            }

            delta = songPosition - nearest;
            _sum += delta;
            Taps++;
            Offset = _sum / Taps;
            return true;
        }

        /// <summary>A saved shift for the song that just started.</summary>
        public void Restore(double offset, int taps)
        {
            _sum = offset * Math.Max(1, taps);
            Taps = Math.Max(0, taps);
            Offset = Taps > 0 ? offset : 0.0;
        }

        /// <summary>Back to no shift, for this song and the next.</summary>
        public void Clear()
        {
            _sum = 0.0;
            Taps = 0;
            Offset = 0.0;
        }
    }

    /// <summary>The cue starts a press may belong to: the lines around this moment.</summary>
    public static class TapTargets
    {
        /// <summary>
        /// Cue starts of the current line and the two either side of it, in song order. The
        /// cue times are the same ones the painter uses, so a press lands on what he sees.
        /// </summary>
        public static int Collect(LyricTrack track, double songPosition, CueRules rules, List<double> into)
        {
            if (into == null)
            {
                return 0;
            }

            into.Clear();
            if (track == null || track.Count == 0)
            {
                return 0;
            }

            var index = track.IndexAtStartOfGroup(songPosition);
            if (index < 0)
            {
                index = 0;
            }

            var first = Math.Max(0, index - 1);
            var last = Math.Min(track.Count - 1, index + 2);
            for (var line = first; line <= last; line++)
            {
                var tokens = track.BuildWindow(line, 1);
                if (tokens.Count == 0)
                {
                    continue;
                }

                var sheet = CueSheet.Build(tokens, 0, tokens.Count, track, rules);
                for (var cue = 0; cue < sheet.Count; cue++)
                {
                    into.Add(sheet.Times[cue]);
                }
            }

            into.Sort();
            return into.Count;
        }
    }
}
