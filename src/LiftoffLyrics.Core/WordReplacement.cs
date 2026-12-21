using System;

namespace LiftoffLyrics.Core
{
    /// <summary>
    /// 1.113.0 word replacement rule: an old live word may be replaced by the next word only
    /// when it is more than three words ago and its spot is a good, still-valid placement
    /// for that next word. The current sung word, docked/HUD words and fading words are
    /// never touched. The old word fades out while the new word fades in at the same pose.
    /// </summary>
    public static class WordReplacementRules
    {
        /// <summary>Words strictly older than this many words may be replaced.</summary>
        public const int MinWordsBetween = 3;

        /// <summary>The replacement spot must beat the best free spot by this score margin.</summary>
        public const double BetterMargin = 0.02;

        /// <summary>True when every held word of the old phrase is more than 3 words ago.</summary>
        public static bool IsOldEnough(int nextFirstWord, int oldFirstWord, int oldWordsHeld)
        {
            if (nextFirstWord < 0 || oldFirstWord < 0 || oldWordsHeld < 1)
            {
                return false;
            }

            var oldLastWord = oldFirstWord + oldWordsHeld - 1;
            return nextFirstWord - oldLastWord > MinWordsBetween;
        }

        /// <summary>
        /// 1.125.0: cross-line replacement check using line-relative word places, not
        /// window indexes. The old phrase may be on the current line or the line before.
        /// </summary>
        public static bool IsOldEnoughAcrossLines(int currentLine, int currentWordInLine,
            int oldLine, int oldWordStartInLine, int oldWordsHeld, int oldLineWordCount)
        {
            if (currentLine < 0 || currentWordInLine < 0 || oldLine < 0 ||
                oldWordStartInLine < 0 || oldWordsHeld < 1 || currentLine < oldLine ||
                currentLine - oldLine > 1)
            {
                return false;
            }

            if (currentLine == oldLine)
            {
                return IsOldEnough(currentWordInLine, oldWordStartInLine, oldWordsHeld);
            }

            var oldLast = oldWordStartInLine + oldWordsHeld - 1;
            if (oldLineWordCount <= 0 || oldLast >= oldLineWordCount)
            {
                return false;
            }

            var between = oldLineWordCount - 1 - oldLast + currentWordInLine;
            return between >= MinWordsBetween;
        }

        /// <summary>
        /// 1.145.0: true when every held word of an old phrase is more than three words ago
        /// when counted through the whole track. This lets a live Tricks word from any earlier
        /// line be replaced, not only a word from the line before.
        /// The exact boundary follows IsOldEnough: a word 3 words ago is still protected.
        /// </summary>
        public static bool IsOldEnoughInTrack(LyricTrack track, int currentLine, int currentWordInLine,
            int oldLine, int oldWordStartInLine, int oldWordsHeld)
        {
            if (track == null || currentLine < 0 || currentWordInLine < 0 || oldLine < 0 ||
                oldWordStartInLine < 0 || oldWordsHeld < 1 || oldLine > currentLine ||
                currentLine >= track.Count || oldLine >= track.Count)
            {
                return false;
            }

            var oldLineWordCount = WordsInLine(track, oldLine);
            var currentLineWordCount = WordsInLine(track, currentLine);
            var oldLast = oldWordStartInLine + oldWordsHeld - 1;
            if (oldLineWordCount <= 0 || currentLineWordCount <= 0 || oldLast >= oldLineWordCount ||
                currentWordInLine >= currentLineWordCount)
            {
                return false;
            }

            if (currentLine == oldLine)
            {
                return IsOldEnough(currentWordInLine, oldWordStartInLine, oldWordsHeld);
            }

            var between = oldLineWordCount - 1 - oldLast;
            for (var line = oldLine + 1; line < currentLine; line++)
            {
                between += WordsInLine(track, line);
            }

            between += currentWordInLine;
            return between >= MinWordsBetween;
        }

        /// <summary>
        /// Tricks mode keeps every group of a line-timed line on screen for its hold.
        /// A later group of the same line must not replace an earlier one. Word-timed
        /// lines, earlier lines and Normal mode keep their existing replacement rule.
        /// </summary>
        public static bool SameLineReplaceAllowed(LyricTrack track, bool tricksMode,
            int currentLine, int oldLine)
        {
            if (!tricksMode || currentLine != oldLine)
            {
                return true;
            }

            return CueSheet.HasExactWordTimes(track, currentLine);
        }

        private static int WordsInLine(LyricTrack track, int line)
        {
            if (track == null || line < 0 || line >= track.Count)
            {
                return 0;
            }

            var words = track.Lines[line].Words;
            return words != null ? words.Length : 0;
        }

        /// <summary>1.128.0: true while a word is still the one being sung at <paramref name="songTime"/>.</summary>
        public static bool HoldsSungWord(double songTime, double cue, double nextCue)
        {
            return songTime + 1e-6 >= cue && songTime + 1e-6 < nextCue;
        }

