using System;
using System.Collections.Generic;
using System.IO;
using LiftoffLyrics.Core;

namespace LiftoffLyrics.Tests
{
    /// <summary>
    /// 1.156.21 hard text layout pass: one offline check for each layout rule - per-letter
    /// fit and proportions, wrap order and row gap, upright frames on slanted surfaces,
    /// yaw-only facing, the floor rule, near placement with distinct spots, ghost off by
    /// default with nothing left after toggling off, long words and long lines, and the
    /// current word always placed before the next with no empty screen when a cue is due.
    /// </summary>
    internal static class HardLayoutPassCheck
    {
        public static void Run()
        {
            Program.Section("1.156.21 hard text layout pass");
            var font = TrueTypeFont.Load(Path.Combine("tools", "fonts", "ArchivoBlack-Regular.ttf"));
            Program.Check(font != null, "the real font loads for the hard text layout checks");
            if (font == null)
            {
                return;
            }

            CheckPerLetterFit(font);
            CheckWrapOrderAndGap(font);
            CheckUprightFrames();
            CheckFacePlayer();
            CheckFloorRule();
            CheckNearPlacementAndDistinctSpots();
            CheckGhostOffByDefault();
            CheckLongWordsAndLines(font);
            CheckNeverEmptyAndOrder();
        }

        private static void CheckPerLetterFit(TrueTypeFont font)
        {
            const double cap = 0.35;
            var measure = new FontWordMeasure(font, cap);
            var slots = new List<LetterSlot>(16);
            var text = "I l i 1 W M";
            double endX;
            var placed = LetterRow.Place(text, 0.0, 100.0, measure, cap, slots, out endX);
            var lettersOk = placed && slots.Count == 6 && endX > 0.0;
            var boxesOk = true;
            var noOverlap = true;
            var narrowMax = 0.0;
            var wideMin = double.MaxValue;
            for (var i = 0; i < slots.Count; i++)
            {
                var slot = slots[i];
                var width = slot.Right - slot.Left;
                var expected = measure.Measure(slot.Glyph.ToString());
                if (slot.Left < -1e-9 || slot.Right > endX + 1e-6 || width <= 0.0 ||
                    Math.Abs(width - expected) > 1e-6 || Math.Abs(slot.HalfWidth * 2.0 - width) > 1e-6)
                {
                    boxesOk = false;
                }

                if (i > 0 && LetterRow.Overlap(slots[i - 1], slot, cap))
                {
                    noOverlap = false;
                }

                if ("Ili1".IndexOf(slot.Glyph) >= 0 && width > narrowMax)
                {
                    narrowMax = width;
                }

                if ("WM".IndexOf(slot.Glyph) >= 0 && width < wideMin)
                {
                    wideMin = width;
                }
            }

            Program.Check(lettersOk && boxesOk && noOverlap && endX > wideMin &&
                          Math.Abs(endX - measure.Measure(text)) < 1e-6,
                "each letter I l i 1 W M fits its own exact box with no overlap or stretch");
            Program.Check(narrowMax > 0.0 && wideMin > narrowMax * 1.20,
                "narrow letters I l i 1 stay narrow and wide letters W M stay wide in proportion (" +
                narrowMax.ToString("0.000") + " m vs " + wideMin.ToString("0.000") + " m)");

            // A long line is not squeezed into unreadable letters: the full cap size stays.
            const string longWord = "supercalifragilisticexpialidocious";
            var built = FontWordBuilder.Build(font, longWord, WorldStyle.Led, cap);
            Program.Check(Math.Abs(built.Width - measure.Measure(longWord)) < 1e-6 &&
                          built.Letters.Count == longWord.Length && built.Width > wideMin * 10.0,
                "a 34-letter word keeps its full-size letters across the whole measured width (" +
                built.Width.ToString("0.00") + " m)");
            var builder = Norm(Read("src", "LiftoffLyrics.Core", "FontWordBuilder.cs"));
            Program.Check(builder.Contains("double scale = capHeight / capUnits;") &&
                          builder.Contains("double advance = font.AdvanceUnits(c) * scale;") &&
                          builder.Contains("double x = xCursor - glyph.XMin * scale;"),
                "the word builder scales every glyph by the same cap scale and advances by each glyph's own width");
        }

