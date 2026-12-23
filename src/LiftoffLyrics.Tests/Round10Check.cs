using System;
using System.Collections.Generic;
using System.IO;
using LiftoffLyrics.Core;

namespace LiftoffLyrics.Tests
{
    /// <summary>
    /// 1.122.0 round 10 rules conformance. One offline check for each rule that had no
    /// direct test: local reach and full-surface choice, replacement pose and facing,
    /// borderline HUD occlusion and two hidden words, floor pose and facing, and no
    /// local playback on first start or after the first song ends. No game is needed.
    /// </summary>
    internal static class Round10Check
    {
        public static void Run()
        {
            Program.Section("round 10 rules conformance (1.122.0)");

            var font = TrueTypeFont.Load(Path.Combine("tools", "fonts", "ArchivoBlack-Regular.ttf"));
            Program.Check(font != null, "the real font loads for the round 10 placement checks");
            if (font != null)
            {
                CheckNearPlacement(font);
                CheckFloorPose(font);
            }

            CheckReplacementPose();
            CheckBorderlineOcclusion();
            CheckTwoHiddenWords();
            CheckFirstStartMusic();
            CheckSongEndMusic();
        }

        private static void CheckNearPlacement(TrueTypeFont font)
        {
            var view = ScanView.Make(new Vec3(0.0, 1.7, 0.0), new Vec3(0.0, 0.0, 1.0),
                Vec3.Up, 60.0, 16.0 / 9.0);
            var settings = BuildSettings();
            var rules = BuildRules(settings);
            var measure = new FontWordMeasure(font, settings.WordHeight);

            // A far centre wall beyond 15 m is never picked over a nearby good side wall.
            var farRoom = new FakeSurfaceRoom();
            farRoom.Quad(new Vec3(0.0, 2.0, 20.0), new Vec3(1, 0, 0), new Vec3(0, 1, 0),
                8.0, 6.0, "far centre wall", "wall");
            farRoom.Quad(new Vec3(4.2, 2.0, 6.0), new Vec3(1, 0, 0), new Vec3(0, 1, 0),
                2.0, 2.5, "near good wall", "wall");
            var good = farRoom.Find("near good wall");
            var farHits = Search(settings, rules, farRoom, view, "near", measure, null);
            var nearWon = farHits.Count > 0;
            for (var i = 0; i < farHits.Count; i++)
            {
                if (farHits[i].ColliderId != good.Id ||
                    farHits[i].Distance > LocalPlacement.MaxDistanceMetres + 1e-6)
                {
                    nearWon = false;
                }
            }

            Program.Check(nearWon,
                "a wall 20 m away is never picked over a nearby good wall inside 15 m");

            // A nearby wall whose whole face is already full never beats a nearby good wall.
            var fullRoom = new FakeSurfaceRoom();
            fullRoom.Quad(new Vec3(0.0, 1.7, 4.5), new Vec3(1, 0, 0), new Vec3(0, 1, 0),
                1.2, 1.2, "full near wall", "wall");
            fullRoom.Quad(new Vec3(4.0, 1.7, 7.0), new Vec3(1, 0, 0), new Vec3(0, 1, 0),
                2.0, 2.5, "good side wall", "wall");
            var full = fullRoom.Find("full near wall");
            var side = fullRoom.Find("good side wall");
            var occupied = new List<PlacedWordShape>
            {
                new PlacedWordShape
                {
                    ColliderId = full.Id,
                    Centre = new Vec3(0.0, 1.7, 4.5),
                    Right = new Vec3(1, 0, 0),
                    Up = new Vec3(0, 1, 0),
                    Normal = new Vec3(0, 0, -1),
                    Width = 4.0,
                    Height = 4.0,
                    WordCount = 3
                }
            };
            var fullHits = Search(settings, rules, fullRoom, view, "near", measure, occupied);
            var goodWon = fullHits.Count > 0;
            for (var i = 0; i < fullHits.Count; i++)
            {
                if (fullHits[i].ColliderId != side.Id)
                {
                    goodWon = false;
                }
            }

            Program.Check(goodWon,
                "a nearby wall already full of words is never picked over a nearby good wall");
        }

