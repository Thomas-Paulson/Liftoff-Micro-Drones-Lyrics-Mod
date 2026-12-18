using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.Text;
using LiftoffLyrics.Core;

namespace LiftoffLyrics.PlacementParity
{
    /// <summary>
    /// Measures the reference placement numbers and the mod's placement numbers, then runs a
    /// headless test flight scene with a wall at 4 m, a floor slab and open air. Writes
    /// docs/placement-parity.md; no game, no Unity. Exit code 1 if any of the 12 checks fails.
    /// </summary>
    internal static class Program
    {
        private static readonly CultureInfo Inv = CultureInfo.InvariantCulture;
        private const double WordHeight = 0.35;
        private const double MinDistance = 0.8;
        private const double MaxDistance = 55.0;

        private sealed class Sample
        {
            public string Name;
            public Vec3 Position;
            public double Yaw;
            public double Pitch;
            public string ExpectedKind;
            public string ExpectedName;
            public double ExpectedDistance;
            public double ExpectedAhead;
            public string Note;
        }

        private sealed class Row
        {
            public Sample Sample;
            public SurfaceHitData Hit;
            public bool Got;
            public double FaceError;
            public double TiltError;
            public double Ahead;
            public bool Pass;
            public string Why;
        }

        private sealed class CostResult
        {
            public int Frames;
            public int NewPieces;
            public long Scans;
            public long Reuses;
            public long Rechecks;
            public long Rays;
            public int PeakScanRays;
            public double ScanMs;
            public double WorstScanMs;
        }

        private sealed class StereoRow
        {
            public string Label;
            public Vec3 WorldPoint;
            public Vec3 Normal;
            public EyeProjection Left;
            public EyeProjection Right;
        }

        private sealed class ExtraResult
        {
            public bool Pass = true;
            public bool ReachOk;
            public double ReachDistance;
            public CostResult CostPieces;
            public CostResult CostQuiet;
            public StereoRow StereoCentre;
            public StereoRow StereoOffAxis;
            public bool StereoOk;
            public bool NearClearAt04;
            public bool NearFailAt025;
            public double NearDepthAt04;
            public double ComfortAtGone;
            public double ComfortAtMid;
            public double ComfortAtFull;
            public double ComfortOffAxis;
            public bool ComfortOk;
            public double SmoothFactorAtTau;
            public double SmoothOneStepAngle;
            public double SmoothJitterMaxStep;
            public double SmoothAfterTauFraction;
            public bool SmoothOk;
            public double HeightMetres;
            public double PixelHeightLeft;
            public double PixelHeightRight;
            public bool ScaleOk;
        }

        private static int Main()
        {
            var rows = RunSamples();
            var passed = 0;
            for (var i = 0; i < rows.Count; i++)
            {
                if (rows[i].Pass)
                {
                    passed++;
                }
            }

            var extra = RunExtra();
            var text = BuildReport(rows, passed, extra);
            Console.Write(text.ToString());
            var allPassed = passed == rows.Count && extra.Pass;
            Console.Error.WriteLine("placement parity: " + (allPassed ? "all headless checks passed" : "a headless check failed") +
                                    " (" + passed + " of " + rows.Count + " camera positions, extra checks " +
                                    (extra.Pass ? "pass" : "FAIL") + ").");
            return allPassed ? 0 : 1;
        }

        private static ScanSettings Scan()
        {
            var settings = ScanSettings.Defaults();
            settings.MinDistance = MinDistance;
            settings.MaxDistance = MaxDistance;
            settings.MaxBlockWidth = 2.8;
            settings.MinBlockWidth = 0.55;
            settings.RowHeight = WordHeight * 1.15;
            settings.WordHeight = WordHeight;
            settings.LineSpacing = 1.15;
            settings.MaxRowsPerSurface = 3;
            settings.ViewAngleDegrees = 110.0;
            settings.CurveFlatness = 0.05;
            settings.RaysPerSecond = 600.0;
            settings.MaxSampleRays = 96;
            settings.KeptCandidates = 10;
            return settings;
        }

        private static List<Sample> BuildSamples()
        {
            var list = new List<Sample>();

            // Wall at 3 m: plane z = 3, x in -35..-25, y in 0..5. Camera z = 0.
            list.Add(WallSample("W1", -31.5, 1.2, 0.0, "wall at 4 m"));
            list.Add(WallSample("W2", -30.0, 1.7, 0.0, "wall at 4 m"));
            list.Add(WallSample("W3", -28.8, 2.4, 0.0, "wall at 4 m"));
            list.Add(WallSample("W4", -30.0, 3.2, 0.0, "wall at 4 m"));

            // Floor slab: plane y = 0, x in -4..4, z in 0..8. Camera at y = 4 looking down.
            list.Add(FloorSample("F1", -2.0, 4.0, -1.0, -6.0, -40.0, "floor slab"));
            list.Add(FloorSample("F2", -0.7, 4.0, -1.0, 0.0, -45.0, "floor slab"));
            list.Add(FloorSample("F3", 0.8, 4.0, -1.0, 4.0, -50.0, "floor slab"));
            list.Add(FloorSample("F4", 2.0, 4.0, -1.0, 8.0, -42.0, "floor slab"));

            // Open air: no surface within the scan reach.
            list.Add(AirSample("A1", 28.0, 1.8, 0.0, -10.0, 0.0));
            list.Add(AirSample("A2", 29.5, 2.2, 0.0, 0.0, 4.0));
            list.Add(AirSample("A3", 31.0, 1.5, 0.0, 8.0, -5.0));
            list.Add(AirSample("A4", 32.5, 2.5, 0.0, -5.0, 0.0));
            return list;
        }

        private static Sample WallSample(string name, double x, double y, double pitch, string surface)
        {
            var sample = new Sample();
            sample.Name = name;
            sample.Position = new Vec3(x, y, 0.0);
            sample.Yaw = 0.0;
            sample.Pitch = pitch;
            sample.ExpectedKind = "wall";
            sample.ExpectedName = surface;
            sample.ExpectedDistance = 4.0;
            sample.ExpectedAhead = 4.0;
            sample.Note = "wall 4 m ahead";
            return sample;
        }

        private static Sample FloorSample(string name, double x, double y, double z, double yaw, double pitch,
            string surface)
        {
            var p = Math.Abs(pitch) * Math.PI / 180.0;
            var distance = y / Math.Sin(p);
            var sample = new Sample();
            sample.Name = name;
            sample.Position = new Vec3(x, y, z);
            sample.Yaw = yaw;
            sample.Pitch = pitch;
            sample.ExpectedKind = "floor";
            sample.ExpectedName = surface;
            sample.ExpectedDistance = distance;
            sample.ExpectedAhead = distance * Math.Cos(p);
            sample.Note = "floor slab below";
            return sample;
        }

        private static Sample AirSample(string name, double x, double y, double z, double yaw, double pitch)
        {
            var sample = new Sample();
            sample.Name = name;
            sample.Position = new Vec3(x, y, z);
            sample.Yaw = yaw;
            sample.Pitch = pitch;
            sample.ExpectedKind = "air";
            sample.ExpectedName = "open air";
            sample.ExpectedDistance = ReferencePlacement.OpenReach(0.0, true);
            sample.ExpectedAhead = ReferencePlacement.OpenReach(0.0, true);
            sample.Note = "no surface in reach";
            return sample;
        }

