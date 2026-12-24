using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using LiftoffLyrics.Core;
using UnityEngine;

namespace LiftoffLyrics.Tests
{
    /// <summary>
    /// Offline checks for the emphasis-word feature: scoring, caps, colour effects, config
    /// defaults and the wiring that keeps placed letters still and HUD words unchanged.
    /// </summary>
    internal static class EmphasisCheck
    {
        public static void Run()
        {
            Program.Section("emphasis words: scoring, caps, colour settings and safe fallback");
            var report = new StringBuilder();
            report.AppendLine("Liftoff Lyrics emphasis checks");
            var inv = CultureInfo.InvariantCulture;

            CheckConstants();
            CheckPlainAndTiny();
            CheckAccentAndShoutedStrong();
            CheckLongHold();
            CheckPause();
            CheckRepeatedLinesAccentOnly();
            CheckCapsSignalOff();
            CheckOnePerLine();
            CheckStrongSpacing();
            CheckSongCap();
            CheckMultiTimeLrcAndPlainText();
            CheckEffects();
            CheckBloomLifecycle();
            CheckColoursAndConfig();
            CheckControlProtocol();
            CheckWiring(report);

            Directory.CreateDirectory("testout");
            File.WriteAllText(Path.Combine("testout", "emphasis.txt"), report.ToString());
            Program.Note("wrote testout/emphasis.txt");
        }

        private static void CheckConstants()
        {
            Program.Check(Emphasis.ThresholdScore == 3 && Emphasis.StrongScore == 5 &&
                          Emphasis.LongHoldScore == 3 && Emphasis.PauseScore == 2 &&
                          Emphasis.ExclamationScore == 2 && Emphasis.DoubleExclamationScore == 1 &&
                          Emphasis.CapsScore == 2 && Emphasis.RepeatedHookScore == 2 &&
                          Emphasis.RepeatedLineScore == 1 && Emphasis.EdgeWordScore == 1,
                "emphasis scoring starts at 3 for Accent and 5 for Strong, with the design's signal scores");
            Program.Check(Math.Abs(Emphasis.HoldMinSeconds - 2.0) < 1e-9 &&
                          Math.Abs(Emphasis.HoldRatio - 1.8) < 1e-9 &&
                          Math.Abs(Emphasis.PauseSeconds - 0.5) < 1e-9 &&
                          Math.Abs(Emphasis.LineStartPauseSeconds - 0.8) < 1e-9 &&
                          Math.Abs(Emphasis.CapsDisableShare - 0.60) < 1e-9 &&
                          Emphasis.HookMinLines == 3 && Emphasis.StrongSpacingLines == 2 &&
                          Emphasis.SongCapMinWords == 20 && Math.Abs(Emphasis.SongCapShare - 0.05) < 1e-9,
                "held-word threshold is 2.0 s, normal-word pause 0.5 s, line-start pause 0.8 s, hook 3 lines and song cap 5%");
            Program.Check(Emphasis.SongCapFor(0) == 0 && Emphasis.SongCapFor(8) == 0 &&
                          Emphasis.SongCapFor(19) == 0 && Emphasis.SongCapFor(20) == 1 &&
                          Emphasis.SongCapFor(39) == 1 && Emphasis.SongCapFor(40) == 2 &&
                          Emphasis.SongCapFor(100) == 5 && Emphasis.SongCapFor(440) == 22,
                "the song cap is floor(5%) with at least one at 20 words and at least 22 on a 440-word song");
            Program.Check(Emphasis.IsAllCapsWord("HOLD") && Emphasis.IsAllCapsWord("WHY?") &&
                          !Emphasis.IsAllCapsWord("I") && !Emphasis.IsAllCapsWord("Hold") &&
                          !Emphasis.IsAllCapsWord("123"),
                "ALL CAPS needs two or more uppercase letters and ignores single-letter 'I' and non-letters");
        }

        private static LyricTrack ParseLrc(string text)
        {
            return LyricFormat.Parse(text, "emphasis.lrc", 3.0).Finish();
        }

        private static string PlainLines(int count, int start)
        {
            var sb = new StringBuilder();
            for (var i = 0; i < count; i++)
            {
                var n = start + i;
                var minute = n / 60;
                var second = n % 60;
                sb.Append('[').Append(minute.ToString("00", CultureInfo.InvariantCulture)).Append(':')
                    .Append(second.ToString("00", CultureInfo.InvariantCulture))
                    .Append(".00]plain words number ").Append(n.ToString(CultureInfo.InvariantCulture))
                    .Append(" here now\n");
            }

            return sb.ToString();
        }

        private static void CheckPlainAndTiny()
        {
            var plain = ParseLrc(PlainLines(6, 1));
            var plan = Emphasis.For(plain);
            Program.Check(plan.EmphasisedWords == 0 && ReferenceEquals(plan, plain.Emphasis) &&
                          ReferenceEquals(plan, Emphasis.For(plain)),
                "plain line-timed lyrics with no signal get no emphasis, and the plan is cached on the track");

            var tiny = ParseLrc("[00:01.00]WOW!! loud now\n");
            var tinyPlan = Emphasis.For(tiny);
            Program.Check(tinyPlan.EmphasisedWords == 0 && tinyPlan.SongCap == 0,
                "a tiny song under 2 lines or 8 words gets no emphasis");

            var shortSong = ParseLrc("[00:01.00]WOW!! loud now\n[00:04.00]GO!! right here\n");
            Program.Check(Emphasis.For(shortSong).EmphasisedWords == 0,
                "a 2-line 6-word song still gets no emphasis");
        }