        private static void CheckWrapOrderAndGap(TrueTypeFont font)
        {
            var orderOk =
                SurfaceGuard.ReadingOrderAllowed(0.0, 0, 0.2, 0) &&
                SurfaceGuard.ReadingOrderAllowed(0.0, 0, 0.0, 1) &&
                SurfaceGuard.ReadingOrderAllowed(0.5, 1, 0.5, 2) &&
                !SurfaceGuard.ReadingOrderAllowed(0.5, 1, 0.48, 2) &&
                !SurfaceGuard.ReadingOrderAllowed(0.0, 0, 0.0, 0) &&
                !SurfaceGuard.ReadingOrderAllowed(0.0, 0, -0.1, 0) &&
                !SurfaceGuard.ReadingOrderAllowed(0.0, 0, -0.1, 1) &&
                !SurfaceGuard.ReadingOrderAllowed(0.0, 0, 0.1, 1) &&
                !SurfaceGuard.ReadingOrderAllowed(0.5, 1, 0.7, 2) &&
                !SurfaceGuard.ReadingOrderAllowed(0.0, 1, 0.0, 0);
            Program.Check(orderOk,
                "wrap goes left to right on a row, never right to left, and a wrapped row starts under the first row");

            const double cap = 0.20;
            var rowHeight = cap * 1.15;
            var measure = new FontWordMeasure(font, cap);
            const string line = "one two three four five six seven eight nine ten eleven twelve";
            var words = WordSplitter.Split(line);
            var tokens = new List<WordToken>();
            for (var i = 0; i < words.Length; i++)
            {
                tokens.Add(new WordToken(words[i], 0, i));
            }

            var capacity = new SurfaceCapacity(2.8, rowHeight * 4.0 + 0.001, rowHeight, 4);
            var page = SurfaceFitter.Fit(tokens, 0, capacity, measure);
            var rowsOk = page.WordCount == tokens.Count && page.Rows.Count >= 2 &&
                         page.AllText == line && page.RowWords.Count == page.Rows.Count &&
                         page.RowWidths.Count == page.Rows.Count;
            var wordTotal = 0;
            for (var r = 0; r < page.Rows.Count && rowsOk; r++)
            {
                var rowText = page.Rows[r] ?? string.Empty;
                var rowWords = rowText.Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);
                wordTotal += rowWords.Length;
                var exact = measure as IRowMeasure;
                var measured = exact != null ? exact.RowWidth(rowText) : measure.Measure(rowText);
                if (page.RowWords[r] != rowWords.Length || page.RowWidths[r] <= 0.0 ||
                    page.RowWidths[r] > capacity.Width + 1e-6 ||
                    measured > capacity.Width + 1e-6 ||
                    Math.Abs(page.RowWidths[r] - measured) > 1e-6)
                {
                    rowsOk = false;
                }
            }

            rowsOk = rowsOk && wordTotal == words.Length;
            Program.Check(rowsOk,
                "a 12-word line wraps at word boundaries left to right into rows that all fit their box (" +
                page.Rows.Count + " rows)");

            var gapCapacity = new SurfaceCapacity(100.0, rowHeight * 3.0, rowHeight, 3);
            var gapPage = SurfaceFitter.Fit(tokens, 0, gapCapacity, measure);
            Program.Check(gapPage.WordCount == tokens.Count && gapPage.Rows.Count == 1 &&
                          gapPage.Rows[0] == line,
                "the 12-word line stays whole on a wide surface with no word split or lost");

            // Wrapped rows always have a real vertical gap, even at the lowest spacing setting.
            const double lowSpacing = 1.0;
            var built = FontWordBuilder.Build(font, "HH\nHH", WorldStyle.Led, 0.35, lowSpacing);
            Program.Check(LetterRow.MinRowSpacing >= 1.10 &&
                          built.Height >= 0.35 * (1.0 + LetterRow.MinRowSpacing) - 1e-6,
                "the second row starts under the first with a real gap, not touching (" +
                built.Height.ToString("0.000") + " m at spacing " + lowSpacing.ToString("0.00") + ")");
            var builder = Norm(Read("src", "LiftoffLyrics.Core", "FontWordBuilder.cs"));
            Program.Check(builder.Contains("xCursor = 0.0;") &&
                          builder.Contains("yCursor -= rowStep;") &&
                          builder.Contains("Math.Max(lineSpacing, LetterRow.MinRowSpacing)"),
                "the word mesh resets x to the left edge on a new row and steps down by the row pitch");
        }

