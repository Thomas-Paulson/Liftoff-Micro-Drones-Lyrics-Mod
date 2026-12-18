using System;
using System.Collections.Generic;
using System.IO;
using LiftoffLyrics.Core;

namespace LiftoffLyrics.Tests
{
    /// <summary>
    /// 1.81.0 offline checks for deliberate local placement: 15 m reach, 60 degree view
    /// limit, nearest-centre choice, a small set of nearby surfaces, freed spot reuse
    /// after a fade, live spot blocking, and no behind, far or unseen wall spots.
    /// </summary>
    internal static class LocalPlacementCheck
    {
        public static void Run()
        {
            Program.Section("local placement: 15 m, 60 deg, centre first, spot reuse, no sharing");

            CheckLimits();
            var font = TrueTypeFont.Load(Path.Combine("tools", "fonts", "ArchivoBlack-Regular.ttf"));
            Program.Check(font != null, "the real font loads for the local placement checks");
            if (font == null)
            {
                return;
            }

            CheckFrontAndRange(font);
            CheckNearestCentre(font);
            CheckSpotReuse(font);
            CheckBehindAndFar(font);
            CheckWiring();
        }

        private static void CheckLimits()
        {
            Program.Check(Math.Abs(LocalPlacement.MaxDistanceMetres - 15.0) < 1e-9 &&
                          Math.Abs(LocalPlacement.MaxViewAngleDegrees - 60.0) < 1e-9 &&
                          Math.Abs(LocalPlacement.SpotRadiusMetres - 1.2) < 1e-9,
                "local limits are 15 m reach, 60 deg from view and a 1.2 m held spot radius");
            Program.Check(LocalPlacement.MaxNearbySurfaces >= 3 &&
                          LocalPlacement.MaxNearbySurfaces <= 6 &&
                          LocalPlacement.MaxSamplesPerSurface >= 1 &&
                          LocalPlacement.MaxSamplesPerSurface < LocalPlacement.MaxNearbySurfaces,
                "the scan keeps a small set of nearby surface samples (max " +
                LocalPlacement.MaxNearbySurfaces + ", " +
                LocalPlacement.MaxSamplesPerSurface + " per surface)");
            Program.Check(Math.Abs(LocalPlacement.Reach(200.0) - 15.0) < 1e-9 &&
                          Math.Abs(LocalPlacement.Reach(8.0) - 8.0) < 1e-9,
                "a far configured maximum is clamped to 15 m and a smaller setting stays smaller");
        }

        private static void CheckFrontAndRange(TrueTypeFont font)
        {
            var measure = new FontWordMeasure(font, 0.35);
            var view = ScanView.Make(new Vec3(0.0, 1.7, 0.0), new Vec3(0.0, 0.0, 1.0),
                Vec3.Up, 60.0, 16.0 / 9.0);
            var settings = BuildSettings();
            var rules = BuildRules(settings);

            var room = new FakeSurfaceRoom();
            room.Quad(new Vec3(0.0, 2.0, 8.0), new Vec3(1, 0, 0), new Vec3(0, 1, 0),
                5.0, 3.0, "front wall", "wall");
            var hits = Search(settings, rules, room, view, "local", measure, new List<Vec3>());
            var allLocal = hits.Count > 0;
            for (var i = 0; i < hits.Count; i++)
            {
                var hit = hits[i];
                if (hit.Along <= 0.0 || hit.Distance < 1.0 ||
                    hit.Distance > LocalPlacement.MaxDistanceMetres + 1e-6 ||
                    LocalPlacement.ViewAngle(view, hit.Point) >
                    LocalPlacement.MaxViewAngleDegrees + 1e-6)
                {
                    allLocal = false;
                }
            }

            Program.Check(allLocal,
                "a valid nearby front wall gives a word in front and within the 15 m local reach" +
                (hits.Count > 0 ? " (" + hits[0].Distance.ToString("0.00") + " m, " +
                                  LocalPlacement.ViewAngle(view, hits[0].Point).ToString("0.0") + " deg)" : string.Empty));

            var farRoom = new FakeSurfaceRoom();
            farRoom.Quad(new Vec3(0.0, 2.0, 35.0), new Vec3(1, 0, 0), new Vec3(0, 1, 0),
                12.0, 6.0, "far wall", "wall");
            var farHits = Search(settings, rules, farRoom, view, "local", measure, new List<Vec3>());
            Program.Check(farHits.Count == 0, "a wall 35 m ahead gets no normal word (local max 15 m)");

            var mixed = new FakeSurfaceRoom();
            mixed.Quad(new Vec3(0.0, 2.0, 35.0), new Vec3(1, 0, 0), new Vec3(0, 1, 0),
                12.0, 6.0, "far centre wall", "wall");
            mixed.Quad(new Vec3(4.5, 2.0, 8.0), new Vec3(1, 0, 0), new Vec3(0, 1, 0),
                2.0, 2.5, "near side wall", "wall");
            var side = mixed.Find("near side wall");
            var mixedHits = Search(settings, rules, mixed, view, "local", measure, new List<Vec3>());
            var nearWon = mixedHits.Count > 0;
            for (var i = 0; i < mixedHits.Count; i++)
            {
                if (mixedHits[i].ColliderId != side.Id ||
                    mixedHits[i].Distance > LocalPlacement.MaxDistanceMetres + 1e-6)
                {
                    nearWon = false;
                }
            }

            Program.Check(nearWon,
                "the scan uses the nearby side wall when the only centre wall is 35 m away");
        }