        private static void CheckAccentAndShoutedStrong()
        {
            var accent = ParseLrc(
                "[00:01.00]Go now!! yes please\n[00:04.00]plain words number one here\n" +
                "[00:07.00]plain words number two here\n[00:10.00]plain words number three here\n" +
                "[00:13.00]plain words number four here\n[00:16.00]plain words number five here\n");
            var accentPlan = Emphasis.For(accent);
            var accentMark = accentPlan.At(0, 1);
            Program.Check(accentPlan.EmphasisedWords == 1 && accentMark.IsEmphasised &&
                          accentMark.Tier == EmphasisTier.Accent &&
                          accentMark.Kind == EmphasisKind.Exclamation &&
                          accentMark.Score == 3 && accentMark.ColourHex == PaletteCheck.EmphasisWarmWhite &&
                          Math.Abs(accentMark.HeightScale - 1.0) < 1e-9 &&
                          Math.Abs(accentMark.GasWhiteMix - EmphasisEffect.ExclamationGasWhiteMix) < 1e-9,
                "a shouted 'now!!' word gets Accent (score 3, warm white, 25% white mix, normal height)");

            var strong = ParseLrc(
                "[00:01.00]Go NOW!! yes please\n[00:04.00]plain words number one here\n" +
                "[00:07.00]plain words number two here\n[00:10.00]plain words number three here\n" +
                "[00:13.00]plain words number four here\n[00:16.00]plain words number five here\n");
            var strongMark = Emphasis.For(strong).At(0, 1);
            Program.Check(strongMark.IsStrong && strongMark.Kind == EmphasisKind.Exclamation &&
                          strongMark.Score == 5 && strongMark.HasStrongSignal &&
                          Math.Abs(strongMark.HeightScale - EmphasisEffect.StrongExclamationScale) < 1e-9 &&
                          strongMark.ColourHex == PaletteCheck.EmphasisWarmWhite,
                "a shouted ALL CAPS 'NOW!!' word reaches Strong with 15% taller letters chosen before placement");

            var caps = ParseLrc(
                "[00:01.00]LOUD go yes please\n[00:04.00]plain words number one here\n" +
                "[00:07.00]plain words number two here\n[00:10.00]plain words number three here\n" +
                "[00:13.00]plain words number four here\n[00:16.00]plain words number five here\n");
            var capsMark = Emphasis.For(caps).At(0, 0);
            Program.Check(capsMark.IsEmphasised && capsMark.Tier == EmphasisTier.Accent &&
                          capsMark.Kind == EmphasisKind.Caps && capsMark.Score == 3 &&
                          capsMark.ColourHex == PaletteCheck.EmphasisWarmWhite &&
                          Math.Abs(capsMark.HeightScale - 1.0) < 1e-9 &&
                          Math.Abs(capsMark.GasWhiteMix - EmphasisEffect.CapsGasWhiteMix) < 1e-9,
                "a lone ALL CAPS word at a line edge gets the softer Accent effect with a warmer tube");

            Program.Check(Math.Abs(Emphasis.LineHeightScale(Emphasis.For(strong), 0) -
                                       strongMark.HeightScale) < 1e-9 &&
                          Math.Abs(Emphasis.LineHeightScale(Emphasis.For(accent), 0) - 1.0) < 1e-9 &&
                          Math.Abs(Emphasis.LineHeightScale(Emphasis.For(strong), 1) - 1.0) < 1e-9,
                "the line height scale finds a Strong word anywhere in the line, not only the first word");
        }

        private static void CheckLongHold()
        {
            var track = ParseLrc(
                "[00:01.00]<00:01.00>Hold! <00:05.00>on <00:05.30>now <00:05.60>please\n" +
                "[00:07.00]plain words number one here\n[00:10.00]plain words number two here\n" +
                "[00:13.00]plain words number three here\n[00:16.00]plain words number four here\n" +
                "[00:19.00]plain words number five here\n");
            var mark = Emphasis.For(track).At(0, 0);
            Program.Check(mark.IsStrong && mark.Kind == EmphasisKind.LongHold &&
                          mark.HasTimingSignal && mark.HasStrongSignal &&
                          Math.Abs(mark.HoldSeconds - 4.0) < 0.01 &&
                          Math.Abs(mark.HeightScale - EmphasisEffect.StrongHoldScale) < 1e-9 &&
                          mark.ColourHex == PaletteCheck.EmphasisGold &&
                          Math.Abs(mark.GasWhiteMix - EmphasisEffect.HoldGasWhiteMix) < 1e-9,
                "a 4.0 s held word is Strong (gold, 20% white tube mix, 20% taller letters, hold swell for the measured hold)");

            var noRatio = ParseLrc(
                "[00:01.00]<00:01.00>Hoooooooooooooooooooooold! <00:03.10>on <00:03.40>now <00:03.70>please\n" +
                "[00:06.00]plain words number one here\n[00:08.00]plain words number two here\n" +
                "[00:10.00]plain words number three here\n[00:12.00]plain words number four here\n" +
                "[00:14.00]plain words number five here\n");
            var noRatioAny = false;
            var noRatioPlan = Emphasis.For(noRatio);
            for (var l = 0; l < noRatio.Count; l++)
            {
                for (var w = 0; w < noRatio.Lines[l].Words.Length; w++)
                {
                    if (noRatioPlan.At(l, w).Kind == EmphasisKind.LongHold)
                    {
                        noRatioAny = true;
                    }
                }
            }

            Program.Check(!noRatioAny,
                "a 2.1 s word fails the 1.8x normal-length ratio and is not treated as a long hold");
        }

        private static void CheckPause()
        {
            var track = ParseLrc(
                "[00:01.00]<00:01.00>slow <00:01.30>line <00:01.60>ends <00:04.70>here\n" +
                "[00:07.00]<00:07.00>WAKE! <00:07.30>up <00:07.60>now <00:07.90>please\n" +
                "[00:08.50]plain words number one here\n[00:11.50]plain words number two here\n" +
                "[00:14.50]plain words number three here\n[00:17.50]plain words number four here\n");
            var plan = Emphasis.For(track);
            var mark = plan.At(1, 0);
            Program.Check(mark.IsStrong && mark.Kind == EmphasisKind.Pause &&
                          mark.HasTimingSignal && mark.Score >= Emphasis.StrongScore &&
                          mark.ColourHex == PaletteCheck.EmphasisWarmWhite &&
                          Math.Abs(mark.HeightScale - EmphasisEffect.StrongPauseScale) < 1e-9 &&
                          Math.Abs(mark.GasWhiteMix) < 1e-9,
                "a word after a line-start pause is Strong (warm white, 15% taller letters, landing swell, no white tube mix)");
        }

        private static void CheckRepeatedLinesAccentOnly()
        {
            var track = ParseLrc(
                "[00:01.00]We will stay here now\n[00:04.00]We will stay here now\n" +
                "[00:07.00]We will stay here now\n" + PlainLines(9, 30));
            var plan = Emphasis.For(track);
            var allAccent = true;
            var kinds = false;
            var strongFlag = false;
            var linesWithOne = 0;
            for (var l = 0; l < 3; l++)
            {
                if (plan.CountInLine(l) == 1)
                {
                    linesWithOne++;
                }

                for (var w = 0; w < track.Lines[l].Words.Length; w++)
                {
                    var mark = plan.At(l, w);
                    if (mark.IsEmphasised)
                    {
                        if (mark.Tier != EmphasisTier.Accent || mark.IsStrong ||
                            mark.HasStrongSignal || Math.Abs(mark.HeightScale - 1.0) > 1e-9)
                        {
                            allAccent = false;
                        }

                        if (mark.HasStrongSignal)
                        {
                            strongFlag = true;
                        }

                        if (mark.Kind == EmphasisKind.RepeatedHook ||
                            mark.Kind == EmphasisKind.RepeatedLine)
                        {
                            kinds = true;
                        }
                    }
                }
            }

            Program.Check(linesWithOne == 3 && allAccent && kinds && !strongFlag,
                "a repeated chorus gives one Accent word per line (normal height, gold landing swell, no strong signal) and never Strong");
        }