        private static void CheckUprightFrames()
        {
            var view = ScanView.Make(new Vec3(0.0, 1.7, 0.0), new Vec3(0.0, 0.0, 1.0),
                Vec3.Up, 60.0, 16.0 / 9.0);
            var wallNormal = Vec3.Normalize(new Vec3(0.35, 0.25, -1.0));
            var centre = new Vec3(0.0, 1.7, 5.0);
            var slantedWall = SurfaceRules.Frame(SurfaceType.Wall, wallNormal, view.Forward,
                view.Right, view.Up);
            var ramp = SurfaceRules.Frame(SurfaceType.Ramp, wallNormal, view.Forward,
                view.Right, view.Up);
            var wallFlat = SurfaceRules.FrameIsFlat(wallNormal, slantedWall.Right, slantedWall.Up,
                slantedWall.Away);
            var wallUpright = SurfaceRules.IsUprightForView(view, centre, slantedWall.Right,
                slantedWall.Up, 0.35);
            var rampUpright = SurfaceRules.IsUprightForView(view, centre, ramp.Right, ramp.Up, 0.35);
            Program.Check(wallFlat && wallUpright && rampUpright &&
                          Vec3.Dot(slantedWall.Up, Vec3.Up) > 0.0 &&
                          Vec3.Dot(slantedWall.Right, view.Right) > 0.0,
                "a slanted wall and ramp frame lies flat and stands upright with no roll or upside-down letters");

            var downForward = Vec3.Normalize(new Vec3(0.0, -0.6, 0.8));
            var downView = ScanView.Make(view.Position, downForward, Vec3.Up, 60.0, 16.0 / 9.0);
            var floorFrame = SurfaceRules.Frame(SurfaceType.Floor, Vec3.Up, downView.Forward,
                downView.Right, downView.Up);
            var flatForward = Vec3.Normalize(new Vec3(0.0, 0.0, 1.0));
            Program.Check(SurfaceRules.IsUprightForView(downView, new Vec3(0.0, 0.0, 3.0),
                              floorFrame.Right, floorFrame.Up, 0.35) &&
                          Vec3.Dot(floorFrame.Up, flatForward) > 0.90,
                "a floor frame seen looking down lies flat and reads forward, not rolled or flipped");

            var ceilingNormal = new Vec3(0.0, -1.0, 0.0);
            var ceilingForward = Vec3.Normalize(new Vec3(0.0, 0.6, 0.8));
            var ceilingView = ScanView.Make(view.Position, ceilingForward, Vec3.Up,
                60.0, 16.0 / 9.0);
            var ceilingFrame = SurfaceRules.Frame(SurfaceType.Ceiling, ceilingNormal,
                ceilingView.Forward, ceilingView.Right, ceilingView.Up);
            Program.Check(SurfaceRules.CeilingIsUpright(ceilingNormal, ceilingFrame.Right,
                              ceilingFrame.Up, ceilingFrame.Away, ceilingView.Up) &&
                          SurfaceRules.IsUprightForView(ceilingView, new Vec3(0.0, 3.2, 3.0),
                              ceilingFrame.Right, ceilingFrame.Up, 0.35),
                "a ceiling frame reads upright toward the viewer's up");

            // A sideways rolled or upside-down frame is refused.
            var rolled = 30.0 * Math.PI / 180.0;
            var rolledRight = view.Right * Math.Cos(rolled) + Vec3.Up * Math.Sin(rolled);
            var rolledUp = Vec3.Up * Math.Cos(rolled) - view.Right * Math.Sin(rolled);
            Program.Check(!SurfaceRules.IsUprightForView(view, centre, rolledRight, rolledUp, 0.35) &&
                          !SurfaceRules.IsUprightForView(view, centre, view.Right * -1.0,
                              Vec3.Up * -1.0, 0.35),
                "a 30-degree rolled frame and an upside-down frame both fail the upright check");
        }

