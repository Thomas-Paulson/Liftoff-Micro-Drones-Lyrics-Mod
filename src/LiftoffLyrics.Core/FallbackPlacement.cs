using System;
using System.Collections.Generic;

namespace LiftoffLyrics.Core
{
    /// <summary>
    /// The last-resort place for a due word when no surface is usable. The word goes in
    /// open air a short way ahead of the player, on a camera-facing panel scaled to take the
    /// same screen space as a surface word at that distance. It always reads upright. The
    /// result is marked so the log and fault report say it was a fallback.
    /// </summary>
    public static class FallbackPlacement
    {
        /// <summary>Distance ahead of the eye for the air fallback panel, in metres.</summary>
        public const double NearDistance = 8.0;

        /// <summary>
        /// 1.143.1: Tricks mode air distances, farthest first, so the words stand far ahead in
        /// the air and the player can fly tricks around them. 1.143.3: the close backups (3 m to
        /// 0.8 m) are used only when a wall or roof blocks every far spot. A piece placed inside
        /// the Tricks near fade zone does not get that fade, so it stays visible until the drone
        /// comes close enough for the normal comfort guard (0.5 m to 0.3 m).
        /// </summary>
        public static readonly double[] TricksDistances = new double[]
        {
            30.0, 24.0, 18.0, 14.0, 10.0, 8.0, 5.0, 3.0, 2.2, 1.2, 0.8
        };

        /// <summary>Largest share of the view width a fallback word may use.</summary>
        public const double MaxViewWidthShare = 0.66;

        private const int SlotCount = 96;
        private const int SlotColumns = 12;
        private const int SlotRows = 8;

        // 1.153.0: fixed search tables and reusable scratch; a fallback search no longer
        // allocates arrays, measures, slot lists or a reason string for every tried cell.
        private static readonly double[] WidthShares = { MaxViewWidthShare, 0.42, 0.26, 0.18 };
        private static readonly double[] WorldDistances = { NearDistance, 5.0, 3.0, 2.2, 1.2, 0.8 };
        private static readonly double[] SingleDistance = { NearDistance };

        /// <summary>
        /// 1.156.21: near-player fallback distances kept inside the player's configured
        /// minimum and maximum placement distance. The capped near distance comes first so
        /// the closest allowed slot is tried before the closer backups.
        /// </summary>
        public static double[] NearDistancesWithin(double minMetres, double maxMetres)
        {
            var min = minMetres > 0.0 ? minMetres : 0.0;
            var max = maxMetres > 0.0 ? maxMetres : NearDistance;
            var list = new List<double>(WorldDistances.Length + 1);
            var capped = Math.Min(max, NearDistance);
            if (capped >= min - 1e-6 && capped <= max + 1e-6)
            {
                list.Add(capped);
            }

            for (var i = 0; i < WorldDistances.Length; i++)
            {
                var d = WorldDistances[i];
                if (d >= min - 1e-6 && d <= max + 1e-6 &&
                    Math.Abs(d - capped) > 1e-6)
                {
                    list.Add(d);
                }
            }

            if (list.Count == 0)
            {
                list.Add(min <= max ? min : max);
            }

            return list.ToArray();
        }
        private static readonly int[] CentreOrder = BuildCentreOrder();

        [ThreadStatic] private static ScaledWordMeasure _scaledScratch;
        [ThreadStatic] private static List<LetterSlot> _slotScratch;
        [ThreadStatic] private static int[] _rightOrderScratch;
        [ThreadStatic] private static PlacedWordShape _shapeScratch;

        /// <summary>1.152.0: Tricks close backup panels in open air, so their rays reach
        /// almost to the panel itself. A wall just in front of a close backup panel must
        /// still block it. Normal keeps the old 0.15 m pullback.</summary>
        public const double CloseAirPullback = 0.005;
        public const double DefaultAirPullback = 0.15;

        /// <summary>1.146.0: a Tricks air panel stays within this vertical angle of the
        /// view centre, so the player does not have to look away from flying to read it.</summary>
        public const double TricksMaxElevationDegrees = 15.0;