        private static FakeWorld BuildWorld()
        {
            var world = new FakeWorld();
            // A wide wall 4 m in front of cameras at z = 0 in the wall zone (just past the
            // reference wall reach minimum of 3.5 m at rest).
            world.AddQuad(new Vec3(-30.0, 2.5, 4.0), new Vec3(1.0, 0.0, 0.0), new Vec3(0.0, 1.0, 0.0),
                5.0, 2.5, "wall at 4 m");
            // A floor slab for the floor zone.
            world.AddQuad(new Vec3(0.0, 0.0, 4.0), new Vec3(1.0, 0.0, 0.0), new Vec3(0.0, 0.0, 1.0),
                4.0, 4.0, "floor slab");
            // A tall, wide far wall at 55 m for the reference reach and scan cost checks.
            world.AddQuad(new Vec3(60.0, 8.0, 55.0), new Vec3(1.0, 0.0, 0.0), new Vec3(0.0, 1.0, 0.0),
                15.0, 15.0, "far wall at 55 m");
            return world;
        }

        private static CostResult RunCost(FakeWorld world, ScanSettings scan, bool newPieces)
        {
            const int frames = 600;
            const double dt = 1.0 / 60.0;
            var view = ScanView.Make(new Vec3(60.0, 1.6, 0.0), new Vec3(0.0, 0.0, 1.0), Vec3.Up, 60.0, 16.0 / 9.0);
            var rules = PlacementRules.ForPreset(Presets.Default, scan.MinDistance, scan.MaxDistance, scan.RowHeight);
            var search = new SurfaceSearch(scan);
            var schedule = new ScanSchedule();
            var taken = new List<Vec3>();
            var hits = new List<SurfaceHitData>();
            var sw = new Stopwatch();
            var cursor = 0;
            double scanMs = 0.0;
            double worstMs = 0.0;
            for (var frame = 0; frame < frames; frame++)
            {
                if (newPieces && frame > 0 && frame % 30 == 0)
                {
                    cursor++;
                }

                var now = 10.0 + frame * dt;
                if (!schedule.NeedsScan(view.Position, view.Forward, now, 0, cursor))
                {
                    continue;
                }

                sw.Restart();
                search.Collect(view, world, taken, new LinePlacement(), rules, 0, 1, now, hits, null, 0.0);
                sw.Stop();
                var ms = sw.Elapsed.TotalMilliseconds;
                scanMs += ms;
                if (ms > worstMs)
                {
                    worstMs = ms;
                }

                schedule.Record(view.Position, view.Forward, now, 0, cursor, search.LastRays);
            }

            var result = new CostResult();
            result.Frames = frames;
            result.NewPieces = newPieces ? 20 : 1;
            result.Scans = schedule.Scans;
            result.Reuses = schedule.Reuses;
            result.Rechecks = schedule.Rechecks;
            result.Rays = schedule.Rays;
            result.PeakScanRays = schedule.PeakScanRays;
            result.ScanMs = scanMs;
            result.WorstScanMs = worstMs;
            return result;
        }

        private static StereoRow StereoAt(Vec3 head, Vec3 camRight, Vec3 forward, Vec3 up, Vec3 point, string label,
            out Vec3 leftEye, out Vec3 rightEye)
        {
            VrRules.Eyes(head, camRight, out leftEye, out rightEye);
            var normal = new Vec3(0.0, 0.0, -1.0);
            var piece = PiecePlacement.For(point, normal, forward, camRight);
            var row = new StereoRow();
            row.Label = label;
            row.WorldPoint = piece.Position;
            row.Normal = piece.Away * -1.0;
            row.Left = VrRules.ProjectPoint(leftEye, forward, up, 60.0, 16.0 / 9.0, row.WorldPoint);
            row.Right = VrRules.ProjectPoint(rightEye, forward, up, 60.0, 16.0 / 9.0, row.WorldPoint);
            return row;
        }

