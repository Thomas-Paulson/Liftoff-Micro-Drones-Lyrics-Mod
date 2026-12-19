using System;
using System.Diagnostics;

namespace LiftoffLyrics.Core
{
    /// <summary>1.65.0 frame smoothing limits for unsteady frame rates and hitches.</summary>
    public static class SmoothFrameRules
    {
        /// <summary>Longest time step used for any frame, in seconds.</summary>
        public const double MaxTimeStepSeconds = 0.5;

        /// <summary>A step longer than this is a hitch: fades and word fades pause for that frame.</summary>
        public const double HitchThresholdSeconds = 0.1;

        /// <summary>Largest fade progress change in one frame for the legacy 0.05 cap.</summary>
        public const double MaxFadeStepPerFrame = 0.05;

        /// <summary>1.128.0: smooth cap for very low frame rates (still lets 30 fps meet a 0.10 s fade).</summary>
        public const double MaxLowFpsFadeStep = 1.0 / 3.0;

        /// <summary>1.128.0: hold the fade on one isolated hitch frame only, never on a sustained low fps run.</summary>
        public const int MaxHitchHoldFrames = 1;
    }

    /// <summary>
    /// 1.154.0: fade time for the screen-overlap guard. A word hidden by a newer overlapping word
    /// fades out over this time instead of popping off, and fades back in when the overlap clears.
    /// </summary>
    public static class OverlapGuardRules
    {
        public const double FadeSeconds = 0.12;
    }

    /// <summary>One measured frame step after clamping.</summary>
    public struct FrameStep
    {
        public double RawSeconds;
        public double ClampedSeconds;
        public bool Hitch;
    }

    public static class SmoothFrameClock
    {
        /// <summary>
        /// Measure the time since the last frame. The step is clamped to 0.5 s. A step
        /// over 0.1 s is marked as a hitch; a sustained run of hitch frames does not hold
        /// every frame (see HoldsFade), so very low frame rates still complete.
        /// </summary>
        public static FrameStep Measure(double lastNow, double now)
        {
            var raw = now - lastNow;
            if (double.IsNaN(raw) || double.IsInfinity(raw) || raw < 0.0)
            {
                raw = 0.0;
            }

            return new FrameStep
            {
                RawSeconds = raw,
                ClampedSeconds = Math.Min(raw, SmoothFrameRules.MaxTimeStepSeconds),
                Hitch = raw > SmoothFrameRules.HitchThresholdSeconds
            };
        }

        /// <summary>
        /// Legacy 1.65 test overload: move the shown fade alpha toward the target with a
        /// 0.05 step cap. The game uses the frame-time overload below (configured fade step,
        /// 1/3 low-fps cap, isolated hitch hold).
        /// </summary>
        public static double StepFade(double shown, double target, bool hitch)
        {
            shown = Clamp01(shown);
            target = Clamp01(target);
            if (hitch)
            {
                return shown;
            }

            var delta = target - shown;
            if (delta > SmoothFrameRules.MaxFadeStepPerFrame)
            {
                delta = SmoothFrameRules.MaxFadeStepPerFrame;
            }
            else if (delta < -SmoothFrameRules.MaxFadeStepPerFrame)
            {
                delta = -SmoothFrameRules.MaxFadeStepPerFrame;
            }

            return Clamp01(shown + delta);
        }

        /// <summary>True when a hitch frame should hold the fade; a sustained low fps run must not freeze.</summary>
        public static bool HoldsFade(bool hitch, int consecutiveHitchFrames)
        {
            return hitch && consecutiveHitchFrames > 0 &&
                   consecutiveHitchFrames <= SmoothFrameRules.MaxHitchHoldFrames;
        }

        /// <summary>
        /// 1.128.0: move the shown fade alpha by at most the share of the configured fade
        /// that one frame covers, capped at 1/3 for very low frame rates. The fade reaches
        /// full over the configured fade at normal rates (0.25 s default, 0.10 s minimum)
        /// and still completes smoothly at 10-20 fps or below.
        /// </summary>
        public static double StepFade(double shown, double target, bool hitch, double frameSeconds,
            double fadeSeconds)
        {
            shown = Clamp01(shown);
            target = Clamp01(target);
            if (hitch)
            {
                return shown;
            }

            var fade = fadeSeconds > 0.01 ? fadeSeconds : 0.25;
            var step = FadeStepForFrame(frameSeconds, fade);
            var delta = target - shown;
            if (delta > step)
            {
                delta = step;
            }
            else if (delta < -step)
            {
                delta = -step;
            }

            return Clamp01(shown + delta);
        }

        private static double FadeStepForFrame(double frameSeconds, double fadeSeconds)
        {
            if (double.IsNaN(frameSeconds) || frameSeconds <= 0.0)
            {
                return 0.0;
            }

            var clamped = Math.Min(frameSeconds, SmoothFrameRules.MaxTimeStepSeconds);
            return Math.Min(clamped / fadeSeconds, SmoothFrameRules.MaxLowFpsFadeStep);
        }

        /// <summary>
        /// 1.92.0: true only when the shown alpha has reached zero. A sleep gap can make
        /// the real-time target jump to zero, but the fade still takes its frames.
        /// </summary>
        public static bool CanRetire(double shownAlpha)
        {
            return Clamp01(shownAlpha) <= 0.002;
        }

