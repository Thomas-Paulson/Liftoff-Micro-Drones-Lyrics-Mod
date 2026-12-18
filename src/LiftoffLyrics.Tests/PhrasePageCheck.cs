using System;
using System.Collections.Generic;
using System.IO;
using LiftoffLyrics.Core;

namespace LiftoffLyrics.Tests
{
    /// <summary>
    /// 1.84.0 offline checks for consecutive phrase layout: phrase 2 goes one row below
    /// phrase 1 on the same surface while phrase 1 is in view, keeps the same cap size,
    /// left edge and 0.5 m row gap; a turn away starts fresh at the new view centre;
    /// a blocked row uses the nearest close spot; when no close wall spot fits, the
    /// centre-first air panel is used.
    /// </summary>
    internal static class PhrasePageCheck
    {
        public static void Run()
        {
            Program.Section("phrase page: next row below, same wall, turn fresh, close fallback, air panel");

            CheckPitchAndScreenRule();
            CheckReadableBandRule();
            var font = TrueTypeFont.Load(Path.Combine("tools", "fonts", "ArchivoBlack-Regular.ttf"));
            Program.Check(font != null, "the real font loads for the phrase page checks");
            if (font == null)
            {
                return;
            }

            CheckSecondPhraseBelowSameWall(font);
            CheckTurnStartsFreshAtNewCentre(font);
            CheckOutOfRangeStartsFresh(font);
            CheckBelowBandStartsNewColumn(font);
            CheckAboveBandStartsFresh(font);
            CheckNewColumnNoRoomFallsToAir(font);
            CheckBlockedRowUsesCloseSpot(font);
            CheckNoRoomFallsToAirPanel(font);
            CheckWiring();
        }

        private static LyricTrack BuildTrack()
        {
            return LyricFormat.Parse(
                "[00:10.00]we can burn brighter\n[00:14.00]hold the line\n",
                "page.lrc", 3.4).Finish();
        }

        private static LyricTrack BuildShortTrack()
        {
            return LyricFormat.Parse(
                "[00:10.00]we can burn brighter\n[00:14.00]go\n",
                "page-short.lrc", 3.4).Finish();
        }

        private static string PhraseText(LyricTrack track, int line)
        {
            var window = track.BuildWindow(line, 2);
            var count = PhrasePlacement.CueCount(window, 0, track, CueRules.Defaults());
            return PhrasePlacement.Text(window, 0, count);
        }

        private static void CheckPitchAndScreenRule()
        {
            var pitch = PhrasePagePlacement.RowPitch(0.4, 0.46);
            Program.Check(Math.Abs(pitch - (0.4 * 1.25 + SurfaceGuard.BetweenWordsGapMetres)) < 1e-9,
                "the lyric-page row pitch keeps the 0.5 m gap below the full row box (" +
                pitch.ToString("0.000") + " m)");
            Program.Check(PhrasePagePlacement.IsOnScreen(new ScreenBox { X0 = 0.4, Y0 = 0.3, X1 = 0.6, Y1 = 0.5 }) &&
                          !PhrasePagePlacement.IsOnScreen(new ScreenBox { X0 = 1.1, Y0 = 0.3, X1 = 1.3, Y1 = 0.5 }) &&
                          !PhrasePagePlacement.IsOnScreen(new ScreenBox()),
                "the previous phrase anchors the next one only while its screen box is in view");
        }

