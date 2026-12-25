using System;
using System.Collections.Generic;

namespace LiftoffLyrics.Core
{
    /// <summary>
    /// One word and the state the placement needs: its measure, its style, the words already
    /// up, and the eye height. The search scores every surface spot for this word alone.
    /// </summary>
    public sealed class WordQuery
    {
        public string Word = string.Empty;
        public IWordMeasure Measure;
        public double BaseWordHeight = LetterHeight.Reference;
        public WorldStyle Style = WorldStyle.Neon;
        /// <summary>1.161.1: the physical sign style. Rooftop is floor-only and upright on that floor.</summary>
        public SignStyle SignStyle = SignStyle.Neon;
        public double MarginShare = 0.10;
        public double MinMargin = SurfaceGuard.AroundWordGapMetres;

        /// <summary>Screen boxes of the words already placed. A new word must not overlap one.</summary>
        public IList<ScreenBox> PlacedBoxes;

        /// <summary>World word rectangles already placed. A new word keeps 0.5 m from each.</summary>
        public IList<PlacedWordShape> PlacedWords;

        /// <summary>The ghost outline when it is shown, so no word overlaps it.</summary>
        public bool HasGhost;
        public ScreenBox GhostBox;
        public PlacedWordShape GhostWord;

        /// <summary>False keeps every word whole. True lets a blocked word split around a pillar.</summary>
        public bool AllowSplit = true;

        /// <summary>Least height of a capital letter on screen, as a share of view height.</summary>
        public double MinReadableCapShare = 0.018;

        /// <summary>Metres from eye height at which the eye-level score reaches zero.</summary>
        public double EyeLevelRange = 2.0;

        /// <summary>The line anchor for this word, when it continues a line already started.</summary>
        public LineAnchorState Anchor;

        /// <summary>The first word's spot, when this word continues a line. Empty for word one.</summary>
        public bool HasLineOrigin;
        public Vec3 LineOrigin;

        /// <summary>Every later word of the line must stay within this distance of the first.</summary>
        public double LineAreaRadius = CalmPlacement.DefaultLineAreaRadius;

        /// <summary>1.60.0: true refuses a spot that would shrink the word below the size setting.</summary>
        public bool NoShrink;

        /// <summary>1.84.0: the lyric-page anchor from the previous phrase, when it is in view.</summary>
        public PhrasePageAnchor PageAnchor;

        /// <summary>1.161.16: true only when the switch is on and the probes found a tight area.</summary>
        public bool TightSteep;

        // 1.95.0: scratch measures reused while one search scores many spots for this word.
        internal ScaledWordMeasure HitMeasure;
        internal ScaledWordMeasure FitMeasure;
        internal ScaledWordMeasure WorkMeasure;
        internal List<LetterSlot> SlotScratch;
        internal List<LetterSlot> SplitLeftScratch;
        internal List<LetterSlot> SplitRightScratch;
        internal List<double> CurveXsScratch;
        internal List<CurveSample> CurveSamplesScratch;
        internal PlacedWordShape ShapeScratch;
        internal PlacedWordShape SplitLeftShape;
        internal PlacedWordShape SplitRightShape;
    }

    /// <summary>One letter's own placement score and check results.</summary>
    public sealed class LetterScore
    {
        public int Index;
        public char Glyph;
        public bool Valid;
        public string Reason = "ok";
        public bool Visible;
        public bool OffScreen;
        public bool InsideWall;
        public bool OnFlat;
        public bool ClearOfOther;
        public bool ClearOfFloor;
        public double Visibility;
        public double Edge;
        public double Flat;
        public double Other;
        public double Floor;
        public double View;
        public double Score;

        internal void Reset()
        {
            Index = 0;
            Glyph = '\0';
            Valid = false;
            Reason = "ok";
            Visible = false;
            OffScreen = false;
            InsideWall = false;
            OnFlat = false;
            ClearOfOther = false;
            ClearOfFloor = false;
            Visibility = 0.0;
            Edge = 0.0;
            Flat = 0.0;
            Other = 0.0;
            Floor = 0.0;
            View = 0.0;
            Score = 0.0;
        }
    }

    /// <summary>One scored spot for one word.</summary>
    public sealed class WordCandidate
    {
        public bool Valid;
        public bool Split;
        public string Reason = "no spot";
        public SurfaceHitData Hit;
        public WordSplitPlan SplitPlan;
        public ScreenBox Box;
        public double Width;
        public double Height;
        public double CapHeight;
        public double RowHeight;
        public double Clear;
        public double Squareness;
        public double EyeLevel;
        public double Overlap;
        public double Score;
        public SurfaceType SurfaceType;
        public CurveProfile Curve;
        public bool HasRunnerUp;
        public Vec3 RunnerUpSpot;
        public double RunnerUpScore;
        public string RunnerUpReason;
        public bool HasLosingSpot;
        public Vec3 LosingSpot;
        public double LosingScore;
        public string LosingReason;
        public string PickReason;
        public readonly List<LetterScore> Letters = new List<LetterScore>();
        internal List<LetterScore> LetterPool;
        public int WorstLetterIndex = -1;
        public double WorstLetterScore;
        public string WorstLetterReason = string.Empty;
        internal int SortRank;

        internal void Reset(SurfaceHitData surface)
        {
            Valid = false;
            Split = false;
            Reason = "no surface";
            Hit = surface;
            SplitPlan = null;
            Box = new ScreenBox();
            Width = 0.0;
            Height = 0.0;
            CapHeight = 0.0;
            RowHeight = 0.0;
            Clear = 0.0;
            Squareness = 0.0;
            EyeLevel = 0.0;
            Overlap = 0.0;
            Score = 0.0;
            SurfaceType = SurfaceType.Wall;
            Curve = null;
            HasRunnerUp = false;
            RunnerUpSpot = Vec3.Zero;
            RunnerUpScore = 0.0;
            RunnerUpReason = null;
            HasLosingSpot = false;
            LosingSpot = Vec3.Zero;
            LosingScore = 0.0;
            LosingReason = null;
            PickReason = null;
            Letters.Clear();
            WorstLetterIndex = -1;
            WorstLetterScore = 0.0;
            WorstLetterReason = string.Empty;
            SortRank = 0;
        }

        /// <summary>1.95.0: copy one valid candidate into a pooled candidate object.</summary>
        internal void CopyFrom(WordCandidate source)
        {
            Letters.Clear();
            if (source == null)
            {
                return;
            }

            Valid = source.Valid;
            Split = source.Split;
            Reason = source.Reason;
            Hit = source.Hit;
            SplitPlan = source.SplitPlan;
            Box = source.Box;
            Width = source.Width;
            Height = source.Height;
            CapHeight = source.CapHeight;
            RowHeight = source.RowHeight;
            Clear = source.Clear;
            Squareness = source.Squareness;
            EyeLevel = source.EyeLevel;
            Overlap = source.Overlap;
            Score = source.Score;
            SurfaceType = source.SurfaceType;
            Curve = source.Curve;
            HasRunnerUp = source.HasRunnerUp;
            RunnerUpSpot = source.RunnerUpSpot;
            RunnerUpScore = source.RunnerUpScore;
            RunnerUpReason = source.RunnerUpReason;
            HasLosingSpot = source.HasLosingSpot;
            LosingSpot = source.LosingSpot;
            LosingScore = source.LosingScore;
            LosingReason = source.LosingReason;
            PickReason = source.PickReason;
            WorstLetterIndex = source.WorstLetterIndex;
            WorstLetterScore = source.WorstLetterScore;
            WorstLetterReason = source.WorstLetterReason;
            SortRank = source.SortRank;
        }

