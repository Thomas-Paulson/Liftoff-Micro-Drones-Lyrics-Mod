using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using LiftoffLyrics.Core;

namespace LiftoffLyrics.Tests
{
    /// <summary>
    /// 1.113.0 checks: the word replacement rule and the release-candidate fixes for a
    /// fresh Windows install. All checks are offline.
    /// </summary>
    internal static class ReleaseCandidateCheck
    {
        public static void Run()
        {
            Program.Section("1.113.0 word replacement rule");
            ReplacementRuleChecks();
            ReplacementPlacementChecks();
            ReplacementFadeChecks();
            ReplacementSourceChecks();

            Program.Section("1.113.0 release-candidate bug fixes");
            Utf16LyricFileCheck();
            BrokenUnicodeNameCheck();
            BadSrtTimeCheck();
        }

        private static void ReplacementRuleChecks()
        {
            // "More than 3 words ago" is strictly greater than 3: a 3-word gap is not enough.
            Program.Check(!WordReplacementRules.IsOldEnough(4, 1, 1),
                "3 words ago exactly is protected, not replaced");
            Program.Check(WordReplacementRules.IsOldEnough(5, 1, 1),
                "4 words ago is old enough to be replaced");
            Program.Check(!WordReplacementRules.IsOldEnough(4, 0, 2),
                "a phrase whose last word is only 3 words ago is not old enough");
            Program.Check(WordReplacementRules.IsOldEnough(5, 0, 2),
                "a phrase whose last word is 4 words ago is old enough");

            // Docked and HUD words are never replaced.
            Program.Check(WordReplacementRules.IsProtected(true, true, true, false, false, false,
                              false, false, false),
                "a docked word is protected");
            Program.Check(WordReplacementRules.IsProtected(true, true, false, true, false, false,
                              false, false, false),
                "a HUD docked word is protected");
            Program.Check(WordReplacementRules.IsProtected(true, true, false, false, true, false,
                              false, false, false),
                "a HUD placed word is protected");
            Program.Check(WordReplacementRules.IsProtected(true, true, false, false, false, true,
                              false, false, false),
                "a fading word is protected");
            Program.Check(WordReplacementRules.IsProtected(true, true, false, false, false, false,
                              false, false, true),
                "the word being sung now is protected");
            Program.Check(!WordReplacementRules.IsProtected(true, true, false, false, false, false,
                              false, false, false),
                "a live old wall word is not protected");

            // No replacement without a good spot.
            Program.Check(!WordReplacementRules.IsGoodSpot(false, false, true, 0.9, 0.5),
                "the next phrase does not fit the old box: no replacement");
            Program.Check(!WordReplacementRules.IsGoodSpot(true, true, true, 0.9, 0.5),
                "the old box conflicts with another word: no replacement");
            Program.Check(!WordReplacementRules.IsGoodSpot(true, false, true, 0.50, 0.49),
                "a spot that does not beat the best free spot is not good enough");
            Program.Check(WordReplacementRules.IsGoodSpot(true, false, true, 0.80, 0.50),
                "a spot clearly better than the best free spot is good");
            Program.Check(WordReplacementRules.IsGoodSpot(true, false, false, 0.10, 0.0),
                "with no free spot, a valid old spot is the next word's good placement");
        }

        private static void ReplacementPlacementChecks()
        {
            var measure = new FixedWidthMeasure(0.1, 0.05);
            var tokens = new List<WordToken>
            {
                new WordToken("old", 0), new WordToken("words", 0), new WordToken("here", 0),
                new WordToken("now", 0), new WordToken("next", 0), new WordToken("tiny", 0),
                new WordToken("extraordinarilylongword", 0), new WordToken("after", 0)
            };
            var oldBox = PhrasePlacement.Layout(tokens, 0, 3, measure, 0.35, 0.40);
            var narrow = PhrasePlacement.Layout(tokens, 3, 2, measure, 0.35, 0.40);
            var wide = PhrasePlacement.Layout(tokens, 6, 1, measure, 0.35, 0.40);
            Program.Check(oldBox.Count == 3 && oldBox.Width > narrow.Width,
                "the old phrase box is wider than the next narrow phrase");
            Program.Check(WordReplacementRules.SpotFits(oldBox.Width, oldBox.Height,
                              narrow.Width, narrow.Height),
                "the next phrase fits the old box at the same cap height and row height");
            Program.Check(!WordReplacementRules.SpotFits(oldBox.Width, oldBox.Height,
                              wide.Width, wide.Height),
                "a next phrase that is too wide is refused, so placement stays valid");
            Program.Check(Math.Abs(oldBox.CapHeight - narrow.CapHeight) < 1e-9 &&
                          Math.Abs(oldBox.Height - narrow.Height) < 1e-9,
                "replacement keeps the old word size and upright row height");
            Program.Check(Math.Abs(oldBox.Words[0].CapHeight - 0.35) < 1e-9 &&
                          oldBox.OneRow && narrow.OneRow,
                "the replacement phrase stays one row at the old cap height");
        }