        public static SurfaceHitData NearPlayer(ScanView cam, string word, IWordMeasure measure,
            double baseWordHeight, double lineSpacing, int slot, string reason)
        {
            var hit = NearPlayerAt(cam, word, measure, baseWordHeight, lineSpacing, slot, reason,
                MaxViewWidthShare, NearDistance);
            hit.PickReason = PickReason(hit, measure);
            return hit;
        }

        private static ScaledWordMeasure ScaledScratch(IWordMeasure measure)
        {
            var scaled = _scaledScratch ?? (_scaledScratch = new ScaledWordMeasure(measure, 1.0));
            scaled.Set(measure, 1.0);
            return scaled;
        }

        private static List<LetterSlot> SlotScratch
        {
            get { return _slotScratch ?? (_slotScratch = new List<LetterSlot>(32)); }
        }

        [ThreadStatic] private static bool _airPanelSlotsPrepared;
        [ThreadStatic] private static bool _airPanelSlotsReady;
        [ThreadStatic] private static Vec3[] _panelPoints;
        [ThreadStatic] private static Vec3[] _panelSurfaces;
        [ThreadStatic] private static double[] _panelScreenX;
        [ThreadStatic] private static double[] _panelScreenY;
        [ThreadStatic] private static double[] _panelScreenZ;
        [ThreadStatic] private static bool[] _panelProjected;

        private static string PickReason(SurfaceHitData hit, IWordMeasure measure)
        {
            return "fallback near player: " + hit.FallbackReason + " at (" +
                   hit.SurfacePoint.X.ToString("0.00", System.Globalization.CultureInfo.InvariantCulture) +
                   ", " + hit.SurfacePoint.Y.ToString("0.00", System.Globalization.CultureInfo.InvariantCulture) +
                   ", " + hit.SurfacePoint.Z.ToString("0.00", System.Globalization.CultureInfo.InvariantCulture) +
                   "); " + (measure == null ? "no measure" : "cap " +
                   hit.CapHeight.ToString("0.000", System.Globalization.CultureInfo.InvariantCulture));
        }

        // 1.153.0: panel geometry depends on the word, distance and width share, not on
        // the cell. Build it once per (distance, share) and reuse it for all 96 cells.
        private struct AirPanel
        {
            public double Distance;
            public Vec3 Origin;
            public Vec3 Normal;
            public Vec3 LiftOffset;
            public double ViewWidth;
            public double ViewHeight;
            public double Width;
            public double Height;
            public double CapHeight;
            public double RowHeight;
        }

        private struct AirBase
        {
            public double Distance;
            public double Spacing;
            public double BaseHeight;
            public double ViewWidth;
            public double ViewHeight;
            public double CapNatural;
            public double WidthNatural;
            public Vec3 Origin;
            public Vec3 Normal;
            public Vec3 LiftOffset;
        }

        private static AirBase BuildBase(ScanView cam, string text, IWordMeasure measure,
            double baseWordHeight, double lineSpacing, double distanceMetres)
        {
            var spacing = lineSpacing > 0.0 ? lineSpacing : 1.15;
            var baseHeight = baseWordHeight > 0.001 ? baseWordHeight : LetterHeight.Reference;
            var distance = distanceMetres > 0.1 ? distanceMetres : NearDistance;
            var viewWidth = 2.0 * distance * Math.Max(0.1, cam.TanHalfHorizontal);
            var viewHeight = 2.0 * distance * Math.Max(0.1, cam.TanHalfVertical);
            var cap = LetterHeight.At(distance, baseHeight);
            var scaled = measure != null ? ScaledScratch(measure) : null;
            if (measure != null)
            {
                var scale = cap / baseHeight;
                // 1.82.0: a phrase on the air panel keeps its word gap inside the line gap.
                // Far-air panels scale every size with distance, so the line gap scales too.
                if (PhrasePlacement.IsPhrase(text))
                {
                    var gap = Math.Max(0.0, measure.SpaceWidth * scale) +
                              LetterRow.Tracking(cap) * 2.0;
                    var allowedGap = PhrasePlacement.MaxWordGapMetres * scale;
                    if (gap > allowedGap && gap > 1e-9)
                    {
                        cap *= allowedGap / gap;
                    }
                }
            }

            var normal = cam.Forward * -1.0;
            var b = new AirBase();
            b.Distance = distance;
            b.Spacing = spacing;
            b.BaseHeight = baseHeight;
            b.ViewWidth = viewWidth;
            b.ViewHeight = viewHeight;
            b.CapNatural = cap;
            b.WidthNatural = RowWidth(text, measure, baseHeight, cap, scaled);
            b.Origin = cam.Position + cam.Forward * distance;
            b.Normal = normal;
            b.LiftOffset = normal * PiecePlacement.LiftMetres;
            return b;
        }

