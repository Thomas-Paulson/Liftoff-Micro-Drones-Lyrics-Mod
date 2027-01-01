using System;
using System.Collections.Generic;
using System.IO;
using LiftoffLyrics.Core;

namespace LiftoffLyrics.Tests
{
    /// <summary>
    /// 1.161.88 round 46: the surface scan on a heavy map. The word scan casts a grid of rays
    /// across the view. On a heavy wall many grid rays land on the same wall close to a sample
    /// already kept, and each one ran the 12 curve probes (FlatHalfWidth) before the repeat
    /// check threw it away. VectorHit now drops a repeat inside the least spacing of the repeat
    /// rule before the curve probes run. On a hall of wall panels the word scan casts 633 fewer
    /// curve probes per scan (1197 to 564) and 29 percent fewer rays in all (2172 to 1539),
    /// with the exact same chosen spot.
    /// </summary>
    internal static class RoundFortySixScanCostCheck
    {
        public static void Run()
        {
            Program.Section("round 46 surface scan cost on a heavy map (1.161.88)");
            var font = TrueTypeFont.Load(Path.Combine("tools", "fonts", "ArchivoBlack-Regular.ttf"));
            Program.Check(font != null, "the real font loads for the 1.161.88 heavy map scan cost check");
            if (font == null)
            {
                return;
            }

            var settings = ScanSettings.Defaults();
            var preset = Presets.Default;
            settings.MinDistance = preset.MinDistance;
            settings.MaxDistance = preset.MaxDistance;
            settings.SurfaceMargin = 0.15;
            settings.MaxBlockWidth = preset.MaxBlockWidth;
            settings.MinBlockWidth = 0.55;
            settings.RowHeight = preset.RowHeight;
            settings.WordHeight = preset.WordHeight;
            settings.LineSpacing = preset.RowHeight / preset.WordHeight;
            settings.MaxRowsPerSurface = 3;
            settings.ViewAngleDegrees = 110.0;
            settings.CurveFlatness = 0.05;
            settings.RaysPerSecond = 600.0;
            settings.MaxSampleRays = 96;
            settings.KeptCandidates = 10;
            var rules = PlacementRules.ForPreset(preset, settings.MinDistance, settings.MaxDistance,
                settings.RowHeight);
            rules.MinClear = 1.0;
            IWordMeasure measure = new FontWordMeasure(font, settings.WordHeight);
            var room = new PanelHall();
            var view = ScanView.Make(PanelHall.CameraPosition, PanelHall.CameraForward, Vec3.Up,
                60.0, 16.0 / 9.0);

            int chosenCasts;
            int chosenCurve;
            bool hasChosen;
            SurfaceHitData chosen;
            ScanChosen(settings, rules, room, view, measure, "on", out chosenCasts, out chosenCurve,
                out hasChosen, out chosen);

            Program.Check(hasChosen && chosen.ColliderId == 10 &&
                          Math.Abs(chosen.Point.X - 0.9408671053460561) < 1e-9 &&
                          Math.Abs(chosen.Point.Y - 3.110783216303167) < 1e-9 &&
                          Math.Abs(chosen.Point.Z - 6.459555633386962) < 1e-9 &&
                          Math.Abs(chosen.SurfacePoint.X - 0.9408671053460561) < 1e-9 &&
                          Math.Abs(chosen.SurfacePoint.Y - 3.110783216303167) < 1e-9 &&
                          Math.Abs(chosen.SurfacePoint.Z - 6.5) < 1e-9 &&
                          Math.Abs(chosen.WordScore - 0.9031146674247313) < 1e-9,
                "1.161.88: the heavy map scan keeps the exact same chosen spot and score (panel 4, score " +
                (hasChosen ? chosen.WordScore.ToString("0.000000", System.Globalization.CultureInfo.InvariantCulture) : "none") + ")");

            Program.Check(chosenCurve <= 700 && chosenCasts <= 1700,
                "1.161.88: a repeat landmark on the same wall is dropped before its curve probes run " +
                "(curve probes " + chosenCurve + " <= 700, all casts " + chosenCasts + " <= 1700; before the fix 1197 and 2172)");

            int rejectedCasts;
            int rejectedCurve;
            bool hasRejected;
            SurfaceHitData rejected;
            ScanChosen(settings, rules, room, view, measure, "calm", out rejectedCasts, out rejectedCurve,
                out hasRejected, out rejected);

            Program.Check(!hasRejected && rejectedCurve <= 700 && rejectedCasts <= 1500,
                "1.161.88: a word that fits no panel is still refused with the same rule and casts no repeat curve probes " +
                "(curve probes " + rejectedCurve + " <= 700, all casts " + rejectedCasts + " <= 1500; before the fix 1197 and 1954)");
        }

