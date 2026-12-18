using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using LiftoffLyrics.Core;

namespace LiftoffLyrics.Sim
{
    /// <summary>One block of words as it stands in the level, in the flight test.</summary>
    internal sealed class SimPiece
    {
        public int Line;
        public int Surface;
        public string Kind = "wall";
        public int FirstWord;
        public int WordCount;
        public int Rows;
        public int Revealed;
        public int ShownChars;
        public string Text = string.Empty;
        public double Width;
        public double FullWidth;
        public double FullHeight;
        public double RowHeight;
        public double CapHeight;
        public double Height;
        public double ShowAt;
        public double SongShowAt;
        public double HideAt;
        public PatchTiming Timing;
        public Vec3 Point;
        public Vec3 Right;
        public Vec3 Up;
        public Vec3 Normal;
        public PhrasePlan Phrase;
        public string[] CueKeys = new string[0];
        public long[] WordKeys = new long[0];
        public int CuesCounted;
        public int MeasuredRevealed = -1;
        public bool GeometryChecked;
    }

    /// <summary>
    /// A block of words on a wall, as the flight test sees it. Every number is read back from the
    /// stand-in level: is it on the surface, is it in the view, does it share the screen with
    /// another block, and is a letter big enough to read at that distance?
    /// </summary>
    internal sealed class Stats
    {
        public string Level = string.Empty;
        public int Pieces;
        public int Frames;
        public int MaxLive;
        public int OnSurfaceFail;
        public int FacingFail;
        public int CutFail;
        public int SmallFail;
        public int OverlapPairs;
        public int DuplicateWords;
        public int DuplicateCue;
        public int Retries;
        public readonly HashSet<string> SeenCues = new HashSet<string>();

        /// <summary>Count a cue once. A cue counted a second time is a real duplicate.</summary>
        public bool CountCue(string key)
        {
            if (key != null && !SeenCues.Add(key))
            {
                DuplicateCue++;
                return false;
            }

            CuesShown++;
            return true;
        }
        public int EarlyNotes;
        public int LateNotes;
        public int VetoCalls;
        public int VetoEdge;
        public int VetoEmpty;
        public int VetoOverlap;
        public int SkippedRays;
        public int EmptyQueue;
        public int HitsNoAdd;
        public int ScansRun;
        public double MinPixels = double.MaxValue;
        public string MinPixelsWhere = string.Empty;
        public double WorstDelay = double.MaxValue;
        public double LatestDelay = double.MinValue;
        public double SumDelay;
        public int Delays;
        public int EarlyCues;
        public int LateCues;
        public int CuesShown;
        public int CuesTotal;
        public int Scans;
        public int ScansWithSurface;
        public int Rays;
        public int LateScanFrames;
        public readonly List<string> Notes = new List<string>();
        public readonly Dictionary<string, int> Reasons = new Dictionary<string, int>();

        public void Bump(string reason)
        {
            int count;
            Reasons.TryGetValue(reason, out count);
            Reasons[reason] = count + 1;
        }

        public string ReasonLine()
        {
            var parts = new List<string>();
            foreach (var pair in Reasons)
            {
                parts.Add(pair.Key + " " + pair.Value);
            }

            parts.Sort();
            return string.Join(", ", parts.ToArray());
        }

        public double MeanDelay
        {
            get { return Delays == 0 ? 0.0 : SumDelay / Delays; }
        }

        public void Note(string text)
        {
            if (Notes.Count < 12)
            {
                Notes.Add(text);
            }
        }

        public void RecordDelay(double delay, double now)
        {
            Delays++;
            SumDelay += delay;
            if (delay < WorstDelay)
            {
                WorstDelay = delay;
            }

            if (delay > LatestDelay)
            {
                LatestDelay = delay;
            }

            if (delay < -0.05)
            {
                EarlyCues++;
                if (EarlyCues <= 3)
                {
                    Note("cue shown " + delay.ToString("0.00") + " s early at " + now.ToString("0.0") + " s");
                }
            }

            if (delay > 0.75)
            {
                LateCues++;
            }
        }
    }

