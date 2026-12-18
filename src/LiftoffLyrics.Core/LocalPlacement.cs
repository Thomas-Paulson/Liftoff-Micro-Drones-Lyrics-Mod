using System;
using System.Collections.Generic;

namespace LiftoffLyrics.Core
{
    /// <summary>
    /// 1.81.0 local placement rules. A word is picked from nearby surfaces in view, in
    /// front of the player, within 15 m, and nearest the centre of the view. A spot is
    /// held while its word is alive or fading, and is free again after the fade ends.
    /// </summary>
    public static class LocalPlacement
    {
        /// <summary>Local reach: the same 15 m maximum as calm placement.</summary>
        public const double MaxDistanceMetres = CalmPlacement.MaxWordDistance;

        /// <summary>No word is placed more than 60 degrees off the view direction.</summary>
        public const double MaxViewAngleDegrees = LineSpotRules.MaxViewAngleDegrees;

        /// <summary>Most sample hits kept from the view scan; nearby surfaces in view win.</summary>
        public const int MaxNearbySurfaces = 5;

        /// <summary>Most sample hits kept on one collider, so other nearby surfaces stay in play.</summary>
        public const int MaxSamplesPerSurface = 2;

        /// <summary>A live or fading word blocks any spot within this radius.</summary>
        public const double SpotRadiusMetres = 1.2;

        /// <summary>1.83.0: two surfaces within 10 percent or 0.5 m count as about the same distance.</summary>
        public const double SameDistanceShare = 0.10;
        public const double SameDistanceMinMetres = 0.5;

        /// <summary>Clamp a configured maximum distance to the local reach.</summary>
        public static double Reach(double configuredMax)
        {
            if (double.IsNaN(configuredMax) || configuredMax <= 0.0)
            {
                return MaxDistanceMetres;
            }

            return Math.Min(configuredMax, MaxDistanceMetres);
        }

        /// <summary>Copy placement rules with the maximum distance clamped to the local reach.</summary>
        public static PlacementRules Reach(PlacementRules rules)
        {
            var local = rules;
            local.MaxDistance = Reach(rules.MaxDistance);
            if (local.MaxDistance < local.MinDistance)
            {
                local.MaxDistance = local.MinDistance;
            }

            return local;
        }

        /// <summary>Angle of a spot from the centre of the view, in degrees.</summary>
        public static double ViewAngle(ScanView cam, Vec3 point)
        {
            return LineSpotRules.AngleDegrees(cam.Position, cam.Forward, point);
        }

        /// <summary>True when the point is in front of the player within the local view angle.</summary>
        public static bool InLocalView(ScanView cam, Vec3 point)
        {
            if (LineSpotRules.Behind(cam.Position, cam.Forward, point))
            {
                return false;
            }

            return !LineSpotRules.OffView(cam.Position, cam.Forward, point, MaxViewAngleDegrees);
        }

        /// <summary>True when a point is within the local distance and view limits.</summary>
        public static bool WithinReach(ScanView cam, Vec3 point, double minDistance)
        {
            var distance = (point - cam.Position).Length;
            var near = minDistance > 0.0 ? minDistance : 0.0;
            return distance >= near && distance <= MaxDistanceMetres && InLocalView(cam, point);
        }

        /// <summary>1.83.0: true when two distances count as about the same distance.</summary>
        public static bool AboutSameDistance(double a, double b)
        {
            if (a <= 0.0 || b <= 0.0 || double.IsNaN(a) || double.IsNaN(b))
            {
                return false;
            }

            var tolerance = Math.Max(SameDistanceMinMetres, Math.Min(a, b) * SameDistanceShare);
            return Math.Abs(a - b) <= tolerance + 1e-9;
        }

        /// <summary>1.83.0: count the visible words already on one surface.</summary>
        public static int WordsOn(int colliderId, IList<PlacedWordShape> placed)
        {
            if (placed == null)
            {
                return 0;
            }

            var words = 0;
            for (var i = 0; i < placed.Count; i++)
            {
                var shape = placed[i];
                if (shape != null && shape.ColliderId == colliderId)
                {
                    words += Math.Max(1, shape.WordCount);
                }
            }

            return words;
        }

