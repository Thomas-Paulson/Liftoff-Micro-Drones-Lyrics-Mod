using System;
using System.Collections.Generic;
using System.IO;
using LiftoffLyrics.Core;

namespace LiftoffLyrics.Tests
{
    /// <summary>
    /// 1.83.0 offline checks for spacing between phrases: a new phrase never overlaps a
    /// live or fading phrase, keeps the 0.5 m line gap, tries the next free spot on the
    /// same surface before another surface, prefers the cleaner of two equal-distance
    /// surfaces, and can reuse a spot once its old word has fully faded and retired.
    /// </summary>
    internal static class PhraseSpacingCheck
    {
        public static void Run()
        {
            Program.Section("phrase spacing: fading blocks, same wall first, clean wall, reuse after fade");

            CheckRules();
            var font = TrueTypeFont.Load(Path.Combine("tools", "fonts", "ArchivoBlack-Regular.ttf"));
            Program.Check(font != null, "the real font loads for the phrase spacing checks");
            if (font == null)
            {
                return;
            }

            CheckFadingPhraseAndReuse(font);
            CheckSameSurfaceBeforeFarther(font);
            CheckCleanEqualDistanceSurface(font);
            CheckFadingAirPanel(font);
            CheckWiring();
        }

        private static LyricTrack BuildTrack()
        {
            return LyricFormat.Parse(
                "[00:10.00]we can burn brighter\n[00:14.00]hold the line\n",
                "spacing.lrc", 3.4).Finish();
        }

        private static string PhraseText(LyricTrack track)
        {
            var window = track.BuildWindow(0, 2);
            var count = PhrasePlacement.CueCount(window, 0, track, CueRules.Defaults());
            return PhrasePlacement.Text(window, 0, count);
        }

        private static void CheckRules()
        {
            Program.Check(LocalPlacement.AboutSameDistance(8.0, 8.5) &&
                          LocalPlacement.AboutSameDistance(8.0, 8.7) &&
                          !LocalPlacement.AboutSameDistance(8.0, 10.0) &&
                          Math.Abs(LocalPlacement.SameDistanceShare - 0.10) < 1e-9,
                "two surfaces within 10 percent or 0.5 m count as about the same distance");

            var shapes = new List<PlacedWordShape>
            {
                new PlacedWordShape { ColliderId = 7, WordCount = 3 },
                new PlacedWordShape { ColliderId = 7, WordCount = 1 },
                new PlacedWordShape { ColliderId = 8, WordCount = 3 }
            };
            Program.Check(LocalPlacement.WordsOn(7, shapes) == 4 &&
                          LocalPlacement.WordsOn(8, shapes) == 3 &&
                          LocalPlacement.WordsOn(9, shapes) == 0 &&
                          new PlacedWordShape().WordCount == 1,
                "words on one surface count visible phrases as their cue word count");
        }