        private static void ReplacementFadeChecks()
        {
            var oldShowAt = 0.0;
            var newShowAt = 10.1;
            var timing = WordReplacementRules.FadeTiming(10.0, newShowAt,
                SmoothArrivalRules.WordFadeInSeconds);
            Program.Check(Math.Abs(timing.FadeStart - newShowAt) < 1e-9 &&
                          Math.Abs(timing.HideAt - (newShowAt + 0.25)) < 1e-9,
                "the old word starts fading exactly when the new word starts showing");
            var newTiming = new PatchTiming { ShowAt = 0.0, FadeStart = 100.0, HideAt = 101.0 };

            var oldAlpha = 1.0;
            var newAlpha = 0.0;
            var maxStep = 0.0;
            var crossfade = true;
            var oldStaysBefore = true;
            var newStaysOffBefore = true;
            for (var frame = 0; frame <= 135; frame++)
            {
                var t = 9.0 + frame / 90.0;
                if (t < timing.FadeStart - 1e-9)
                {
                    if (Math.Abs(WordReplacementRules.OldWordAlpha(t, oldShowAt, timing) - 1.0) > 0.002)
                    {
                        oldStaysBefore = false;
                    }

                    if (WordReplacementRules.NewWordAlpha(t, newShowAt, newTiming) > 0.002)
                    {
                        newStaysOffBefore = false;
                    }
                }

                var oldTarget = WordReplacementRules.OldWordAlpha(t, oldShowAt, timing);
                var newTarget = WordReplacementRules.NewWordAlpha(t, newShowAt, newTiming);
                var nextOld = SmoothFrameClock.StepFade(oldAlpha, oldTarget, false);
                var nextNew = SmoothFrameClock.StepFade(newAlpha, newTarget, false);
                maxStep = Math.Max(maxStep, Math.Abs(nextOld - oldAlpha));
                maxStep = Math.Max(maxStep, Math.Abs(nextNew - newAlpha));
                if (nextOld < -1e-9 || nextOld > 1.0 + 1e-9 || nextNew < -1e-9 || nextNew > 1.0 + 1e-9)
                {
                    crossfade = false;
                }

                oldAlpha = nextOld;
                newAlpha = nextNew;
            }

            Program.Check(oldStaysBefore && newStaysOffBefore,
                "before the cross-fade the old word stays full and the new word stays hidden");
            Program.Check(crossfade && oldAlpha <= 0.002 && newAlpha >= 0.998,
                "the old word fades fully out while the new word fades fully in");
            Program.Check(maxStep <= 0.0501,
                "every fade frame moves by at most 0.05 alpha, so there is no pop (max " +
                maxStep.ToString("0.0000") + ")");
            var mid = timing.FadeStart + 0.125;
            var oldMid = WordReplacementRules.OldWordAlpha(mid, oldShowAt, timing);
            var newMid = WordReplacementRules.NewWordAlpha(mid, newShowAt, newTiming);
            Program.Check(Math.Abs(oldMid - newMid) < 0.02,
                "at the middle of the cross-fade both words have matching alpha");
        }