        private static void CheckCapsSignalOff()
        {
            var track = ParseLrc(
                "[00:01.00]ONE TWO THREE FOUR FIVE SIX\n[00:04.00]SEVEN EIGHT NINE TEN ELEVEN TWELVE\n" +
                "[00:07.00]THIRTEEN FOURTEEN FIFTEEN SIXTEEN SEVENTEEN EIGHTEEN\n" +
                "[00:10.00]NINETEEN TWENTY TWENTYONE TWENTYTWO TWENTYTHREE TWENTYFOUR\n");
            var plan = Emphasis.For(track);
            Program.Check(!plan.CapsSignalOn && plan.EmphasisedWords == 0,
                "a song that is 60% or more capitals has the caps signal switched off for the whole song");
        }

        private static void CheckOnePerLine()
        {
            var track = ParseLrc(
                "[00:01.00]GO!! YES? NOW!! WHY?\n[00:04.00]plain words number one here\n" +
                "[00:07.00]plain words number two here\n[00:10.00]plain words number three here\n" +
                "[00:13.00]plain words number four here\n[00:16.00]plain words number five here\n");
            var plan = Emphasis.For(track);
            Program.Check(plan.CountInLine(0) == 1 && plan.EmphasisedWords == 1,
                "one emphasised word per line, even when every word on the line is shouted");
        }

        private static void CheckStrongSpacing()
        {
            var sb = new StringBuilder();
            sb.AppendLine("[00:01.00]WAIT!! one two three four");
            sb.AppendLine("[00:04.00]STOP!! five six seven eight");
            sb.AppendLine("[00:07.00]HALT!! nine ten eleven twelve");
            sb.AppendLine("[00:10.00]FREEZE!! alpha beta gamma delta");
            sb.Append(PlainLines(16, 20));
            var track = ParseLrc(sb.ToString());
            var plan = Emphasis.For(track);
            var l0 = plan.At(0, 0);
            var l1 = plan.At(1, 0);
            var l2 = plan.At(2, 0);
            var l3 = plan.At(3, 0);
            var lastStrong = -100;
            var adjacentStrong = false;
            for (var l = 0; l < plan.Lines.Length; l++)
            {
                var row = plan.Lines[l];
                for (var w = 0; w < row.Length; w++)
                {
                    if (row[w].Tier == EmphasisTier.Strong)
                    {
                        if (l - lastStrong <= 1)
                        {
                            adjacentStrong = true;
                        }

                        lastStrong = l;
                    }
                }
            }

            Program.Check(l0.IsStrong && l1.IsEmphasised && l1.Tier == EmphasisTier.Accent &&
                          l2.IsEmphasised && l2.Tier == EmphasisTier.Accent &&
                          l3.IsStrong && !adjacentStrong && plan.EmphasisedWords <= plan.SongCap,
                "after a Strong word the next two lines are capped at Accent, so no two Strong words sit in adjacent lines");
        }

        private static void CheckSongCap()
        {
            var sb = new StringBuilder();
            sb.AppendLine("[00:01.00]WAIT!! one two three four");
            sb.AppendLine("[00:04.00]WOW!! five six seven eight");
            sb.AppendLine("[00:07.00]HEY!! nine ten eleven twelve");
            sb.AppendLine("[00:10.00]NOW!! alpha beta gamma delta");
            sb.AppendLine("[00:13.00]STOP!! echo foxtrot golf hotel");
            sb.AppendLine("[00:16.00]GO!! india juliet kilo lima");
            var track = ParseLrc(sb.ToString());
            var plan = Emphasis.For(track);
            Program.Check(track.Lines.Count == 6 && plan.SongCap == 1 && plan.EmphasisedWords == 1 &&
                          plan.At(0, 0).IsStrong && !plan.At(1, 0).IsEmphasised,
                "the 5% song cap keeps only the strongest word on a 30-word song and drops the weaker lines");
        }

        private static void CheckMultiTimeLrcAndPlainText()
        {
            var multi = ParseLrc(
                "[00:01.00][00:05.00]We will stay here now\n" +
                "[00:09.00]We will stay here now\n[00:13.00]plain other words here now\n" +
                "[00:16.00]quiet verse words line two\n[00:19.00]quiet verse words line three\n");
            var multiPlan = Emphasis.For(multi);
            var emphasised = 0;
            for (var l = 0; l < multi.Lines.Count; l++)
            {
                emphasised += multiPlan.CountInLine(l);
            }

            Program.Check(multi.Lines.Count == 6 && multi.Lines[0].Text == multi.Lines[1].Text &&
                          multiPlan.SongCap >= 1 && emphasised > 0 &&
                          multiPlan.At(0, 0).Tier != EmphasisTier.Strong,
                "a multi-time LRC line makes two repeated lines; the repeated phrase stays Accent only");

            var plain = LyricFormat.Parse(
                "Hold on now please\nHold on now please\nHold on now please\n" +
                "quiet verse words line one\nquiet verse words line two\n", "plain.txt", 3.0).Finish();
            var plainPlan = Emphasis.For(plain);
            var timingKind = false;
            var timingFlag = false;
            for (var l = 0; l < plainPlan.Lines.Length; l++)
            {
                for (var w = 0; w < plainPlan.Lines[l].Length; w++)
                {
                    var mark = plainPlan.Lines[l][w];
                    if (mark.Kind == EmphasisKind.LongHold || mark.Kind == EmphasisKind.Pause)
                    {
                        timingKind = true;
                    }

                    if (mark.HasTimingSignal && mark.IsEmphasised)
                    {
                        timingFlag = true;
                    }
                }
            }

            Program.Check(!timingKind && !timingFlag,
                "plain text with no word timing gives no hold or pause signal");
        }