        private static void CheckFadingPhraseAndReuse(TrueTypeFont font)
        {
            var track = BuildTrack();
            var phrase = PhraseText(track);
            var view = ScanView.Make(new Vec3(0.0, 1.7, 0.0), new Vec3(0.0, 0.0, 1.0),
                Vec3.Up, 60.0, 16.0 / 9.0);
            var settings = BuildSettings();
            var rules = BuildRules(settings);
            var measure = new FontWordMeasure(font, settings.WordHeight);

            var room = new FakeSurfaceRoom();
            room.Quad(new Vec3(0.0, 2.0, 8.0), new Vec3(1, 0, 0), new Vec3(0, 1, 0),
                12.0, 4.0, "wide wall", "wall");
            var wall = room.Find("wide wall");

            var first = Search(settings, rules, room, view, phrase, measure,
                new List<Vec3>(), new List<PlacedWordShape>(), new List<ScreenBox>());
            Program.Check(first.Count > 0,
                "the first phrase gets a free spot on the wide wall");
            if (first.Count == 0)
            {
                return;
            }

            var oldHit = first[0];
            var oldShape = ShapeOf(oldHit);
            oldShape.WordCount = 3;
            var oldBox = ScreenBoxOf(view, oldHit);
            var taken = new List<Vec3> { oldHit.Point };
            var fadingShapes = new List<PlacedWordShape> { oldShape };
            var fadingBoxes = new List<ScreenBox> { oldBox };

            // The old phrase is still fading: its spot, shape and screen box are all held.
            SearchWithFading(settings, rules, room, view, phrase, measure, taken,
                fadingShapes, fadingBoxes, out var second, out var secondSearch);
            Program.Check(second.Count > 0 && second[0].ColliderId == wall.Id,
                "while the old phrase fades, the new phrase gets a free spot on the wall" +
                (second.Count > 0 ? " at " + LocalPlacement.ViewAngle(view, second[0].Point).ToString("0.0") + " deg" : string.Empty));

            var clearOfOld = second.Count > 0 && (second[0].Point - oldHit.Point).Length >= 1e-6;
            var minGap = double.MaxValue;
            var anyOverlap = false;
            for (var i = 0; i < secondSearch.LastWordCandidates.Count; i++)
            {
                var candidate = secondSearch.LastWordCandidates[i].Hit;
                var gap = SurfaceGuard.WordGap(ShapeOf(candidate), oldShape);
                if (gap < minGap)
                {
                    minGap = gap;
                }

                if (gap < SurfaceGuard.BetweenWordsGapMetres - 1e-6 ||
                    ScreenBox.Overlaps(ScreenBoxOf(view, candidate), oldBox, 0.02))
                {
                    anyOverlap = true;
                }
            }

            Program.Check(clearOfOld && second.Count > 0 && !anyOverlap &&
                          minGap >= SurfaceGuard.BetweenWordsGapMetres - 1e-6,
                "the new phrase never overlaps the fading phrase and keeps the 0.5 m line gap (" +
                (minGap == double.MaxValue ? "no candidates" : minGap.ToString("0.00") + " m") + ")");

            // Evaluate the old spot directly with the fading phrase still present.
            var overlapQuery = MakeQuery(phrase, measure, settings, fadingBoxes, fadingShapes);
            var oldEval = WordPlacement.Evaluate(room, view, oldHit, rules, overlapQuery);
            Program.Check(!oldEval.Valid,
                "the exact fading-phrase spot is rejected as a new phrase spot (" + oldEval.Reason + ")");

            // The old phrase has finished its fade and retired: its spot is free again.
            var third = Search(settings, rules, room, view, phrase, measure,
                new List<Vec3>(), new List<PlacedWordShape>(), new List<ScreenBox>());
            var reused = third.Count > 0 &&
                         (third[0].Point - oldHit.Point).Length <= 0.15;
            Program.Check(reused,
                "after the old phrase has fully faded and retired, its spot is reused" +
                (third.Count > 0
                    ? " (moved " + (third[0].Point - oldHit.Point).Length.ToString("0.00") + " m)"
                    : " (no third spot)"));
        }

