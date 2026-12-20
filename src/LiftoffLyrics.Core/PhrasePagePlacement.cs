using System;
using System.Collections.Generic;

namespace LiftoffLyrics.Core
{
    /// <summary>How the next phrase follows the previous phrase on its lyric page.</summary>
    public enum PageFollowMode
    {
        None,
        Row,
        NewColumn
    }

    /// <summary>
    /// 1.84.0: one placed phrase as the top line of a lyric page on one surface.
    /// The next phrase goes one row below at the same left edge with the same cap
    /// size while this phrase is still in view. The row pitch keeps the 0.5 m gap.
    /// 1.85.0: the anchor is used only while the previous phrase is still in view
    /// and within the 15 m / 60 deg limit, and the next row stays in the readable
    /// band around the player's eye level.
    /// </summary>
    public sealed class PhrasePageAnchor
    {
        public bool Valid;
        public int SurfaceId;
        public SurfaceHitData Template;
        public Vec3 Left;
        public Vec3 Right;
        public Vec3 Up;
        public Vec3 Normal;
        public Vec3 Lift;
        public double Width;
        public double CapHeight;
        public double RowHeight;
        public double Pitch;
        public double Radius;

        /// <summary>Centre of the previous phrase row on the surface.</summary>
        public Vec3 Centre
        {
            get { return Left + Right * (Width * 0.5); }
        }

        /// <summary>Centre of a next row at a left offset from the previous row's left edge.</summary>
        public Vec3 PointFor(double leftOffset, double phraseWidth, int row)
        {
            return PointAt(leftOffset, phraseWidth, row);
        }

        /// <summary>Centre at a fractional row offset; used for a new column top row near eye level.</summary>
        public Vec3 PointAt(double leftOffset, double phraseWidth, double rowOffset)
        {
            return Left + Right * (leftOffset + phraseWidth * 0.5) - Up * (rowOffset * Pitch);
        }
    }

    /// <summary>
    /// 1.84.0 phrase page rules. While the previous phrase is still in view, the next
    /// phrase is placed near it on the same surface: one row below, same left edge and
    /// same cap size when the surface fits it. If that row does not fit, the nearest
    /// free spot close to the previous phrase is tried. Otherwise no wall spot is
    /// offered, so the painter uses the centre-first air panel. When the previous
    /// phrase is out of view the painter sends no anchor, and the 1.83.0 fresh scan
    /// at the view centre runs.
    ///
    /// 1.85.0 moving rule: the anchor is ignored when the previous phrase is outside
    /// the 15 m / 60 deg limit or in the face cone after a move. Every follow-on row
    /// must sit inside the readable band around the player's eye level. If the next
    /// row would fall below that band, a new column starts on the same wall at its top
    /// row near the view centre. If no wall spot fits, the centre-first air panel is
    /// used. Rows never stack below the band.
    /// </summary>
    public static class PhrasePagePlacement
    {
        /// <summary>A fallback spot must stay this close to the previous phrase to count as near it.</summary>
        public const double FollowRadiusMetres = 4.0;

        /// <summary>1.85.0: readable band above and below the player's eye level, in metres.</summary>
        public const double ReadableBandMetres = 1.5;

        /// <summary>Priority for the ideal row below at the same left edge.</summary>
        public const int IdealPriority = 1000;

        /// <summary>Priority at or above this value marks a planned page follow-on spot.</summary>
        public const int PagePriorityMin = 100;

        /// <summary>Priority at or above this value marks a new-column top-row spot.</summary>
        public const int NewColumnPriorityMin = 300;

        /// <summary>Row pitch: the row box plus the 0.5 m gap, never less than the row height.</summary>
        public static double RowPitch(double capHeight, double rowHeight)
        {
            var box = Math.Max(rowHeight, capHeight * 1.25);
            return box + SurfaceGuard.BetweenWordsGapMetres;
        }

