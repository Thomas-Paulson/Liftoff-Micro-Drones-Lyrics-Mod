using System;
using System.Collections.Generic;
using System.Globalization;

namespace LiftoffLyrics.Core
{
    /// <summary>What the pilot was doing, told from the rates and the view.</summary>
    public enum MoveKind
    {
        LevelFlight = 0,
        Climb = 1,
        Dive = 2,
        Turn = 3,
        Roll = 4,
        SplitS = 5,
        PowerLoop = 6,
        YawSpin = 7,
        Other = 8
    }

    public static class MoveKinds
    {
        public const int Count = 9;

        public static string Label(MoveKind move)
        {
            switch (move)
            {
                case MoveKind.LevelFlight: return "level flight";
                case MoveKind.Climb: return "climb";
                case MoveKind.Dive: return "dive";
                case MoveKind.Turn: return "turn";
                case MoveKind.Roll: return "roll";
                case MoveKind.SplitS: return "split-S";
                case MoveKind.PowerLoop: return "power loop";
                case MoveKind.YawSpin: return "yaw spin";
                default: return "other";
            }
        }

        public static string Name(MoveKind move)
        {
            switch (move)
            {
                case MoveKind.LevelFlight: return "level";
                case MoveKind.Climb: return "climb";
                case MoveKind.Dive: return "dive";
                case MoveKind.Turn: return "turn";
                case MoveKind.Roll: return "roll";
                case MoveKind.SplitS: return "split-s";
                case MoveKind.PowerLoop: return "power-loop";
                case MoveKind.YawSpin: return "yaw-spin";
                default: return "other";
            }
        }

        public static bool TryParse(string name, out MoveKind move)
        {
            move = MoveKind.Other;
            if (string.IsNullOrEmpty(name))
            {
                return false;
            }

            switch (name.Trim().ToLowerInvariant())
            {
                case "level": move = MoveKind.LevelFlight; return true;
                case "climb": move = MoveKind.Climb; return true;
                case "dive": move = MoveKind.Dive; return true;
                case "turn": move = MoveKind.Turn; return true;
                case "roll": move = MoveKind.Roll; return true;
                case "split-s": move = MoveKind.SplitS; return true;
                case "power-loop": move = MoveKind.PowerLoop; return true;
                case "yaw-spin": move = MoveKind.YawSpin; return true;
                case "other": move = MoveKind.Other; return true;
                default: return false;
            }
        }
    }

    /// <summary>The small set of numbers the counter model uses. No learning, only counts.</summary>
    public sealed class PredictionRules
    {
        public double CellSize = 2.0;
        public int MinVisits = 3;
        public double Confidence = 0.60;
        public int LookaheadCells = 2;
        public double MinLineQuality = 0.55;
        public double SampleSeconds = 0.5;
        public bool Enabled = true;
    }

    /// <summary>One half-second record of the flight.</summary>
    public struct FlightRecord
    {
        public double Time;
        public Vec3 Position;
        public Vec3 Forward;
        public double Speed;
        public double TurnRate;
        public double PitchRate;
        public double RollRate;
        public MoveKind Move;

        public string LogLine()
        {
            var inv = CultureInfo.InvariantCulture;
            return "Flight: t=" + Time.ToString("0.0", inv) +
                   " pos=(" + Position.X.ToString("0.00", inv) + ", " +
                   Position.Y.ToString("0.00", inv) + ", " +
                   Position.Z.ToString("0.00", inv) + ")" +
                   " dir=" + Facing8.Name(Facing8.Index(Forward)) +
                   " facing=(" + Forward.X.ToString("0.00", inv) + ", " +
                   Forward.Y.ToString("0.00", inv) + ", " +
                   Forward.Z.ToString("0.00", inv) + ")" +
                   " speed=" + Speed.ToString("0.00", inv) + " m/s" +
                   " turn=" + TurnRate.ToString("0.0", inv) + " deg/s" +
                   " move=" + MoveKinds.Label(Move);
        }
    }

    /// <summary>The eight horizontal facing buckets, starting at north (+Z) and going clockwise.</summary>
    public static class Facing8
    {
        private static readonly string[] Names = { "N", "NE", "E", "SE", "S", "SW", "W", "NW" };

        public static int Index(Vec3 forward)
        {
            var yaw = Math.Atan2(forward.X, forward.Z) * 180.0 / Math.PI;
            var bucket = (int)Math.Floor((yaw + 22.5) / 45.0);
            bucket %= 8;
            if (bucket < 0)
            {
                bucket += 8;
            }

            return bucket;
        }

        public static string Name(int index)
        {
            index %= 8;
            if (index < 0)
            {
                index += 8;
            }

            return Names[index];
        }
    }

    /// <summary>One 2 m map cell, plus the facing bucket.</summary>
    public struct CellKey : IEquatable<CellKey>
    {
        public int X;
        public int Y;
        public int Z;
        public int Dir;