        private static void CheckSameSurfaceBeforeFarther(TrueTypeFont font)
        {
            var track = BuildTrack();
            var phrase = PhraseText(track);
            var view = ScanView.Make(new Vec3(0.0, 1.7, 0.0), new Vec3(0.0, 0.0, 1.0),
                Vec3.Up, 60.0, 16.0 / 9.0);
            var settings = BuildSettings();
            var rules = BuildRules(settings);
            var measure = new FontWordMeasure(font, settings.WordHeight);

            var room = new FakeSurfaceRoom();
            // Near wall A covers the view centre and has room for a second phrase beside
            // the first. It is short, so the far wall B is visible above it near the centre.
            room.Quad(new Vec3(0.0, 1.7, 8.0), new Vec3(1, 0, 0), new Vec3(0, 1, 0),
                8.0, 1.0, "near wall", "wall");
            room.Quad(new Vec3(0.0, 6.0, 12.0), new Vec3(1, 0, 0), new Vec3(0, 1, 0),
                22.0, 8.0, "far wall", "wall");
            var near = room.Find("near wall");
            var far = room.Find("far wall");

            var first = Search(settings, rules, room, view, phrase, measure,
                new List<Vec3>(), new List<PlacedWordShape>(), new List<ScreenBox>());
            Program.Check(first.Count > 0 && first[0].ColliderId == near.Id,
                "the first phrase starts on the near wall at the view centre");
            if (first.Count == 0)
            {
                return;
            }

            var oldHit = first[0];
            var oldShape = ShapeOf(oldHit);
            var oldBox = ScreenBoxOf(view, oldHit);
            var taken = new List<Vec3> { oldHit.Point };
            var shapes = new List<PlacedWordShape> { oldShape };
            var boxes = new List<ScreenBox> { oldBox };

            SearchWithFading(settings, rules, room, view, phrase, measure, taken, shapes, boxes,
                out var second, out var secondSearch);
            Program.Check(second.Count > 0 && second[0].ColliderId == near.Id,
                "when the centre spot on the near wall is busy, the next free spot on that same wall wins" +
                (second.Count > 0
                    ? " (" + second[0].Name + " at " + LocalPlacement.ViewAngle(view, second[0].Point).ToString("0.0") + " deg)"
                    : " (no hit; reason=" + secondSearch.LastReason + " old=" + oldHit.Point.X.ToString("0.00") +
                      "," + oldHit.Point.Y.ToString("0.00") + "," + oldHit.Point.Z.ToString("0.00") +
                      " w=" + oldHit.Width.ToString("0.00") + " cand=" + secondSearch.LastWordCandidates.Count +
                      " reason=" + secondSearch.LastReason + ")"));

            var farHasFree = false;
            var farAngle = double.MaxValue;
            for (var i = 0; i < secondSearch.LastWordCandidates.Count; i++)
            {
                var candidate = secondSearch.LastWordCandidates[i].Hit;
                if (candidate.ColliderId == far.Id)
                {
                    var angle = LocalPlacement.ViewAngle(view, candidate.Point);
                    if (angle < farAngle)
                    {
                        farAngle = angle;
                    }

                    farHasFree = true;
                }
            }

            var chosenAngle = second.Count > 0 ? LocalPlacement.ViewAngle(view, second[0].Point) : 0.0;
            Program.Check(second.Count > 0 && second[0].ColliderId == near.Id && !farHasFree,
                "1.98.0: the far wall only had spots outside the 1.5 m eye band, so the same near wall wins" +
                (second.Count > 0
                    ? " (near wall at " + chosenAngle.ToString("0.0") + " deg)"
                    : " (no hit)"));

            // Same-wall preference still holds when a clean farther wall is inside the band
            // and closer to the view centre.
            var nearCandidate = new WordCandidate
            {
                Hit = new SurfaceHitData
                {
                    ColliderId = near.Id,
                    Point = new Vec3(5.0, 2.4, 8.0),
                    SurfacePoint = new Vec3(5.0, 2.4, 8.0),
                    Distance = 9.6
                },
                Score = 0.5
            };
            var farCandidate = new WordCandidate
            {
                Hit = new SurfaceHitData
                {
                    ColliderId = far.Id,
                    Point = new Vec3(0.0, 2.5, 12.0),
                    SurfacePoint = new Vec3(0.0, 2.5, 12.0),
                    Distance = 12.3
                },
                Score = 0.9
            };
            var ranked = new List<WordCandidate> { farCandidate, nearCandidate };
            LocalPlacement.SortWordCandidates(ranked, view, near.Id,
                new List<PlacedWordShape> { oldShape });
            Program.Check(ranked[0].Hit.ColliderId == near.Id,
                "the busy focus wall still wins over a clean farther wall inside the eye band and nearer the view centre");
        }