        /// <summary>1.95.0: keep a valid candidate while the scratch candidate is reused.</summary>
        public static WordCandidate Clone(WordCandidate source)
        {
            var copy = new WordCandidate();
            copy.CopyFrom(source);
            return copy;
        }
    }

    /// <summary>
    /// Per-word placement: every word gets its own spot. Each candidate spot is checked for
    /// wall fit, clear letters, readable size and overlap. The score uses clear share, how
    /// square the wall is to the view, closeness to eye level and the lack of overlap.
    /// A spot with any hidden letter, a cut letter or a screen overlap is rejected.
    /// </summary>
    public static class WordPlacement
    {
        public const double ClearWeight = 0.45;
        public const double SquareWeight = 0.25;
        public const double EyeWeight = 0.20;
        public const double OverlapWeight = 0.10;

        /// <summary>Rays to letter probes stop this far before the probe target.</summary>
        public const double VisibilityPullback = 0.08;

        private static readonly double[] ProbeXs = { 0.0, -0.95, 0.95, -0.95, 0.95 };
        private static readonly double[] ProbeYs = { 0.0, -0.90, -0.90, 0.90, 0.90 };

        /// <summary>Letters whose whole box was already off screen and had no rays cast.</summary>
        public static int OffScreenLettersSkipped { get; private set; }

        public static void ResetScoreCounters()
        {
            OffScreenLettersSkipped = 0;
        }

        /// <summary>Score one valid candidate. Higher is better. All inputs are clamped to 0..1.</summary>
        public static double Score(double clear, double squareness, double eyeLevel, double overlap)
        {
            return ClearWeight * Clamp01(clear) +
                   SquareWeight * Clamp01(squareness) +
                   EyeWeight * Clamp01(eyeLevel) +
                   OverlapWeight * (1.0 - Clamp01(overlap));
        }

        /// <summary>Evaluate one surface hit for one word. Returns an invalid result when rejected.</summary>
        public static WordCandidate Evaluate(IRayWorld world, ScanView cam, SurfaceHitData surface,
            PlacementRules rules, WordQuery query)
        {
            return Evaluate(world, cam, surface, rules, query, null);
        }

