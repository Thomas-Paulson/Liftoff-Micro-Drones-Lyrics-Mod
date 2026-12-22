using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;

namespace LiftoffLyrics.Core
{
    /// <summary>
    /// Per-stage frame cost for the seven VR stages. Each stage keeps the last 600 frames
    /// and prints average, worst and p99. The whole mod has a 0.5 ms average budget and a
    /// 1.0 ms worst-case budget; a slow stage is named in the budget line.
    /// </summary>
    public sealed class StageCostProfiler
    {
        public const int StageCount = 7;
        public const int ScanSurfaces = 0;
        public const int ScoreLetters = 1;
        public const int PlaceWord = 2;
        public const int BuildMesh = 3;
        public const int Paint = 4;
        public const int Prediction = 5;
        public const int Overlay = 6;

        public const double FrameBudgetMs = 0.5;
        public const double WorstBudgetMs = 1.0;

        public static readonly string[] Names =
        {
            "scan surfaces",
            "score letters",
            "place a word",
            "build a mesh",
            "paint",
            "prediction",
            "overlay"
        };

        private readonly FrameCostMeter[] _stages = new FrameCostMeter[StageCount];
        private readonly FrameCostMeter _total;

        public StageCostProfiler()
            : this(FrameCostMeter.DefaultCapacity)
        {
        }

        public StageCostProfiler(int capacity)
        {
            if (capacity < 1)
            {
                capacity = 1;
            }

            for (var i = 0; i < StageCount; i++)
            {
                _stages[i] = new FrameCostMeter(capacity);
            }

            _total = new FrameCostMeter(capacity);
        }

        public int Capacity
        {
            get { return _total.Capacity; }
        }

        /// <summary>Name of a stage index, or "stage" for an unknown index.</summary>
        public static string Name(int stage)
        {
            return stage >= 0 && stage < StageCount ? Names[stage] : "stage";
        }

        /// <summary>Look up a stage by its report name.</summary>
        public static int StageOf(string name)
        {
            if (string.IsNullOrEmpty(name))
            {
                return -1;
            }

            for (var i = 0; i < StageCount; i++)
            {
                if (string.Equals(Names[i], name, StringComparison.OrdinalIgnoreCase))
                {
                    return i;
                }
            }

            return -1;
        }

        public void Add(int stage, double milliseconds)
        {
            if (stage < 0 || stage >= StageCount || double.IsNaN(milliseconds) ||
                double.IsInfinity(milliseconds) || milliseconds < 0.0)
            {
                return;
            }

            _stages[stage].Add(milliseconds);
        }

        public void Add(string name, double milliseconds)
        {
            Add(StageOf(name), milliseconds);
        }

        /// <summary>One frame of the whole mod's own work, in milliseconds.</summary>
        public void AddTotal(double milliseconds)
        {
            _total.Add(milliseconds);
        }

        public void Clear()
        {
            for (var i = 0; i < StageCount; i++)
            {
                _stages[i].Clear();
            }

            _total.Clear();
        }

        public FrameCostMeter Meter(int stage)
        {
            return stage >= 0 && stage < StageCount ? _stages[stage] : null;
        }

        public FrameCostMeter Total
        {
            get { return _total; }
        }

        public FrameCostStats Stats(int stage)
        {
            return stage >= 0 && stage < StageCount ? _stages[stage].Stats() : new FrameCostStats();
        }

        public FrameCostStats TotalStats()
        {
            return _total.Stats();
        }

        /// <summary>Stages over 0.5 ms average or 1.0 ms worst, in report order.</summary>
        public List<string> SlowStages()
        {
            var slow = new List<string>(StageCount);
            for (var i = 0; i < StageCount; i++)
            {
                var stats = _stages[i].Stats();
                if (stats.Frames > 0 &&
                    (stats.AverageMs > FrameBudgetMs + 1e-9 || stats.WorstMs > WorstBudgetMs + 1e-9))
                {
                    slow.Add(Names[i]);
                }
            }

            return slow;
        }

        public bool WithinBudget
        {
            get
            {
                var stats = _total.Stats();
                return SlowStages().Count == 0 &&
                       stats.AverageMs <= FrameBudgetMs + 1e-9 &&
                       stats.WorstMs <= WorstBudgetMs + 1e-9;
            }
        }

