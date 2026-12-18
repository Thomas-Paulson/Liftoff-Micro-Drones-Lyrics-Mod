using System;

namespace LiftoffLyrics.Core
{
    /// <summary>
    /// The placement numbers of the reference mod "Lyrical" 2.1.0, kept in one place so the
    /// plugin and the parity report read the same values. Every group names the reference file
    /// and line in its comment; docs/placement-parity.md prints the table.
    /// </summary>
    public static class ReferencePlacement
    {
        // main.lua:205-220 and main.lua:1908-1915: wall reach at rest in dynamic mode.
        // nearest = max(min_dist, 3.5 + speed_ahead * min(speed * 0.7, 16))
        // furthest = max(55, nearest + 10)
        public const double WallNearMetres = 3.5;
        public const double WallNearSpeedGain = 0.7;
        public const double WallNearSpeedCap = 16.0;
        public const double WallFarMetres = 55.0;
        public const double WallFarBeyondNear = 10.0;

        // main.lua:1909: fixed mode, fixed_dist default 12 m (main.lua:217).
        public const double FixedDistance = 12.0;
        public const double FixedNearFloor = 3.0;
        public const double FixedNearShare = 0.7;
        public const double FixedFarShare = 1.45;

        // main.lua:2132-2142: open air reach = clamp(11 + speed * 0.9, 11, 26), 11 m at rest.
        public const double OpenReachBase = 11.0;
        public const double OpenReachMin = 11.0;
        public const double OpenReachMax = 26.0;
        public const double OpenSpeedGain = 0.9;

        // main.lua:2257-2269: floor ray down at clamp(7 + speed * 0.8, 7, 20) +/- 1.5 m.
        public const double FloorReachBase = 7.0;
        public const double FloorReachMin = 7.0;
        public const double FloorReachMax = 20.0;
        public const double FloorSpeedGain = 0.8;
        public const double FloorReachJitter = 1.5;
        public const double FloorMinDistance = 4.0;

        // main.lua:2078-2085 and main.lua:2298-2309: what counts as a wall or a floor.
        public const double WallNormalYMax = 0.55;
        public const double WallFacingMin = 0.2;
        public const double FloorNormalYMin = 0.85;

        // main.lua:2067-2088: 15 look directions, 6 tries a tick, +/-44 degrees side, 4..14 up.
        public const double LookMaxSideDegrees = 44.0;
        public const double LookMaxUpDegrees = 14.0;
        public const int LookTries = 6;

        // main.lua:2132-2255: open air height, side step, lift and facing turn.
        public const double OpenFootAboveEye = 1.0;
        public const double OpenBaseLift = 0.4;
        public const double OpenHeightPerLetter = 1.95;
        public const double OpenClearLift = 0.3;
        public const double OpenGapMin = 1.2;
        public const double OpenGapShare = 0.2;
        public const double OpenViewTx = 0.9;
        public const double OpenViewTy = 0.5;
        public const double OpenAsideBand = 0.8;
        public const double OpenFrameBand = 0.6;
        public const double OpenFrameBandHi = 0.85;
        public const double OpenTurnMaxRadians = 0.1;
        public const double OpenMaxWidth = 10.0;
        public const double SurfaceMaxWidth = 14.0;

        // main.lua:1978-1987: height = clamp(dist * 0.05, 0.4, 1.8) * size * scale.
        public const double HeightPerDistance = 0.05;
        public const double HeightMin = 0.4;
        public const double HeightMax = 1.8;

        // main.lua:2010-2020 and main.lua:3548: piece gap, row pitch and rows in one block.
        public const double PieceGapShare = 0.55;
        public const double RowPitchShare = 1.45;
        public const int MaxBlockRows = 4;

        // lyrics.lua:8-9, 253 and main.lua:2636, 2928: piece size and pieces up at once.
        public const int ChunkWords = 3;
        public const int ChunkChars = 15;
        public const int MaxChunks = 14;
        public const int RoomyChunks = 20;

        // main.lua:714-724 and 2864: the air waits for a wall; wall first, then floor, then air.
        public const double LeadSeconds = 0.35;

