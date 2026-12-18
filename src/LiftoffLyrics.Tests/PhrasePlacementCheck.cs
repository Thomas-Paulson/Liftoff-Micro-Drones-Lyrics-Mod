using System;
using System.Collections.Generic;
using System.IO;
using LiftoffLyrics.Core;

namespace LiftoffLyrics.Tests
{
    /// <summary>
    /// 1.82.0 offline checks for cue phrase placement: the three words (or the one word)
    /// of a cue share one surface or one air panel, sit left to right on one row with one
    /// cap size and baseline and a small gap, never split across walls, and go whole onto
    /// the centre-first in-view air panel when no surface can hold the phrase.
    /// </summary>
    internal static class PhrasePlacementCheck
    {
        public static void Run()
        {
            Program.Section("phrase placement: one surface row, one cap, small gap, whole phrase on air");
            CheckRules();
            var font = TrueTypeFont.Load(Path.Combine("tools", "fonts", "ArchivoBlack-Regular.ttf"));
            Program.Check(font != null, "the real font loads for the phrase placement checks");
            if (font == null)
            {
                return;
            }

            CheckCueGroups(font);
            CheckLayout(font);
            CheckWholePhraseSpot(font);
            CheckWholePhraseFallback(font);
            CheckWiring();
        }

        private static void CheckRules()
        {
            Program.Check(PhrasePlacement.MaxWords == 3 &&
                          Math.Abs(PhrasePlacement.MaxWordGapMetres -
                                   SurfaceGuard.BetweenWordsGapMetres) < 1e-9,
                "a phrase holds up to 3 cue words and its word gap never exceeds the 0.5 m line gap");
        }

        private static LyricTrack BuildTrack()
        {
            return LyricFormat.Parse(
                "[00:10.00]we can burn brighter\n[00:14.00]hold the line\n",
                "phrase.lrc", 3.4).Finish();
        }

        private static void CheckCueGroups(TrueTypeFont font)
        {
            var track = BuildTrack();
            var window = track.BuildWindow(0, 2);
            var rules = CueRules.Defaults();
            var queue = new WordQueue();
            queue.Reset(window);
            var count = PhrasePlacement.CueCount(queue.Window, queue.Cursor, track, rules);
            var text = PhrasePlacement.Text(queue.Window, queue.Cursor, count);
            Program.Check(count == 3 && text == "we can burn",
                "the first cue groups 3 words into one phrase ('" + text + "', " + count + ")");

            queue.Advance(count);
            var next = PhrasePlacement.CueCount(queue.Window, queue.Cursor, track, rules);
            var nextText = PhrasePlacement.Text(queue.Window, queue.Cursor, next);
            Program.Check(next == 1 && nextText == "brighter",
                "a 4-word line makes a 3 + 1 group: the last cue is 1 word ('" + nextText + "', " + next + ")");

            var one = CueRules.Defaults();
            one.MaxWords = 1;
            var single = PhrasePlacement.CueCount(window, 0, track, one);
            var singleText = PhrasePlacement.Text(window, 0, single);
            Program.Check(single == 1 && singleText == "we",
                "a 1-word cue stays a 1-word phrase ('" + singleText + "')");

            var acrossLine = PhrasePlacement.CueCount(window, 3, track, rules);
            Program.Check(acrossLine == 1 && window[3].Line == 0 &&
                          PhrasePlacement.Text(window, 3, 6) == "brighter",
                "a cue phrase never takes words from the next line");

            var firstPage = PhrasePlacement.Page(window, 0, 3);
            Program.Check(firstPage.WordCount == 3 && firstPage.Rows.Count == 1 &&
                          firstPage.RowWords.Count == 1 && firstPage.RowWords[0] == 3 &&
                          firstPage.Rows[0] == "we can burn",
                "the whole 3-word cue is one row on one page");
        }

