using System;
using System.Collections.Generic;

namespace LiftoffLyrics.Core
{
    /// <summary>
    /// A matrix board: a flat panel of small dots on a grid. The dots that sit on a letter's
    /// strokes are lit; the rest stay dark, the way a roadside sign spells a word.
    /// </summary>
    public sealed class LedBoardPlan
    {
        public double Width;
        public double Height;
        public double CellWidth;
        public double CellHeight;
        public double DotSize;
        public int Columns;
        public int Rows;
        public int Lit;

        /// <summary>Lit dot centres, in metres from the middle of the board, z = 0.</summary>
        public readonly List<Vec3> Dots = new List<Vec3>(512);

        /// <summary>Word index of each dot, so a dot can light with its word.</summary>
        public readonly List<int> DotWord = new List<int>(512);

        /// <summary>Character index of each dot, so a dot can light letter by letter.</summary>
        public readonly List<int> DotChar = new List<int>(512);
    }

    /// <summary>The board's own build numbers: plate, frame, dots and how it is fixed.</summary>
    public struct LedMounting
    {
        public double PlateDepth;
        public double FrameWidth;
        public double FrameDepth;
        public double Standoff;
        public double Margin;
        public bool Hang;

        public static LedMounting For(double capHeight, bool hang)
        {
            var height = Math.Max(0.02, capHeight);
            var mounting = new LedMounting();
            mounting.PlateDepth = Clamp(height * 0.10, 0.012, 0.060);
            mounting.FrameWidth = Clamp(height * 0.08, 0.010, 0.050);
            mounting.FrameDepth = Clamp(height * 0.06, 0.008, 0.040);
            mounting.Standoff = Clamp(height * 0.06, 0.008, 0.040);
            mounting.Margin = Clamp(height * 0.20, 0.030, 0.120);
            mounting.Hang = hang;
            return mounting;
        }

        private static double Clamp(double value, double low, double high)
        {
            return value < low ? low : (value > high ? high : value);
        }
    }

    /// <summary>The two meshes of a board: the lit dots, and the panel they sit in.</summary>
    public sealed class LedBoardGeometry
    {
        public NeonMeshData Dots;
        public NeonMeshData Board;
        public double Width;
        public double Height;
        public int Lit;

        public bool IsEmpty
        {
            get { return Dots == null || Dots.VertexCount == 0; }
        }
    }

    /// <summary>
    /// Turns a line of text into a dot grid, using the same stroke table as the neon style, so
    /// a letter looks the same in dots as it does in glass. No scrolling, no animation: the
    /// board is fixed in the world.
    /// </summary>
    public static class LedBoards
    {
        /// <summary>Dots up the cap height. Seven reads as a matrix sign at a short distance.</summary>
        public const double DotsPerCapHeight = 7.0;

        /// <summary>A dot is lit when its centre is this near a stroke, in cell widths.</summary>
        public const double StrokeReach = 0.62;

        /// <summary>The most dots one board may hold, so its mesh stays cheap.</summary>
        public const int MaxDots = 2400;