        private static void CheckReplacementPose()
        {
            var painter = Read("src", "LiftoffLyrics", "SurfacePainter.cs");
            var replace = Slice(painter, "private bool TryReplaceOldWord(", "private bool TryPlaceWholeWord(");
            var billboard = Slice(painter, "private void UpdateBillboard(Camera cam)",
                "public List<string> GradeLines()");
            var patch = Read("src", "LiftoffLyrics", "PaintPatch.cs");
            var face = Slice(patch, "public void FacePlayer(Quaternion rotation)", "public void BeginDock()");

            var samePlace = replace.Contains("Point = best.Position") &&
                             replace.Contains("SurfacePoint = best.PlacementSurfacePoint") &&
                             replace.Contains("Normal = -(best.Rotation * Vector3.forward)") &&
                             replace.Contains("Right = best.Rotation * Vector3.right") &&
                             replace.Contains("Up = best.Rotation * Vector3.up") &&
                             replace.Contains("Rotation = best.Rotation") &&
                             replace.Contains("Width = best.PlacementBoxWidth") &&
                             replace.Contains("Height = best.PlacementBoxHeight") &&
                             replace.Contains("Rows = Mathf.Max(1, best.PlacementBoxRows)") &&
                             replace.Contains("CapHeight = best.CapHeight") &&
                             replace.Contains("RowHeight = best.RowHeight") &&
                             replace.Contains("best.Timing = WordReplacementRules.FadeTiming");
            var facesPlayer = billboard.Contains("PlacementMath.Billboard(ToCore(flatAway), camForward, camRight)") &&
                              billboard.Contains("Quaternion.LookRotation(flatAway, ToUnity(frame.Up))") &&
                              billboard.Contains("patch.FacePlayer(target)") &&
                              face.Contains("_rotation = rotation;") &&
                              face.Contains("_sign.SetPose(basePosition, rotation)");
            Program.Check(samePlace && facesPlayer,
                "the replacement word copies the old spot pose and size, then turns to face the player");
        }

        private static void CheckBorderlineOcclusion()
        {
            // 35% exactly stays on the wall; the next sample docks. 63/180 catches the
            // binary rounding error that used to dock an exact 35% share.
            var borderline = !HudDockRules.TooOccluded(0, 180) &&
                             !HudDockRules.TooOccluded(35, 100) &&
                             HudDockRules.TooOccluded(36, 100) &&
                             !HudDockRules.TooOccluded(63, 180) &&
                             HudDockRules.TooOccluded(64, 180) &&
                             !HudDockRules.TooOccluded(7, 20) &&
                             HudDockRules.TooOccluded(8, 20) &&
                             !HudDockRules.TooOccluded(8, HudOcclusion.SampleCount) &&
                             HudDockRules.TooOccluded(9, HudOcclusion.SampleCount);
            Program.Check(borderline,
                "35% hidden exactly never docks and one sample over 35% always docks");
        }

        private static void CheckTwoHiddenWords()
        {
            var pieces = new List<HudDockItem>();
            for (var i = 0; i < 5; i++)
            {
                pieces.Add(new HudDockItem
                {
                    Line = 0,
                    WordStart = i,
                    WordEnd = i,
                    FirstWord = i,
                    Active = true,
                    ShowAt = i
                });
            }

            var into = new List<HudDockItem>();
            var first = HudDockBoard.DockOccurrence(pieces, pieces[1], into);
            var firstOk = first && into.Count == 2 && into[0] == pieces[0] && into[1] == pieces[1];
            var second = HudDockBoard.DockOccurrence(pieces, pieces[3], into);
            var secondOk = second && into.Count == 2 && into[0] == pieces[2] && into[1] == pieces[3];
            var words = HudDockBoard.HudWords(pieces, 0);
            var allFour = words.Count == 4 && words[0] == 0 && words[1] == 1 &&
                          words[2] == 2 && words[3] == 3;
            Program.Check(firstOk && secondOk && allFour &&
                          pieces[0].Docked && pieces[1].Docked && pieces[2].Docked &&
                          pieces[3].Docked && !pieces[4].Docked &&
                          HudDockBoard.IsGapFree(pieces, 0) &&
                          HudDockBoard.DockedCount(pieces, 0) == 4,
                "two separately hidden words in one line dock in lyric order with no gap");
        }

        private static void CheckFloorPose(TrueTypeFont font)
        {
            var room = new FakeFlightRoom();
            var path = ScriptedFlightPath.RoomPass();
            var downView = ScriptedFlightPath.ViewAt(path[3]);
            var floor = room.Find("floor");
            var settings = BuildSettings();
            var rules = BuildRules(settings);
            var pointA = downView.Position + downView.Forward * 3.1;
            pointA = new Vec3(pointA.X, FakeFlightRoom.FloorY, pointA.Z);
            var hitA = MakeFloorHit(floor, pointA, downView, settings);
            var evalA = WordPlacement.Evaluate(room, downView, hitA, rules, MakeQuery("floor", font, settings));
            var pointB = new Vec3(pointA.X + 0.6, FakeFlightRoom.FloorY, pointA.Z);
            var hitB = MakeFloorHit(floor, pointB, downView, settings);
            var evalB = WordPlacement.Evaluate(room, downView, hitB, rules, MakeQuery("floor", font, settings));

            var valid = evalA.Valid && evalA.SurfaceType == SurfaceType.Floor &&
                        evalB.Valid && evalB.SurfaceType == SurfaceType.Floor;
            var chosen = evalA.Hit;
            var upright = valid && SurfaceRules.IsUprightForView(downView, chosen.Point,
                chosen.Right, chosen.Up, chosen.CapHeight);
            var flat = valid && SurfaceRules.FrameIsFlat(chosen.Normal, chosen.Right,
                chosen.Up, chosen.Away);
            var facing = valid && Vec3.Dot(Vec3.Normalize(chosen.Normal),
                Vec3.Normalize(downView.Position - chosen.SurfacePoint)) > 0.5;
            var height = valid &&
                         Math.Abs(chosen.SurfacePoint.Y - FakeFlightRoom.FloorY) < 1e-6 &&
                         Math.Abs(chosen.Point.Y - (FakeFlightRoom.FloorY +
                             WallFit.Standoff(WorldStyle.Neon, chosen.CapHeight))) < 1e-6 &&
                         Math.Abs(evalB.Hit.SurfacePoint.Y - FakeFlightRoom.FloorY) < 1e-6 &&
                         Math.Abs(evalB.Hit.Point.Y - (FakeFlightRoom.FloorY +
                             WallFit.Standoff(WorldStyle.Neon, evalB.Hit.CapHeight))) < 1e-6;
            Program.Check(valid && upright && flat && facing && height,
                "a floor word on a 35-degree down look is upright, flat, faces the player and keeps one height");
        }

