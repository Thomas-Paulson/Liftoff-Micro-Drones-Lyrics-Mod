using System;
using System.Collections.Generic;

namespace LiftoffLyrics.Core
{
    /// <summary>
    /// The numbers of the reference mod "Lyrical", kept in one place so the plugin and the
    /// tests read the same values: a piece is a few words, and a wall holds fourteen pieces.
    /// The words are only ever on a surface; nothing stands in the air.
    /// </summary>
    public static class PieceRules
    {
        /// <summary>Most words in one painted piece.</summary>
        public const int MaxWords = 3;

        /// <summary>Most characters in one painted piece, spaces counted.</summary>
        public const int MaxChars = 15;

        /// <summary>Pieces that may be up at the same time. The oldest goes before the newest lands.</summary>
        public const int PiecesAtOnce = 14;

        /// <summary>
        /// A cue this late is dropped, not painted: Lyrical's `place_next` removes a pending
        /// cue after `pos - cue.t > 1.2` seconds. Start, seeks and verse gaps use the same rule.
        /// </summary>
        public const double LateCueSeconds = 1.2;

        /// <summary>How a line is cut into pieces: three words, about fifteen characters.</summary>
        public static CueRules Cues()
        {
            var rules = CueRules.Defaults();
            rules.MaxWords = MaxWords;
            rules.MaxChars = MaxChars;
            return rules;
        }
    }

    /// <summary>
    /// Where one piece of words sits on a surface, as plain numbers: its point in the world and
    /// its own three axes. The game turns the axes into a rotation; nothing here faces a camera.
    /// </summary>
    public struct PieceXform
    {
        /// <summary>The piece's point in the world: the hit point lifted off the surface.</summary>
        public Vec3 Position;

        /// <summary>The piece's local +Z: away from the viewer, into the surface.</summary>
        public Vec3 Away;

        /// <summary>The piece's local +Y: up the surface.</summary>
        public Vec3 Up;

        /// <summary>The piece's local +X: the way the words read.</summary>
        public Vec3 Right;

        /// <summary>How far the piece was lifted off the surface, in metres.</summary>
        public double Lift;
    }

    /// <summary>
    /// The one rule that puts words on a surface: position from the hit point lifted off the
    /// surface, and the axes from the hit normal so the letters lie on that surface and read
    /// from the side the drone comes from. A piece is never turned towards the camera.
    /// </summary>
    public static class PiecePlacement
    {
        /// <summary>How far a piece stands off its surface, in metres: at least 2 cm and never z-fighting.</summary>
        public const double LiftMetres = 0.020;

        public static PieceXform For(Vec3 point, Vec3 normalTowardCamera, Vec3 camForward, Vec3 camRight)
        {
            return For(point, normalTowardCamera, camForward, camRight, LiftMetres);
        }

        public static PieceXform For(Vec3 point, Vec3 normalTowardCamera, Vec3 camForward, Vec3 camRight,
            double liftMetres)
        {
            var normal = Vec3.Normalize(normalTowardCamera);
            var frame = PlacementMath.Frame(normal, camForward, camRight);
            var xform = new PieceXform();
            xform.Away = frame.Away;
            xform.Up = frame.Up;
            xform.Right = frame.Right;
            xform.Lift = liftMetres;
            xform.Position = new Vec3(
                point.X + normal.X * liftMetres,
                point.Y + normal.Y * liftMetres,
                point.Z + normal.Z * liftMetres);
            return xform;
        }
    }

    /// <summary>
    /// The wall of pieces: which one goes when the next one needs room. The oldest, and only
    /// one that has been up long enough and belongs to another line: the line being read never
    /// loses its words.
    /// </summary>
    /// <summary>
    /// Where a passed word of the current line docks. It is still a world sign, but it is
    /// placed in front of the camera at the left of the view, scaled to a small HUD-like
    /// cap height and slid in quickly from its old world spot. Nothing here uses screen text.
    /// </summary>
    public static class HudDockRules
    {
        /// <summary>Distance in front of the camera where the docked sign sits, in metres.</summary>
        public const double DistanceMetres = 2.0;