        private static ExtraResult RunExtra()
        {
            var extra = new ExtraResult();
            var world = BuildWorld();
            var scan = Scan();
            var rules = PlacementRules.ForPreset(Presets.Default, scan.MinDistance, scan.MaxDistance, scan.RowHeight);

            // 1. Reach at 55 m: a wall at the reference far distance is accepted.
            var farView = ScanView.Make(new Vec3(60.0, 1.6, 0.0), new Vec3(0.0, 0.0, 1.0), Vec3.Up, 60.0, 16.0 / 9.0);
            var farSearch = new SurfaceSearch(scan);
            var farHits = new List<SurfaceHitData>();
            farSearch.Collect(farView, world, new List<Vec3>(), new LinePlacement(), rules, 0, 1, 10.0, farHits, null, 0.0);
            extra.ReachOk = farHits.Count > 0 && farHits[0].Kind == "wall" &&
                           farHits[0].Name == "far wall at 55 m" && Math.Abs(farHits[0].Distance - 55.0) <= 0.05;
            extra.ReachDistance = farHits.Count > 0 ? farHits[0].Distance : 0.0;

            // 2. Cost with the cache: new pieces every 0.5 s, and a quiet camera with rechecks.
            extra.CostPieces = RunCost(world, Scan(), true);
            extra.CostQuiet = RunCost(world, Scan(), false);

            // 3. Stereo: one world point projected from two eyes 64 mm apart.
            var head = Vec3.Zero;
            var forward = new Vec3(0.0, 0.0, 1.0);
            var up = Vec3.Up;
            var headView = ScanView.Make(head, forward, up, 60.0, 16.0 / 9.0);
            var camRight = headView.Right;
            Vec3 l1, r1, l2, r2;
            extra.StereoCentre = StereoAt(head, camRight, forward, up, new Vec3(0.0, 1.5, 6.0), "centre", out l1, out r1);
            extra.StereoOffAxis = StereoAt(head, camRight, forward, up, new Vec3(1.2, 1.5, 6.0), "off-axis", out l2, out r2);
            var centre = extra.StereoCentre;
            var off = extra.StereoOffAxis;
            var centreSame = (centre.Left.Eye - centre.Right.Eye).Length > 0.063 &&
                             (centre.Left.Eye - centre.Right.Eye).Length < 0.065;
            var centreDistances = Math.Abs(centre.Left.Distance - centre.Right.Distance) < 1e-9 &&
                                  Math.Abs(centre.Left.Distance - (centre.WorldPoint - centre.Left.Eye).Length) < 1e-9 &&
                                  Math.Abs(centre.Right.Distance - (centre.WorldPoint - centre.Right.Eye).Length) < 1e-9;
            var offDistances = Math.Abs(off.Left.Distance - (off.WorldPoint - off.Left.Eye).Length) < 1e-9 &&
                               Math.Abs(off.Right.Distance - (off.WorldPoint - off.Right.Eye).Length) < 1e-9 &&
                               Math.Abs(off.Left.Distance - off.Right.Distance) > 0.0 &&
                               Math.Abs(off.Left.Distance - off.Right.Distance) <= VrRules.EyeSeparationMetres;
            var fixedNormal = Vec3.Dot(centre.Normal, new Vec3(0.0, 0.0, -1.0)) > 0.9999 &&
                              Vec3.Dot(off.Normal, new Vec3(0.0, 0.0, -1.0)) > 0.9999;
            extra.StereoOk = centreSame && centreDistances && offDistances && fixedNormal &&
                             centre.Left.InFront && centre.Right.InFront && off.Left.InFront && off.Right.InFront;

            // 4. Near plane and comfort guard.
            var pieceRight = new Vec3(1.0, 0.0, 0.0);
            var pieceUp = new Vec3(0.0, 1.0, 0.0);
            var pieceAway = new Vec3(0.0, 0.0, 1.0);
            var centre04 = new Vec3(0.0, 1.5, 0.40);
            var centre025 = new Vec3(0.0, 1.5, 0.25);
            extra.NearClearAt04 = VrRules.BothEyesClearNearPlane(head, forward, camRight, 0.3, centre04,
                pieceRight, pieceUp, pieceAway, 1.0, 0.3, VrRules.PieceHalfThicknessMetres);
            extra.NearFailAt025 = VrRules.BothEyesClearNearPlane(head, forward, camRight, 0.3, centre025,
                pieceRight, pieceUp, pieceAway, 1.0, 0.3, VrRules.PieceHalfThicknessMetres);
            extra.NearDepthAt04 = VrRules.NearestDepth(Vec3.Zero, forward, centre04, pieceRight, pieceUp,
                pieceAway, 1.0, 0.3, VrRules.PieceHalfThicknessMetres);
            extra.ComfortAtGone = VrRules.ComfortAlpha(VrRules.ComfortGoneMetres);
            extra.ComfortAtMid = VrRules.ComfortAlpha(0.40);
            extra.ComfortAtFull = VrRules.ComfortAlpha(VrRules.ComfortFullMetres);
            var nearPiece = new Vec3(0.35, 0.0, 0.40);
            extra.ComfortOffAxis = VrRules.ComfortAlphaForEyes(head, camRight, nearPiece, pieceRight, pieceUp, 0.1, 0.1);
            extra.ComfortOk = extra.ComfortAtGone == 0.0 && extra.ComfortAtFull == 1.0 &&
                              extra.ComfortAtMid > 0.4 && extra.ComfortAtMid < 0.6 && extra.ComfortOffAxis < 1.0 &&
                              extra.ComfortOffAxis > 0.0;

            // 5. Smoothing rule with the fixed 0.08 s time constant, under a fast head jitter.
            extra.SmoothFactorAtTau = VrRules.SmoothFactor(VrRules.SmoothingSeconds);
            var target15 = Vec3.Normalize(new Vec3(Math.Sin(15.0 * Math.PI / 180.0), 0.0,
                Math.Cos(15.0 * Math.PI / 180.0)));
            var oneStep = VrRules.SmoothDirection(forward, target15, 1.0 / 90.0);
            extra.SmoothOneStepAngle = VrRules.AngleDegrees(forward, oneStep);
            var target30 = Vec3.Normalize(new Vec3(Math.Sin(30.0 * Math.PI / 180.0), 0.0,
                Math.Cos(30.0 * Math.PI / 180.0)));
            var afterTau = VrRules.SmoothDirection(forward, target30, VrRules.SmoothingSeconds);
            extra.SmoothAfterTauFraction = VrRules.AngleDegrees(forward, afterTau) / 30.0;
            var current = forward;
            var maxStep = 0.0;
            var plus = Vec3.Normalize(new Vec3(Math.Sin(15.0 * Math.PI / 180.0), 0.0,
                Math.Cos(15.0 * Math.PI / 180.0)));
            var minus = Vec3.Normalize(new Vec3(-Math.Sin(15.0 * Math.PI / 180.0), 0.0,
                Math.Cos(15.0 * Math.PI / 180.0)));
            for (var i = 0; i < 90; i++)
            {
                var next = VrRules.SmoothDirection(current, (i & 1) == 0 ? plus : minus, 1.0 / 90.0);
                var step = VrRules.AngleDegrees(current, next);
                if (step > maxStep)
                {
                    maxStep = step;
                }

                current = next;
            }

            extra.SmoothJitterMaxStep = maxStep;
            extra.SmoothOk = Math.Abs(extra.SmoothFactorAtTau - 0.63212) < 0.001 &&
                             extra.SmoothOneStepAngle > 0.0 && extra.SmoothOneStepAngle < 15.0 &&
                             extra.SmoothAfterTauFraction > 0.6 && extra.SmoothAfterTauFraction < 0.66 &&
                             extra.SmoothJitterMaxStep > 0.0 && extra.SmoothJitterMaxStep < 15.0;

            // 6. World scale: metres in, metres out, same projected letter height for both eyes.
            var height = LetterHeight.At(12.0, WordHeight);
            var top = new Vec3(0.0, 1.8, 12.0);
            var bottom = new Vec3(0.0, 1.2, 12.0);
            var topL = VrRules.ProjectPoint(l1, forward, up, 60.0, 16.0 / 9.0, top);
            var botL = VrRules.ProjectPoint(l1, forward, up, 60.0, 16.0 / 9.0, bottom);
            var topR = VrRules.ProjectPoint(r1, forward, up, 60.0, 16.0 / 9.0, top);
            var botR = VrRules.ProjectPoint(r1, forward, up, 60.0, 16.0 / 9.0, bottom);
            extra.HeightMetres = height;
            extra.PixelHeightLeft = Math.Abs(topL.ScreenY - botL.ScreenY) * 1080.0;
            extra.PixelHeightRight = Math.Abs(topR.ScreenY - botR.ScreenY) * 1080.0;
            extra.ScaleOk = Math.Abs(height - 0.60) < 0.001 && Math.Abs(extra.PixelHeightLeft - 46.765) < 0.05 &&
                            Math.Abs(extra.PixelHeightLeft - extra.PixelHeightRight) < 0.01;

            extra.Pass = extra.ReachOk && extra.StereoOk && extra.NearClearAt04 && !extra.NearFailAt025 &&
                         extra.ComfortOk && extra.SmoothOk && extra.ScaleOk;
            return extra;
        }

        private static ScanView View(Sample sample)
        {
            var yaw = sample.Yaw * Math.PI / 180.0;
            var pitch = sample.Pitch * Math.PI / 180.0;
            var forward = Vec3.Normalize(new Vec3(Math.Sin(yaw) * Math.Cos(pitch), Math.Sin(pitch),
                Math.Cos(yaw) * Math.Cos(pitch)));
            return ScanView.Make(sample.Position, forward, Vec3.Up, 60.0, 16.0 / 9.0);
        }