        private static AirPanel BuildPanel(ScanView cam, string text, IWordMeasure measure,
            double baseWordHeight, double lineSpacing, double widthShare, double distanceMetres)
        {
            var b = BuildBase(cam, text, measure, baseWordHeight, lineSpacing, distanceMetres);
            return BuildPanelFromBase(text, measure, ref b, widthShare);
        }

        private static AirPanel BuildPanelFromBase(string text, IWordMeasure measure, ref AirBase b,
            double widthShare)
        {
            var maxWidth = Math.Max(0.15, b.ViewWidth * widthShare);
            var baseHeight = b.BaseHeight;
            var cap = b.CapNatural;
            var widthFit = b.WidthNatural;
            var scaled = measure != null ? ScaledScratch(measure) : null;
            if (measure != null)
            {
                if (widthFit > maxWidth && widthFit > 0.001)
                {
                    cap *= maxWidth / widthFit;
                    widthFit = RowWidth(text, measure, baseHeight, cap, scaled);
                }

                // Keep the old 0.03 m minimum only when the panel can still hold the row.
                // A very long word must shrink to fit its checked rectangle, not spill past it.
                if (cap < 0.03 && RowWidth(text, measure, baseHeight, 0.03, scaled) <= maxWidth + 1e-9)
                {
                    cap = 0.03;
                    widthFit = RowWidth(text, measure, baseHeight, cap, scaled);
                }
            }

            var wordWidth = Math.Max(0.02, Math.Min(widthFit, maxWidth));
            var rowHeight = Math.Max(0.02, cap * b.Spacing);
            var panel = new AirPanel();
            panel.Distance = b.Distance;
            panel.Origin = b.Origin;
            panel.Normal = b.Normal;
            panel.LiftOffset = b.LiftOffset;
            panel.ViewWidth = b.ViewWidth;
            panel.ViewHeight = b.ViewHeight;
            panel.Width = wordWidth;
            panel.Height = Math.Max(rowHeight, cap * 1.25);
            panel.CapHeight = cap;
            panel.RowHeight = rowHeight;
            return panel;
        }

        private static Vec3 PanelPoint(ScanView cam, ref AirPanel panel, int slot, out Vec3 surfacePoint)
        {
            // A dense grid over the whole view keeps successive air words apart. Cells are
            // spread across x and y, not crowded in one small patch at the bottom centre.
            var cell = ((slot % SlotCount) + SlotCount) % SlotCount;
            var column = cell % SlotColumns;
            var row = (cell / SlotColumns) % SlotRows;
            var screenX = 0.5 + (column - (SlotColumns - 1) * 0.5) * 0.07;
            // Keep the air slots above the floor line: the lowest row is below eye level only.
            var screenY = 0.36 + row * 0.05;
            var dx = (screenX - 0.5) * panel.ViewWidth;
            var dy = (screenY - 0.5) * panel.ViewHeight;
            surfacePoint = panel.Origin + cam.Right * dx + cam.Up * dy;
            return surfacePoint + panel.LiftOffset;
        }

        private static ScreenBox PanelBox(ScanView cam, ref AirPanel panel, double x, double y,
            double z, bool projected)
        {
            // 1.153.0: the air panel is perpendicular to the view and its corners sit at
            // one depth, so one centre projection gives the same screen box as four.
            if (!projected || z <= 0.01)
            {
                return new ScreenBox();
            }

            var halfX = panel.Width / (4.0 * z * cam.TanHalfHorizontal);
            var halfY = panel.Height / (4.0 * z * cam.TanHalfVertical);
            return ScreenBox.FromCorners(x - halfX, y - halfY, x + halfX, y + halfY);
        }

