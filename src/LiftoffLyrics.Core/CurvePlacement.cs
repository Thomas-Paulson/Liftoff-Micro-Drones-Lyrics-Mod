using System;
using System.Collections.Generic;

namespace LiftoffLyrics.Core
{
    /// <summary>One measured point and normal across the width of a curved word.</summary>
    public struct CurveSample
    {
        public double X;
        public Vec3 Point;
        public Vec3 Normal;
    }

    /// <summary>One letter fitted to the local surface normal of a curve.</summary>
    public sealed class CurveLetterPose
    {
        public int Index;
        public char Glyph;
        public double LocalX;
        public double TiltDegrees;
        public double NeighbourTiltDegrees;
        public Vec3 Centre;
        public Vec3 Normal;
        public Vec3 Right;
        public Vec3 Up;
        public Vec3 Away;
    }

    /// <summary>The fitted frames of a word on a curve, with its measured bend and tilt.</summary>
    public sealed class CurveProfile
    {
        public bool Valid = true;
        public bool HasCurve;
        public string Reason = "flat";
        public double BendDegrees;
        public double MaxNeighbourTiltDegrees;
        public double MaxTiltDegrees;
        public double CapHeight;
        public readonly List<CurveLetterPose> Letters = new List<CurveLetterPose>();
        public readonly List<CurveSample> Samples = new List<CurveSample>();

        /// <summary>1.95.0: one shared flat profile; readers only check Fit and HasCurve.</summary>
        internal static readonly CurveProfile FlatShared = new CurveProfile { Reason = "flat" };

        /// <summary>1.95.0: one shared missing-sample rejection for curve fits.</summary>
        internal static readonly CurveProfile MissingShared = new CurveProfile
        {
            Valid = false,
            Reason = "curve sample missing"
        };

        public bool BendOk
        {
            get { return CurvePlacement.BendOk(BendDegrees); }
        }

        public bool NeighbourTiltOk
        {
            get { return CurvePlacement.NeighbourTiltOk(MaxNeighbourTiltDegrees); }
        }

        public bool LevelOk
        {
            get { return CurvePlacement.IsLevel(this); }
        }

        public bool Fits
        {
            get { return Valid && BendOk && NeighbourTiltOk && LevelOk; }
        }

        public static CurveProfile Flat(double capHeight)
        {
            return new CurveProfile { CapHeight = capHeight, Reason = "flat" };
        }
    }

    /// <summary>
    /// Curved-surface rules: fit each letter to the local curve, allow at most 10 degrees
    /// of tilt between neighbouring letters, keep the word level across the curve, and
    /// reject a spot when the surface bends more than 25 degrees over the word width.
    /// </summary>
    public static class CurvePlacement
    {
        public const double MaxNeighbourTiltDegrees = 10.0;
        public const double MaxBendDegrees = 25.0;

        public static bool NeighbourTiltOk(double degrees)
        {
            return degrees <= MaxNeighbourTiltDegrees + 1e-6;
        }

        public static bool BendOk(double degrees)
        {
            return degrees <= MaxBendDegrees + 1e-6;
        }

        /// <summary>Unsigned angle between two directions in degrees.</summary>
        public static double AngleDegrees(Vec3 a, Vec3 b)
        {
            var na = Vec3.Normalize(a);
            var nb = Vec3.Normalize(b);
            if (na.SqrLength < 0.5 || nb.SqrLength < 0.5)
            {
                return 0.0;
            }

            var dot = Vec3.Dot(na, nb);
            if (dot > 1.0) dot = 1.0;
            if (dot < -1.0) dot = -1.0;
            return Math.Acos(dot) * 180.0 / Math.PI;
        }

        /// <summary>Total bend along the ordered samples: the sum of neighbouring normal angles.</summary>
        public static double BendDegrees(IList<CurveSample> samples)
        {
            if (samples == null || samples.Count < 2)
            {
                return 0.0;
            }

            var sorted = Sorted(samples);
            var sum = 0.0;
            for (var i = 1; i < sorted.Count; i++)
            {
                if (sorted[i].X - sorted[i - 1].X < 1e-5)
                {
                    continue;
                }

                sum += AngleDegrees(sorted[i - 1].Normal, sorted[i].Normal);
            }

            return sum;
        }

        /// <summary>Largest tilt between neighbouring fitted letters in degrees.</summary>
        public static double NeighbourTiltDegrees(IList<Vec3> letterNormals)
        {
            if (letterNormals == null || letterNormals.Count < 2)
            {
                return 0.0;
            }

            var worst = 0.0;
            for (var i = 1; i < letterNormals.Count; i++)
            {
                var angle = AngleDegrees(letterNormals[i - 1], letterNormals[i]);
                if (angle > worst)
                {
                    worst = angle;
                }
            }

            return worst;
        }

