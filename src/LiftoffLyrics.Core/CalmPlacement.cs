using System;
using System.Collections.Generic;

namespace LiftoffLyrics.Core
{
    /// <summary>One letter in a placed word, in world space, for the calm-placement checks.</summary>
    public sealed class PlacedLetter
    {
        public char Glyph;
        public Vec3 Position;
        public Vec3 Right;
        public Vec3 Up;
        public double HalfWidth;
        public double HalfHeight;
    }

    /// <summary>
    /// A word once placed. Its letters and frame are a snapshot: later frames, camera moves
    /// and prediction changes never edit the snapshot.
    /// </summary>
    public sealed class PlacedWordRecord
    {
        public string Text = string.Empty;
        public int Row;
        public Vec3 Centre;
        public Vec3 SurfacePoint;
        public Vec3 Right;
        public Vec3 Up;
        public Vec3 Away;
        public double Width;
        public double Height;
        public double CapHeight;
        public double RowHeight;
        public double ShowAt;
        public PatchTiming Timing;
        public bool Fallback;
        public readonly List<PlacedLetter> Letters = new List<PlacedLetter>();

        public PlacedWordRecord Snapshot()
        {
            var copy = new PlacedWordRecord
            {
                Text = Text,
                Row = Row,
                Centre = Centre,
                SurfacePoint = SurfacePoint,
                Right = Right,
                Up = Up,
                Away = Away,
                Width = Width,
                Height = Height,
                CapHeight = CapHeight,
                RowHeight = RowHeight,
                ShowAt = ShowAt,
                Timing = Timing,
                Fallback = Fallback
            };
            for (var i = 0; i < Letters.Count; i++)
            {
                var letter = Letters[i];
                copy.Letters.Add(new PlacedLetter
                {
                    Glyph = letter.Glyph,
                    Position = letter.Position,
                    Right = letter.Right,
                    Up = letter.Up,
                    HalfWidth = letter.HalfWidth,
                    HalfHeight = letter.HalfHeight
                });
            }

            return copy;
        }

        /// <summary>True when every letter and the word frame match the earlier snapshot.</summary>
        public bool SameSpot(PlacedWordRecord earlier, double tolerance = 1e-9)
        {
            if (earlier == null || Letters.Count != earlier.Letters.Count ||
                !Near(Centre, earlier.Centre, tolerance) || !Near(Right, earlier.Right, tolerance) ||
                !Near(Up, earlier.Up, tolerance) || !Near(Away, earlier.Away, tolerance) ||
                Math.Abs(Width - earlier.Width) > tolerance || Math.Abs(Height - earlier.Height) > tolerance ||
                Math.Abs(CapHeight - earlier.CapHeight) > tolerance)
            {
                return false;
            }

            for (var i = 0; i < Letters.Count; i++)
            {
                var a = Letters[i];
                var b = earlier.Letters[i];
                if (a.Glyph != b.Glyph || !Near(a.Position, b.Position, tolerance) ||
                    !Near(a.Right, b.Right, tolerance) || !Near(a.Up, b.Up, tolerance) ||
                    Math.Abs(a.HalfWidth - b.HalfWidth) > tolerance ||
                    Math.Abs(a.HalfHeight - b.HalfHeight) > tolerance)
                {
                    return false;
                }
            }

            return true;
        }

        private static bool Near(Vec3 a, Vec3 b, double tolerance)
        {
            return (a - b).Length <= tolerance;
        }
    }

    /// <summary>What a run of frames looked like for one placed word.</summary>
    public sealed class CalmFrameReport
    {
        public int Frames;
        public int AliveFrames;
        public int VisibleFrames;
        public int FlickerFrames;
        public int SpotMovedFrames;
        public double FirstAlpha;
        public double LastAlpha;
        public double FullAlphaAt = -1.0;
        public double MaxAlphaStep;

        public bool NoFlicker
        {
            get
            {
                return Frames > 0 && AliveFrames == Frames && FlickerFrames == 0 && SpotMovedFrames == 0 &&
                       FullAlphaAt >= 0.0;
            }
        }
    }

    /// <summary>
    /// The calm-placement limits and the checks that go with them. The word stays exactly
    /// where it was first placed for its whole life. A word is 1 to 15 metres from the eye.
    /// The words of a line stay within 4 metres of the first word of that line. A word fades
    /// in over 0.25 s and only fades out at its window end or line end. A wrap starts at the
    /// left below the last row, never above it or to its right.
    /// </summary>
    public static class CalmPlacement
    {
        public const double MinWordDistance = 1.0;
        public const double MaxWordDistance = 15.0;
        public const double DefaultLineAreaRadius = 4.0;
        public const double DefaultFadeInSeconds = 0.25;
        public const double DefaultFadeOutSeconds = 1.2;
        public const double FadeVisibility = 0.002;

        public static double DistanceFromEye(Vec3 eye, Vec3 point)
        {
            return (point - eye).Length;
        }

        public static bool DistanceInRange(Vec3 eye, Vec3 point, double minDistance, double maxDistance)
        {
            var distance = DistanceFromEye(eye, point);
            return distance >= minDistance - 1e-6 && distance <= maxDistance + 1e-6;
        }