        /// <summary>Build the page anchor from a placed phrase hit. SurfacePoint must be the row centre.</summary>
        public static PhrasePageAnchor AnchorFor(SurfaceHitData hit, double width)
        {
            var anchor = new PhrasePageAnchor();
            if (width <= 0.001 || hit.CapHeight <= 0.0001 || hit.ColliderId == 0)
            {
                return anchor;
            }

            var right = Vec3.Normalize(hit.Right);
            var up = Vec3.Normalize(hit.Up);
            var normal = Vec3.Normalize(hit.Normal);
            if (right.SqrLength < 0.5 || up.SqrLength < 0.5 || normal.SqrLength < 0.5)
            {
                return anchor;
            }

            anchor.Valid = true;
            anchor.SurfaceId = hit.ColliderId;
            anchor.Template = hit;
            anchor.Template.CapHeight = hit.CapHeight;
            anchor.Template.RowHeight = hit.RowHeight;
            anchor.Right = right;
            anchor.Up = up;
            anchor.Normal = normal;
            anchor.Left = hit.SurfacePoint - right * (width * 0.5);
            anchor.Width = width;
            anchor.CapHeight = hit.CapHeight;
            anchor.RowHeight = hit.RowHeight;
            anchor.Pitch = RowPitch(hit.CapHeight, hit.RowHeight);
            anchor.Radius = Math.Max(FollowRadiusMetres, width * 2.0);
            anchor.Lift = hit.Point - hit.SurfacePoint;
            return anchor;
        }

        /// <summary>True when any part of the box is inside the view right now.</summary>
        public static bool IsOnScreen(ScreenBox box)
        {
            return !box.IsEmpty && box.X1 > 0.0 && box.X0 < 1.0 && box.Y1 > 0.0 && box.Y0 < 1.0;
        }

        /// <summary>
        /// 1.85.0: true when the previous phrase is still inside the 15 m / 60 deg local
        /// limit and not in the face cone after the player moves or turns.
        /// </summary>
        public static bool AnchorInReach(ScanView cam, PhrasePageAnchor anchor)
        {
            if (anchor == null || !anchor.Valid)
            {
                return false;
            }

            if (!LocalPlacement.WithinReach(cam, anchor.Centre, 0.0))
            {
                return false;
            }

            return !SurfaceGuard.InFace(cam.Position, cam.Forward, anchor.Centre);
        }

        /// <summary>True when the full row box sits inside the readable band around eye level.</summary>
        public static bool InReadableBand(ScanView cam, Vec3 point, double capHeight, double rowHeight)
        {
            var half = Math.Max(rowHeight, capHeight * 1.25) * 0.5;
            var eyeY = cam.Position.Y;
            return point.Y - half >= eyeY - ReadableBandMetres - 1e-6 &&
                   point.Y + half <= eyeY + ReadableBandMetres + 1e-6;
        }

        /// <summary>True when the row box is below the readable band around eye level.</summary>
        public static bool BelowReadableBand(ScanView cam, Vec3 point, double capHeight, double rowHeight)
        {
            var half = Math.Max(rowHeight, capHeight * 1.25) * 0.5;
            return point.Y - half < cam.Position.Y - ReadableBandMetres - 1e-6;
        }

        /// <summary>
        /// 1.85.0: decide how the next phrase follows the previous one. None means start
        /// fresh at the view centre. Row means one row below on the same wall. NewColumn
        /// means the next row would fall below the readable band, so start a new column
        /// on the same wall at its top row near the view centre.
        /// </summary>
        public static PageFollowMode FollowMode(ScanView cam, PhrasePageAnchor anchor)
        {
            if (!AnchorInReach(cam, anchor))
            {
                return PageFollowMode.None;
            }

            var rowBelow = anchor.PointAt(0.0, anchor.Width, 1.0);
            if (BelowReadableBand(cam, rowBelow, anchor.CapHeight, anchor.RowHeight))
            {
                return PageFollowMode.NewColumn;
            }

            return InReadableBand(cam, rowBelow, anchor.CapHeight, anchor.RowHeight)
                ? PageFollowMode.Row
                : PageFollowMode.None;
        }