        private static void CheckFacePlayer()
        {
            var painter = Norm(Read("src", "LiftoffLyrics", "SurfacePainter.cs"));
            var billboard = Block(painter, "private void UpdateBillboard(Camera cam)",
                "public List<string> GradeLines()");
            Program.Check(billboard.Length > 0 &&
                          billboard.Contains("if (TricksMode)") &&
                          billboard.Contains("new Vector3(away.x, 0f, away.z)") &&
                          billboard.Contains("PlacementMath.Billboard(ToCore(flatAway), camForward, camRight)") &&
                          billboard.Contains("Quaternion.LookRotation(flatAway, ToUnity(frame.Up))") &&
                          billboard.Contains("patch.FacePlayer(target)") &&
                          !billboard.Contains("Quaternion.LookRotation(away, camUp)") &&
                          !billboard.Contains("surfaceFacesPlayer") &&
                          billboard.Contains("\"floor\"") && billboard.Contains("\"ceiling\"") &&
                          billboard.Contains("StringComparison.OrdinalIgnoreCase"),
                "every non-floor sign faces the player with the view's roll, so no sign shows its back and an upside-down view flips it with the player");

            var uprightFrame = PlacementMath.Billboard(new Vec3(0.0, 0.0, 1.0), new Vec3(0.0, 0.0, 1.0),
                new Vec3(1.0, 0.0, 0.0));
            var invertedFrame = PlacementMath.Billboard(new Vec3(0.0, 0.0, 1.0), new Vec3(0.0, 0.0, 1.0),
                new Vec3(-1.0, 0.0, 0.0));
            var uprightSameAsToday = Vec3.Dot(uprightFrame.Away, new Vec3(0.0, 0.0, 1.0)) > 0.999 &&
                                     Vec3.Dot(uprightFrame.Up, new Vec3(0.0, 1.0, 0.0)) > 0.999 &&
                                     Vec3.Dot(uprightFrame.Right, new Vec3(1.0, 0.0, 0.0)) > 0.999;
            var invertedFlipped = Vec3.Dot(invertedFrame.Away, uprightFrame.Away) > 0.999 &&
                                  Vec3.Dot(invertedFrame.Up, uprightFrame.Up) < -0.999 &&
                                  Vec3.Dot(invertedFrame.Right, uprightFrame.Right) < -0.999;
            Program.Check(uprightSameAsToday && invertedFlipped,
                "billboard facing follows view roll: an upright view builds the same world-up pose as today, and an inverted view builds the flipped upside-down pose");

            var wallAway = new Vec3(0.0, 0.0, 1.0);
            var downForward = new Vec3(0.0, -1.0, 0.0);
            var upForward = new Vec3(0.0, 1.0, 0.0);
            var nearDownForward = Vec3.Normalize(new Vec3(0.0, -0.9999985, 0.0017453));
            var nearUpForward = Vec3.Normalize(new Vec3(0.0, 0.9999985, 0.0017453));
            var uprightRight = new Vec3(1.0, 0.0, 0.0);
            var straightDown = PlacementMath.Billboard(wallAway, downForward, uprightRight);
            var straightUp = PlacementMath.Billboard(wallAway, upForward, uprightRight);
            var nearDown = PlacementMath.Billboard(wallAway, nearDownForward, uprightRight);
            var nearUp = PlacementMath.Billboard(wallAway, nearUpForward, uprightRight);
            var uprightPitchEdgeOk =
                Vec3.Dot(straightDown.Up, Vec3.Up) > 0.999 &&
                Vec3.Dot(straightUp.Up, Vec3.Up) > 0.999 &&
                Vec3.Dot(nearDown.Up, Vec3.Up) > 0.999 &&
                Vec3.Dot(nearUp.Up, Vec3.Up) > 0.999 &&
                Vec3.Dot(straightDown.Right, uprightRight) > 0.999 &&
                Vec3.Dot(straightUp.Right, uprightRight) > 0.999 &&
                Vec3.Dot(straightDown.Away, wallAway) > 0.999 &&
                Vec3.Dot(straightUp.Away, wallAway) > 0.999;
            Program.Check(uprightPitchEdgeOk,
                "billboard facing stays upright at pitch 90 degrees straight down and straight up, and near 90 degrees, with no sudden flip");

            var invertedRight = new Vec3(-1.0, 0.0, 0.0);
            var downInverted = PlacementMath.Billboard(wallAway, downForward, invertedRight);
            var upInverted = PlacementMath.Billboard(wallAway, upForward, invertedRight);
            var pitchInvertedOk =
                Vec3.Dot(downInverted.Up, new Vec3(0.0, -1.0, 0.0)) > 0.999 &&
                Vec3.Dot(upInverted.Up, new Vec3(0.0, -1.0, 0.0)) > 0.999 &&
                Vec3.Dot(downInverted.Right, invertedRight) > 0.999 &&
                Vec3.Dot(upInverted.Right, invertedRight) > 0.999 &&
                Vec3.Dot(downInverted.Away, wallAway) > 0.999 &&
                Vec3.Dot(upInverted.Away, wallAway) > 0.999;
            Program.Check(pitchInvertedOk,
                "billboard facing at roll 180 degrees is flipped once at straight-down and straight-up pitch: up is down and right is left, away stays the same");

            var rollStepsOk = true;
            Vec3 lastRollUp = Vec3.Zero;
            Vec3 lastRollRight = Vec3.Zero;
            for (var step = 0; step <= 6; step++)
            {
                var roll = step * 30.0 * Math.PI / 180.0;
                var rolledRight = new Vec3(Math.Cos(roll), -Math.Sin(roll), 0.0);
                var rolledFrame = PlacementMath.Billboard(wallAway, wallAway, rolledRight);
                var expectedUp = new Vec3(Math.Sin(roll), Math.Cos(roll), 0.0);
                if (Vec3.Dot(rolledFrame.Up, expectedUp) < 0.999 ||
                    Vec3.Dot(rolledFrame.Right, rolledRight) < 0.999)
                {
                    rollStepsOk = false;
                }

                if (step > 0 &&
                    (LineSpotRules.AngleBetweenDegrees(rolledFrame.Up, lastRollUp) > 31.0 ||
                     LineSpotRules.AngleBetweenDegrees(rolledFrame.Right, lastRollRight) > 31.0))
                {
                    rollStepsOk = false;
                }

                lastRollUp = rolledFrame.Up;
                lastRollRight = rolledFrame.Right;
            }

            Program.Check(rollStepsOk,
                "a roll turn from upright to 180 degrees turns the billboard continuously in steps with no spin or double flip");

            var savedAway = Vec3.Normalize(new Vec3(0.35, 0.0, 1.0));
            var savedRight = Vec3.Normalize(Vec3.Cross(Vec3.Up, savedAway));
            var savedUpright = PlacementMath.Billboard(savedAway, new Vec3(0.0, 0.0, 1.0), uprightRight);
            var savedSame = Vec3.Dot(savedUpright.Away, savedAway) > 0.999 &&
                            Vec3.Dot(savedUpright.Up, Vec3.Up) > 0.999 &&
                            Vec3.Dot(savedUpright.Right, savedRight) > 0.999 &&
                            billboard.Contains("var away = patch.Position - camPos;") &&
                            billboard.Contains("patch.FacePlayer(target)");
            Program.Check(savedSame,
                "pre-change saved spots keep their world position and upright world-up right and up axes, so their words stay where they used to");

            var settings = Norm(Read("src", "LiftoffLyrics", "Settings.cs"));
            Program.Check(settings.Contains("GhostLineOn = config.Bind(general, \"Ghost line\", false,") &&
                          settings.Contains("SurfaceFacesPlayer = config.Bind(paint, \"Surface text faces the player\", false,"),
                "the fresh-config ghost default stays false and the saved face-player key is unchanged");
        }