        private static SurfaceHitData PanelHit(ScanView cam, ref AirPanel panel, int slot,
            Vec3 point, Vec3 surfacePoint, string reason)
        {
            var cell = ((slot % SlotCount) + SlotCount) % SlotCount;

            // The panel faces the camera. Right and Up are the camera's own axes, so the
            // letters are always upright to the player and never sideways or upside down.
            return new SurfaceHitData
            {
                Name = "fallback near player",
                Kind = "fallback",
                SurfaceType = SurfaceType.Wall,
                Point = point,
                SurfacePoint = surfacePoint,
                Normal = panel.Normal,
                Right = cam.Right,
                Up = cam.Up,
                Away = cam.Forward,
                ColliderId = -900 - cell,
                Distance = panel.Distance,
                Along = panel.Distance,
                Facing = 1.0,
                Width = panel.Width,
                Height = panel.Height,
                FreeWidth = panel.Width,
                FreeHeight = panel.Height,
                CapHeight = panel.CapHeight,
                RowHeight = panel.RowHeight,
                Rows = 1,
                Score = 0.0,
                Clear = 1.0,
                ViewX = 0.5,
                ViewY = 0.5,
                WordValid = true,
                WordScore = 0.0,
                WordClear = 1.0,
                WordSquareness = 1.0,
                WordEyeLevel = 1.0,
                WordOverlap = 0.0,
                Fallback = true,
                FallbackReason = string.IsNullOrEmpty(reason) ? "no good spot" : reason
            };
        }

        private static SurfaceHitData NearPlayerAt(ScanView cam, string word, IWordMeasure measure,
            double baseWordHeight, double lineSpacing, int slot, string reason, double widthShare,
            double distanceMetres)
        {
            var text = string.IsNullOrEmpty(word) ? "?" : word;
            var panel = BuildPanel(cam, text, measure, baseWordHeight, lineSpacing, widthShare,
                distanceMetres);
            Vec3 surfacePoint;
            var point = PanelPoint(cam, ref panel, slot, out surfacePoint);
            return PanelHit(cam, ref panel, slot, point, surfacePoint, reason);
        }

        public static SurfaceHitData NearPlayer(ScanView cam, string word, IWordMeasure measure,
            double baseWordHeight, double lineSpacing, int slot)
        {
            return NearPlayer(cam, word, measure, baseWordHeight, lineSpacing, slot, "no good spot");
        }