        /// <summary>Add the planned row below and nearby fallback spots for the page anchor.</summary>
        public static void AddSpots(List<SurfaceHitData> spots, ScanView cam, WordQuery word,
            PlacementRules rules)
        {
            if (spots == null || word == null || word.PageAnchor == null ||
                !word.PageAnchor.Valid || word.Measure == null)
            {
                return;
            }

            var anchor = word.PageAnchor;
            var mode = FollowMode(cam, anchor);
            if (mode == PageFollowMode.None)
            {
                return;
            }

            var baseHeight = word.BaseWordHeight > 0.0001 ? word.BaseWordHeight : LetterHeight.Reference;
            var scale = anchor.CapHeight / baseHeight;
            var phraseWidth = new ScaledWordMeasure(word.Measure, scale).Measure(word.Word);
            if (phraseWidth <= 0.001 || double.IsNaN(phraseWidth))
            {
                return;
            }

            if (mode == PageFollowMode.NewColumn)
            {
                AddNewColumnSpots(spots, cam, anchor, phraseWidth, rules, word);
                return;
            }

            // First choice: one row below, same left edge.
            AddSpot(spots, cam, anchor, 0.0, phraseWidth, 1, IdealPriority, rules, word);

            // Nearby fallback spots, nearest to the previous phrase first. The next row
            // can fail because it is wider than the space to the right, because it reaches
            // a wall edge, or because an old word still blocks it. Every spot is filtered
            // to the readable band, so rows never stack below it.
            var offsets = new List<SpotOffset>();
            AddOffset(offsets, 0.0, 2, anchor.Width, phraseWidth, anchor.Pitch, capHeight: anchor.CapHeight, rowHeight: anchor.RowHeight);
            AddOffset(offsets, -0.25 * phraseWidth, 1, anchor.Width, phraseWidth, anchor.Pitch, anchor.CapHeight, anchor.RowHeight);
            AddOffset(offsets, 0.25 * phraseWidth, 1, anchor.Width, phraseWidth, anchor.Pitch, anchor.CapHeight, anchor.RowHeight);
            AddOffset(offsets, -0.5 * phraseWidth, 1, anchor.Width, phraseWidth, anchor.Pitch, anchor.CapHeight, anchor.RowHeight);
            AddOffset(offsets, 0.5 * phraseWidth, 1, anchor.Width, phraseWidth, anchor.Pitch, anchor.CapHeight, anchor.RowHeight);
            AddOffset(offsets, -(phraseWidth - anchor.Width), 1, anchor.Width, phraseWidth, anchor.Pitch, anchor.CapHeight, anchor.RowHeight);
            AddOffset(offsets, anchor.Width + SurfaceGuard.BetweenWordsGapMetres, 0, anchor.Width, phraseWidth, anchor.Pitch, anchor.CapHeight, anchor.RowHeight);
            AddOffset(offsets, -phraseWidth - SurfaceGuard.BetweenWordsGapMetres, 0, anchor.Width, phraseWidth, anchor.Pitch, anchor.CapHeight, anchor.RowHeight);
            AddOffset(offsets, 0.0, -1, anchor.Width, phraseWidth, anchor.Pitch, anchor.CapHeight, anchor.RowHeight);
            AddOffset(offsets, -0.25 * phraseWidth, -1, anchor.Width, phraseWidth, anchor.Pitch, anchor.CapHeight, anchor.RowHeight);
            AddOffset(offsets, 0.25 * phraseWidth, -1, anchor.Width, phraseWidth, anchor.Pitch, anchor.CapHeight, anchor.RowHeight);
            AddOffset(offsets, -0.5 * phraseWidth, -1, anchor.Width, phraseWidth, anchor.Pitch, anchor.CapHeight, anchor.RowHeight);
            AddOffset(offsets, 0.5 * phraseWidth, -1, anchor.Width, phraseWidth, anchor.Pitch, anchor.CapHeight, anchor.RowHeight);
            offsets.Sort(delegate(SpotOffset a, SpotOffset b)
            {
                var byDistance = a.Distance.CompareTo(b.Distance);
                if (byDistance != 0)
                {
                    return byDistance;
                }

                var belowA = a.Row > 0 ? 0 : 1;
                var belowB = b.Row > 0 ? 0 : 1;
                if (belowA != belowB)
                {
                    return belowA.CompareTo(belowB);
                }

                var byRow = b.Row.CompareTo(a.Row);
                if (byRow != 0)
                {
                    return byRow;
                }

                return Math.Abs(a.LeftOffset).CompareTo(Math.Abs(b.LeftOffset));
            });

            var rank = 0;
            for (var i = 0; i < offsets.Count; i++)
            {
                if (offsets[i].Distance <= 1e-6)
                {
                    continue;
                }

                var priority = PagePriorityMin + 80 - Math.Min(80, rank);
                AddSpot(spots, cam, anchor, offsets[i].LeftOffset, phraseWidth, offsets[i].Row, priority, rules,
                    word);
                rank++;
            }
        }

