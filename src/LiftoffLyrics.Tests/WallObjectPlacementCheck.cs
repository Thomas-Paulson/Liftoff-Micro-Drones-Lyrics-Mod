using System;
using System.Collections.Generic;
using System.IO;
using LiftoffLyrics.Core;

namespace LiftoffLyrics.Tests
{
    /// <summary>
    /// Wall object placement checks: with the player facing a wall that has a valid object
    /// surface, the word must land on that wall object, not fall back to air or the floor.
    /// </summary>
    internal static class WallObjectPlacementCheck
    {
        public static void Run()
        {
            Program.Section("wall object placement: flat, sloped, narrow, partly hidden and angled wall");

            var font = TrueTypeFont.Load(Path.Combine("tools", "fonts", "ArchivoBlack-Regular.ttf"));
            Program.Check(font != null, "the real font loads for wall object placement checks");
            if (font == null)
            {
                return;
            }

            CheckFlatWallObject(font);
            CheckSlopedWallObject(font);
            CheckNarrowWallObject(font);
            CheckPartlyBehindWallObject(font);
            CheckAngledWall(font);
        }

        private static void CheckFlatWallObject(TrueTypeFont font)
        {
            int boardId;
            var room = Room(out boardId);
            var view = ScanView.Make(new Vec3(0.0, 1.7, 1.5), new Vec3(0.0, 0.0, 1.0), Vec3.Up,
                60.0, 16.0 / 9.0);
            var search = new SurfaceSearch(Settings());
            var hits = Collect(search, room, view, "Testing", font);
            var ok = hits.Count > 0 && hits[0].ColliderId == boardId &&
                     string.Equals(hits[0].Kind, "wall", StringComparison.Ordinal);
            Program.Check(ok, "facing a wall with a flat wall object places the word on that object (" +
                Describe(search, hits, boardId) + ")");
        }

        private static void CheckSlopedWallObject(TrueTypeFont font)
        {
            var room = BaseRoom();
            var up = Vec3.Normalize(new Vec3(0.0, 0.94, 0.34));
            room.Quad(new Vec3(0.0, 1.7, 9.6), new Vec3(1, 0, 0), up, 1.8, 1.2,
                "sloped wall board", "wall");
            var boardId = room.Find("sloped wall board").Id;
            var view = ScanView.Make(new Vec3(0.0, 1.7, 1.5), new Vec3(0.0, 0.0, 1.0), Vec3.Up,
                60.0, 16.0 / 9.0);
            var search = new SurfaceSearch(Settings());
            var hits = Collect(search, room, view, "Hold", font);
            var ok = hits.Count > 0 && hits[0].ColliderId == boardId;
            Program.Check(ok, "facing a wall with a sloped wall object places the word on that object (" +
                Describe(search, hits, boardId) + ")");
        }

        private static void CheckNarrowWallObject(TrueTypeFont font)
        {
            var room = BaseRoom();
            room.Quad(new Vec3(0.0, 2.2, 9.6), new Vec3(1, 0, 0), new Vec3(0, 1, 0), 0.95, 1.0,
                "narrow wall board", "wall");
            var boardId = room.Find("narrow wall board").Id;
            var view = ScanView.Make(new Vec3(0.0, 2.2, 4.0), new Vec3(0.0, 0.0, 1.0), Vec3.Up,
                60.0, 16.0 / 9.0);
            var search = new SurfaceSearch(Settings());
            var hits = Collect(search, room, view, "Hi", font);
            var ok = hits.Count > 0 && hits[0].ColliderId == boardId;
            Program.Check(ok, "facing a wall with a narrow wall object places the word on that object (" +
                Describe(search, hits, boardId) + ")");
        }

        private static void CheckPartlyBehindWallObject(TrueTypeFont font)
        {
            int boardId;
            var room = Room(out boardId);
            // Another object stands in front of the left part of the board, clear of the word.
            room.Quad(new Vec3(-1.5, 1.7, 8.2), new Vec3(1, 0, 0), new Vec3(0, 1, 0), 0.4, 2.0,
                "lamp", "wall");
            var view = ScanView.Make(new Vec3(0.0, 1.7, 1.5), new Vec3(0.0, 0.0, 1.0), Vec3.Up,
                60.0, 16.0 / 9.0);
            var search = new SurfaceSearch(Settings());
            var hits = Collect(search, room, view, "Hold", font);
            var ok = hits.Count > 0 && hits[0].ColliderId == boardId;
            Program.Check(ok, "a wall object partly behind another object still takes the word (" +
                Describe(search, hits, boardId) + ")");
        }