        /// <summary>The 15 look directions of on_wall, as side and up degrees (main.lua:2067).</summary>
        private static readonly double[] LookSide =
        {
            -26, 26, -13, 13, -38, 38, -6, 6, 0, -32, 32, -19, 19, -44, 44
        };

        private static readonly double[] LookUp =
        {
            5, 5, 4, 4, 8, 8, 9, 9, 13, 14, 14, 11, 11, 6, 6
        };

        public static int LookCount
        {
            get { return LookSide.Length; }
        }

        /// <summary>Letter height for a distance: main.lua:1978-1987, dynamic size mode.</summary>
        public static double HeightFor(double distance, double sizeScale)
        {
            var d = distance > 0.0 && !double.IsNaN(distance) ? distance : 0.0;
            var h = d * HeightPerDistance;
            if (h < HeightMin)
            {
                h = HeightMin;
            }

            if (h > HeightMax)
            {
                h = HeightMax;
            }

            return h * (sizeScale > 0.0 ? sizeScale : 1.0);
        }

        /// <summary>Near and far wall distance at a speed (main.lua:1908-1915).</summary>
        public static void WallReach(double speed, bool speedAhead, out double near, out double far)
        {
            var s = speed > 0.0 ? speed : 0.0;
            near = Math.Max(WallNearMetres,
                WallNearMetres + (speedAhead ? Math.Min(s * WallNearSpeedGain, WallNearSpeedCap) : 0.0));
            far = Math.Max(WallFarMetres, near + WallFarBeyondNear);
        }

        /// <summary>Open-air reach at a speed (main.lua:2140-2141).</summary>
        public static double OpenReach(double speed, bool speedAhead)
        {
            var s = speed > 0.0 ? speed : 0.0;
            var reach = OpenReachBase + (speedAhead ? s * OpenSpeedGain : 0.0);
            if (reach < OpenReachMin)
            {
                reach = OpenReachMin;
            }

            if (reach > OpenReachMax)
            {
                reach = OpenReachMax;
            }

            return reach;
        }

        /// <summary>Floor ray reach at a speed, before the +/-1.5 m jitter (main.lua:2267-2268).</summary>
        public static double FloorReach(double speed, bool speedAhead)
        {
            var s = speed > 0.0 ? speed : 0.0;
            var reach = FloorReachBase + (speedAhead ? s * FloorSpeedGain : 0.0);
            if (reach < FloorReachMin)
            {
                reach = FloorReachMin;
            }

            if (reach > FloorReachMax)
            {
                reach = FloorReachMax;
            }

            return reach;
        }

        public static bool IsWall(double normalY, double facing)
        {
            return Math.Abs(normalY) < WallNormalYMax && facing > WallFacingMin;
        }

        public static bool IsFloor(double normalY, double facing)
        {
            return normalY > FloorNormalYMin && facing > 0.0;
        }

        /// <summary>Direction of one of the reference's 15 wall look rays (main.lua:2067, 2090-2091).</summary>
        public static Vec3 LookDirection(Vec3 camForward, int index)
        {
            var flat = Flat(camForward);
            if (flat.Length < 0.5)
            {
                return camForward;
            }

            var k = ((index % LookSide.Length) + LookSide.Length) % LookSide.Length;
            var side = LookSide[k] * Math.PI / 180.0;
            var up = LookUp[k] * Math.PI / 180.0;
            var c = Math.Cos(side);
            var s = Math.Sin(side);
            var rotated = new Vec3(flat.X * c + flat.Z * s, 0.0, -flat.X * s + flat.Z * c);
            return Vec3.Normalize(rotated * Math.Cos(up) + Vec3.Up * Math.Sin(up));
        }

        public static double WrapGap(double pieceHeight)
        {
            return Math.Max(0.0, pieceHeight) * PieceGapShare;
        }

        public static double WrapRowPitch(double pieceHeight)
        {
            return Math.Max(0.0, pieceHeight) * RowPitchShare;
        }

        public static bool CanWrapRow(int rows)
        {
            return rows < MaxBlockRows;
        }