        private static void CheckNearestCentre(TrueTypeFont font)
        {
            var measure = new FontWordMeasure(font, 0.35);
            var view = ScanView.Make(new Vec3(0.0, 1.7, 0.0), new Vec3(0.0, 0.0, 1.0),
                Vec3.Up, 60.0, 16.0 / 9.0);
            var settings = BuildSettings();
            var rules = BuildRules(settings);

            var room = new FakeSurfaceRoom();
            room.Quad(new Vec3(0.0, 2.0, 9.0), new Vec3(1, 0, 0), new Vec3(0, 1, 0),
                1.6, 3.0, "centre wall", "wall");
            room.Quad(new Vec3(4.2, 2.0, 7.0), new Vec3(1, 0, 0), new Vec3(0, 1, 0),
                1.5, 3.0, "side wall", "wall");
            var centre = room.Find("centre wall");
            var hits = Search(settings, rules, room, view, "near", measure, new List<Vec3>());
            var centreAngle = LineSpotRules.AngleDegrees(view.Position, view.Forward,
                new Vec3(0.0, 1.7, 9.0));
            var sideAngle = LineSpotRules.AngleDegrees(view.Position, view.Forward,
                new Vec3(4.2, 1.7, 7.0));
            Program.Check(hits.Count > 0 && hits[0].ColliderId == centre.Id &&
                          LocalPlacement.ViewAngle(view, hits[0].Point) <=
                          LocalPlacement.ViewAngle(view, new Vec3(4.2, 1.7, 7.0)) + 1e-6,
                "the free spot nearest the centre of view wins over a closer side wall (" +
                centreAngle.ToString("0.0") + " deg centre vs " + sideAngle.ToString("0.0") +
                " deg side)");

            // Every valid candidate is in nearest-centre order, not score order.
            SearchWithSearch(settings, rules, room, view, "near", measure, new List<Vec3>(),
                out var search);
            var candidates = search.LastWordCandidates;
            var sorted = true;
            var previous = -1.0;
            for (var i = 0; i < candidates.Count; i++)
            {
                var angle = LocalPlacement.ViewAngle(view, candidates[i].Hit.Point);
                if (previous >= 0.0 && angle < previous - 1e-6)
                {
                    sorted = false;
                }

                previous = angle;
            }

            Program.Check(candidates.Count > 0 && sorted,
                "valid local candidates are ordered nearest the centre of view (" +
                candidates.Count + " candidate(s))");
        }

        private static void CheckSpotReuse(TrueTypeFont font)
        {
            var measure = new FontWordMeasure(font, 0.35);
            var view = ScanView.Make(new Vec3(0.0, 1.7, 0.0), new Vec3(0.0, 0.0, 1.0),
                Vec3.Up, 60.0, 16.0 / 9.0);
            var settings = BuildSettings();
            var rules = BuildRules(settings);
            var room = new FakeSurfaceRoom();
            room.Quad(new Vec3(0.0, 2.0, 8.0), new Vec3(1, 0, 0), new Vec3(0, 1, 0),
                6.0, 3.5, "wall", "wall");

            var taken = new List<Vec3>();
            var first = Search(settings, rules, room, view, "go", measure, taken);
            Program.Check(first.Count > 0, "the first live word gets a free spot on the nearby wall");
            if (first.Count == 0)
            {
                return;
            }

            var spotA = first[0].Point;
            taken.Add(spotA);
            var second = Search(settings, rules, room, view, "go", measure, taken);
            var spotB = second.Count > 0 ? second[0].Point : Vec3.Zero;
            var liveShare = second.Count > 0 &&
                            (spotB - spotA).Length >= LocalPlacement.SpotRadiusMetres - 1e-6;
            var secondClear = second.Count > 0;
            for (var i = 0; i < second.Count; i++)
            {
                if (LocalPlacement.IsTaken(second[i].Point, taken))
                {
                    secondClear = false;
                }
            }

            Program.Check(liveShare && secondClear,
                "a live or fading word keeps its spot blocked; a second live word never shares it");

            // The word at A has faded: release only A, keep B live. A is free again and must
            // be chosen before any farther spot.
            taken.Remove(spotA);
            var third = Search(settings, rules, room, view, "go", measure, taken);
            var spotC = third.Count > 0 ? third[0].Point : Vec3.Zero;
            var reusedA = third.Count > 0 &&
                          (spotC - spotA).Length <= 0.15 &&
                          (spotC - spotA).Length < (spotC - spotB).Length &&
                          (spotC - spotB).Length >= LocalPlacement.SpotRadiusMetres - 1e-6;
            Program.Check(reusedA,
                "after the fade ends the freed spot is reused before a farther free spot (" +
                (third.Count > 0
                    ? "moved " + (spotC - spotA).Length.ToString("0.00") + " m from freed spot, " +
                      (spotC - spotB).Length.ToString("0.00") + " m from live spot"
                    : "no third spot") + ")");
        }