        private static void CheckSecondPhraseBelowSameWall(TrueTypeFont font)
        {
            var track = BuildTrack();
            var firstText = PhraseText(track, 0);
            var secondText = PhraseText(track, 1);
            var view = ScanView.Make(new Vec3(0.0, 1.7, 0.0), new Vec3(0.0, 0.0, 1.0),
                Vec3.Up, 60.0, 16.0 / 9.0);
            var settings = BuildSettings();
            var rules = BuildRules(settings);
            var measure = new FontWordMeasure(font, settings.WordHeight);

            var room = new FakeSurfaceRoom();
            room.Quad(new Vec3(0.0, 2.5, 8.0), new Vec3(1, 0, 0), new Vec3(0, 1, 0),
                12.0, 5.0, "wide wall", "wall");
            var wall = room.Find("wide wall");

            var first = Search(settings, rules, room, view, firstText, measure,
                new List<Vec3>(), new List<PlacedWordShape>(), new List<ScreenBox>(), null);
            Program.Check(first.Count > 0 && first[0].ColliderId == wall.Id,
                "the first phrase starts near the view centre on the wide wall");
            if (first.Count == 0)
            {
                return;
            }

            var oldHit = first[0];
            var oldShape = ShapeOf(oldHit);
            oldShape.WordCount = 3;
            var oldBox = ScreenBoxOf(view, oldHit);
            var anchor = PhrasePagePlacement.AnchorFor(oldHit, oldHit.Width);
            Program.Check(anchor.Valid,
                "a placed phrase makes a valid lyric-page anchor on its wall");

            var shapes = new List<PlacedWordShape> { oldShape };
            var boxes = new List<ScreenBox> { oldBox };
            var taken = new List<Vec3> { oldHit.Point };
            var second = Search(settings, rules, room, view, secondText, measure, taken, shapes,
                boxes, anchor, out var secondSearch);
            Program.Check(second.Count > 0 && second[0].ColliderId == wall.Id,
                "phrase 2 stays on the same wall while phrase 1 is in view" +
                (second.Count > 0
                    ? " (" + second[0].Name + " at " +
                      LocalPlacement.ViewAngle(view, second[0].Point).ToString("0.0") + " deg)"
                    : " (no hit; reason=" + secondSearch.LastReason + ")"));
            if (second.Count == 0)
            {
                return;
            }

            var hit2 = second[0];
            var pitch = PhrasePagePlacement.RowPitch(oldHit.CapHeight, oldHit.RowHeight);
            var down = Vec3.Dot(oldHit.SurfacePoint - hit2.SurfacePoint, oldHit.Up);
            var horizontal = Vec3.Dot(hit2.SurfacePoint - oldHit.SurfacePoint, oldHit.Right);
            var expectedHorizontal = (hit2.Width - oldHit.Width) * 0.5;
            Program.Check(Math.Abs(down - pitch) <= 0.03 &&
                          Math.Abs(horizontal - expectedHorizontal) <= 0.03,
                "phrase 2 sits one row below phrase 1 on the same surface (" +
                down.ToString("0.00") + " m down, pitch " + pitch.ToString("0.00") + " m)");

            var left1 = oldHit.SurfacePoint - oldHit.Right * (oldHit.Width * 0.5);
            var left2 = hit2.SurfacePoint - hit2.Right * (hit2.Width * 0.5);
            var leftShift = Vec3.Dot(left2 - left1, oldHit.Right);
            Program.Check(Math.Abs(leftShift) <= 0.01,
                "the next row keeps the same left edge when the wall fits it (shift " +
                leftShift.ToString("0.000") + " m, widths " + oldHit.Width.ToString("0.00") +
                " / " + hit2.Width.ToString("0.00") + " m)");

            Program.Check(Math.Abs(hit2.CapHeight - oldHit.CapHeight) <= 1e-4,
                "the next row keeps the same cap size (" + oldHit.CapHeight.ToString("0.000") +
                " / " + hit2.CapHeight.ToString("0.000") + " m)");

            var shape2 = ShapeOf(hit2);
            var gap = SurfaceGuard.WordGap(shape2, oldShape);
            var overlaps = ScreenBox.Overlaps(ScreenBoxOf(view, hit2), oldBox, 0.02);
            Program.Check(!overlaps && gap >= SurfaceGuard.BetweenWordsGapMetres - 1e-3 &&
                          gap <= SurfaceGuard.BetweenWordsGapMetres + 0.05,
                "the two phrase rows never overlap and keep the 0.5 m gap (" +
                gap.ToString("0.000") + " m)");
        }