        private static void CheckEffects()
        {
            var gold = new ColorHex(PaletteCheck.EmphasisGold);
            var warm = new ColorHex(PaletteCheck.EmphasisWarmWhite);
            Program.Check(PaletteCheck.EmphasisGold == "ffd23a" &&
                          PaletteCheck.EmphasisWarmWhite == "fff1d0" &&
                          PaletteCheck.MostRecentColour == "fff1d0" &&
                          PaletteCheck.IsColour(gold.Hex) && PaletteCheck.IsColour(warm.Hex),
                "gold ffd23a, warm white fff1d0 and the most-recent colour live once beside the palette defaults");

            var hold = EmphasisEffect.SwellAt(EmphasisKind.LongHold, 0.0, 4.0);
            var holdHalf = EmphasisEffect.SwellAt(EmphasisKind.LongHold, 0.125, 4.0);
            var holdPeak = EmphasisEffect.SwellAt(EmphasisKind.LongHold, 1.0, 4.0);
            var holdFall = EmphasisEffect.SwellAt(EmphasisKind.LongHold, 4.0 - EmphasisEffect.HoldFallSeconds * 0.5, 4.0);
            var holdEnd = EmphasisEffect.SwellAt(EmphasisKind.LongHold, 4.0, 4.0);
            var landPeak = EmphasisEffect.SwellAt(EmphasisKind.Pause, 0.12, 0.0);
            var landEnd = EmphasisEffect.SwellAt(EmphasisKind.Pause, 1.0, 0.0);
            Program.Check(hold == 0.0 && Math.Abs(holdHalf - 0.5) < 1e-9 && holdPeak == 1.0 &&
                          holdFall > 0.0 && holdFall < 1.0 && holdEnd == 0.0 &&
                          landPeak > 0.99 && landEnd == 0.0 &&
                          Math.Abs(EmphasisEffect.Gain(EmphasisKind.Pause, 1.0) - 0.35) < 1e-9,
                "an emphasis has one smooth swell: 0.25 s up, hold, 0.35 s down for a hold; 0.12 s up, 0.30 s down on landing; +35% brightness at the top");
            Program.Check(EmphasisEffect.HasSwell(EmphasisKind.RepeatedHook) &&
                          EmphasisEffect.HasSwell(EmphasisKind.RepeatedLine) &&
                          !EmphasisEffect.HasSwell(EmphasisKind.Exclamation) &&
                          !EmphasisEffect.HasSwell(EmphasisKind.Caps) &&
                          EmphasisEffect.RiseSeconds(EmphasisKind.LongHold) == 0.25 &&
                          EmphasisEffect.RiseSeconds(EmphasisKind.Pause) == 0.12,
                "hold and repeated hooks/lines swell once; punctuation and caps only change the tube");

            Program.Check(Math.Abs(EmphasisEffect.HeightScale(EmphasisKind.RepeatedHook, EmphasisTier.Strong) - 1.0) < 1e-9 &&
                          Math.Abs(EmphasisEffect.HeightScale(EmphasisKind.RepeatedLine, EmphasisTier.Strong) - 1.0) < 1e-9,
                "repeated hooks and repeated lines never get taller letters, so no unused Strong hook scale path remains");

            var glowMark = new EmphasisMark { Tier = EmphasisTier.Accent, Fx = EmphasisFx.Glow };
            var dimMark = new EmphasisMark { Tier = EmphasisTier.Accent, Fx = EmphasisFx.Dim };
            var accentMark = new EmphasisMark { Tier = EmphasisTier.Accent, Kind = EmphasisKind.Caps };
            Program.Check(glowMark.BloomGain > 0.9 && dimMark.BloomGain > 0.0 &&
                          dimMark.BloomGain < glowMark.BloomGain &&
                          accentMark.BloomGain > 0.5 && new EmphasisMark().BloomGain == 0.0 &&
                          EmphasisEffect.FxBloom(EmphasisFx.None) == 0.0 &&
                          EmphasisEffect.FxBloom(EmphasisFx.Strong) == EmphasisEffect.MarkBloom &&
                          EmphasisEffect.BloomCoreLift > 0.1 && EmphasisEffect.BloomHaloSize > 0.2,
                "every emphasis word gets a persistent bloom; named effects differ, dim stays quiet and no mark gets none");

            // Every named effect has its own persistent halo and bloom share; an unknown or
            // missing effect falls back safely instead of giving a normal word bloom.
            var effectShares = new Dictionary<EmphasisFx, double>();
            effectShares[EmphasisFx.Accent] = EmphasisEffect.MarkBloom;
            effectShares[EmphasisFx.Strong] = EmphasisEffect.MarkBloom;
            effectShares[EmphasisFx.Colour] = EmphasisEffect.MarkBloom;
            effectShares[EmphasisFx.Pulse] = EmphasisEffect.MarkBloom;
            effectShares[EmphasisFx.Flicker] = EmphasisEffect.MarkBloom;
            effectShares[EmphasisFx.SizeSwell] = EmphasisEffect.MarkBloom;
            effectShares[EmphasisFx.Glow] = EmphasisEffect.GlowBloom;
            effectShares[EmphasisFx.Dim] = EmphasisEffect.DimBloom;
            effectShares[EmphasisFx.BrightTube] = EmphasisEffect.BrightTubeBloom;
            effectShares[EmphasisFx.Outline] = EmphasisEffect.OutlineBloom;
            var everyNamedEffectHasShare = EmphasisEffects.Names.Length == effectShares.Count;
            for (var i = 0; i < EmphasisEffects.Names.Length; i++)
            {
                EmphasisFx parsed;
                var parsedOk = EmphasisEffects.TryParse(EmphasisEffects.Names[i], out parsed);
                double expected;
                var hasExpected = effectShares.TryGetValue(parsed, out expected);
                var share = EmphasisEffect.FxBloom(parsed);
                var marked = new EmphasisMark { Tier = EmphasisTier.Accent, Fx = parsed };
                everyNamedEffectHasShare &= parsedOk && hasExpected &&
                                             Math.Abs(share - expected) < 1e-9 &&
                                             share > 0.0 && share <= 1.0 &&
                                             Math.Abs(marked.BloomGain - share) < 1e-9;
            }

            Program.Check(everyNamedEffectHasShare &&
                          EmphasisEffect.GlowBloom > EmphasisEffect.OutlineBloom &&
                          EmphasisEffect.OutlineBloom > EmphasisEffect.BrightTubeBloom &&
                          EmphasisEffect.BrightTubeBloom > EmphasisEffect.MarkBloom &&
                          EmphasisEffect.MarkBloom > EmphasisEffect.DimBloom &&
                          EmphasisEffect.DimBloom > 0.0 &&
                          Math.Abs(EmphasisEffect.DimBloom - 0.45) < 1e-9,
                "each of the 10 named effects gives its own halo and bloom share: glow 1.0, outline 0.85, bright tube 0.75, standard 0.65 and dim 0.45");

            EmphasisFx unknownName;
            var badFx = (EmphasisFx)999;
            var badUnmarked = new EmphasisMark { Fx = badFx };
            var badMarked = new EmphasisMark { Tier = EmphasisTier.Accent, Fx = badFx };
            var namedUnmarked = new EmphasisMark { Fx = EmphasisFx.Glow };
            Program.Check(!EmphasisEffects.TryParse("shake", out unknownName) && unknownName == EmphasisFx.None &&
                          !EmphasisEffects.TryParse(string.Empty, out unknownName) &&
                          !EmphasisEffects.TryParse(null, out unknownName) &&
                          EmphasisEffect.FxBloom(unknownName) == 0.0 &&
                          EmphasisEffect.FxBloom(badFx) == 0.0 &&
                          badUnmarked.BloomGain == 0.0 && namedUnmarked.BloomGain == 0.0 &&
                          Math.Abs(badMarked.BloomGain - EmphasisEffect.MarkBloom) < 1e-9,
                "a missing or unknown effect name is rejected, an unknown effect value gives no bloom, and an emphasised mark with an unknown effect still gets the standard bloom");

            Program.Check(PaletteCheck.NearEmphasisGold(0xf2, 0xcc, 0x60) &&
                          PaletteCheck.NearEmphasisGold(0xff, 0xd2, 0x3a) &&
                          !PaletteCheck.NearEmphasisGold(0xff, 0x8a, 0x3d) &&
                          !PaletteCheck.NearEmphasisGold(0x7e, 0xe7, 0x87) &&
                          !PaletteCheck.NearEmphasisGold(0x79, 0xc0, 0xff) &&
                          !PaletteCheck.NearEmphasisGold(0xff, 0x7b, 0x72) &&
                          !PaletteCheck.NearEmphasisGold(0xe6, 0xa0, 0xff),
                "the default palette gold f2cc60 is skipped for normal words when emphasis is on; the other palette colours and emphasis gold stay distinct");

            var entries = PaletteCheck.DefaultPalette.Split(',');
            var paletteColours = new Color[entries.Length];
            for (var i = 0; i < entries.Length; i++)
            {
                paletteColours[i] = FromHex(entries[i]);
            }

            var defaultAvoidsGold = true;
            var seenColours = new HashSet<int>();
            var goldSeen = false;
            for (var i = 0; i < 60; i++)
            {
                var picked = EmphasisPalette.Pick(paletteColours, i, true);
                if (EmphasisPalette.IsGoldLike(picked))
                {
                    goldSeen = true;
                }

                defaultAvoidsGold &= !EmphasisPalette.IsGoldLike(picked);
                seenColours.Add(PackRgb(picked));
            }

            var offGold = EmphasisPalette.Pick(paletteColours, 4, false);
            Program.Check(defaultAvoidsGold && !goldSeen && seenColours.Count == 5 &&
                          SameRgb(offGold, 0xf2, 0xcc, 0x60) &&
                          SameRgb(EmphasisPalette.Pick(paletteColours, 4, true), 0xe6, 0xa0, 0xff),
                "with the default palette and emphasis on, normal words cycle the 5 non-gold colours and never show f2cc60; emphasis off keeps the chosen palette order");

            var goldOnly = new[] { FromHex("f2cc60") };
            var allGold = new[] { FromHex("ffd23a"), FromHex("f2cc60") };
            var singleSafe = new[] { FromHex("7ee787") };
            var goldOnlyOff = EmphasisPalette.Pick(goldOnly, 0, true);
            var allGoldOff = EmphasisPalette.Pick(allGold, 5, true);
            var safeSingle = EmphasisPalette.Pick(singleSafe, 0, true);
            var goldWhenOff = EmphasisPalette.Pick(goldOnly, 0, false);
            Program.Check(!EmphasisPalette.IsGoldLike(goldOnlyOff) &&
                          !EmphasisPalette.IsGoldLike(allGoldOff) &&
                          SameRgb(safeSingle, 0x7e, 0xe7, 0x87) &&
                          SameRgb(goldWhenOff, 0xf2, 0xcc, 0x60) &&
                          EmphasisPalette.IsGoldLike(goldOnly[0]),
                "a single-colour or all-gold palette never puts f2cc60 on a normal word while emphasis is on; emphasis off keeps the chosen colour and a single safe colour stays unchanged");
        }