        /// <summary>
        /// Choose an air fallback slot that does not overlap the words already on screen or
        /// in the world. If no slot is clear it returns an invalid hit, so the caller can
        /// make room instead of drawing two pieces of text over each other.
        /// </summary>
        public static SurfaceHitData NearPlayer(ScanView cam, string word, IWordMeasure measure,
            double baseWordHeight, double lineSpacing, int slot, string reason,
            IList<ScreenBox> avoid, IList<PlacedWordShape> avoidWords = null,
            IRayWorld world = null, ScreenBox previous = default(ScreenBox),
            double[] distancesOverride = null,
            double eyeBandMetres = PhrasePagePlacement.ReadableBandMetres,
            double maxElevationDegrees = 0.0,
            double airPullback = DefaultAirPullback)
        {
            // Always search the slots, even when nothing is up yet: slot 0 sits near the left
            // edge, so a long word at full width would be cut off there. The search checks
            // that the whole box fits in the view before it accepts a slot.
            // Try the full-size fallback first, then narrower panels that fit in the gaps
            // between words already up. Slots span the whole view. When the world is known,
            // a nearer air distance is tried too so a wall close ahead cannot hide the word.
            // When a previous piece is given, slots to its right are tried first, but any
            // clear slot still works when the right side is full.
            var shares = WidthShares;
            var distances = distancesOverride != null && distancesOverride.Length > 0
                ? distancesOverride
                : (world != null ? WorldDistances : SingleDistance);
            var hasPrevious = !previous.IsEmpty;
            // 1.81.0: with no previous word, the free air slot nearest the centre of the
            // view is tried first, then outward. With a previous word, right-of-previous
            // stays the first preference.
            var order = hasPrevious ? BuildRightOrder(previous) : CentreOrder;
            var start = ((slot % SlotCount) + SlotCount) % SlotCount;
            var prevX = hasPrevious ? (previous.X0 + previous.X1) * 0.5 : 0.0;
            var phases = hasPrevious ? 2 : 1;
            var text = string.IsNullOrEmpty(word) ? "?" : word;
            for (var phase = 0; phase < phases; phase++)
            {
                var rightOnly = hasPrevious && phase == 0;
                for (var d = 0; d < distances.Length; d++)
                {
                    var basePanel = BuildBase(cam, text, measure, baseWordHeight, lineSpacing,
                        distances[d]);
                    // 1.153.0: the 24 cell points and their screen centres depend on the
                    // distance only, so prepare them once per distance for every width share.
                    var geom = new AirPanel
                    {
                        Distance = basePanel.Distance,
                        Origin = basePanel.Origin,
                        Normal = basePanel.Normal,
                        LiftOffset = basePanel.LiftOffset,
                        ViewWidth = basePanel.ViewWidth,
                        ViewHeight = basePanel.ViewHeight
                    };
                    if (_panelPoints == null)
                    {
                        _panelPoints = new Vec3[SlotCount];
                        _panelSurfaces = new Vec3[SlotCount];
                        _panelScreenX = new double[SlotCount];
                        _panelScreenY = new double[SlotCount];
                        _panelScreenZ = new double[SlotCount];
                        _panelProjected = new bool[SlotCount];
                    }
                    for (var c = 0; c < SlotCount; c++)
                    {
                        Vec3 sp;
                        var pt = PanelPoint(cam, ref geom, c, out sp);
                        _panelPoints[c] = pt;
                        _panelSurfaces[c] = sp;
                        double sx, sy, sz;
                        _panelProjected[c] = cam.Project(pt, out sx, out sy, out sz) && sz > 0.01;
                        _panelScreenX[c] = sx;
                        _panelScreenY[c] = sy;
                        _panelScreenZ[c] = sz;
                    }
                    var panelPreviousWidth = -1.0;
                    for (var pass = 0; pass < shares.Length; pass++)
                    {
                        var panel = BuildPanelFromBase(text, measure, ref basePanel, shares[pass]);
                        var lastWidth = pass > 0 ? panelPreviousWidth : -1.0;
                        panelPreviousWidth = panel.Width;
                        if (pass > 0 && lastWidth >= 0.0 &&
                            Math.Abs(panel.Width - lastWidth) < 0.001)
                        {
                            continue;
                        }

                        // 1.153.0: the row layout depends only on this panel, so lay the
                        // letters out once per distance and width share, not once per cell.
                        _airPanelSlotsPrepared = measure != null && !string.IsNullOrEmpty(word);
                        _airPanelSlotsReady = true;
                        if (_airPanelSlotsPrepared)
                        {
                            var panelScaled = ScaledScratch(measure);
                            panelScaled.Set(measure, panel.CapHeight / Math.Max(0.001, baseWordHeight));
                            double panelEndX;
                            _airPanelSlotsReady = LetterRow.Place(word, 0.0, panel.Width, panelScaled,
                                panel.CapHeight, SlotScratch, out panelEndX) && SlotScratch.Count > 0;
                        }

                        for (var i = 0; i < SlotCount; i++)
                        {
                            var cellIndex = order[(start + i) % SlotCount];
                            if (hasPrevious)
                            {
                                var isRight = CellScreenX(cellIndex) > prevX + 0.015;
                                if (rightOnly && !isRight)
                                {
                                    continue;
                                }

                                if (!rightOnly && isRight)
                                {
                                    continue;
                                }
                            }

                            var point = _panelPoints[cellIndex];
                            var surfacePoint = _panelSurfaces[cellIndex];
                            var box = PanelBox(cam, ref panel, _panelScreenX[cellIndex],
                                _panelScreenY[cellIndex], _panelScreenZ[cellIndex],
                                _panelProjected[cellIndex]);
                            if (box.IsEmpty || !ScreenBox.Fits(box, 0.02))
                            {
                                continue;
                            }

                            if (avoid != null && BoxOverlaps(box, avoid))
                            {
                                continue;
                            }

                            var candidate = PanelHit(cam, ref panel, cellIndex, point, surfacePoint, reason);

                            // 1.98.0: an air panel also keeps the phrase centre inside the
                            // 1.5 m band around eye level. Tricks mode passes a wider band so
                            // far air words can spread across the view.
                            if (Math.Abs(candidate.Point.Y - cam.Position.Y) >
                                eyeBandMetres + 1e-6)
                            {
                                continue;
                            }

                            if (maxElevationDegrees > 0.0 &&
                                ElevationDegrees(cam, candidate.Point) > maxElevationDegrees + 1e-6)
                            {
                                continue;
                            }

                            if (avoidWords != null && avoidWords.Count > 0 &&
                                !SurfaceGuard.ClearOfWords(ShapeOf(candidate), avoidWords))
                            {
                                continue;
                            }

                            if (world != null && !AirClear(world, cam, candidate, word, measure, baseWordHeight, airPullback))
                            {
                                continue;
                            }

                            candidate.PickReason = PickReason(candidate, measure);
                            return candidate;
                        }
                    }
                }
            }

            return new SurfaceHitData
            {
                Name = "fallback near player",
                Fallback = true,
                FallbackReason = string.IsNullOrEmpty(reason) ? "no clear air spot" : reason,
                PickReason = "fallback near player: no clear air spot"
            };
        }