        /// <summary>Cap height as a share of the view height at that distance.</summary>
        public const double CapShare = 0.030;

        /// <summary>Horizontal viewport position: centre-left of the screen.</summary>
        public const double CentreLeftX = 0.26;

        /// <summary>
        /// 1.109.0: right edge of the HUD column. Docked words stay in the left half of
        /// the view and wrap inside it, not across the centre of the screen.
        /// </summary>
        public const double CentreLeftRightX = 0.50;

        /// <summary>1.109.0: a word this close to or behind the camera starts its slide from the screen edge.</summary>
        public const double EdgeStartNearMetres = 0.60;

        /// <summary>1.109.0: screen edge margin for a dock slide that starts behind the camera.</summary>
        public const double EdgeStartMarginX = 0.06;

        /// <summary>Keep the scaled word this far inside the left and right view edges.</summary>
        public const double EdgeMarginX = 0.04;

        /// <summary>Largest share of the view width a docked word may use.</summary>
        public const double MaxWidthShare = 0.42;

        /// <summary>Vertical space between docked words when a line has several words.</summary>
        public const double SlotStepY = 0.06;

        /// <summary>1.93.0: safe top and bottom margin for the wrapped HUD line, in view shares.</summary>
        public const double EdgeMarginY = 0.06;

        /// <summary>1.93.0: gap between HUD words as a share of one cap height.</summary>
        public const double WordGapCapShare = 0.35;

        /// <summary>1.93.0: gap between HUD rows as a share of one cap height.</summary>
        public const double RowGapCapShare = 0.30;

        /// <summary>How long the slide from the world spot to the dock takes, in seconds.</summary>
        public const double SlideSeconds = 0.30;

        /// <summary>Dock a word when more than this share of its text is hidden by something in front.</summary>
        public const double OcclusionDockShare = 0.35;

        /// <summary>1.156.13: least readable cap share, the same floor word placement uses.</summary>
        public const double MinReadableCapShare = 0.018;

        /// <summary>1.156.13: true when a word is too far away or too small on screen to read as text.</summary>
        public static bool TooFarToRead(double distanceMetres, double capShare)
        {
            if (double.IsNaN(capShare) || double.IsInfinity(capShare) || capShare < MinReadableCapShare - 1e-9)
            {
                return true;
            }

            return !(distanceMetres <= CalmPlacement.MaxWordDistance + 1e-6);
        }

        /// <summary>1.125.0: keep at most this many docked words (not phrases) of one line.</summary>
        public const int MaxDockedWordsPerLine = 3;

        /// <summary>1.130.0: a trimmed docked cue fades out in place over this many seconds.</summary>
        public const double TrimFadeSeconds = 0.20;

        /// <summary>1.128.0: a cue wider than the HUD word cap is not docked as one piece.</summary>
        public static bool CanDock(int wordsHeld)
        {
            var words = wordsHeld > 0 ? wordsHeld : 1;
            return words <= MaxDockedWordsPerLine;
        }

        /// <summary>Total held words in a set of docked phrases; a phrase with no count is one word.</summary>
        public static int DockedWordTotal(IList<int> wordsHeld)
        {
            var total = 0;
            if (wordsHeld == null)
            {
                return 0;
            }

            for (var i = 0; i < wordsHeld.Count; i++)
            {
                total += wordsHeld[i] > 0 ? wordsHeld[i] : 1;
            }

            return total;
        }

        /// <summary>True when over the occlusion limit is hidden: 35% exactly is allowed.</summary>
        public static bool TooOccluded(int blockedSamples, int totalSamples)
        {
            if (totalSamples <= 0 || blockedSamples <= 0)
            {
                return false;
            }

            // Compare the exact 35% share in whole numbers, so 35% exactly never docks.
            return (long)blockedSamples * 100L > (long)totalSamples * 35L;
        }