        public static CellKey At(Vec3 position, Vec3 forward, double cellSize)
        {
            var size = cellSize > 0.1 ? cellSize : 2.0;
            return new CellKey
            {
                X = (int)Math.Floor(position.X / size),
                Y = (int)Math.Floor(position.Y / size),
                Z = (int)Math.Floor(position.Z / size),
                Dir = Facing8.Index(forward)
            };
        }

        public bool Equals(CellKey other)
        {
            return X == other.X && Y == other.Y && Z == other.Z && Dir == other.Dir;
        }

        public override bool Equals(object obj)
        {
            return obj is CellKey && Equals((CellKey)obj);
        }

        public override int GetHashCode()
        {
            unchecked
            {
                var hash = X;
                hash = hash * 397 ^ Y;
                hash = hash * 397 ^ Z;
                hash = hash * 397 ^ Dir;
                return hash;
            }
        }

        public string CellText()
        {
            return "(" + X.ToString(CultureInfo.InvariantCulture) + ", " +
                   Y.ToString(CultureInfo.InvariantCulture) + ", " +
                   Z.ToString(CultureInfo.InvariantCulture) + ")";
        }
    }

    public static class MoveClassifier
    {
        public const double RollThreshold = 70.0;
        public const double YawSpinThreshold = 130.0;
        public const double LoopPitchThreshold = 90.0;
        public const double SplitRollThreshold = 90.0;
        public const double ClimbDiveY = 0.30;
        public const double TurnThreshold = 30.0;

        public static MoveKind Classify(Vec3 forward, double yawRate, double pitchRate, double rollRate,
            double speed)
        {
            var f = Vec3.Normalize(forward);
            var yaw = Math.Abs(yawRate);
            var pitch = Math.Abs(pitchRate);
            var roll = Math.Abs(rollRate);

            if (roll >= SplitRollThreshold && f.Y <= -0.25)
            {
                return MoveKind.SplitS;
            }

            if (pitch >= LoopPitchThreshold && f.Y >= 0.25)
            {
                return MoveKind.PowerLoop;
            }

            if (yaw >= YawSpinThreshold && roll < 90.0)
            {
                return MoveKind.YawSpin;
            }

            if (roll >= RollThreshold)
            {
                return MoveKind.Roll;
            }

            if (f.Y >= ClimbDiveY)
            {
                return MoveKind.Climb;
            }

            if (f.Y <= -ClimbDiveY)
            {
                return MoveKind.Dive;
            }

            if (yaw >= TurnThreshold)
            {
                return MoveKind.Turn;
            }

            if (pitch >= 60.0 || roll >= 45.0)
            {
                return MoveKind.Other;
            }

            return MoveKind.LevelFlight;
        }
    }

    /// <summary>Speed and rate numbers taken from two camera poses.</summary>
    public struct FlightRates
    {
        public double Speed;
        public double YawRate;
        public double PitchRate;
        public double RollRate;

        public static FlightRates Between(Vec3 previousPosition, Vec3 position, Vec3 previousForward,
            Vec3 previousUp, Vec3 forward, Vec3 up, double seconds)
        {
            var rates = new FlightRates();
            if (seconds <= 0.0001)
            {
                return rates;
            }

            rates.Speed = (position - previousPosition).Length / seconds;
            var f0 = Vec3.Normalize(previousForward);
            var f1 = Vec3.Normalize(forward);
            var u1 = Vec3.Normalize(up);
            var u0 = Vec3.Normalize(previousUp);
            var right = Vec3.Cross(u1, f1);
            if (right.SqrLength < 0.0001)
            {
                right = Vec3.Cross(u0, f0);
            }

            right = Vec3.Normalize(right);
            var delta = f1 - f0;
            var degrees = 180.0 / Math.PI;
            rates.YawRate = Vec3.Dot(delta, right) * degrees / seconds;
            rates.PitchRate = Vec3.Dot(delta, u1) * degrees / seconds;

            var prevUpPlane = Vec3.ProjectOnPlane(u0, f1);
            var currentUpPlane = Vec3.ProjectOnPlane(u1, f1);
            if (prevUpPlane.SqrLength > 0.0001 && currentUpPlane.SqrLength > 0.0001)
            {
                var a = Vec3.Normalize(prevUpPlane);
                var b = Vec3.Normalize(currentUpPlane);
                var sin = Vec3.Dot(Vec3.Cross(a, b), f1);
                var cos = Vec3.Dot(a, b);
                rates.RollRate = Math.Atan2(sin, cos) * degrees / seconds;
            }

            return rates;
        }
    }

    /// <summary>A place on a map where a line was placed well, for one cell and facing.</summary>
    public sealed class LineSpot
    {
        public string LineKey = string.Empty;
        public string Text = string.Empty;
        public string Kind = "wall";
        public string Name = string.Empty;
        public SurfaceType SurfaceType = SurfaceType.Wall;
        public int ColliderId;
        public Vec3 SurfacePoint;
        public Vec3 Point;
        public Vec3 Normal = new Vec3(0, 0, -1);
        public Vec3 Right = new Vec3(1, 0, 0);
        public Vec3 Up = new Vec3(0, 1, 0);
        public double CapHeight = 0.35;
        public double RowHeight = 0.4;
        public double LinePitch = 1.15;
        public double FreeWidth;
        public double FreeHeight;
        public double Width;
        public double Height;
        public int Count;
        public double QualitySum;