        private static void CheckTurnStartsFreshAtNewCentre(TrueTypeFont font)
        {
            var track = BuildTrack();
            var phrase = PhraseText(track, 0);
            var viewForward = ScanView.Make(new Vec3(0.0, 1.7, 0.0), new Vec3(0.0, 0.0, 1.0),
                Vec3.Up, 60.0, 16.0 / 9.0);
            var viewBack = ScanView.Make(new Vec3(0.0, 1.7, 0.0), new Vec3(0.0, 0.0, -1.0),
                Vec3.Up, 60.0, 16.0 / 9.0);
            var settings = BuildSettings();
            var rules = BuildRules(settings);
            var measure = new FontWordMeasure(font, settings.WordHeight);

            var room = new FakeSurfaceRoom();
            room.Quad(new Vec3(0.0, 2.5, 8.0), new Vec3(1, 0, 0), new Vec3(0, 1, 0),
                12.0, 5.0, "front wall", "wall");
            room.Quad(new Vec3(0.0, 2.5, -8.0), new Vec3(-1, 0, 0), new Vec3(0, 1, 0),
                12.0, 5.0, "back wall", "wall");
            var front = room.Find("front wall");
            var back = room.Find("back wall");

            var first = Search(settings, rules, room, viewForward, phrase, measure,
                new List<Vec3>(), new List<PlacedWordShape>(), new List<ScreenBox>(), null);
            Program.Check(first.Count > 0 && first[0].ColliderId == front.Id,
                "phrase 1 starts on the front wall");
            if (first.Count == 0)
            {
                return;
            }

            var oldHit = first[0];
            var oldShape = ShapeOf(oldHit);
            oldShape.WordCount = 3;
            var turnedBox = ScreenBoxOf(viewBack, oldHit);
            var anchor = PhrasePagePlacement.AnchorFor(oldHit, oldHit.Width);
            Program.Check(!PhrasePagePlacement.IsOnScreen(turnedBox),
                "after a turn away, the old phrase box is out of view and sends no page anchor");
            Program.Check(PhrasePagePlacement.FollowMode(viewBack, anchor) == PageFollowMode.None &&
                          !PhrasePagePlacement.AnchorInReach(viewBack, anchor),
                "1.85.0: the old phrase outside the 60 deg view is ignored even if an anchor is passed");

            // The painter sends null after this turn, so the fresh scan at the new view centre runs.
            // 1.85.0: pass the old anchor too, to prove the core ignores it after the turn.
            var fresh = Search(settings, rules, room, viewBack, phrase, measure,
                new List<Vec3> { oldHit.Point }, new List<PlacedWordShape> { oldShape },
                new List<ScreenBox>(), anchor);
            var centreAngle = fresh.Count > 0 ? LocalPlacement.ViewAngle(viewBack, fresh[0].Point) : 999.0;
            Program.Check(fresh.Count > 0 && fresh[0].ColliderId == back.Id && centreAngle < 20.0,
                "the turn starts fresh at the new view centre on the back wall (" +
                centreAngle.ToString("0.0") + " deg)");
            Program.Check(!anchor.Valid || fresh.Count > 0 &&
                          fresh[0].ColliderId != front.Id,
                "the phrase before the turn does not pull phrase 2 back to the old wall");
        }

        private static PhrasePageAnchor MakeTestAnchor(double y)
        {
            return new PhrasePageAnchor
            {
                Valid = true,
                SurfaceId = 1,
                Left = new Vec3(-1.0, y, 8.0),
                Right = new Vec3(1.0, 0.0, 0.0),
                Up = new Vec3(0.0, 1.0, 0.0),
                Normal = new Vec3(0.0, 0.0, -1.0),
                Width = 2.0,
                CapHeight = 0.4,
                RowHeight = 0.46,
                Pitch = PhrasePagePlacement.RowPitch(0.4, 0.46)
            };
        }

        private static SurfaceHitData ShiftHit(SurfaceHitData hit, double y)
        {
            var copy = hit;
            var delta = new Vec3(0.0, y - hit.SurfacePoint.Y, 0.0);
            copy.SurfacePoint = hit.SurfacePoint + delta;
            copy.Point = hit.Point + delta;
            return copy;
        }

        private static void CheckReadableBandRule()
        {
            var view = ScanView.Make(new Vec3(0.0, 1.7, 0.0), new Vec3(0.0, 0.0, 1.0),
                Vec3.Up, 60.0, 16.0 / 9.0);
            var anchor = MakeTestAnchor(1.7);
            var row1 = anchor.PointAt(0.0, 2.0, 1.0);
            var row2 = anchor.PointAt(0.0, 2.0, 2.0);
            Program.Check(Math.Abs(PhrasePagePlacement.ReadableBandMetres - 1.5) < 1e-9 &&
                          PhrasePagePlacement.InReadableBand(view, row1, 0.4, 0.46) &&
                          PhrasePagePlacement.BelowReadableBand(view, row2, 0.4, 0.46) &&
                          !PhrasePagePlacement.InReadableBand(view, row2, 0.4, 0.46),
                "1.85.0: the readable band is 1.5 m around eye level; row 1 is inside and row 2 is below it");
            Program.Check(PhrasePagePlacement.FollowMode(view, anchor) == PageFollowMode.Row,
                "1.85.0: a next row inside the readable band follows the previous phrase");
            Program.Check(PhrasePagePlacement.FollowMode(view, MakeTestAnchor(0.7)) == PageFollowMode.NewColumn,
                "1.85.0: a next row below the readable band starts a new column");
            Program.Check(PhrasePagePlacement.FollowMode(view, MakeTestAnchor(4.5)) == PageFollowMode.None,
                "1.85.0: a next row above the readable band starts fresh at the view centre");
        }