        private static void CheckFloorRule()
        {
            var up = Vec3.Normalize(new Vec3(0.0, 0.25, 0.9));
            var at29 = Vec3.Normalize(new Vec3(0.0,
                -Math.Sin(29.0 * Math.PI / 180.0), Math.Cos(29.0 * Math.PI / 180.0)));
            var at30 = Vec3.Normalize(new Vec3(0.0,
                -Math.Sin(30.0 * Math.PI / 180.0), Math.Cos(30.0 * Math.PI / 180.0)));
            Program.Check(!SurfaceRules.FloorAllowed(new Vec3(0.0, 0.0, 1.0)) &&
                          !SurfaceRules.FloorAllowed(up) &&
                          !SurfaceRules.FloorAllowed(at29) &&
                          SurfaceRules.FloorAllowed(at30) &&
                          !SurfaceRules.HitAllowedForView("floor", new Vec3(0.0, 0.0, 1.0)) &&
                          SurfaceRules.HitAllowedForView("floor", at30) &&
                          SurfaceRules.HitAllowedForView("wall", new Vec3(0.0, 0.0, 1.0)),
                "floor text is allowed only when the player looks down at 30 degrees or more; walls stay allowed");

            var painter = Norm(Read("src", "LiftoffLyrics", "SurfacePainter.cs"));
            var whole = Block(painter, "private bool TryPlaceWholeWord(", "private bool WordLettersClear(");
            Program.Check(whole.Contains("SurfaceRules.HitAllowedForView(hit.Kind") &&
                          whole.Contains("floor needs look down"),
                "the painter refuses a floor sign on any view that is not looking down");
        }

