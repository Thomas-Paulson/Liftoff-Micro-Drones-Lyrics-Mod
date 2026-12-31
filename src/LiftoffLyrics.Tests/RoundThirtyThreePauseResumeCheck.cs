using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using LiftoffLyrics.Core;

namespace LiftoffLyrics.Tests
{
    /// <summary>
    /// 1.161.80 round 33: pause and resume word state. A word shown at the pause must stay
    /// up, and the resumed queue must start at the next word, not again at a word that is
    /// already on screen. A pause at a word change resumes with the right next word.
    /// </summary>
    internal static class RoundThirtyThreePauseResumeCheck
    {
        public static void Run()
        {
            Program.Section("round 33 pause and resume word state (1.161.80)");
            CheckResumeDoesNotOfferShownWordAgain();
            CheckResumeBranchKeepsQueue();
        }

        private static NowPlayingSnapshot Snap(double position, bool playing, double unix)
        {
            return new NowPlayingSnapshot
            {
                Title = "Pause Song", Artist = "Pause Band", Playing = playing, Position = position,
                Duration = 60.0, HasPosition = true, UpdatedUnix = unix,
                PlaybackState = playing ? MediaPlaybackState.Playing : MediaPlaybackState.Paused
            };
        }

        private static LyricTrack WordTrack()
        {
            var lrc = "[00:01.00]<00:01.00>one <00:01.40>two <00:01.80>three <00:02.20>four\n" +
                      "[00:05.00]<00:05.00>five <00:05.40>six <00:05.80>seven <00:06.20>eight\n";
            return LyricFormat.Parse(lrc, "pause.lrc", 3.0).Finish();
        }

        private sealed class Play
        {
            public LyricConductor Conductor;
            public PlacedCues Placed = new PlacedCues();
            public List<string> Shown = new List<string>();
            public double Unix = 1000.0;
            public double Game;

            public Play()
            {
                Conductor = new LyricConductor { LeadSeconds = 0.35 };
                Conductor.FindLyrics = delegate(string artist, string title) { return WordTrack(); };
                Unix += 0.4;
                Game += 0.4;
                Conductor.Poll(Snap(0.4, true, Unix), Unix, Game, 0.4);
            }

            /// <summary>Run to the given song time and take every cue the painter would take.</summary>
            public void RunTo(double until)
            {
                for (var step = 0; step < 200 && Conductor.Time < until - 1e-9; step++)
                {
                    Unix += 0.05;
                    Game += 0.05;
                    Conductor.Tick(0.05);
                    Conductor.Poll(Snap(Conductor.Clock.Position, true, Unix), Unix, Game, 0.05);
                    TakeDue();
                }

                TakeDue();
            }

            private void TakeDue()
            {
                var track = Conductor.Track;
                while (Conductor.Queue.Remaining > 0 && Conductor.Queue.Cursor >= 0 &&
                       Conductor.Queue.Cursor < Conductor.Queue.Window.Count)
                {
                    var due = CueSheet.WordTime(Conductor.Queue.Window, Conductor.Queue.Cursor, track);
                    if (due - Conductor.Time > 0.35)
                    {
                        break;
                    }

                    var token = Conductor.Queue.Window[Conductor.Queue.Cursor];
                    var keys = PlacedCues.Keys(Conductor.Queue.Window, Conductor.Queue.Cursor, 1);
                    if (!Placed.TryPlace(keys))
                    {
                        break;
                    }

                    Shown.Add(token.Text);
                    Conductor.Queue.Advance(1);
                }
            }

            public ConductorEvent Pause(double at)
            {
                Unix += 0.4;
                Game += 0.4;
                return Conductor.Poll(Snap(at, false, Unix), Unix, Game, 0.4);
            }

            public ConductorEvent Resume(double at)
            {
                Unix += 0.4;
                Game += 0.4;
                return Conductor.Poll(Snap(at, true, Unix), Unix, Game, 0.4);
            }