        /// <summary>
        /// 1.95.0: evaluate one spot into a reusable candidate, so rejected spots allocate
        /// nothing while a search tests many positions for the same word.
        /// </summary>
        public static WordCandidate Evaluate(IRayWorld world, ScanView cam, SurfaceHitData surface,
            PlacementRules rules, WordQuery query, WordCandidate reuse)
        {
            var result = reuse ?? new WordCandidate();
            result.Reset(surface);
            if (world == null || query == null || query.Measure == null || string.IsNullOrEmpty(query.Word))
            {
                return result;
            }

            if (surface.ColliderId == 0 && string.Equals(surface.Kind, "air", StringComparison.Ordinal))
            {
                result.Reason = "air";
                return result;
            }

            var surfaceType = surface.SurfaceType;
            if (surfaceType == SurfaceType.Air && string.Equals(surface.Kind, "air", StringComparison.Ordinal))
            {
                result.Reason = "air";
                return result;
            }

            var rooftopOnly = RooftopPlacement.IsFloorOnly(query.SignStyle);
            if (rooftopOnly)
            {
                // 1.161.1: a Rooftop sign stands on the floor alone, upright and facing the
                // player. A wall, ceiling, ramp, curve or air spot is never valid.
                if (surfaceType != SurfaceType.Floor || !surface.StandingOnFloor)
                {
                    result.Reason = "rooftop needs floor";
                    return result;
                }

                if (!RooftopPlacement.IsValidMount(surface))
                {
                    result.Reason = "rooftop mount not on floor";
                    return result;
                }
            }

            if (!SurfaceRules.CanHoldWord(surfaceType))
            {
                result.Reason = SurfaceRules.Label(surfaceType);
                return result;
            }

            if (surfaceType == SurfaceType.Floor &&
                (rooftopOnly ? !SurfaceRules.LookingDown(cam.Forward) : !SurfaceRules.FloorAllowed(cam.Forward)))
            {
                result.Reason = "floor needs look down";
                return result;
            }

            if (surfaceType == SurfaceType.Ceiling &&
                !SurfaceRules.FrameIsFlat(surface.Normal, surface.Right, surface.Up, surface.Away))
            {
                result.Reason = "ceiling not upright";
                return result;
            }

            if (surfaceType == SurfaceType.Ramp &&
                !SurfaceRules.RampIsFlat(surface.Normal, surface.Right, surface.Up, surface.Away))
            {
                result.Reason = "ramp not flat";
                return result;
            }

            if (surface.Distance < rules.MinDistance || surface.Distance > rules.MaxDistance)
            {
                result.Reason = "too far";
                return result;
            }

            // 1.161.16: a tight-area steep wall word stays near the player, in view and
            // above the readability foreshortening floor before any fit or letter work.
            if (surface.TightSteep && query.TightSteep)
            {
                var steepNearReason = TightAreaRules.SteepReject(cam, surface.SurfacePoint,
                    surface.Normal, 1.0, 0.0);
                if (steepNearReason.Length > 0)
                {
                    result.Reason = steepNearReason;
                    return result;
                }
            }

            if (surface.Along < rules.MinAhead)
            {
                result.Reason = "behind";
                return result;
            }

            // No words in the face: a surface closer than 1.5 m inside 40 degrees of the
            // view axis is refused, even if the distance setting would allow it.
            if (SurfaceGuard.InFace(cam.Position, cam.Forward, surface.SurfacePoint))
            {
                result.Reason = "in face";
                return result;
            }

            // 1.81.0: a word is never placed more than 60 degrees off the view direction.
            // 1.161.16: a steep wall in a tight area may go up to 80 degrees, with the
            // steep readability and near-player limits checked above and below.
            if (!LocalPlacement.InLocalView(cam, surface.SurfacePoint))
            {
                if (!(surface.TightSteep && query.TightSteep &&
                      TightAreaRules.InSteepView(cam, surface.SurfacePoint)))
                {
                    result.Reason = "off view";
                    return result;
                }
            }

            // The line area grows with the word size: a far word is much wider in metres,
            // so a fixed 4 m area would reject the next word of the same line.
            var lineRadius = Math.Max(query.LineAreaRadius, surface.CapHeight * 8.0);
            if (query.HasLineOrigin &&
                !CalmPlacement.WithinLineArea(query.LineOrigin, surface.SurfacePoint, lineRadius))
            {
                result.Reason = "outside line area";
                return result;
            }

            var baseHeight = query.BaseWordHeight > 0.0001 ? query.BaseWordHeight : LetterHeight.Reference;
            if (surface.CapHeight <= 0.0001)
            {
                result.Reason = "no size";
                return result;
            }

            if (query.HitMeasure == null)
            {
                query.HitMeasure = new ScaledWordMeasure(query.Measure, 1.0);
            }

            var hitMeasure = query.HitMeasure;
            hitMeasure.Set(query.Measure, surface.CapHeight / baseHeight);
            var needWidth = hitMeasure.Measure(query.Word);
            if (needWidth <= 0.001 || double.IsNaN(needWidth))
            {
                result.Reason = "no width";
                return result;
            }

            var needHeight = Math.Max(surface.RowHeight, surface.CapHeight * 1.25);
            var margin = Math.Max(SurfaceGuard.AroundWordGapMetres,
                Math.Max(query.MinMargin, surface.CapHeight * query.MarginShare));

            // 1.153.0: with NoShrink the fit must be full size, so the final width, height
            // and placement point are already known. Reject a spot that is off screen,
            // overlaps a placed word or leaves less than the word gap before the fit and
            // the letter rays run. Accepted spots are unchanged; only the work saved on
            // rejected spots changes.
            var wholeBoxClear = false;
            if (query.NoShrink && !query.Anchor.Valid)
            {
                var earlyPoint = WallFit.PlacementPoint(surface.SurfacePoint, surface.Normal,
                    query.Style, surface.CapHeight);
                var earlyBox = BoxFor(cam, earlyPoint, surface.Right, surface.Up, needWidth,
                    needHeight);
                if (earlyBox.IsEmpty || !ScreenBox.Fits(earlyBox, 0.02))
                {
                    result.Reason = "edge";
                    return result;
                }

                if (OverlapsPlaced(earlyBox, query.PlacedBoxes))
                {
                    result.Reason = "overlap";
                    return result;
                }

                if (rules.MaxDistance <= LocalPlacement.MaxDistanceMetres + 1e-6 &&
                    surface.SurfaceType != SurfaceType.Floor &&
                    Math.Abs(earlyPoint.Y - cam.Position.Y) >
                    PhrasePagePlacement.ReadableBandMetres + 1e-6)
                {
                    result.Reason = "outside eye band";
                    return result;
                }

                if (!SurfaceRules.IsUprightForView(cam, earlyPoint, surface.Right, surface.Up,
                        surface.CapHeight))
                {
                    result.Reason = "not upright";
                    return result;
                }

                var earlyShape = query.ShapeScratch ?? (query.ShapeScratch = new PlacedWordShape());
                earlyShape.ColliderId = surface.ColliderId;
                earlyShape.Centre = earlyPoint;
                earlyShape.Right = surface.Right;
                earlyShape.Up = surface.Up;
                earlyShape.Normal = surface.Normal;
                earlyShape.Width = needWidth;
                earlyShape.Height = needHeight;
                if (!SurfaceGuard.ClearOfWords(earlyShape, query.PlacedWords))
                {
                    result.Reason = "word gap";
                    return result;
                }

                wholeBoxClear = true;
            }

            // 1.153.0: a grid spot whose whole rectangle lies inside the wall area already
            // measured around its base hit keeps the full-size fit without repeating the
            // same free-space rays. All other spots still call WallFit.Fit.
            var fitKnown = false;
            if (query.NoShrink && surface.FreeMeasured && surface.ColliderId > 0 &&
                !surface.AnchorPreferred && surface.AnchorPriority == 0 &&
                surface.FreeWidth > 0.001 && surface.FreeHeight > 0.001)
            {
                var halfW = Math.Max(0.05, (needWidth + Math.Max(0.0, margin) * 2.0) * 0.5);
                var halfH = Math.Max(0.05, (needHeight + Math.Max(0.0, margin) * 2.0) * 0.5);
                if (Math.Abs(surface.FreeOffsetX) + halfW <= surface.FreeWidth * 0.5 + 1e-9 &&
                    Math.Abs(surface.FreeOffsetY) + halfH <= surface.FreeHeight * 0.5 + 1e-9)
                {
                    fitKnown = true;
                }
            }

            FreeSpace space;
            WallFitResult fit;
            if (rooftopOnly)
            {
                // The upright floor sign stands on its own measured floor footprint, not on a
                // wall plane, so it does not probe back to a wall behind it.
                var room = surface.Width - margin;
                if (room < 0.05 || needWidth > room + 1e-6)
                {
                    result.Reason = "no floor room";
                    return result;
                }

                space = new FreeSpace
                {
                    Valid = true,
                    Reason = "floor",
                    Width = surface.Width,
                    Height = Math.Max(surface.RowHeight, needHeight)
                };
                fit = new WallFitResult
                {
                    Valid = true,
                    Scale = 1.0,
                    CapHeight = surface.CapHeight,
                    RowHeight = surface.RowHeight,
                    Width = needWidth,
                    Height = needHeight,
                    Standoff = WallFit.Standoff(query.Style, surface.CapHeight),
                    Reason = "fits"
                };
            }
            else if (fitKnown)
            {
                space = new FreeSpace { Valid = true, Reason = "wall", Width = surface.FreeWidth,
                    Height = surface.FreeHeight };
                fit = new WallFitResult
                {
                    Valid = true,
                    Scale = 1.0,
                    CapHeight = surface.CapHeight,
                    RowHeight = surface.RowHeight,
                    Width = needWidth,
                    Height = needHeight,
                    Standoff = WallFit.Standoff(query.Style, surface.CapHeight),
                    Reason = "fits"
                };
            }
            else
            {
                fit = WallFit.Fit(world, surface.SurfacePoint, surface.Normal, surface.Right, surface.Up,
                    surface.ColliderId, needWidth, needHeight, surface.CapHeight, surface.RowHeight,
                    query.Style, margin, out space);
            }

            if (!fit.Valid || fit.Scale < WallFit.MinScale - 1e-6 ||
                (query.NoShrink && fit.Scale < 0.9999))
            {
                result.Reason = query.NoShrink && fit.Scale < 0.9999 && fit.Valid
                    ? "would shrink below size"
                    : (fit.Valid ? "clipped" : (space.Valid ? "clipped" : "clipped by wall edge"));
                if (!space.Valid && !string.IsNullOrEmpty(space.Reason) &&
                    (space.Reason.IndexOf("corner", StringComparison.Ordinal) >= 0 ||
                     space.Reason.IndexOf("opening", StringComparison.Ordinal) >= 0))
                {
                    result.Reason = "clipped by wall edge";
                }

                return result;
            }

            var width = fit.Width;
            var height = Math.Max(fit.RowHeight, fit.CapHeight * 1.25);
            if (query.FitMeasure == null)
            {
                query.FitMeasure = new ScaledWordMeasure(query.Measure, 1.0);
            }

            var fitMeasure = query.FitMeasure;
            fitMeasure.Set(query.Measure, fit.CapHeight / baseHeight);
            // 1.82.0: a cue phrase row keeps a small word gap, never over the 0.5 m line gap.
            if (PhrasePlacement.IsPhrase(query.Word) &&
                !PhrasePlacement.GapAllowed(fitMeasure, fit.CapHeight))
            {
                result.Reason = "phrase gap";
                return result;
            }

            var slots = query.SlotScratch ?? (query.SlotScratch = new List<LetterSlot>(16));
            slots.Clear();
            double endX;
            if (!LetterRow.Place(query.Word, 0.0, width, fitMeasure, fit.CapHeight, slots, out endX) ||
                endX > width + 0.001)
            {
                result.Reason = "clipped by wall edge";
                return result;
            }

            var placementPoint = WallFit.PlacementPoint(surface.SurfacePoint, surface.Normal, query.Style,
                fit.CapHeight);
            // 1.98.0: every local wall and air spot keeps the phrase centre inside the
            // 1.5 m readable band around the player's eye level. Scoring alone is not enough.
            // Floor words and the old far rescue path keep their own rules.
            if (rules.MaxDistance <= LocalPlacement.MaxDistanceMetres + 1e-6 &&
                surface.SurfaceType != SurfaceType.Floor &&
                Math.Abs(placementPoint.Y - cam.Position.Y) >
                PhrasePagePlacement.ReadableBandMetres + 1e-6)
            {
                result.Reason = "outside eye band";
                return result;
            }

            if (!SurfaceRules.IsUprightForView(cam, placementPoint, surface.Right, surface.Up,
                    fit.CapHeight))
            {
                result.Reason = "not upright";
                return result;
            }

            // Fit every letter to the local curve. Reject more than 25 degrees of bend over
            // the word, more than 10 degrees of tilt between neighbours, or a rolled frame.
            var curveXs = query.CurveXsScratch ?? (query.CurveXsScratch = new List<double>(16));
            var curveSamples = query.CurveSamplesScratch ??
                               (query.CurveSamplesScratch = new List<CurveSample>(16));
            var curveProfile = rooftopOnly
                ? CurveProfile.Flat(fit.CapHeight)
                : BuildCurveProfile(world, surface, surfaceType, surface.SurfacePoint,
                    surface.Normal, surface.Right, surface.Up, width, fit.CapHeight, slots,
                    curveXs, curveSamples);
            if (curveProfile == null || !curveProfile.Fits)
            {
                result.Reason = curveProfile == null ? "curve not fitted" : curveProfile.Reason;
                result.Curve = curveProfile;
                return result;
            }

            // Reading order: a later word of the same line never lands left of or above
            // the start of the previous row.
            if (query.Anchor.Valid && query.Anchor.SurfaceId == surface.ColliderId)
            {
                var local = placementPoint - query.Anchor.Left;
                var localX = Vec3.Dot(local, query.Anchor.Right);
                var startX = localX - width * 0.5;
                var down = -Vec3.Dot(local, query.Anchor.Up);
                var row = (int)Math.Floor(down / Math.Max(0.001, query.Anchor.RowHeight) + 1e-6);
                if (!SurfaceGuard.ReadingOrderAllowed(0.0, query.Anchor.Row, startX, row))
                {
                    result.Reason = "reading order";
                    return result;
                }
            }

            var box = BoxFor(cam, placementPoint, surface.Right, surface.Up, width, height);
            if (box.IsEmpty || !ScreenBox.Fits(box, 0.02))
            {
                result.Reason = "edge";
                return result;
            }

            var shape = query.ShapeScratch ?? (query.ShapeScratch = new PlacedWordShape());
            shape.ColliderId = surface.ColliderId;
            shape.Centre = placementPoint;
            shape.Right = surface.Right;
            shape.Up = surface.Up;
            shape.Normal = surface.Normal;
            shape.Width = width;
            shape.Height = height;
            if (!SurfaceGuard.ClearOfWords(shape, query.PlacedWords))
            {
                result.Reason = "word gap";
                return result;
            }

            if (OverlapsGhost(box, shape, query))
            {
                result.Reason = "ghost overlap";
                return result;
            }

            double cx, cy, cz;
            if (!cam.Project(placementPoint, out cx, out cy, out cz))
            {
                result.Reason = "behind";
                return result;
            }

            // The word must be readable: its capital letters must not be too small on screen.
            double topX, topY, topZ, bottomX, bottomY, bottomZ;
            if (!cam.Project(placementPoint + surface.Up * (fit.CapHeight * 0.5), out topX, out topY, out topZ) ||
                !cam.Project(placementPoint - surface.Up * (fit.CapHeight * 0.5), out bottomX, out bottomY, out bottomZ))
            {
                result.Reason = "too far";
                return result;
            }

            var capShare = Math.Abs(topY - bottomY);
            if (capShare < query.MinReadableCapShare)
            {
                result.Reason = "too far";
                return result;
            }

            // 1.161.16: a tight-area steep wall word must stay upright (checked above), read
            // at full readable size, not be squashed by foreshortening and stay near the player.
            if (surface.TightSteep && query.TightSteep)
            {
                var steepReadReason = TightAreaRules.SteepReject(cam, placementPoint, surface.Normal,
                    capShare, Math.Max(query.MinReadableCapShare, HudDockRules.MinReadableCapShare));
                if (steepReadReason.Length > 0)
                {
                    result.Reason = steepReadReason;
                    return result;
                }
            }

            var toCam = Vec3.Normalize(cam.Position - surface.SurfacePoint);
            var squareness = Clamp01(Vec3.Dot(Vec3.Normalize(surface.Normal), toCam));
            var eye = Clamp01(1.0 - Math.Abs(placementPoint.Y - cam.Position.Y) /
                                    Math.Max(0.25, query.EyeLevelRange));

            if (result.LetterPool == null)
            {
                result.LetterPool = new List<LetterScore>(16);
            }

            // 1.153.0: score the whole word once. Its visible share is the same probe share
            // LetterClearance used to measure in a separate pass, so a clear whole word no
            // longer casts the same letter rays twice. A hidden word clears these letters
            // before the existing split path runs, so split and rejection results are unchanged.
            var letters = result.Letters;
            ScoreLettersInto(world, cam, surface.Normal, surface.Right, surface.Up,
                surface.ColliderId, surfaceType, surface.SurfacePoint, width, height,
                fit.CapHeight, slots, query.PlacedBoxes, letters, result.LetterPool,
                wholeBoxClear);
            var allClear = 0.0;
            for (var li = 0; li < letters.Count; li++)
            {
                allClear += letters[li].Visibility;
            }

            if (letters.Count > 0)
            {
                allClear /= letters.Count;
            }
            else
            {
                allClear = 1.0;
            }

            result.Clear = allClear;
            double clearShare = allClear;
            ScreenBox finalBox = box;
            var split = false;
            WordSplitPlan splitPlan = null;
            List<LetterSlot> leftSlots = null;
            List<LetterSlot> rightSlots = null;

            if (allClear < 0.9999)
            {
                letters.Clear();
                if (!query.AllowSplit || rooftopOnly)
                {
                    // A Rooftop word is one board on one floor spot; it never splits.
                    result.Reason = "hidden letter";
                    return result;
                }

                var plan = WordSplit.Plan(world, cam.Position, surface.SurfacePoint, surface.Normal,
                    surface.Right, surface.Up, surface.ColliderId, query.Word, fitMeasure, fit.CapHeight,
                    fit.RowHeight, query.Style, margin);
                if (!plan.Valid || plan.Reason != WordSplit.ReasonSplit ||
                    plan.LeftShare < WordSplit.MinPieceShare - 1e-6 ||
                    plan.RightShare < WordSplit.MinPieceShare - 1e-6 ||
                    plan.LeftText.Length == 0 || plan.RightText.Length == 0)
                {
                    result.Reason = "hidden letter";
                    return result;
                }

                leftSlots = query.SplitLeftScratch ?? (query.SplitLeftScratch = new List<LetterSlot>(16));
                rightSlots = query.SplitRightScratch ?? (query.SplitRightScratch = new List<LetterSlot>(16));
                double leftEnd, rightEnd;
                if (!LetterRow.Place(plan.LeftText, 0.0, plan.LeftWidth, fitMeasure, fit.CapHeight,
                        leftSlots, out leftEnd) ||
                    !LetterRow.Place(plan.RightText, 0.0, plan.RightWidth, fitMeasure, fit.CapHeight,
                        rightSlots, out rightEnd) ||
                    leftEnd > plan.LeftWidth + 0.001 || rightEnd > plan.RightWidth + 0.001)
                {
                    result.Reason = "clipped by wall edge";
                    return result;
                }

                if (LetterClearance(world, cam.Position, plan.LeftCentre, surface.Normal, surface.Right,
                        surface.Up, plan.LeftWidth, plan.WordHeight, fit.CapHeight, leftSlots) < 0.9999 ||
                    LetterClearance(world, cam.Position, plan.RightCentre, surface.Normal, surface.Right,
                        surface.Up, plan.RightWidth, plan.WordHeight, fit.CapHeight, rightSlots) < 0.9999)
                {
                    result.Reason = "hidden letter";
                    return result;
                }

                var leftPoint = WallFit.PlacementPoint(plan.LeftCentre, surface.Normal, query.Style,
                    fit.CapHeight);
                var rightPoint = WallFit.PlacementPoint(plan.RightCentre, surface.Normal, query.Style,
                    fit.CapHeight);
                var leftBox = BoxFor(cam, leftPoint, surface.Right, surface.Up, plan.LeftWidth,
                    plan.WordHeight);
                var rightBox = BoxFor(cam, rightPoint, surface.Right, surface.Up, plan.RightWidth,
                    plan.WordHeight);
                if (leftBox.IsEmpty || rightBox.IsEmpty ||
                    !ScreenBox.Fits(leftBox, 0.02) || !ScreenBox.Fits(rightBox, 0.02) ||
                    ScreenBox.Overlaps(leftBox, rightBox, 0.02))
                {
                    result.Reason = "edge";
                    return result;
                }

                var leftShape = query.SplitLeftShape ?? (query.SplitLeftShape = new PlacedWordShape());
                leftShape.ColliderId = surface.ColliderId;
                leftShape.Centre = leftPoint;
                leftShape.Right = surface.Right;
                leftShape.Up = surface.Up;
                leftShape.Normal = surface.Normal;
                leftShape.Width = plan.LeftWidth;
                leftShape.Height = plan.WordHeight;
                var rightShape = query.SplitRightShape ?? (query.SplitRightShape = new PlacedWordShape());
                rightShape.ColliderId = surface.ColliderId;
                rightShape.Centre = rightPoint;
                rightShape.Right = surface.Right;
                rightShape.Up = surface.Up;
                rightShape.Normal = surface.Normal;
                rightShape.Width = plan.RightWidth;
                rightShape.Height = plan.WordHeight;
                if (!SurfaceGuard.ClearOfWords(leftShape, query.PlacedWords) ||
                    !SurfaceGuard.ClearOfWords(rightShape, query.PlacedWords) ||
                    OverlapsGhost(leftBox, leftShape, query) ||
                    OverlapsGhost(rightBox, rightShape, query))
                {
                    result.Reason = "word gap";
                    return result;
                }

                double leftX, leftY, leftZ, rightX, rightY, rightZ;
                if (!cam.Project(leftPoint, out leftX, out leftY, out leftZ) ||
                    !cam.Project(rightPoint, out rightX, out rightY, out rightZ))
                {
                    result.Reason = "behind";
                    return result;
                }

                if (OverlapsPlaced(leftBox, query.PlacedBoxes) || OverlapsPlaced(rightBox, query.PlacedBoxes))
                {
                    result.Reason = "overlap";
                    return result;
                }

                split = true;
                splitPlan = plan;
                finalBox = Union(leftBox, rightBox);
                clearShare = Clamp01((plan.LeftWidth + plan.RightWidth) /
                                     Math.Max(0.001, plan.OriginalWidth));
                cx = (leftX + rightX) * 0.5;
                cy = (leftY + rightY) * 0.5;
                ScoreLettersInto(world, cam, surface.Normal, surface.Right, surface.Up,
                    surface.ColliderId, surfaceType, splitPlan.LeftCentre, splitPlan.LeftWidth,
                    splitPlan.WordHeight, fit.CapHeight, leftSlots, query.PlacedBoxes,
                    letters, result.LetterPool);
                ScoreLettersInto(world, cam, surface.Normal, surface.Right, surface.Up,
                    surface.ColliderId, surfaceType, splitPlan.RightCentre, splitPlan.RightWidth,
                    splitPlan.WordHeight, fit.CapHeight, rightSlots, query.PlacedBoxes,
                    letters, result.LetterPool);
            }

            LetterScore worst = null;
            var anyBad = false;
            for (var li = 0; li < letters.Count; li++)
            {
                if (!letters[li].Valid)
                {
                    anyBad = true;
                    break;
                }
            }

            for (var li = 0; li < letters.Count; li++)
            {
                var letter = letters[li];
                if (anyBad && letter.Valid)
                {
                    continue;
                }

                if (worst == null || letter.Score < worst.Score)
                {
                    worst = letter;
                }
            }

            if (worst == null || !worst.Valid)
            {
                result.WorstLetterIndex = worst == null ? -1 : worst.Index;
                result.WorstLetterScore = worst == null ? 0.0 : worst.Score;
                result.WorstLetterReason = worst == null ? "no letter" : worst.Reason;
                result.Score = 0.0;
                result.Reason = worst == null ? "no letter" : LetterReason(worst);
                return result;
            }

            if (!split && OverlapsPlaced(box, query.PlacedBoxes))
            {
                result.WorstLetterIndex = worst.Index;
                result.WorstLetterScore = worst.Score;
                result.WorstLetterReason = worst.Reason;
                result.Reason = "overlap";
                return result;
            }

            if (split && !CurveProfileFitsForSplit(surfaceType, curveProfile))
            {
                result.Reason = curveProfile == null ? "curve not fitted" : curveProfile.Reason;
                return result;
            }

            // A word's spot score is its worst letter's score. One bad letter rules it out.
            var score = worst.Score;
            var hit = surface;
            hit.SurfaceType = surfaceType;
            hit.Point = placementPoint;
            hit.Width = width;
            hit.Height = height;
            hit.CapHeight = fit.CapHeight;
            hit.RowHeight = fit.RowHeight;
            hit.Rows = 1;
            hit.Clear = clearShare;
            hit.ViewX = cx;
            hit.ViewY = cy;
            hit.Score = score;
            hit.WordValid = true;
            hit.WordSplit = split;
            hit.SplitPlan = splitPlan;
            hit.WordBox = finalBox;
            hit.Curve = curveProfile;
            hit.WordScore = score;
            hit.WordClear = clearShare;
            hit.WordSquareness = squareness;
            hit.WordEyeLevel = eye;
            hit.WordOverlap = 0.0;

            result.Valid = true;
            result.Split = split;
            result.Reason = "ok";
            result.Hit = hit;
            result.SplitPlan = splitPlan;
            result.Box = finalBox;
            result.Width = width;
            result.Height = height;
            result.CapHeight = fit.CapHeight;
            result.RowHeight = fit.RowHeight;
            result.Clear = clearShare;
            result.Squareness = squareness;
            result.EyeLevel = eye;
            result.Overlap = 0.0;
            result.Score = score;
            result.SurfaceType = surfaceType;
            result.Curve = curveProfile;
            result.WorstLetterIndex = worst.Index;
            result.WorstLetterScore = worst.Score;
            result.WorstLetterReason = worst.Reason;
            return result;
        }