        /// <summary>
        /// 1.85.0: start a new column on the same wall at its top row near the view centre.
        /// The top row stays at the previous top row when that row is in the readable band;
        /// otherwise it moves to the view-centre height clamped into the band.
        /// </summary>
        private static void AddNewColumnSpots(List<SurfaceHitData> spots, ScanView cam,
            PhrasePageAnchor anchor, double phraseWidth, PlacementRules rules, WordQuery word)
        {
            var half = Math.Max(anchor.RowHeight, anchor.CapHeight * 1.25) * 0.5;
            var eyeY = cam.Position.Y;
            var minY = eyeY - ReadableBandMetres + half;
            var maxY = eyeY + ReadableBandMetres - half;
            if (minY > maxY)
            {
                minY = eyeY;
                maxY = eyeY;
            }

            var gap = SurfaceGuard.BetweenWordsGapMetres;
            var viewLeft = anchor.Width + gap;
            var viewHitY = anchor.Centre.Y;
            var denom = Vec3.Dot(cam.Forward, anchor.Normal);
            if (Math.Abs(denom) > 1e-4)
            {
                var t = Vec3.Dot(anchor.Centre - cam.Position, anchor.Normal) / denom;
                if (t > 0.05)
                {
                    var hit = cam.Position + cam.Forward * t;
                    var local = hit - anchor.Left;
                    var xView = Vec3.Dot(local, anchor.Right);
                    viewLeft = xView - phraseWidth * 0.5;
                    viewHitY = hit.Y;
                }
            }

            var topY = anchor.Centre.Y;
            if (!InReadableBand(cam, anchor.Centre, anchor.CapHeight, anchor.RowHeight))
            {
                topY = viewHitY;
            }

            if (topY < minY)
            {
                topY = minY;
            }

            if (topY > maxY)
            {
                topY = maxY;
            }

            var upY = anchor.Up.Y;
            if (Math.Abs(upY) < 0.1)
            {
                upY = 1.0;
            }

            var rowOffset = (anchor.Centre.Y - topY) / (upY * anchor.Pitch);
            var offsets = new List<double>();
            AddColumnOffset(offsets, viewLeft);
            AddColumnOffset(offsets, anchor.Width + gap);
            AddColumnOffset(offsets, -gap - phraseWidth);
            AddColumnOffset(offsets, viewLeft + anchor.Width + gap);
            AddColumnOffset(offsets, viewLeft - anchor.Width - gap);
            offsets.Sort(delegate(double a, double b)
            {
                return Math.Abs(a - viewLeft).CompareTo(Math.Abs(b - viewLeft));
            });

            var rank = 0;
            for (var i = 0; i < offsets.Count; i++)
            {
                var priority = NewColumnPriorityMin + 80 - Math.Min(80, rank);
                AddSpotAt(spots, cam, anchor, offsets[i], phraseWidth, rowOffset, priority, rules, word);
                rank++;
            }
        }