        private static void CheckFirstStartMusic()
        {
            var runtime = Read("src", "LiftoffLyrics", "LyricRuntime.cs");
            var music = Read("src", "LiftoffLyrics", "LocalMusic.cs");
            var init = Slice(runtime, "private void InitMusic()", "music.Start(_settings.MusicOnStart.Value);");
            var start = Slice(music, "public void Start(bool play)", "public void Rescan()");
            Program.Check(init.Length > 0 && runtime.Contains("music.Start(_settings.MusicOnStart.Value);") &&
                          start.Contains("_wantPlay = play;") &&
                          start.Contains("Load(0, play);") &&
                          music.Contains("_source.playOnAwake = false;"),
                "first start loads a local song according to the saved music setting; off by default");
        }

        private static void CheckSongEndMusic()
        {
            var music = Read("src", "LiftoffLyrics", "LocalMusic.cs");
            var runtime = Read("src", "LiftoffLyrics", "LyricRuntime.cs");
            var update = Slice(music, "public void Update()", "public bool Toggle()");
            Program.Check(update.Length > 0 &&
                          update.Contains("if (!_source.isPlaying)") &&
                          update.Contains("_wantPlay = false;") &&
                          update.Contains("ended; stopped.") &&
                          !update.Contains("Next(") &&
                          !update.Contains("Load(") &&
                          !update.Contains("_source.Play(") &&
                          runtime.Contains("_music.Update();") &&
                          !runtime.Contains("playing the next song in"),
                "after the first local song ends nothing starts by itself; the next song waits for the user");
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

        private static WordQuery MakeQuery(string word, TrueTypeFont font, ScanSettings settings)
        {
            return new WordQuery
            {
                Word = word,
                Measure = new FontWordMeasure(font, settings.WordHeight),
                BaseWordHeight = settings.WordHeight,
                Style = WorldStyle.Neon,
                PlacedBoxes = new List<ScreenBox>(),
                AllowSplit = false,
                MinReadableCapShare = 0.018,
                EyeLevelRange = 2.0
            };
        }

        private static List<SurfaceHitData> Search(ScanSettings settings, PlacementRules rules,
            IRayWorld room, ScanView view, string word, IWordMeasure measure,
            IList<PlacedWordShape> placedWords)
        {
            var search = new SurfaceSearch(settings);
            var query = new WordQuery
            {
                Word = word,
                Measure = measure,
                BaseWordHeight = settings.WordHeight,
                Style = WorldStyle.Neon,
                PlacedBoxes = new List<ScreenBox>(),
                PlacedWords = placedWords,
                AllowSplit = false,
                MinReadableCapShare = 0.018,
                EyeLevelRange = 2.0
            };
            var hits = new List<SurfaceHitData>();
            search.Collect(view, room, new List<Vec3>(), new LinePlacement(), rules, 0, 1, 2.0,
                hits, null, 0.0, null, null, query);
            return hits;
        }

        private static SurfaceHitData MakeFloorHit(FakeSurfaceRoom.Surface surface, Vec3 point,
            ScanView cam, ScanSettings settings)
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

        private static string Slice(string text, string start, string end)
        {
            var from = text.IndexOf(start, StringComparison.Ordinal);
            if (from < 0)
            {
                return string.Empty;
            }

            var to = text.IndexOf(end, from + start.Length, StringComparison.Ordinal);
            return to > from ? text.Substring(from, to - from) : string.Empty;
        }

        private static string Read(params string[] parts)
        {
            var path = Path.Combine(parts);
            return File.Exists(path) ? File.ReadAllText(path) : string.Empty;
        }
    }
}
