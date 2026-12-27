using System;
using System.Collections.Generic;
using System.IO;
using LiftoffLyrics.Core;

namespace LiftoffLyrics.Tests
{
    /// <summary>
    /// 1.161.72 check for the tight-area steep wall state and the rescue retry. The painter
    /// kept _tightAreaKind across a song change, an option off/on clear and a scene reset,
    /// so the new play area did not log its tight area kind. The far rescue retry also
    /// dropped TightSteep, so a steep wall word in a tight area could be placed at a
    /// foreshortening below the 0.25 readability floor when the near scan ran out of tries.
    /// </summary>
    internal static class RoundThirtyOneTightSteepCheck
    {
        public static void Run()
        {
            Program.Section("Tight-area steep wall state resets and the rescue retry keeps steep readability (1.161.72)");

            var painter = File.ReadAllText(Path.Combine("src", "LiftoffLyrics", "SurfacePainter.cs"));
            var clearStart = painter.IndexOf("public void Clear()", StringComparison.Ordinal);
            var disposeStart = painter.IndexOf("public void Dispose()", StringComparison.Ordinal);
            var enterStart = painter.IndexOf("public void EnterScene(", StringComparison.Ordinal);
            var fadeStart = painter.IndexOf("public void FadeOut(", StringComparison.Ordinal);
            var updateStart = fadeStart >= 0
                ? painter.IndexOf("public void Update(", fadeStart, StringComparison.Ordinal)
                : -1;
            var clearBody = clearStart >= 0 && disposeStart > clearStart
                ? painter.Substring(clearStart, disposeStart - clearStart)
                : string.Empty;
            var disposeBody = disposeStart >= 0 && enterStart > disposeStart
                ? painter.Substring(disposeStart, enterStart - disposeStart)
                : string.Empty;
            var fadeBody = fadeStart >= 0 && updateStart > fadeStart
                ? painter.Substring(fadeStart, updateStart - fadeStart)
                : string.Empty;
            var resetOk = clearBody.IndexOf("_tightAreaKind = string.Empty;", StringComparison.Ordinal) >= 0 &&
                          disposeBody.IndexOf("_tightAreaKind = string.Empty;", StringComparison.Ordinal) >= 0 &&
                          fadeBody.IndexOf("_tightAreaKind = string.Empty;", StringComparison.Ordinal) >= 0;
            Program.Check(resetOk,
                "the tight area kind is cleared on an option off/on clear, a scene reset and a song fade out, so a new play area logs its tight area kind again");

            var settings = BuildSettings();
            var rules = BuildRules(settings);
            var font = TrueTypeFont.Load(Path.Combine("tools", "fonts", "ArchivoBlack-Regular.ttf"));
            if (font == null)
            {
                Program.Check(false, "the real font loads for the tight area rescue steep wall checks");
                return;
            }

            var measure = new FontWordMeasure(font, settings.WordHeight);
            var view = ScanView.Make(new Vec3(0.0, 1.6, 0.0), new Vec3(0.0, 0.0, 1.0),
                Vec3.Up, 60.0, 0.7);
            var fanRay = view.Ray(0.80, 0.42);
            var point = view.Position + fanRay * 2.4;

            // Steep side wall seen by the rescue fan ray at 13.6 degrees off the view,
            // facing only 0.235 (below the 0.25 steep readability floor, above the 0.20 gate).
            var squashedRoom = SteepWall(point, 90.0);
            var squashedQuery = MakeQuery("hi", measure, settings);
            squashedQuery.TightSteep = true;
            var squashedHits = new List<SurfaceHitData>();
            var squashedSearch = new SurfaceSearch(settings);
            squashedSearch.CollectRescue(view, squashedRoom, new List<Vec3>(), rules, 1, 10.0,
                squashedHits, null, squashedQuery);

            // The same rescue path on a readable steep wall (facing 0.424) stays allowed
            // and keeps the tight steep tag.
            var readableRoom = SteepWall(point, 78.5);
            var readableQuery = MakeQuery("hi", measure, settings);
            readableQuery.TightSteep = true;
            var readableHits = new List<SurfaceHitData>();
            var readableSearch = new SurfaceSearch(settings);
            readableSearch.CollectRescue(view, readableRoom, new List<Vec3>(), rules, 1, 10.0,
                readableHits, null, readableQuery);
            var readableTagged = readableHits.Count > 0 && readableHits[0].TightSteep;

            var rescueOk = squashedHits.Count == 0 && readableHits.Count > 0 && readableTagged &&
                           readableHits[0].Distance <= TightAreaRules.SteepMaxDistanceMetres + 1e-6;
            Program.Check(rescueOk,
                "the far rescue retry in a tight area keeps the steep wall rules: a steep wall facing 0.235 is refused as too squashed instead of placed, while a readable steep wall within 4 m stays allowed and tagged (" +
                "squashed hits " + squashedHits.Count + ", readable hits " + readableHits.Count +
                ", readable tag " + readableTagged + ", reason " + squashedSearch.LastReason + ")");
        }

        private static FakeSurfaceRoom SteepWall(Vec3 centre, double normalDegrees)
        {
            var room = new FakeSurfaceRoom();
            var normal = new Vec3(-Math.Sin(normalDegrees * Math.PI / 180.0), 0.0,
                -Math.Cos(normalDegrees * Math.PI / 180.0));
            // Quad normal = -(right x up) for up = (0, 1, 0); match it to the wall normal.
            var right = new Vec3(-normal.Z, 0.0, normal.X);
            room.Quad(centre, right, new Vec3(0.0, 1.0, 0.0), 1.0, 1.0, "steep wall", "wall");
            return room;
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
            settings.ViewAngleDegrees = 70.0;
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

        private static WordQuery MakeQuery(string word, IWordMeasure measure, ScanSettings settings)
        {
            return new WordQuery
            {
                Word = word,
                Measure = measure,
                BaseWordHeight = settings.WordHeight,
                Style = WorldStyle.Neon,
                PlacedBoxes = new List<ScreenBox>(),
                PlacedWords = new List<PlacedWordShape>(),
                AllowSplit = false,
                MinReadableCapShare = 0.018,
                EyeLevelRange = 2.0,
                NoShrink = true
            };
        }
    }
}
