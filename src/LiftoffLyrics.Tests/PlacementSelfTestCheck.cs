using System;
using System.Collections.Generic;
using System.IO;
using LiftoffLyrics.Core;

namespace LiftoffLyrics.Tests
{
    /// <summary>
    /// Offline checks for the F10 placement self-test: the eleven cases, the PASS/FAIL words,
    /// the summary, the file output and the closed screen doing no work.
    /// </summary>
    internal static class PlacementSelfTestCheck
    {
        public static void Run()
        {
            Program.Section("placement self-test: eleven cases, pass/fail, file, closed cost");

            var font = TrueTypeFont.Load(Path.Combine("tools", "fonts", "ArchivoBlack-Regular.ttf"));
            Program.Check(font != null, "the real font loads for the self-test checks");
            if (font == null)
            {
                return;
            }

            var near = ScanView.Make(new Vec3(4.0, 3.0, -2.0), new Vec3(0.6, -0.2, 0.8),
                Vec3.Up, 60.0, 16.0 / 9.0);
            var result = PlacementSelfTest.Run(font, near);

            Program.Check(result.Cases.Count == 11 && PlacementSelfTestResult.CaseCount == 11,
                "the self-test has 11 cases, got " + result.Cases.Count);

            var names = new List<string>();
            for (var i = 0; i < result.Cases.Count; i++)
            {
                names.Add(result.Cases[i].Name);
            }

            Program.Check(Contains(names, "level view at a wall") &&
                          Contains(names, "long line on a narrow wall") &&
                          Contains(names, "level look at the floor") &&
                          Contains(names, "35 degree look down at the floor") &&
                          Contains(names, "empty area") &&
                          Contains(names, "ramp") &&
                          Contains(names, "ceiling") &&
                          Contains(names, "rail") &&
                          Contains(names, "post") &&
                          Contains(names, "curved wall") &&
                          Contains(names, "cluttered wall"),
                "the cases cover wall, long narrow wall, level floor, 35 deg floor, empty area, ramp, ceiling, rail, post, curved wall and cluttered wall");

            var allPass = result.AllPassed;
            for (var i = 0; i < result.Cases.Count; i++)
            {
                var c = result.Cases[i];
                if (!c.Passed)
                {
                    allPass = false;
                }

                Program.Note("self-test " + (i + 1) + ": " + c.Line);
            }

            Program.Check(allPass && result.PassedCount == 11 && result.Summary == "11 of 11 passed",
                "all eleven cases pass and the total says '11 of 11 passed' (got '" + result.Summary + "')");

            var linesOk = true;
            for (var i = 0; i < result.Cases.Count; i++)
            {
                var line = result.Cases[i].Line;
                var verdict = result.Cases[i].Passed ? "PASS" : "FAIL";
                if (line.IndexOf(": ", StringComparison.Ordinal) < 0 ||
                    line.IndexOf(" - " + verdict, StringComparison.Ordinal) < 0 ||
                    !line.EndsWith(verdict, StringComparison.Ordinal))
                {
                    linesOk = false;
                }
            }

            Program.Check(linesOk,
                "each line names what it tested, what happened and ends with PASS or FAIL");

            var failCase = new PlacementSelfTestCase
            {
                Number = 11,
                Name = "cluttered wall",
                Happened = "word is on a post",
                Passed = false
            };
            var failResult = new PlacementSelfTestResult();
            for (var i = 0; i < 10; i++)
            {
                failResult.Cases.Add(new PlacementSelfTestCase
                {
                    Number = i + 1,
                    Name = result.Cases[i].Name,
                    Happened = "ok",
                    Passed = true
                });
            }

            failResult.Cases.Add(failCase);
            Program.Check(!failResult.AllPassed && failResult.Summary == "10 of 11 passed" &&
                          failCase.Line.EndsWith(" - FAIL", StringComparison.Ordinal) &&
                          failCase.Verdict == "FAIL",
                "a failed case prints the word FAIL and lowers the total (got '" + failResult.Summary + "')");
            Program.Check(result.Cases[0].Verdict == "PASS" && result.Cases[0].Line.EndsWith(" - PASS", StringComparison.Ordinal),
                "a passed case prints the word PASS");

            result.Smoothness = new SmoothnessFacts
            {
                SpotChanges = 0,
                OverlapFrames = 0,
                DroppedLines = 0,
                WorstFrameMs = 0.0123,
                LongestQueueWaitSeconds = 4.5
            };
            var root = Path.Combine("testout", "selftest-check");
            if (Directory.Exists(root))
            {
                Directory.Delete(root, true);
            }

            Directory.CreateDirectory(root);
            var writer = new SelfTestReportWriter(root);
            var when = new DateTime(2026, 12, 16, 13, 45, 30);
            string path;
            string error;
            var wrote = writer.Write(result, "1.66.0", when, out path, out error);
            var fileName = Path.GetFileName(path ?? string.Empty);
            var disk = File.Exists(path) ? File.ReadAllText(path) : string.Empty;
            Program.Check(wrote && error == null && path != null &&
                          string.Equals(Path.GetDirectoryName(path), Path.Combine(root, "logs"), StringComparison.Ordinal) &&
                          fileName == "selftest-20261216-134530.txt" &&
                          fileName.StartsWith("selftest-", StringComparison.Ordinal) &&
                          fileName.EndsWith(".txt", StringComparison.Ordinal),
                "Numpad Enter writes logs/selftest-<time>.txt (got '" + fileName + "')");
            Program.Check(disk.Contains("Liftoff Lyrics 1.66.0 - placement self-test") &&
                          disk.Contains(result.Cases[0].Line) &&
                          disk.Contains(result.Cases[10].Line) &&
                          disk.Contains("11 of 11 passed") &&
                          disk.Contains("PASS") &&
                          disk.Contains("spot changes: 0") &&
                          disk.Contains("overlap frames: 0") &&
                          disk.Contains("dropped lines: 0") &&
                          disk.Contains("worst frame: 0.0123 ms") &&
                          disk.Contains("longest queue wait: 4.500 s") &&
                          disk.Contains("catch up limit: 1.500 s"),
                "the self-test file has the header, all eleven lines, the total, PASS and the smoothness numbers");
            Program.Check(disk.Contains(failCase.Line) == false,
                "the self-test file keeps the run it wrote, not another run");

            var screen = new PlacementSelfTestScreen();
            var runs = 0;
            PlacementSelfTestResult RunOnce()
            {
                runs++;
                return result;
            }

            Program.Check(!screen.Open && !screen.Step(1.0) && screen.Runs == 0 &&
                          screen.Result == null && screen.SavedPath.Length == 0,
                "a closed self-test screen does no work and holds no lines");
            var opened = screen.Toggle(2.0, RunOnce);
            Program.Check(opened && screen.Open && screen.Runs == 1 && screen.Result != null &&
                          screen.Result.Cases.Count == 11,
                "F10 opens the self-test once and stores the eleven lines");
            string copyPath = null;
            string copyError = null;
            var shared = new SelfTestReportWriter(Path.Combine(root, "screen"));
            var copied = screen.Open && shared.Write(screen.Result, "1.66.0", when,
                out copyPath, out copyError);
            var copyFile = Path.GetFileName(copyPath ?? string.Empty);
            screen.NoteSaved(copyPath, copyFile);
            Program.Check(copied && copyError == null && screen.FileNote.StartsWith("Saved logs\\selftest-",
                              StringComparison.Ordinal) && File.Exists(copyPath),
                "Numpad Enter on the open screen writes the file and shows the saved path");
            var closed = screen.Toggle(3.0, RunOnce);
            Program.Check(!closed && !screen.Open && screen.Runs == 1 && screen.Result == null &&
                          screen.FileNote.Length == 0 && screen.SavedPath.Length == 0,
                "F10 again closes the screen, clears its words and saves nothing new");
            Program.Check(!screen.Step(4.0) && !screen.Step(5.0) && screen.Runs == 1,
                "after close the screen does no work on later frames");
            var closedWriter = new SelfTestReportWriter(Path.Combine(root, "closed-screen"));
            var before = Directory.Exists(closedWriter.Folder)
                ? Directory.GetFiles(closedWriter.Folder, "selftest-*.txt").Length
                : 0;
            string closedPath = null;
            string closedError = null;
            var copiedClosed = screen.Open &&
                               closedWriter.Write(screen.Result, "1.66.0", when,
                                   out closedPath, out closedError);
            var after = Directory.Exists(closedWriter.Folder)
                ? Directory.GetFiles(closedWriter.Folder, "selftest-*.txt").Length
                : 0;
            Program.Check(!copiedClosed && before == after && screen.Runs == 1,
                "no self-test file is written when the screen is closed");

            var runtime = File.Exists(Path.Combine("src", "LiftoffLyrics", "LyricRuntime.cs"))
                ? File.ReadAllText(Path.Combine("src", "LiftoffLyrics", "LyricRuntime.cs"))
                : string.Empty;
            Program.Check(runtime.Contains("KeySelfTest") &&
                          runtime.Contains("_placementSelfTest.Open") &&
                          runtime.Contains("TogglePlacementSelfTest") &&
                          runtime.Contains("CopyPlacementSelfTest") &&
                          runtime.Contains("KeypadEnter"),
                "the runtime binds F10, checks Open for drawing and uses Numpad Enter on the open screen");
        }

        private static bool Contains(List<string> names, string wanted)
        {
            for (var i = 0; i < names.Count; i++)
            {
                if (string.Equals(names[i], wanted, StringComparison.Ordinal))
                {
                    return true;
                }
            }

            return false;
        }
    }
}