        public double Quality
        {
            get { return Count > 0 ? QualitySum / Count : 0.0; }
        }

        public LineSpot Clone()
        {
            return (LineSpot)MemberwiseClone();
        }
    }

    public sealed class CellStats
    {
        public int Visits;
        public readonly int[] Moves = new int[MoveKinds.Count];
        public readonly List<LineSpot> Spots = new List<LineSpot>(4);
    }

    /// <summary>The per-map counter model: visits, moves and good line spots for each cell and facing.</summary>
    public sealed class PredictionCache
    {
        public const int MaxCells = 20000;
        public const int MaxSpotsPerCell = 80;

        private readonly Dictionary<CellKey, CellStats> _cells = new Dictionary<CellKey, CellStats>();

        public int CellCount
        {
            get { return _cells.Count; }
        }

        public IEnumerable<KeyValuePair<CellKey, CellStats>> Cells
        {
            get { return _cells; }
        }

        public void Clear()
        {
            _cells.Clear();
        }

        /// <summary>1.156.38: independent copy for a background cache save.</summary>
        public PredictionCache Clone()
        {
            var copy = new PredictionCache();
            foreach (var pair in _cells)
            {
                var stats = pair.Value;
                if (stats == null)
                {
                    continue;
                }

                var clone = new CellStats();
                clone.Visits = stats.Visits;
                for (var m = 0; m < MoveKinds.Count && m < stats.Moves.Length; m++)
                {
                    clone.Moves[m] = stats.Moves[m];
                }

                for (var s = 0; s < stats.Spots.Count; s++)
                {
                    if (stats.Spots[s] != null)
                    {
                        clone.Spots.Add(stats.Spots[s].Clone());
                    }
                }

                copy._cells[pair.Key] = clone;
            }

            return copy;
        }

        public CellStats Get(CellKey key)
        {
            CellStats stats;
            return _cells.TryGetValue(key, out stats) ? stats : null;
        }

        public CellStats GetOrAdd(CellKey key)
        {
            CellStats stats;
            if (_cells.TryGetValue(key, out stats))
            {
                return stats;
            }

            if (_cells.Count >= MaxCells)
            {
                return null;
            }

            stats = new CellStats();
            _cells[key] = stats;
            return stats;
        }

        public void Put(CellKey key, int visits, int[] moves, List<LineSpot> spots)
        {
            if (_cells.Count >= MaxCells)
            {
                return;
            }

            var stats = new CellStats();
            stats.Visits = Math.Max(0, visits);
            if (moves != null)
            {
                for (var i = 0; i < MoveKinds.Count && i < moves.Length; i++)
                {
                    stats.Moves[i] = Math.Max(0, moves[i]);
                }
            }

            if (spots != null)
            {
                for (var i = 0; i < spots.Count && stats.Spots.Count < MaxSpotsPerCell; i++)
                {
                    if (spots[i] != null)
                    {
                        stats.Spots.Add(spots[i]);
                    }
                }
            }

            _cells[key] = stats;
        }

        public void AddVisit(CellKey key, MoveKind move)
        {
            var stats = GetOrAdd(key);
            if (stats == null)
            {
                return;
            }

            if (stats.Visits < 100000000)
            {
                stats.Visits++;
            }

            var index = (int)move;
            if (index >= 0 && index < stats.Moves.Length)
            {
                stats.Moves[index]++;
            }
        }

        public void AddLine(CellKey key, LineSpot spot, double quality)
        {
            if (spot == null || quality < 0.0)
            {
                return;
            }

            var stats = GetOrAdd(key);
            if (stats == null)
            {
                return;
            }

            LineSpot same = null;
            for (var i = 0; i < stats.Spots.Count; i++)
            {
                var existing = stats.Spots[i];
                if (string.Equals(existing.LineKey, spot.LineKey, StringComparison.Ordinal) &&
                    (existing.SurfacePoint - spot.SurfacePoint).Length < 0.35)
                {
                    same = existing;
                    break;
                }
            }

            if (same == null)
            {
                if (stats.Spots.Count >= MaxSpotsPerCell)
                {
                    // Drop the least used old spot rather than grow without limit.
                    var weakest = 0;
                    for (var i = 1; i < stats.Spots.Count; i++)
                    {
                        if (stats.Spots[i].Count < stats.Spots[weakest].Count)
                        {
                            weakest = i;
                        }
                    }

                    stats.Spots.RemoveAt(weakest);
                }

                var copy = spot.Clone();
                copy.Count = 1;
                copy.QualitySum = quality;
                stats.Spots.Add(copy);
                return;
            }

            if (same.Count < 1000000)
            {
                same.Count++;
            }

            same.QualitySum += quality;
            same.Text = spot.Text;
            same.Kind = spot.Kind;
            same.Name = spot.Name;
            same.SurfaceType = spot.SurfaceType;
            same.ColliderId = spot.ColliderId;
            same.SurfacePoint = spot.SurfacePoint;
            same.Point = spot.Point;
            same.Normal = spot.Normal;
            same.Right = spot.Right;
            same.Up = spot.Up;
            same.CapHeight = spot.CapHeight;
            same.RowHeight = spot.RowHeight;
            same.LinePitch = spot.LinePitch;
            same.FreeWidth = spot.FreeWidth;
            same.FreeHeight = spot.FreeHeight;
            same.Width = spot.Width;
            same.Height = spot.Height;
        }