        /// <summary>One stage's report line: average, worst and p99 in milliseconds.</summary>
        public string StageLine(int stage)
        {
            var meter = Meter(stage);
            if (meter == null)
            {
                return "stage " + stage + ": (unknown)";
            }

            var stats = meter.Stats();
            return Name(stage) + ": avg " + Ms(stats.AverageMs) + ", worst " + Ms(stats.WorstMs) +
                   ", p99 " + Ms(stats.P99Ms) + " (" +
                   stats.Frames.ToString(CultureInfo.InvariantCulture) + " frames)";
        }

        public string[] StageLines()
        {
            var lines = new string[StageCount];
            for (var i = 0; i < StageCount; i++)
            {
                lines[i] = StageLine(i);
            }

            return lines;
        }

        /// <summary>The whole-mod budget check. Names every stage that goes over.</summary>
        public string BudgetLine()
        {
            // 1.161.5: the once-a-second budget line needs only average and worst. Read those
            // directly, so it does not copy and sort every stage's 600-frame window.
            var totalFrames = _total.Count;
            var totalAverage = _total.AverageMs;
            var totalWorst = _total.WorstMs;
            var anySlow = false;
            for (var i = 0; i < StageCount; i++)
            {
                var meter = _stages[i];
                if (meter.Count > 0 &&
                    (meter.AverageMs > FrameBudgetMs + 1e-9 ||
                     meter.WorstMs > WorstBudgetMs + 1e-9))
                {
                    anySlow = true;
                    break;
                }
            }

            var totalOver = totalFrames > 0 &&
                            (totalAverage > FrameBudgetMs + 1e-9 ||
                             totalWorst > WorstBudgetMs + 1e-9);
            var head = "Stage budget: " + ((!anySlow && !totalOver) ? "PASS" : "FAIL") +
                       " - whole mod avg " + Ms(totalAverage) + " (limit " +
                       Ms(FrameBudgetMs) + "), worst " + Ms(totalWorst) + " (limit " +
                       Ms(WorstBudgetMs) + "); ";
            if (!anySlow && !totalOver)
            {
                return head + "over: none";
            }

            var parts = new StringBuilder();
            parts.Append("over budget: ");
            if (anySlow)
            {
                var added = 0;
                for (var i = 0; i < StageCount; i++)
                {
                    var meter = _stages[i];
                    if (meter.Count == 0 ||
                        (meter.AverageMs <= FrameBudgetMs + 1e-9 &&
                         meter.WorstMs <= WorstBudgetMs + 1e-9))
                    {
                        continue;
                    }

                    if (added > 0)
                    {
                        parts.Append("; ");
                    }

                    parts.Append(Names[i]).Append(" (avg ").Append(Ms(meter.AverageMs))
                        .Append(", worst ").Append(Ms(meter.WorstMs)).Append(")");
                    added++;
                }
            }
            else
            {
                parts.Append("whole mod");
            }

            return head + parts;
        }

        /// <summary>Every stage line, then the budget line.</summary>
        public string[] ReportLines()
        {
            var lines = new string[StageCount + 1];
            for (var i = 0; i < StageCount; i++)
            {
                lines[i] = StageLine(i);
            }

            lines[StageCount] = BudgetLine();
            return lines;
        }

        public string ReportText()
        {
            var lines = ReportLines();
            var text = new StringBuilder(512);
            for (var i = 0; i < lines.Length; i++)
            {
                if (i > 0)
                {
                    text.Append('\n');
                }

                text.Append(lines[i]);
            }

            return text.ToString();
        }

        public static string Ms(double value)
        {
            return value.ToString("0.000", CultureInfo.InvariantCulture) + " ms";
        }
    }

    /// <summary>Writes the stage cost file next to the other report files. Never throws.</summary>
    public static class StageCostFile
    {
        public const string FileName = "stage-costs.txt";

        public static string BuildText(StageCostProfiler profiler, string version, DateTime when,
            string closedUiLine)
        {
            var text = new StringBuilder(1024);
            text.AppendLine("Liftoff Lyrics " + (version ?? string.Empty) + " - stage frame costs");
            text.AppendLine("When: " + when.ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture));
            text.AppendLine("Budget: whole mod avg <= " + StageCostProfiler.Ms(StageCostProfiler.FrameBudgetMs) +
                            ", worst <= " + StageCostProfiler.Ms(StageCostProfiler.WorstBudgetMs));
            if (profiler != null)
            {
                var lines = profiler.ReportLines();
                for (var i = 0; i < lines.Length; i++)
                {
                    text.AppendLine(lines[i]);
                }
            }
            else
            {
                text.AppendLine("no stage meter");
            }

