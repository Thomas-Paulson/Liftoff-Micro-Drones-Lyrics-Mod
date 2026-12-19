using System;
using System.Globalization;
using System.IO;
using System.Text;
using LiftoffLyrics.Core;

namespace LiftoffLyrics.Tests
{
    /// <summary>
    /// 1.66.0 frame-smoothing checks: clamped steps, a 0.4 s hitch that pauses fades,
    /// a 0.05 per-frame fade cap, 90/72/60 fps, no position change, full reading after
    /// the hitch and fade-out on time.
    /// </summary>
    internal static class FrameSmoothingCheck
    {
        private const double BudgetMs = 0.5;

        public static void Run()
        {
            Program.Section("frame smoothing 1.65: 90/72/60 fps, 0.4 s hitch, fade cap, no jump");
            var report = new StringBuilder();
            report.AppendLine("Liftoff Lyrics 1.66.0 frame smoothing numbers");
            var inv = CultureInfo.InvariantCulture;

            Program.Check(Math.Abs(SmoothFrameRules.MaxTimeStepSeconds - 0.5) < 1e-9 &&
                          Math.Abs(SmoothFrameRules.HitchThresholdSeconds - 0.1) < 1e-9 &&
                          Math.Abs(SmoothFrameRules.MaxFadeStepPerFrame - 0.05) < 1e-9,
                "frame smoothing limits are a 0.5 s step clamp, a 0.1 s hitch mark and a 0.05 fade cap");

            var half = SmoothFrameClock.Measure(0.0, 0.4);
            var max = SmoothFrameClock.Measure(0.0, 0.5);
            var longStep = SmoothFrameClock.Measure(0.0, 2.0);
            var normal = SmoothFrameClock.Measure(0.0, 1.0 / 90.0);
            var back = SmoothFrameClock.Measure(1.0, 0.5);
            Program.Check(half.Hitch && Math.Abs(half.ClampedSeconds - 0.4) < 1e-9 &&
                          max.Hitch && Math.Abs(max.ClampedSeconds - 0.5) < 1e-9 &&
                          longStep.Hitch && Math.Abs(longStep.ClampedSeconds - 0.5) < 1e-9 &&
                          !normal.Hitch && !back.Hitch && Math.Abs(back.ClampedSeconds) < 1e-9,
                "a 0.4 s or longer step is marked as a hitch and every step is clamped to 0.5 s");

            var paused = SmoothFrameClock.StepFade(0.20, 1.0, true);
            var moved = SmoothFrameClock.StepFade(0.20, 1.0, false);
            var down = SmoothFrameClock.StepFade(0.50, 0.0, false);
            Program.Check(Math.Abs(paused - 0.20) < 1e-9 && Math.Abs(moved - 0.25) < 1e-9 &&
                          Math.Abs(down - 0.45) < 1e-9,
                "a hitch holds the fade; a normal frame moves it by at most 0.05 up or down");

            // 1.154.0: the overlap guard fades on the frame clock, in steps and with a hitch hold.
            var overlapA = SmoothFrameClock.StepFade(1.0, 0.0, false, 1.0 / 60.0, OverlapGuardRules.FadeSeconds);
            var overlapB = SmoothFrameClock.StepFade(overlapA, 0.0, false, 1.0 / 60.0, OverlapGuardRules.FadeSeconds);
            var overlapHeld = SmoothFrameClock.StepFade(0.5, 0.0, true, 1.0 / 60.0, OverlapGuardRules.FadeSeconds);
            var overlapExpected = 1.0 - (1.0 / 60.0) / OverlapGuardRules.FadeSeconds;
            Program.Check(OverlapGuardRules.FadeSeconds >= 0.10 && OverlapGuardRules.FadeSeconds <= 0.20 &&
                          Math.Abs(overlapA - overlapExpected) < 1e-9 && overlapB < overlapA &&
                          overlapA > 0.0 && Math.Abs(overlapHeld - 0.5) < 1e-9,
                "the overlap guard fades over " + OverlapGuardRules.FadeSeconds.ToString("0.00", inv) +
                " s, moves by frame time and holds on a hitch frame");

            var rates = new[] { 90.0, 72.0, 60.0 };
            var largestFade = 0.0;
            var largestPosition = 0.0;
            var largestClamped = 0.0;
            var worstFrame = 0.0;
            var hitchStep = 0.0;
            var hitchFull = true;
            var hitchOnTime = true;
            var allSmooth = true;
            var calibration = PerfCalibration.Measure();
            for (var i = 0; i < rates.Length; i++)
            {
                var fps = rates[i];
                var plain = FrameSmoothRun.Run(fps, false);
                var hitch = FrameSmoothRun.Run(fps, true);
                foreach (var run in new[] { plain, hitch })
                {
                    if (run.LargestFadeStep > largestFade)
                    {
                        largestFade = run.LargestFadeStep;
                    }

                    if (run.LargestPositionChange > largestPosition)
                    {
                        largestPosition = run.LargestPositionChange;
                    }

                    if (run.LargestClampedStep > largestClamped)
                    {
                        largestClamped = run.LargestClampedStep;
                    }

                    if (run.WorstFrameMs > worstFrame)
                    {
                        worstFrame = run.WorstFrameMs;
                    }

                    if (!run.Smooth)
                    {
                        allSmooth = false;
                    }

                    var runStructural = run.LargestFadeStep <= SmoothFrameRules.MaxFadeStepPerFrame + 1e-9 &&
                                        run.LargestPositionChange <= 1e-9 &&
                                        run.LargestClampedStep <= SmoothFrameRules.MaxTimeStepSeconds + 1e-9 &&
                                        (!run.Hitched || (run.HitchPaused && run.FullAfterHitch)) &&
                                        run.FadeOutOnTime;
                    calibration.Check(runStructural, calibration.PassTiming(run.WorstFrameMs, BudgetMs),
                        "at " + fps.ToString("0", inv) + " fps" + (run.Hitched ? " with a 0.4 s hitch" : string.Empty) +
                        ": largest fade step " + run.LargestFadeStep.ToString("0.0000", inv) +
                        " (limit 0.05), position change " + run.LargestPositionChange.ToString("0.000000", inv) +
                        " m, worst frame " + run.WorstFrameMs.ToString("0.0000", inv) + " ms, reads fully at " +
                        run.FullAt.ToString("0.000", inv) + " s, fades out at " +
                        run.FadeOutAt.ToString("0.000", inv) + " s" + calibration.Suffix(BudgetMs));
                }

                if (hitch.LargestFadeStep > hitchStep)
                {
                    hitchStep = hitch.LargestFadeStep;
                }

                hitchFull = hitchFull && hitch.FullAfterHitch;
                hitchOnTime = hitchOnTime && hitch.FadeOutOnTime;
                report.AppendLine("fps: " + fps.ToString("0", inv) +
                                  "; normal: fade step " + plain.LargestFadeStep.ToString("0.0000", inv) +
                                  ", position change " + plain.LargestPositionChange.ToString("0.000000", inv) +
                                  " m, full at " + plain.FullAt.ToString("0.000", inv) +
                                  " s, fade out at " + plain.FadeOutAt.ToString("0.000", inv) +
                                  " s, worst frame " + plain.WorstFrameMs.ToString("0.0000", inv) + " ms");
                report.AppendLine("  with 0.4 s hitch at 0.060 s: ride through at " +
                                  hitch.FullAt.ToString("0.000", inv) +
                                  " s, fade out at " + hitch.FadeOutAt.ToString("0.000", inv) +
                                  " s (expected " + hitch.HideAt.ToString("0.000", inv) +
                                  " s); largest fade step " +
                                  hitch.LargestFadeStep.ToString("0.0000", inv) +
                                  "; worst frame " + hitch.WorstFrameMs.ToString("0.0000", inv) + " ms");
            }

            var smoothStructural = allSmooth && largestFade <= 0.05 + 1e-9 &&
                                  largestPosition <= 1e-9 && largestClamped <= 0.5 + 1e-9;
            calibration.Check(smoothStructural, calibration.PassTiming(worstFrame, BudgetMs),
                "all 90/72/60 fps runs stay smooth: largest fade step " +
                largestFade.ToString("0.0000", inv) + " (limit 0.05), largest position change " +
                largestPosition.ToString("0.000000", inv) + " m, worst frame " +
                worstFrame.ToString("0.0000", inv) + " ms (true budget 0.5 ms)" +
                calibration.Suffix(BudgetMs));
            Program.Check(hitchFull && hitchOnTime && hitchStep <= 0.05 + 1e-9,
                "after the 0.4 s hitch the line still reads fully at full alpha and fades out on time (" +
                "hitch fade step " + hitchStep.ToString("0.0000", inv) + ", full " +
                (hitchFull ? "yes" : "no") + ", on time " + (hitchOnTime ? "yes" : "no") + ")");

            var painter = Read("src/LiftoffLyrics/SurfacePainter.cs");
            var patch = Read("src/LiftoffLyrics/PaintPatch.cs");
            var docs = Read(Path.Combine("docs", "SMOOTH-SPAWN.md"));
            Program.Check(painter.Contains("SmoothFrameClock.Measure") &&
                          painter.Contains("SmoothFrameClock.StepFade") &&
                          painter.Contains("_hitchFrame") &&
                          painter.Contains("patch.FadeAlpha") &&
                          painter.Contains("AgePatches(now, songTime, _hitchFrame)") &&
                          patch.Contains("FadeAlpha"),
                "the painter clamps each step, pauses fades on a hitch and caps the fade alpha change");
            Program.Check(docs.Contains("0.05") && docs.Contains("0.5") &&
                          docs.Contains("hitch") && docs.Contains("0.4"),
                "docs/SMOOTH-SPAWN.md explains the clamp, the hitch pause and the 0.05 fade cap");

            report.AppendLine("largest fade step per frame: " + largestFade.ToString("0.0000", inv) +
                              " (limit 0.0500)");
            report.AppendLine("largest position change per frame: " +
                              largestPosition.ToString("0.000000", inv) + " m");
            report.AppendLine("largest clamped time step: " + largestClamped.ToString("0.0000", inv) + " s");
            report.AppendLine("worst frame time: " + worstFrame.ToString("0.0000", inv) +
                              " ms (true budget " + BudgetMs.ToString("0.0", inv) + " ms)");
            report.AppendLine(calibration.ReportLine(BudgetMs));
            report.AppendLine("0.4 s hitch: pauses fade, line reads fully after the hitch and fades out on time");

            Directory.CreateDirectory("testout");
            File.WriteAllText(Path.Combine("testout", "frame-smoothing.txt"), report.ToString());
            Program.Note(calibration.ReportLine(BudgetMs));
            Program.Note("frame smoothing largest fade step: " + largestFade.ToString("0.0000", inv));
            Program.Note("frame smoothing worst frame: " + worstFrame.ToString("0.0000", inv) + " ms");
            Program.Note("wrote testout/frame-smoothing.txt");
        }

        private static string Read(string path)
        {
            return File.Exists(path) ? File.ReadAllText(path) : string.Empty;
        }
    }
}