        private static void CheckBehindAndFar(TrueTypeFont font)
        {
            var measure = new FontWordMeasure(font, 0.35);
            var view = ScanView.Make(new Vec3(0.0, 1.7, 0.0), new Vec3(0.0, 0.0, 1.0),
                Vec3.Up, 60.0, 16.0 / 9.0);
            var settings = BuildSettings();
            var rules = BuildRules(settings);

            var behindRoom = new FakeSurfaceRoom();
            behindRoom.Quad(new Vec3(0.0, 2.0, -8.0), new Vec3(1, 0, 0), new Vec3(0, 1, 0),
                4.0, 3.0, "behind wall", "wall");
            var behindHits = Search(settings, rules, behindRoom, view, "back", measure, new List<Vec3>());
            Program.Check(behindHits.Count == 0, "a wall behind the player gets no word");

            var behindSurface = behindRoom.Find("behind wall");
            var behindHit = MakeHit(behindRoom, behindSurface, new Vec3(0.0, 1.7, -8.0), view,
                settings);
            var behindQuery = MakeQuery("back", font, settings, new List<ScreenBox>());
            var behindEval = WordPlacement.Evaluate(behindRoom, view, behindHit, rules, behindQuery);
            Program.Check(!behindEval.Valid && behindEval.Reason == "behind",
                "the shared placement rejects a behind point as behind");

            var offRoom = new FakeSurfaceRoom();
            offRoom.Quad(new Vec3(12.0, 2.0, 6.0), new Vec3(1, 0, 0), new Vec3(0, 1, 0),
                3.0, 3.0, "off view wall", "wall");
            var wideView = ScanView.Make(new Vec3(0.0, 1.7, 0.0), new Vec3(0.0, 0.0, 1.0),
                Vec3.Up, 100.0, 16.0 / 9.0);
            var offSurface = offRoom.Find("off view wall");
            var offHit = MakeHit(offRoom, offSurface, new Vec3(12.0, 1.7, 6.0), wideView, settings);
            var offQuery = MakeQuery("side", font, settings, new List<ScreenBox>());
            var offEval = WordPlacement.Evaluate(offRoom, wideView, offHit, rules, offQuery);
            Program.Check(!offEval.Valid && offEval.Reason == "off view" &&
                          LocalPlacement.ViewAngle(wideView, offHit.SurfacePoint) >
                          LocalPlacement.MaxViewAngleDegrees,
                "a wall more than 60 degrees off view is rejected as off view (" +
                LocalPlacement.ViewAngle(wideView, offHit.SurfacePoint).ToString("0.0") + " deg)");

            var farRoom = new FakeSurfaceRoom();
            farRoom.Quad(new Vec3(0.0, 2.0, 60.0), new Vec3(1, 0, 0), new Vec3(0, 1, 0),
                20.0, 8.0, "far unseen wall", "wall");
            var farHits = Search(settings, rules, farRoom, view, "far", measure, new List<Vec3>());
            Program.Check(farHits.Count == 0,
                "a far 60 m wall in view gets no local word even when the setting allows 200 m");
        }