        private static string LetterReason(LetterScore letter)
        {
            if (letter.OffScreen) return "off screen";
            if (!letter.Visible) return "hidden letter";
            if (!letter.InsideWall) return "clipped by wall edge";
            if (!letter.OnFlat) return "off flat";
            if (!letter.ClearOfOther) return "overlap";
            if (!letter.ClearOfFloor) return "floor line";
            return "bad letter";
        }

        /// <summary>
        /// Score every letter of a word or split piece on its own. A letter must be fully
        /// visible, inside the wall edge, on a flat spot, clear of other words and clear of
        /// the floor line. Each letter gets a score from the surface family's letter weights;
        /// the word's score is the worst letter's score.
        /// </summary>
        public static List<LetterScore> ScoreLetters(IRayWorld world, ScanView cam, Vec3 normal,
            Vec3 right, Vec3 up, int colliderId, SurfaceType surfaceType, Vec3 centre,
            double width, double height, double capHeight, IList<LetterSlot> slots,
            IList<ScreenBox> placed)
        {
            var list = new List<LetterScore>(slots == null ? 0 : slots.Count);
            var pool = new List<LetterScore>(slots == null ? 0 : slots.Count);
            ScoreLettersInto(world, cam, normal, right, up, colliderId, surfaceType, centre,
                width, height, capHeight, slots, placed, list, pool);
            return list;
        }