        private static void CheckBloomLifecycle()
        {
            var patch = Read("src", "LiftoffLyrics", "PaintPatch.cs");
            var neon = Read("src", "LiftoffLyrics", "NeonSign.cs");
            var painter = Read("src", "LiftoffLyrics", "SurfacePainter.cs");

            var place = Between(patch, "public void Place(", "private void Store(");
            var release = Between(patch, "public void Release()", "public void SetInView(");
            var clear = Between(patch, "public void ClearEmphasis()", "public void RestoreEmphasis(");
            var restore = Between(patch, "public void RestoreEmphasis(", "public void UpdateEmphasis(");
            var update = Between(patch, "public void UpdateEmphasis(", "/// <summary>Make the word flat");
            var guardAt = update.IndexOf("var start = Phrase != null", StringComparison.Ordinal);
            var guard = guardAt > 0 ? update.Substring(0, guardAt) : string.Empty;

            var showReset = Between(neon, "if (firstShow)", "_led = mesh.Led;");
            var hide = Between(neon, "public void Hide()", "private void SetVisible(");
            var setEmphasis = Between(neon, "public void SetEmphasis(", "public void SetEmphasisFx(");
            var setFx = Between(neon, "public void SetEmphasisFx(", "public void SetViewDistance(");
            var colours = Between(neon, "private void ApplyColours()", "UpdateVisibility(alpha > 0.01f);");
            var retire = Between(painter, "private void Retire(int index)", "private void ClearEmptyState()");
            var fadeOut = Between(painter, "public void FadeOut(", "/// <param name=\"now\">Game clock");

            var resetFields = new[]
            {
                "_emphasisWhite = 0f;", "_emphasisSwell = 0f;", "_emphasisGain = 0f;",
                "_emphasisDim = 0f;", "_emphasisGlow = 0f;", "_emphasisOutline = 0f;",
                "_emphasisColourMix = 0f;", "_emphasisColour = Color.white;"
            };
            var showResetsAll = true;
            var hideResetsAll = true;
            for (var i = 0; i < resetFields.Length; i++)
            {
                showResetsAll &= showReset.Contains(resetFields[i]);
                hideResetsAll &= hide.Contains(resetFields[i]);
            }
            var noMovement = !update.Contains("Position") && !update.Contains("Rotation") &&
                             !update.Contains("transform") && !update.Contains("localScale") &&
                             !update.Contains("Rebuild") && !update.Contains("new Mesh") &&
                             !update.Contains("SetVertices") && !update.Contains("SetTriangles") &&
                             !clear.Contains("Position") && !clear.Contains("Rotation") &&
                             !clear.Contains("transform") && !clear.Contains("localScale") &&
                             !clear.Contains("Rebuild") && !clear.Contains("new Mesh") &&
                             !restore.Contains("Position") && !restore.Contains("Rotation") &&
                             !restore.Contains("transform") && !restore.Contains("localScale") &&
                             !restore.Contains("Rebuild") && !restore.Contains("new Mesh");
            var noNeonMesh = !setFx.Contains("transform") && !setFx.Contains("new Material") &&
                             !setFx.Contains("new Texture") && !setFx.Contains("SetVertices") &&
                             !setFx.Contains("SetTriangles") && !setFx.Contains("new Mesh") &&
                             !setFx.Contains("Rebuild") && !colours.Contains("_root.transform") &&
                             !colours.Contains("_coreFilter.sharedMesh") &&
                             !colours.Contains("_glassFilter.sharedMesh") &&
                             !colours.Contains("SetVertices") && !colours.Contains("SetTriangles") &&
                             !colours.Contains("new Mesh") && !colours.Contains("Rebuild");

            Program.Check(place.Contains("_emphasisShown = 0f;") &&
                          place.Contains("_emphasisBloomShown = 0f;") &&
                          release.Contains("_emphasisShown = 0f;") &&
                          release.Contains("_emphasisBloomShown = 0f;") &&
                          release.Contains("Hide();") && release.Contains("_root.SetActive(false);") &&
                          retire.Contains("patch.Release();") &&
                          fadeOut.Contains("patch.FadeOutByGame = true;") &&
                          guard.Contains("if (!Active || !_emphasis.IsEmphasised || FadingGhost)") &&
                          guard.Contains("_emphasisShown > 0f || _emphasisBloomShown > 0f") &&
                          guard.Contains("_emphasisShown = 0f;") &&
                          guard.Contains("_emphasisBloomShown = 0f;") &&
                          guard.Contains("_sign.SetEmphasis(0f, 0f, 0f);") &&
                          guard.Contains("_brightSign.SetEmphasis(0f, 0f, 0f);") &&
                          clear.Contains("_emphasisShown = 0f;") &&
                          clear.Contains("_emphasisBloomShown = 0f;") &&
                          clear.Contains("_sign.SetEmphasis(0f, 0f, 0f);") &&
                          clear.Contains("_brightSign.SetEmphasis(0f, 0f, 0f);") &&
                          restore.Contains("_emphasisShown = 0f;") &&
                          restore.Contains("_emphasisBloomShown = 0f;"),
                "the halo and bloom start at zero on a fresh word, clear on both signs when emphasis is off or the word stops, and reset when a song ends, a line changes or a piece is released");

            Program.Check(showResetsAll && hideResetsAll,
                "a hidden or freshly shown sign clears every emphasis value, including the bloom glow");

            Program.Check(setEmphasis.Contains("SetEmphasisFx(whiteMix, swell, gain, 0f, bloom, 0f, 0f, Color.white, true);") &&
                          setFx.Contains("ApplyColours();") &&
                          setFx.Contains("_emphasisGlow = glow;") &&
                          colours.Contains("core *= 1f + (float)EmphasisEffect.BloomCoreLift * _emphasisGlow;") &&
                          colours.Contains("baseHalo.a * (1f + 1.35f * _emphasisGlow)") &&
                          colours.Contains("BloomHaloSize * _emphasisGlow") &&
                          noMovement && noNeonMesh,
                "emphasis bloom changes only halo alpha, halo size and tube light on existing materials; it never moves or rebuilds a word mesh");
        }