    /// <summary>
    /// The painter's decisions, without Unity: fill the queue at a line change, scan every
    /// 0.15 s, fit the words to the surface, take each cue once, fill one wall, and fade a block
    /// out after its line. It calls the same Core code the plugin calls, including
    /// <see cref="SurfaceSearch"/>.
    /// </summary>
    internal sealed class SimPainter
    {
        // The stand-in levels keep the small 1.28 wall so the fixed path stays readable;
        // the shipped default of 14 / 1.2 s is covered by the unit and E2E runs.
        public const int MaxSurfaces = 8;
        private const int MaxPaintPerScan = 2;
        private const double Hold = 2.5;
        private const double Fade = 0.8;
        private const double FadeIn = 0.25;
        private const double ScanSeconds = 0.15;
        private const int Lookahead = 2;

        private readonly SurfaceSearch _search;
        private readonly ScanSettings _scan;
        private readonly PlacementRules _rules;
        private readonly IWordMeasure _measure = new FixedWidthMeasure(0.115, 0.055);
        private readonly CueRules _cues = PieceRules.Cues();
        private readonly DwellRules _dwellRules = DwellRules.Defaults();
        private readonly ArrivalMeter _arrivals = new ArrivalMeter(4.0);
        private readonly List<SimPiece> _pieces = new List<SimPiece>(MaxSurfaces);
        private readonly List<Vec3> _taken = new List<Vec3>(MaxSurfaces);
        private readonly List<ScreenBox> _boxes = new List<ScreenBox>(MaxSurfaces);
        private readonly List<SurfaceHitData> _hits = new List<SurfaceHitData>(4);
        private readonly PlacedCues _placed = new PlacedCues();
        private Pose _boxPose;
        private double _nextScan;
        private double _lastRepaint;
        private double _lastPaintAt;

        /// <summary>Print the painter's state every frame, for one level.</summary>
        public bool Trace;
        internal int _vetoEdge;
        internal int _vetoEmpty;
        internal int _vetoOverlap;
        internal int _vetoCalls;

        public int VetoCalls
        {
            get { return _vetoCalls; }
        }

        internal int _skippedRays;

        public int SkippedRays
        {
            get { return _skippedRays; }
        }

        public int VetoEdge
        {
            get { return _vetoEdge; }
        }

        public int VetoEmpty
        {
            get { return _vetoEmpty; }
        }

        public int VetoOverlap
        {
            get { return _vetoOverlap; }
        }
        private double _dwell;
        private int _placedLine = -1;
        private int _pageSurface;
        private LinePlacement _last;

        public SimPainter(ScanSettings scan)
        {
            _scan = scan;
            _search = new SurfaceSearch(scan);
            _rules = PlacementRules.ForPreset(Presets.Default, scan.MinDistance, scan.MaxDistance, scan.RowHeight);
        }

        public double WordHeight
        {
            get { return _scan.WordHeight > 0.0 ? _scan.WordHeight : Presets.Default.WordHeight; }
        }

        public List<SimPiece> Pieces
        {
            get { return _pieces; }
        }

        public double DwellSeconds
        {
            get { return _dwell; }
        }