        private static void CheckCleanEqualDistanceSurface(TrueTypeFont font)
        {
            var track = BuildTrack();
            var phrase = PhraseText(track);
            var view = ScanView.Make(new Vec3(0.0, 1.7, 0.0), new Vec3(0.0, 0.0, 1.0),
                Vec3.Up, 60.0, 16.0 / 9.0);
            var settings = BuildSettings();
            var rules = BuildRules(settings);
            var measure = new FontWordMeasure(font, settings.WordHeight);

            var room = new FakeSurfaceRoom();
            room.Quad(new Vec3(-4.5, 2.0, 8.0), new Vec3(1, 0, 0), new Vec3(0, 1, 0),
                4.5, 3.0, "left wall", "wall");
            room.Quad(new Vec3(4.5, 2.0, 8.0), new Vec3(1, 0, 0), new Vec3(0, 1, 0),
                4.5, 3.0, "right wall", "wall");
            var left = room.Find("left wall");
            var right = room.Find("right wall");

            var clean = Search(settings, rules, room, view, phrase, measure,
                new List<Vec3>(), new List<PlacedWordShape>(), new List<ScreenBox>(), out var cleanSearch);
            var cleanLeft = false;
            var cleanRight = false;
            for (var i = 0; i < cleanSearch.LastWordCandidates.Count; i++)
            {
                var id = cleanSearch.LastWordCandidates[i].Hit.ColliderId;
                if (id == left.Id) cleanLeft = true;
                if (id == right.Id) cleanRight = true;
            }

            Program.Check(clean.Count > 0 && cleanLeft && cleanRight,
                "two equal-distance walls both offer a free phrase spot when clean");

            var shapes = new List<PlacedWordShape>();
            var boxes = new List<ScreenBox>();
            for (var i = 0; i < 3; i++)
            {
                var centre = new Vec3(-7.5 + i * 0.5, 4.2, 8.0);
                var shape = new PlacedWordShape
                {
                    ColliderId = left.Id,
                    Centre = centre,
                    Right = new Vec3(1, 0, 0),
                    Up = new Vec3(0, 1, 0),
                    Normal = new Vec3(0, 0, -1),
                    Width = 0.2,
                    Height = 0.2,
                    WordCount = 1
                };
                shapes.Add(shape);
                boxes.Add(ScreenBoxOfCentre(view, centre, shape.Right, shape.Up, shape.Width, shape.Height));
            }

            var cluttered = Search(settings, rules, room, view, phrase, measure,
                new List<Vec3>(), shapes, boxes, out var clutterSearch);
            var leftStillFree = false;
            for (var i = 0; i < clutterSearch.LastWordCandidates.Count; i++)
            {
                if (clutterSearch.LastWordCandidates[i].Hit.ColliderId == left.Id)
                {
                    leftStillFree = true;
                }
            }

            Program.Check(cluttered.Count > 0 && cluttered[0].ColliderId == right.Id &&
                          leftStillFree && LocalPlacement.WordsOn(left.Id, shapes) == 3 &&
                          LocalPlacement.WordsOn(right.Id, shapes) == 0,
                "the cleaner of two equal-distance walls is chosen over the wall holding 3 old words" +
                (cluttered.Count > 0
                    ? " (chose " + cluttered[0].Name + "; left wall still has " + leftStillFree + ")"
                    : string.Empty));
        }