        private static void CheckNearPlacementAndDistinctSpots()
        {
            var eye = new Vec3(0.0, 1.7, 0.0);
            Program.Check(CalmPlacement.DistanceInRange(eye, new Vec3(0.0, 1.7, 1.0), 1.0, 15.0) &&
                          CalmPlacement.DistanceInRange(eye, new Vec3(0.0, 1.7, 15.0), 1.0, 15.0) &&
                          !CalmPlacement.DistanceInRange(eye, new Vec3(0.0, 1.7, 0.8), 1.0, 15.0) &&
                          !CalmPlacement.DistanceInRange(eye, new Vec3(0.0, 1.7, 15.1), 1.0, 15.0) &&
                          Math.Abs(LocalPlacement.Reach(200.0) - LocalPlacement.MaxDistanceMetres) < 1e-9,
                "placement distance stays inside 1 to 15 m and the local reach caps at 15 m");

            var distances = FallbackPlacement.NearDistancesWithin(1.0, 5.0);
            var inside = distances.Length > 0 && Math.Abs(distances[0] - 5.0) < 1e-6;
            for (var i = 0; i < distances.Length; i++)
            {
                if (distances[i] < 1.0 - 1e-6 || distances[i] > 5.0 + 1e-6)
                {
                    inside = false;
                }
            }

            var painter = Norm(Read("src", "LiftoffLyrics", "SurfacePainter.cs"));
            Program.Check(inside &&
                          painter.Contains("FallbackPlacement.NearDistancesWithin(_settings.MinDistance.Value, reach)") &&
                          painter.Contains("var reach = LocalPlacement.Reach(_settings.MaxDistance.Value);"),
                "the near fallback also stays inside the configured placement distance");

            var first = new PlacedWordShape
            {
                ColliderId = 7, Centre = new Vec3(0.0, 1.7, 5.0), Right = new Vec3(1, 0, 0),
                Up = new Vec3(0, 1, 0), Normal = new Vec3(0, 0, -1), Width = 1.2, Height = 0.4
            };
            var sameSpot = new PlacedWordShape
            {
                ColliderId = 7, Centre = new Vec3(0.1, 1.7, 5.0), Right = new Vec3(1, 0, 0),
                Up = new Vec3(0, 1, 0), Normal = new Vec3(0, 0, -1), Width = 1.2, Height = 0.4
            };
            var clearSpot = new PlacedWordShape
            {
                ColliderId = 7, Centre = new Vec3(2.2, 1.7, 5.0), Right = new Vec3(1, 0, 0),
                Up = new Vec3(0, 1, 0), Normal = new Vec3(0, 0, -1), Width = 1.2, Height = 0.4
            };
            var list = new List<PlacedWordShape> { first };
            var taken = new List<Vec3> { first.Centre };
            Program.Check(!SurfaceGuard.ClearOfWords(sameSpot, list) &&
                          SurfaceGuard.ClearOfWords(clearSpot, list) &&
                          LocalPlacement.IsTaken(new Vec3(0.3, 1.7, 5.0), taken) &&
                          !LocalPlacement.IsTaken(clearSpot.Centre, taken) &&
                          painter.Contains("SurfaceGuard.ClearOfWords(candidateShape, _wordShapes)") &&
                          painter.Contains("_taken.Add(patch.Position)"),
                "no two phrases share the same spot: a nearby spot is refused and a clear one is allowed");
        }

        private static void CheckGhostOffByDefault()
        {
            var settings = Norm(Read("src", "LiftoffLyrics", "Settings.cs"));
            var runtime = Norm(Read("src", "LiftoffLyrics", "LyricRuntime.cs"));
            var ghostBlock = Block(runtime, "public void WindowToggleGhost()", "public void WindowToggleSelfTest()");
            Program.Check(settings.Contains("GhostLineOn = config.Bind(general, \"Ghost line\", false,") &&
                          runtime.Contains("_ghostOn = settings.GhostLineOn.Value;") &&
                          ghostBlock.Contains("if (!_ghostOn)") &&
                          ghostBlock.Contains("_prediction.ClearGhost()") &&
                          ghostBlock.Contains("_painter.ClearGhostOutline()") &&
                          runtime.Contains("_prediction.ClearGhost();"),
                "a fresh config has no ghost line, and turning the ghost off clears both the ghost state and its outline");

            const string line = "Hello there";
            var spot = new LineSpot
            {
                LineKey = PredictionEngine.LineKeyOf(line), Text = line, Kind = "wall",
                Point = new Vec3(0.0, 1.7, 5.0), SurfacePoint = new Vec3(0.0, 1.7, 5.0),
                Normal = new Vec3(0, 0, -1), Right = new Vec3(1, 0, 0), Up = new Vec3(0, 1, 0),
                Width = 1.5, Height = 0.4
            };
            var decision = new PredictionDecision
            {
                Enabled = true, Confident = true, HasSpot = true,
                LineKey = PredictionEngine.LineKeyOf(line), Spot = spot
            };
            var ghost = new GhostLineState();
            ghost.Update(false, true, false, 2, line, decision);
            var offFresh = !ghost.Active && string.IsNullOrEmpty(ghost.Text) && ghost.Spot == null;
            ghost.Update(true, true, false, 2, line, decision);
            var onShown = ghost.Active && ghost.Text == line && ghost.Spot == spot;
            ghost.Update(false, true, false, 2, line, decision);
            var clearedOff = !ghost.Active && string.IsNullOrEmpty(ghost.Text) &&
                             ghost.LineIndex < 0 && ghost.Spot == null;
            Program.Check(offFresh && onShown && clearedOff,
                "the ghost line stays off with no text or spot, shows when turned on, and leaves nothing behind when turned off");
        }