        private static void ScanChosen(ScanSettings settings, PlacementRules rules, IRayWorld room, ScanView view,
            IWordMeasure measure, string word, out int casts, out int curve, out bool hasChosen,
            out SurfaceHitData chosen)
        {
            var query = new WordQuery
            {
                Word = word,
                Measure = measure,
                BaseWordHeight = settings.WordHeight,
                Style = WorldStyle.Neon,
                PlacedBoxes = new List<ScreenBox>(),
                AllowSplit = false,
                MinReadableCapShare = 0.018,
                EyeLevelRange = 2.0,
                NoShrink = true
            };
            var hits = new List<SurfaceHitData>();
            var world = new CountingWorld(room, view.Position);
            var search = new SurfaceSearch(settings);
            search.Collect(view, world, new List<Vec3>(), new LinePlacement(), rules, 0, 1,
                10.0, hits, null, 0.0, null, null, query);
            casts = world.Casts;
            curve = world.CurveCasts;
            hasChosen = hits.Count > 0;
            chosen = hasChosen ? hits[0] : new SurfaceHitData();
        }

        /// <summary>Counts every cast, and the curve probes of FlatHalfWidth (reach 1.0, not from the eye).</summary>
        private sealed class CountingWorld : IRayWorld
        {
            private readonly IRayWorld _inner;
            private readonly Vec3 _eye;
            public int Casts;
            public int CurveCasts;

            public CountingWorld(IRayWorld inner, Vec3 eye)
            {
                _inner = inner;
                _eye = eye;
            }

            public bool Cast(Vec3 origin, Vec3 direction, double maxDistance, out RayHit hit)
            {
                Casts++;
                if (maxDistance == 1.0 && (origin - _eye).Length > 1e-9)
                {
                    CurveCasts++;
                }

                return _inner.Cast(origin, direction, maxDistance, out hit);
            }
        }

        /// <summary>
        /// A heavy map: a wide hall whose front wall is a row of eight narrow wall panels,
        /// each its own collider, so many grid rays land on the same wall.
        /// </summary>
        private sealed class PanelHall : IRayWorld
        {
            public const double CeilingY = 4.0;
            public static readonly Vec3 CameraPosition = new Vec3(0.0, 1.7, -1.5);
            public static readonly Vec3 CameraForward = new Vec3(0.0, 0.0, 1.0);

            private sealed class Quad
            {
                public int Id;
                public Vec3 Centre, Right, Up, Normal;
                public double HalfWidth, HalfHeight;
                public string Name;
            }

            private readonly List<Quad> _quads = new List<Quad>();
            private int _nextId = 1;

            public PanelHall()
            {
                AddQuad(new Vec3(0, CeilingY, 0), new Vec3(1, 0, 0), new Vec3(0, 0, 1), 8, 12, "floor");
                AddQuad(new Vec3(0, CeilingY, 0), new Vec3(1, 0, 0), new Vec3(0, 0, -1), 8, 12, "ceiling");
                AddQuad(new Vec3(-8, CeilingY * 0.5, 0), new Vec3(0, 0, 1), new Vec3(0, 1, 0), 12, CeilingY * 0.5, "left wall");
                AddQuad(new Vec3(8, CeilingY * 0.5, 0), new Vec3(0, 0, -1), new Vec3(0, 1, 0), 12, CeilingY * 0.5, "right wall");
                AddQuad(new Vec3(0, CeilingY * 0.5, 10), new Vec3(-1, 0, 0), new Vec3(0, 1, 0), 8, CeilingY * 0.5, "back wall");
                for (var i = 0; i < 8; i++)
                {
                    var x = -5.6 + i * 1.6;
                    AddQuad(new Vec3(x, CeilingY * 0.5, 6.5), new Vec3(1, 0, 0), new Vec3(0, 1, 0), 0.8,
                        CeilingY * 0.5, "panel " + i);
                }
            }

            private void AddQuad(Vec3 centre, Vec3 right, Vec3 up, double halfWidth, double halfHeight,
                string name)
            {
                var r = Vec3.Normalize(right);
                var u = Vec3.Normalize(up);
                _quads.Add(new Quad
                {
                    Id = _nextId++,
                    Centre = centre,
                    Right = r,
                    Up = u,
                    Normal = Vec3.Normalize(Vec3.Cross(r, u)) * -1.0,
                    HalfWidth = halfWidth,
                    HalfHeight = halfHeight,
                    Name = name
                });
            }

            public bool Cast(Vec3 origin, Vec3 direction, double maxDistance, out RayHit hit)
            {
                hit = new RayHit { Distance = double.MaxValue, Name = string.Empty };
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
}