        private static double Clamp01(double value)
        {
            if (value < 0.0)
            {
                return 0.0;
            }

            if (value > 1.0)
            {
                return 1.0;
            }

            return value;
        }
    }

    public sealed class FrameSmoothResult
    {
        public double Fps;
        public bool Hitched;
        public int Frames;
        public double LargestFadeStep;
        public double LargestPositionChange;
        public double LargestClampedStep;
        public double HitchFadeStep;
        public double WorstFrameMs;
        public bool HitchPaused;
        public bool FullAfterHitch;
        public double FullAt = -1.0;
        public double FadeOutAt = -1.0;
        public double HideAt;
        public bool FadeOutOnTime;

        public bool Smooth
        {
            get
            {
                return LargestFadeStep <= SmoothFrameRules.MaxFadeStepPerFrame + 1e-9 &&
                       LargestPositionChange <= 1e-9 &&
                       LargestClampedStep <= SmoothFrameRules.MaxTimeStepSeconds + 1e-9 &&
                       WorstFrameMs < 0.5 &&
                       (!Hitched || (HitchPaused && FullAfterHitch)) &&
                       FadeOutOnTime;
            }
        }
    }

    /// <summary>
    /// 1.65.0 frame-rate soak: one line over its full life at 90, 72 or 60 fps. The fade
    /// target uses the real time since the cue. A forced 0.4 s hitch lands in the middle
    /// of the word fade-in. The run checks the largest fade step, largest position change,
    /// worst frame time, full reading after the hitch and fade-out on time.
    /// </summary>
    public static class FrameSmoothRun
    {
        public const double HitchAtSeconds = 0.06;
        public const double HitchSeconds = 0.4;

        public static FrameSmoothResult Run(double fps, bool hitch)
        {
            var stepSeconds = 1.0 / fps;
            var track = LyricFormat.Parse(
                "[00:00.00]hold the line steady now\n[00:04.00]next line\n", "hitch.lrc", 4.0).Finish();
            var timing = LineLife.ForLine(track, 0, 1.2);
            var result = new FrameSmoothResult
            {
                Fps = fps,
                Hitched = hitch,
                HideAt = timing.HideAt,
                FadeOutAt = -1.0
            };

            var trace = new LineSpotTrace();
            var spot = new Vec3(1.0, 2.0, 3.0);
            var right = new Vec3(1.0, 0.0, 0.0);
            var up = new Vec3(0.0, 1.0, 0.0);
            var shown = 0.0;
            var lastNow = double.NaN;
            var now = 0.0;
            var hitchDone = !hitch;
            var maxFrames = (int)Math.Ceiling((timing.HideAt + 2.0 * stepSeconds) * fps) + 10;
            for (var frame = 0; frame < maxFrames; frame++)
            {
                var start = Stopwatch.GetTimestamp();
                if (hitch && !hitchDone && now >= HitchAtSeconds - 1e-9)
                {
                    now += HitchSeconds;
                    hitchDone = true;
                }

                var step = SmoothFrameClock.Measure(lastNow, now);
                lastNow = now;
                var target = CalmPlacement.Alpha(now, 0.0, timing,
                    SmoothArrivalRules.WordFadeInSeconds);
                var next = SmoothFrameClock.StepFade(shown, target, step.Hitch);
                var fadeStep = Math.Abs(next - shown);
                if (fadeStep > result.LargestFadeStep)
                {
                    result.LargestFadeStep = fadeStep;
                }

                if (step.ClampedSeconds > result.LargestClampedStep)
                {
                    result.LargestClampedStep = step.ClampedSeconds;
                }

                if (step.Hitch)
                {
                    result.HitchFadeStep = fadeStep;
                    if (fadeStep <= 1e-9)
                    {
                        result.HitchPaused = true;
                    }
                }

                trace.Record(spot, right, up, 7);
                if (next >= 0.999 && now > 0.0)
                {
                    if (result.FullAt < 0.0)
                    {
                        result.FullAt = now;
                    }

                    if (hitchDone && now >= HitchAtSeconds)
                    {
                        result.FullAfterHitch = true;
                    }
                }

                if (result.FadeOutAt < 0.0 && now >= timing.HideAt - 1e-9 && next <= 0.002)
                {
                    result.FadeOutAt = now;
                }

                shown = next;
                result.Frames++;
                var ms = (Stopwatch.GetTimestamp() - start) * 1000.0 / Stopwatch.Frequency;
                if (ms > result.WorstFrameMs)
                {
                    result.WorstFrameMs = ms;
                }

                if (now >= timing.HideAt + stepSeconds && result.FadeOutAt >= 0.0)
                {
                    break;
                }

                now += stepSeconds;
            }

            result.LargestPositionChange = trace.MaxPositionChange;
            result.FadeOutOnTime = result.FullAt >= 0.0 && result.FullAt < timing.FadeStart &&
                                   result.FadeOutAt >= timing.HideAt - 1e-9 &&
                                   result.FadeOutAt <= timing.HideAt + stepSeconds + 1e-9;
            return result;
        }
    }
}