        private static void CheckOutOfRangeStartsFresh(TrueTypeFont font)
        {
            var track = BuildTrack();
            var phrase = PhraseText(track, 0);
            var view = ScanView.Make(new Vec3(0.0, 1.7, 0.0), new Vec3(0.0, 0.0, 1.0),
                Vec3.Up, 60.0, 16.0 / 9.0);
            var moved = ScanView.Make(new Vec3(0.0, 1.7, -10.0), new Vec3(0.0, 0.0, 1.0),
                Vec3.Up, 60.0, 16.0 / 9.0);
            var settings = BuildSettings();
            var rules = BuildRules(settings);
            var measure = new FontWordMeasure(font, settings.WordHeight);

            var room = new FakeSurfaceRoom();
            room.Quad(new Vec3(0.0, 2.5, 8.0), new Vec3(1, 0, 0), new Vec3(0, 1, 0),
                12.0, 5.0, "old wall", "wall");
            room.Quad(new Vec3(0.0, 2.5, -2.0), new Vec3(1, 0, 0), new Vec3(0, 1, 0),
                12.0, 5.0, "new wall", "wall");
            var oldWall = room.Find("old wall");
            var newWall = room.Find("new wall");

            var first = Search(settings, rules, room, view, phrase, measure,
                new List<Vec3>(), new List<PlacedWordShape>(), new List<ScreenBox>(), null);
            Program.Check(first.Count > 0 && first[0].ColliderId == oldWall.Id,
                "the first phrase starts on the old wall before the walk");
            if (first.Count == 0)
            {
                return;
            }

            var oldHit = first[0];
            var oldShape = ShapeOf(oldHit);
            oldShape.WordCount = 3;
            var anchor = PhrasePagePlacement.AnchorFor(oldHit, oldHit.Width);
            var movedBox = ScreenBoxOf(moved, oldHit);
            Program.Check(PhrasePagePlacement.IsOnScreen(movedBox),
                "after walking back 18 m, the old phrase is still on screen");
            Program.Check(!PhrasePagePlacement.AnchorInReach(moved, anchor) &&
                          PhrasePagePlacement.FollowMode(moved, anchor) == PageFollowMode.None,
                "1.85.0: after walking beyond 15 m, the old phrase anchor is ignored");

            // Pass the old anchor and shape. The old phrase is behind the new wall, so no
            // old screen box is passed; the fresh scan must pick the new wall near centre.
            var second = Search(settings, rules, room, moved, phrase, measure,
                new List<Vec3> { oldHit.Point }, new List<PlacedWordShape> { oldShape },
                new List<ScreenBox>(), anchor);
            var angle = second.Count > 0 ? LocalPlacement.ViewAngle(moved, second[0].Point) : 999.0;
            Program.Check(second.Count > 0 && second[0].ColliderId == newWall.Id && angle < 20.0,
                "1.85.0: after walking out of range, the next phrase starts fresh at the new view centre (" +
                angle.ToString("0.0") + " deg)");
            Program.Check(second.Count > 0 && second[0].ColliderId != oldWall.Id,
                "1.85.0: the out-of-range old wall does not pull the next phrase back");
        }