        private static void CheckAngledWall(TrueTypeFont font)
        {
            var room = BaseRoom();
            room.Quad(new Vec3(4.0, 1.7, 9.6), new Vec3(1, 0, 0), new Vec3(0, 1, 0), 1.8, 1.3,
                "angled wall board", "wall");
            var boardId = room.Find("angled wall board").Id;
            var eye = new Vec3(0.0, 1.7, 1.5);
            var look = Vec3.Normalize(new Vec3(4.0, 1.7, 9.6) - eye);
            var view = ScanView.Make(eye, look, Vec3.Up, 60.0, 16.0 / 9.0);
            var search = new SurfaceSearch(Settings());
            var hits = Collect(search, room, view, "Testing", font);
            var ok = hits.Count > 0 && hits[0].ColliderId == boardId;
            Program.Check(ok, "a wall seen at an angle places the word on its wall object (" +
                Describe(search, hits, boardId) + ")");
        }

        private static FakeSurfaceRoom BaseRoom()
        {
            var room = new FakeSurfaceRoom();
            room.Quad(new Vec3(0.0, 0.0, 6.0), new Vec3(1, 0, 0), new Vec3(0, 0, 1), 9.0, 9.0,
                "floor", "floor");
            room.Quad(new Vec3(0.0, 3.0, 10.0), new Vec3(1, 0, 0), new Vec3(0, 1, 0), 7.0, 3.5,
                "back wall", "wall");
            return room;
        }

        private static FakeSurfaceRoom Room(out int boardId)
        {
            var room = BaseRoom();
            room.Quad(new Vec3(0.0, 1.7, 9.6), new Vec3(1, 0, 0), new Vec3(0, 1, 0), 1.8, 1.3,
                "wall board", "wall");
            boardId = room.Find("wall board").Id;
            return room;
        }

        private static ScanSettings Settings()
        {
            var settings = ScanSettings.Defaults();
            settings.MinDistance = 1.5;
            settings.MaxDistance = 15.0;
            settings.SurfaceMargin = 0.15;
            settings.MaxBlockWidth = 2.8;
            settings.MinBlockWidth = 0.55;
            settings.RowHeight = 0.4;
            settings.WordHeight = 0.35;
            settings.LineSpacing = 1.15;
            settings.MaxRowsPerSurface = 3;
            settings.ViewAngleDegrees = 110.0;
            settings.CurveFlatness = 0.05;
            settings.RaysPerSecond = 100000.0;
            settings.MaxSampleRays = 96;
            settings.KeptCandidates = 20;
            return settings;
        }

        private static List<SurfaceHitData> Collect(SurfaceSearch search, IRayWorld room, ScanView view,
            string word, TrueTypeFont font)
        {
            var settings = Settings();
            var rules = PlacementRules.ForPreset(Presets.Default, settings.MinDistance,
                settings.MaxDistance, settings.RowHeight);
            rules.MinClear = 1.0;
            var query = new WordQuery
            {
                Word = word,
                Measure = new FontWordMeasure(font, settings.WordHeight),
                BaseWordHeight = settings.WordHeight,
                Style = WorldStyle.Neon,
                SignStyle = SignStyle.Neon,
                MarginShare = 0.10,
                MinMargin = SurfaceGuard.AroundWordGapMetres,
                PlacedBoxes = new List<ScreenBox>(),
                PlacedWords = new List<PlacedWordShape>(),
                AllowSplit = false,
                MinReadableCapShare = 0.018,
                EyeLevelRange = 2.0,
                NoShrink = true
            };
            var hits = new List<SurfaceHitData>();
            search.Collect(view, room, new List<Vec3>(), new LinePlacement(), rules, 0, 8, 20.0,
                hits, null, 0.0, null, null, query);
            return hits;
        }

        private static string Describe(SurfaceSearch search, List<SurfaceHitData> hits, int boardId)
        {
            for (var i = 0; i < search.LastWordCandidates.Count; i++)
            {
                var c = search.LastWordCandidates[i];
                var h = c.Hit;
                Program.Note("candidate " + i + " '" + h.Name + "' id " + h.ColliderId + " kind " +
                    h.Kind + " at " + h.SurfacePoint.X.ToString("0.00") + "," +
                    h.SurfacePoint.Y.ToString("0.00") + "," + h.SurfacePoint.Z.ToString("0.00") +
                    " w " + h.Width.ToString("0.00") + " h " + h.Height.ToString("0.00") +
                    " s " + h.WordScore.ToString("0.000") + " losing " + h.LosingReason);
            }

            if (hits.Count == 0)
            {
                return "no hit, reason " + search.LastReason;
            }

            var hit = hits[0];
            return "hit '" + hit.Name + "' kind " + hit.Kind + " id " + hit.ColliderId +
                   (hit.ColliderId == boardId ? " (board)" : " (not board " + boardId + ")") +
                   ", reason " + search.LastReason + ", " + hit.PickReason;
        }
    }
}