        public void Update(double now, double songTime, WordQueue queue, LyricTrack track, int lineIndex, Pose pose,
            World world, Stats stats)
        {
            Age(now, songTime);
            if (track == null || lineIndex < 0 || lineIndex >= track.Count || queue == null)
            {
                return;
            }

            if (lineIndex != _placedLine)
            {
                _placedLine = lineIndex;
                _last = new LinePlacement();
                _pageSurface = 0;
                queue.SkipTo(lineIndex);
                if (queue.Remaining == 0)
                {
                    queue.Reset(track.BuildWindow(lineIndex, Lookahead));
                }
                _lastRepaint = now;
            }

            var line = track.Lines[lineIndex];
            var lineRemaining = line.End - songTime;
            if (lineRemaining < -(Hold + Fade))
            {
                return;
            }

            if (Trace)
            {
                Console.WriteLine("      t=" + now.ToString("0.00", Inv) + " line " + lineIndex + " placedLine " +
                                  _placedLine + " left " + queue.Remaining + " next " + _nextScan.ToString("0.00", Inv) +
                                  " paintAt " + _lastPaintAt.ToString("0.00", Inv) + " pieces " + _pieces.Count);
            }

            if (queue.Remaining <= 0 || now < _nextScan)
            {
                Pressure(now);
                return;
            }

            _nextScan = now + ScanSeconds;
            Pressure(now);
            MakeRoom(now, lineIndex);
            MakeRoomForLine(now, lineIndex);

            if (_pieces.Count >= MaxSurfaces)
            {
                return;
            }

            _taken.Clear();
            for (var i = 0; i < _pieces.Count; i++)
            {
                _taken.Add(_pieces[i].Point);
            }

            CollectBoxes(pose);
            _search.Collect(pose.View(), world, _taken, _last, _rules, lineIndex, MaxPaintPerScan, now, _hits,
                hit => CanUse(hit, pose, queue));
            stats.Scans++;
            stats.ScansRun++;
            stats.Rays += _search.LastRays;
            if (_search.Accepted)
            {
                stats.ScansWithSurface++;
            }
            else if (_search.LastRays > 0 && _search.LastHits > 0)
            {
                stats.LateScanFrames++;
            }

            var painted = 0;
            if (_hits.Count == 0)
            {
                stats.HitsNoAdd++;
            }

            for (var i = 0; i < _hits.Count && _pieces.Count < MaxSurfaces; i++)
            {
                var hit = _hits[i];
                var hitMeasure = MeasureFor(hit);
                var capacity = new SurfaceCapacity(hit.Width, hit.Height, hit.RowHeight, hit.Rows);
                ScreenBox box;
                var page = FitOnScreen(pose, hit, capacity, queue, hitMeasure, out capacity, out box);
                if (page == null)
                {
                    stats.Bump("page off the edge");
                    continue;
                }

                if (page.IsEmpty)
                {
                    break;
                }

                if (Conflicts(box))
                {
                    stats.Bump("page overlaps another");
                    continue;
                }

                var phrase = PhrasePlan.Build(queue.Window, page, track, _cues);
                if (phrase.IsEmpty)
                {
                    break;
                }

                var revealed = phrase.RevealedAt(songTime);
                if (revealed <= 0)
                {
                    var due = phrase.Cues.Count > 0 ? phrase.Cues.Times[0] : songTime;
                    if (due - songTime > 0.35)
                    {
                        break;
                    }

                    revealed = 0;
                }

                var wordKeys = PlacedCues.Keys(queue.Window, page.FirstWord, page.WordCount);
                if (!_placed.TryPlace(wordKeys))
                {
                    stats.Retries++;
                    stats.Bump("words already up");
                    if (Trace)
                    {
                        var tok = queue.Window[page.FirstWord];
                        Console.WriteLine("      HOLD page at " + now.ToString("0.00", Inv) + " window " +
                                          page.FirstWord + " = line " + tok.Line + " word " + tok.WordInLine +
                                          " count " + page.WordCount + " pieces " + _pieces.Count);
                        for (var q = 0; q < _pieces.Count; q++)
                        {
                            var pp = _pieces[q];
                            Console.WriteLine("        piece line " + pp.Line + " first " + pp.FirstWord + " words " +
                                              pp.WordCount + " holds " + _placed.Holds(tok.Line, tok.WordInLine, 1) +
                                              " shown " + pp.Revealed);
                        }
                    }

                    continue;
                }

                if (_pageSurface != 0 && hit.ColliderId != _pageSurface && PageAlive(_pageSurface))
                {
                    _placed.Forget(wordKeys);
                    stats.Bump("the page wall is still up");
                    continue;
                }

                page = queue.Take(capacity, hitMeasure);
                if (page.IsEmpty)
                {
                    _placed.Forget(wordKeys);
                    break;
                }

                var keys = new string[page.WordCount];

                for (var w = 0; w < keys.Length && page.FirstWord + w < queue.Window.Count; w++)
                {
                    var token = queue.Window[page.FirstWord + w];
                    keys[w] = token.Line + ":" + token.WordInLine;
                }

                var piece = Add(hit, page, phrase, keys, wordKeys, now, songTime);
                if (piece == null)
                {
                    _placed.Forget(wordKeys);
                    continue;
                }

                _pageSurface = hit.ColliderId;
                _taken.Add(piece.Point);
                _boxes.Add(Box(pose, piece.Point, piece.Right, piece.Up, Math.Max(0.05, piece.FullWidth) * 0.5,
                    Math.Max(0.05, piece.FullHeight) * 0.5));
                painted++;
                stats.Pieces++;
            }

            if (painted > 0)
            {
                _lastPaintAt = now;
            }
            else if (_pageSurface != 0 && now - _lastPaintAt > 1.0)
            {
                _pageSurface = 0;
            }

            if (painted == 0)
            {
                stats.Bump("scan: " + _search.LastReason);
            }

            if (painted == 0 && _search.LastRays > 0 && stats.Notes.Count < 12 && _search.LastHits == 0)
            {
                stats.Note("no ray hit a surface at " + now.ToString("0.0") + " s (" + _search.CountLine + ")");
            }
        }