        private static void CheckFadingAirPanel(TrueTypeFont font)
        {
            var track = BuildTrack();
            var phrase = PhraseText(track);
            var view = ScanView.Make(new Vec3(0.0, 1.7, 0.0), new Vec3(0.0, 0.0, 1.0),
                Vec3.Up, 60.0, 16.0 / 9.0);
            var settings = BuildSettings();
            var measure = new FontWordMeasure(font, settings.WordHeight);
            var empty = new FakeSurfaceRoom();

            var first = FallbackPlacement.NearPlayer(view, phrase, measure, settings.WordHeight,
                settings.LineSpacing, 0, "no surface", new List<ScreenBox>(),
                new List<PlacedWordShape>(), empty, default(ScreenBox));
            Program.Check(first.WordValid && first.Fallback,
                "the first phrase gets a centre-first air panel when no surface fits");
            if (!first.WordValid)
            {
                return;
            }

            var oldShape = ShapeOf(first);
            oldShape.WordCount = 3;
            var oldBox = ScreenBoxOf(view, first);
            var second = FallbackPlacement.NearPlayer(view, phrase, measure, settings.WordHeight,
                settings.LineSpacing, 0, "no surface", new List<ScreenBox> { oldBox },
                new List<PlacedWordShape> { oldShape }, empty, default(ScreenBox));
            var gap = second.WordValid ? SurfaceGuard.WordGap(ShapeOf(second), oldShape) : 0.0;
            var overlaps = second.WordValid && ScreenBox.Overlaps(ScreenBoxOf(view, second), oldBox, 0.02);
            Program.Check(second.WordValid && !overlaps &&
                          gap >= SurfaceGuard.BetweenWordsGapMetres - 1e-6 &&
                          (second.SurfacePoint - first.SurfacePoint).Length > 1e-6,
                "a new air phrase never overlaps a fading air phrase and keeps the 0.5 m line gap (" +
                gap.ToString("0.00") + " m)");
        }