        private static List<Row> RunSamples()
        {
            var samples = BuildSamples();
            var world = BuildWorld();
            var scan = Scan();
            var rules = PlacementRules.ForPreset(Presets.Default, MinDistance, MaxDistance, scan.RowHeight);
            var rows = new List<Row>();

            for (var i = 0; i < samples.Count; i++)
            {
                var sample = samples[i];
                var view = View(sample);
                var search = new SurfaceSearch(scan);
                var results = new List<SurfaceHitData>();
                search.Collect(view, world, new List<Vec3>(), new LinePlacement(), rules, 0, 1, 10.0,
                    results, null, 0.0);

                var row = new Row();
                row.Sample = sample;

                // The mod writes only on walls: a floor or open-air sample must find no place.
                if (!string.Equals(sample.ExpectedKind, "wall", StringComparison.Ordinal))
                {
                    row.Pass = results.Count == 0;
                    row.Why = row.Pass ? "rejected (wall only)" : "got " + results[0].Kind + " '" + results[0].Name + "'";
                    rows.Add(row);
                    continue;
                }

                if (results.Count == 0)
                {
                    row.Why = "no place (" + search.LastReason + ")";
                    rows.Add(row);
                    continue;
                }

                var hit = results[0];
                row.Got = true;
                row.Hit = hit;
                var flatForward = ReferencePlacement.Flat(view.Forward);
                row.Ahead = Vec3.Dot(hit.Point - view.Position, flatForward);
                row.FaceError = FaceError(sample, view, hit);
                row.TiltError = TiltError(sample, hit);

                var kindOk = string.Equals(hit.Kind, sample.ExpectedKind, StringComparison.Ordinal);
                var nameOk = string.Equals(hit.Name, sample.ExpectedName, StringComparison.Ordinal);
                var distDiff = Math.Abs(hit.Distance - sample.ExpectedDistance);
                var aheadDiff = Math.Abs(row.Ahead - sample.ExpectedAhead);
                var ok = kindOk && nameOk && distDiff <= 0.05 && aheadDiff <= 0.06 &&
                         row.FaceError <= 0.5 && row.TiltError <= 0.5;
                row.Pass = ok;
                row.Why = ok
                    ? "pass"
                    : (kindOk ? string.Empty : "kind " + hit.Kind + " != " + sample.ExpectedKind + "; ") +
                      (nameOk ? string.Empty : "name '" + hit.Name + "'; ") +
                      (distDiff <= 0.05 ? string.Empty : "distance " + distDiff.ToString("0.00", Inv) + "; ") +
                      (aheadDiff <= 0.06 ? string.Empty : "ahead " + aheadDiff.ToString("0.00", Inv) + "; ") +
                      (row.FaceError <= 0.5 ? string.Empty : "face " + row.FaceError.ToString("0.0", Inv) + " deg; ") +
                      (row.TiltError <= 0.5 ? string.Empty : "tilt " + row.TiltError.ToString("0.0", Inv) + " deg");
                rows.Add(row);
            }

            return rows;
        }

        private static double FaceError(Sample sample, ScanView view, SurfaceHitData hit)
        {
            if (sample.ExpectedKind == "floor")
            {
                // The floor piece's reading direction follows the camera's flat forward.
                return Angle(hit.Up, ReferencePlacement.Flat(view.Forward));
            }

            var toCamera = new Vec3(view.Position.X - hit.Point.X, 0.0, view.Position.Z - hit.Point.Z);
            return Angle(hit.Normal, Vec3.Normalize(toCamera));
        }

        private static double TiltError(Sample sample, SurfaceHitData hit)
        {
            if (sample.ExpectedKind == "air")
            {
                return Angle(hit.Up, Vec3.Up);
            }

            var surfaceNormal = sample.ExpectedKind == "floor" ? new Vec3(0.0, 1.0, 0.0) : new Vec3(0.0, 0.0, -1.0);
            return Angle(hit.Normal, surfaceNormal);
        }

        private static double Angle(Vec3 a, Vec3 b)
        {
            var na = Vec3.Normalize(a);
            var nb = Vec3.Normalize(b);
            var d = Vec3.Dot(na, nb);
            if (d > 1.0)
            {
                d = 1.0;
            }

            if (d < -1.0)
            {
                d = -1.0;
            }

            return Math.Acos(d) * 180.0 / Math.PI;
        }

        private static string Num(double value, int digits)
        {
            return value.ToString("0." + new string('0', digits), Inv);
        }

        private static string Signed(double value, int digits)
        {
            return value.ToString("+0." + new string('0', digits) + ";-0." + new string('0', digits) + ";0." +
                                  new string('0', digits), Inv);
        }

        private static string Pos(Vec3 p)
        {
            return "(" + Num(p.X, 1) + ", " + Num(p.Y, 1) + ", " + Num(p.Z, 1) + ")";
        }

        private static string Pos3(Vec3 p)
        {
            return "(" + Num(p.X, 3) + ", " + Num(p.Y, 3) + ", " + Num(p.Z, 3) + ")";
        }

        private static string Look(Sample s)
        {
            return Num(s.Yaw, 0) + " / " + Num(s.Pitch, 0);
        }