        /// <summary>Call once a frame, before the scan: the block a new one must not cover.</summary>
        public void Sample(double now, double songTime, Pose pose, Stats stats)
        {
            _songTime = songTime;
            stats.Frames++;
            if (_pieces.Count > stats.MaxLive)
            {
                stats.MaxLive = _pieces.Count;
            }

            var seen = new Dictionary<string, int>();
            for (var i = 0; i < _pieces.Count; i++)
            {
                var piece = _pieces[i];
                if (piece.Revealed <= 0)
                {
                    continue;
                }

                double at;
                var inView = InView(pose, piece, out at);
                if (!inView)
                {
                    continue;
                }

                if (!piece.GeometryChecked)
                {
                    piece.GeometryChecked = true;
                    CheckGeometry(piece, pose, stats);
                }

                if (piece.MeasuredRevealed != piece.Revealed)
                {
                    CountCues(piece, stats);
                }

                for (var k = 0; k < piece.Revealed && k < piece.CueKeys.Length; k++)
                {
                    var key = piece.CueKeys[k];
                    int holder;
                    if (seen.TryGetValue(key, out holder))
                    {
                        stats.DuplicateWords++;
                    }
                    else
                    {
                        seen[key] = i;
                    }
                }
            }

            for (var a = 0; a < _pieces.Count; a++)
            {
                double depthA;
                if (_pieces[a].Revealed <= 0 || !InView(pose, _pieces[a], out depthA))
                {
                    continue;
                }

                var boxA = ScreenBoxFor(pose, _pieces[a]);
                for (var b = a + 1; b < _pieces.Count; b++)
                {
                    double depthB;
                    if (_pieces[b].Revealed <= 0 || !InView(pose, _pieces[b], out depthB))
                    {
                        continue;
                    }

                    // Two blocks at very different depths hide each other: that is the world,
                    // not clutter. Blocks at about one depth fight for the same part of the eye.
                    if (depthB > depthA * 1.25 || depthA > depthB * 1.25)
                    {
                        continue;
                    }

                    if (ScreenBox.Overlaps(boxA, ScreenBoxFor(pose, _pieces[b]), 0.0))
                    {
                        stats.OverlapPairs++;
                    }
                }
            }
        }

        private static bool InView(Pose pose, SimPiece piece, out double distance)
        {
            double x;
            double y;
            var view = pose.View();
            if (!view.Project(piece.Point, out x, out y, out distance))
            {
                return false;
            }

            return x >= 0.0 && x <= 1.0 && y >= 0.0 && y <= 1.0;
        }

        private void CountCues(SimPiece piece, Stats stats)
        {
            piece.MeasuredRevealed = piece.Revealed;

            // New cues just landed: how late is each one, in song time?
            while (piece.CuesCounted < piece.Phrase.Cues.Count &&
                   piece.Phrase.Cues.Bounds[piece.CuesCounted] <= piece.Revealed)
            {
                var due = piece.Phrase.Cues.Times[piece.CuesCounted];
                var delay = _songTime - due;
                var bound = piece.Phrase.Cues.Bounds[piece.CuesCounted];
                var cueKey = bound > 0 && bound <= piece.CueKeys.Length ? piece.CueKeys[bound - 1] : null;
                var first = stats.CountCue(cueKey);
                if (first)
                {
                    stats.RecordDelay(delay, _songTime);
                }

                if (delay > 0.75 && stats.LateNotes < 8)
                {
                    stats.LateNotes++;
                    if (Trace)
                    {
                        Console.WriteLine("      LATE cue " + piece.CuesCounted + " line " + piece.Line +
                                      " firstWord " + piece.FirstWord + " shown " + piece.Revealed +
                                      " due " + due.ToString("0.00", Inv) + " now " +
                                      _songTime.ToString("0.00", Inv) + " phrase lines " + piece.Phrase.FirstLine +
                                          "-" + piece.Phrase.LastLine);
                    }
                }

                if (delay < -0.5 && stats.EarlyNotes < 6)
                {
                    stats.EarlyNotes++;
                    var times = new StringBuilder();
                    for (var i = 0; i < piece.Phrase.Cues.Count && i < 4; i++)
                    {
                        times.Append(piece.Phrase.Cues.Times[i].ToString("0.00", Inv)).Append(' ');
                    }

                    if (Trace)
                    {
                        Console.WriteLine("      DEBUG cue " + piece.CuesCounted + " of line " + piece.Line +
                                          " firstWord " + piece.FirstWord + " revealed " + piece.Revealed +
                                          " due " + due.ToString("0.00", Inv) + " now " +
                                          _songTime.ToString("0.00", Inv) + " times " + times);
                    }
                }

                piece.CuesCounted++;
            }
        }