        private static void CheckWiring()
        {
            var painter = Read("src", "LiftoffLyrics", "SurfacePainter.cs");
            var search = Read("src", "LiftoffLyrics.Core", "SurfaceSearch.cs");
            var local = Read("src", "LiftoffLyrics.Core", "LocalPlacement.cs");
            var fallback = Read("src", "LiftoffLyrics.Core", "FallbackPlacement.cs");
            Program.Check(search.Contains("LocalPlacement.SortWordCandidates(valid, cam, focusCollider, word.PlacedWords)") &&
                          search.Contains("!_wordMode && IsTaken(rayHit.Point, taken)") &&
                          search.Contains("wordWidth + SurfaceGuard.BetweenWordsGapMetres") &&
                          search.Contains("var focusCollider = word != null && _pending.Count > 0 ? _pending[0].ColliderId : 0;") &&
                          local.Contains("public static int WordsOn(") &&
                          local.Contains("public static bool AboutSameDistance(") &&
                          local.Contains("SameDistanceShare") &&
                          local.Contains("CompareSurfaces"),
                "the scan keeps a busy focus wall in play, steps a line gap apart, and ranks same-wall and clean equal-distance surfaces");
            Program.Check(painter.Contains("WordCount = patch.Phrase != null ? Mathf.Max(1, patch.Phrase.TotalWords) : 1") &&
                          painter.Contains("_boxes.Add(BoxFor(_patches[i], cam));") &&
                          painter.Contains("_wordShapes.Add(ShapeFor(_patches[i]));") &&
                          painter.Contains("_taken.Add(_patches[i].Position)") &&
                          painter.Contains("if (painted > 0)") &&
                          painter.Contains("_schedule.Invalidate();"),
                "the painter sends all live and fading word shapes and boxes to the scan, and refreshes the scan after each placement");
            Program.Check(painter.Contains("_patches.RemoveAt(index);") &&
                          painter.Contains("a spot is free again only after its word has fully faded and retired") &&
                          painter.Contains("FallbackPlacement.NearPlayer(view, word, measure, baseHeight,") &&
                          painter.Contains("_boxes,") &&
                          painter.Contains("_wordShapes, _scanner.WorldFor(cam), default(ScreenBox),") &&
                          fallback.Contains("BoxOverlaps(box, avoid)") &&
                          fallback.Contains("SurfaceGuard.ClearOfWords(ShapeOf(candidate), avoidWords)"),
                "a spot is freed only at retire, and air fallback avoids every live and fading box and word shape with the 0.5 m gap");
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

        private static WordQuery MakeQuery(string text, IWordMeasure measure, ScanSettings settings,
            IList<ScreenBox> boxes, IList<PlacedWordShape> shapes)
        {
            return new WordQuery
            {
                Word = text,
                Measure = measure,
                BaseWordHeight = settings.WordHeight,
                Style = WorldStyle.Neon,
                PlacedBoxes = boxes,
                PlacedWords = shapes,
                AllowSplit = false,
                MinReadableCapShare = 0.018,
                EyeLevelRange = 2.0,
                NoShrink = true
            };
        }

        private static List<SurfaceHitData> Search(ScanSettings settings, PlacementRules rules,
            IRayWorld room, ScanView view, string text, IWordMeasure measure, IList<Vec3> taken,
            IList<PlacedWordShape> shapes, IList<ScreenBox> boxes)
        {
            return Search(settings, rules, room, view, text, measure, taken, shapes, boxes,
                out _);
        }

        private static List<SurfaceHitData> Search(ScanSettings settings, PlacementRules rules,
            IRayWorld room, ScanView view, string text, IWordMeasure measure, IList<Vec3> taken,
            IList<PlacedWordShape> shapes, IList<ScreenBox> boxes, out SurfaceSearch search)
        {
            var hits = new List<SurfaceHitData>();
            SearchWithFading(settings, rules, room, view, text, measure, taken, shapes, boxes,
                out hits, out search);
            return hits;
        }

        private static void SearchWithFading(ScanSettings settings, PlacementRules rules,
            IRayWorld room, ScanView view, string text, IWordMeasure measure, IList<Vec3> taken,
            IList<PlacedWordShape> shapes, IList<ScreenBox> boxes,
            out List<SurfaceHitData> hits, out SurfaceSearch search)
        {
            search = new SurfaceSearch(settings);
            var query = MakeQuery(text, measure, settings, boxes, shapes);
            hits = new List<SurfaceHitData>();
            search.Collect(view, room, taken, new LinePlacement(), rules, 0, 1, 2.0, hits,
                null, 0.0, null, null, query);
        }

        private static PlacedWordShape ShapeOf(SurfaceHitData hit)
        {
            return new PlacedWordShape
            {
                ColliderId = hit.ColliderId,
                Centre = hit.Point,
                Right = hit.Right,
                Up = hit.Up,
                Normal = hit.Normal,
                Width = hit.Width,
                Height = hit.Height,
                WordCount = 1
            };
        }

        private static ScreenBox ScreenBoxOf(ScanView view, SurfaceHitData hit)
        {
            return ScreenBoxOfCentre(view, hit.Point, hit.Right, hit.Up, hit.Width, hit.Height);
        }

        private static ScreenBox ScreenBoxOfCentre(ScanView view, Vec3 centre, Vec3 right, Vec3 up,
            double width, double height)
        {
            var r = right * (Math.Max(0.02, width) * 0.5);
            var u = up * (Math.Max(0.02, height) * 0.5);
            var minX = double.MaxValue;
            var minY = double.MaxValue;
            var maxX = double.MinValue;
            var maxY = double.MinValue;
            for (var i = 0; i < 4; i++)
            {
                var sx = (i == 0 || i == 3) ? -1.0 : 1.0;
                var sy = i < 2 ? -1.0 : 1.0;
                double x, y, z;
                if (!view.Project(centre + r * sx + u * sy, out x, out y, out z) || z <= 0.01)
                {
                    return new ScreenBox();
                }

                if (x < minX) minX = x;
                if (x > maxX) maxX = x;
                if (y < minY) minY = y;
                if (y > maxY) maxY = y;
            }

            return ScreenBox.FromCorners(minX, minY, maxX, maxY);
        }

        private static string Read(params string[] parts)
        {
            var path = Path.Combine(parts);
            return File.Exists(path) ? File.ReadAllText(path) : string.Empty;
        }
    }
}
