using System;
using System.Collections.Generic;
using System.IO;
using LiftoffLyrics.Core;

namespace LiftoffLyrics.Tests
{
    /// <summary>
    /// 1.161.88 round 45: the next song's lyric state at a queued song change. StartSong
    /// calls the runtime's FindLyrics (and the lookup request) for the new song before
    /// Poll returns SongChanged. The runtime's SongChanged branch then cleared
    /// _lyricChoices, _lyricChoiceIndex, _lyricPath, _lyricFit, _lyricOrigin and
    /// _lookupProblem after the fact, wiping what the new song had just chosen. The
    /// next-file key found no choices and stepped to a song file instead of the next
    /// lyric set, and the fit and source read blank for the new song. The branch now
    /// keeps the new song's lyric state; UseChoice clears an old lookup problem, and
    /// ResetSafeMode(true) keeps the new song's lookup note.
    /// </summary>
    internal static class RoundFortyFiveSongChangeLyricStateCheck
    {
        public static void Run()
        {
            Program.Section("round 45 queued song change keeps the new song's lyric state (1.161.88)");
            var runtime = Norm(Read("src", "LiftoffLyrics", "LyricRuntime.cs"));

            // Premise, real conductor: a song change straight from song A to a playing
            // song B runs FindLyrics for B inside that same Poll call, before the runtime
            // branch after Poll can run. So per-song lyric state for B is already built.
            var asked = new List<string>();
            var conductor = new LyricConductor { LeadSeconds = 0.35 };
            var trackA = LyricFormat.Parse("[00:00.50]<00:00.50>alpha <00:01.00>beta\n[00:02.00]<00:02.00>gamma\n", "a.lrc", 3.0).Finish();
            var trackB = LyricFormat.Parse("[00:00.50]<00:00.50>delta <00:01.00>echo\n", "b.lrc", 3.0).Finish();
            conductor.FindLyrics = delegate(string artist, string title)
            {
                asked.Add(title);
                return title == "Song B" ? trackB : trackA;
            };
            var unix = 1000.0;
            var game = 0.0;
            unix += 0.4;
            game += 0.4;
            conductor.Poll(Snap("Song A", "Band", 0.4, unix), unix, game, 0.4);
            unix += 2.0;
            game += 2.0;
            conductor.Tick(2.0);
            conductor.Poll(Snap("Song A", "Band", 2.4, unix), unix, game, 2.0);
            asked.Clear();
            unix += 0.4;
            game += 0.4;
            var evt = conductor.Poll(Snap("Song B", "Band", 0.3, unix), unix, game, 0.4);
            Program.Check(evt == ConductorEvent.SongChanged && asked.Contains("Song B") &&
                          string.Equals(conductor.Title, "Song B", StringComparison.Ordinal) &&
                          ReferenceEquals(conductor.Track, trackB),
                "a queued next song runs FindLyrics for the new song inside the same Poll that returns SongChanged, so its lyric state is already built when the runtime branch runs");

            // The SongChanged branch must not wipe the state the new song just set.
            var changed = Between(runtime, "else if (_conductor.SongKey != before)", "else if (evt == ConductorEvent.Seek)");
            var wipes = changed.Contains("_lyricChoices.Clear();") ||
                        changed.Contains("_lyricChoiceIndex = -1;") ||
                        changed.Contains("_lyricFit = string.Empty;") ||
                        changed.Contains("_lyricOrigin = StateLyricSources.None;") ||
                        changed.Contains("_lookupProblem = null;");
            Program.Check(changed.Contains("ResetSafeMode(true)") &&
                          changed.Contains("ClearWordsForChange();") &&
                          changed.Contains("ApplySongLook();") && !wipes,
                "the SongChanged branch keeps the new song's lyric choices, index, path, fit, origin and lookup note instead of wiping them after StartSong chose them");

            // The safe-mode reset keeps the new song's lyric note when asked, and still
            // clears it for a picked song and a scene reset (the default call).
            var reset = Between(runtime, "private void ResetSafeMode(bool keepLyricNote = false)", "True when the local song file owns the words");
            var clearDefault = Between(runtime, "private void ResetWordsForNewSong()", "private void NextStyle(double now)");
            Program.Check(reset.Contains("keepLyricNote") && reset.Contains("if (!keepLyricNote)") &&
                          Statement(reset, "_lyricsWhy = null;") != string.Empty &&
                          clearDefault.Contains("ResetSafeMode();"),
                "ResetSafeMode keeps _lyricsWhy and _lookupProblem only when the song change asks, and ResetWordsForNewSong still clears them with the plain call");

            // FindLyrics owns the per-song fit and origin when no set fits, and UseChoice
            // settles an old lookup problem when it chooses the new track.
            var find = Between(runtime, "private LyricTrack FindLyrics(string artist, string title, bool quiet)", "private void LogLyricWhy(");
            var noSet = Between(find, "if (_lyricChoices.Count == 0)", "// The best fit wins");
            var noFit = Between(find, "if (best < 0)\n            {\n                _lyricChoiceIndex = -1;", "UseChoice(best, false);");
            var use = Between(runtime, "private void UseChoice(int index, bool announce)", "private static LyricCandidate LocalCandidate(");
            Program.Check(noSet.Contains("_lyricFit = \"no set found\";") &&
                          noFit.Contains("_lyricFit = \"no set fits this track\";") &&
                          noFit.Contains("_lyricOrigin = StateLyricSources.None;") &&
                          use.Contains("_lookupProblem = null;"),
                "FindLyrics sets the new song's fit and origin itself when no set is found or fits, and UseChoice clears an old lookup problem when it chooses the new track");
        }

        private static NowPlayingSnapshot Snap(string title, string artist, double position, double unix)
        {
            return new NowPlayingSnapshot
            {
                Title = title, Artist = artist, Playing = true, Position = position,
                Duration = 3.0, HasPosition = true, UpdatedUnix = unix,
                PlaybackState = MediaPlaybackState.Playing
            };
        }

        private static string Norm(string text)
        {
            return (text ?? string.Empty).Replace("\r\n", "\n").Replace('\r', '\n');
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

        private static string Statement(string source, string token)
        {
            if (string.IsNullOrEmpty(source))
            {
                return string.Empty;
            }

            var at = source.IndexOf(token, StringComparison.Ordinal);
            if (at < 0)
            {
                return string.Empty;
            }

            var begin = source.LastIndexOf('\n', at);
            begin = begin < 0 ? 0 : begin + 1;
            var end = source.IndexOf(';', at + token.Length);
            return end > at ? source.Substring(begin, end - begin + 1) : string.Empty;
        }

        private static string Read(params string[] parts)
        {
            var path = Path.Combine(parts);
            return File.Exists(path) ? File.ReadAllText(path) : string.Empty;
        }
    }
}