        /// <summary>True when a word lies strictly between two words in lyric order.</summary>
        public static bool Between(int word, int a, int b)
        {
            var low = a < b ? a : b;
            var high = a > b ? a : b;
            return word > low && word < high;
        }

        /// <summary>True when a word range touches a HUD span in lyric order.</summary>
        public static bool IntersectsSpan(int wordStart, int wordEnd, int spanStart, int spanEnd)
        {
            var low = wordStart < wordEnd ? wordStart : wordEnd;
            var high = wordStart > wordEnd ? wordStart : wordEnd;
            return high >= spanStart && low <= spanEnd;
        }

        /// <summary>Viewport Y for a dock slot: slot 0 is centred, slot 1 above, slot 2 below.</summary>
        public static double SlotY(int slot)
        {
            if (slot == 1)
            {
                return 0.5 + SlotStepY;
            }

            if (slot == 2)
            {
                return 0.5 - SlotStepY;
            }

            return 0.5;
        }

        /// <summary>
        /// Viewport Y for docked words kept in lyric order: the earliest word sits at the top,
        /// the next below it, and so on. The stack is centred on the middle of the view.
        /// </summary>
        public static double SlotY(int rank, int count)
        {
            if (count <= 1 || rank < 0)
            {
                return 0.5;
            }

            var clamped = rank >= count ? count - 1 : rank;
            var middle = (count - 1) * 0.5;
            return 0.5 + (middle - clamped) * SlotStepY;
        }

        /// <summary>1.109.0: true when a word is behind the camera or too close to slide visibly from its spot.</summary>
        public static bool NeedsEdgeStart(double depthMetres)
        {
            return depthMetres <= EdgeStartNearMetres;
        }

        /// <summary>
        /// 1.109.0: viewport point at the screen edge for a dock slide whose wall word is
        /// behind the camera or too close. The side follows the word's camera-space x and y.
        /// </summary>
        public static void ScreenEdgeStart(double localX, double localY, out double viewportX, out double viewportY)
        {
            viewportX = localX >= 0.0 ? 1.0 - EdgeStartMarginX : EdgeStartMarginX;
            viewportY = 0.5 + Math.Max(-0.3, Math.Min(0.3, localY * 0.2));
        }

        /// <summary>Smooth ease-in-out for the dock slide, 0 at start and 1 at the end.</summary>
        public static double Ease(double t)
        {
            if (t <= 0.0)
            {
                return 0.0;
            }

            if (t >= 1.0)
            {
                return 1.0;
            }

            return t * t * (3.0 - 2.0 * t);
        }

        /// <summary>Scale factor from a world sign cap height to the docked cap height.</summary>
        public static double ScaleFor(double capHeight, double viewHeightMetres)
        {
            var targetCap = Math.Max(0.001, viewHeightMetres * CapShare);
            return targetCap / Math.Max(0.02, capHeight);
        }

        /// <summary>Clamp the docked word's centre so its scaled width stays in view.</summary>
        public static double CentreXFor(double scaledWidth, double viewWidthMetres)
        {
            if (scaledWidth <= 0.0 || viewWidthMetres <= 0.0)
            {
                return CentreLeftX;
            }

            var halfShare = scaledWidth / (2.0 * viewWidthMetres);
            var minimum = EdgeMarginX + halfShare;
            return CentreLeftX > minimum ? CentreLeftX : minimum;
        }
    }

    /// <summary>
    /// One active lyric piece as the HUD docking rules see it. The plugin copies each
    /// PaintPatch into one of these; the offline tests build them directly. WordStart and
    /// WordEnd are relative to the piece's own lyric line, never the queue cursor.
    /// </summary>
    public sealed class HudDockItem
    {
        public int Line;
        public int WordStart;
        public int WordEnd;
        public int FirstWord;
        public bool Active;
        public bool Fading;
        public bool Docked;
        public double ShowAt;
        public object Tag;
    }