        public LineSpot FindSpot(CellKey key, string lineKey, double minQuality)
        {
            var stats = Get(key);
            if (stats == null)
            {
                return null;
            }

            LineSpot best = null;
            var bestScore = -1.0;
            for (var i = 0; i < stats.Spots.Count; i++)
            {
                var spot = stats.Spots[i];
                if (!string.Equals(spot.LineKey, lineKey, StringComparison.Ordinal))
                {
                    continue;
                }

                if (spot.Count <= 0 || spot.Quality < minQuality)
                {
                    continue;
                }

                var score = spot.Count * spot.Quality;
                if (score > bestScore)
                {
                    bestScore = score;
                    best = spot;
                }
            }

            return best;
        }
    }

    /// <summary>What the model chose for one due line. The F9 box and F7 report read it.</summary>
    public sealed class PredictionDecision
    {
        public bool Enabled = true;
        public bool Confident;
        public bool Used;
        public bool HasSpot;
        public bool Validated;
        public CellKey Cell;
        public string Direction = "N";
        public int Visits;
        public int MoveHits;
        public int Lookahead;
        public double Confidence;
        public double Threshold = 0.60;
        public MoveKind Move = MoveKind.LevelFlight;
        public string LineKey = string.Empty;
        public string Why = string.Empty;
        public LineSpot Spot;

        public string[] Lines()
        {
            var inv = CultureInfo.InvariantCulture;
            var choice = !Enabled
                ? "off (predictive placement is off)"
                : (Confident ? (Used ? "predicted spot used" : "predicted spot selected") :
                    "normal per-letter placement");
            var lines = new List<string>(4);
            lines.Add("Model: " + choice);
            lines.Add("Model cell: " + Cell.CellText() + "  Direction: " + Direction +
                      "  Confidence: " + (Confidence * 100.0).ToString("0", inv) + "%" +
                      "  Visits: " + Visits.ToString(inv) +
                      "  Move: " + MoveKinds.Label(Move));
            lines.Add("Model why: " + (string.IsNullOrEmpty(Why) ? "no reason recorded" : Why));
            lines.Add("Model threshold: " + (Threshold * 100.0).ToString("0", inv) +
                      "%, visits at least " + (Visits >= 0 ? "3" : "3"));
            return lines.ToArray();
        }

        public string ReportText()
        {
            return string.Join("\n", Lines());
        }
    }

    /// <summary>
    /// Records the half-second flight samples, counts them into cells, records good line
    /// spots and predicts the next line spot from the cells ahead. Everything is counts in
    /// memory, so one sample or one prediction costs almost nothing.
    /// </summary>
    public sealed class PredictionEngine
    {
        public readonly PredictionRules Rules = new PredictionRules();
        public PredictionCache Cache = new PredictionCache();
        public PredictionDecision LastDecision = new PredictionDecision();

        public string SongKey = string.Empty;
        public string MapKey = string.Empty;
        public string FilePath = string.Empty;
        public string LoadNote = string.Empty;
        public string StorageFolder = string.Empty;
        public FlightRecord LastMotion;
        public bool Enabled = true;

        public Action<FlightRecord> FlightRecorded;
        public Action<string> LineSeen;
        public Action<string> LinePlaced;

        private bool _hasPose;
        private Vec3 _previousPosition;
        private Vec3 _previousForward = new Vec3(0, 0, 1);
        private Vec3 _previousUp = Vec3.Up;
        private double _previousTime;
        private double _lastRecordTime = double.NegativeInfinity;
        private bool _hasDecision;
        private string _decisionLineKey = string.Empty;

        public bool HasFlightRecord
        {
            get { return _hasPose; }
        }

        public void Configure(bool enabled, double confidence, string storageFolder)
        {
            Enabled = enabled;
            Rules.Enabled = enabled;
            Rules.Confidence = confidence < 0.05 ? 0.60 : (confidence > 1.0 ? 1.0 : confidence);
            StorageFolder = storageFolder ?? string.Empty;
        }