            if (!string.IsNullOrEmpty(closedUiLine))
            {
                text.AppendLine(closedUiLine);
            }

            return text.ToString();
        }

        public static bool Write(string logsFolder, StageCostProfiler profiler, string version,
            DateTime when, string closedUiLine, out string path, out string error)
        {
            path = null;
            error = null;
            try
            {
                if (string.IsNullOrEmpty(logsFolder))
                {
                    error = "no folder";
                    return false;
                }

                var full = Path.Combine(logsFolder, FileName);
                var text = BuildText(profiler, version, when, closedUiLine);
                if (FileResilience.WriteAtomic(full, text, out error))
                {
                    path = full;
                    return true;
                }

                return false;
            }
            catch (Exception exception)
            {
                error = exception.Message;
                return false;
            }
        }
    }

    /// <summary>
    /// One word mesh build per frame at most. Due words stay in the normal word queue and
    /// the next frame takes the next one. A refused build is counted as deferred.
    /// </summary>
    public sealed class WordMeshBuildBudget
    {
        public const int MaxPerFrame = 1;

        private int _frame = int.MinValue;
        private int _used;
        private int _deferredTotal;
        private int _builtTotal;

        public int UsedThisFrame
        {
            get { return _used; }
        }

        public int Remaining
        {
            get { return MaxPerFrame - _used; }
        }

        public bool CanBuild
        {
            get { return _used < MaxPerFrame; }
        }

        public int DeferredTotal
        {
            get { return _deferredTotal; }
        }

        public int BuiltTotal
        {
            get { return _builtTotal; }
        }

        public void BeginFrame(int frame)
        {
            if (frame == _frame)
            {
                return;
            }

            _frame = frame;
            _used = 0;
        }

        /// <summary>Take the one build slot of this frame, or report that it is already used.</summary>
        public bool TryBeginBuild()
        {
            if (_used >= MaxPerFrame)
            {
                _deferredTotal++;
                return false;
            }

            _used++;
            _builtTotal++;
            return true;
        }

        public void Reset()
        {
            _frame = int.MinValue;
            _used = 0;
            _deferredTotal = 0;
            _builtTotal = 0;
        }
    }

    /// <summary>
    /// Short surface-hit cache for the same camera point and word. A hit set older than
    /// 0.5 s is stale and a fresh scan asks the rays again.
    /// </summary>
    public sealed class SurfaceHitCache<T>
    {
        public const double TtlSeconds = 0.5;
        public const double SamePointMetres = 0.05;

        private sealed class Entry
        {
            public Vec3 Position;
            public Vec3 Forward;
            public string Word = string.Empty;
            public double StoredAt;
            public readonly List<T> Hits = new List<T>();
        }

        private Entry _entry;
        private int _hits;
        private int _misses;
        private int _stores;

        public int Hits
        {
            get { return _hits; }
        }

        public int Misses
        {
            get { return _misses; }
        }

        public int Stores
        {
            get { return _stores; }
        }

        public void Clear()
        {
            _entry = null;
        }

        public void ResetCounters()
        {
            _hits = 0;
            _misses = 0;
            _stores = 0;
        }

        public void Store(Vec3 position, Vec3 forward, string word, double now, IList<T> hits)
        {
            if (hits == null)
            {
                return;
            }

            var entry = _entry ?? new Entry();
            entry.Position = position;
            entry.Forward = Vec3.Normalize(forward);
            entry.Word = word ?? string.Empty;
            entry.StoredAt = now;
            entry.Hits.Clear();
            for (var i = 0; i < hits.Count; i++)
            {
                entry.Hits.Add(hits[i]);
            }

            _entry = entry;
            _stores++;
        }

        /// <summary>Reuse the stored hits when the point, direction, word and age all match.</summary>
        public bool TryGet(Vec3 position, Vec3 forward, string word, double now, IList<T> result)
        {
            if (result != null)
            {
                result.Clear();
            }

            var entry = _entry;
            if (entry == null || now < entry.StoredAt || now - entry.StoredAt > TtlSeconds + 1e-9)
            {
                _misses++;
                return false;
            }

            if (!string.Equals(entry.Word, word ?? string.Empty, StringComparison.Ordinal))
            {
                _misses++;
                return false;
            }

            if ((position - entry.Position).Length > SamePointMetres)
            {
                _misses++;
                return false;
            }

            var f = Vec3.Normalize(forward);
            if (Vec3.Dot(f, entry.Forward) < 0.999)
            {
                _misses++;
                return false;
            }

            if (result != null)
            {
                for (var i = 0; i < entry.Hits.Count; i++)
                {
                    result.Add(entry.Hits[i]);
                }
            }

            _hits++;
            return true;
        }
    }

    /// <summary>
    /// Level of detail may only change while a word is almost hidden, so the swap never
    /// shows as a visible pop in size, brightness or alpha. A piece marked fading can still
    /// be fully drawn at the start of its fade, so the shown alpha decides, not the flag.
    /// </summary>
    public static class WordLodFade
    {
        /// <summary>1.142.0: highest shown alpha that lets the mesh level change.</summary>
        public const double SwitchAlphaLimit = 0.05;

        public static bool CanSwitch(double visibleAlpha, bool fading)
        {
            if (double.IsNaN(visibleAlpha))
            {
                return false;
            }

            return visibleAlpha <= SwitchAlphaLimit;
        }
    }

    /// <summary>
    /// Measures the closed song picker and closed F10 self-test guards. Only the closed
    /// bool check is timed; any real work call while closed makes the check fail.
    /// </summary>
    public sealed class ClosedUiCostMeter
    {
        private double _pickerMs;
        private double _selfTestMs;
        private int _pickerClosed;
        private int _selfTestClosed;
        private int _pickerWork;
        private int _selfTestWork;

        public int PickerClosedFrames
        {
            get { return _pickerClosed; }
        }

        public int SelfTestClosedFrames
        {
            get { return _selfTestClosed; }
        }

        public int PickerWorkWhileClosed
        {
            get { return _pickerWork; }
        }

        public int SelfTestWorkWhileClosed
        {
            get { return _selfTestWork; }
        }

        public double PickerAverageMs
        {
            get { return _pickerClosed == 0 ? 0.0 : _pickerMs / _pickerClosed; }
        }

        public double SelfTestAverageMs
        {
            get { return _selfTestClosed == 0 ? 0.0 : _selfTestMs / _selfTestClosed; }
        }

        public void NotePicker(bool open, double milliseconds)
        {
            if (open)
            {
                return;
            }

            _pickerClosed++;
            _pickerMs += Clean(milliseconds);
        }

        public void NoteSelfTest(bool open, double milliseconds)
        {
            if (open)
            {
                return;
            }

            _selfTestClosed++;
            _selfTestMs += Clean(milliseconds);
        }

        public void NotePickerWork(bool open)
        {
            if (!open)
            {
                _pickerWork++;
            }
        }

        public void NoteSelfTestWork(bool open)
        {
            if (!open)
            {
                _selfTestWork++;
            }
        }

        public bool CostsZero
        {
            get
            {
                return _pickerWork == 0 && _selfTestWork == 0 &&
                       PickerAverageMs <= 0.001 && SelfTestAverageMs <= 0.001;
            }
        }

        public string ReportLine()
        {
            return "Closed UI: " + (CostsZero ? "PASS" : "FAIL") +
                   " - song picker closed avg " + StageCostProfiler.Ms(PickerAverageMs) +
                   " (" + _pickerClosed.ToString(CultureInfo.InvariantCulture) + " frames), F10 self-test closed avg " +
                   StageCostProfiler.Ms(SelfTestAverageMs) + " (" +
                   _selfTestClosed.ToString(CultureInfo.InvariantCulture) + " frames), work calls " +
                   (_pickerWork + _selfTestWork).ToString(CultureInfo.InvariantCulture);
        }

        public void Clear()
        {
            _pickerMs = 0.0;
            _selfTestMs = 0.0;
            _pickerClosed = 0;
            _selfTestClosed = 0;
            _pickerWork = 0;
            _selfTestWork = 0;
        }

        private static double Clean(double value)
        {
            if (double.IsNaN(value) || double.IsInfinity(value) || value < 0.0)
            {
                return 0.0;
            }

            return value;
        }
    }
}