        private static void ScoreLettersInto(IRayWorld world, ScanView cam, Vec3 normal,
            Vec3 right, Vec3 up, int colliderId, SurfaceType surfaceType, Vec3 centre,
            double width, double height, double capHeight, IList<LetterSlot> slots,
            IList<ScreenBox> placed, List<LetterScore> into, List<LetterScore> pool,
            bool wordBoxClear = false)
        {
            if (slots == null)
            {
                return;
            }

            var poolStart = into.Count;
            double wVisible, wEdge, wFlat, wOther, wFloor;
            SurfaceRules.LetterWeights(surfaceType, out wVisible, out wEdge, out wFlat, out wOther,
                out wFloor);
            var flatTol = Math.Max(0.025, Math.Min(0.09, capHeight * 0.20));
            var toCam = Vec3.Normalize(cam.Position - centre);
            var squareness = Clamp01(Vec3.Dot(Vec3.Normalize(normal), toCam));

            for (var i = 0; i < slots.Count; i++)
            {
                var slot = slots[i];
                var localX = slot.CentreX - width * 0.5;
                var halfW = Math.Max(0.005, slot.HalfWidth);
                var halfH = Math.Max(0.005, capHeight * 0.5);
                var lCentre = centre + right * localX;
                var poolIndex = poolStart + i;
                LetterScore letter;
                if (poolIndex < pool.Count)
                {
                    letter = pool[poolIndex];
                    letter.Reset();
                }
                else
                {
                    letter = new LetterScore();
                    pool.Add(letter);
                }

                letter.Index = i;
                letter.Glyph = slot.Glyph;
                letter.Visible = true;
                letter.InsideWall = true;
                letter.OnFlat = true;
                letter.ClearOfOther = true;
                letter.ClearOfFloor = true;

                // Off screen already: no visibility, edge, flat or floor rays are cast.
                var lBox = BoxFor(cam, lCentre, right, up, slot.Right - slot.Left, capHeight);
                double centreX, centreY, centreZ;
                var centreOk = cam.Project(lCentre, out centreX, out centreY, out centreZ);
                if (lBox.IsEmpty || lBox.X1 < 0.0 || lBox.X0 > 1.0 || lBox.Y1 < 0.0 || lBox.Y0 > 1.0 ||
                    !centreOk)
                {
                    letter.OffScreen = true;
                    letter.Visible = false;
                    letter.Visibility = 0.0;
                    letter.Valid = false;
                    letter.Reason = "off screen";
                    OffScreenLettersSkipped++;
                    into.Add(letter);
                    continue;
                }

                // 1. Fully visible from the eye.
                var visibleCount = 0;
                var total = 0;
                for (var p = 0; p < ProbeXs.Length; p++)
                {
                    total++;
                    var target = lCentre + right * (ProbeXs[p] * halfW) + up * (ProbeYs[p] * halfH);
                    var to = target - cam.Position;
                    var length = to.Length;
                    if (length <= 0.2)
                    {
                        visibleCount++;
                        continue;
                    }

                    RayHit blocker;
                    if (!world.Cast(cam.Position, to * (1.0 / length), length - VisibilityPullback,
                            out blocker))
                    {
                        visibleCount++;
                    }
                }

                letter.Visibility = total == 0 ? 1.0 : (double)visibleCount / total;
                letter.Visible = visibleCount == total && total > 0;

                // 2 and 3. Inside the wall edge and on a flat spot. The corner probes go
                // back to the same collider on the same plane. A Rooftop standing floor sign
                // is upright and faces the player: its footprint is checked on the floor below
                // the letter corners instead of on a wall plane behind them.
                var worstGap = 0.0;
                var standingFloor = surfaceType == SurfaceType.Floor && Math.Abs(normal.Y) < 0.05 &&
                                    up.Y > 0.98;
                if (standingFloor)
                {
                    var floorY = lCentre.Y - capHeight * 0.5;
                    for (var c = 0; c < 4; c++)
                    {
                        var fx = c == 0 || c == 3 ? -0.95 : 0.95;
                        var fy = c < 2 ? -0.90 : 0.90;
                        var expected = lCentre + right * (fx * halfW) + up * (fy * halfH + 0.05);
                        RayHit floorHit;
                        if (!world.Cast(expected, new Vec3(0.0, -1.0, 0.0), 60.0, out floorHit) ||
                            Math.Abs(floorHit.Point.Y - floorY) > 0.08 ||
                            floorHit.Normal.Y < RooftopPlacement.FlatFloorNormalY)
                        {
                            letter.InsideWall = false;
                            letter.OnFlat = false;
                            continue;
                        }

                        var gap = Math.Abs(floorHit.Point.Y - floorY);
                        if (gap > worstGap)
                        {
                            worstGap = gap;
                        }

                        if (gap > flatTol)
                        {
                            letter.OnFlat = false;
                        }
                    }
                }
                else
                {
                    for (var c = 0; c < 4; c++)
                    {
                        var fx = c == 0 || c == 3 ? -0.95 : 0.95;
                        var fy = c < 2 ? -0.90 : 0.90;
                        var expected = lCentre + right * (fx * halfW) + up * (fy * halfH);
                        RayHit back;
                        if (!world.Cast(expected + normal * 0.35, normal * -1.0, 0.90, out back) ||
                            back.Id != colliderId)
                        {
                            letter.InsideWall = false;
                            continue;
                        }

                        var gap = Math.Abs(back.Distance - 0.35);
                        if (gap > worstGap)
                        {
                            worstGap = gap;
                        }

                        if (gap > flatTol)
                        {
                            letter.OnFlat = false;
                        }
                    }
                }

                if (slot.Left < -1e-4 || slot.Right > width + 1e-4)
                {
                    letter.InsideWall = false;
                }

                letter.Edge = letter.InsideWall
                    ? 0.65 + 0.35 * Clamp01(Math.Min(slot.Left, width - slot.Right) /
                                               Math.Max(0.001, capHeight * 0.5))
                    : 0.0;
                letter.Flat = letter.OnFlat ? Clamp01(1.0 - worstGap / Math.Max(0.001, flatTol)) : 0.0;

                // 4. Clear of other words, letter box by letter box. When the whole word
                // box already passed the screen overlap check, its letters are inside it.
                if (wordBoxClear)
                {
                    letter.ClearOfOther = true;
                    letter.Other = 1.0;
                }
                else
                {
                    var otherBox = BoxFor(cam, lCentre + normal * 0.02, right, up,
                        slot.Right - slot.Left, capHeight);
                    letter.ClearOfOther = !otherBox.IsEmpty && !OverlapsPlaced(otherBox, placed);
                    letter.Other = letter.ClearOfOther ? 1.0 : 0.0;
                }

                // 5. Clear of the floor line. A floor surface sits on the floor itself.
                if (surfaceType == SurfaceType.Floor)
                {
                    letter.ClearOfFloor = true;
                    letter.Floor = 1.0;
                }
                else
                {
                    RayHit floorHit;
                    var floorY = double.MinValue;
                    if (world.Cast(lCentre + normal * 0.06, new Vec3(0.0, -1.0, 0.0), 60.0, out floorHit) &&
                        floorHit.Id != colliderId)
                    {
                        floorY = floorHit.Point.Y;
                    }

                    if (floorY > double.MinValue * 0.5)
                    {
                        var bottom = lCentre.Y - capHeight * 0.5;
                        letter.ClearOfFloor = bottom >= floorY + capHeight * 0.08;
                        letter.Floor = Clamp01((bottom - floorY) / Math.Max(0.001, capHeight * 0.5));
                    }
                    else
                    {
                        letter.ClearOfFloor = true;
                        letter.Floor = 1.0;
                    }
                }

                // View factor keeps the first word near where the eye meets the surface.
                var centred = 0.0;
                if (centreOk)
                {
                    var dx = (centreX - 0.5) * 1.6;
                    var dy = (centreY - 0.5) * 1.0;
                    centred = Clamp01(1.0 - Math.Sqrt(dx * dx + dy * dy));
                }

                var eye = Clamp01(1.0 - Math.Abs(lCentre.Y - cam.Position.Y) / 2.0);
                letter.View = Clamp01(squareness * 0.5 + eye * 0.25 + centred * 0.25);

                letter.Valid = letter.Visible && letter.InsideWall && letter.OnFlat &&
                               letter.ClearOfOther && letter.ClearOfFloor;
                if (!letter.Valid)
                {
                    letter.Reason = LetterReason(letter);
                }

                letter.Score = (wVisible * letter.Visibility + wEdge * letter.Edge + wFlat * letter.Flat +
                                wOther * letter.Other + wFloor * letter.Floor) *
                               (0.80 + 0.20 * letter.View);
                into.Add(letter);
            }
        }

