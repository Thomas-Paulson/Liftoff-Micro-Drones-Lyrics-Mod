using System;
using System.Globalization;
using System.IO;
using LiftoffLyrics.Core;

namespace LiftoffLyrics.Tests
{
    /// <summary>
    /// 1.88.0 full-song soak: 60 phrases of 3 words over about 3.4 minutes at 90 fps while
    /// the player walks, turns and stands still. It uses the real placement, fade, retire
    /// and HUD gap fill code, checks for growth, and writes testout/soak.txt.
    /// </summary>
    internal static class SongSoakCheck
    {
        public static void Run()
        {
            Program.Section("full-song soak 1.88: 60 phrases, 3 words, 3.4 min, 90 fps");

            var font = TrueTypeFont.Load(Path.Combine("tools", "fonts", "ArchivoBlack-Regular.ttf"));
            Program.Check(font != null, "the real font loads for the full-song soak");
            if (font == null)
            {
                return;
            }

            var result = SongSoak.Run(font);
            var inv = CultureInfo.InvariantCulture;
            var text = result.ToText();
            Directory.CreateDirectory("testout");
            var reportPath = Path.Combine("testout", "soak.txt");
            File.WriteAllText(reportPath, text);

            Program.Check(result.Phrases == SongSoak.PhraseCount &&
                          result.ThreeWordPhrases == SongSoak.PhraseCount,
                "the soak has 60 phrases of 3 words (" + result.Phrases + " phrases, " +
                result.ThreeWordPhrases + " with 3 words)");
            Program.Check(result.PhrasesPlaced == SongSoak.PhraseCount && result.Skipped == 0,
                "all 60 phrases are placed; none skipped when the screen is busy (" +
                result.PhrasesPlaced + " placed, " + result.Skipped + " skipped)");
            Program.Check(result.Duplicates == 0,
                "no phrase is placed twice (" + result.Duplicates + " duplicates)");
            Program.Check(result.CueMisses == 0 &&
                          result.WorstCueDelay <= SongSoak.CueToleranceSeconds + 1e-9,
                "every phrase is placed at its cue time within one frame (worst delay " +
                result.WorstCueDelay.ToString("0.000", inv) + " s, limit " +
                SongSoak.CueToleranceSeconds.ToString("0.000", inv) + " s)");
            Program.Check(result.AppearMisses == 0 &&
                          result.WorstAppearDelay <= SongSoak.AppearToleranceSeconds + 1e-9,
                "every phrase first appears within one frame plus the 0.25 s fade-in (worst " +
                result.WorstAppearDelay.ToString("0.000", inv) + " s, limit " +
                SongSoak.AppearToleranceSeconds.ToString("0.000", inv) + " s)");
            Program.Check(result.MaxLiveAtOnce > 0 &&
                          result.MaxLiveAtOnce <= SongSoak.MaxPatchesLimit,
                "max live at once stays under the 14 patch limit (" + result.MaxLiveAtOnce +
                " live+fading, " + result.MaxLive + " live, " + result.MaxFading + " fading)");
            Program.Check(result.MaxFading > 0,
                "fading phrases are counted (max " + result.MaxFading + ")");
            Program.Check(result.MaxLive <= SongSoak.MaxLiveLimit,
                "live phrases stay under the 12 word limit (" + result.MaxLive + ")");
            Program.Check(result.MaxTaken <= SongSoak.MaxPatchesLimit &&
                          result.MaxPatches <= SongSoak.MaxPatchesLimit,
                "taken spots and painter patches stay under 14 (taken " + result.MaxTaken +
                ", patches " + result.MaxPatches + ")");
            Program.Check(result.MaxCached <= SongSoak.MaxCachedLimit,
                "cached patch objects stay under the 16 object cap (" + result.MaxCached + ")");
            Program.Check(result.MaxHudBoxes <= SongSoak.MaxHudBoxesLimit &&
                          result.MaxHudItems <= SongSoak.MaxPatchesLimit,
                "HUD boxes stay under 3 and HUD list items under 14 (boxes " +
                result.MaxHudBoxes + ", list " + result.MaxHudItems + ")");
            Program.Check(result.MaxTimers <= SongSoak.MaxTimersLimit,
                "timers stay under 12 (" + result.MaxTimers + ")");
            Program.Check(result.After.Live == 0 && result.After.Fading == 0 &&
                          result.After.Taken == 0 && result.After.Patches == 0 &&
                          result.After.HudBoxes == 0 && result.After.HudItems == 0 &&
                          result.After.Docked == 0 && result.After.Timers == 0,
                "after the last phrase fades, live, taken, patches, HUD boxes and timers are zero (" +
                result.After.Describe() + ")");
            Program.Check(result.DockedPhrases > 0 && result.GapFillCalls > 0,
                "the real HUD docking and HUD gap fill code ran (" + result.DockedPhrases +
                " docked, " + result.GapFillCalls + " gap fill calls, " +
                result.GapFillHits + " hits)");
            Program.Check(result.Clean, "the full-song soak passes all limits");
            Program.Check(File.Exists(reportPath) &&
                          text.Contains("Phrases placed: 60 / 60") &&
                          text.Contains("Max live at once:") &&
                          text.Contains("Before:") && text.Contains("After:") &&
                          text.Contains("Result: PASS"),
                "the soak report is written to testout/soak.txt");

            var painter = Read("src", "LiftoffLyrics", "SurfacePainter.cs");
            var retireStart = painter.IndexOf("private void Retire(int index)", StringComparison.Ordinal);
            var retireEnd = painter.IndexOf("private void ClearEmptyState", retireStart, StringComparison.Ordinal);
            var retire = retireStart >= 0 && retireEnd > retireStart
                ? painter.Substring(retireStart, retireEnd - retireStart)
                : string.Empty;
            var clearStart = painter.IndexOf("private void ClearEmptyState", StringComparison.Ordinal);
            var clear = clearStart >= 0 ? painter.Substring(clearStart) : string.Empty;
            var dockStart = painter.IndexOf("private void UpdateDock", StringComparison.Ordinal);
            var dockEnd = painter.IndexOf("private void DockPatch", dockStart, StringComparison.Ordinal);
            var dock = dockStart >= 0 && dockEnd > dockStart
                ? painter.Substring(dockStart, dockEnd - dockStart)
                : string.Empty;
            Program.Check(retire.Contains("if (_patches.Count == 0)") &&
                          retire.Contains("ClearEmptyState()") &&
                          clear.Contains("_taken.Clear();") &&
                          clear.Contains("_boxes.Clear();") &&
                          clear.Contains("_wordShapes.Clear();") &&
                          clear.Contains("_hudItems.Clear();") &&
                          clear.Contains("_hudChain.Clear();") &&
                          clear.Contains("_dockTargets.Clear();") &&
                          clear.Contains("_lastPlacedPatch = null;") &&
                          dock.Contains("_hudItems.Clear();") &&
                          dock.Contains("_hudChain.Clear();") &&
                          dock.Contains("_dockTargets.Clear();"),
                "1.88.0: the painter clears taken spots, boxes, HUD items and the last patch when the last phrase retires");

            Program.Note("full-song soak: " + result.PhrasesPlaced + " phrases, max live " +
                         result.MaxLiveAtOnce + ", after live " + result.After.Live +
                         ", taken " + result.After.Taken + ", patches " + result.After.Patches +
                         ", cached " + result.After.Cached + ", HUD boxes " +
                         result.After.HudBoxes + ", timers " + result.After.Timers);
        }

        private static string Read(params string[] parts)
        {
            var path = Path.Combine(parts);
            return File.Exists(path) ? File.ReadAllText(path) : string.Empty;
        }
    }
}