        /// <summary>The words at this surface's own size: the fitter and the painter agree.</summary>
        private IWordMeasure MeasureFor(SurfaceHitData hit)
        {
            return MeasureFor(hit.CapHeight);
        }

        private IWordMeasure MeasureFor(double capHeight)
        {
            var wordHeight = WordHeight;
            if (wordHeight <= 0.0001 || capHeight <= 0.0)
            {
                return _measure;
            }

            return new ScaledWordMeasure(_measure, capHeight / wordHeight);
        }

        /// <summary>Letter-by-letter write step. Normal quality is 0.12 s.</summary>
        private const double WriteSeconds = WordHighlight.LetterSeconds;

        private static readonly CultureInfo Inv = CultureInfo.InvariantCulture;

        private void CheckGeometry(SimPiece piece, Pose pose, Stats stats)
        {
            // An open-air piece has no surface to stand on: check it stands upright and faces
            // the camera instead of casting back to a wall.
            if (string.Equals(piece.Kind, "air", StringComparison.Ordinal))
            {
                var toAirEye = pose.Position - piece.Point;
                var flatToEye = ReferencePlacement.Flat(toAirEye);
                var airFacing = Vec3.Dot(piece.Right, pose.Right);
                if (Math.Abs(piece.Up.Y - 1.0) > 0.05 || flatToEye.Length < 0.5 || airFacing < 0.2)
                {
                    stats.FacingFail++;
                    stats.Note("open-air block not upright or facing camera, line " + piece.Line);
                }
            }
            else
            {
            // The block stands on the surface the ray hit.
            var from = piece.Point + piece.Normal * 0.55;
            RayHit back;
            if (piece.Normal.Length < 0.5 || !_world.Cast(from, piece.Normal * -1.0, 1.1, out back))
            {
                stats.OnSurfaceFail++;
                stats.Note("block off its surface at " + piece.Line);
            }
            else if (Math.Abs(back.Distance - 0.55) > 0.08 || back.Id != piece.Surface)
            {
                stats.OnSurfaceFail++;
                stats.Note("block " + Math.Abs(back.Distance - 0.55).ToString("0.000") +
                           " m off its surface, line " + piece.Line);
            }

            var toEye = pose.Position - piece.Point;
            var facing = Vec3.Dot(piece.Normal, Vec3.Normalize(toEye));
            if (facing < 0.25)
            {
                stats.FacingFail++;
                stats.Note("block seen edge-on (" + facing.ToString("0.00") + "), line " + piece.Line);
            }
            }

            // Only the words that are up count: an empty part of the page cannot be unreadable.
            // The page fills from its first row down, so the words up sit at the top.
            var fullHeight = piece.RowHeight * Math.Max(1, piece.Rows);
            var showingRows = PhrasePlan.RowsOf(piece.Text);
            if (showingRows > Math.Max(1, piece.Rows))
            {
                showingRows = Math.Max(1, piece.Rows);
            }

            var shownHeight = piece.RowHeight * showingRows;
            var middle = piece.Point + piece.Up * ((fullHeight - shownHeight) * 0.5);
            var halfWidth = Math.Max(0.05, piece.Width) * 0.5;
            var halfHeight = Math.Max(0.05, shownHeight) * 0.5;
            var inside = true;
            var minZ = double.MaxValue;
            for (var corner = 0; corner < 4; corner++)
            {
                var offset = piece.Right * ((corner & 1) == 0 ? -halfWidth : halfWidth) +
                             piece.Up * ((corner & 2) == 0 ? -halfHeight : halfHeight);
                double x;
                double y;
                double z;
                if (!pose.View().Project(middle + offset, out x, out y, out z) ||
                    x < -0.03 || x > 1.03 || y < -0.03 || y > 1.03)
                {
                    inside = false;
                    var outX = Math.Max(-x, x - 1.0);
                    var outY = Math.Max(-y, y - 1.0);
                    stats.Note("cut edge x " + x.ToString("0.00") + " y " + y.ToString("0.00") + " by " +
                               Math.Max(outX, outY).ToString("0.000") + " line " + piece.Line + " age " +
                               (_songTime - piece.ShowAt).ToString("0.00") + " s rows " + showingRows);
                }

                minZ = Math.Min(minZ, z);
            }

            if (!inside)
            {
                stats.CutFail++;
                stats.Note("block cut by the edge of the view, line " + piece.Line);
            }

            if (minZ > 0.2)
            {
                var pixels = piece.CapHeight / (2.0 * minZ * pose.TanVertical) * 1080.0;
                if (pixels < stats.MinPixels)
                {
                    stats.MinPixels = pixels;
                    stats.MinPixelsWhere = "line " + piece.Line + " at " + minZ.ToString("0.0") + " m";
                }

                if (pixels < 18.0)
                {
                    stats.SmallFail++;
                    stats.Note("letters only " + pixels.ToString("0") + " px high at " + minZ.ToString("0.0") +
                               " m, line " + piece.Line);
                }
            }
        }