        private static void CheckLayout(TrueTypeFont font)
        {
            var track = BuildTrack();
            var window = track.BuildWindow(0, 2);
            var cap = LetterHeight.At(6.5, Presets.Default.WordHeight);
            var row = cap * Presets.Default.RowHeight / Presets.Default.WordHeight;
            var measure = new FontWordMeasure(font, cap);
            var layout = PhrasePlacement.Layout(window, 0, 3, measure, cap, row);
            Program.Check(layout.Count == 3 && layout.Text == "we can burn" && layout.OneRow,
                "3 cue words lay out in one row with the same baseline (count " + layout.Count + ")");
            Program.Check(layout.SameHeightAndSize &&
                          Math.Abs(layout.CapHeight - cap) < 1e-9,
                "all 3 words share the same cap height and size (" +
                layout.CapHeight.ToString("0.000") + " m)");
            Program.Check(layout.LeftToRight &&
                          layout.Words.Length == 3 &&
                          layout.Words[0].CentreX < layout.Words[1].CentreX &&
                          layout.Words[1].CentreX < layout.Words[2].CentreX,
                "the 3 words read left to right in cue order");
            Program.Check(layout.Gap > 1e-6 && layout.GapWithinLineGap &&
                          layout.MaxPairGap <= PhrasePlacement.MaxWordGapMetres + 1e-6,
                "the word gap is small and never over the 0.5 m line gap (" +
                layout.MaxPairGap.ToString("0.000") + " m, gap " +
                layout.Gap.ToString("0.000") + " m)");
            Program.Check(Math.Abs(layout.Width - measure.Measure("we can burn")) < 1e-6,
                "the phrase width matches the measured one-row text width (" +
                layout.Width.ToString("0.000") + " m)");

            var singleCap = LetterHeight.At(6.5, Presets.Default.WordHeight);
            var singleLayout = PhrasePlacement.Layout(window, 3, 1, new FontWordMeasure(font, singleCap),
                singleCap, row);
            Program.Check(singleLayout.Count == 1 && singleLayout.Words[0].Text == "brighter" &&
                          singleLayout.OneRow && singleLayout.SameHeightAndSize,
                "a 1-word cue is one same-size row box too");
        }