        private static void ReplacementSourceChecks()
        {
            var path = Path.Combine("src", "LiftoffLyrics", "SurfacePainter.cs");
            if (!File.Exists(path))
            {
                Program.Note("source check skipped: surface painter source not found at " + path);
                return;
            }

            var source = File.ReadAllText(path);
            Program.Check(source.IndexOf("TryReplaceOldWord", StringComparison.Ordinal) >= 0 &&
                          source.IndexOf("WordReplacementRules.IsOldEnough", StringComparison.Ordinal) >= 0 &&
                          source.IndexOf("WordReplacementRules.FadeTiming", StringComparison.Ordinal) >= 0,
                "the surface painter calls the replacement rule for the next phrase");
            Program.Check(source.IndexOf("CollectBoxes(cam, best)", StringComparison.Ordinal) >= 0 &&
                          source.IndexOf("ReferenceEquals(cell.Owner, _replacementSource)", StringComparison.Ordinal) >= 0,
                "the old word's box and letters are excluded while the new word takes its place");
            Program.Check(source.IndexOf("painted == 0 &&\r\n                                _patches.Count < MaxSurfaces", StringComparison.Ordinal) >= 0 ||
                          source.IndexOf("candidateCount && painted == 0", StringComparison.Ordinal) >= 0,
                "a replacement stops the normal placement loop in the same frame");
        }

        private static void Utf16LyricFileCheck()
        {
            var folder = Path.Combine("testout", "release-candidate");
            Directory.CreateDirectory(folder);
            var lePath = Path.Combine(folder, "utf16-le.lrc");
            var bePath = Path.Combine(folder, "utf16-be.lrc");
            var text = "[00:01.00]caf\u00e9 line\r\n";
            var leBytes = new List<byte> { 0xFF, 0xFE };
            leBytes.AddRange(Encoding.Unicode.GetBytes(text));
            var beBytes = new List<byte> { 0xFE, 0xFF };
            beBytes.AddRange(Encoding.BigEndianUnicode.GetBytes(text));
            File.WriteAllBytes(lePath, leBytes.ToArray());
            File.WriteAllBytes(bePath, beBytes.ToArray());

            var le = FileResilience.ReadTextWithLatin1Fallback(lePath);
            var be = FileResilience.ReadTextWithLatin1Fallback(bePath);
            Program.Check(le.State == SafeFileState.Ok && le.Text == text &&
                          le.Message.IndexOf("UTF-16", StringComparison.Ordinal) >= 0,
                "a UTF-16 LE lyric file with a BOM is read as valid lyrics");
            Program.Check(be.State == SafeFileState.Ok && be.Text == text &&
                          be.Message.IndexOf("UTF-16", StringComparison.Ordinal) >= 0,
                "a UTF-16 BE lyric file with a BOM is read as valid lyrics");
            var strict = FileResilience.ReadText(bePath);
            Program.Check(strict.State == SafeFileState.Corrupt,
                "strict config reading still rejects UTF-16 bytes as before");
        }

        private static void BrokenUnicodeNameCheck()
        {
            var bad = "Bad \uD800 Song";
            string normalized = null;
            var threw = false;
            try
            {
                normalized = NameMatch.Normalize(bad);
            }
            catch (Exception)
            {
                threw = true;
            }

            Program.Check(!threw && normalized == "bad song",
                "a broken Unicode surrogate in a song name never throws (got '" + normalized + "')");
            var file = TitleClean.FileName("Artist", "Song\uDC00");
            Program.Check(file.IndexOf('\uDC00') < 0,
                "a safe cache file name has no broken lone surrogate");
        }

        private static void BadSrtTimeCheck()
        {
            double seconds;
            Program.Check(!SrtParser.TryParseTime("00:00:NaN", out seconds),
                "an SRT timestamp with NaN is rejected");
            Program.Check(!SrtParser.TryParseTime("00:00:Infinity", out seconds),
                "an SRT timestamp with Infinity is rejected");
            Program.Check(!SrtParser.TryParseTime("99:00:00,000", out seconds),
                "an SRT timestamp over 24 hours is rejected");
            Program.Check(SrtParser.TryParseTime("00:01:02,500", out seconds) &&
                          Math.Abs(seconds - 62.5) < 1e-9,
                "a normal SRT timestamp still parses");
            var track = SrtParser.Parse("1\n00:00:NaN --> 00:00:05,000\nbad time\n\n" +
                                        "2\n00:00:06,000 --> 00:00:08,000\ngood line\n").Finish();
            Program.Check(track.Count == 1 && track.Lines[0].Text == "good line" &&
                          !double.IsNaN(track.Lines[0].Start),
                "a bad SRT cue is skipped and the good cue still loads");
        }
    }
}