        private World _world;
        private double _songTime;

        /// <summary>Told which level the blocks stand in, before the run.</summary>
        public void Use(World world)
        {
            _world = world;
        }

        private SimPiece Add(SurfaceHitData hit, TextPage page, PhrasePlan phrase, string[] keys, long[] wordKeys,
            double now, double songTime)
        {
            var lastCue = phrase.Cues.Count > 0 ? phrase.Cues.Times[phrase.Cues.Count - 1] : songTime;
            var fadeEnd = Math.Max(lastCue + _dwellRules.MaxSeconds, phrase.EndTime + Hold);
            var fadeStart = Math.Max(songTime, fadeEnd - Fade);
            var timing = new PatchTiming
            {
                ShowAt = songTime,
                FadeStart = fadeStart,
                HideAt = Math.Max(fadeEnd, fadeStart + Fade)
            };
            // Nothing up yet is allowed: the wall stands ready and the first cue fills it.
            var revealed = phrase.RevealedAt(songTime);
            if (revealed < 0)
            {
                revealed = 0;
            }


            // The letters grow with the distance, and so does the measure the words are fitted with.
            var measure = MeasureFor(hit);
            var shown = phrase.ShownCharsAt(songTime, WriteSeconds);
            var text = phrase.TextAtChars(shown);
            var shownRows = PhrasePlan.RowsOf(text);
            var fullWidth = 0.0;
            for (var row = 0; row < page.RowWidths.Count; row++)
            {
                fullWidth = Math.Max(fullWidth, page.RowWidths[row]);
            }

            var piece = new SimPiece
            {
                Line = phrase.FirstLine,
                Surface = hit.ColliderId,
                Kind = hit.Kind ?? "wall",
                FirstWord = page.FirstWord,
                WordCount = page.WordCount,
                Rows = Math.Max(1, page.Rows.Count),
                Revealed = revealed,
                ShownChars = shown,
                Text = text,
                Width = PhrasePlan.WidthOf(text, measure),
                FullWidth = Math.Max(0.05, fullWidth),
                FullHeight = Math.Max(0.05, hit.RowHeight * Math.Max(1, page.Rows.Count)),
                RowHeight = hit.RowHeight,
                CapHeight = hit.CapHeight,
                Height = hit.RowHeight * shownRows,
                ShowAt = now,
                SongShowAt = songTime,
                HideAt = timing.HideAt,
                Timing = timing,
                Point = hit.Point,
                Right = hit.Right,
                Up = hit.Up,
                Normal = hit.Normal,
                Phrase = phrase,
                CueKeys = keys,
                WordKeys = wordKeys
            };
            if (piece.Width < 0.05)
            {
                piece.Width = measure.Measure(phrase.Words.Length > 0 ? phrase.Words[0] : "a");
            }

            if (Trace)
            {
                Console.WriteLine("      ADD line " + piece.Line + " first " + piece.FirstWord +
                                  " words " + piece.WordCount + " revealed " + piece.Revealed + " at " +
                                  now.ToString("0.00", Inv) + " surf " + piece.Surface);
            }

            _pieces.Add(piece);
            _arrivals.Add(now);

            _last = new LinePlacement
            {
                Valid = true,
                Line = phrase.FirstLine,
                Surface = hit.ColliderId,
                CentreX = hit.Point.X,
                CentreY = hit.Point.Y,
                CentreZ = hit.Point.Z,
                Width = hit.Width,
                Height = hit.Height,
                Along = hit.Along
            };

            return piece;
        }