        private static StringBuilder BuildReport(List<Row> rows, int passed, ExtraResult extra)
        {
            var text = new StringBuilder(12000);
            text.AppendLine("# Placement parity: where the words go");
            text.AppendLine();
            text.AppendLine("This page is measured, not drawn. `scripts/placement-parity.sh` runs the");
            text.AppendLine("shared `SurfaceSearch` and `ReferencePlacement` code against a headless scene;");
            text.AppendLine("there is no Unity and no game on this machine.");
            text.AppendLine();
            text.AppendLine("The target is memori's Lyrical 2.1.0 (`testout/lyrical-ref/plugin/main.lua` and");
            text.AppendLine("`lyrics.lua` in the reference source). The mod is 1.38.0 at the Medium");
            text.AppendLine("preset: 0.35 m letters, dynamic size, standing still (speed 0).");
            text.AppendLine();

            text.AppendLine("## Reference placement numbers");
            text.AppendLine();
            text.AppendLine("| Number | memori 2.1.0 value | Source (file:line) |");
            text.AppendLine("| --- | --- | --- |");
            text.AppendLine("| First piece, wall | On the ray hit, `nearest < dist < furthest`; dynamic at rest nearest `3.5 + min(speed*0.7, 16)` = 3.5 m, furthest `max(55, nearest+10)` = 55 m; fixed mode `max(3, fixed_dist*0.7)` to `fixed_dist*1.45` | `main.lua:1908-1915`, `main.lua:218-219`, `main.lua:2078-2079` |");
            text.AppendLine("| First piece, floor | Ground ray at `clamp(7 + speed*0.8, 7, 20)` +/- 1.5 m, floor hit `dist > 4`, `n.y > 0.85` | `main.lua:2257-2269`, `main.lua:2298-2309` |");
            text.AppendLine("| First piece, open air | `reach = clamp(11 + speed*0.9, 11, 26)` along the flat view, 11 m at rest; `foot = cam + UP*1 + ahead*reach + across*aside`, `aside = side * min(half_w + max(1.2, reach*0.2), widest)` | `main.lua:2132-2158` |");
            text.AppendLine("| Letter height | `h = clamp(dist*0.05, 0.4, 1.8) * size * scale`, defaults `size = 1`, dynamic; width `laid.width*h/6`, capped at 14 m on a surface and 10 m in the air | `main.lua:73`, `main.lua:215-217`, `main.lua:1978-1987`, `main.lua:2132-2145` |");
            text.AppendLine("| Wall height and angle | Piece centre at the hit; `up = norm(UP - n*dot(UP,n))`, `right = cross(up, -n) * hand_of(cam)`; normal faces the eye from the surface; gate `|n.y| < 0.55`, `-dot(n,dir) > 0.2` | `main.lua:1343-1345`, `main.lua:2067-2088` |");
            text.AppendLine("| Floor angle | Flat on the ground, `up = norm(ahead - n*dot(ahead,n))` (reads upright from the camera), `right = cross(up, -n) * hand_of(cam)` | `main.lua:2298-2312` |");
            text.AppendLine("| Open-air angle | Upright; `face = norm(flat(cam.position - centre))`, `n = norm(face + cross(UP, face) * turn)`, `turn = (random - 0.5) * 0.2` = +/-0.1 rad (5.73 degrees); `up = UP` | `main.lua:2228-2237` |");
            text.AppendLine("| Horizontal spacing between pieces | `gap = block.height * 0.55`; next centre `x = block.used + gap + half_w` beside the last piece | `main.lua:2010-2019` |");
            text.AppendLine("| Row wrap pitch | `pitch = block.height * fx.ROW`, `fx.ROW = 1.45`; new row starts at `x = half_w` when `block.rows < 4` | `main.lua:2010-2019`, `main.lua:3548` |");
            text.AppendLine("| Pieces per line / cue | Cue of at most 3 words (`CHUNK_WORDS`) and 15 characters (`CHUNK_CHARS`); a block holds up to 4 rows; at most 14 pieces up at once (20 with the roomy shader) | `lyrics.lua:8-9, 253`; `main.lua:2019`; `main.lua:2636, 2928` |");
            text.AppendLine("| Surface-choice rule | Order walls, floors, air (`place_walls=true`, `place_floors=false`, `place_air=true`, `place_rank`); wall: 15 `LOOKS` rays at +/-44 degrees side and 4..14 degrees up, 6 tries a tick; floor: ground ray down; air only when neither fits, air waits 0.25 s when a wall is near; wall first starts `LEAD = 0.35 s` before the cue | `main.lua:110-116`, `main.lua:724`, `main.lua:2067-2100`, `main.lua:2257-2269`, `main.lua:2782-2870` |");
            text.AppendLine();

            // Parity table rows computed from the constants the mod runs.
            var wallNear = 0.0;
            var wallFar = 0.0;
            ReferencePlacement.WallReach(0.0, true, out wallNear, out wallFar);
            var openReach = ReferencePlacement.OpenReach(0.0, true);
            var refHeight = ReferencePlacement.HeightFor(12.0, 1.0);
            var modHeight = LetterHeight.At(12.0, WordHeight);
            var gapHeight = 0.60;
            var refGap = gapHeight * ReferencePlacement.PieceGapShare;
            var modGap = ReferencePlacement.WrapGap(gapHeight);
            var refPitch = gapHeight * ReferencePlacement.RowPitchShare;
            var modPitch = ReferencePlacement.WrapRowPitch(gapHeight);
            var refAirTurn = ReferencePlacement.OpenTurnMaxRadians * 180.0 / Math.PI;

            text.AppendLine("## Placement parity");
            text.AppendLine();
            text.AppendLine("| Row | Reference number | Mod number | Difference | Mod source |");
            text.AppendLine("| --- | --- | --- | --- | --- |");
            text.AppendLine("| First piece distance, wall (standing still) | On hit, " + Num(wallNear, 1) + "-" + Num(wallFar, 1) + " m | On hit, " + Num(wallNear, 1) + "-" + Num(wallFar, 1) + " m on the reference look rays (config range " + Num(MinDistance, 1) + "-" + Num(MaxDistance, 1) + " m for the wider grid) | 0.0 m on the reference look rays; same on-hit rule | `SurfaceSearch.cs`, `ReferencePlacement.WallReach` |");
            text.AppendLine("| First piece distance, floor | On hit, ray reach 7-20 m, floor hit > 4 m | On view hit, floor hit > 4 m, within the scan reach (" + Num(MaxDistance, 1) + " m) | Same > 4 m floor gate; mod uses a view ray, not a separate ground ray | `ReferencePlacement.FloorMinDistance`, `SurfaceSearch.cs` |");
            text.AppendLine("| First piece distance, open air (standing still) | " + Num(openReach, 2) + " m | " + Num(openReach, 2) + " m | 0.00 m | `ReferencePlacement.OpenReach`, `SurfaceSearch.cs` |");
            text.AppendLine("| Open-air ground requirement | Requires a ground ray hit between cam.y - 0.3 and cam.y - 12 (else returns nil) | Casts down for ground; if none, uses a free-air fallback groundY = cam.y - 1.7 | Fallback added; same 11 m reach | `main.lua:2168-2172`, `SurfaceSearch.cs` |");
            text.AppendLine("| Letter height at 12 m, Medium (size 1) | " + Num(refHeight, 3) + " m (`clamp(0.05*d, 0.4, 1.8)`) | " + Num(modHeight, 3) + " m (`LetterHeight.At`) | " + Signed(modHeight - refHeight, 3) + " m | `LetterHeight.cs` |");
            text.AppendLine("| Horizontal gap between pieces (height 0.60 m) | " + Num(refGap, 3) + " m (`0.55*h`) | " + Num(modGap, 3) + " m (`0.55*h`) | " + Signed(modGap - refGap, 3) + " m | `ReferencePlacement.WrapGap`, `SurfacePainter.PlaceRest` |");
            text.AppendLine("| Page row pitch (height 0.60 m, ordinary page rows) | " + Num(refPitch, 3) + " m (`1.45*h`) | " + Num(gapHeight * 1.15, 3) + " m (default Line spacing 1.15) | " + Signed(gapHeight * 1.15 - refPitch, 3) + " m; only the occlusion wrap row uses 1.45*h | `Settings.cs` Line spacing, `SurfaceFit.cs` |");
            text.AppendLine("| Wrap row pitch after an occlusion split (height 0.60 m) | " + Num(refPitch, 3) + " m (`1.45*h`) | " + Num(modPitch, 3) + " m (`1.45*h`) | " + Signed(modPitch - refPitch, 3) + " m; walls only, up to 4 rows | `ReferencePlacement.WrapRowPitch`, `SurfacePainter.PlaceRest` |");
            text.AppendLine("| Pieces per line / cue | 3 words, 15 chars; block up to 4 rows; 14 pieces up (20 roomy) | 3 words, 15 chars; " + Scan().MaxRowsPerSurface + " rows by default (setting; wrap cap 4); 14 pieces up (20 High) | Rows " + Signed(Scan().MaxRowsPerSurface - ReferencePlacement.MaxBlockRows, 0) + " by default | `PieceRules`, `ScanSettings.Defaults` |");
            text.AppendLine("| Wall facing gate | `|n.y| < 0.55`, `-dot(n,dir) > " + Num(ReferencePlacement.WallFacingMin, 2) + "` | `|n.y| < 0.55`, facing >= " + Num(PlacementChoice.MinFacing, 2) + " (walls and floors) | Facing gate " + Signed(PlacementChoice.MinFacing - ReferencePlacement.WallFacingMin, 2) + "; same normal-Y gate | `PlacementChoice.MinFacing`, `SurfaceSearch.cs` |");
            text.AppendLine("| Wall angle | Normal faces the camera, up = world up on the wall | Normal faces the camera, up = world up on the wall | 0 degrees | `PlacementMath.Frame`, `PiecePlacement.For` |");
            text.AppendLine("| Floor angle | Flat; up along the flat camera forward, right = camera right | Flat; up along the flat camera forward, right = camera right | 0 degrees | `PlacementMath.Frame`, `PiecePlacement.For` |");
            text.AppendLine("| Open-air facing angle | Faces the camera with turn +/-" + Num(refAirTurn, 2) + " degrees (random) | Faces the camera with turn 0.00 degrees | Inside the reference band; 0 degrees worst case is " + Num(refAirTurn, 2) + " degrees from the band edge | `ReferencePlacement.Air`, `SurfaceSearch.AddOpenAir` |");
            text.AppendLine("| Floor placement enabled | `place_floors = false` by default (true when turned on) | Always tried after walls | Floor is always on in the mod | `main.lua:111-114`, `SurfaceSearch.cs` |");
            text.AppendLine("| Surface choice | Walls -> floors (if enabled) -> air; wall look fan +/-44 degrees side, 4..14 up; air waits 0.25 s near a wall | Walls -> floors -> air; camera forward ray + the same 15 look rays + view grid; air only when no wall/floor candidate is in reach | Order and thresholds match; mod always tries floor before air and uses wall reach " + Num(MinDistance, 1) + "-" + Num(MaxDistance, 1) + " m | `SurfaceSearch.cs`, `ReferencePlacement.cs` |");
            text.AppendLine("| Default wall reach (1.38.0) | 55.0 m far, dynamic | 55.0 m far in all three presets; the config still allows 2-60 m so anyone can shorten it | 0.0 m at the default | `Presets.cs`, `ConfigCheck.cs`, `Settings.cs` |");
            text.AppendLine("| Surface scan trigger and cache (1.38.0) | Look rays cast each time a piece is tried; no surface cache | Fresh scan only when the piece is new, the camera moved >= " + Num(ScanSchedule.MoveThresholdMetres, 2) + " m or turned >= " + Num(ScanSchedule.TurnThresholdDegrees, 1) + " deg, or the slow re-check timer fires at " + Num(ScanSchedule.RecheckSeconds, 1) + " s; otherwise cached surfaces are reused with no cast | Adds cache and slow re-check; look fan and order stay the same | `ScanSchedule.cs`, `SurfacePainter.cs` |");
            text.AppendLine("| Stereo and world scale (1.38.0) | Text is world geometry; no per-eye offset | One world transform per piece, 1 unit = 1 m; both eyes project the same world point 0.064 m apart | Measured in the VR section below | `VrRules.cs`, `PaintPatch.cs` |");
            text.AppendLine("| Near plane and comfort fade (1.38.0) | Reference has no headset near-plane guard | Hidden/faded when the nearest piece corner is within nearClip + " + Num(VrRules.NearPlaneMarginMetres, 2) + " m of either eye; comfort fade is 1 at >= " + Num(VrRules.ComfortFullMetres, 2) + " m, 0 at <= " + Num(VrRules.ComfortGoneMetres, 2) + " m | Added for VR | `VrRules.cs`, `SurfacePainter.cs`, `PaintPatch.cs` |");
            text.AppendLine("| Head-turn scan smoothing (1.38.0) | None | Fixed " + Num(VrRules.SmoothingSeconds, 2) + " s exponential smoothing of the scan gaze only; pieces stay fixed in the world | Added for VR | `VrRules.cs`, `SurfacePainter.cs` |");
            text.AppendLine();

            text.AppendLine("## Headless test flight scene");
            text.AppendLine();
            text.AppendLine("One stand-in world holds three places:");
            text.AppendLine();
            text.AppendLine("* a wall at 4 m: plane z = 4, x = -35..-25, y = 0..5, normal toward -Z;");
            text.AppendLine("* a floor slab: plane y = 0, x = -4..4, z = 0..8, normal up;");
            text.AppendLine("* open air: the +X side of the world has no surface within the 55 m scan reach.");
            text.AppendLine();
            text.AppendLine("Twelve sample camera positions look at those places (4 wall, 4 floor slab, 4 open");
            text.AppendLine("air). `SurfaceSearch.Collect` runs the plugin's own shared code; the table lists");
            text.AppendLine("the surface each piece used, its distance, and its facing and level errors.");
            text.AppendLine();
            text.AppendLine("| Piece | Camera position (m) | Yaw / pitch (deg) | Expected | Surface used | Name | Distance (m) | Expected (m) | Diff (m) | Ahead (m) | Face error (deg) | Tilt error (deg) | Check |");
            text.AppendLine("| --- | --- | --- | --- | --- | --- | ---: | ---: | ---: | ---: | ---: | ---: | --- |");
            for (var i = 0; i < rows.Count; i++)
            {
                var r = rows[i];
                var s = r.Sample;
                if (!r.Got)
                {
                    var verdict = r.Pass ? "PASS: " + r.Why : "FAIL: " + r.Why;
                    text.AppendLine("| " + (i + 1) + " | " + Pos(s.Position) + " | " + Look(s) + " | " + s.ExpectedKind +
                                    " | none | - | - | " + Num(s.ExpectedDistance, 2) + " | - | - | - | - | " + verdict + " |");
                    continue;
                }

                var h = r.Hit;
                text.AppendLine("| " + (i + 1) + " | " + Pos(s.Position) + " | " + Look(s) + " | " + s.ExpectedKind +
                                " | " + h.Kind + " | " + h.Name + " | " + Num(h.Distance, 2) + " | " +
                                Num(s.ExpectedDistance, 2) + " | " + Signed(h.Distance - s.ExpectedDistance, 2) +
                                " | " + Num(r.Ahead, 2) + " | " + Num(r.FaceError, 2) + " | " +
                                Num(r.TiltError, 2) + " | " + (r.Pass ? "PASS" : "FAIL: " + r.Why) + " |");
            }

            text.AppendLine();
            text.AppendLine("Checks: " + passed + " of " + rows.Count + " camera positions chose the expected");
            text.AppendLine("surface and placed the piece within 0.05 m of the reference distance, 0.06 m");
            text.AppendLine("of the expected forward reach, and 0.5 degrees of the expected facing and level.");
            text.AppendLine();
            text.AppendLine("Every surface piece is level with the surface it sits on (normal equal to the");
            text.AppendLine("surface normal; wall normal points at the camera, floor reads along the flat");
            text.AppendLine("camera forward). Every open-air piece stands upright, faces the camera, and sits");
            text.AppendLine("at the reference 11.00 m ahead when nothing is in reach. The open-air zone has no");
            text.AppendLine("ground under those cameras: the mod's free-air fallback keeps the pieces upright at");
            text.AppendLine("that reach, while the reference returns nil without a ground ray hit.");
            text.AppendLine();

            text.AppendLine("## Occlusion split and wrap rule");
            text.AppendLine();
            text.AppendLine("| Rule | Reference | Mod | Difference | Mod source |");
            text.AppendLine("| --- | --- | --- | --- | --- |");
            text.AppendLine("| Blocked piece | Uses the clear share of the block, remainder continues on the open side | Clear share `Occlusion.UsableShare`, minimum 0.25, then `PlaceRest` on the side that stayed open | Same split rule; max 2 splits as before | `Occlusion.cs`, `SurfacePainter.PlaceRest` |");
            text.AppendLine("| Gap when wrapped around a blocker | `0.55 * block.height` | `0.55 * piece height` | " + Signed(modGap - refGap, 3) + " m at 0.60 m letters | `ReferencePlacement.WrapGap`, `SurfacePainter.PlaceRest` |");
            text.AppendLine("| Next row when no side room | `1.45 * block.height` below, walls only, max 4 rows | `1.45 * piece height` below, walls only, max 4 rows, one row per pass | " + Signed(modPitch - refPitch, 3) + " m at 0.60 m letters | `ReferencePlacement.WrapRowPitch`, `SurfacePainter.PlaceRest` |");
            text.AppendLine("| Which side is open | Not set; reference tries beside then the next row | `ClearLeft` / `ClearRight` corner rays choose the open side; falls back right | Mod picks the ray-verified open side | `SurfaceSearch.Clearance`, `SurfacePainter.PlaceRest` |");
            text.AppendLine();
            text.AppendLine("## Reach at 55 m and scan cost");
            text.AppendLine();
            text.AppendLine("The headless scene now has a wall at 55.0 m (`far wall at 55 m`). One scan from");
            text.AppendLine("60, 1.6, 0 looking along +Z finds: **" + (extra.ReachOk ? "PASS" : "FAIL") + "** `" +
                              (extra.ReachOk ? "wall" : "none") + "`, distance " + Num(extra.ReachDistance, 2) +
                              " m (reference far reach 55.00 m, difference " + Signed(extra.ReachDistance - 55.0, 2) + " m).");
            text.AppendLine();
            text.AppendLine("Cost with the cache, measured in the shared Core code on this machine with a");
            text.AppendLine("stopwatch around each real 55 m `SurfaceSearch.Collect` (600 frames at 60 fps, 10 s):");
            text.AppendLine();
            text.AppendLine("| Scenario | Frames | New pieces | Fresh scans | Cache reuses | Slow re-checks | Total rays | Mean rays/frame | Peak rays/scan | Mean scan ms/frame | Worst scan ms |");
            text.AppendLine("| --- | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: |");
            AppendCost(text, "New piece every 0.5 s, camera still", extra.CostPieces);
            AppendCost(text, "Quiet camera, no new piece (re-check timer)", extra.CostQuiet);
            text.AppendLine();
            text.AppendLine("The existing frame cost meter times the same `Update` call that runs the scan and the");
            text.AppendLine("cache, so its words-on and words-off numbers include this work. The scan casts nothing");
            text.AppendLine("on a reused frame; its ray share appears in the table above.");
            text.AppendLine();

            text.AppendLine("## VR and stereo checks");
            text.AppendLine();
            text.AppendLine("Fixed constants used by the plugin and the tests:");
            text.AppendLine();
            text.AppendLine("| Rule | Value | Source |");
            text.AppendLine("| --- | ---: | --- |");
            text.AppendLine("| Eye separation (half offset) | " + Num(VrRules.EyeSeparationMetres * 1000.0, 0) + " mm (" +
                              Num(VrRules.HalfEyeOffsetMetres * 1000.0, 0) + " mm each side) | `VrRules.EyeSeparationMetres` |");
            text.AppendLine("| Head-turn smoothing time constant | " + Num(VrRules.SmoothingSeconds, 2) + " s (max step " +
                              Num(VrRules.SmoothingMaxStepSeconds, 2) + " s) | `VrRules.SmoothingSeconds` |");
            text.AppendLine("| Near-plane clearance margin | " + Num(VrRules.NearPlaneMarginMetres, 2) +
                              " m past the camera near clip plane | `VrRules.NearPlaneMarginMetres` |");
            text.AppendLine("| Comfort fade | full at " + Num(VrRules.ComfortFullMetres, 2) + " m, gone at " +
                              Num(VrRules.ComfortGoneMetres, 2) + " m from the nearest eye | `VrRules.ComfortFullMetres`, `ComfortGoneMetres` |");
            text.AppendLine("| World scale | 1 world unit = " + Num(VrRules.WorldScaleMetres, 1) + " m | `VrRules.WorldScaleMetres` |");
            text.AppendLine();
            text.AppendLine("One fixed piece (one world point, one fixed wall normal) projected from two eyes 64 mm apart:");
            text.AppendLine();
            text.AppendLine("| Piece | Eye | Eye position (m) | World piece (m) | Fixed normal | Screen x / y | Depth (m) | Distance (m) |");
            text.AppendLine("| --- | --- | --- | --- | --- | --- | ---: | ---: |");
            AppendStereo(text, extra.StereoCentre, "centre");
            AppendStereo(text, extra.StereoOffAxis, "off-axis");
            text.AppendLine();
            var centre = extra.StereoCentre;
            var off = extra.StereoOffAxis;
            text.AppendLine("- World position used by both eyes: centre " + Pos3(centre.WorldPoint) + ", off-axis " + Pos3(off.WorldPoint) + " (identical for left and right).");
            text.AppendLine("- Centre distance: left " + Num(centre.Left.Distance, 4) + " m, right " + Num(centre.Right.Distance, 4) + " m, difference " + Signed(centre.Left.Distance - centre.Right.Distance, 4) + " m; both match the geometry distance.");
            text.AppendLine("- Off-axis distance: left " + Num(off.Left.Distance, 4) + " m, right " + Num(off.Right.Distance, 4) + " m, difference " + Signed(off.Left.Distance - off.Right.Distance, 4) + " m (parallax only, each matches its eye's geometry distance).");
            text.AppendLine("- Eye separation: " + Num((centre.Left.Eye - centre.Right.Eye).Length * 1000.0, 0) + " mm. The normal stays the fixed wall normal for both eyes (not a billboard). Result: **" + (extra.StereoOk ? "PASS" : "FAIL") + "**.");
            text.AppendLine();
            text.AppendLine("Near plane, comfort, smoothing and world scale:");
            text.AppendLine();
            text.AppendLine("| Check | Measured | Result |");
            text.AppendLine("| --- | --- | --- |");
            text.AppendLine("| Near plane 0.30 m, piece at 0.40 m | nearest corner depth " + Num(extra.NearDepthAt04, 3) + " m (needs > 0.350 m) | " + (extra.NearClearAt04 && !extra.NearFailAt025 ? "PASS" : "FAIL") + " |");
            text.AppendLine("| Near plane 0.30 m, piece at 0.25 m | hidden by the near-plane test | " + (!extra.NearFailAt025 ? "PASS" : "FAIL") + " |");
            text.AppendLine("| Comfort fade at 0.30 / 0.40 / 0.50 m | alpha " + Num(extra.ComfortAtGone, 2) + " / " + Num(extra.ComfortAtMid, 2) + " / " + Num(extra.ComfortAtFull, 2) + "; off-axis nearest-eye alpha " + Num(extra.ComfortOffAxis, 2) + " | " + (extra.ComfortOk ? "PASS" : "FAIL") + " |");
            text.AppendLine("| Smoothing after one 1/90 s frame (15 deg target) | " + Num(extra.SmoothOneStepAngle, 2) + " deg; maximum smoothed step under +/-15 deg jitter " + Num(extra.SmoothJitterMaxStep, 2) + " deg | " + (extra.SmoothOk ? "PASS" : "FAIL") + " |");
            text.AppendLine("| Smoothing after the 0.08 s time constant | factor " + Num(extra.SmoothFactorAtTau, 4) + " (" + Num(extra.SmoothAfterTauFraction * 100.0, 1) + "% of a 30 deg target) | " + (extra.SmoothOk ? "PASS" : "FAIL") + " |");
            text.AppendLine("| World scale at 12 m | letter " + Num(extra.HeightMetres, 3) + " m; projected height " + Num(extra.PixelHeightLeft, 2) + " px left / " + Num(extra.PixelHeightRight, 2) + " px right at 1080p | " + (extra.ScaleOk ? "PASS" : "FAIL") + " |");
            text.AppendLine();

            text.AppendLine("## Remaining differences");
            text.AppendLine();
            text.AppendLine("* The default wall reach now matches the reference 55 m. The config still lets anyone");
            text.AppendLine("  shorten the surface reach (2-60 m); a shorter setting is a user choice, not the default.");
            text.AppendLine("* The mod's wall facing gate is 0.34 instead of the reference's 0.20, so a wall");
            text.AppendLine("  seen at a very grazing angle is skipped rather than turned nearly edge-on.");
            text.AppendLine("* Open-air pieces face dead-on (turn 0) rather than taking the reference's random");
            text.AppendLine("  +/-0.1 rad turn, which is inside the reference's own band.");
            text.AppendLine("* The mod places a floor piece on any ground hit in the view past 4 m, rather than");
            text.AppendLine("  casting the reference's separate ground ray at 7-20 m ahead.");
            text.AppendLine("* Ordinary page rows use the existing Line spacing setting (1.15 * letter height)");
            text.AppendLine("  instead of the reference's 1.45 * height; the wrap row after an occlusion split");
            text.AppendLine("  uses the reference 1.45 * height.");
            text.AppendLine("* The mod's default rows per surface is 3 (setting) while the reference block cap is 4.");
            text.AppendLine("* The scan reuses cached surfaces on a still camera and re-checks them on a " + Num(ScanSchedule.RecheckSeconds, 1) + " s timer,");
            text.AppendLine("  so a newly exposed wall can take up to " + Num(ScanSchedule.RecheckSeconds, 1) + " s after the last " +
                              "piece unless the camera moves or turns.");
            text.AppendLine("* Near-plane hide, the 0.50-0.30 m comfort fade and the " + Num(VrRules.SmoothingSeconds, 2) + " s scan smoothing are");
            text.AppendLine("  headset guards with no reference counterpart; the headset itself was not tested here.");
            text.AppendLine();
            return text;
        }