        /// <summary>Open the cache file for one song and one map. A missing or bad file starts empty.</summary>
        public void Open(string songKey, string mapKey)
        {
            SongKey = songKey ?? string.Empty;
            MapKey = mapKey ?? string.Empty;
            FilePath = PredictionStore.FilePath(StorageFolder, SongKey, MapKey);
            Cache = new PredictionCache();
            LoadNote = "cache empty";
            _hasDecision = false;
            _decisionLineKey = string.Empty;
            if (string.IsNullOrEmpty(StorageFolder))
            {
                return;
            }

            if (!Enabled)
            {
                LoadNote = "predictive placement off";
                return;
            }

            string note;
            Cache = PredictionStore.Load(FilePath, out note);
            LoadNote = note;
        }

        public bool Save()
        {
            if (!Enabled || string.IsNullOrEmpty(FilePath))
            {
                return false;
            }

            string error;
            var ok = PredictionStore.Save(FilePath, SongKey, MapKey, Cache, out error);
            if (!ok)
            {
                LoadNote = "save failed: " + error;
            }

            return ok;
        }

        /// <summary>1.156.38: snapshot the cache and save it on the background writer.</summary>
        public bool SaveBackground()
        {
            if (!Enabled || string.IsNullOrEmpty(FilePath))
            {
                return false;
            }

            PredictionStore.SaveBackground(FilePath, SongKey, MapKey, Cache.Clone());
            return true;
        }

        /// <summary>Read one camera pose. Records a flight sample every half second.</summary>
        public bool Sample(double now, Vec3 position, Vec3 forward, Vec3 up)
        {
            var f = Vec3.Normalize(forward);
            var u = Vec3.Normalize(up);
            if (f.SqrLength < 0.5)
            {
                f = new Vec3(0, 0, 1);
            }

            if (u.SqrLength < 0.5)
            {
                u = Vec3.Up;
            }

            var rates = _hasPose
                ? FlightRates.Between(_previousPosition, position, _previousForward, _previousUp, f, u,
                    now - _previousTime)
                : new FlightRates();
            var move = MoveClassifier.Classify(f, rates.YawRate, rates.PitchRate, rates.RollRate, rates.Speed);
            LastMotion = new FlightRecord
            {
                Time = now,
                Position = position,
                Forward = f,
                Speed = rates.Speed,
                TurnRate = rates.YawRate,
                PitchRate = rates.PitchRate,
                RollRate = rates.RollRate,
                Move = move
            };
            _previousPosition = position;
            _previousForward = f;
            _previousUp = u;
            _previousTime = now;
            _hasPose = true;

            if (!Enabled)
            {
                return false;
            }

            if (!double.IsInfinity(_lastRecordTime) && now - _lastRecordTime < Rules.SampleSeconds - 1e-6)
            {
                return false;
            }

            _lastRecordTime = now;
            var key = CellKey.At(position, f, Rules.CellSize);
            Cache.AddVisit(key, move);
            if (FlightRecorded != null)
            {
                try
                {
                    FlightRecorded(LastMotion);
                }
                catch (Exception)
                {
                    // A log callback must never stop the recording.
                }
            }

            return true;
        }

        public static string LineKeyOf(string text)
        {
            if (string.IsNullOrEmpty(text))
            {
                return string.Empty;
            }

            var clean = text.Trim().ToLowerInvariant();
            while (clean.IndexOf("  ", StringComparison.Ordinal) >= 0)
            {
                clean = clean.Replace("  ", " ");
            }

            return clean.Length > 120 ? clean.Substring(0, 120) : clean;
        }

        public void NoteLineSeen(string text)
        {
            if (LineSeen != null)
            {
                try
                {
                    LineSeen(text ?? string.Empty);
                }
                catch (Exception)
                {
                }
            }
        }

        /// <summary>Record a good placement for a line under the current camera cell and facing.</summary>
        public bool RecordLinePlaced(string text, SurfaceHitData hit, double quality)
        {
            if (!Enabled || hit.Fallback || quality < Rules.MinLineQuality || !_hasPose)
            {
                return false;
            }

            var key = CellKey.At(LastMotion.Position, LastMotion.Forward, Rules.CellSize);
            var spot = new LineSpot
            {
                LineKey = LineKeyOf(text),
                Text = text ?? string.Empty,
                Kind = string.IsNullOrEmpty(hit.Kind) ? "surface" : hit.Kind,
                Name = hit.Name ?? string.Empty,
                SurfaceType = hit.SurfaceType,
                ColliderId = hit.ColliderId,
                SurfacePoint = hit.SurfacePoint,
                Point = hit.Point,
                Normal = Vec3.Normalize(hit.Normal),
                Right = Vec3.Normalize(hit.Right),
                Up = Vec3.Normalize(hit.Up),
                CapHeight = Math.Max(0.02, hit.CapHeight),
                RowHeight = Math.Max(0.02, hit.RowHeight),
                LinePitch = hit.CapHeight > 0.01 ? Math.Max(1.0, hit.RowHeight / hit.CapHeight) : 1.15,
                FreeWidth = Math.Max(0.0, hit.FreeWidth),
                FreeHeight = Math.Max(0.0, hit.FreeHeight),
                Width = Math.Max(0.02, hit.Width),
                Height = Math.Max(0.02, hit.Height)
            };
            Cache.AddLine(key, spot, Math.Min(1.0, quality));
            if (LinePlaced != null)
            {
                try
                {
                    LinePlaced(spot.Text);
                }
                catch (Exception)
                {
                }
            }

            return true;
        }