        public static double DistanceBetween(Vec3 first, Vec3 word)
        {
            return (word - first).Length;
        }

        public static bool WithinLineArea(Vec3 firstWord, Vec3 word, double radius)
        {
            return DistanceBetween(firstWord, word) <= Math.Max(0.0, radius) + 1e-6;
        }

        /// <summary>Build the per-letter snapshot from the placed word's own letter slots.</summary>
        public static List<PlacedLetter> BuildLetters(IList<LetterSlot> slots, Vec3 surfaceCentre,
            Vec3 right, Vec3 up, double width, double capHeight, double lift)
        {
            var letters = new List<PlacedLetter>();
            if (slots == null)
            {
                return letters;
            }

            var normal = Vec3.Cross(up, right);
            if (normal.SqrLength < 1e-8)
            {
                normal = Vec3.Up;
            }

            normal = Vec3.Normalize(normal);
            var origin = surfaceCentre + normal * lift;
            for (var i = 0; i < slots.Count; i++)
            {
                var slot = slots[i];
                letters.Add(new PlacedLetter
                {
                    Glyph = slot.Glyph,
                    Position = origin + right * (slot.CentreX - width * 0.5),
                    Right = right,
                    Up = up,
                    HalfWidth = slot.HalfWidth,
                    HalfHeight = capHeight * 0.5
                });
            }

            return letters;
        }

        /// <summary>
        /// Reading order on a surface: the same row reads left to right; a new row is below
        /// the last one, starts at the left under it, and never sits above or to the right.
        /// </summary>
        public static bool FollowsReadingOrder(bool sameRow, int previousRow, double previousScreenX,
            int nextRow, double nextScreenX, double nextLeftOffset, bool below, double leftTolerance)
        {
            if (sameRow)
            {
                return nextScreenX > previousScreenX + 0.0005;
            }

            if (nextRow <= previousRow)
            {
                return false;
            }

            return below && Math.Abs(nextLeftOffset) <= leftTolerance + 1e-9 &&
                   nextScreenX <= previousScreenX + 0.05 + 1e-9;
        }

        /// <summary>The word's visible alpha: fade in at its start, then the line/window fade.</summary>
        public static double Alpha(double now, double showAt, PatchTiming timing, double fadeInSeconds)
        {
            var span = timing.HideAt > timing.FadeStart ? timing.HideAt - timing.FadeStart : 0.01;
            return PatchTimingMath.Alpha(now, timing, span) *
                   PatchTimingMath.FadeIn(now, showAt, Math.Max(0.0, fadeInSeconds));
        }

        /// <summary>
        /// Follow one placed word over a run of frames while the eye moves. It records whether
        /// the word is alive, whether its alpha flickers after the fade-in, and whether any
        /// letter's spot changes. The word record is never edited by this trace.
        /// </summary>
        public static CalmFrameReport TraceFrames(PlacedWordRecord word, double startTime,
            double secondsPerFrame, int frames, double fadeInSeconds, Func<int, Vec3> eyeAt)
        {
            var report = new CalmFrameReport();
            if (word == null || frames <= 0 || secondsPerFrame <= 0.0)
            {
                return report;
            }

            report.Frames = frames;
            var snapshot = word.Snapshot();
            var seenVisible = false;
            var previousAlpha = 0.0;
            var fadeInEnd = word.ShowAt + Math.Max(0.0, fadeInSeconds);
            var hideAt = word.Timing.HideAt;
            for (var frame = 0; frame < frames; frame++)
            {
                var now = startTime + frame * secondsPerFrame;
                if (eyeAt != null)
                {
                    // The eye moving changes the view, not the word's recorded spot.
                    eyeAt(frame);
                }

                var alpha = Alpha(now, word.ShowAt, word.Timing, fadeInSeconds);
                var alive = hideAt <= 0.0 || now < hideAt;
                if (alive)
                {
                    report.AliveFrames++;
                }

                if (!word.SameSpot(snapshot))
                {
                    report.SpotMovedFrames++;
                }

                if (alpha > FadeVisibility)
                {
                    report.VisibleFrames++;
                    if (!seenVisible)
                    {
                        seenVisible = true;
                        if (report.FirstAlpha <= 0.0)
                        {
                            report.FirstAlpha = alpha;
                        }
                    }
                }
                else if (seenVisible && alive && now >= fadeInEnd)
                {
                    // A word that has finished fading in must not drop back to invisible
                    // until its own fade out starts.
                    if (now < word.Timing.FadeStart || word.Timing.FadeStart <= 0.0)
                    {
                        report.FlickerFrames++;
                    }
                }

                if (report.FullAlphaAt < 0.0 && alpha >= 0.999)
                {
                    report.FullAlphaAt = now;
                }

                if (frame > 0)
                {
                    var step = Math.Abs(alpha - previousAlpha);
                    if (step > report.MaxAlphaStep)
                    {
                        report.MaxAlphaStep = step;
                    }
                }

                previousAlpha = alpha;
                report.LastAlpha = alpha;
            }

            return report;
        }
    }
}
