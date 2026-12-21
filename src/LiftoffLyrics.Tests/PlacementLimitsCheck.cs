using System;
using System.Collections.Generic;
using System.IO;
using LiftoffLyrics.Core;

namespace LiftoffLyrics.Tests
{
    /// <summary>
    /// 1.156.11 placement limit checks in fake scenes: a chorus phrase cannot be placed
    /// behind a wall, far rescue respects the line origin and anchor after the first word,
    /// and phrase pages stay inside the line area from the first phrase of the line.
    /// </summary>
    internal static class PlacementLimitsCheck
    {
        public static void Run()
        {
            Program.Section("1.156.11 placement limits: chorus sight, rescue line limits, phrase line area");

            CheckChorusSight();
            CheckRescueLineLimits();
            CheckPhraseLineArea();
        }

        private static void CheckChorusSight()
        {
            var view = ScanView.Make(new Vec3(0.0, 1.7, 0.0), new Vec3(0.0, 0.0, 1.0),
                Vec3.Up, 60.0, 16.0 / 9.0);
            var centre = new Vec3(0.0, 1.7, 4.5);
            var right = new Vec3(1.0, 0.0, 0.0);
            var up = new Vec3(0.0, 1.0, 0.0);

            var openRoom = new FakeSurfaceRoom();
            var openClear = LineSpotRules.SightClear(openRoom, view.Position, centre, right, up,
                2.0, 1.0, 0.02);

            var blockedRoom = new FakeSurfaceRoom();
            blockedRoom.Quad(new Vec3(0.0, 1.7, 2.0), new Vec3(1, 0, 0), new Vec3(0, 1, 0),
                8.0, 5.0, "front wall", "wall");
            var blockedClear = LineSpotRules.SightClear(blockedRoom, view.Position, centre, right, up,
                2.0, 1.0, 0.02);

            var behindChorus = new FakeSurfaceRoom();
            behindChorus.Quad(new Vec3(0.0, 1.7, 7.0), new Vec3(1, 0, 0), new Vec3(0, 1, 0),
                8.0, 5.0, "back wall", "wall");
            var backClear = LineSpotRules.SightClear(behindChorus, view.Position, centre, right, up,
                2.0, 1.0, 0.02);

            var rules = Read("src", "LiftoffLyrics.Core", "LineSpotRules.cs");
            var painter = Read("src", "LiftoffLyrics", "SurfacePainter.cs");
            var chorusStart = painter.IndexOf("private bool TryPlaceChorusPhrase(", StringComparison.Ordinal);
            var chorusEnd = chorusStart >= 0
                ? painter.IndexOf("private void UpdateVisibility(", chorusStart, StringComparison.Ordinal)
                : -1;
            var chorusBlock = chorusStart >= 0 && chorusEnd > chorusStart
                ? painter.Substring(chorusStart, chorusEnd - chorusStart)
                : string.Empty;

            Program.Check(openClear && !blockedClear && backClear &&
                          rules.Contains("public static bool SightClear(") &&
                          chorusBlock.Contains("LineSpotRules.SightClear(_scanner.WorldFor(cam)") &&
                          chorusBlock.Contains("continue;"),
                "1.156.11: a chorus phrase is refused when a wall is between the eye and the phrase, and placed in open air or in front of a back wall");
        }

        private static void CheckRescueLineLimits()
        {
            var settings = BuildSettings();
            var rules = BuildRules(settings);
            var font = TrueTypeFont.Load(Path.Combine("tools", "fonts", "ArchivoBlack-Regular.ttf"));
            if (font == null)
            {
                Program.Check(false, "1.156.11: the real font loads for the rescue line checks");
                return;
            }
            var measure = new FontWordMeasure(font, 0.35);
            var view = ScanView.Make(new Vec3(0.0, 1.7, 0.0), new Vec3(0.0, 0.0, 1.0),
                Vec3.Up, 60.0, 16.0 / 9.0);

            var room = new FakeSurfaceRoom();
            room.Quad(new Vec3(0.0, 1.7, 250.0), new Vec3(1, 0, 0), new Vec3(0, 1, 0),
                30.0, 30.0, "far wall", "wall");

            var firstQuery = MakeQuery("calm", measure, settings);
            var firstHits = new List<SurfaceHitData>();
            var search = new SurfaceSearch(settings);
            firstQuery.LineAreaRadius = 4.0;
            search.CollectRescue(view, room, new List<Vec3>(), rules, 1, 10.0, firstHits,
                null, firstQuery);

            var laterQuery = MakeQuery("calm", measure, settings);
            laterQuery.HasLineOrigin = true;
            laterQuery.LineOrigin = new Vec3(0.0, 1.7, 7.0);
            laterQuery.LineAreaRadius = CalmPlacement.DefaultLineAreaRadius;
            var laterHits = new List<SurfaceHitData>();
            var laterSearch = new SurfaceSearch(settings);
            laterSearch.CollectRescue(view, room, new List<Vec3>(), rules, 1, 10.0, laterHits,
                null, laterQuery);

            var source = Read("src", "LiftoffLyrics.Core", "SurfaceSearch.cs");
            var painter = Read("src", "LiftoffLyrics", "SurfacePainter.cs");
            Program.Check(firstHits.Count > 0 && firstHits[0].Rescue &&
                          Math.Abs(firstHits[0].Distance - 250.0) < 1.0 &&
                          laterHits.Count == 0 &&
                          source.Contains("Anchor = source.Anchor") &&
                          source.Contains("HasLineOrigin = source.HasLineOrigin") &&
                          source.Contains("LineOrigin = source.LineOrigin") &&
                          !painter.Contains("!hit.Rescue && _currentLine == token.Line") &&
                          !painter.Contains("((hit.Rescue || force)") &&
                          painter.Contains("if (_currentLine == token.Line && !_hasLineOrigin)"),
                "1.156.11: the first word of a line can still rescue to a far wall, while a later word of the line keeps its line origin and anchor and gets no far rescue; force or rescue never moves the line origin (first " +
                firstHits.Count + ", reason " + search.LastReason + ", later " + laterHits.Count +
                ", reason " + laterSearch.LastReason +
                ", source " + source.Contains("Anchor = source.Anchor") + "/" +
                source.Contains("HasLineOrigin = source.HasLineOrigin") + "/" +
                source.Contains("LineOrigin = source.LineOrigin") + ", painter " +
                !painter.Contains("!hit.Rescue && _currentLine == token.Line") + "/" +
                !painter.Contains("((hit.Rescue || force)") + "/" +
                painter.Contains("if (_currentLine == token.Line && !_hasLineOrigin)") + ")");
        }