        public static double AirAside(double reach, double halfWidth, int side)
        {
            var widest = Math.Max(reach * OpenViewTx * OpenAsideBand - halfWidth, 0.0);
            var gap = Math.Max(OpenGapMin, reach * OpenGapShare);
            return (side < 0 ? -1.0 : 1.0) * Math.Min(halfWidth + gap, widest);
        }

        public static Vec3 Flat(Vec3 direction)
        {
            var flat = Vec3.ProjectOnPlane(direction, Vec3.Up);
            return Vec3.Normalize(flat);
        }

        /// <summary>The result of an open-air placement: frame, facing normal and centre.</summary>
        public struct AirPlacement
        {
            public PieceXform Xform;
            /// <summary>Face normal pointing at the camera (main.lua:2231).</summary>
            public Vec3 Normal;
            public Vec3 Centre;
            public double Reach;
            public double Aside;
        }

        /// <summary>
        /// Lettering that stands in the open (main.lua:2132-2255): upright, at the open-air reach
        /// along the camera's flat forward, step aside by the clear-way rule, height from the
        /// reference formula, facing the camera with a small optional turn.
        /// </summary>
        public static AirPlacement Air(Vec3 camPosition, Vec3 camForward, Vec3 camRight, double reach,
            double capHeight, double halfWidth, double groundY, int side, double turnRadians)
        {
            var ahead = Flat(camForward);
            if (ahead.Length < 0.5)
            {
                ahead = new Vec3(0.0, 0.0, 1.0);
            }

            var across = Vec3.Cross(Vec3.Up, ahead);
            var aside = AirAside(reach, halfWidth, side);
            var targetX = camPosition.X + ahead.X * reach + across.X * aside;
            var targetZ = camPosition.Z + ahead.Z * reach + across.Z * aside;

            var half = capHeight * 0.5;
            var flatLen = Math.Max(Flat(camForward).Length, 0.2);
            var lookY = camPosition.Y + camForward.Y / flatLen * reach;
            var band = reach * OpenViewTy * OpenFrameBand - half;
            var cy = groundY + OpenBaseLift + OpenHeightPerLetter * capHeight;
            if (band > 0.0)
            {
                cy = Clamp(cy, lookY - band, lookY + band);
            }

            var gap = Math.Max(OpenGapMin, reach * OpenGapShare);
            if (Math.Abs(aside) - halfWidth < gap)
            {
                var lifted = camPosition.Y + OpenClearLift + half;
                var bandHi = reach * OpenViewTy * OpenFrameBandHi - half;
                if (bandHi > 0.0)
                {
                    lifted = Math.Min(lifted, lookY + bandHi);
                }

                cy = Math.Max(cy, lifted);
            }

            cy = Math.Max(cy, groundY + OpenClearLift + half);
            var centre = new Vec3(targetX, cy, targetZ);

            var toCamera = new Vec3(camPosition.X - centre.X, 0.0, camPosition.Z - centre.Z);
            var face = Vec3.Normalize(toCamera);
            if (face.Length < 0.5)
            {
                face = ahead * -1.0;
            }

            var turn = Clamp(turnRadians, -OpenTurnMaxRadians, OpenTurnMaxRadians);
            var n = Vec3.Normalize(face + Vec3.Cross(Vec3.Up, face) * turn);
            var away = n * -1.0;
            var up = Vec3.Up;
            var right = Vec3.Normalize(Vec3.Cross(up, away));
            if (right.Length < 0.5)
            {
                right = Vec3.Normalize(camRight);
            }
            else if (camRight.Length > 0.5 && Vec3.Dot(right, camRight) < 0.0)
            {
                right = right * -1.0;
            }

            var placement = new AirPlacement();
            placement.Reach = reach;
            placement.Aside = aside;
            placement.Normal = n;
            placement.Centre = centre;
            placement.Xform = new PieceXform
            {
                Position = centre,
                Away = away,
                Up = up,
                Right = right,
                Lift = 0.0
            };
            return placement;
        }

        private static double Clamp(double value, double min, double max)
        {
            return value < min ? min : (value > max ? max : value);
        }
    }
}
