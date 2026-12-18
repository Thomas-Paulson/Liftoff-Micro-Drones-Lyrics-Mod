using System;
using System.Collections.Generic;

namespace LiftoffLyrics.Core
{
    /// <summary>One surface the scan found, described as plain numbers so it can be tested.</summary>
    public struct PlacementCandidate
    {
        /// <summary>The collider's id, so two hits on one wall are known to be the same wall.</summary>
        public int Surface;

        /// <summary>True when the surface is a floor, which waits behind walls in the preference order.</summary>
        public bool Floor;

        /// <summary>True when the reference look ray, not the wider grid, found this candidate.</summary>
        public bool Reference;

        /// <summary>0..1: how squarely the surface faces the drone.</summary>
        public double Facing;

        /// <summary>0..1: how square the surface is to the flight line, 1 = straight across it.</summary>
        public double Squareness;

        /// <summary>0..1: 1 for a wall, 0 for a floor you look straight down on.</summary>
        public double Vertical;

        /// <summary>Metres from the drone to the surface.</summary>
        public double Distance;

        /// <summary>Metres the surface is ahead along the flight line. Negative is behind.</summary>
        public double Along;

        /// <summary>Where the block lands on screen, 0..1 from the left and from the bottom.</summary>
        public double ViewX;
        public double ViewY;

        /// <summary>0..1: the part of the block with nothing in front of it.</summary>
        public double Clear;
        public bool ClearLeft;
        public bool ClearRight;

        /// <summary>Size of the block that fits, in metres.</summary>
        public double Width;
        public double Height;

        /// <summary>Centre of the block in the world, for the overlap test.</summary>
        public double CentreX;
        public double CentreY;
        public double CentreZ;
    }

    /// <summary>Where the last line of the song went, so the next one does not fight it.</summary>
    public struct LinePlacement
    {
        public bool Valid;

        /// <summary>The lyric line that went here.</summary>
        public int Line;

        public int Surface;
        public double CentreX;
        public double CentreY;
        public double CentreZ;
        public double Width;
        public double Height;
        public double Along;
    }

    /// <summary>The numbers one preset reads by: where a line should be, and how far apart.</summary>
    public struct PlacementRules
    {
        /// <summary>The distance ahead a new line of words is aimed at, in metres.</summary>
        public double TargetDistance;

        /// <summary>The least a new line must be past the last one, in metres.</summary>
        public double LineGap;

        /// <summary>Closer than this is "at the screen edge" and the line holds instead.</summary>
        public double MinAhead;

        /// <summary>The block must sit inside this part of the view, or it holds.</summary>
        public double MaxViewX;
        public double MinViewY;
        public double MaxViewY;

        /// <summary>The least part of the block that must be clear of other objects.</summary>
        public double MinClear;

        /// <summary>Gap between two blocks on the same surface, in metres.</summary>
        public double SurfaceGap;

        public double MinDistance;
        public double MaxDistance;

        public static PlacementRules ForPreset(PresetValues preset, double minDistance, double maxDistance,
            double rowHeight)
        {
            var rules = new PlacementRules();
            rules.TargetDistance = preset.LineAhead;
            rules.LineGap = preset.LineGap;
            // A surface a metre ahead is still in front of the drone: the old 1.5 m floor
            // threw away every close wall and floor in a tight room.
            // What is in front of the drone is fair game: a wall a metre ahead counts.
            rules.MinAhead = 0.7;
            rules.MaxViewX = 0.44;
            rules.MinViewY = 0.05;
            rules.MaxViewY = 0.92;
            rules.MinClear = 0.50;
            rules.SurfaceGap = Math.Max(0.25, rowHeight * 1.2);
            rules.MinDistance = minDistance;
            rules.MaxDistance = maxDistance;
            return rules;
        }
    }

    /// <summary>A rectangle on the screen, in 0..1 viewport units from the left and the bottom.</summary>
    public struct ScreenBox
    {
        public double X0;
        public double Y0;
        public double X1;
        public double Y1;

