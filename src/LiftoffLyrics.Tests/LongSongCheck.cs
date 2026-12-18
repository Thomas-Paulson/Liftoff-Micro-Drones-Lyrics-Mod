using System;
using System.Globalization;
using System.IO;
using LiftoffLyrics.Core;

namespace LiftoffLyrics.Tests
{
    /// <summary>
    /// 1.92.0 long-song check: 8 minutes, 300 phrases, 100 lines at 90 fps. It uses the
    /// real placement, fade, retire and HUD code and writes testout/long-song.txt.
    /// </summary>
    internal static class LongSongCheck
    {
        public static void Run()
        {
            Program.Section("1.92.0 long song: 8 minutes, 300 phrases, 90 fps");

            var font = TrueTypeFont.Load(Path.Combine("tools", "fonts", "ArchivoBlack-Regular.ttf"));
            Program.Check(font != null, "the real font loads for the long-song check");
            if (font == null)
            {
                return;
            }

            var result = SongSoak.RunLongSong(font);
            var inv = CultureInfo.InvariantCulture;
            var summary = result.ToLongSummary();
            Directory.CreateDirectory("testout");
            var reportPath = Path.Combine("testout", "long-song.txt");
            File.WriteAllText(reportPath, summary);

            Program.Check(result.Phrases == 300 && result.ThreeWordPhrases == 300,
                "the long song has 300 phrases of 3 words (" + result.Phrases + " phrases, " +
                result.ThreeWordPhrases + " with 3 words)");
            Program.Check(result.LineCount == 100 &&
                          result.Seconds >= 480.0 && result.Seconds <= 495.0,
                "the long song covers 8 minutes at 90 fps (" +
                result.Seconds.ToString("0.0", inv) + " s, " + result.LineCount + " lines)");
            Program.Check(result.PhrasesPlaced == 300 && result.Skipped == 0 &&
                          result.Duplicates == 0,
                "all 300 phrases are placed once, with no skips (" +
                result.PhrasesPlaced + " placed, " + result.Skipped + " skipped, " +
                result.Duplicates + " duplicates)");
            Program.Check(result.CueMisses == 0 &&
                          result.WorstCueDelay <= SongSoak.CueToleranceSeconds + 1e-9,
                "every phrase is placed within one frame of its cue (worst delay " +
                result.WorstCueDelay.ToString("0.0000", inv) + " s, limit " +
                SongSoak.CueToleranceSeconds.ToString("0.0000", inv) + " s)");
            Program.Check(result.AppearMisses == 0 &&
                          result.WorstAppearDelay <= SongSoak.AppearToleranceSeconds + 1e-9,
                "every phrase first appears within one frame plus the fade-in (worst " +
                result.WorstAppearDelay.ToString("0.0000", inv) + " s, limit " +
                SongSoak.AppearToleranceSeconds.ToString("0.0000", inv) + " s)");
            Program.Check(result.MaxLive <= SongSoak.MaxLiveLimit &&
                          result.MaxLiveAtOnce <= SongSoak.MaxPatchesLimit &&
                          result.MaxPatches <= SongSoak.MaxPatchesLimit &&
                          result.MaxTaken <= SongSoak.MaxPatchesLimit,
                "live phrases and patches stay under their limits (live " + result.MaxLive +
                ", live+fading " + result.MaxLiveAtOnce + ", patches " + result.MaxPatches +
                ", taken " + result.MaxTaken + ")");
            Program.Check(result.MaxCached <= SongSoak.MaxCachedLimit &&
                          result.MaxHudBoxes <= SongSoak.MaxHudBoxesLimit &&
                          result.MaxHudItems <= SongSoak.MaxPatchesLimit &&
                          result.MaxTimers <= SongSoak.MaxTimersLimit,
                "cached objects, HUD boxes, HUD items and timers stay under their limits (cached " +
                result.MaxCached + ", HUD boxes " + result.MaxHudBoxes + ", items " +
                result.MaxHudItems + ", timers " + result.MaxTimers + ")");
            Program.Check(result.After.Live == 0 && result.After.Fading == 0 &&
                          result.After.Taken == 0 && result.After.Patches == 0 &&
                          result.After.HudBoxes == 0 && result.After.HudItems == 0 &&
                          result.After.Docked == 0 && result.After.Timers == 0,
                "after the last phrase fades, all counts are zero (" +
                result.After.Describe() + ")");
            Program.Check(result.TimingOk,
                "no timing slowdown over the long song (worst frame " +
                result.WorstFrameMs.ToString("0.000", inv) + " ms, first quarter mean " +
                result.FirstQuarterMeanMs.ToString("0.0000", inv) + " ms, last quarter mean " +
                result.LastQuarterMeanMs.ToString("0.0000", inv) + " ms)");
            Program.Check(result.DockedPhrases > 0 && result.GapFillCalls > 0,
                "the real HUD docking and gap fill code ran (" + result.DockedPhrases +
                " docked, " + result.GapFillCalls + " gap fill calls)");
            Program.Check(result.Clean, "the long-song run passes all limits");
            Program.Check(File.Exists(reportPath) &&
                          summary.Contains("Phrases placed: 300 / 300") &&
                          summary.Contains("Result: PASS") &&
                          summary.Contains("300 phrases of 3 words") &&
                          summary.Contains("slowdown none"),
                "the short long-song summary is written to testout/long-song.txt");

            Program.Note("long song: " + result.PhrasesPlaced + " / 300 phrases, worst cue delay " +
                         result.WorstCueDelay.ToString("0.0000", inv) + " s, worst frame " +
                         result.WorstFrameMs.ToString("0.000", inv) + " ms, last/first quarter " +
                         result.LastQuarterMeanMs.ToString("0.0000", inv) + "/" +
                         result.FirstQuarterMeanMs.ToString("0.0000", inv) + " ms");
        }
    }
}