        private static void CheckWholePhraseSpot(TrueTypeFont font)
        {
            var track = BuildTrack();
            var window = track.BuildWindow(0, 2);
            var view = ScanView.Make(new Vec3(0.0, 1.7, 0.0), new Vec3(0.0, 0.0, 1.0),
                Vec3.Up, 60.0, 16.0 / 9.0);
            var settings = BuildSettings();
            var rules = BuildRules(settings);
            var baseMeasure = new FontWordMeasure(font, settings.WordHeight);
            var phraseText = PhrasePlacement.Text(window, 0, 3);

            var room = new FakeSurfaceRoom();
            room.Quad(new Vec3(0.0, 2.0, 6.0), new Vec3(1, 0, 0), new Vec3(0, 1, 0),
                0.7, 1.6, "narrow centre wall", "wall");
            room.Quad(new Vec3(0.0, 2.0, 10.0), new Vec3(1, 0, 0), new Vec3(0, 1, 0),
                7.5, 3.0, "wide far wall", "wall");
            var narrow = room.Find("narrow centre wall");
            var wide = room.Find("wide far wall");

            var hits = SearchPhrase(settings, rules, room, view, phraseText, baseMeasure,
                new List<Vec3>(), false);
            var chosen = hits.Count > 0 && hits[0].WordValid && !hits[0].WordSplit &&
                         hits[0].ColliderId == wide.Id;
            var allWide = hits.Count > 0;
            for (var i = 0; i < hits.Count; i++)
            {
                if (hits[i].ColliderId != wide.Id || hits[i].WordSplit)
                {
                    allWide = false;
                }
            }

            Program.Check(chosen && allWide,
                "the near narrow wall cannot hold the 3-word phrase; the next wider wall is chosen" +
                (hits.Count > 0 ? " (" + hits[0].Name + ", " + hits[0].Width.ToString("0.00") + " m)" : string.Empty));

            if (hits.Count > 0)
            {
                var hit = hits[0];
                var hitMeasure = new FontWordMeasure(font, hit.CapHeight);
                var layout = PhrasePlacement.Layout(window, 0, 3, hitMeasure, hit.CapHeight,
                    hit.RowHeight);
                Program.Check(PhrasePlacement.Fits(hit, layout) && layout.OneRow &&
                              layout.SameHeightAndSize && layout.LeftToRight &&
                              layout.GapWithinLineGap,
                    "the chosen phrase fits one surface as one row with one cap size and small gap (" +
                    layout.Width.ToString("0.00") + " m on " + hit.Width.ToString("0.00") + " m wall)");
                Program.Check(LocalPlacement.ViewAngle(view, hit.Point) <=
                              LocalPlacement.MaxViewAngleDegrees + 1e-6 &&
                              hit.Distance <= LocalPlacement.MaxDistanceMetres + 1e-6,
                    "the phrase spot is in front, near the view centre and inside the 15 m / 60 deg limit");
            }
            else
            {
                Program.Check(false, "the chosen phrase fits one surface as one row with one cap size and small gap");
                Program.Check(false, "the phrase spot is in front, near the view centre and inside the 15 m / 60 deg limit");
            }

            var narrowPoint = new Vec3(0.0, 1.7, 6.0);
            var narrowHit = MakeHit(view, narrow, narrowPoint, settings);
            var narrowQuery = MakePhraseQuery(phraseText, baseMeasure, settings, new List<ScreenBox>(), false);
            var narrowEval = WordPlacement.Evaluate(room, view, narrowHit, rules, narrowQuery);
            Program.Check(!narrowEval.Valid,
                "the near narrow wall is rejected for the whole phrase, not shrunk or split (" +
                narrowEval.Reason + ")");

            // A phrase behind a blocker is refused as one phrase: with AllowSplit off the
            // planner never returns a two-piece split for the cue words.
            var blocked = new FakeRoom();
            var blockedHits = SearchPhrase(settings, rules, blocked, view, phraseText, baseMeasure,
                new List<Vec3>(), false);
            var anySplit = false;
            for (var i = 0; i < blockedHits.Count; i++)
            {
                if (blockedHits[i].WordSplit || blockedHits[i].SplitPlan != null)
                {
                    anySplit = true;
                }
            }

            Program.Check(!anySplit,
                "a cue phrase is never split into pieces around a blocker or across walls");
        }

        private static void CheckWholePhraseFallback(TrueTypeFont font)
        {
            var track = BuildTrack();
            var window = track.BuildWindow(0, 2);
            var view = ScanView.Make(new Vec3(0.0, 1.7, 0.0), new Vec3(0.0, 0.0, 1.0),
                Vec3.Up, 60.0, 16.0 / 9.0);
            var settings = BuildSettings();
            var rules = BuildRules(settings);
            var baseMeasure = new FontWordMeasure(font, settings.WordHeight);
            var phraseText = PhrasePlacement.Text(window, 0, 3);

            var empty = new FakeSurfaceRoom();
            var hits = SearchPhrase(settings, rules, empty, view, phraseText, baseMeasure,
                new List<Vec3>(), false);
            Program.Check(hits.Count == 0,
                "an empty room has no surface spot for the 3-word phrase");

            var air = FallbackPlacement.NearPlayer(view, phraseText, baseMeasure, settings.WordHeight,
                settings.LineSpacing, 0, "no surface fits the phrase", new List<ScreenBox>(),
                new List<PlacedWordShape>(), empty, default(ScreenBox));
            Program.Check(air.WordValid && air.Fallback && air.Kind == "fallback",
                "with no fitting surface the whole phrase gets one in-view air panel" +
                (air.WordValid ? " at " + air.Distance.ToString("0.00") + " m" : string.Empty));
            if (air.WordValid)
            {
                var airMeasure = new FontWordMeasure(font, air.CapHeight);
                var layout = PhrasePlacement.Layout(window, 0, 3, airMeasure, air.CapHeight,
                    air.RowHeight);
                var angle = LocalPlacement.ViewAngle(view, air.SurfacePoint);
                var sideAngle = Math.Abs(LineSpotRules.AngleDegrees(view.Position, view.Right,
                    air.SurfacePoint) - 90.0);
                Program.Check(layout.Count == 3 && layout.Text == phraseText && layout.OneRow &&
                              layout.SameHeightAndSize && layout.LeftToRight &&
                              layout.GapWithinLineGap &&
                              layout.Width <= air.Width + 0.01 &&
                              layout.Height <= air.Height + 0.01,
                    "all 3 words sit whole on the same air panel, same cap size, one row, small gap (" +
                    layout.Width.ToString("0.00") + " m in " + air.Width.ToString("0.00") + " m panel)");
                Program.Check(air.Distance <= FallbackPlacement.NearDistance + 1e-6 &&
                              angle <= LocalPlacement.MaxViewAngleDegrees + 1e-6 &&
                              sideAngle <= 25.0,
                    "the whole-phrase air panel is in view near the centre, not behind or far off axis (" +
                    angle.ToString("0.0") + " deg)");
            }
            else
            {
                Program.Check(false, "all 3 words sit whole on the same air panel, same cap size, one row, small gap");
                Program.Check(false, "the whole-phrase air panel is in view near the centre, not behind or far off axis");
            }
        }