        private static void AddColumnOffset(List<double> offsets, double leftOffset)
        {
            for (var i = 0; i < offsets.Count; i++)
            {
                if (Math.Abs(offsets[i] - leftOffset) < 1e-4)
                {
                    return;
                }
            }

            offsets.Add(leftOffset);
        }

        private struct SpotOffset
        {
            public double LeftOffset;
            public int Row;
            public double Distance;
        }

        private static void AddOffset(List<SpotOffset> offsets, double leftOffset, int row,
            double previousWidth, double phraseWidth, double pitch, double capHeight, double rowHeight)
        {
            if (row == 1 && Math.Abs(leftOffset) < 1e-6)
            {
                return;
            }

            var half = Math.Max(rowHeight, capHeight * 1.25) * 0.5;
            var dy = RowGap(-half, half, -row * pitch - half, -row * pitch + half);
            var dx = RowGap(0.0, previousWidth, leftOffset, leftOffset + phraseWidth);
            var distance = Math.Sqrt(dx * dx + dy * dy);
            for (var i = 0; i < offsets.Count; i++)
            {
                if (Math.Abs(offsets[i].LeftOffset - leftOffset) < 1e-4 && offsets[i].Row == row)
                {
                    return;
                }
            }

            offsets.Add(new SpotOffset { LeftOffset = leftOffset, Row = row, Distance = distance });
        }

        private static double RowGap(double a0, double a1, double b0, double b1)
        {
            if (a1 < b0)
            {
                return b0 - a1;
            }

            if (b1 < a0)
            {
                return a0 - b1;
            }

            return 0.0;
        }

        private static void AddSpot(List<SurfaceHitData> spots, ScanView cam, PhrasePageAnchor anchor,
            double leftOffset, double phraseWidth, int row, int priority, PlacementRules rules,
            WordQuery word)
        {
            AddSpotAt(spots, cam, anchor, leftOffset, phraseWidth, row, priority, rules, word);
        }

        private static void AddSpotAt(List<SurfaceHitData> spots, ScanView cam, PhrasePageAnchor anchor,
            double leftOffset, double phraseWidth, double rowOffset, int priority, PlacementRules rules,
            WordQuery word)
        {
            var desired = anchor.PointAt(leftOffset, phraseWidth, rowOffset);
            if (!InReadableBand(cam, desired, anchor.CapHeight, anchor.RowHeight))
            {
                return;
            }

            if (word != null && word.HasLineOrigin)
            {
                var lineRadius = Math.Max(word.LineAreaRadius, anchor.CapHeight * 8.0);
                if (!CalmPlacement.WithinLineArea(word.LineOrigin, desired, lineRadius))
                {
                    return;
                }
            }

            var rel = desired - cam.Position;
            var distance = rel.Length;
            var along = Vec3.Dot(rel, cam.Forward);
            if (distance < rules.MinDistance || distance > rules.MaxDistance || along < rules.MinAhead)
            {
                return;
            }

            for (var k = 0; k < spots.Count; k++)
            {
                if (spots[k].ColliderId == anchor.SurfaceId &&
                    (spots[k].SurfacePoint - desired).Length < 0.05 && spots[k].AnchorPriority > 0)
                {
                    return;
                }
            }

            var spot = anchor.Template;
            spot.SurfacePoint = desired;
            spot.Point = desired + anchor.Lift;
            spot.Normal = anchor.Normal;
            spot.Right = anchor.Right;
            spot.Up = anchor.Up;
            spot.Away = anchor.Normal * -1.0;
            spot.ColliderId = anchor.SurfaceId;
            spot.Distance = distance;
            spot.Along = along;
            var toCam = Vec3.Normalize(cam.Position - desired);
            spot.Facing = Vec3.Dot(anchor.Normal, toCam);
            // 1.84.0: the follow-on row keeps the previous cap size and row height.
            spot.CapHeight = anchor.CapHeight;
            spot.RowHeight = anchor.RowHeight;
            spot.AnchorPreferred = true;
            spot.AnchorPriority = priority;
            spot.WordValid = false;
            spot.Clear = 0.0;
            spots.Add(spot);
        }