        public bool IsEmpty
        {
            get { return X1 <= X0 || Y1 <= Y0; }
        }

        public double Width
        {
            get { return X1 - X0; }
        }

        public double Height
        {
            get { return Y1 - Y0; }
        }

        public static ScreenBox From(double centreX, double centreY, double halfWidth, double halfHeight)
        {
            var box = new ScreenBox();
            box.X0 = centreX - halfWidth;
            box.X1 = centreX + halfWidth;
            box.Y0 = centreY - halfHeight;
            box.Y1 = centreY + halfHeight;
            return box;
        }

        public static ScreenBox FromCorners(double minX, double minY, double maxX, double maxY)
        {
            var box = new ScreenBox();
            box.X0 = minX;
            box.X1 = maxX;
            box.Y0 = minY;
            box.Y1 = maxY;
            return box;
        }

        /// <summary>True when the whole box is inside the view, clear of the edge by a margin.</summary>
        public static bool Fits(ScreenBox box, double margin)
        {
            if (box.IsEmpty)
            {
                return false;
            }

            var gap = Math.Max(0.0, margin);
            return box.X0 >= gap && box.X1 <= 1.0 - gap && box.Y0 >= gap && box.Y1 <= 1.0 - gap;
        }

        /// <summary>True when two pieces would share the screen. An empty box never fights.</summary>
        public static bool Overlaps(ScreenBox a, ScreenBox b, double margin)
        {
            if (a.IsEmpty || b.IsEmpty)
            {
                return false;
            }

            var gap = Math.Max(0.0, margin);
            return a.X0 < b.X1 + gap && b.X0 < a.X1 + gap && a.Y0 < b.Y1 + gap && b.Y0 < a.Y1 + gap;
        }
    }

    public enum PlacementVerdict
    {
        Paint,
        Hold
    }

    /// <summary>What the scan decided, and why. The reason is short so it can go in the log.</summary>
    public sealed class PlacementDecision
    {
        public PlacementVerdict Verdict;
        public int Index = -1;
        public double Score;
        public string Reason = "none";

        public bool Paints
        {
            get { return Verdict == PlacementVerdict.Paint; }
        }

        public override string ToString()
        {
            return Verdict + " (" + Reason + ")";
        }
    }

    /// <summary>
    /// The choice of where a line goes. The words must land where the drone will face them:
    /// square to the flight line, clear of other objects, inside the surface, clear of the last
    /// line, and at the distance the preset aims at. When no surface passes, the line is held
    /// for a later scan instead of being shown at the edge of the screen.
    /// </summary>
    public static class PlacementChoice
    {
        /// <summary>
        /// How square a surface must face the drone: exactly the reference mod Lyrical's
        /// wall gate, -dot(n, dir) &gt; 0.20 (main.lua:2093). A floor looked along, or a wall
        /// passed at an angle, is still a surface the words can sit on.
        /// </summary>
        public const double MinFacing = 0.20;