        /// <summary>
        /// 1.161.15: the current camera cell and facing, for the next-line preview cache.
        /// </summary>
        public bool TryGetCurrentCell(out CellKey key)
        {
            key = default(CellKey);
            if (!_hasPose)
            {
                return false;
            }

            key = CellKey.At(LastMotion.Position, LastMotion.Forward, Rules.CellSize);
            return true;
        }

        /// <summary>
        /// 1.161.15: read the confident planned spot for a line without changing the
        /// last decision, counts, cache or log. The next-line preview calls this at a
        /// line or cell change only; a missing or low-confidence spot returns false so
        /// the preview shows nothing instead of a made-up spot.
        /// </summary>
        public bool TryPeekSpot(string lineText, out LineSpot spot)
        {
            spot = null;
            if (!Enabled || !_hasPose || string.IsNullOrEmpty(lineText) || Cache == null)
            {
                return false;
            }

            var lineKey = LineKeyOf(lineText);
            if (lineKey.Length == 0)
            {
                return false;
            }

            var position = LastMotion.Position;
            var forward = LastMotion.Forward;
            var flat = new Vec3(forward.X, 0.0, forward.Z);
            if (flat.SqrLength < 0.0001)
            {
                flat = new Vec3(0, 0, 1);
            }

            flat = Vec3.Normalize(flat);
            for (var step = 0; step <= Rules.LookaheadCells; step++)
            {
                var probe = position + flat * (Rules.CellSize * step);
                var key = CellKey.At(probe, forward, Rules.CellSize);
                var stats = Cache.Get(key);
                if (stats == null || stats.Visits < Rules.MinVisits || stats.Visits <= 0)
                {
                    continue;
                }

                var confidence = (double)stats.Moves[(int)LastMotion.Move] / stats.Visits;
                if (confidence + 1e-9 < Rules.Confidence)
                {
                    continue;
                }

                var found = Cache.FindSpot(key, lineKey, Rules.MinLineQuality);
                if (found != null)
                {
                    spot = found;
                    return true;
                }
            }

            return false;
        }

        /// <summary>Look ahead along the current path and pick the stored spot when confidence is high enough.</summary>
        public PredictionDecision Predict(string lineText)
        {
            var decision = new PredictionDecision();
            decision.Enabled = Enabled;
            decision.Threshold = Rules.Confidence;
            decision.Move = LastMotion.Move;
            decision.LineKey = LineKeyOf(lineText);

            if (!_hasPose)
            {
                decision.Direction = "N";
                decision.Cell = CellKey.At(Vec3.Zero, new Vec3(0, 0, 1), Rules.CellSize);
                decision.Why = "no camera pose yet";
                LastDecision = decision;
                _hasDecision = true;
                _decisionLineKey = decision.LineKey;
                return decision;
            }

            var position = LastMotion.Position;
            var forward = LastMotion.Forward;
            var flat = new Vec3(forward.X, 0.0, forward.Z);
            if (flat.SqrLength < 0.0001)
            {
                flat = new Vec3(0, 0, 1);
            }

            flat = Vec3.Normalize(flat);
            var direction = Facing8.Name(Facing8.Index(forward));
            decision.Direction = direction;

            PredictionDecision best = null;
            for (var step = 0; step <= Rules.LookaheadCells; step++)
            {
                var probe = position + flat * (Rules.CellSize * step);
                var key = CellKey.At(probe, forward, Rules.CellSize);
                var stats = Cache.Get(key);
                var candidate = new PredictionDecision
                {
                    Enabled = Enabled,
                    Threshold = Rules.Confidence,
                    Move = LastMotion.Move,
                    Cell = key,
                    Direction = direction,
                    Lookahead = step,
                    Visits = stats != null ? stats.Visits : 0,
                    MoveHits = stats != null ? stats.Moves[(int)LastMotion.Move] : 0,
                    Confidence = stats != null && stats.Visits > 0
                        ? (double)stats.Moves[(int)LastMotion.Move] / stats.Visits
                        : 0.0,
                    LineKey = decision.LineKey
                };

                var cellsText = key.CellText();
                var moveText = MoveKinds.Label(LastMotion.Move);
                if (stats == null || stats.Visits <= 0)
                {
                    candidate.Why = "no visits ahead at cell " + cellsText + " dir " + direction +
                                    " (lookahead " + step + ")";
                }
                else if (stats.Visits < Rules.MinVisits)
                {
                    candidate.Why = "low confidence: cell " + cellsText + " dir " + direction +
                                    " has " + stats.Visits + " visit(s), need " + Rules.MinVisits +
                                    "; move " + moveText + " " + candidate.MoveHits + "/" + stats.Visits +
                                    "=" + (candidate.Confidence * 100.0).ToString("0", CultureInfo.InvariantCulture) +
                                    "%";
                }
                else if (candidate.Confidence + 1e-9 < Rules.Confidence)
                {
                    candidate.Why = "low confidence: cell " + cellsText + " dir " + direction +
                                    " move " + moveText + " " + candidate.MoveHits + "/" + stats.Visits +
                                    "=" + (candidate.Confidence * 100.0).ToString("0", CultureInfo.InvariantCulture) +
                                    "% below " + (Rules.Confidence * 100.0).ToString("0", CultureInfo.InvariantCulture) + "%";
                }
                else
                {
                    var spot = Cache.FindSpot(key, decision.LineKey, Rules.MinLineQuality);
                    if (spot == null)
                    {
                        candidate.Why = "low confidence: cell " + cellsText + " dir " + direction +
                                        " move " + moveText + " " + candidate.MoveHits + "/" + stats.Visits +
                                        "=" + (candidate.Confidence * 100.0).ToString("0", CultureInfo.InvariantCulture) +
                                        "% but no good spot stored for this line";
                    }
                    else
                    {
                        candidate.Confident = true;
                        candidate.HasSpot = true;
                        candidate.Spot = spot;
                        candidate.Why = "cell " + cellsText + " dir " + direction + " visits " +
                                        stats.Visits + " move " + moveText + " " + candidate.MoveHits + "/" +
                                        stats.Visits + "=" +
                                        (candidate.Confidence * 100.0).ToString("0", CultureInfo.InvariantCulture) +
                                        "% spot quality " + spot.Quality.ToString("0.00", CultureInfo.InvariantCulture) +
                                        " count " + spot.Count + " lookahead " + step;
                        LastDecision = candidate;
                        _hasDecision = true;
                        _decisionLineKey = decision.LineKey;
                        return candidate;
                    }
                }

                if (best == null || candidate.Visits > best.Visits ||
                    (candidate.Visits == best.Visits && candidate.Confidence > best.Confidence))
                {
                    best = candidate;
                }
            }

            if (best == null)
            {
                best = decision;
            }

            LastDecision = best;
            _hasDecision = true;
            _decisionLineKey = decision.LineKey;
            return best;
        }