        /// <summary>
        /// Build the local frame of every letter from ordered surface samples across the word.
        /// Each letter plane follows its local normal; its up axis is the base up flattened on
        /// that local plane, so the word stays level across the curve.
        /// </summary>
        public static CurveProfile Build(IList<CurveSample> samples, IList<LetterSlot> slots, double width,
            Vec3 baseCentre, Vec3 baseNormal, Vec3 baseUp, double capHeight)
        {
            var profile = new CurveProfile { CapHeight = capHeight };
            if (samples == null || samples.Count < 2 || slots == null || slots.Count == 0 ||
                width <= 1e-6)
            {
                profile.Valid = false;
                profile.Reason = "curve has no samples";
                return profile;
            }

            var ordered = Sorted(samples);
            var baseN = Vec3.Normalize(baseNormal);
            var baseU = Vec3.Normalize(baseUp);
            if (baseU.SqrLength < 0.5)
            {
                baseU = Vec3.Up;
            }

            profile.Samples.AddRange(ordered);
            profile.BendDegrees = BendDegrees(ordered);
            var prevNormal = Vec3.Zero;
            var maxNeighbour = 0.0;
            var maxTilt = 0.0;
            var hasCurve = false;
            var levelOk = true;

            for (var i = 0; i < slots.Count; i++)
            {
                var slot = slots[i];
                var localX = slot.CentreX - width * 0.5;
                Vec3 point;
                Vec3 normal;
                Interpolate(ordered, localX, baseCentre, baseN, out point, out normal);
                normal = Vec3.Normalize(normal);
                if (normal.SqrLength < 0.5)
                {
                    normal = baseN;
                }

                var away = normal * -1.0;
                var up = Vec3.ProjectOnPlane(baseU, normal);
                var level = up.Length;
                if (level < 0.20)
                {
                    // A curved floor can have its local normal close to the base up. Fall
                    // back to the base right across the surface, kept perpendicular to the normal.
                    up = Vec3.Cross(normal, baseU);
                }

                if (up.SqrLength < 0.04)
                {
                    up = Vec3.ProjectOnPlane(baseU, normal);
                }

                up = Vec3.Normalize(up);
                if (up.SqrLength < 0.5)
                {
                    up = baseU;
                }

                if (Vec3.Dot(up, baseU) < 0.20)
                {
                    levelOk = false;
                }

                var right = Vec3.Normalize(Vec3.Cross(up, away));
                if (right.SqrLength < 0.5)
                {
                    right = Vec3.Normalize(Vec3.Cross(baseU, away));
                }

                var tilt = AngleDegrees(normal, baseN);
                var neighbour = prevNormal.SqrLength < 0.5 ? 0.0 : AngleDegrees(prevNormal, normal);
                if (tilt > 0.5 || neighbour > 0.5)
                {
                    hasCurve = true;
                }

                if (neighbour > maxNeighbour) maxNeighbour = neighbour;
                if (tilt > maxTilt) maxTilt = tilt;
                prevNormal = normal;
                profile.Letters.Add(new CurveLetterPose
                {
                    Index = i,
                    Glyph = slot.Glyph,
                    LocalX = localX,
                    Centre = point,
                    Normal = normal,
                    Right = right,
                    Up = up,
                    Away = away,
                    TiltDegrees = tilt,
                    NeighbourTiltDegrees = neighbour
                });
            }

            profile.HasCurve = hasCurve;
            profile.MaxNeighbourTiltDegrees = maxNeighbour;
            profile.MaxTiltDegrees = maxTilt;
            profile.Reason = profile.BendDegrees > MaxBendDegrees + 1e-6
                ? "curve bends too much"
                : (maxNeighbour > MaxNeighbourTiltDegrees + 1e-6
                    ? "neighbouring letters tilt too much"
                    : (!levelOk ? "curve is not level" : "ok"));
            profile.Valid = profile.Reason == "ok" || profile.Reason == "flat";
            if (profile.Reason == "flat" && hasCurve)
            {
                profile.Reason = "ok";
                profile.Valid = true;
            }

            return profile;
        }

        /// <summary>True when every fitted letter's up stays level with the base up direction.</summary>
        public static bool IsLevel(CurveProfile profile)
        {
            if (profile == null || profile.Letters.Count == 0)
            {
                return true;
            }

            for (var i = 0; i < profile.Letters.Count; i++)
            {
                var pose = profile.Letters[i];
                if (Vec3.Dot(Vec3.Normalize(pose.Up), Vec3.Normalize(profile.Letters[0].Up)) < 0.20 ||
                    Math.Abs(Vec3.Dot(Vec3.Normalize(pose.Up), Vec3.Normalize(pose.Right))) > 0.05)
                {
                    return false;
                }
            }

            return true;
        }

        private static List<CurveSample> Sorted(IList<CurveSample> samples)
        {
            var list = new List<CurveSample>(samples);
            list.Sort(delegate(CurveSample a, CurveSample b) { return a.X.CompareTo(b.X); });
            return list;
        }

        private static void Interpolate(List<CurveSample> samples, double x, Vec3 baseCentre, Vec3 baseNormal,
            out Vec3 point, out Vec3 normal)
        {
            point = baseCentre + new Vec3(x, 0.0, 0.0);
            normal = baseNormal;
            if (samples.Count == 0)
            {
                return;
            }

            if (x <= samples[0].X)
            {
                point = samples[0].Point;
                normal = samples[0].Normal;
                return;
            }

            if (x >= samples[samples.Count - 1].X)
            {
                point = samples[samples.Count - 1].Point;
                normal = samples[samples.Count - 1].Normal;
                return;
            }

            for (var i = 1; i < samples.Count; i++)
            {
                if (x > samples[i].X)
                {
                    continue;
                }

                var a = samples[i - 1];
                var b = samples[i];
                var span = b.X - a.X;
                var t = span < 1e-9 ? 0.0 : (x - a.X) / span;
                point = a.Point + (b.Point - a.Point) * t;
                var n = a.Normal + (b.Normal - a.Normal) * t;
                normal = n.SqrLength < 1e-9 ? a.Normal : Vec3.Normalize(n);
                return;
            }
        }
    }
}
