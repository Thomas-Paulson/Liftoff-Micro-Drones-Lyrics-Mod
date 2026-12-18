using System;
using System.Collections.Generic;
using System.Globalization;

namespace LiftoffLyrics.Core
{
    /// <summary>One placed word as the F9 overlay reads it.</summary>
    public struct PlacementDebugWord
    {
        public string Text;
        public string SurfaceType;
        public Vec3 Spot;
        public double Score;
        public bool HasRunnerUp;
        public double RunnerUpScore;
        public double Clear;
    }

    /// <summary>The nearest word to the view centre, with the numbers the F9 overlay shows.</summary>
    public sealed class PlacementDebugPick
    {
        public string Text = string.Empty;
        public string SurfaceType = string.Empty;
        public Vec3 Spot;
        public double Score;
        public bool HasRunnerUp;
        public double RunnerUpScore;
        public double Clear;
    }

    /// <summary>
    /// Picks the placed word nearest the view and formats its placement numbers for the
    /// in-game F9 overlay. It is only called while the overlay is on.
    /// </summary>
    public static class PlacementDebug
    {
        public const string ToggleKey = "F9";

        public static PlacementDebugPick PickNearest(Vec3 eye, Vec3 forward, IList<PlacementDebugWord> words)
        {
            if (words == null || words.Count == 0)
            {
                return null;
            }

            var f = Vec3.Normalize(forward);
            var best = -1;
            var bestDot = double.NegativeInfinity;
            var bestDistance = double.MaxValue;
            for (var i = 0; i < words.Count; i++)
            {
                var to = words[i].Spot - eye;
                var distance = to.Length;
                if (distance < 0.01)
                {
                    distance = 0.01;
                }

                var dot = Vec3.Dot(to * (1.0 / distance), f);
                if (dot > bestDot + 1e-9 ||
                    (Math.Abs(dot - bestDot) <= 1e-9 && distance < bestDistance))
                {
                    best = i;
                    bestDot = dot;
                    bestDistance = distance;
                }
            }

            if (best < 0)
            {
                return null;
            }

            var word = words[best];
            return new PlacementDebugPick
            {
                Text = word.Text ?? string.Empty,
                SurfaceType = string.IsNullOrEmpty(word.SurfaceType) ? "surface" : word.SurfaceType,
                Spot = word.Spot,
                Score = word.Score,
                HasRunnerUp = word.HasRunnerUp,
                RunnerUpScore = word.RunnerUpScore,
                Clear = word.Clear
            };
        }

        public static string[] Lines(PlacementDebugPick pick)
        {
            if (pick == null)
            {
                return new[] { "Placement debug (F9): no word placed yet" };
            }

            var inv = CultureInfo.InvariantCulture;
            var runner = pick.HasRunnerUp
                ? pick.RunnerUpScore.ToString("0.000", inv)
                : "none";
            return new[]
            {
                "Placement debug (F9): " + pick.Text + " on " + pick.SurfaceType,
                "Spot score: " + pick.Score.ToString("0.000", inv) + "   Runner-up: " + runner,
                "Clear: " + (pick.Clear * 100.0).ToString("0", inv) + "%   Height: " +
                pick.Spot.Y.ToString("0.00", inv) + " m",
                "Spot: (" + pick.Spot.X.ToString("0.00", inv) + ", " +
                pick.Spot.Y.ToString("0.00", inv) + ", " +
                pick.Spot.Z.ToString("0.00", inv) + ")"
            };
        }
    }
}
