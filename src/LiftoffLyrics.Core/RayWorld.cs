using System;

namespace LiftoffLyrics.Core
{
    /// <summary>
    /// One thing a ray found: the point, the normal, and what the thing is. The game fills this
    /// from a Unity ray; the offline flight simulation fills it from a stand-in level. Both feed
    /// the same search code, so the tests measure the code the plugin runs.
    /// </summary>
    public struct RayHit
    {
        /// <summary>Where the ray met the surface, in metres.</summary>
        public Vec3 Point;

        /// <summary>The surface normal at that point.</summary>
        public Vec3 Normal;

        /// <summary>How far the hit is from the ray origin, in metres.</summary>
        public double Distance;

        /// <summary>The surface's own id, so two hits on one wall are known to be the same wall.</summary>
        public int Id;

        /// <summary>The name of the object, for the log.</summary>
        public string Name;

        /// <summary>True when something is drawn where the ray landed.</summary>
        public bool Drawn;

        /// <summary>True when the hit is the drone itself.</summary>
        public bool Own;

        /// <summary>Half the size of the surface's bounds, in metres.</summary>
        public Vec3 HalfExtents;
    }

    /// <summary>A level the search can cast rays into.</summary>
    public interface IRayWorld
    {
        bool Cast(Vec3 origin, Vec3 direction, double maxDistance, out RayHit hit);
    }

    /// <summary>
    /// The camera the search looks from: its place, its three axes, and how wide it sees. It
    /// replaces Unity's camera so the same search runs off the game.
    /// </summary>
    public struct ScanView
    {
        public Vec3 Position;
        public Vec3 Forward;
        public Vec3 Right;
        public Vec3 Up;

        /// <summary>Half the width of the view at one metre, in metres.</summary>
        public double TanHalfHorizontal;

        /// <summary>Half the height of the view at one metre, in metres.</summary>
        public double TanHalfVertical;

        /// <summary>A camera from a position, a look direction and a field of view.</summary>
        public static ScanView Make(Vec3 position, Vec3 forward, Vec3 up, double verticalFovDegrees,
            double aspect)
        {
            var f = Vec3.Normalize(forward);
            var upGuess = Vec3.Normalize(up);
            // Viewer right = up x forward. With right = forward x up the camera frame
            // was left-handed, and every wall word read from right to left.
            var right = Vec3.Cross(upGuess, f);
            if (right.SqrLength < 0.0001)
            {
                right = Vec3.Cross(Vec3.Up, f);
            }

            if (right.SqrLength < 0.0001)
            {
                right = Vec3.Cross(new Vec3(0.0, 0.0, 1.0), f);
            }

            right = Vec3.Normalize(right);
            var realUp = Vec3.Normalize(Vec3.Cross(f, right));

            var fov = verticalFovDegrees;
            if (fov < 1.0)
            {
                fov = 60.0;
            }

            if (fov > 178.0)
            {
                fov = 178.0;
            }

            var tanV = Math.Tan(fov * 0.5 * Math.PI / 180.0);
            var ratio = aspect < 0.1 ? 16.0 / 9.0 : aspect;

            var view = new ScanView();
            view.Position = position;
            view.Forward = f;
            view.Right = right;
            view.Up = realUp;
            view.TanHalfVertical = tanV;
            view.TanHalfHorizontal = tanV * ratio;
            return view;
        }

        /// <summary>
        /// The direction through a viewport point, 0..1 across and 0..1 up. This is what Unity's
        /// Camera.ViewportPointToRay gives for a perspective camera.
        /// </summary>
        public Vec3 Ray(double x, double y)
        {
            var nx = (2.0 * x - 1.0) * TanHalfHorizontal;
            var ny = (2.0 * y - 1.0) * TanHalfVertical;
            return Vec3.Normalize(Forward + Right * nx + Up * ny);
        }

        /// <summary>Where a point lands on the screen, 0..1. False when it is behind the view.</summary>
        public bool Project(Vec3 point, out double x, out double y, out double forwardDistance)
        {
            var rel = point - Position;
            var z = Vec3.Dot(rel, Forward);
            forwardDistance = z;
            if (z <= 0.01)
            {
                x = 0.0;
                y = 0.0;
                return false;
            }

            var nx = Vec3.Dot(rel, Right) / z / TanHalfHorizontal;
            var ny = Vec3.Dot(rel, Up) / z / TanHalfVertical;
            x = nx * 0.5 + 0.5;
            y = ny * 0.5 + 0.5;
            return true;
        }
    }

    /// <summary>The numbers the search reads. Filled from the plugin settings, or chosen by a test.</summary>
    public struct ScanSettings
    {
        public double MinDistance;
        public double MaxDistance;
        public double SurfaceMargin;
        public double MaxBlockWidth;
        public double MinBlockWidth;
        public double RowHeight;
        public int MaxRowsPerSurface;

        /// <summary>The word height setting: the scale of the distance curve, 0.35 m is Medium.</summary>
        public double WordHeight;