    /// <summary>
    /// The HUD stack rules: one unbroken block in lyric order. Docking a word also docks
    /// every active word between it and the words already on the HUD. A word that appears
    /// later inside that span docks at once. All decisions use line-relative word ranges.
    /// </summary>
    public static class HudDockBoard
    {
        private static readonly Comparison<HudDockItem> CompareDelegate = Compare;

        private static int Compare(HudDockItem a, HudDockItem b)
        {
            var byWord = a.WordStart.CompareTo(b.WordStart);
            if (byWord != 0)
            {
                return byWord;
            }

            var byFirst = a.FirstWord.CompareTo(b.FirstWord);
            return byFirst != 0 ? byFirst : a.ShowAt.CompareTo(b.ShowAt);
        }

        /// <summary>The lyric span of the HUD words of one line, inclusive.</summary>
        public static bool Span(IList<HudDockItem> items, int line, out int start, out int end)
        {
            start = int.MaxValue;
            end = int.MinValue;
            if (items == null)
            {
                return false;
            }

            for (var i = 0; i < items.Count; i++)
            {
                var item = items[i];
                if (item == null || !item.Active || !item.Docked || item.Line != line)
                {
                    continue;
                }

                if (item.WordStart < start)
                {
                    start = item.WordStart;
                }

                if (item.WordEnd > end)
                {
                    end = item.WordEnd;
                }
            }

            return start <= end;
        }

        private static bool CollectSpan(IList<HudDockItem> items, int line, int spanStart,
            int spanEnd, double showUntil, IList<HudDockItem> into)
        {
            var before = into.Count;
            for (var i = 0; i < items.Count; i++)
            {
                var item = items[i];
                if (item == null || !item.Active || item.Fading || item.Docked ||
                    item.Line != line)
                {
                    continue;
                }

                // 1.115.0: a gap word that has not appeared yet must not dock early and
                // shift the HUD before the player can see it.
                if (item.ShowAt > showUntil + 1e-9)
                {
                    continue;
                }

                if (HudDockRules.IntersectsSpan(item.WordStart, item.WordEnd, spanStart, spanEnd))
                {
                    item.Docked = true;
                    into.Add(item);
                }
            }

            return into.Count > before;
        }

        /// <summary>
        /// Dock a target piece and every active piece between it and the current HUD span.
        /// Returns false when there is nothing to dock. The pieces to dock are put in lyric
        /// order in <paramref name="into"/> and marked Docked.
        /// </summary>
        public static bool DockOccurrence(IList<HudDockItem> items, HudDockItem target,
            IList<HudDockItem> into)
        {
            return DockOccurrence(items, target, double.PositiveInfinity, into);
        }

        /// <summary>
        /// 1.115.0: dock only pieces that have appeared by <paramref name="songTime"/>.
        /// </summary>
        public static bool DockOccurrence(IList<HudDockItem> items, HudDockItem target,
            double songTime, IList<HudDockItem> into)
        {
            if (into != null)
            {
                into.Clear();
            }

            if (items == null || into == null || target == null || !target.Active ||
                target.Fading || target.Docked)
            {
                return false;
            }

            // 1.109.0: every active piece of the line before the target docks with it in
            // lyric order. Words after the target stay on the wall.
            var start = 0;
            var end = target.WordEnd;
            var line = target.Line;
            int oldStart, oldEnd;
            if (Span(items, line, out oldStart, out oldEnd))
            {
                if (oldEnd > end)
                {
                    end = oldEnd;
                }
            }

            if (!CollectSpan(items, line, start, end, songTime, into))
            {
                return false;
            }

            Sort(into);
            return true;
        }

        /// <summary>
        /// Dock any active word that lies between the first and last HUD word. Repeats while
        /// the span grows, so a multi-word piece also closes the gaps it overlaps.
        /// </summary>
        public static bool FillGaps(IList<HudDockItem> items, int line, IList<HudDockItem> into)
        {
            return FillGaps(items, line, double.PositiveInfinity, into);
        }