        private static void CheckBelowBandStartsNewColumn(TrueTypeFont font)
        {
            var track = BuildShortTrack();
            var firstText = PhraseText(track, 0);
            var secondText = PhraseText(track, 1);
            var view = ScanView.Make(new Vec3(0.0, 1.7, 0.0), new Vec3(0.0, 0.0, 1.0),
                Vec3.Up, 60.0, 16.0 / 9.0);
            var settings = BuildSettings();
            var rules = BuildRules(settings);
            var measure = new FontWordMeasure(font, settings.WordHeight);

            var room = new FakeSurfaceRoom();
            room.Quad(new Vec3(0.0, 2.5, 8.0), new Vec3(1, 0, 0), new Vec3(0, 1, 0),
                20.0, 5.0, "wide wall", "wall");
            var wall = room.Find("wide wall");
            var first = Search(settings, rules, room, view, firstText, measure,
                new List<Vec3>(), new List<PlacedWordShape>(), new List<ScreenBox>(), null);
            Program.Check(first.Count > 0 && first[0].ColliderId == wall.Id,
                "the first phrase starts on the wide wall for the new-column check");
            if (first.Count == 0)
            {
                return;
            }

            // Put the previous phrase on row 1 (0.7 m high). The next row would be at -0.3 m,
            // below the readable band around eye level (1.7 m).
            var lowHit = ShiftHit(first[0], 0.7);
            var oldShape = ShapeOf(lowHit);
            oldShape.WordCount = 3;
            var oldBox = ScreenBoxOf(view, lowHit);
            var anchor = PhrasePagePlacement.AnchorFor(lowHit, lowHit.Width);
            Program.Check(PhrasePagePlacement.FollowMode(view, anchor) == PageFollowMode.NewColumn,
                "1.85.0: when the next row would fall below the readable band, the page starts a new column");

            var second = Search(settings, rules, room, view, secondText, measure,
                new List<Vec3> { lowHit.Point }, new List<PlacedWordShape> { oldShape },
                new List<ScreenBox> { oldBox }, anchor);
            var secondInBand = second.Count > 0 &&
                PhrasePagePlacement.InReadableBand(view, second[0].SurfacePoint, second[0].CapHeight, second[0].RowHeight);
            var secondTopRow = second.Count > 0 && Math.Abs(second[0].SurfacePoint.Y - 0.7) <= 0.03;
            var secondGap = second.Count > 0 ? SurfaceGuard.WordGap(ShapeOf(second[0]), oldShape) : 0.0;
            var secondShift = second.Count > 0
                ? Math.Abs(Vec3.Dot(second[0].SurfacePoint - lowHit.SurfacePoint, lowHit.Right))
                : 0.0;
            var secondColumn = second.Count > 0 &&
                secondShift >= (lowHit.Width + second[0].Width) * 0.5 +
                SurfaceGuard.BetweenWordsGapMetres - 0.05;
            Program.Check(second.Count > 0 && second[0].ColliderId == wall.Id && secondInBand && secondTopRow,
                "1.85.0: the new column starts on the same wall at its top row near the view centre (Y " +
                (second.Count > 0 ? second[0].SurfacePoint.Y.ToString("0.00") : "none") + " m)");
            Program.Check(secondColumn && secondGap >= SurfaceGuard.BetweenWordsGapMetres - 1e-3,
                "1.85.0: the new column is a separate column with the 0.5 m gap (" +
                secondGap.ToString("0.00") + " m)");

            var allInBand = second.Count > 0;
            for (var i = 0; i < second.Count; i++)
            {
                allInBand &= PhrasePagePlacement.InReadableBand(view, second[i].SurfacePoint,
                    second[i].CapHeight, second[i].RowHeight);
            }

            Program.Check(allInBand,
                "1.85.0: no candidate row stacks below the readable band");
            if (second.Count == 0)
            {
                Program.Check(false, "1.85.0: after a new column, the next row below the band starts another new column");
                Program.Check(false, "1.85.0: rows never stack below the readable band");
                return;
            }

            var shape2 = ShapeOf(second[0]);
            shape2.WordCount = 3;
            var box2 = ScreenBoxOf(view, second[0]);
            var anchor2 = PhrasePagePlacement.AnchorFor(second[0], second[0].Width);
            Program.Check(PhrasePagePlacement.FollowMode(view, anchor2) == PageFollowMode.NewColumn,
                "1.85.0: after a new column, the next row below the band starts another new column");
            var third = Search(settings, rules, room, view, secondText, measure,
                new List<Vec3> { lowHit.Point, second[0].Point },
                new List<PlacedWordShape> { oldShape, shape2 },
                new List<ScreenBox> { oldBox, box2 }, anchor2, out var thirdSearch);
            var thirdInBand = third.Count > 0 &&
                PhrasePagePlacement.InReadableBand(view, third[0].SurfacePoint, third[0].CapHeight, third[0].RowHeight);
            Program.Check(third.Count > 0 && third[0].ColliderId == wall.Id && thirdInBand,
                "1.85.0: rows never stack below the readable band (third phrase Y " +
                (third.Count > 0 ? third[0].SurfacePoint.Y.ToString("0.00") : "none") +
                " m, second X " + second[0].SurfacePoint.X.ToString("0.00") +
                ", reason " + thirdSearch.LastReason + ")");
        }