        /// <summary>
        /// 1.83.0: rank free word spots. Inside one surface the nearest free spot to the
        /// view centre wins. When the centre spot is busy, the next free spot on that same
        /// surface is tried before another surface. A surface at about the same distance
        /// with fewer visible words wins over a cluttered one. Once the old word has faded
        /// and retired, its shape and spot are gone, so its spot is free again.
        /// </summary>
        public static void SortWordCandidates(List<WordCandidate> candidates, ScanView cam,
            int focusCollider, IList<PlacedWordShape> placed)
        {
            if (candidates == null || candidates.Count <= 1)
            {
                return;
            }

            var hasAnchor = false;
            for (var i = 0; i < candidates.Count; i++)
            {
                if (candidates[i].Hit.AnchorPriority != 0)
                {
                    hasAnchor = true;
                    break;
                }
            }

            if (hasAnchor)
            {
                candidates.Sort(delegate(WordCandidate a, WordCandidate b)
                {
                    return CompareAnchorFirst(a, b, cam);
                });
                return;
            }

            var ranks = new Dictionary<int, SurfaceRank>();
            for (var i = 0; i < candidates.Count; i++)
            {
                var candidate = candidates[i];
                var hit = candidate.Hit;
                var angle = ViewAngle(cam, hit.Point);
                SurfaceRank rank;
                if (!ranks.TryGetValue(hit.ColliderId, out rank))
                {
                    rank = new SurfaceRank
                    {
                        ColliderId = hit.ColliderId,
                        Words = WordsOn(hit.ColliderId, placed),
                        Focus = focusCollider != 0 && hit.ColliderId == focusCollider,
                        Angle = double.MaxValue,
                        Distance = double.MaxValue
                    };
                    ranks[hit.ColliderId] = rank;
                }

                if (angle < rank.Angle - 1e-9 ||
                    (Math.Abs(angle - rank.Angle) <= 1e-9 && hit.Distance < rank.Distance))
                {
                    rank.Angle = angle;
                    rank.Distance = hit.Distance;
                    rank.Score = candidate.Score;
                }
            }

            candidates.Sort(delegate(WordCandidate a, WordCandidate b)
            {
                if (a.Hit.ColliderId != b.Hit.ColliderId)
                {
                    var bySurface = CompareSurfaces(ranks[a.Hit.ColliderId], ranks[b.Hit.ColliderId]);
                    if (bySurface != 0)
                    {
                        return bySurface;
                    }
                }

                var angleA = ViewAngle(cam, a.Hit.Point);
                var angleB = ViewAngle(cam, b.Hit.Point);
                if (Math.Abs(angleA - angleB) > 1e-6)
                {
                    return angleA.CompareTo(angleB);
                }

                var byDistance = a.Hit.Distance.CompareTo(b.Hit.Distance);
                if (byDistance != 0)
                {
                    return byDistance;
                }

                var byScore = b.Score.CompareTo(a.Score);
                if (byScore != 0)
                {
                    return byScore;
                }

                var byX = a.Hit.SurfacePoint.X.CompareTo(b.Hit.SurfacePoint.X);
                if (byX != 0)
                {
                    return byX;
                }

                var byY = a.Hit.SurfacePoint.Y.CompareTo(b.Hit.SurfacePoint.Y);
                return byY != 0 ? byY : a.Hit.SurfacePoint.Z.CompareTo(b.Hit.SurfacePoint.Z);
            });
        }

        private sealed class SurfaceRank
        {
            public int ColliderId;
            public int Words;
            public bool Focus;
            public double Angle;
            public double Distance;
            public double Score;
        }

        private static int CompareSurfaces(SurfaceRank a, SurfaceRank b)
        {
            if (AboutSameDistance(a.Distance, b.Distance) && a.Words != b.Words)
            {
                return a.Words.CompareTo(b.Words);
            }

            if (a.Focus != b.Focus)
            {
                return a.Focus ? -1 : 1;
            }

            var byAngle = a.Angle.CompareTo(b.Angle);
            if (Math.Abs(byAngle) > 0.0)
            {
                return byAngle;
            }

            var byDistance = a.Distance.CompareTo(b.Distance);
            if (byDistance != 0)
            {
                return byDistance;
            }

            var byScore = b.Score.CompareTo(a.Score);
            return byScore != 0 ? byScore : a.ColliderId.CompareTo(b.ColliderId);
        }

        private static int CompareAnchorFirst(WordCandidate a, WordCandidate b, ScanView cam)
        {
            var byAnchor = b.Hit.AnchorPriority.CompareTo(a.Hit.AnchorPriority);
            if (byAnchor != 0)
            {
                return byAnchor;
            }

            var angleA = ViewAngle(cam, a.Hit.Point);
            var angleB = ViewAngle(cam, b.Hit.Point);
            if (Math.Abs(angleA - angleB) > 1e-6)
            {
                return angleA.CompareTo(angleB);
            }

            var byDistance = a.Hit.Distance.CompareTo(b.Hit.Distance);
            if (byDistance != 0)
            {
                return byDistance;
            }

            var byScore = b.Score.CompareTo(a.Score);
            if (byScore != 0)
            {
                return byScore;
            }

            var bySurface = a.Hit.ColliderId.CompareTo(b.Hit.ColliderId);
            if (bySurface != 0)
            {
                return bySurface;
            }

            var byX = a.Hit.SurfacePoint.X.CompareTo(b.Hit.SurfacePoint.X);
            if (byX != 0)
            {
                return byX;
            }

            var byY = a.Hit.SurfacePoint.Y.CompareTo(b.Hit.SurfacePoint.Y);
            return byY != 0 ? byY : a.Hit.SurfacePoint.Z.CompareTo(b.Hit.SurfacePoint.Z);
        }

        /// <summary>True when a point is held by a live or fading word spot.</summary>
        public static bool IsTaken(Vec3 point, IList<Vec3> taken)
        {
            if (taken == null)
            {
                return false;
            }

            var radiusSq = SpotRadiusMetres * SpotRadiusMetres;
            for (var i = 0; i < taken.Count; i++)
            {
                if ((taken[i] - point).SqrLength < radiusSq)
                {
                    return true;
                }
            }

            return false;
        }
    }
}