        private struct ColorHex
        {
            public readonly string Hex;

            public ColorHex(string hex)
            {
                Hex = hex;
            }
        }

        private static void CheckColoursAndConfig()
        {
            Program.Check(ConfigRules.ParseBool("on", false) &&
                          ConfigRules.ParseBool("true", false) &&
                          ConfigRules.ParseBool("1", false) &&
                          ConfigRules.ParseBool("yes", false) &&
                          !ConfigRules.ParseBool("off", true) &&
                          !ConfigRules.ParseBool("false", true) &&
                          !ConfigRules.ParseBool("0", true) &&
                          !ConfigRules.ParseBool("no", true),
                "a stored true/false setting reads on/true/1/yes and off/false/0/no");
            Program.Check(ConfigRules.ParseBool("maybe", true) &&
                          !ConfigRules.ParseBool("??", false) &&
                          ConfigRules.ParseBool("", true) &&
                          !ConfigRules.ParseBool(null, false),
                "a bad config value keeps the safe default: on for emphasis, off for most recent colour");

            Program.Check(ControlSettings.EmphasisColourDefault &&
                          !ControlSettings.MostRecentColourDefault &&
                          ControlSettings.EmphasisColourKey == "emphasis_colour" &&
                          ControlSettings.MostRecentColourKey == "most_recent_colour",
                "emphasis colour defaults on and most-recent-word colour defaults off, with one key each");
        }

        private static void CheckControlProtocol()
        {
            var status = new ControlStatus { EmphasisColour = true, MostRecentColour = false };
            var text = ControlProtocol.FormatStatus(status);
            ControlStatus read;
            var problem = string.Empty;
            var parsed = ControlProtocol.TryParseStatus(text, out read, out problem);
            Program.Check(parsed && text.Contains("emphasis_colour=on") &&
                          text.Contains("most_recent_colour=off") &&
                          read.EmphasisColour && !read.MostRecentColour,
                "the control status carries the two colour options as additive keys");

            var toggled = new ControlStatus { EmphasisColour = false, MostRecentColour = true };
            ControlStatus readToggled;
            Program.Check(ControlProtocol.TryParseStatus(ControlProtocol.FormatStatus(toggled),
                              out readToggled, out problem) &&
                          !readToggled.EmphasisColour && readToggled.MostRecentColour,
                "the two colour options survive a status round trip when toggled");

            var oldText = ControlProtocol.FormatStatus(new ControlStatus());
            var oldLines = new List<string>(oldText.Split(new[] { '\n', '\r' },
                StringSplitOptions.RemoveEmptyEntries));
            oldLines.RemoveAll(line => line.StartsWith("emphasis_colour=", StringComparison.Ordinal) ||
                                       line.StartsWith("most_recent_colour=", StringComparison.Ordinal));
            ControlStatus oldRead;
            Program.Check(ControlProtocol.TryParseStatus(string.Join("\n", oldLines.ToArray()),
                              out oldRead, out problem) &&
                          oldRead.EmphasisColour && !oldRead.MostRecentColour,
                "an older status file without the two keys reads the safe defaults, on and off");

            ControlSetting setting;
            Program.Check(ControlSettings.TryParseSet(ControlSettings.EmphasisColourKey, "off",
                              out setting, out problem) && setting.IsBool && !setting.BoolValue &&
                          ControlSettings.TryParseSet(ControlSettings.MostRecentColourKey, "on",
                              out setting, out problem) && setting.IsBool && setting.BoolValue &&
                          !ControlSettings.TryParseSet(ControlSettings.EmphasisColourKey, "loud",
                              out setting, out problem),
                "the companion app can set both options on or off and a bad value is refused");
        }