        private void Age(double now, double songTime)
        {
            for (var i = _pieces.Count - 1; i >= 0; i--)
            {
                var piece = _pieces[i];
                var alpha = PatchTimingMath.Alpha(songTime, piece.Timing, Fade) *
                            PatchTimingMath.FadeIn(songTime, piece.SongShowAt, FadeIn);
                if (alpha > 0.002)
                {
                    continue;
                }

                _placed.Forget(piece.WordKeys);
                _pieces.RemoveAt(i);
                if (_pageSurface != 0 && !PageAlive(_pageSurface))
                {
                    _pageSurface = 0;
                }
            }

            // Cues land as the song moves: write the words that are due, left to right.
            var writeSeconds = WriteSeconds;
            for (var i = 0; i < _pieces.Count; i++)
            {
                var piece = _pieces[i];
                // A cue can land after the write has already reached its last letter.
                // Revealed must follow the song clock even when the shown character count
                // does not change, or the cue is never counted (and never lit).
                var revealed = piece.Phrase.RevealedAt(_songTime);
                if (piece.Revealed != revealed)
                {
                    piece.Revealed = revealed;
                }

                var shown = piece.Phrase.ShownCharsAt(_songTime, writeSeconds);
                if (shown == piece.ShownChars)
                {
                    continue;
                }

                var measure = MeasureFor(piece.CapHeight);
                var text = piece.Phrase.TextAtChars(shown);
                piece.ShownChars = shown;
                piece.Text = text;
                piece.Width = Math.Max(0.05, PhrasePlan.WidthOf(text, measure));
                piece.Rows = PhrasePlan.RowsOf(text);
                piece.Height = piece.RowHeight * piece.Rows;
            }
        }

        private void Pressure(double now)
        {
            _dwell = Dwell.EarlySeconds(_arrivals.Rate(now), MaxSurfaces - _pieces.Count, MaxSurfaces, _dwellRules);
        }

        private void MakeRoomForLine(double now, int lineIndex)
        {
            if (now - _lastPaintAt < 0.6)
            {
                return;
            }

            var least = Math.Min(_dwell, 1.2);
            var oldest = -1;
            var oldestShown = double.MaxValue;
            for (var i = 0; i < _pieces.Count; i++)
            {
                var piece = _pieces[i];
                if (piece.Line == lineIndex || now - piece.ShowAt < least)
                {
                    continue;
                }

                if (piece.ShowAt < oldestShown)
                {
                    oldestShown = piece.ShowAt;
                    oldest = i;
                }
            }

            if (oldest < 0)
            {
                return;
            }

            var gone = _pieces[oldest];
            _placed.Forget(gone.WordKeys);
            _pieces.RemoveAt(oldest);
        }

        private void MakeRoom(double now, int lineIndex)
        {
            if (_pieces.Count < MaxSurfaces)
            {
                return;
            }

            var shownAt = new double[_pieces.Count];
            var lines = new int[_pieces.Count];
            for (var i = 0; i < _pieces.Count; i++)
            {
                shownAt[i] = _pieces[i].ShowAt;
                lines[i] = _pieces[i].Line;
            }

            var oldest = PieceBoard.OldestToRetire(_pieces.Count, MaxSurfaces, now, shownAt, lines, lineIndex, _dwell);
            if (oldest < 0)
            {
                return;
            }

            var piece = _pieces[oldest];
            _placed.Forget(piece.WordKeys);
            _pieces.RemoveAt(oldest);
        }

        private bool PageAlive(int surface)
        {
            for (var i = 0; i < _pieces.Count; i++)
            {
                if (_pieces[i].Surface == surface)
                {
                    return true;
                }
            }

            return false;
        }

        private void RetireUnseen(Pose pose)
        {
            for (var i = _pieces.Count - 1; i >= 0; i--)
            {
                var to = _pieces[i].Point - pose.Position;
                if (to.SqrLength > 400.0 || Vec3.Dot(Vec3.Normalize(to), pose.Forward) < 0.45)
                {
                    var piece = _pieces[i];
                    _placed.Forget(piece.WordKeys);
                    _pieces.RemoveAt(i);
                }
            }
        }

        private bool AnyVisible(Pose pose)
        {
            for (var i = 0; i < _pieces.Count; i++)
            {
                var to = _pieces[i].Point - pose.Position;
                if (to.SqrLength > 400.0)
                {
                    continue;
                }

                if (to.SqrLength < 0.01)
                {
                    return true;
                }

                if (Vec3.Dot(Vec3.Normalize(to), pose.Forward) > 0.45)
                {
                    return true;
                }
            }

            return false;
        }