        /// <summary>
        /// Sort valid word spots for a page follow-on. A planned follow-on spot wins. If
        /// none is valid, keep only spots close to the previous phrase and try the nearest
        /// first. If no wall spot is close, leave the list empty so the air panel is used.
        /// 1.85.0: when the next row would fall below the readable band, only new-column
        /// spots on the same wall are kept. When the anchor is out of reach or out of view,
        /// the list is left alone so the fresh view-centre scan runs.
        /// </summary>
        public static void SortFollowOn(List<WordCandidate> candidates, ScanView cam,
            PhrasePageAnchor anchor)
        {
            if (candidates == null || candidates.Count <= 1 || anchor == null || !anchor.Valid)
            {
                return;
            }

            var mode = FollowMode(cam, anchor);
            if (mode == PageFollowMode.None)
            {
                return;
            }

            if (mode == PageFollowMode.NewColumn)
            {
                for (var i = candidates.Count - 1; i >= 0; i--)
                {
                    if (candidates[i].Hit.AnchorPriority < NewColumnPriorityMin)
                    {
                        candidates.RemoveAt(i);
                    }
                }

                candidates.Sort(delegate(WordCandidate a, WordCandidate b)
                {
                    var byPriority = b.Hit.AnchorPriority.CompareTo(a.Hit.AnchorPriority);
                    if (byPriority != 0)
                    {
                        return byPriority;
                    }

                    return CompareNear(cam, anchor, a, b);
                });
                return;
            }

            var hasPage = false;
            for (var i = 0; i < candidates.Count; i++)
            {
                if (candidates[i].Hit.AnchorPriority >= PagePriorityMin)
                {
                    hasPage = true;
                    break;
                }
            }

            if (hasPage)
            {
                candidates.Sort(delegate(WordCandidate a, WordCandidate b)
                {
                    var pa = a.Hit.AnchorPriority >= PagePriorityMin ? a.Hit.AnchorPriority : -1;
                    var pb = b.Hit.AnchorPriority >= PagePriorityMin ? b.Hit.AnchorPriority : -1;
                    if (pa != pb)
                    {
                        return pb.CompareTo(pa);
                    }

                    return CompareNear(cam, anchor, a, b);
                });
                return;
            }

            for (var i = candidates.Count - 1; i >= 0; i--)
            {
                var hit = candidates[i].Hit;
                if (AnchorDistance(anchor, hit.SurfacePoint) > anchor.Radius + 1e-6 ||
                    !InReadableBand(cam, hit.SurfacePoint, hit.CapHeight, hit.RowHeight))
                {
                    candidates.RemoveAt(i);
                }
            }

            candidates.Sort(delegate(WordCandidate a, WordCandidate b)
            {
                return CompareNear(cam, anchor, a, b);
            });
        }

        private static int CompareNear(ScanView cam, PhrasePageAnchor anchor, WordCandidate a,
            WordCandidate b)
        {
            var da = AnchorDistance(anchor, a.Hit.SurfacePoint);
            var db = AnchorDistance(anchor, b.Hit.SurfacePoint);
            if (Math.Abs(da - db) > 1e-4)
            {
                return da.CompareTo(db);
            }

            var sameA = a.Hit.ColliderId == anchor.SurfaceId ? 0 : 1;
            var sameB = b.Hit.ColliderId == anchor.SurfaceId ? 0 : 1;
            if (sameA != sameB)
            {
                return sameA.CompareTo(sameB);
            }

            var angleA = LocalPlacement.ViewAngle(cam, a.Hit.Point);
            var angleB = LocalPlacement.ViewAngle(cam, b.Hit.Point);
            if (Math.Abs(angleA - angleB) > 1e-6)
            {
                return angleA.CompareTo(angleB);
            }

            return b.Score.CompareTo(a.Score);
        }

        private static double AnchorDistance(PhrasePageAnchor anchor, Vec3 point)
        {
            return (point - anchor.Centre).Length;
        }
    }
}