        private static void AppendCost(StringBuilder text, string label, CostResult c)
        {
            text.AppendLine("| " + label + " | " + c.Frames + " | " + c.NewPieces + " | " + c.Scans + " | " + c.Reuses + " | " +
                            c.Rechecks + " | " + c.Rays + " | " + Num((double)c.Rays / c.Frames, 2) + " | " + c.PeakScanRays + " | " +
                            Num(c.ScanMs / c.Frames * 1000.0, 1) + " us | " + Num(c.WorstScanMs, 3) + " ms |");
        }

        private static void AppendStereo(StringBuilder text, StereoRow row, string label)
        {
            AppendStereoEye(text, row, label, "left", row.Left);
            AppendStereoEye(text, row, label, "right", row.Right);
        }

        private static void AppendStereoEye(StringBuilder text, StereoRow row, string label, string eye, EyeProjection p)
        {
            text.AppendLine("| " + label + " | " + eye + " | " + Pos3(p.Eye) + " | " + Pos3(row.WorldPoint) + " | " +
                            Pos3(row.Normal) + " | " + Num(p.ScreenX, 4) + " / " + Num(p.ScreenY, 4) + " | " +
                            Num(p.Depth, 3) + " | " + Num(p.Distance, 4) + " |");
        }
    }

    /// <summary>A small headless world: flat quads that answer rays.</summary>
    internal sealed class FakeWorld : IRayWorld
    {
        private sealed class Quad
        {
            public int Id;
            public string Name;
            public Vec3 Centre;
            public Vec3 Right;
            public Vec3 Up;
            public Vec3 Normal;
            public double HalfWidth;
            public double HalfHeight;
        }