        private static void CheckWiring(StringBuilder report)
        {
            var painter = Read("src", "LiftoffLyrics", "SurfacePainter.cs");
            var patch = Read("src", "LiftoffLyrics", "PaintPatch.cs");
            var emphasisSource = Read("src", "LiftoffLyrics.Core", "Emphasis.cs");
            var neon = Read("src", "LiftoffLyrics", "NeonSign.cs");
            var settings = Read("src", "LiftoffLyrics", "Settings.cs");
            var runtime = Read("src", "LiftoffLyrics", "LyricRuntime.cs");
            var form = Read("app", "LiftoffLyricsControl", "MainForm.cs");

            var wholeStart = painter.IndexOf("private bool TryPlaceWholeWord", StringComparison.Ordinal);
            var wholeEnd = painter.IndexOf("private bool TryPlaceSplitWord", wholeStart, StringComparison.Ordinal);
            var whole = wholeStart >= 0 && wholeEnd > wholeStart
                ? painter.Substring(wholeStart, wholeEnd - wholeStart)
                : string.Empty;
            var heightAt = whole.IndexOf("var heightScale = (float)emphasis.HeightScale", StringComparison.Ordinal);
            var rowAt = whole.IndexOf("LetterRow.Place(layoutText", StringComparison.Ordinal);
            Program.Check(heightAt >= 0 && rowAt > heightAt &&
                          whole.Contains("cap *= heightScale") && whole.Contains("row *= heightScale") &&
                          whole.Contains("height = Mathf.Max(height * heightScale"),
                "Strong chooses the taller letter height before the fit box, letter layout and placement");

            Program.Check(painter.Contains("rules.Emphasis = _settings == null || _settings.ActiveEmphasis") &&
                          painter.Contains("if (_settings != null && !_settings.ActiveEmphasis)") &&
                          painter.Contains("return default(EmphasisMark);") &&
                          painter.Contains("EmphasisFor(track, token).IsStrong") &&
                          painter.Contains("Emphasis.LineHeightScale(Emphasis.For(track), lineIndex)") &&
                          !painter.Contains("first.IsStrong") &&
                          painter.Contains("normalHeight * heightScale"),
                "switching emphasis colour off returns the old cue grouping and old word look; Strong never splits and its line spot is fitted taller first");

            Program.Check(painter.Contains("EffectiveEmphasis(phrase, out emphasisLocalWord)") &&
                          painter.Contains("PaletteCheck.ResolveEmphasisColour(emphasis.ColourHex, accentHex)") &&
                          painter.Contains("_settings != null ? _settings.EmphasisColourHexNow : PaletteCheck.EmphasisGold") &&
                          painter.Contains("emphasis, emphasisLocalWord, normalColour") &&
                          painter.Contains("MarkMostRecent(patch);") &&
                          painter.Contains(".SetMostRecent(false, Color.white)") &&
                          painter.Contains(".UpdateEmphasis(songTime, _hitchFrame, _frameSeconds)"),
                "the painter applies accent colour, recent-word colour and per-frame emphasis updates to existing pieces");

            var updateStart = patch.IndexOf("public void UpdateEmphasis(", StringComparison.Ordinal);
            var updateEnd = patch.IndexOf("/// <summary>Make the word flat", updateStart, StringComparison.Ordinal);
            var update = updateStart >= 0 && updateEnd > updateStart
                ? patch.Substring(updateStart, updateEnd - updateStart)
                : string.Empty;
            var clearStart = patch.IndexOf("public void ClearEmphasis()", StringComparison.Ordinal);
            var clearEnd = patch.IndexOf("public void UpdateEmphasis(", clearStart, StringComparison.Ordinal);
            var clear = clearStart >= 0 && clearEnd > clearStart
                ? patch.Substring(clearStart, clearEnd - clearStart)
                : string.Empty;
            var prepStart = patch.IndexOf("public void PrepareHudMesh()", StringComparison.Ordinal);
            var prepEnd = patch.IndexOf("public void FacePlayer", prepStart, StringComparison.Ordinal);
            var prep = prepStart >= 0 && prepEnd > prepStart
                ? patch.Substring(prepStart, prepEnd - prepStart)
                : string.Empty;
            Program.Check(update.Contains("SmoothFrameClock.StepFade(_emphasisShown, target, hitch, frameSeconds") &&
                          update.Contains("EmphasisEffect.SwellAt(_emphasis.Kind") &&
                          update.Contains("_sign.SetEmphasis(white, _emphasisShown, gain, markBloom)") &&
                          update.Contains("_emphasis.BloomGain") &&
                          !update.Contains("Position =") && !update.Contains("Rotation =") &&
                          !update.Contains("RootScale =") && !update.Contains("localScale =") &&
                          clear.Contains("_sign.SetEmphasis(0f, 0f, 0f)") &&
                          clear.Contains("_emphasisBloomShown = 0f;") &&
                          clear.Contains("_baseColour = _hudColour") &&
                          clear.Contains("_colour = _hudColour") &&
                          !update.Contains("|| Docked") &&
                          !prep.Contains("ClearEmphasis();"),
                "the emphasis swell uses the shared smooth frame clock and changes only colour and alpha; docked words keep the same emphasis and colour rules as world words with no movement");

            var refreshStart = painter.IndexOf("public void RefreshTextLook()", StringComparison.Ordinal);
            var refreshEnd = painter.IndexOf("private EmphasisMark EmphasisFor", refreshStart, StringComparison.Ordinal);
            var refresh = refreshStart >= 0 && refreshEnd > refreshStart
                ? painter.Substring(refreshStart, refreshEnd - refreshStart)
                : string.Empty;
            Program.Check(refresh.Contains("patch.ClearEmphasis();") &&
                          refresh.Contains("_mostRecentPatch = null;") &&
                          refresh.Contains("MarkMostRecent(_mostRecentPatch);") &&
                          refresh.Contains("!patch.Fading"),
                "text look refresh keeps the newest word coloured when emphasis colour turns off or recent colour turns on, and clears it when recent colour turns off");

            var restoreStart = patch.IndexOf("public void RestoreEmphasis(", StringComparison.Ordinal);
            var restoreEnd = patch.IndexOf("public void UpdateEmphasis(", restoreStart, StringComparison.Ordinal);
            var restore = restoreStart >= 0 && restoreEnd > restoreStart
                ? patch.Substring(restoreStart, restoreEnd - restoreStart)
                : string.Empty;
            Program.Check(restore.Contains("_emphasis = emphasis;") &&
                          restore.Contains("_emphasisLocalWord = localWord;") &&
                          restore.Contains("_baseColour = Settings.ParseColour(") &&
                          restore.Contains("PaletteCheck.ResolveEmphasisColour(emphasis.ColourHex, accentHex)) ?? _hudColour;") &&
                          restore.Contains("_colour = _baseColour;") &&
                          restore.Contains("_brightColour = _colour;") &&
                          restore.Contains("_mostRecent = false;") &&
                          restore.Contains("_sign.SetColour(_colour);") &&
                          restore.Contains("_brightSign.SetColour(_brightColour);") &&
                          !restore.Contains("Position =") && !restore.Contains("localScale =") &&
                          !restore.Contains("|| Docked") &&
                          refresh.Contains("else if (patch.Active && !patch.FadingGhost &&") &&
                          refresh.Contains("!patch.EmphasisMarkInUse.IsEmphasised") &&
                          refresh.Contains("patch.RestoreEmphasis(emphasis, emphasisLocalWord);"),
                "turning emphasis colour back on restores the emphasis colour and base on placed words still on screen without moving letters, and keeps an active swell while the setting stays on");

            Program.Check(!emphasisSource.Contains("StrongHookScale") &&
                          emphasisSource.Contains("Repeated hooks and lines never set this.") &&
                          !File.Exists(Path.Combine("docs", "emphasis-design.md")),
                "the code keeps repeated hooks and lines Accent only with no unused StrongHookScale path, and the internal emphasis design note is out of the public repo");

            var osdSource = Read("src", "LiftoffLyrics", "OsdView.cs");
            var midairSource = Read("src", "LiftoffLyrics", "MidairView.cs");
            var paletteSource = Read("src", "LiftoffLyrics", "EmphasisPalette.cs");
            var wallColour = Between(painter, "private Color ColourFor(", "/// <summary>The split count");
            var midairColour = Between(midairSource, "private Color ColourFor(", "private GatePanel Rent()");
            var osdColour = Between(osdSource, "private Color LineColour(", "private float BaseAlpha");
            Program.Check(wallColour.Contains("EmphasisPalette.Pick(palette, colourIndex,") &&
                          wallColour.Contains("_settings != null && _settings.ActiveEmphasis") &&
                          midairColour.Contains("EmphasisPalette.Pick(palette, lineIndex,") &&
                          midairColour.Contains("_settings != null && _settings.ActiveEmphasis") &&
                          osdColour.Contains("EmphasisPalette.Pick(palette, lineIndex,") &&
                          osdColour.Contains("_settings != null && _settings.ActiveEmphasis") &&
                          !wallColour.Contains("palette[") && !midairColour.Contains("palette[") &&
                          !osdColour.Contains("palette[") &&
                          painter.Contains("var splitColour = ColourFor(_colourSerial++, hit.Normal);") &&
                          painter.Contains("fixedColour.HasValue ? fixedColour.Value : ColourFor(_colourSerial++, hit.Normal)") &&
                          paletteSource.Contains("class EmphasisPalette") &&
                          paletteSource.Contains("PaletteCheck.NearEmphasisGold") &&
                          paletteSource.Contains("return Color.white;") &&
                          neon.Contains("EmphasisEffect.BloomCoreLift") &&
                          neon.Contains("EmphasisEffect.BloomHaloSize") &&
                          neon.Contains("1f + 1.35f * _emphasisGlow") &&
                          neon.Contains("float bloom = 0f"),
                "wall words, split words, mid-air words and the on-screen line all pick normal colours through the gold-avoiding palette; every emphasis word boosts the halo and tube bloom on existing signs");

            var setStart = neon.IndexOf("public void SetEmphasis(", StringComparison.Ordinal);
            var setEnd = neon.IndexOf("public void SetViewDistance(", setStart, StringComparison.Ordinal);
            var setEmphasis = setStart >= 0 && setEnd > setStart
                ? neon.Substring(setStart, setEnd - setStart)
                : string.Empty;
            Program.Check(setEmphasis.Contains("ApplyColours();") &&
                          !setEmphasis.Contains("SetVertices") && !setEmphasis.Contains("SetTriangles") &&
                          !setEmphasis.Contains("new Mesh") &&
                          neon.Contains("Color.Lerp(core, new Color(1f, 1f, 1f, core.a), _emphasisWhite)") &&
                          neon.Contains("NeonMaterials.ApplyColour(_coreMaterial, baseCore)") &&
                          neon.Contains("public void SetColour(Color colour)"),
                "emphasis mixes the gas colour toward white and swells on the existing neon materials; no mesh is rebuilt");

            Program.Check(settings.Contains("public readonly ConfigEntry<bool> EmphasisColour;") &&
                          settings.Contains("public readonly ConfigEntry<bool> MostRecentColour;") &&
                          settings.Contains("config.Bind(style, \"Emphasis colour\", true") &&
                          settings.Contains("config.Bind(style, \"Most recent word colour\", false") &&
                          settings.Contains("PaletteCheck.EmphasisGold") &&
                          settings.Contains("PaletteCheck.MostRecentColour") &&
                          form.Contains("Emphasis colour, gold (default on)") &&
                          form.Contains("Most recent word colour (default off)") &&
                          form.Contains("ControlSettings.EmphasisColourKey") &&
                          form.Contains("ControlSettings.MostRecentColourKey") &&
                          form.Contains("_chkEmphasis.Checked = ControlSettings.EmphasisColourDefault") &&
                          form.Contains("_chkRecent.Checked = ControlSettings.MostRecentColourDefault"),
                "the companion app shows both options beside the style settings, saved in config with safe defaults");
            Program.Check(runtime.Contains("status.EmphasisColour = _settings.EmphasisColour.Value") &&
                          runtime.Contains("status.MostRecentColour = _settings.MostRecentColour.Value") &&
                          runtime.Contains("case ControlSettings.EmphasisColourKey:") &&
                          runtime.Contains("case ControlSettings.MostRecentColourKey:") &&
                          runtime.Contains("_settings.EmphasisColour.Value = setting.BoolValue") &&
                          runtime.Contains("_settings.MostRecentColour.Value = setting.BoolValue") &&
                          runtime.Contains("_painter.RefreshTextLook();"),
                "the mod reads and saves both colour options from the control app and refreshes the look");

            report.AppendLine("threshold 3 Accent, 5 Strong; hold 2.0 s and 1.8x; song cap floor(5%)");
            report.AppendLine("Strong signals: long hold, pause, shouted punctuation and ALL CAPS; repeated lines/phrases are Accent only");
            report.AppendLine("colours: emphasis gold " + PaletteCheck.EmphasisGold +
                              ", warm white " + PaletteCheck.EmphasisWarmWhite +
                              ", most recent " + PaletteCheck.MostRecentColour);
            report.AppendLine("defaults: emphasis on, most recent off; bad values return to those defaults");
            report.AppendLine("wiring: taller height before fit, no letter movement, HUD unchanged, existing neon materials");
        }