        /// <summary>1.146.0: angle in degrees between a point and the view axis in the
        /// vertical plane. Use this to keep Tricks air panels close to the flight view.</summary>
        public static double ElevationDegrees(ScanView cam, Vec3 point)
        {
            var to = point - cam.Position;
            var forward = Vec3.Dot(to, cam.Forward);
            if (forward <= 1e-6)
            {
                return 90.0;
            }

            var up = Math.Abs(Vec3.Dot(to, cam.Up));
            return Math.Atan2(up, forward) * 180.0 / Math.PI;
        }

        /// <summary>Slots ordered nearest the centre of the view first, then outward.</summary>
        private static int[] BuildCentreOrder()
        {
            var order = new int[SlotCount];
            for (var i = 0; i < SlotCount; i++)
            {
                order[i] = i;
            }

            for (var i = 1; i < SlotCount; i++)
            {
                var item = order[i];
                var key = CentrePreference(item);
                var j = i - 1;
                while (j >= 0 && CentrePreference(order[j]) > key)
                {
                    order[j + 1] = order[j];
                    j--;
                }

                order[j + 1] = item;
            }

            return order;
        }

        private static double CentrePreference(int cell)
        {
            var dx = CellScreenX(cell) - 0.5;
            var dy = (CellScreenY(cell) - 0.5) * 1.6;
            return dx * dx + dy * dy;
        }

        /// <summary>Slots ordered right of the previous piece first, then the rest.</summary>
        private static int[] BuildRightOrder(ScreenBox previous)
        {
            var order = _rightOrderScratch ?? (_rightOrderScratch = new int[SlotCount]);
            for (var i = 0; i < SlotCount; i++)
            {
                order[i] = i;
            }

            var prevX = (previous.X0 + previous.X1) * 0.5;
            var prevY = (previous.Y0 + previous.Y1) * 0.5;
            for (var i = 1; i < SlotCount; i++)
            {
                var item = order[i];
                var key = RightPreference(item, previous, prevX, prevY);
                var j = i - 1;
                while (j >= 0 && RightPreference(order[j], previous, prevX, prevY) < key)
                {
                    order[j + 1] = order[j];
                    j--;
                }

                order[j + 1] = item;
            }

            return order;
        }

        private static double RightPreference(int cell, ScreenBox previous, double prevX, double prevY)
        {
            var x = CellScreenX(cell);
            var y = CellScreenY(cell);
            var row = Math.Abs(y - prevY);
            if (x > prevX + 0.015)
            {
                var gap = Math.Max(0.0, x - previous.X1);
                var near = Math.Max(0.0, 1.0 - gap * 4.0);
                var sameRow = row <= Math.Max(0.10, previous.Height);
                return 2.0 + (sameRow ? 0.8 : 0.2) + near * 0.3;
            }

            return 1.0 - row * 0.5 - Math.Abs(x - prevX) * 0.5;
        }