        private static void CheckAboveBandStartsFresh(TrueTypeFont font)
        {
            var track = BuildTrack();
            var phrase = PhraseText(track, 0);
            var view = ScanView.Make(new Vec3(0.0, 1.7, 0.0), new Vec3(0.0, 0.0, 1.0),
                Vec3.Up, 60.0, 16.0 / 9.0);
            var settings = BuildSettings();
            var rules = BuildRules(settings);
            var measure = new FontWordMeasure(font, settings.WordHeight);

            var room = new FakeSurfaceRoom();
            room.Quad(new Vec3(0.0, 3.0, 8.0), new Vec3(1, 0, 0), new Vec3(0, 1, 0),
                12.0, 6.0, "tall wall", "wall");
            var wall = room.Find("tall wall");
            var first = Search(settings, rules, room, view, phrase, measure,
                new List<Vec3>(), new List<PlacedWordShape>(), new List<ScreenBox>(), null);
            if (first.Count == 0)
            {
                Program.Check(false, "the above-band check has a first phrase spot");
                return;
            }

            // Put the previous phrase at 4.5 m. The next row at 3.5 m is above the readable
            // band around eye level (1.7 m), so the anchor must be ignored.
            var highHit = ShiftHit(first[0], 4.5);
            var oldShape = ShapeOf(highHit);
            oldShape.WordCount = 3;
            var oldBox = ScreenBoxOf(view, highHit);
            var anchor = PhrasePagePlacement.AnchorFor(highHit, highHit.Width);
            Program.Check(PhrasePagePlacement.FollowMode(view, anchor) == PageFollowMode.None,
                "1.85.0: when the next row would sit above the readable band, the anchor is ignored");

            var second = Search(settings, rules, room, view, phrase, measure,
                new List<Vec3> { highHit.Point }, new List<PlacedWordShape> { oldShape },
                new List<ScreenBox> { oldBox }, anchor);
            var inBand = second.Count > 0 &&
                PhrasePagePlacement.InReadableBand(view, second[0].SurfacePoint, second[0].CapHeight, second[0].RowHeight);
            var nearEye = second.Count > 0 && Math.Abs(second[0].SurfacePoint.Y - 1.7) < 0.8;
            Program.Check(second.Count > 0 && second[0].ColliderId == wall.Id && inBand && nearEye,
                "1.85.0: the next phrase starts fresh at the new view centre near eye level (Y " +
                (second.Count > 0 ? second[0].SurfacePoint.Y.ToString("0.00") : "none") + " m)");
        }

        private static void CheckNewColumnNoRoomFallsToAir(TrueTypeFont font)
        {
            var view = ScanView.Make(new Vec3(0.0, 1.7, 0.0), new Vec3(0.0, 0.0, 1.0),
                Vec3.Up, 60.0, 16.0 / 9.0);
            var settings = BuildSettings();
            var rules = BuildRules(settings);
            var measure = new FontWordMeasure(font, settings.WordHeight);

            var room = new FakeSurfaceRoom();
            room.Quad(new Vec3(0.0, 1.7, 8.0), new Vec3(1, 0, 0), new Vec3(0, 1, 0),
                1.0, 2.5, "narrow wall", "wall");
            var wall = room.Find("narrow wall");
            var first = Search(settings, rules, room, view, "go", measure,
                new List<Vec3>(), new List<PlacedWordShape>(), new List<ScreenBox>(), null);
            Program.Check(first.Count > 0 && first[0].ColliderId == wall.Id,
                "a short first phrase fits the narrow wall for the new-column air check");
            if (first.Count == 0)
            {
                return;
            }

            var lowHit = ShiftHit(first[0], 0.7);
            var oldShape = ShapeOf(lowHit);
            oldShape.WordCount = 1;
            var oldBox = ScreenBoxOf(view, lowHit);
            var anchor = PhrasePagePlacement.AnchorFor(lowHit, lowHit.Width);
            Program.Check(PhrasePagePlacement.FollowMode(view, anchor) == PageFollowMode.NewColumn,
                "1.85.0: the narrow wall needs a new column when the next row is below the band");

            var longer = "we can burn brighter tonight";
            var second = Search(settings, rules, room, view, longer, measure,
                new List<Vec3> { lowHit.Point }, new List<PlacedWordShape> { oldShape },
                new List<ScreenBox> { oldBox }, anchor);
            Program.Check(second.Count == 0,
                "1.85.0: when no new-column wall spot fits, no wall hit is offered" +
                (second.Count > 0 ? " (" + second[0].Name + ")" : string.Empty));

            var air = FallbackPlacement.NearPlayer(view, longer, measure, settings.WordHeight,
                settings.LineSpacing, 0, "no new column wall spot for " + longer,
                new List<ScreenBox> { oldBox }, new List<PlacedWordShape> { oldShape }, room, oldBox);
            var airBox = air.WordValid ? ScreenBoxOf(view, air) : new ScreenBox();
            var airGap = air.WordValid ? SurfaceGuard.WordGap(ShapeOf(air), oldShape) : 0.0;
            Program.Check(air.WordValid && air.Fallback && ScreenBox.Fits(airBox, 0.02) &&
                          !ScreenBox.Overlaps(airBox, oldBox, 0.02) && air.Width > 0.0 &&
                          airGap >= SurfaceGuard.BetweenWordsGapMetres - 1e-3,
                "1.85.0: when no new-column wall spot fits, the centre-first air panel is used and stays clear (" +
                airGap.ToString("0.00") + " m)");
        }

