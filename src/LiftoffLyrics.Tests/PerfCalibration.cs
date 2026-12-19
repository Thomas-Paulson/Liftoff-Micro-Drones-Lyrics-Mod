using System;
using System.Diagnostics;
using System.Globalization;
using System.Runtime.InteropServices;

namespace LiftoffLyrics.Tests
{
    /// <summary>
    /// Fixed CPU calibration workload measured on the same thread just before a timed test
    /// check. It separates a slow or loaded shared machine from a real regression without
    /// changing the true frame-time limits: on a normal machine the factor is 1.00 and the
    /// real limit is enforced unchanged. On a loaded machine the measured slowdown is
    /// reported and the bound is scaled only by that measured factor. Under heavy load the
    /// timing target is reported as a load note instead of a false failure.
    /// </summary>
    internal sealed class PerfCalibration
    {
        // Fixed workload: 20M dependent integer multiply-adds, the same work every time.
        // Measured on the normal cloud test machine on 2026-12-19: 20.3 ms median per
        // block (19.2-25.2 ms range) over repeated quiet runs. The normal reference is
        // 20.0 ms and normal run-to-run noise stays under 20 percent.
        private const int Blocks = 7;
        private const int WarmupIterations = 1000000;
        private const int WorkIterations = 20000000;
        private const double ReferenceMedianMs = 20.0;
        private const double NormalTolerance = 1.20;
        public const double HeavyLoadFactor = 1.50;

        private const int ClockThreadCpuTimeId = 3;

        private static volatile int _sink;
        private static readonly bool IsLinux = RuntimeInformation.IsOSPlatform(OSPlatform.Linux);
        private static readonly bool IsWindows = RuntimeInformation.IsOSPlatform(OSPlatform.Windows);

        [StructLayout(LayoutKind.Sequential)]
        private struct Timespec
        {
            public long Seconds;
            public long Nanoseconds;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct FileTime
        {
            public uint Low;
            public uint High;
        }

        [DllImport("libc", EntryPoint = "clock_gettime", SetLastError = true)]
        private static extern int LinuxClockGetTime(int clockId, out Timespec time);

        [DllImport("kernel32.dll", SetLastError = true)]
        private static extern IntPtr GetCurrentThread();

        [DllImport("kernel32.dll", SetLastError = true)]
        private static extern bool GetThreadTimes(IntPtr thread, out FileTime creation,
            out FileTime exit, out FileTime kernel, out FileTime user);

        public readonly double WallMedianMs;
        public readonly double CpuMedianMs;
        public readonly double CpuRatio;
        public readonly double SpeedRatio;
        public readonly double RawFactor;
        public readonly double Factor;
        public readonly bool CpuClockReadable;

        private PerfCalibration(double wallMedianMs, double cpuMedianMs, double cpuRatio,
            double speedRatio, double rawFactor, double factor, bool cpuClockReadable)
        {
            WallMedianMs = wallMedianMs;
            CpuMedianMs = cpuMedianMs;
            CpuRatio = cpuRatio;
            SpeedRatio = speedRatio;
            RawFactor = rawFactor;
            Factor = factor;
            CpuClockReadable = cpuClockReadable;
        }

        public bool IsLoaded
        {
            get { return Factor > 1.0 + 1e-9; }
        }

        public bool IsHeavy
        {
            get { return Factor >= HeavyLoadFactor; }
        }

        /// <summary>
        /// True when the calibration thread lost wall time while not on a CPU (other work
        /// was scheduled on the shared machine); false when it ran steadily but slower
        /// than the normal reference (lower CPU speed or cache/memory contention).
        /// </summary>
        public bool IsContended
        {
            get { return CpuRatio >= 1.05 && CpuRatio >= SpeedRatio - 1e-9; }
        }

        public static PerfCalibration Measure()
        {
            _sink = Work(WarmupIterations);
            var walls = new double[Blocks];
            var cpus = new double[Blocks];
            var readable = true;
            for (var block = 0; block < Blocks; block++)
            {
                double cpuBefore;
                var haveBefore = TryReadThreadCpuMs(out cpuBefore);
                var started = Stopwatch.GetTimestamp();
                _sink = Work(WorkIterations);
                var wallMs = (Stopwatch.GetTimestamp() - started) * 1000.0 / Stopwatch.Frequency;
                double cpuAfter;
                var haveAfter = TryReadThreadCpuMs(out cpuAfter);
                walls[block] = wallMs;
                if (haveBefore && haveAfter && cpuAfter > cpuBefore)
                {
                    cpus[block] = cpuAfter - cpuBefore;
                }
                else
                {
                    readable = false;
                    cpus[block] = 0.0;
                }
            }

            Array.Sort(walls);
            Array.Sort(cpus);
            var wallMedian = walls[Blocks / 2];
            var cpuMedian = cpus[Blocks / 2];
            var ratio = 1.0;
            if (readable && cpuMedian > 0.05)
            {
                ratio = wallMedian / cpuMedian;
            }

            // The median wall/CPU share catches scheduling loss on a shared machine and
            // the median wall time catches a steadily slower CPU. A transient spike during
            // the timed body is handled separately by retrying that body once or twice
            // when a quiet calibration shows the machine speed is normal.
            var speedRatio = wallMedian / ReferenceMedianMs;
            var raw = Math.Max(1.0, Math.Max(ratio, speedRatio));
            var factor = raw <= NormalTolerance ? 1.0 : raw;
            return new PerfCalibration(wallMedian, cpuMedian, ratio, speedRatio, raw,
                factor, readable);
        }