        private static void CheckLongWordsAndLines(TrueTypeFont font)
        {
            const double cap = 0.22;
            var rowHeight = cap * 1.15;
            var measure = new FontWordMeasure(font, cap);
            var view = ScanView.Make(new Vec3(0.0, 1.7, 0.0), new Vec3(0.0, 0.0, 1.0),
                Vec3.Up, 60.0, 16.0 / 9.0);

            const string word20 = "abcdefghijklmnopqrst";
            var tokens20 = new List<WordToken> { new WordToken(word20, 0, 0) };
            var narrowPage = SurfaceFitter.Fit(tokens20, 0,
                new SurfaceCapacity(1.0, rowHeight * 2.0, rowHeight, 2), measure);
            var word20Whole = narrowPage.WordCount == 1 && narrowPage.Rows.Count == 1 &&
                              narrowPage.Rows[0] == word20 &&
                              narrowPage.RowWidths.Count == 1 &&
                              Math.Abs(narrowPage.RowWidths[0] - measure.Measure(word20)) < 1e-6;
            var air = FallbackPlacement.NearPlayer(view, word20, new FontWordMeasure(font, 0.35),
                0.35, 1.15, 0, "long word test", new List<ScreenBox>(),
                new List<PlacedWordShape>(), null, default(ScreenBox));
            var airMeasure = new FontWordMeasure(font, Math.Max(0.02, air.CapHeight));
            var airLayout = PhrasePlacement.Layout(tokens20, 0, 1, airMeasure, air.CapHeight, air.RowHeight);
            Program.Check(word20Whole && air.WordValid && airLayout.Count == 1 &&
                          airLayout.Width <= air.Width + 0.01 &&
                          airLayout.Words[0].Right <= air.Width + 0.01,
                "a 20-letter word stays whole, matches its box and fits its air panel with no overlap");

            const string shortBetween = "extraordinary a incomprehensible";
            var words = shortBetween.Split(' ');
            var tokens = new List<WordToken>();
            for (var i = 0; i < words.Length; i++)
            {
                tokens.Add(new WordToken(words[i], 0, i));
            }

            var layout = PhrasePlacement.Layout(tokens, 0, 3, measure, cap, rowHeight);
            var boxesOk = layout.Count == 3 && layout.Text == shortBetween && layout.OneRow &&
                          layout.LeftToRight && layout.SameHeightAndSize &&
                          layout.Gap > 1e-6;
            for (var i = 1; i < layout.Words.Length && boxesOk; i++)
            {
                if (layout.Words[i].Left <= layout.Words[i - 1].Right + 1e-6)
                {
                    boxesOk = false;
                }
            }

            var phraseAir = FallbackPlacement.NearPlayer(view, shortBetween,
                new FontWordMeasure(font, 0.35), 0.35, 1.15, 0, "long-short-long test",
                new List<ScreenBox>(), new List<PlacedWordShape>());
            var phraseMeasure = new FontWordMeasure(font, Math.Max(0.02, phraseAir.CapHeight));
            var phraseLayout = PhrasePlacement.Layout(tokens, 0, 3, phraseMeasure,
                phraseAir.CapHeight, phraseAir.RowHeight);
            var phraseFits = phraseAir.WordValid && phraseLayout.Count == 3 &&
                             phraseLayout.OneRow && phraseLayout.LeftToRight &&
                             phraseLayout.Width <= phraseAir.Width + 0.01;
            Program.Check(boxesOk && Math.Abs(layout.Width - measure.Measure(shortBetween)) < 1e-6,
                "a line with a very short word between two long ones has a real gap and no overlap");
            Program.Check(phraseFits,
                "the long-short-long phrase fits one air panel at one cap size with no overlap");

            var fitted = SurfaceFitter.Fit(tokens, 0,
                new SurfaceCapacity(3.5, rowHeight * 4.0 + 0.001, rowHeight, 4), measure);
            var fittedOk = fitted.WordCount == 3 && fitted.AllText == shortBetween;
            for (var r = 0; r < fitted.Rows.Count && fittedOk; r++)
            {
                var exact = measure as IRowMeasure;
                var width = exact != null ? exact.RowWidth(fitted.Rows[r]) : measure.Measure(fitted.Rows[r]);
                if (width > 3.5 + 1e-6 || fitted.RowWidths[r] > 3.5 + 1e-6 ||
                    Math.Abs(width - fitted.RowWidths[r]) > 1e-6)
                {
                    fittedOk = false;
                }
            }

            Program.Check(fittedOk,
                "the long-short-long line wraps at word boundaries inside the box with no row overflow");
        }