        private static void CheckBlockedRowUsesCloseSpot(TrueTypeFont font)
        {
            var track = BuildTrack();
            var phrase = PhraseText(track, 0);
            var view = ScanView.Make(new Vec3(0.0, 1.7, 0.0), new Vec3(0.0, 0.0, 1.0),
                Vec3.Up, 60.0, 16.0 / 9.0);
            var settings = BuildSettings();
            var rules = BuildRules(settings);
            var measure = new FontWordMeasure(font, settings.WordHeight);

            var room = new FakeSurfaceRoom();
            room.Quad(new Vec3(0.0, 2.5, 8.0), new Vec3(1, 0, 0), new Vec3(0, 1, 0),
                12.0, 5.0, "wide wall", "wall");
            var wall = room.Find("wide wall");
            var first = Search(settings, rules, room, view, phrase, measure,
                new List<Vec3>(), new List<PlacedWordShape>(), new List<ScreenBox>(), null);
            if (first.Count == 0)
            {
                Program.Check(false, "the blocked-row check has a first phrase spot");
                return;
            }

            var oldHit = first[0];
            var oldShape = ShapeOf(oldHit);
            oldShape.WordCount = 3;
            var oldBox = ScreenBoxOf(view, oldHit);
            var anchor = PhrasePagePlacement.AnchorFor(oldHit, oldHit.Width);

            // A held word sits on the ideal row below the first phrase, so that row is refused.
            var blockerCentre = anchor.PointFor(0.0, oldHit.Width, 1) + oldHit.Normal * 0.02;
            var blockerShape = new PlacedWordShape
            {
                ColliderId = wall.Id,
                Centre = blockerCentre,
                Right = oldHit.Right,
                Up = oldHit.Up,
                Normal = oldHit.Normal,
                Width = oldHit.Width,
                Height = oldHit.Height,
                WordCount = 1
            };
            var blockerBox = ScreenBoxOfCentre(view, blockerCentre, oldHit.Right, oldHit.Up,
                oldHit.Width, oldHit.Height);
            var shapes = new List<PlacedWordShape> { oldShape, blockerShape };
            var boxes = new List<ScreenBox> { oldBox, blockerBox };
            var taken = new List<Vec3> { oldHit.Point, blockerCentre };

            var second = Search(settings, rules, room, view, phrase, measure, taken, shapes,
                boxes, anchor);
            var selectedClose = false;
            var selectedGap = 0.0;
            if (second.Count > 0)
            {
                selectedGap = SurfaceGuard.WordGap(ShapeOf(second[0]), oldShape);
                selectedClose = second[0].ColliderId == wall.Id &&
                    (second[0].SurfacePoint - anchor.Centre).Length <= anchor.Radius + 1e-6;
            }

            Program.Check(selectedClose &&
                          SurfaceGuard.WordGap(ShapeOf(second[0]), blockerShape) >=
                          SurfaceGuard.BetweenWordsGapMetres - 1e-3 &&
                          selectedGap >= SurfaceGuard.BetweenWordsGapMetres - 1e-3,
                "when the next row is blocked, the nearest close spot on the wall is used" +
                (second.Count > 0
                    ? " (" + (second[0].SurfacePoint - anchor.Centre).Length.ToString("0.00") +
                      " m from phrase 1, gap to phrase 1 " + selectedGap.ToString("0.00") + " m)"
                    : " (no hit)"));
        }

        private static void CheckNoRoomFallsToAirPanel(TrueTypeFont font)
        {
            var view = ScanView.Make(new Vec3(0.0, 1.7, 0.0), new Vec3(0.0, 0.0, 1.0),
                Vec3.Up, 60.0, 16.0 / 9.0);
            var settings = BuildSettings();
            var rules = BuildRules(settings);
            var measure = new FontWordMeasure(font, settings.WordHeight);

            var room = new FakeSurfaceRoom();
            room.Quad(new Vec3(0.0, 2.5, 8.0), new Vec3(1, 0, 0), new Vec3(0, 1, 0),
                1.0, 2.5, "narrow wall", "wall");
            var wall = room.Find("narrow wall");
            var first = Search(settings, rules, room, view, "go", measure,
                new List<Vec3>(), new List<PlacedWordShape>(), new List<ScreenBox>(), null);
            Program.Check(first.Count > 0 && first[0].ColliderId == wall.Id,
                "a short first phrase fits the narrow wall");
            if (first.Count == 0)
            {
                return;
            }

            var oldHit = first[0];
            var oldShape = ShapeOf(oldHit);
            oldShape.WordCount = 1;
            var oldBox = ScreenBoxOf(view, oldHit);
            var anchor = PhrasePagePlacement.AnchorFor(oldHit, oldHit.Width);
            var longer = "we can burn brighter tonight";
            var second = Search(settings, rules, room, view, longer, measure,
                new List<Vec3> { oldHit.Point }, new List<PlacedWordShape> { oldShape },
                new List<ScreenBox> { oldBox }, anchor);
            Program.Check(second.Count == 0,
                "when the wall has no room for the next row or a close spot, no wall hit is offered" +
                (second.Count > 0 ? " (" + second[0].Name + ")" : string.Empty));

            var air = FallbackPlacement.NearPlayer(view, longer, measure, settings.WordHeight,
                settings.LineSpacing, 0, "no close wall spot for " + longer,
                new List<ScreenBox> { oldBox }, new List<PlacedWordShape> { oldShape }, room,
                oldBox);
            var airBox = air.WordValid ? ScreenBoxOf(view, air) : new ScreenBox();
            var airGap = air.WordValid ? SurfaceGuard.WordGap(ShapeOf(air), oldShape) : 0.0;
            Program.Check(air.WordValid && air.Fallback && ScreenBox.Fits(airBox, 0.02) &&
                          !ScreenBox.Overlaps(airBox, oldBox, 0.02) && air.Width > 0.0 &&
                          airGap >= SurfaceGuard.BetweenWordsGapMetres - 1e-3,
                "when the wall cannot fit the next phrase, the centre-first air panel is used and stays clear (" +
                airGap.ToString("0.00") + " m)");
        }