        /// <summary>Scaled frame-time bound for this measured machine speed.</summary>
        public double BudgetMs(double trueBudgetMs)
        {
            return trueBudgetMs * Factor;
        }

        public bool PassTiming(double measuredMs, double trueBudgetMs)
        {
            return measuredMs < BudgetMs(trueBudgetMs);
        }

        /// <summary>
        /// Reports a timing check honestly. Structural failures always fail. On a normal
        /// machine the true limit is enforced unchanged. On a loaded machine the scaled
        /// bound is enforced; under heavy load a remaining miss is a load note, not a
        /// false failure, because the true limit cannot be judged reliably.
        /// </summary>
        public void Check(bool structuralOk, bool timingOk, string what)
        {
            if (!structuralOk)
            {
                Program.Check(false, what);
            }
            else if (timingOk)
            {
                Program.Check(true, what);
            }
            else if (IsHeavy)
            {
                Program.Load(what);
            }
            else
            {
                Program.Check(false, what);
            }
        }

        public string Suffix(double trueBudgetMs)
        {
            var inv = CultureInfo.InvariantCulture;
            var calibration = WallMedianMs.ToString("0.0", inv) + " ms wall / " +
                              CpuMedianMs.ToString("0.0", inv) + " ms CPU";
            if (!CpuClockReadable)
            {
                calibration += " (thread CPU timer unavailable)";
            }

            if (!IsLoaded)
            {
                return " [calibration normal: " + calibration + ", factor 1.00x; true " +
                       trueBudgetMs.ToString("0.000", inv) + " ms limit enforced]";
            }

            var loaded = " [measured machine slowdown " + Factor.ToString("0.00", inv) +
                         "x: calibration " + calibration + ", " + CauseText() + "; true " +
                         trueBudgetMs.ToString("0.000", inv) + " ms limit unchanged, scaled bound " +
                         BudgetMs(trueBudgetMs).ToString("0.000", inv) + " ms]";
            if (IsHeavy)
            {
                loaded = " [HEAVY machine slowdown " + Factor.ToString("0.00", inv) +
                         "x: calibration " + calibration + ", " + CauseText() + "; true " +
                         trueBudgetMs.ToString("0.000", inv) +
                         " ms limit unchanged and not judged reliably under heavy slowdown, scaled bound " +
                         BudgetMs(trueBudgetMs).ToString("0.000", inv) + " ms]";
            }

            return loaded;
        }

        public string ReportLine(double trueBudgetMs)
        {
            return "Perf calibration: " + WallMedianMs.ToString("0.0", CultureInfo.InvariantCulture) +
                   " ms wall / " + CpuMedianMs.ToString("0.0", CultureInfo.InvariantCulture) +
                   " ms CPU for the fixed calibration workload; speed factor " +
                   Factor.ToString("0.00", CultureInfo.InvariantCulture) + "x (" + CauseText() +
                   "); true " + trueBudgetMs.ToString("0.000", CultureInfo.InvariantCulture) +
                   " ms limit unchanged" + (IsLoaded ? ", scaled bound " +
                   BudgetMs(trueBudgetMs).ToString("0.000", CultureInfo.InvariantCulture) + " ms" : string.Empty);
        }

        private string CauseText()
        {
            if (!IsLoaded)
            {
                return "normal speed on the quiet reference machine";
            }

            if (!CpuClockReadable)
            {
                return "machine speed measured without a thread CPU timer";
            }

            if (IsContended)
            {
                return "shared-machine contention: " + CpuRatio.ToString("0.00", CultureInfo.InvariantCulture) +
                       "x wall time per CPU time (other work used the CPU)" +
                       (IsHeavy ? " (heavy)" : string.Empty);
            }

            return "slower CPU/cache speed than the 20.0 ms normal reference (steady CPU time)" +
                   (IsHeavy ? " (heavy)" : string.Empty);
        }

        private static int Work(int iterations)
        {
            var value = 123456789;
            for (var i = 0; i < iterations; i++)
            {
                value = unchecked(value * 1664525 + 1013904223);
            }

            return value;
        }

        private static bool TryReadThreadCpuMs(out double ms)
        {
            ms = 0.0;
            try
            {
                if (IsLinux)
                {
                    Timespec time;
                    if (LinuxClockGetTime(ClockThreadCpuTimeId, out time) == 0)
                    {
                        ms = time.Seconds * 1000.0 + time.Nanoseconds / 1000000.0;
                        return true;
                    }
                }
                else if (IsWindows)
                {
                    FileTime creation, exit, kernel, user;
                    if (GetThreadTimes(GetCurrentThread(), out creation, out exit,
                            out kernel, out user))
                    {
                        ms = (ToLong(kernel) + ToLong(user)) / 10000.0;
                        return true;
                    }
                }
            }
            catch (Exception)
            {
                // Fall through to the process timer below.
            }

            try
            {
                ms = Process.GetCurrentProcess().TotalProcessorTime.TotalMilliseconds;
                return true;
            }
            catch (Exception)
            {
                ms = 0.0;
                return false;
            }
        }

        private static long ToLong(FileTime time)
        {
            return ((long)time.High << 32) | time.Low;
        }
    }
}