        private static double CellScreenX(int cell)
        {
            var column = cell % SlotColumns;
            return 0.5 + (column - (SlotColumns - 1) * 0.5) * 0.07;
        }

        private static double CellScreenY(int cell)
        {
            var row = (cell / SlotColumns) % SlotRows;
            return 0.36 + row * 0.05;
        }

        /// <summary>Width of the drawn row, taking the larger of the text measure and the
        /// per-letter layout so the panel never clips either the letters or their spaces.</summary>
        private static double RowWidth(string text, IWordMeasure measure, double baseHeight,
            double cap, ScaledWordMeasure scaled)
        {
            if (measure == null || scaled == null)
            {
                return Math.Max(0.2, text.Length * cap * 0.5);
            }

            var factor = cap / baseHeight;
            scaled.Set(measure, factor);
            var measured = measure.Measure(text) * factor;
            var letters = LetterRow.Measure(text, scaled, cap);
            return Math.Max(measured, letters);
        }

        private static bool AirClear(IRayWorld world, ScanView cam, SurfaceHitData hit, string word,
            IWordMeasure measure, double baseHeight, double pullback)
        {
            var r = hit.Right * (hit.Width * 0.5);
            var u = hit.Up * (hit.Height * 0.5);
            for (var i = 0; i < 5; i++)
            {
                var target = i == 0 ? hit.Point : hit.Point + r * (i == 1 || i == 4 ? -1.0 : 1.0) +
                    u * (i <= 2 ? -1.0 : 1.0);
                var to = target - cam.Position;
                var length = to.Length;
                if (length <= 0.25)
                {
                    continue;
                }

                RayHit blocker;
                if (world.Cast(cam.Position, to * (1.0 / length), Math.Max(0.0, length - pullback),
                        out blocker))
                {
                    return false;
                }
            }

            if (measure == null || string.IsNullOrEmpty(word))
            {
                return true;
            }

            var slots = SlotScratch;
            if (_airPanelSlotsPrepared)
            {
                if (!_airPanelSlotsReady)
                {
                    return false;
                }
            }
            else
            {
                var scaled = ScaledScratch(measure);
                scaled.Set(measure, hit.CapHeight / Math.Max(0.001, baseHeight));
                double endX;
                if (!LetterRow.Place(word, 0.0, hit.Width, scaled, hit.CapHeight, slots, out endX) ||
                    slots.Count == 0)
                {
                    return false;
                }
            }

            return WordPlacement.LetterClearance(world, cam.Position, hit.SurfacePoint, hit.Normal,
                hit.Right, hit.Up, hit.Width, hit.Height, hit.CapHeight, slots, pullback) >= 0.9999;
        }

        private static ScreenBox HitBox(ScanView cam, SurfaceHitData hit)
        {
            var r = hit.Right * (hit.Width * 0.5);
            var u = hit.Up * (hit.Height * 0.5);
            var minX = double.MaxValue;
            var minY = double.MaxValue;
            var maxX = double.MinValue;
            var maxY = double.MinValue;
            for (var i = 0; i < 4; i++)
            {
                var sx = (i == 0 || i == 3) ? -1.0 : 1.0;
                var sy = i < 2 ? -1.0 : 1.0;
                var point = hit.Point + r * sx + u * sy;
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

        private static PlacedWordShape ShapeOf(SurfaceHitData hit)
        {
            // 1.153.0: one reusable shape for the clearance test; this is called for
            // many candidate cells during one fallback search and is only read.
            var shape = _shapeScratch ?? (_shapeScratch = new PlacedWordShape());
            shape.ColliderId = hit.ColliderId;
            shape.Centre = hit.Point;
            shape.Right = hit.Right;
            shape.Up = hit.Up;
            shape.Normal = hit.Normal;
            shape.Width = hit.Width;
            shape.Height = hit.Height;
            return shape;
        }

        private static bool BoxOverlaps(ScreenBox box, IList<ScreenBox> avoid)
        {
            for (var i = 0; i < avoid.Count; i++)
            {
                if (ScreenBox.Overlaps(box, avoid[i], 0.02))
                {
                    return true;
                }
            }

            return false;
        }
    }
}