        private static string Read(params string[] parts)
        {
            var path = Path.Combine(parts);
            return File.Exists(path) ? File.ReadAllText(path) : string.Empty;
        }

        private static string Between(string text, string start, string end)
        {
            var at = text.IndexOf(start, StringComparison.Ordinal);
            if (at < 0)
            {
                return string.Empty;
            }

            var stop = text.IndexOf(end, at + start.Length, StringComparison.Ordinal);
            return stop > at ? text.Substring(at, stop - at) : string.Empty;
        }

        private static Color FromHex(string hex)
        {
            var r = int.Parse(hex.Substring(0, 2), NumberStyles.HexNumber, CultureInfo.InvariantCulture);
            var g = int.Parse(hex.Substring(2, 2), NumberStyles.HexNumber, CultureInfo.InvariantCulture);
            var b = int.Parse(hex.Substring(4, 2), NumberStyles.HexNumber, CultureInfo.InvariantCulture);
            return new Color(r / 255f, g / 255f, b / 255f, 1f);
        }

        private static bool SameRgb(Color colour, int r, int g, int b)
        {
            return (byte)Mathf.Clamp(Mathf.RoundToInt(colour.r * 255f), 0, 255) == r &&
                   (byte)Mathf.Clamp(Mathf.RoundToInt(colour.g * 255f), 0, 255) == g &&
                   (byte)Mathf.Clamp(Mathf.RoundToInt(colour.b * 255f), 0, 255) == b;
        }

        private static int PackRgb(Color colour)
        {
            var r = (byte)Mathf.Clamp(Mathf.RoundToInt(colour.r * 255f), 0, 255);
            var g = (byte)Mathf.Clamp(Mathf.RoundToInt(colour.g * 255f), 0, 255);
            var b = (byte)Mathf.Clamp(Mathf.RoundToInt(colour.b * 255f), 0, 255);
            return (r << 16) | (g << 8) | b;
        }
    }
}
