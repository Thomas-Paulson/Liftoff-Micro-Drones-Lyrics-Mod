using System;
using System.Collections.Generic;
using System.IO;
using LiftoffLyrics.Core;

namespace LiftoffLyrics.Tests
{
    /// <summary>
    /// 1.161.74 round 37: a nudge command whose value rounds to 0.00 is still a zero step.
    /// ControlSettings.TryParseNudge checked the raw value against the 0.01 s step, so
    /// "0.001" passed, rounded to 0.0 and returned true. The runtime then ran Nudge(0.0),
    /// which takes over from tap sync and marks the offset touched for a step of nothing.
    /// The rounded value is now checked too, so the parser and the command reject it.
    /// </summary>
    internal static class RoundThirtySevenNudgeCheck
    {
        public static void Run()
        {
            Program.Section("round 37 control nudge zero step (1.161.74)");
            CheckNudgeParser();
            CheckNudgeCommandText();
            CheckBridgeRejectsZeroStepFile();
        }

        private static void CheckNudgeParser()
        {
            double tiny;
            double negativeTiny;
            double step;
            double negative;
            var badAccepted = ControlSettings.TryParseNudge("0.001", out tiny) ||
                              ControlSettings.TryParseNudge("-0.004", out negativeTiny) ||
                              ControlSettings.TryParseNudge("0.0049", out tiny);
            var goodOk = ControlSettings.TryParseNudge("0.005", out step) &&
                         Math.Abs(step - 0.01) < 1e-9 &&
                         ControlSettings.TryParseNudge("-0.01", out negative) &&
                         Math.Abs(negative + 0.01) < 1e-9 &&
                         ControlSettings.TryParseNudge("0.1", out step) &&
                         Math.Abs(step - 0.1) < 1e-9;
            Program.Check(!badAccepted && goodOk,
                "a nudge value that rounds to 0.00 s is rejected, and 0.005 s and larger steps still parse to their 0.01 s step");
        }

        private static void CheckNudgeCommandText()
        {
            ControlCommand command;
            string problem;
            var tinyOk = ControlProtocol.TryParseCommand(
                "protocol=2\naction=nudge\nvalue=0.001\n", out command, out problem);
            var goodOk = ControlProtocol.TryParseCommand(
                "protocol=2\naction=nudge\nvalue=-0.1\n", out command, out problem) &&
                command.Action == ControlProtocol.Nudge && command.Value == "-0.1";
            Program.Check(!tinyOk && goodOk,
                "a nudge command with value 0.001 is rejected as out of range, and a real nudge command still parses");
        }

        private static void CheckBridgeRejectsZeroStepFile()
        {
            var root = Path.Combine(Path.GetTempPath(), "ll-round37-nudge-" + Guid.NewGuid().ToString("N"));
            var commands = Path.Combine(root, "control", "commands");
            Directory.CreateDirectory(commands);
            var applied = new List<double>();
            var commandOk = false;
            var removed = false;
            try
            {
                var path = Path.Combine(commands, "cmd-0000000000000000001-00001-000000-00000000000000000000000000000001.cmd");
                File.WriteAllText(path, "protocol=2\naction=nudge\nvalue=0.001\n");
                File.SetLastWriteTimeUtc(path, DateTime.UtcNow.AddSeconds(-20));
                var bridge = new ControlBridge(root);
                try
                {
                    bridge.Tick(1000.0, null, delegate(ControlCommand command)
                    {
                        double seconds;
                        if (!ControlSettings.TryParseNudge(command.Value, out seconds))
                        {
                            return false;
                        }

                        applied.Add(seconds);
                        return true;
                    }, delegate { });
                }
                finally
                {
                    bridge.Dispose();
                }

                commandOk = applied.Count == 0;
                removed = !File.Exists(path);
            }
            finally
            {
                if (Directory.Exists(root))
                {
                    Directory.Delete(root, true);
                }
            }

            Program.Check(commandOk && removed,
                "the bridge never calls the game with a nudge that rounds to 0.00 s, and the bad command file is removed");
        }
    }
}