        public static LedBoardPlan Plan(NeonGlyphSet set, string text, double capHeight, double lineSpacing,
            bool dense = false)
        {
            var plan = new LedBoardPlan();
            if (set == null || string.IsNullOrEmpty(text) || capHeight <= 0.0)
            {
                return plan;
            }

            var layout = NeonTypesetter.Plan(text, set, capHeight, lineSpacing, capHeight * 0.04);
            plan.Width = Math.Max(capHeight * 0.5, layout.Width);
            plan.Height = Math.Max(capHeight, layout.Height);

            // A dense board is the bright overlay of the highlight: more dots per letter, so a
            // sung word gains segments instead of just colour.
            var perCap = dense ? DotsPerCapHeight * 1.6 : DotsPerCapHeight;
            var cell = Math.Max(0.003, capHeight / perCap);
            var columns = Math.Max(1, (int)Math.Ceiling(plan.Width / cell));
            var rows = Math.Max(1, (int)Math.Ceiling(plan.Height / cell));
            while ((long)columns * rows > MaxDots && cell < 1.0)
            {
                cell *= 1.15;
                columns = Math.Max(1, (int)Math.Ceiling(plan.Width / cell));
                rows = Math.Max(1, (int)Math.Ceiling(plan.Height / cell));
            }

            plan.Columns = columns;
            plan.Rows = rows;
            plan.CellWidth = plan.Width / columns;
            plan.CellHeight = plan.Height / rows;
            plan.DotSize = Math.Min(plan.CellWidth, plan.CellHeight) * 0.56;

            var reach = Math.Min(plan.CellWidth, plan.CellHeight) * StrokeReach;

            for (var row = 0; row < rows; row++)
            {
                for (var column = 0; column < columns; column++)
                {
                    var x = (column + 0.5) * plan.CellWidth;
                    var y = (row + 0.5) * plan.CellHeight;
                    NeonGlyphPlacement glyph;
                    if (!GlyphAt(layout, set, x, y, reach, out glyph))
                    {
                        continue;
                    }

                    plan.Dots.Add(new Vec3(x - plan.Width * 0.5, y - plan.Height * 0.5, 0.0));
                    plan.DotWord.Add(glyph.Word);
                    plan.DotChar.Add(glyph.Char);
                    plan.Lit++;
                }
            }

            return plan;
        }

        /// <summary>True when the point sits on a stroke of any letter in the line.</summary>
        public static bool Lit(NeonSignPlan layout, NeonGlyphSet set, double x, double y, double reach)
        {
            return WordAt(layout, set, x, y, reach) >= 0;
        }

        /// <summary>The word whose stroke the point sits on, or -1 for none.</summary>
        public static int WordAt(NeonSignPlan layout, NeonGlyphSet set, double x, double y, double reach)
        {
            NeonGlyphPlacement glyph;
            return GlyphAt(layout, set, x, y, reach, out glyph) ? glyph.Word : -1;
        }

        /// <summary>The letter whose stroke the point sits on, for the per-letter highlight.</summary>
        public static bool GlyphAt(NeonSignPlan layout, NeonGlyphSet set, double x, double y, double reach,
            out NeonGlyphPlacement glyph)
        {
            glyph = default(NeonGlyphPlacement);
            for (var g = 0; g < layout.Glyphs.Count; g++)
            {
                var placement = layout.Glyphs[g];
                NeonGlyph letter;
                if (!set.TryGet(placement.Code, out letter))
                {
                    continue;
                }

                // Glyph space: origin at the letter's baseline, cap height = 1.
                var localX = (x - placement.X) / layout.CapHeight;
                var localY = (y - placement.Y) / layout.CapHeight;
                if (localX < -0.1 || localX > letter.Width + 0.1 || localY < -0.1 || localY > 1.1)
                {
                    continue;
                }

                var limit = reach / layout.CapHeight;
                for (var s = 0; s < letter.Strokes.Length; s++)
                {
                    var points = letter.Strokes[s].Points;
                    for (var i = 1; i < points.Length; i++)
                    {
                        if (DistanceToSegment(localX, localY, points[i - 1], points[i]) <= limit)
                        {
                            glyph = placement;
                            return true;
                        }
                    }
                }
            }

            return false;
        }

        private static bool Lit(NeonGlyphSet set, NeonSignPlan layout, double x, double y, double reach)
        {
            return Lit(layout, set, x, y, reach);
        }

        private static double DistanceToSegment(double x, double y, Vec3 from, Vec3 to)
        {
            var dx = to.X - from.X;
            var dy = to.Y - from.Y;
            var length = dx * dx + dy * dy;
            if (length < 1e-12)
            {
                var ex = x - from.X;
                var ey = y - from.Y;
                return Math.Sqrt(ex * ex + ey * ey);
            }

            var t = ((x - from.X) * dx + (y - from.Y) * dy) / length;
            t = t < 0.0 ? 0.0 : (t > 1.0 ? 1.0 : t);
            var px = x - (from.X + dx * t);
            var py = y - (from.Y + dy * t);
            return Math.Sqrt(px * px + py * py);
        }