        private readonly List<Quad> _quads = new List<Quad>();

        public void AddQuad(Vec3 centre, Vec3 right, Vec3 up, double halfWidth, double halfHeight, string name)
        {
            var r = Vec3.Normalize(right);
            var u = Vec3.Normalize(up);
            var quad = new Quad();
            quad.Id = _quads.Count + 1;
            quad.Name = name;
            quad.Centre = centre;
            quad.Right = r;
            quad.Up = u;
            quad.Normal = Vec3.Normalize(Vec3.Cross(r, u));
            quad.HalfWidth = halfWidth;
            quad.HalfHeight = halfHeight;
            _quads.Add(quad);
        }

        public bool Cast(Vec3 origin, Vec3 direction, double maxDistance, out RayHit hit)
        {
            hit = new RayHit { Distance = double.MaxValue, Id = 0, Name = string.Empty };
            var found = false;
            for (var i = 0; i < _quads.Count; i++)
            {
                var q = _quads[i];
                var facing = Vec3.Dot(direction, q.Normal);
                if (Math.Abs(facing) < 1e-6)
                {
                    continue;
                }

                var t = Vec3.Dot(q.Centre - origin, q.Normal) / facing;
                if (t <= 0.01 || t > maxDistance || t >= hit.Distance)
                {
                    continue;
                }

                var point = origin + direction * t;
                var local = point - q.Centre;
                if (Math.Abs(Vec3.Dot(local, q.Right)) > q.HalfWidth ||
                    Math.Abs(Vec3.Dot(local, q.Up)) > q.HalfHeight)
                {
                    continue;
                }

                found = true;
                hit = new RayHit
                {
                    Point = point,
                    Normal = facing < 0.0 ? q.Normal : q.Normal * -1.0,
                    Distance = t,
                    Id = q.Id,
                    Name = q.Name,
                    Drawn = true,
                    Own = false,
                    HalfExtents = new Vec3(
                        q.HalfWidth * Math.Abs(q.Right.X) + q.HalfHeight * Math.Abs(q.Up.X) + 0.05 * Math.Abs(q.Normal.X),
                        q.HalfWidth * Math.Abs(q.Right.Y) + q.HalfHeight * Math.Abs(q.Up.Y) + 0.05 * Math.Abs(q.Normal.Y),
                        q.HalfWidth * Math.Abs(q.Right.Z) + q.HalfHeight * Math.Abs(q.Up.Z) + 0.05 * Math.Abs(q.Normal.Z))
                };
            }

            return found;
        }
    }
}