        /// <summary>
        /// One plain reason line for a pick: the winning spot and score, then the best losing
        /// spot with its score or the reason it lost.
        /// </summary>
        [ThreadStatic]
        private static System.Text.StringBuilder _pickBuilder;

        public static string FormatPickReason(string word, SurfaceHitData hit, bool hasRunnerUp,
            Vec3 runnerUpSpot, double runnerUpScore, string runnerUpReason, bool hasLosingSpot,
            Vec3 losingSpot, double losingScore, string losingReason)
        {
            var b = _pickBuilder ?? (_pickBuilder = new System.Text.StringBuilder(160));
            b.Length = 0;
            b.Append("reason: ");
            b.Append(string.IsNullOrEmpty(word) ? "word" : word);
            b.Append(" on ");
            b.Append(SurfaceRules.Label(hit.SurfaceType));
            b.Append(", win (");
            AppendHundredths(b, hit.SurfacePoint.X);
            b.Append(", ");
            AppendHundredths(b, hit.SurfacePoint.Y);
            b.Append(", ");
            AppendHundredths(b, hit.SurfacePoint.Z);
            b.Append(") score ");
            AppendThousandths(b, hit.WordScore);
            if (hasRunnerUp)
            {
                b.Append(", best losing (");
                AppendHundredths(b, runnerUpSpot.X);
                b.Append(", ");
                AppendHundredths(b, runnerUpSpot.Y);
                b.Append(", ");
                AppendHundredths(b, runnerUpSpot.Z);
                b.Append(") score ");
                AppendThousandths(b, runnerUpScore);
                b.Append(" (runner-up)");
            }
            else if (hasLosingSpot)
            {
                b.Append(", best losing (");
                AppendHundredths(b, losingSpot.X);
                b.Append(", ");
                AppendHundredths(b, losingSpot.Y);
                b.Append(", ");
                AppendHundredths(b, losingSpot.Z);
                b.Append(") no valid score (");
                b.Append(string.IsNullOrEmpty(losingReason) ? "rejected" : losingReason);
                b.Append(')');
            }
            else
            {
                b.Append(", best losing none (only clear spot)");
            }

            b.Append(", clear ");
            AppendThousandths(b, hit.WordClear);
            b.Append(", height ");
            AppendHundredths(b, hit.SurfacePoint.Y);
            b.Append(" m");
            return b.ToString();
        }