            public bool FrontIsNextUnshown(out string front, out double cue, out int held)
            {
                front = string.Empty;
                cue = 0.0;
                held = 0;
                var queue = Conductor.Queue;
                if (queue.Remaining <= 0 || queue.Cursor < 0 || queue.Cursor >= queue.Window.Count)
                {
                    return false;
                }

                var track = Conductor.Track;
                for (var i = queue.Cursor; i < queue.Window.Count; i++)
                {
                    var t = queue.Window[i];
                    if (Placed.Holds(PlacedCues.Key(t.Line, t.WordInLine)))
                    {
                        held++;
                    }
                }

                var token = queue.Window[queue.Cursor];
                front = token.Text ?? string.Empty;
                cue = CueSheet.WordTime(queue.Window, queue.Cursor, track);
                return held == 0;
            }
        }

        private static void CheckResumeDoesNotOfferShownWordAgain()
        {
            // Pause after the third word, then resume at the same place.
            var play = new Play();
            play.RunTo(1.55);
            var shownAtPause = new List<string>(play.Shown);
            var pause = play.Pause(1.55);
            var heldAtPause = play.Conductor.Time;
            var resume = play.Resume(1.55);
            string front;
            double cue;
            int held;
            var cleanFront = play.FrontIsNextUnshown(out front, out cue, out held);
            var okAfterThree = pause == ConductorEvent.Pause && resume == ConductorEvent.Resume &&
                               shownAtPause.Count == 3 && string.Join(",", shownAtPause.ToArray()) == "one,two,three" &&
                               cleanFront && front == "four" && cue > heldAtPause &&
                               play.Placed.Holds(PlacedCues.Key(0, 0)) &&
                               play.Placed.Holds(PlacedCues.Key(0, 1)) &&
                               play.Placed.Holds(PlacedCues.Key(0, 2));

            // Pause exactly at the change from "two" to "three": the resume starts at "three".
            var atChange = new Play();
            atChange.RunTo(1.25);
            var shownAtChange = new List<string>(atChange.Shown);
            var pauseChange = atChange.Pause(1.25);
            var resumeChange = atChange.Resume(1.25);
            string front2;
            double cue2;
            int held2;
            var cleanFront2 = atChange.FrontIsNextUnshown(out front2, out cue2, out held2);
            var okAtChange = pauseChange == ConductorEvent.Pause && resumeChange == ConductorEvent.Resume &&
                             shownAtChange.Count == 2 && string.Join(",", shownAtChange.ToArray()) == "one,two" &&
                             cleanFront2 && front2 == "three" && cue2 > 1.25;

            Program.Check(okAfterThree && okAtChange,
                "pause and resume keep the shown words up and the resumed queue starts at the next word: " +
                "after 'one,two,three' the front is '" + front + "' at " + cue.ToString("0.00") +
                " (held cues ahead " + held + "), after 'one,two' the front is '" + front2 + "' at " +
                cue2.ToString("0.00") + " (held cues ahead " + held2 + ")");
        }

        private static void CheckResumeBranchKeepsQueue()
        {
            var conductor = Norm(Read("src", "LiftoffLyrics.Core", "LyricConductor.cs"));
            var resume = Between(conductor,
                "var resumeAt = hasPosition && reported > _clock.Position ? reported : _clock.Position;",
                "return ConductorEvent.Resume;");
            var ok = resume.Length > 0 &&
                     resume.Contains("UpdateLines();") &&
                     resume.Contains("SkipGoneCues();") &&
                     !resume.Contains("RestartFromClock();");
            Program.Check(ok,
                "the resume branch keeps the word queue cursor and only refreshes the line and drops gone cues, " +
                "so a word already up is not offered again");
        }

        private static string Norm(string text)
        {
            return text.Replace("\r\n", "\n").Replace('\r', '\n');
        }

        private static string Between(string text, string start, string end)
        {
            if (string.IsNullOrEmpty(text))
            {
                return string.Empty;
            }

            var from = text.IndexOf(start, StringComparison.Ordinal);
            if (from < 0)
            {
                return string.Empty;
            }

            from += start.Length;
            var to = text.IndexOf(end, from, StringComparison.Ordinal);
            return to < 0 ? text.Substring(from) : text.Substring(from, to - from);
        }

        private static string Read(params string[] parts)
        {
            var path = Path.Combine(parts);
            return File.Exists(path) ? File.ReadAllText(path) : string.Empty;
        }
    }
}