        /// <summary>Dots at the front, the panel, its frame, and the bracket or bar that holds it.</summary>
        public static LedBoardGeometry Build(LedBoardPlan plan, LedMounting mounting, bool hang,
            int maxWords = int.MaxValue, int maxChars = int.MaxValue)
        {
            var geometry = new LedBoardGeometry();
            if (plan == null || plan.Dots.Count == 0)
            {
                return geometry;
            }

            geometry.Width = plan.Width;
            geometry.Height = plan.Height;
            geometry.Lit = plan.Lit;

            var right = new Vec3(1, 0, 0);
            var up = new Vec3(0, 1, 0);
            var forward = new Vec3(0, 0, 1);

            var dots = new NeonMeshBuilder();
            dots.Reserve(plan.Dots.Count * 4, plan.Dots.Count * 2);
            var halfDot = plan.DotSize * 0.5;
            var z = -mounting.Standoff;
            var face = new Vec3(0, 0, -1);
            var lit = 0;
            for (var i = 0; i < plan.Dots.Count; i++)
            {
                if ((i < plan.DotWord.Count && plan.DotWord[i] >= maxWords) ||
                    (i < plan.DotChar.Count && plan.DotChar[i] >= maxChars))
                {
                    continue;
                }

                var dot = plan.Dots[i];
                dots.AddQuad(new Vec3(dot.X, dot.Y, z), face, up, halfDot, halfDot);
                lit++;
            }

            geometry.Lit = lit;

            var board = new NeonMeshBuilder();
            var halfWidth = plan.Width * 0.5 + mounting.FrameWidth;
            var halfHeight = plan.Height * 0.5 + mounting.FrameWidth;
            var depth = Math.Max(0.008, mounting.PlateDepth);

            // The panel the dots sit in, then a raised frame around it.
            board.AddBox(new Vec3(0, 0, depth * 0.5), right, up, forward, halfWidth, halfHeight, depth * 0.5);
            var frameZ = -mounting.FrameDepth * 0.5;
            var frameTube = mounting.FrameWidth * 0.5;
            board.AddBox(new Vec3(0, halfHeight + frameTube * 0.5, frameZ), right, up, forward,
                halfWidth + frameTube, frameTube, mounting.FrameDepth * 0.5);
            board.AddBox(new Vec3(0, -halfHeight - frameTube * 0.5, frameZ), right, up, forward,
                halfWidth + frameTube, frameTube, mounting.FrameDepth * 0.5);
            board.AddBox(new Vec3(halfWidth + frameTube * 0.5, 0, frameZ), right, up, forward,
                frameTube, halfHeight, mounting.FrameDepth * 0.5);
            board.AddBox(new Vec3(-halfWidth - frameTube * 0.5, 0, frameZ), right, up, forward,
                frameTube, halfHeight, mounting.FrameDepth * 0.5);

            if (hang)
            {
                // A bar across the top with two short drops, like the gate signs.
                var barY = halfHeight + mounting.FrameWidth * 1.6;
                board.AddBox(new Vec3(0, barY, 0.01), right, up, forward, halfWidth + frameTube,
                    mounting.FrameWidth * 0.35, mounting.FrameWidth * 0.35);
                board.AddBox(new Vec3(-halfWidth * 0.6, barY - halfHeight * 0.5, 0.01), right, up, forward,
                    mounting.FrameWidth * 0.25, halfHeight * 0.5, mounting.FrameWidth * 0.25);
                board.AddBox(new Vec3(halfWidth * 0.6, barY - halfHeight * 0.5, 0.01), right, up, forward,
                    mounting.FrameWidth * 0.25, halfHeight * 0.5, mounting.FrameWidth * 0.25);
            }
            else
            {
                // Two wall brackets, one above the other, on the back of the panel.
                var bracketDepth = Math.Max(0.02, mounting.Standoff + depth);
                for (var i = 0; i < 2; i++)
                {
                    var y = i == 0 ? halfHeight * 0.55 : -halfHeight * 0.55;
                    board.AddBox(new Vec3(0, y, bracketDepth * 0.5), right, up, forward,
                        halfWidth * 0.22, mounting.FrameWidth * 0.4, bracketDepth * 0.5);
                }
            }

            geometry.Dots = dots.Build();
            geometry.Board = board.Build();
            return geometry;
        }
    }
}