        public void MarkOutcome(bool used, string note)
        {
            if (!_hasDecision)
            {
                return;
            }

            LastDecision.Used = used && LastDecision.Confident;
            if (used)
            {
                LastDecision.Validated = true;
            }

            if (!string.IsNullOrEmpty(note))
            {
                LastDecision.Why = LastDecision.Why + "; " + note;
            }
        }

        public string DecisionText()
        {
            if (_hasDecision)
            {
                return LastDecision.ReportText();
            }

            var idle = new PredictionDecision
            {
                Enabled = Enabled,
                Threshold = Rules.Confidence,
                Why = Enabled ? "waiting for a lyric line" : "predictive placement is off"
            };
            return idle.ReportText();
        }

        public string[] DecisionLines()
        {
            if (_hasDecision)
            {
                return LastDecision.Lines();
            }

            var idle = new PredictionDecision
            {
                Enabled = Enabled,
                Threshold = Rules.Confidence,
                Why = Enabled ? "waiting for a lyric line" : "predictive placement is off"
            };
            return idle.Lines();
        }

        /// <summary>Drop the pose history when the map changes, so the next sample starts clean.</summary>
        public void ResetPose()
        {
            _hasPose = false;
            _previousTime = 0.0;
            _lastRecordTime = double.NegativeInfinity;
            LastMotion = new FlightRecord();
        }

        /// <summary>
        /// Forget the loaded song and map view completely. Called after saving on a song change,
        /// a map change or shutdown, so a cell or spot from the old map can never be used again.
        /// </summary>
        public void Forget()
        {
            ResetPose();
            Cache = new PredictionCache();
            SongKey = string.Empty;
            MapKey = string.Empty;
            FilePath = string.Empty;
            LoadNote = "cache cleared for song or map change";
            _hasDecision = false;
            _decisionLineKey = string.Empty;
            LastDecision = new PredictionDecision
            {
                Enabled = Enabled,
                Threshold = Rules.Confidence,
                Why = Enabled ? "waiting for a lyric line" : "predictive placement is off"
            };
        }
    }

    /// <summary>
    /// The ghost line state. It only says whether a faint prediction outline may draw;
    /// it never touches the placement counts, the boxes or the cache.
    /// </summary>
    public sealed class GhostLineState
    {
        public bool Active;
        public int LineIndex = -1;
        public string Text = string.Empty;
        public LineSpot Spot;