        private void CollectBoxes(Pose pose)
        {
            _boxPose = pose;
            _boxes.Clear();
            for (var i = 0; i < _pieces.Count; i++)
            {
                _boxes.Add(ScreenBoxFor(pose, _pieces[i]));
            }
        }

        private bool Conflicts(ScreenBox box)
        {
            for (var i = 0; i < _boxes.Count; i++)
            {
                if (ScreenBox.Overlaps(box, _boxes[i], 0.02))
                {
                    return true;
                }
            }

            return false;
        }

        private bool CanUse(SurfaceHitData hit, Pose pose, WordQueue queue)
        {
            _vetoCalls++;
            var capacity = new SurfaceCapacity(hit.Width, hit.Height, hit.RowHeight, hit.Rows);
            ScreenBox box;
            SurfaceCapacity used;
            var page = FitOnScreen(pose, hit, capacity, queue, MeasureFor(hit), out used, out box);
            if (page == null)
            {
                _vetoEdge++;
                return false;
            }

            if (page.IsEmpty)
            {
                _vetoEmpty++;
                return false;
            }

            if (Conflicts(box))
            {
                _vetoOverlap++;
                return false;
            }

            return true;
        }

        private TextPage FitOnScreen(Pose pose, SurfaceHitData hit, SurfaceCapacity capacity, WordQueue queue,
            IWordMeasure measure, out SurfaceCapacity used, out ScreenBox box)
        {
            var width = capacity.Width;
            var rowHeight = capacity.RowHeight;
            var rows = Math.Max(1, capacity.MaxRows);
            var scales = new[] { 1.0, 0.65, 0.40 };
            for (var attempt = 0; attempt < 5; attempt++)
            {
                var scale = scales[attempt < 3 ? attempt : attempt - 2];
                var rowCount = attempt < 3 ? rows : 1;
                if (attempt == 3 && rows == 1)
                {
                    continue;
                }

                var cap = new SurfaceCapacity(width * scale, rowHeight * rowCount, rowHeight, rowCount);
                var page = queue.Peek(cap, measure);
                if (page.IsEmpty)
                {
                    used = cap;
                    box = new ScreenBox();
                    return page;
                }

                var test = BoxFor(pose, hit, page);
                if (ScreenBox.Fits(test, 0.02) && !Conflicts(test))
                {
                    used = cap;
                    box = test;
                    return page;
                }
            }

            used = capacity;
            box = new ScreenBox();
            return null;
        }

        private ScreenBox BoxFor(Pose pose, SurfaceHitData hit, TextPage page)
        {
            var rows = Math.Max(1, page.Rows.Count);
            var width = 0.0;
            for (var r = 0; r < page.RowWidths.Count; r++)
            {
                width = Math.Max(width, page.RowWidths[r]);
            }

            return Box(pose, hit.Point, hit.Right, hit.Up, Math.Max(0.05, width) * 0.5,
                rows * hit.RowHeight * 0.5);
        }

        private static ScreenBox ScreenBoxFor(Pose pose, SimPiece piece)
        {
            var width = piece.FullWidth > 0.001 ? piece.FullWidth : piece.Width;
            var height = piece.FullHeight > 0.001 ? piece.FullHeight : piece.Height;
            return Box(pose, piece.Point, piece.Right, piece.Up, Math.Max(0.05, width) * 0.5,
                Math.Max(0.05, height) * 0.5);
        }

        private static ScreenBox Box(Pose pose, Vec3 point, Vec3 right, Vec3 up, double halfWidth,
            double halfHeight)
        {
            var view = pose.View();
            var box = new ScreenBox { X0 = double.MaxValue, Y0 = double.MaxValue, X1 = double.MinValue, Y1 = double.MinValue };
            for (var corner = 0; corner < 4; corner++)
            {
                var offset = right * ((corner & 1) == 0 ? -halfWidth : halfWidth) +
                             up * ((corner & 2) == 0 ? -halfHeight : halfHeight);
                double x;
                double y;
                double z;
                if (!view.Project(point + offset, out x, out y, out z))
                {
                    return new ScreenBox();
                }

                box.X0 = Math.Min(box.X0, x);
                box.X1 = Math.Max(box.X1, x);
                box.Y0 = Math.Min(box.Y0, y);
                box.Y1 = Math.Max(box.Y1, y);
            }

            return box;
        }
    }
}