        /// <summary>
        /// 1.115.0: fill gaps with pieces that have appeared by <paramref name="songTime"/> only.
        /// </summary>
        public static bool FillGaps(IList<HudDockItem> items, int line, double songTime,
            IList<HudDockItem> into)
        {
            if (into != null)
            {
                into.Clear();
            }

            if (items == null || into == null)
            {
                return false;
            }

            for (var pass = 0; pass < 4; pass++)
            {
                int start, end;
                if (!Span(items, line, out start, out end))
                {
                    break;
                }

                if (!CollectSpan(items, line, start, end, songTime, into))
                {
                    break;
                }
            }

            if (into.Count == 0)
            {
                return false;
            }

            Sort(into);
            return true;
        }

        /// <summary>True when an active word lies between the first and last HUD word.</summary>
        public static bool HasGap(IList<HudDockItem> items, int line)
        {
            int start, end;
            if (items == null || !Span(items, line, out start, out end))
            {
                return false;
            }

            for (var i = 0; i < items.Count; i++)
            {
                var item = items[i];
                if (item == null || !item.Active || item.Fading || item.Docked ||
                    item.Line != line)
                {
                    continue;
                }

                if (HudDockRules.IntersectsSpan(item.WordStart, item.WordEnd, start, end))
                {
                    return true;
                }
            }

            return false;
        }

        /// <summary>The individual word numbers on the HUD of one line, sorted and unique.</summary>
        public static List<int> HudWords(IList<HudDockItem> items, int line)
        {
            var words = new List<int>();
            if (items == null)
            {
                return words;
            }

            for (var i = 0; i < items.Count; i++)
            {
                var item = items[i];
                if (item == null || !item.Active || !item.Docked || item.Line != line)
                {
                    continue;
                }

                var low = Math.Min(item.WordStart, item.WordEnd);
                var high = Math.Max(item.WordStart, item.WordEnd);
                for (var w = low; w <= high; w++)
                {
                    if (!words.Contains(w))
                    {
                        words.Add(w);
                    }
                }
            }

            words.Sort();
            return words;
        }

        /// <summary>True when no active word sits between the first and last HUD word.</summary>
        public static bool IsGapFree(IList<HudDockItem> items, int line)
        {
            return !HasGap(items, line);
        }

        /// <summary>Legacy/test-only phrase count. The game counts docked words in SurfacePainter.</summary>
        public static int DockedCount(IList<HudDockItem> items, int line)
        {
            var count = 0;
            if (items == null)
            {
                return 0;
            }

            for (var i = 0; i < items.Count; i++)
            {
                var item = items[i];
                if (item != null && item.Active && item.Docked && item.Line == line)
                {
                    count++;
                }
            }

            return count;
        }

        /// <summary>Legacy/test-only earliest docked phrase helper. The game orders docked cues in SurfacePainter.</summary>
        public static HudDockItem EarliestDocked(IList<HudDockItem> items, int line)
        {
            HudDockItem earliest = null;
            if (items == null)
            {
                return null;
            }

            for (var i = 0; i < items.Count; i++)
            {
                var item = items[i];
                if (item == null || !item.Active || !item.Docked || item.Line != line)
                {
                    continue;
                }

                if (earliest == null || Compare(item, earliest) < 0)
                {
                    earliest = item;
                }
            }

            return earliest;
        }

        private static void Sort(IList<HudDockItem> into)
        {
            if (into == null || into.Count < 2)
            {
                return;
            }

            if (into is List<HudDockItem>)
            {
                ((List<HudDockItem>)into).Sort(CompareDelegate);
                return;
            }

            for (var i = 1; i < into.Count; i++)
            {
                var item = into[i];
                var j = i - 1;
                while (j >= 0 && Compare(into[j], item) > 0)
                {
                    into[j + 1] = into[j];
                    j--;
                }

                into[j + 1] = item;
            }
        }
    }

    /// <summary>
    /// One latching dock decision per word: a clear word is checked again, and the first
    /// sample that finds it hidden latches the dock for the rest of the word's life.
    /// </summary>
    public sealed class HudOcclusionLatch
    {
        public bool Decided { get; private set; }