        /// <summary>
        /// 1.156.13: true when any held word of a phrase is the word being sung at
        /// <paramref name="songTime"/>. Used by HUD trim so the sung word is never removed.
        /// </summary>
        public static bool PhraseHoldsSungWord(LyricTrack track, int lineIndex, int lineWordStart,
            int wordsHeld, PhrasePlan phrase, double songTime)
        {
            if (phrase == null || wordsHeld < 1)
            {
                return false;
            }

            var times = phrase.WordTimes ?? new double[0];
            var line = track != null && lineIndex >= 0 && lineIndex < track.Count
                ? track.Lines[lineIndex]
                : null;
            var count = wordsHeld;
            for (var k = 0; k < count; k++)
            {
                if (k >= times.Length)
                {
                    return true;
                }

                var cue = times[k];
                double nextCue;
                if (k + 1 < times.Length)
                {
                    nextCue = times[k + 1];
                }
                else if (line != null && line.Words != null &&
                         lineWordStart + k + 1 < line.Words.Length)
                {
                    nextCue = CueTiming.WordTime(line, lineWordStart + k + 1);
                }
                else if (line != null)
                {
                    nextCue = LineEndForLastWord(line, cue);
                }
                else
                {
                    nextCue = cue + 0.3;
                }

                if (HoldsSungWord(songTime, cue, nextCue))
                {
                    return true;
                }
            }

            return false;
        }

        /// <summary>
        /// 1.128.0: finite end for the last word of an old line. The old line's cue end or
        /// own end replaces infinity, so a phrase that ends its line can be replaced later.
        /// </summary>
        public static double LineEndForLastWord(TimedLine line, double cue)
        {
            if (line == null)
            {
                return cue + 0.3;
            }

            var end = line.CueEnd > line.Start ? line.CueEnd : line.End;
            if (double.IsNaN(end) || double.IsInfinity(end) || end <= cue)
            {
                end = line.End;
            }

            if (double.IsNaN(end) || double.IsInfinity(end) || end <= cue)
            {
                end = cue + 0.3;
            }

            return end;
        }

        /// <summary>True when the old word must not be replaced.</summary>
        public static bool IsProtected(bool active, bool showing, bool docked, bool hudDocked,
            bool hudPlaced, bool fading, bool fadeOutByGame, bool ghost, bool holdsSungWord)
        {
            return !active || !showing || docked || hudDocked || hudPlaced || fading ||
                   fadeOutByGame || ghost || holdsSungWord;
        }

        /// <summary>The next phrase fits the old word's box at the same cap height and rotation.</summary>
        public static bool SpotFits(double oldWidth, double oldHeight, double newWidth, double newHeight)
        {
            if (!Finite(oldWidth) || !Finite(oldHeight) || !Finite(newWidth) || !Finite(newHeight))
            {
                return false;
            }

            return oldWidth > 0.0 && oldHeight > 0.0 && newWidth > 0.0 && newHeight > 0.0 &&
                   newWidth <= oldWidth + 1e-6 && newHeight <= oldHeight + 1e-6;
        }

        /// <summary>
        /// True when the old spot is a good placement: the phrase fits, the spot is clear of
        /// the other placed words, and it is better than the best free spot (or there is no
        /// free spot at all, so the old spot is the only good place for the next word).
        /// </summary>
        public static bool IsGoodSpot(bool fits, bool conflicts, bool hasNewSpot,
            double oldScore, double bestNewScore)
        {
            if (!fits || conflicts)
            {
                return false;
            }

            if (!hasNewSpot)
            {
                return true;
            }

            if (!Finite(oldScore) || !Finite(bestNewScore))
            {
                return false;
            }

            return oldScore > bestNewScore + BetterMargin;
        }

        /// <summary>
        /// Fade timing for the old word. It starts fading exactly when the new word starts
        /// showing, so the two cross-fade in the same place with no gap and no pop.
        /// </summary>
        public static PatchTiming FadeTiming(double songTime, double newShowAt, double fadeSeconds)
        {
            var start = Math.Max(songTime, newShowAt);
            var fade = fadeSeconds > 0.0 ? fadeSeconds : SmoothArrivalRules.WordFadeInSeconds;
            return new PatchTiming { ShowAt = 0.0, FadeStart = start, HideAt = start + fade };
        }

        /// <summary>Target alpha of the old word at a song time while it fades out.</summary>
        public static double OldWordAlpha(double songTime, double oldShowAt, PatchTiming timing)
        {
            return CalmPlacement.Alpha(songTime, oldShowAt, timing, SmoothArrivalRules.WordFadeInSeconds);
        }

        /// <summary>Target alpha of the new word at a song time while it fades in.</summary>
        public static double NewWordAlpha(double songTime, double newShowAt, PatchTiming timing)
        {
            return CalmPlacement.Alpha(songTime, newShowAt, timing, SmoothArrivalRules.WordFadeInSeconds);
        }

        private static bool Finite(double value)
        {
            return !double.IsNaN(value) && !double.IsInfinity(value);
        }
    }
}