        private static void CheckPhraseLineArea()
        {
            var settings = BuildSettings();
            var rules = BuildRules(settings);
            var measure = new FixedWidthMeasure(0.1, 0.05);
            var view = ScanView.Make(new Vec3(0.0, 1.7, 0.0), new Vec3(0.0, 0.0, 1.0),
                Vec3.Up, 60.0, 16.0 / 9.0);

            // One phrase sits low in the readable band on a wall at 7 m. The next phrase
            // would start a new column near the view centre, far left of the first phrase's
            // line origin. The line origin is the first phrase of the line, 10 m to the right
            // of this page anchor, so no page spot may land outside the 4 m line area.
            var wallPoint = new Vec3(0.0, 0.72, 7.0);
            var firstHit = new SurfaceHitData
            {
                Name = "wall",
                Kind = "wall",
                SurfaceType = SurfaceType.Wall,
                ColliderId = 42,
                Point = wallPoint + new Vec3(0.0, 0.0, -0.02),
                SurfacePoint = wallPoint,
                Normal = new Vec3(0.0, 0.0, -1.0),
                Right = new Vec3(1.0, 0.0, 0.0),
                Up = new Vec3(0.0, 1.0, 0.0),
                Away = new Vec3(0.0, 0.0, 1.0),
                Distance = 7.0,
                Along = 7.0,
                Width = 1.2,
                Height = 0.44,
                CapHeight = 0.35,
                RowHeight = 0.4025,
                Facing = 1.0,
                Clear = 1.0,
                WordValid = true
            };
            var anchor = PhrasePagePlacement.AnchorFor(firstHit, 1.2);
            var mode = PhrasePagePlacement.FollowMode(view, anchor);
            var query = MakeQuery("shine bright", measure, settings);
            query.PageAnchor = anchor;
            query.HasLineOrigin = true;
            query.LineOrigin = wallPoint + new Vec3(10.0, 0.0, 0.0);
            query.LineAreaRadius = CalmPlacement.DefaultLineAreaRadius;

            var spots = new List<SurfaceHitData>();
            PhrasePagePlacement.AddSpots(spots, view, query, rules);
            var allInside = true;
            for (var i = 0; i < spots.Count; i++)
            {
                var radius = Math.Max(query.LineAreaRadius, spots[i].CapHeight * 8.0);
                if (!CalmPlacement.WithinLineArea(query.LineOrigin, spots[i].SurfacePoint, radius))
                {
                    allInside = false;
                    break;
                }
            }

            var painter = Read("src", "LiftoffLyrics", "SurfacePainter.cs");
            var page = Read("src", "LiftoffLyrics.Core", "PhrasePagePlacement.cs");
            Program.Check(anchor.Valid && mode == PageFollowMode.NewColumn &&
                          allInside &&
                          page.Contains("word.HasLineOrigin") &&
                          page.Contains("WithinLineArea(word.LineOrigin") &&
                          painter.Contains("The first placed piece of a line fixes the line origin") &&
                          painter.Contains("if (_currentLine == token.Line && !_hasLineOrigin)"),
                "1.156.11: phrase page spots outside the line area from the first phrase are refused (mode " +
                mode + ", spots " + spots.Count + ")");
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

        private static WordQuery MakeQuery(string text, IWordMeasure measure, ScanSettings settings)
        {
            return new WordQuery
            {
                Word = text,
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

        private static string Read(params string[] parts)
        {
            var path = Path.Combine(parts);
            return File.Exists(path) ? File.ReadAllText(path) : string.Empty;
        }
    }
}