        public bool Docked { get; private set; }

        public void Reset()
        {
            Decided = false;
            Docked = false;
        }

        /// <summary>
        /// Return the dock decision. A clear sample leaves the word in the world and does
        /// not close the decision, so a later object can dock it. Once docked it stays docked.
        /// </summary>
        public bool Consider(bool occludedNow)
        {
            if (Docked)
            {
                return true;
            }

            if (!occludedNow)
            {
                return false;
            }

            Decided = true;
            Docked = true;
            return true;
        }
    }

    /// <summary>The world the occlusion grid asks about a ray in front of the word.</summary>
    public interface IHudOcclusion
    {
        bool Blocked(Vec3 from, Vec3 direction, double maxDistance);
    }

    /// <summary>
    /// The occlusion grid over a word's real text box: 6 columns by 4 rows at the word's
    /// own centre, facing axes, width and height. A ray from the camera to each point is
    /// blocked only by geometry before the word (minus a 25 cm margin so the wall behind
    /// the word is not counted). Over 35% blocked docks the word.
    /// </summary>
    public static class HudOcclusion
    {
        public const int Columns = 6;
        public const int SampleRows = 4;
        public const double HitMarginMetres = 0.25;
        public const double MinProbeDistanceMetres = 0.5;

        public static int SampleCount
        {
            get { return Columns * SampleRows; }
        }

        public static Vec3 Probe(Vec3 centre, Vec3 right, Vec3 up, double width, double height,
            int column, int row)
        {
            var cols = Math.Max(1, Columns);
            var rows = Math.Max(1, SampleRows);
            var fx = (Math.Max(0, Math.Min(cols - 1, column)) + 0.5) / cols - 0.5;
            var fy = (Math.Max(0, Math.Min(rows - 1, row)) + 0.5) / rows - 0.5;
            var w = Math.Max(0.05, width);
            var h = Math.Max(0.001, height);
            return centre + right * (fx * w) + up * (fy * h);
        }

        public static int CountBlocked(Vec3 camPos, Vec3 centre, Vec3 right, Vec3 up,
            double width, double height, IHudOcclusion world)
        {
            var blocked = 0;
            if (world == null)
            {
                return 0;
            }

            for (var r = 0; r < SampleRows; r++)
            {
                for (var c = 0; c < Columns; c++)
                {
                    var probe = Probe(centre, right, up, width, height, c, r);
                    var to = probe - camPos;
                    var dist = to.Length;
                    if (dist <= MinProbeDistanceMetres)
                    {
                        continue;
                    }

                    var direction = to * (1.0 / dist);
                    var maxDistance = dist - HitMarginMetres;
                    if (maxDistance > 0.0 && world.Blocked(camPos, direction, maxDistance))
                    {
                        blocked++;
                    }
                }
            }

            return blocked;
        }

        public static bool TooOccluded(Vec3 camPos, Vec3 centre, Vec3 right, Vec3 up,
            double width, double height, IHudOcclusion world, out int blockedSamples, out int totalSamples)
        {
            blockedSamples = CountBlocked(camPos, centre, right, up, width, height, world);
            totalSamples = SampleCount;
            return HudDockRules.TooOccluded(blockedSamples, totalSamples);
        }
    }

    public static class PieceBoard
    {
        /// <summary>Index of the piece to take down, or -1 when there is room.</summary>
        public static int OldestToRetire(int count, int capacity, double now, IList<double> shownAt,
            IList<int> lines, int lineNow, double dwell)
        {
            if (count <= 0 || capacity <= 0 || count < capacity)
            {
                return -1;
            }

            var oldest = -1;
            var oldestShown = double.MaxValue;
            for (var i = 0; i < count && i < shownAt.Count && i < lines.Count; i++)
            {
                if (lines[i] == lineNow || now - shownAt[i] < dwell)
                {
                    continue;
                }

                if (shownAt[i] < oldestShown)
                {
                    oldestShown = shownAt[i];
                    oldest = i;
                }
            }

            return oldest;
        }
    }

}