        /// <summary>Score one candidate. Higher is better.</summary>
        public static double Score(PlacementCandidate candidate, PlacementRules rules, LinePlacement last,
            int lineNow = -1)
        {
            var score = candidate.Facing * 1.7;
            // Walls are tried before floors, and a surface in front of the camera's own look
            // ray beats a side wall the wider grid happened to catch.
            score += candidate.Floor ? -2.0 : 1.0;
            if (candidate.Reference)
            {
                score += 2.0;
            }
            score += candidate.Squareness * 1.4;
            score += Math.Max(0.0, Math.Min(1.0, candidate.Clear)) * 1.2;
            score += candidate.Vertical * 0.6;

            // The reference paints what is in front of the skater: the nearest surface that
            // faces him wins, not the one at a set distance. A far one still counts, less.
            var reach = Math.Max(1.0, rules.MaxDistance);
            score += 1.3 * Math.Max(0.0, 1.0 - candidate.Distance / reach);

            // A big surface carries a whole phrase: a gate or a wall beats a small board.
            score += 0.8 * Math.Max(0.0, Math.Min(1.0, candidate.Width / 6.0));

            // Spread: another line avoids the surface the last line used. Pieces of one line
            // sit side by side on one wall, so they do not push each other away.
            if (last.Valid && last.Line != lineNow)
            {
                score += candidate.Surface == last.Surface ? -0.30 : 0.35;
                if (candidate.Along < last.Along + rules.LineGap * 0.5)
                {
                    score -= 0.55;
                }
            }

            // Low on the screen and a little to one side reads better than dead centre in the
            // sky, but a block near the edge is cut by it: the words that go up must be whole.
            score += (0.55 - candidate.ViewY) * 0.8;
            var side = Math.Abs(candidate.ViewX - 0.5);
            score += side * 0.25;
            score -= Math.Max(0.0, side - 0.28) * 3.0;
            score -= Math.Max(0.0, candidate.ViewY - 0.82) * 2.5;
            return score;
        }

        /// <summary>True when the new block would sit on top of the last one on the same surface.</summary>
        public static bool Overlaps(PlacementCandidate candidate, LinePlacement last, double gap)
        {
            if (!last.Valid || candidate.Surface != last.Surface)
            {
                return false;
            }

            var gapX = (candidate.Width + last.Width) * 0.5 + gap;
            var gapY = (candidate.Height + last.Height) * 0.5 + gap;
            var dx = Math.Abs(candidate.CentreX - last.CentreX);
            var dz = Math.Abs(candidate.CentreZ - last.CentreZ);
            var dy = Math.Abs(candidate.CentreY - last.CentreY);

            // Two blocks on one wall fight when they are close both across and up the wall.
            var across = Math.Sqrt(dx * dx + dz * dz);
            return across < gapX && dy < gapY;
        }

        /// <summary>Pick the best candidate, or say why the line waits.</summary>
        public static PlacementDecision Choose(IList<PlacementCandidate> candidates, PlacementRules rules,
            LinePlacement last, int lineNow = -1)
        {
            var decision = new PlacementDecision { Verdict = PlacementVerdict.Hold };
            if (candidates == null || candidates.Count == 0)
            {
                decision.Reason = "no surface";
                return decision;
            }

            var best = -1;
            var bestScore = double.MinValue;
            var reason = "none";

            for (var i = 0; i < candidates.Count; i++)
            {
                var candidate = candidates[i];

                if (candidate.Along < rules.MinAhead)
                {
                    reason = "behind";
                    continue;
                }

                if (candidate.Distance < rules.MinDistance || candidate.Distance > rules.MaxDistance)
                {
                    reason = "range";
                    continue;
                }

                if (candidate.Clear < rules.MinClear)
                {
                    reason = "hidden";
                    continue;
                }

                if (candidate.ViewX < 0.5 - rules.MaxViewX || candidate.ViewX > 0.5 + rules.MaxViewX ||
                    candidate.ViewY < rules.MinViewY || candidate.ViewY > rules.MaxViewY)
                {
                    reason = "edge";
                    continue;
                }

                // A new line keeps clear of the last line. Pieces of one line share a wall:
                // the painter knows the real boxes, so it keeps them from covering each other.
                if (last.Valid && last.Line != lineNow && Overlaps(candidate, last, rules.SurfaceGap))
                {
                    reason = "collides";
                    continue;
                }

                var score = Score(candidate, rules, last, lineNow);
                if (score > bestScore)
                {
                    bestScore = score;
                    best = i;
                }
            }

            if (best >= 0)
            {
                decision.Verdict = PlacementVerdict.Paint;
                decision.Index = best;
                decision.Score = bestScore;
                decision.Reason = "painted";
                return decision;
            }

            decision.Verdict = PlacementVerdict.Hold;
            decision.Reason = reason;
            return decision;
        }
    }
}