        public void Update(bool ghostOn, bool painterOn, bool lineShown, int lineIndex, string lineText,
            PredictionDecision decision)
        {
            if (!ghostOn || !painterOn)
            {
                Clear();
                return;
            }

            if (Active && lineIndex != LineIndex)
            {
                Clear();
            }

            if (lineShown)
            {
                Clear();
                return;
            }

            if (Active)
            {
                return;
            }

            if (decision == null || !decision.Enabled || !decision.Confident || !decision.HasSpot ||
                decision.Spot == null || lineIndex < 0 || string.IsNullOrEmpty(lineText))
            {
                return;
            }

            if (!string.Equals(decision.LineKey, PredictionEngine.LineKeyOf(lineText),
                    StringComparison.Ordinal))
            {
                return;
            }

            Active = true;
            LineIndex = lineIndex;
            Text = lineText;
            Spot = decision.Spot;
        }

        public void OnRealLine(int lineIndex, string text)
        {
            if (Active && (LineIndex == lineIndex ||
                           string.Equals(Text ?? string.Empty, text ?? string.Empty,
                               StringComparison.Ordinal)))
            {
                Clear();
            }
        }

        public void Clear()
        {
            Active = false;
            LineIndex = -1;
            Text = string.Empty;
            Spot = null;
        }
    }

    /// <summary>
    /// Turns a stored line spot into a real placement and validates it with the same
    /// per-letter rules as normal placement. A wrong or stale prediction is rejected here.
    /// </summary>
    public static class PredictionPlacement
    {
        public static WordCandidate Evaluate(IRayWorld world, ScanView cam, LineSpot spot, WordQuery query,
            PlacementRules rules)
        {
            var result = new WordCandidate { Reason = "no predicted spot" };
            if (world == null || spot == null || query == null || query.Measure == null ||
                string.IsNullOrEmpty(query.Word))
            {
                return result;
            }

            if (spot.Normal.SqrLength < 0.5 || spot.Right.SqrLength < 0.5 || spot.Up.SqrLength < 0.5)
            {
                result.Reason = "predicted frame invalid";
                return result;
            }

            var normal = Vec3.Normalize(spot.Normal);
            var right = Vec3.Normalize(spot.Right);
            var up = Vec3.Normalize(spot.Up);
            if (!SurfaceRules.FrameIsFlat(normal, right, up, normal * -1.0))
            {
                result.Reason = "predicted frame not flat";
                return result;
            }

            var toSurface = spot.SurfacePoint - cam.Position;
            var distance = toSurface.Length;
            if (distance < 0.1)
            {
                result.Reason = "predicted spot too close";
                return result;
            }

            RayHit probe;
            if (!world.Cast(cam.Position, toSurface * (1.0 / distance), distance + 2.5, out probe))
            {
                result.Reason = "predicted surface gone";
                return result;
            }

            var gap = (probe.Point - spot.SurfacePoint).Length;
            if (gap > 1.25 || Vec3.Dot(Vec3.Normalize(probe.Normal), normal) < 0.25)
            {
                result.Reason = "predicted surface moved";
                return result;
            }

            var type = spot.SurfaceType;
            if (!SurfaceRules.CanHoldWord(type))
            {
                type = SurfaceRules.Classify(normal, spot.Name, new Vec3(1, 1, 0.05), right, up, false);
            }

            if (type == SurfaceType.Floor && !SurfaceRules.FloorAllowed(cam.Forward))
            {
                result.Reason = "floor needs look down";
                return result;
            }

            var cap = LetterHeight.At(distance, query.BaseWordHeight > 0.0001
                ? query.BaseWordHeight
                : LetterHeight.Reference);
            var pitch = spot.LinePitch > 1.0 && spot.LinePitch < 4.0 ? spot.LinePitch : 1.15;
            var point = spot.SurfacePoint + normal * 0.02;
            var data = new SurfaceHitData
            {
                Name = string.IsNullOrEmpty(probe.Name) ? spot.Name : probe.Name,
                Kind = string.IsNullOrEmpty(spot.Kind) ? SurfaceRules.Label(type) : spot.Kind,
                SurfaceType = type,
                ColliderId = probe.Id != 0 ? probe.Id : spot.ColliderId,
                Point = point,
                SurfacePoint = spot.SurfacePoint,
                Normal = normal,
                Right = right,
                Up = up,
                Away = normal * -1.0,
                Distance = distance,
                Along = Vec3.Dot(spot.SurfacePoint - cam.Position, cam.Forward),
                Facing = Vec3.Dot(normal, Vec3.Normalize(cam.Position - spot.SurfacePoint)),
                Width = spot.Width,
                Height = spot.Height,
                Rows = 1,
                FreeWidth = spot.FreeWidth,
                FreeHeight = spot.FreeHeight,
                CapHeight = cap,
                RowHeight = cap * pitch,
                Clear = 1.0
            };

            var candidate = WordPlacement.Evaluate(world, cam, data, rules, query);
            if (!candidate.Valid)
            {
                if (candidate.Reason == "ok")
                {
                    candidate.Reason = "predicted spot rejected";
                }

                return candidate;
            }

            candidate.Reason = "predicted spot valid";
            return candidate;
        }
    }
}