        private static void CheckWiring()
        {
            var painter = Read("src", "LiftoffLyrics", "SurfacePainter.cs");
            var placement = Read("src", "LiftoffLyrics.Core", "WordPlacement.cs");
            var fallback = Read("src", "LiftoffLyrics.Core", "FallbackPlacement.cs");
            Program.Check(painter.Contains("PhrasePlacement.CueCount") &&
                          painter.Contains("PhrasePlacement.Text") &&
                          painter.Contains("PhrasePlacement.Page") &&
                          painter.Contains("AllowSplit = phraseCount <= 1") &&
                          painter.Contains("if (phraseCount > 1)") &&
                          painter.Contains("var layoutText = page.Rows.Count > 0 ? page.Rows[0] : word;") &&
                          painter.Contains("page.RowWidths.Add(endX)") &&
                          painter.Contains("queue.Advance(page.WordCount)"),
                "the painter groups each cue into one phrase page, refuses phrase splits, and advances the whole group");
            Program.Check(painter.Contains("TryPlaceFallbackWord") &&
                          painter.Contains("_wordShapes, _scanner.WorldFor(cam), default(ScreenBox),") &&
                          !painter.Contains("_wordShapes, _scanner.WorldFor(cam), PreviousPlacedBox(cam));") &&
                          placement.Contains("PhrasePlacement.IsPhrase") &&
                          fallback.Contains("PhrasePlacement.IsPhrase"),
                "the fallback passes the whole phrase to one centre-first panel and both paths keep the phrase gap rule");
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

        private static WordQuery MakePhraseQuery(string text, IWordMeasure measure, ScanSettings settings,
            IList<ScreenBox> boxes, bool allowSplit)
        {
            return new WordQuery
            {
                Word = text,
                Measure = measure,
                BaseWordHeight = settings.WordHeight,
                Style = WorldStyle.Neon,
                PlacedBoxes = boxes,
                AllowSplit = allowSplit,
                MinReadableCapShare = 0.018,
                EyeLevelRange = 2.0,
                NoShrink = true
            };
        }

        private static List<SurfaceHitData> SearchPhrase(ScanSettings settings, PlacementRules rules,
            IRayWorld room, ScanView view, string text, IWordMeasure measure, IList<Vec3> taken,
            bool allowSplit)
        {
            var search = new SurfaceSearch(settings);
            var query = MakePhraseQuery(text, measure, settings, new List<ScreenBox>(), allowSplit);
            var hits = new List<SurfaceHitData>();
            search.Collect(view, room, taken, new LinePlacement(), rules, 0, 1, 2.0, hits,
                null, 0.0, null, null, query);
            return hits;
        }

        private static SurfaceHitData MakeHit(ScanView cam, FakeSurfaceRoom.Surface surface,
            Vec3 point, ScanSettings settings)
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