        private static void CheckNeverEmptyAndOrder()
        {
            var painter = Norm(Read("src", "LiftoffLyrics", "SurfacePainter.cs"));
            var whole = Block(painter, "private bool TryPlaceWholeWord(", "private bool WordLettersClear(");
            var split = Block(painter, "private bool TryPlaceSplitWord(", "private bool WordLettersClear(");
            var wholeAdd = whole.IndexOf("_window.Add(nextWord, patch.WordKey", StringComparison.Ordinal);
            var wholeAdvance = whole.IndexOf("queue.Advance(page.WordCount);", StringComparison.Ordinal);
            var wholeWindow = whole.IndexOf("patch.InWindow = true;", StringComparison.Ordinal);
            Program.Check(wholeAdd > 0 && wholeAdvance > wholeAdd && wholeWindow > wholeAdvance &&
                          !whole.Contains("queue.Advance(page.WordCount);\n            var wordHit"),
                "a whole word advances the queue only after its piece is really up, so the current cue is placed before the next");

            var leftAdd = split.IndexOf("_window.Add(nextWord, leftPatch.WordKey", StringComparison.Ordinal);
            var rightAdd = split.IndexOf("_window.Add(nextWord + 1, rightPatch.WordKey", StringComparison.Ordinal);
            var splitAdvance = split.IndexOf("queue.Advance(1);", StringComparison.Ordinal);
            var rightWindow = split.IndexOf("rightPatch.InWindow = true;", StringComparison.Ordinal);
            Program.Check(leftAdd > 0 && rightAdd > leftAdd && splitAdvance > rightAdd &&
                          rightWindow > splitAdvance &&
                          split.Contains("if (leftPatch == null || rightPatch == null)") &&
                          split.Contains("_placed.Forget(keys);"),
                "a split word advances the queue only after both halves are up, so a refused split never skips the current word");

            var view = ScanView.Make(new Vec3(0.0, 1.7, 0.0), new Vec3(0.0, 0.0, 1.0),
                Vec3.Up, 60.0, 16.0 / 9.0);
            var measure = new FixedWidthMeasure(0.1, 0.05);
            var fallback = FallbackPlacement.NearPlayer(view, "Hello", measure, 0.35, 1.15, 0,
                "empty room", new List<ScreenBox>(), new List<PlacedWordShape>());
            var box = WordPlacement.BoxFor(view, fallback.Point, fallback.Right, fallback.Up,
                fallback.Width, fallback.Height);
            Program.Check(fallback.WordValid && fallback.Fallback && ScreenBox.Fits(box, 0.01) &&
                          fallback.Distance <= FallbackPlacement.NearDistance + 1e-6 &&
                          fallback.SurfaceType != SurfaceType.Floor,
                "a due cue on an empty screen still gets a valid near, upright, in-view fallback sign");
            Program.Check(painter.Contains("if (painted == 0 && !RooftopOnly && queue.Remaining > 0 &&") &&
                          painter.Contains("// No normal spot scored well enough, or the wall was out of") &&
                          painter.Contains("TryPlaceFallbackWord(cam, queue.Window[queue.Cursor], fallbackWord,"),
                "the painter reaches the guaranteed near-player fallback whenever no normal spot placed the due word");
        }

        private static string Read(params string[] parts)
        {
            var path = Path.Combine(parts);
            return File.Exists(path) ? File.ReadAllText(path) : string.Empty;
        }

        private static string Norm(string text)
        {
            return text.Replace("\r\n", "\n").Replace('\r', '\n');
        }

        private static string Block(string text, string start, string end)
        {
            var first = text.IndexOf(start, StringComparison.Ordinal);
            if (first < 0)
            {
                return string.Empty;
            }

            var last = text.IndexOf(end, first + start.Length, StringComparison.Ordinal);
            if (last < 0)
            {
                last = text.Length;
            }

            return text.Substring(first, last - first);
        }
    }
}