        private static void CheckWiring()
        {
            var painter = Read("src", "LiftoffLyrics", "SurfacePainter.cs");
            var search = Read("src", "LiftoffLyrics.Core", "SurfaceSearch.cs");
            var page = Read("src", "LiftoffLyrics.Core", "PhrasePagePlacement.cs");
            Program.Check(search.Contains("PhrasePagePlacement.AddSpots(spots, cam, word, rules)") &&
                          search.Contains("LocalPlacement.SortWordCandidates(valid, cam, focusCollider, word.PlacedWords)") &&
                          search.Contains("PhrasePagePlacement.SortFollowOn(valid, cam, word.PageAnchor)") &&
                          page.Contains("public static void AddSpots(") &&
                          page.Contains("public static void SortFollowOn(") &&
                          page.Contains("public const int PagePriorityMin = 100;"),
                "the scan adds the page row first and keeps only close wall spots before the air fallback");
            Program.Check(painter.Contains("var followAnchor = PageAnchorFor(cam);") &&
                          painter.Contains("PageAnchor = followAnchor") &&
                          painter.Contains("PhrasePagePlacement.AnchorFor(surfaceTemplate, pageWidth)") &&
                          painter.Contains("PhrasePagePlacement.FollowMode(view, _pageAnchor) != PageFollowMode.None") &&
                          painter.Contains("a retired phrase cannot anchor the next one") &&
                          painter.Contains("followAnchor == null && Prediction != null"),
                "the painter anchors to the previous phrase only while it is in view and in reach, keeps its cap and left edge, and clears it at retire");
            Program.Check(page.Contains("public static PageFollowMode FollowMode(") &&
                          page.Contains("public const double ReadableBandMetres = 1.5;") &&
                          page.Contains("public const int NewColumnPriorityMin = 300;") &&
                          page.Contains("public static bool AnchorInReach(") &&
                          page.Contains("public static bool InReadableBand(") &&
                          page.Contains("AddNewColumnSpots("),
                "1.85.0: the page core checks the 15 m / 60 deg limit, the readable band, and the same-wall new column");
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
            IList<ScreenBox> boxes, IList<PlacedWordShape> shapes, PhrasePageAnchor anchor)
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
                NoShrink = true,
                PageAnchor = anchor
            };
        }

        private static List<SurfaceHitData> Search(ScanSettings settings, PlacementRules rules,
            IRayWorld room, ScanView view, string text, IWordMeasure measure, IList<Vec3> taken,
            IList<PlacedWordShape> shapes, IList<ScreenBox> boxes, PhrasePageAnchor anchor)
        {
            return Search(settings, rules, room, view, text, measure, taken, shapes, boxes,
                anchor, out _);
        }

        private static List<SurfaceHitData> Search(ScanSettings settings, PlacementRules rules,
            IRayWorld room, ScanView view, string text, IWordMeasure measure, IList<Vec3> taken,
            IList<PlacedWordShape> shapes, IList<ScreenBox> boxes, PhrasePageAnchor anchor,
            out SurfaceSearch search)
        {
            search = new SurfaceSearch(settings);
            var query = MakeQuery(text, measure, settings, boxes, shapes, anchor);
            var hits = new List<SurfaceHitData>();
            search.Collect(view, room, taken, new LinePlacement(), rules, 0, 1, 2.0, hits,
                null, 0.0, null, null, query);
            return hits;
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