        /// <summary>One row higher than the capital letters: row pitch over cap height.</summary>
        public double LineSpacing;
        public double ViewAngleDegrees;
        public double CurveFlatness;

        /// <summary>Rays the search may cast in one second, all scans counted.</summary>
        public double RaysPerSecond;

        /// <summary>Most samples one scan may look at.</summary>
        public int MaxSampleRays;

        /// <summary>The best few surfaces a scan keeps, so corner and curve rays stay cheap.</summary>
        public int KeptCandidates;

        public static ScanSettings Defaults()
        {
            var settings = new ScanSettings();
            settings.MinDistance = CalmPlacement.MinWordDistance;
            settings.MaxDistance = CalmPlacement.MaxWordDistance;
            settings.SurfaceMargin = 0.25;
            settings.MaxBlockWidth = 2.8;
            settings.MinBlockWidth = 0.55;
            settings.RowHeight = 0.4;
            settings.MaxRowsPerSurface = 3;
            settings.WordHeight = 0.35;
            settings.LineSpacing = 1.15;
            settings.ViewAngleDegrees = 110.0;
            settings.CurveFlatness = 0.05;
            settings.RaysPerSecond = 600.0;
            settings.MaxSampleRays = 96;
            settings.KeptCandidates = 6;
            return settings;
        }
    }

    /// <summary>One surface the search found, with the frame the words sit in.</summary>
    public struct SurfaceHitData
    {
        /// <summary>Centre of the piece: the hit lifted off the surface.</summary>
        public Vec3 Point;

        /// <summary>Where the ray met the surface.</summary>
        public Vec3 SurfacePoint;

        /// <summary>The normal, pointing at the drone.</summary>
        public Vec3 Normal;

        /// <summary>The piece's own axes.</summary>
        public Vec3 Right;
        public Vec3 Up;
        public Vec3 Away;

        public int ColliderId;
        public string Name;
        /// <summary>The surface family: wall, floor, ceiling, ramp, curved or air.</summary>
        public string Kind;
        /// <summary>The classified surface family, used for rules and the pick reason.</summary>
        public SurfaceType SurfaceType;
        /// <summary>True for a floor surface, so walls are chosen first as in the reference.</summary>
        public bool Floor;

        /// <summary>1.161.1: true when a Rooftop sign stands upright on this floor.</summary>
        public bool StandingOnFloor;

        /// <summary>1.161.1: floor contact height for an upright Rooftop floor sign.</summary>
        public double FloorY;
        public double Distance;
        public double Along;
        public double Facing;
        public double Width;
        public double Height;
        public int Rows;

        /// <summary>Real free width around the hit point, measured with short rays.</summary>
        public double FreeWidth;

        /// <summary>Real free height around the hit point, measured with short rays.</summary>
        public double FreeHeight;

        /// <summary>1.153.0: true when FreeWidth/FreeHeight were measured around this spot.</summary>
        public bool FreeMeasured;

        /// <summary>1.153.0: this spot's offset from the measured free-space centre, in metres.</summary>
        public double FreeOffsetX;
        public double FreeOffsetY;

        /// <summary>Height of a capital letter on this surface, from its distance.</summary>
        public double CapHeight;

        /// <summary>Height of one row, capital height times the line spacing.</summary>
        public double RowHeight;

        public double Score;
        public double Clear;
        /// <summary>True when the left/right half of the piece reached the camera.</summary>
        public bool ClearLeft;
        public bool ClearRight;
        public double ViewX;
        public double ViewY;

        /// <summary>True when a per-word check accepted this spot for the current word.</summary>
        public bool WordValid;

        /// <summary>True when the word must split into two pieces around a blocker.</summary>
        public bool WordSplit;

        /// <summary>The split plan for a blocked word, or null for a whole word.</summary>
        public WordSplitPlan SplitPlan;

        /// <summary>The word rectangle on screen, for the overlap test.</summary>
        public ScreenBox WordBox;

        /// <summary>The fitted per-letter curve frames for this word, when it sits on a curve.</summary>
        public CurveProfile Curve;

        public double WordScore;
        public double WordClear;
        public double WordSquareness;
        public double WordEyeLevel;
        public double WordOverlap;

        /// <summary>True when another valid spot lost to this one.</summary>
        public bool HasRunnerUp;
        public Vec3 RunnerUpSpot;
        public double RunnerUpScore;
        public string RunnerUpReason;

        /// <summary>True when a rejected or lower spot was kept as the best losing spot.</summary>
        public bool HasLosingSpot;
        public Vec3 LosingSpot;
        public double LosingScore;
        public string LosingReason;

        /// <summary>One plain line with the winning spot, score and best losing spot.</summary>
        public string PickReason;

        /// <summary>True when this is a fallback spot near the player.</summary>
        public bool Fallback;
        public string FallbackReason;

        /// <summary>True when this hit came from the far visible-object rescue scan.</summary>
        public bool Rescue;

        /// <summary>Higher for a spot that continues the current line's anchor (3 same row, 1 next row).</summary>
        public bool AnchorPreferred;
        public int AnchorPriority;
    }
}