        private static void CheckWiring()
        {
            var painter = Read("src", "LiftoffLyrics", "SurfacePainter.cs");
            var search = Read("src", "LiftoffLyrics.Core", "SurfaceSearch.cs");
            var placement = Read("src", "LiftoffLyrics.Core", "WordPlacement.cs");
            var fallback = Read("src", "LiftoffLyrics.Core", "FallbackPlacement.cs");
            Program.Check(painter.Contains("LocalPlacement.Reach") &&
                          !painter.Contains("CollectRescue") &&
                          painter.Contains("LineSpotRules.AngleDegrees") &&
                          painter.Contains("_taken.Clear()") &&
                          painter.Contains("_taken.Add(_patches[i].Position)") &&
                          painter.Contains("_patches.RemoveAt(index)") &&
                          painter.Contains("_placed.Forget(patch.WordKeys)"),
                "the runtime uses local placement, keeps fading words in _taken, and frees a spot only at retire");
            Program.Check(search.Contains("LocalPlacement.MaxNearbySurfaces") &&
                          search.Contains("LocalPlacement.MaxSamplesPerSurface") &&
                          search.Contains("LocalPlacement.IsTaken(candidate.Hit.Point, taken)") &&
                          search.Contains("LocalPlacement.ViewAngle") &&
                          placement.Contains("LocalPlacement.InLocalView") &&
                          fallback.Contains("BuildCentreOrder"),
                "the shared scan limits nearby surfaces, blocks taken offset spots, limits the view angle and orders air fallback from the centre");
        }

        private static ScanSettings BuildSettings()
        {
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
            settings.KeptCandidates = 12;
            return settings;
        }

        private static PlacementRules BuildRules(ScanSettings settings)
        {
            var rules = PlacementRules.ForPreset(Presets.Default, settings.MinDistance,
                settings.MaxDistance, settings.RowHeight);
            rules.MinClear = 1.0;
            return rules;
        }

        private static WordQuery MakeQuery(string word, TrueTypeFont font, ScanSettings settings,
            IList<ScreenBox> boxes)
        {
            return new WordQuery
            {
                Word = word,
                Measure = new FontWordMeasure(font, settings.WordHeight),
                BaseWordHeight = settings.WordHeight,
                Style = WorldStyle.Neon,
                PlacedBoxes = boxes,
                AllowSplit = false,
                MinReadableCapShare = 0.018,
                EyeLevelRange = 2.0
            };
        }

        private static List<SurfaceHitData> Search(ScanSettings settings, PlacementRules rules,
            IRayWorld room, ScanView view, string word, IWordMeasure measure, IList<Vec3> taken)
        {
            return SearchWithSearch(settings, rules, room, view, word, measure, taken, out _);
        }

        private static List<SurfaceHitData> SearchWithSearch(ScanSettings settings,
            PlacementRules rules, IRayWorld room, ScanView view, string word, IWordMeasure measure,
            IList<Vec3> taken, out SurfaceSearch search)
        {
            search = new SurfaceSearch(settings);
            var query = new WordQuery
            {
                Word = word,
                Measure = measure,
                BaseWordHeight = settings.WordHeight,
                Style = WorldStyle.Neon,
                PlacedBoxes = new List<ScreenBox>(),
                AllowSplit = false,
                MinReadableCapShare = 0.018,
                EyeLevelRange = 2.0
            };
            var hits = new List<SurfaceHitData>();
            search.Collect(view, room, taken, new LinePlacement(), rules, 0, 1, 2.0, hits,
                null, 0.0, null, null, query);
            return hits;
        }

        private static SurfaceHitData MakeHit(FakeSurfaceRoom room, FakeSurfaceRoom.Surface surface,
            Vec3 point, ScanView cam, ScanSettings settings)
        {
            var normal = surface.Normal;
            if (Vec3.Dot(normal, cam.Position - point) < 0.0)
            {
                normal = normal * -1.0;
            }

            var type = SurfaceRules.Classify(normal, surface.Name, surface.HalfExtents(),
                surface.Right, surface.Up, false);
            var frame = SurfaceRules.Frame(type, normal, cam.Forward, cam.Right, cam.Up);
            var distance = (point - cam.Position).Length;
            var capHeight = LetterHeight.At(distance, settings.WordHeight);
            var rowHeight = capHeight * settings.LineSpacing;
            return new SurfaceHitData
            {
                Name = surface.Name,
                Kind = SurfaceRules.Label(type),
                SurfaceType = type,
                Point = point + normal * PiecePlacement.LiftMetres,
                SurfacePoint = point,
                Normal = normal,
                Right = frame.Right,
                Up = frame.Up,
                Away = frame.Away,
                ColliderId = surface.Id,
                Distance = distance,
                Along = Vec3.Dot(point - cam.Position, cam.Forward),
                Clear = 1.0,
                Width = 1.0,
                Height = rowHeight,
                Rows = 1,
                CapHeight = capHeight,
                RowHeight = rowHeight,
                FreeWidth = surface.HalfWidth * 2.0,
                FreeHeight = surface.HalfHeight * 2.0,
                Facing = Vec3.Dot(normal, Vec3.Normalize(cam.Position - point))
            };
        }

        private static string Read(params string[] parts)
        {
            var path = Path.Combine(parts);
            return File.Exists(path) ? File.ReadAllText(path) : string.Empty;
        }
    }
}