        private static void AppendHundredths(System.Text.StringBuilder b, double value)
        {
            AppendFixed(b, value, 100);
        }

        private static void AppendThousandths(System.Text.StringBuilder b, double value)
        {
            AppendFixed(b, value, 1000);
        }

        private static void AppendFixed(System.Text.StringBuilder b, double value, int scale)
        {
            var scaled = (long)Math.Round(value * scale, MidpointRounding.AwayFromZero);
            if (scaled < 0)
            {
                b.Append('-');
                scaled = -scaled;
            }

            b.Append(scaled / scale);
            b.Append('.');
            var frac = scaled % scale;
            if (scale == 1000)
            {
                if (frac < 100) b.Append('0');
                if (frac < 10) b.Append('0');
            }
            else if (frac < 10)
            {
                b.Append('0');
            }

            b.Append(frac);
        }

        /// <summary>Project a word rectangle on the wall into the 0..1 view rectangle.</summary>
        public static ScreenBox BoxFor(ScanView cam, Vec3 centre, Vec3 right, Vec3 up, double width,
            double height)
        {
            var r = right * (width * 0.5);
            var u = up * (height * 0.5);
            var minX = double.MaxValue;
            var minY = double.MaxValue;
            var maxX = double.MinValue;
            var maxY = double.MinValue;
            for (var i = 0; i < 4; i++)
            {
                var sx = (i == 0 || i == 3) ? -1.0 : 1.0;
                var sy = i < 2 ? -1.0 : 1.0;
                var point = centre + r * sx + u * sy;
                double x, y, z;
                if (!cam.Project(point, out x, out y, out z) || z <= 0.01)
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

        /// <summary>
        /// Share of letter probes with nothing in front of them. Each letter is sampled at its
        /// centre and four corners. The share is 1 only when every probe reaches the wall.
        /// An air panel passes a small pullback so a wall just in front of it still blocks.
        /// </summary>
        public static double LetterClearance(IRayWorld world, Vec3 eye, Vec3 wordCentre, Vec3 normal,
            Vec3 right, Vec3 up, double wordWidth, double wordHeight, double capHeight,
            IList<LetterSlot> slots, double pullback = VisibilityPullback)
        {
            if (world == null || slots == null || slots.Count == 0)
            {
                return 1.0;
            }

            var visible = 0;
            var total = 0;
            foreach (var slot in slots)
            {
                var localX = slot.CentreX - wordWidth * 0.5;
                var halfW = Math.Max(0.005, slot.HalfWidth);
                var halfH = Math.Max(0.005, capHeight * 0.5);
                for (var p = 0; p < ProbeXs.Length; p++)
                {
                    total++;
                    var target = wordCentre + right * (localX + ProbeXs[p] * halfW) +
                                 up * (ProbeYs[p] * halfH);
                    var to = target - eye;
                    var length = to.Length;
                    if (length <= 0.2)
                    {
                        visible++;
                        continue;
                    }

                    RayHit blocker;
                    if (!world.Cast(eye, to * (1.0 / length), Math.Max(0.0, length - pullback), out blocker))
                    {
                        visible++;
                    }
                }
            }

            return total == 0 ? 1.0 : (double)visible / total;
        }

        private static bool CurveProfileFitsForSplit(SurfaceType type, CurveProfile profile)
        {
            return profile == null || type != SurfaceType.Curved || profile.Fits;
        }

        private static CurveProfile BuildCurveProfile(IRayWorld world, SurfaceHitData surface,
            SurfaceType type, Vec3 centre, Vec3 normal, Vec3 right, Vec3 up, double width,
            double capHeight, IList<LetterSlot> slots, List<double> xs, List<CurveSample> samples)
        {
            if (world == null || slots == null || slots.Count == 0 || width <= 1e-6)
            {
                return CurveProfile.FlatShared;
            }

            xs.Clear();
            samples.Clear();
            xs.Add(-width * 0.5);
            for (var i = 0; i < slots.Count; i++)
            {
                xs.Add(slots[i].CentreX - width * 0.5);
            }

            xs.Add(width * 0.5);
            xs.Sort();
            var n = Vec3.Normalize(normal);
            var r = Vec3.Normalize(right);
            var u = Vec3.Normalize(up);
            var previousX = double.NegativeInfinity;
            var flat = true;
            for (var i = 0; i < xs.Count; i++)
            {
                if (xs[i] - previousX < 1e-4)
                {
                    continue;
                }

                previousX = xs[i];
                var expected = centre + r * xs[i];
                var origin = expected + n * 0.90;
                RayHit back;
                if (!world.Cast(origin, n * -1.0, 1.80, out back) || back.Id != surface.ColliderId)
                {
                    // A flat or cluttered wall may not answer a probe beside its edge.
                    // A surface already known to curve must fit every letter.
                    if (type == SurfaceType.Curved)
                    {
                        return CurveProfile.MissingShared;
                    }

                    return CurveProfile.FlatShared;
                }

                var sampleNormal = back.Normal;
                if (Vec3.Dot(sampleNormal, n) < 0.0)
                {
                    sampleNormal = sampleNormal * -1.0;
                }

                // 1.95.0: a flat wall needs no per-letter curve profile. Only build one
                // when a sample normal or plane differs from the hit surface.
                if (Math.Abs(Vec3.Dot(sampleNormal, n)) < 0.9999 ||
                    Math.Abs(Vec3.Dot(back.Point - expected, n)) > 0.02)
                {
                    flat = false;
                }

                samples.Add(new CurveSample
                {
                    X = xs[i],
                    Point = back.Point,
                    Normal = sampleNormal
                });
            }

            if (samples.Count < 2)
            {
                return type == SurfaceType.Curved
                    ? CurveProfile.MissingShared
                    : CurveProfile.FlatShared;
            }

            if (flat)
            {
                return CurveProfile.FlatShared;
            }

            return CurvePlacement.Build(samples, slots, width, centre, n, u, capHeight);
        }

        private static bool OverlapsGhost(ScreenBox box, PlacedWordShape shape, WordQuery query)
        {
            if (query == null || !query.HasGhost)
            {
                return false;
            }

            if (ScreenBox.Overlaps(box, query.GhostBox, 0.02))
            {
                return true;
            }

            return query.GhostWord != null && !SurfaceGuard.WordsClear(shape, query.GhostWord);
        }

        private static bool OverlapsPlaced(ScreenBox box, IList<ScreenBox> placed)
        {
            if (placed == null)
            {
                return false;
            }

            for (var i = 0; i < placed.Count; i++)
            {
                if (ScreenBox.Overlaps(box, placed[i], 0.02))
                {
                    return true;
                }
            }

            return false;
        }

        private static ScreenBox Union(ScreenBox a, ScreenBox b)
        {
            if (a.IsEmpty)
            {
                return b;
            }

            if (b.IsEmpty)
            {
                return a;
            }

            return ScreenBox.FromCorners(Math.Min(a.X0, b.X0), Math.Min(a.Y0, b.Y0),
                Math.Max(a.X1, b.X1), Math.Max(a.Y1, b.Y1));
        }

        private static double Clamp01(double value)
        {
            if (double.IsNaN(value))
            {
                return 0.0;
            }

            return value < 0.0 ? 0.0 : (value > 1.0 ? 1.0 : value);
        }
    }
}
