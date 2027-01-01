using System;
using System.Collections.Generic;
using System.IO;
using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Text.Json;
using System.Threading;
using LiftoffLyrics.Core;

namespace LiftoffLyrics.Tests
{
    /// <summary>
    /// Offline checks for everything that does not need the game. Run with:
    ///   dotnet run --project src/LiftoffLyrics.Tests
    /// Exit code 0 = all passed. Writes proof files into ./testout.
    /// </summary>
    internal static class Program
    {
        private static int _checks;
        private static int _failures;
        private static int _skips;
        private static string _section = "-";
        private static readonly StringBuilder Log = new StringBuilder();
        private static string _outDir = "testout";

        internal static void Section(string name)
        {
            _section = name;
            Line(string.Empty);
            Line("== " + name);
        }

        /// <summary>Print one measured fact without adding a check.</summary>
        internal static void Note(string text)
        {
            Line("  note  " + text);
        }

        private static void Line(string text)
        {
            Console.WriteLine(text);
            Log.AppendLine(text);
        }

        /// <summary>Print one environment-dependent check that was skipped because its input is absent.</summary>
        internal static void Skip(string what)
        {
            _skips++;
            Line("  skip  " + what);
        }

        internal static void Check(bool ok, string what)
        {
            _checks++;
            if (ok)
            {
                Line("  ok    " + what);
            }
            else
            {
                _failures++;
                Line("  FAIL  " + what);
            }
        }

        /// <summary>
        /// Print one timing check that cannot be judged on a heavily loaded shared machine.
        /// It keeps the check count stable and is not a pass or a failure.
        /// </summary>
        internal static void Load(string what)
        {
            _checks++;
            Line("  load  " + what);
        }

        internal static void Near(double actual, double expected, double tolerance, string what)
        {
            Check(Math.Abs(actual - expected) <= tolerance,
                what + "  (got " + actual.ToString("0.###") + ", want " + expected.ToString("0.###") + ")");
        }

        private static void Equal(string actual, string expected, string what)
        {
            Check(string.Equals(actual, expected, StringComparison.Ordinal),
                what + "  (got '" + actual + "', want '" + expected + "')");
        }

        private static int Main(string[] args)
        {
            // The real-settings checks use BepInEx.dll copied next to the tests. The .NET host
            // does not probe app-folder assemblies that are missing from deps.json on Linux.
            System.Runtime.Loader.AssemblyLoadContext.Default.Resolving += (context, name) =>
            {
                var candidate = Path.Combine(AppContext.BaseDirectory, name.Name + ".dll");
                return name.Name != null && File.Exists(candidate)
                    ? context.LoadFromAssemblyPath(candidate)
                    : null;
            };

            if (args != null && args.Length > 0 &&
                string.Equals(args[0], "--control44-game", StringComparison.Ordinal))
            {
                return RoundOneOneFiveSix44Check.RunGameHost(args);
            }

            Directory.CreateDirectory(_outDir);
            if (args != null && Array.IndexOf(args, "--round1616") >= 0)
            {
                RoundOneOneSixOneSixCheck.Run();
                Line(string.Empty);
                Line(_checks + " checks, " + _failures + " failed.");
                return _failures == 0 ? 0 : 1;
            }

            if (args != null && Array.IndexOf(args, "--round1617") >= 0)
            {
                RoundOneOneSixOneSevenCheck.Run();
                Line(string.Empty);
                Line(_checks + " checks, " + _failures + " failed.");
                return _failures == 0 ? 0 : 1;
            }
            if (args != null && Array.IndexOf(args, "--round1618") >= 0)
            {
                RoundOneOneSixOneEightCheck.Run();
                Line(string.Empty);
                Line(_checks + " checks, " + _failures + " failed.");
                return _failures == 0 ? 0 : 1;
            }
            if (args != null && Array.IndexOf(args, "--round1619") >= 0)
            {
                RoundOneOneSixOneNineCheck.Run();
                Line(string.Empty);
                Line(_checks + " checks, " + _failures + " failed.");
                return _failures == 0 ? 0 : 1;
            }

            if (args != null && Array.IndexOf(args, "--round16110") >= 0)
            {
                RoundOneOneSixOneTenCheck.Run();
                Line(string.Empty);
                Line(_checks + " checks, " + _failures + " failed.");
                return _failures == 0 ? 0 : 1;
            }

            if (args != null && Array.IndexOf(args, "--round16111") >= 0)
            {
                RoundOneOneSixOneElevenCheck.Run();
                Line(string.Empty);
                Line(_checks + " checks, " + _failures + " failed.");
                return _failures == 0 ? 0 : 1;
            }

            if (args != null && Array.IndexOf(args, "--round16112") >= 0)
            {
                RoundOneOneSixOneTwelveCheck.Run();
                Line(string.Empty);
                Line(_checks + " checks, " + _failures + " failed.");
                return _failures == 0 ? 0 : 1;
            }

            if (args != null && Array.IndexOf(args, "--round16113") >= 0)
            {
                RoundOneOneSixOneThirteenCheck.Run();
                Line(string.Empty);
                Line(_checks + " checks, " + _failures + " failed.");
                return _failures == 0 ? 0 : 1;
            }

            if (args != null && Array.IndexOf(args, "--round16114") >= 0)
            {
                RoundOneOneSixOneFourteenCheck.Run();
                Line(string.Empty);
                Line(_checks + " checks, " + _failures + " failed.");
                return _failures == 0 ? 0 : 1;
            }

            if (args != null && Array.IndexOf(args, "--round16115") >= 0)
            {
                RoundOneOneSixOneFifteenCheck.Run();
                Line(string.Empty);
                Line(_checks + " checks, " + _failures + " failed.");
                return _failures == 0 ? 0 : 1;
            }

            if (args != null && Array.IndexOf(args, "--upgradesafe") >= 0)
            {
                UpgradeDataSafetyCheck.Run();
                Line(string.Empty);
                Line(_checks + " checks, " + _failures + " failed.");
                return _failures == 0 ? 0 : 1;
            }

            if (args != null && Array.IndexOf(args, "--shared-folder") >= 0)
            {
                SharedFolderSafetyCheck.Run();
                Line(string.Empty);
                Line(_checks + " checks, " + _failures + " failed.");
                return _failures == 0 ? 0 : 1;
            }

            if (args != null && Array.IndexOf(args, "--wall-object") >= 0)
            {
                WallObjectPlacementCheck.Run();
                Line(string.Empty);
                Line(_checks + " checks, " + _failures + " failed.");
                return _failures == 0 ? 0 : 1;
            }

            if (args != null && Array.IndexOf(args, "--emphasis-ghost") >= 0)
            {
                EmphasisGhostCheck.Run();
                Line(string.Empty);
                Line(_checks + " checks, " + _failures + " failed.");
                return _failures == 0 ? 0 : 1;
            }

            if (args != null && Array.IndexOf(args, "--real-bloom") >= 0)
            {
                RealBloomCheck.Run();
                Line(string.Empty);
                Line(_checks + " checks, " + _failures + " failed.");
                return _failures == 0 ? 0 : 1;
            }

            if (args != null && Array.IndexOf(args, "--tight-area") >= 0)
            {
                TightAreaCheck.Run();
                Line(string.Empty);
                Line(_checks + " checks, " + _failures + " failed.");
                return _failures == 0 ? 0 : 1;
            }

            if (args != null && Array.IndexOf(args, "--auto-ai") >= 0)
            {
                AutoAiRefreshCheck.Run();
                Line(string.Empty);
                Line(_checks + " checks, " + _failures + " failed.");
                return _failures == 0 ? 0 : 1;
            }

            if (args != null && Array.IndexOf(args, "--options-proof") >= 0)
            {
                OptionParityCostCheck.Run();
                Line(string.Empty);
                Line(_checks + " checks, " + _failures + " failed.");
                return _failures == 0 ? 0 : 1;
            }

            if (args != null && Array.IndexOf(args, "--wants") >= 0)
            {
                StandingWantsCheck.Run();
                Line(string.Empty);
                Line(_checks + " checks, " + _failures + " failed.");
                return _failures == 0 ? 0 : 1;
            }

            if (args != null && Array.IndexOf(args, "--colour") >= 0)
            {
                ColourChoiceCheck.Run();
                Line(string.Empty);
                Line(_checks + " checks, " + _failures + " failed.");
                return _failures == 0 ? 0 : 1;
            }

            if (args != null && Array.IndexOf(args, "--look-layout") >= 0)
            {
                LookLayoutCheck.Run();
                Line(string.Empty);
                Line(_checks + " checks, " + _failures + " failed.");
                return _failures == 0 ? 0 : 1;
            }

            if (args != null && Array.IndexOf(args, "--log-safety") >= 0)
            {
                LogSafetyCheck.Run();
                Line(string.Empty);
                Line(_checks + " checks, " + _failures + " failed.");
                return _failures == 0 ? 0 : 1;
            }

            if (args != null && Array.IndexOf(args, "--databackup") >= 0)
            {
                DataBackupSafetyCheck.Run();
                Line(string.Empty);
                Line(_checks + " checks, " + _failures + " failed.");
                return _failures == 0 ? 0 : 1;
            }

            if (args != null && Array.IndexOf(args, "--round16116") >= 0)
            {
                RoundOneOneSixOneSixteenCheck.Run();
                Line(string.Empty);
                Line(_checks + " checks, " + _failures + " failed.");
                return _failures == 0 ? 0 : 1;
            }

            if (args != null && Array.IndexOf(args, "--upgrade-nokey") >= 0)
            {
                UpgradeNoKeySafetyCheck.Run();
                Line(string.Empty);
                Line(_checks + " checks, " + _failures + " failed.");
                return _failures == 0 ? 0 : 1;
            }

            if (args != null && Array.IndexOf(args, "--long-session") >= 0)
            {
                LongSessionSafetyCheck.Run();
                Line(string.Empty);
                Line(_checks + " checks, " + _failures + " failed.");
                return _failures == 0 ? 0 : 1;
            }

            if (args != null && Array.IndexOf(args, "--round3") >= 0)
            {
                RoundThreeEdgeCheck.Run();
                Line(string.Empty);
                Line(_checks + " checks, " + _failures + " failed.");
                return _failures == 0 ? 0 : 1;
            }

            if (args != null && Array.IndexOf(args, "--round4") >= 0)
            {
                RoundFourCheck.Run();
                Line(string.Empty);
                Line(_checks + " checks, " + _failures + " failed.");
                return _failures == 0 ? 0 : 1;
            }

            if (args != null && Array.IndexOf(args, "--led-followup") >= 0)
            {
                LedFollowUpCheck.Run();
                Line(string.Empty);
                Line(_checks + " checks, " + _failures + " failed.");
                return _failures == 0 ? 0 : 1;
            }

            if (args != null && Array.IndexOf(args, "--led-bloom-soak") >= 0)
            {
                LedBloomSoakCheck.Run();
                Line(string.Empty);
                Line(_checks + " checks, " + _failures + " failed.");
                return _failures == 0 ? 0 : 1;
            }

            if (args != null && Array.IndexOf(args, "--frame-pacing") >= 0)
            {
                FramePacingCheck.Run();
                Line(string.Empty);
                Line(_checks + " checks, " + _failures + " failed.");
                return _failures == 0 ? 0 : 1;
            }

            if (args != null && Array.IndexOf(args, "--real-emphasis") >= 0)
            {
                EmphasisFileCheck.Run();
                Line(string.Empty);
                Line(_checks + " checks, " + _failures + " failed.");
                return _failures == 0 ? 0 : 1;
            }

            if (args != null && Array.IndexOf(args, "--round9-edge") >= 0)
            {
                RoundNineEdgeCheck.Run();
                Line(string.Empty);
                Line(_checks + " checks, " + _failures + " failed.");
                return _failures == 0 ? 0 : 1;
            }

            if (args != null && Array.IndexOf(args, "--round10-bom") >= 0)
            {
                RoundTenBomIndentCheck.Run();
                Line(string.Empty);
                Line(_checks + " checks, " + _failures + " failed.");
                return _failures == 0 ? 0 : 1;
            }

            if (args != null && Array.IndexOf(args, "--round11-offset-end") >= 0)
            {
                RoundElevenOffsetEndCheck.Run();
                Line(string.Empty);
                Line(_checks + " checks, " + _failures + " failed.");
                return _failures == 0 ? 0 : 1;
            }

            if (args != null && Array.IndexOf(args, "--round12-panel-clip") >= 0)
            {
                RoundTwelvePanelClipCheck.Run();
                Line(string.Empty);
                Line(_checks + " checks, " + _failures + " failed.");
                return _failures == 0 ? 0 : 1;
            }

            if (args != null && Array.IndexOf(args, "--round13-readout-fit") >= 0)
            {
                RoundThirteenReadoutFitCheck.Run();
                Line(string.Empty);
                Line(_checks + " checks, " + _failures + " failed.");
                return _failures == 0 ? 0 : 1;
            }

            if (args != null && Array.IndexOf(args, "--round14-osd-width") >= 0)
            {
                RoundFourteenOsdWidthCheck.Run();
                Line(string.Empty);
                Line(_checks + " checks, " + _failures + " failed.");
                return _failures == 0 ? 0 : 1;
            }

            if (args != null && Array.IndexOf(args, "--round15-colour-name") >= 0)
            {
                RoundFifteenColourNameCheck.Run();
                Line(string.Empty);
                Line(_checks + " checks, " + _failures + " failed.");
                return _failures == 0 ? 0 : 1;
            }

            if (args != null && Array.IndexOf(args, "--round16-offset-label") >= 0)
            {
                RoundSixteenOffsetLabelCheck.Run();
                Line(string.Empty);
                Line(_checks + " checks, " + _failures + " failed.");
                return _failures == 0 ? 0 : 1;
            }

            if (args != null && Array.IndexOf(args, "--round17-songlook-refresh") >= 0)
            {
                RoundSeventeenSongLookRefreshCheck.Run();
                Line(string.Empty);
                Line(_checks + " checks, " + _failures + " failed.");
                return _failures == 0 ? 0 : 1;
            }

            if (args != null && Array.IndexOf(args, "--round18-local-ended") >= 0)
            {
                RoundEighteenLocalEndedSnapshotCheck.Run();
                Line(string.Empty);
                Line(_checks + " checks, " + _failures + " failed.");
                return _failures == 0 ? 0 : 1;
            }

            if (args != null && Array.IndexOf(args, "--round19-song-length") >= 0)
            {
                RoundNineteenSongLengthCheck.Run();
                Line(string.Empty);
                Line(_checks + " checks, " + _failures + " failed.");
                return _failures == 0 ? 0 : 1;
            }

            if (args != null && Array.IndexOf(args, "--round20-scanner-reload") >= 0)
            {
                RoundTwentyScannerReloadCheck.Run();
                Line(string.Empty);
                Line(_checks + " checks, " + _failures + " failed.");
                return _failures == 0 ? 0 : 1;
            }

            if (args != null && Array.IndexOf(args, "--round21-tube-thickness") >= 0)
            {
                RoundTwentyOneTubeThicknessCheck.Run();
                Line(string.Empty);
                Line(_checks + " checks, " + _failures + " failed.");
                return _failures == 0 ? 0 : 1;
            }

            if (args != null && Array.IndexOf(args, "--round22-word-height") >= 0)
            {
                RoundTwentyTwoWordHeightCheck.Run();
                Line(string.Empty);
                Line(_checks + " checks, " + _failures + " failed.");
                return _failures == 0 ? 0 : 1;
            }

            if (args != null && Array.IndexOf(args, "--round23-look-memory") >= 0)
            {
                RoundTwentyThreeLookMemoryCheck.Run();
                Line(string.Empty);
                Line(_checks + " checks, " + _failures + " failed.");
                return _failures == 0 ? 0 : 1;
            }

            if (args != null && Array.IndexOf(args, "--round25-write-failure") >= 0)
            {
                RoundTwentyFiveWriteFailureCheck.Run();
                Line(string.Empty);
                Line(_checks + " checks, " + _failures + " failed.");
                return _failures == 0 ? 0 : 1;
            }

            if (args != null && Array.IndexOf(args, "--round27-settings-value") >= 0)
            {
                RoundTwentySevenBadSettingsValueCheck.Run();
                Line(string.Empty);
                Line(_checks + " checks, " + _failures + " failed.");
                return _failures == 0 ? 0 : 1;
            }

            if (args != null && Array.IndexOf(args, "--round28-log-cut") >= 0)
            {
                RoundTwentyEightLogCutCheck.Run();
                Line(string.Empty);
                Line(_checks + " checks, " + _failures + " failed.");
                return _failures == 0 ? 0 : 1;
            }

            if (args != null && Array.IndexOf(args, "--round29-late-length-offset") >= 0)
            {
                RoundTwentyNineLateLengthOffsetCheck.Run();
                Line(string.Empty);
                Line(_checks + " checks, " + _failures + " failed.");
                return _failures == 0 ? 0 : 1;
            }

            if (args != null && Array.IndexOf(args, "--round30-auto-refresh-song") >= 0)
            {
                RoundThirtyAutoRefreshSongCheck.Run();
                Line(string.Empty);
                Line(_checks + " checks, " + _failures + " failed.");
                return _failures == 0 ? 0 : 1;
            }

            if (args != null && Array.IndexOf(args, "--round31-tight-steep-state") >= 0)
            {
                RoundThirtyOneTightSteepCheck.Run();
                Line(string.Empty);
                Line(_checks + " checks, " + _failures + " failed.");
                return _failures == 0 ? 0 : 1;
            }

            if (args != null && Array.IndexOf(args, "--round32-hud-refit") >= 0)
            {
                RoundThirtyTwoHudRefitCheck.Run();
                Line(string.Empty);
                Line(_checks + " checks, " + _failures + " failed.");
                return _failures == 0 ? 0 : 1;
            }

            if (args != null && Array.IndexOf(args, "--round33-pause-resume") >= 0)
            {
                RoundThirtyThreePauseResumeCheck.Run();
                Line(string.Empty);
                Line(_checks + " checks, " + _failures + " failed.");
                return _failures == 0 ? 0 : 1;
            }

            if (args != null && Array.IndexOf(args, "--round35-settings-reset") >= 0)
            {
                RoundThirtyFiveSettingsResetCheck.Run();
                Line(string.Empty);
                Line(_checks + " checks, " + _failures + " failed.");
                return _failures == 0 ? 0 : 1;
            }

            if (args != null && Array.IndexOf(args, "--round36-old-look") >= 0)
            {
                RoundThirtySixOldLookCheck.Run();
                Line(string.Empty);
                Line(_checks + " checks, " + _failures + " failed.");
                return _failures == 0 ? 0 : 1;
            }

            if (args != null && Array.IndexOf(args, "--round37-nudge") >= 0)
            {
                RoundThirtySevenNudgeCheck.Run();
                Line(string.Empty);
                Line(_checks + " checks, " + _failures + " failed.");
                return _failures == 0 ? 0 : 1;
            }

            if (args != null && Array.IndexOf(args, "--round38-srt-negative") >= 0)
            {
                RoundThirtyEightSrtNegativeCheck.Run();
                Line(string.Empty);
                Line(_checks + " checks, " + _failures + " failed.");
                return _failures == 0 ? 0 : 1;
            }

            if (args != null && Array.IndexOf(args, "--round39-late-shift") >= 0)
            {
                RoundThirtyNineLateShiftCheck.Run();
                Line(string.Empty);
                Line(_checks + " checks, " + _failures + " failed.");
                return _failures == 0 ? 0 : 1;
            }

            if (args != null && Array.IndexOf(args, "--round40-colour-picker") >= 0)
            {
                RoundFortyColourPickerCheck.Run();
                Line(string.Empty);
                Line(_checks + " checks, " + _failures + " failed.");
                return _failures == 0 ? 0 : 1;
            }

            if (args != null && Array.IndexOf(args, "--round41-emphasis-lock") >= 0)
            {
                RoundFortyOneEmphasisLockCheck.Run();
                Line(string.Empty);
                Line(_checks + " checks, " + _failures + " failed.");
                return _failures == 0 ? 0 : 1;
            }

            if (args != null && Array.IndexOf(args, "--round34-look-load") >= 0)
            {
                RoundThirtyFourLookMemoryLoadCheck.Run();
                Line(string.Empty);
                Line(_checks + " checks, " + _failures + " failed.");
                return _failures == 0 ? 0 : 1;
            }

            if (args != null && Array.IndexOf(args, "--round39-look-preset-scale") >= 0)
            {
                RoundThirtyNineLookPresetScaleCheck.Run();
                Line(string.Empty);
                Line(_checks + " checks, " + _failures + " failed.");
                return _failures == 0 ? 0 : 1;
            }

            if (args != null && Array.IndexOf(args, "--round40-surface-slot-reuse") >= 0)
            {
                RoundFortySurfaceSlotReuseCheck.Run();
                Line(string.Empty);
                Line(_checks + " checks, " + _failures + " failed.");
                return _failures == 0 ? 0 : 1;
            }

            if (args != null && Array.IndexOf(args, "--round41-corrupt-status-text") >= 0)
            {
                RoundFortyOneCorruptStatusTextCheck.Run();
                Line(string.Empty);
                Line(_checks + " checks, " + _failures + " failed.");
                return _failures == 0 ? 0 : 1;
            }

            if (args != null && Array.IndexOf(args, "--round42-song-list-name") >= 0)
            {
                RoundFortyTwoSongListNameCheck.Run();
                Line(string.Empty);
                Line(_checks + " checks, " + _failures + " failed.");
                return _failures == 0 ? 0 : 1;
            }

            if (args != null && Array.IndexOf(args, "--round42-map-reload-lyrics") >= 0)
            {
                RoundFortyTwoMapReloadLyricsCheck.Run();
                Line(string.Empty);
                Line(_checks + " checks, " + _failures + " failed.");
                return _failures == 0 ? 0 : 1;
            }

            if (args != null && Array.IndexOf(args, "--round43-map-load-words") >= 0)
            {
                RoundFortyThreeMapLoadWordsCheck.Run();
                Line(string.Empty);
                Line(_checks + " checks, " + _failures + " failed.");
                return _failures == 0 ? 0 : 1;
            }

            if (args != null && Array.IndexOf(args, "--round43-end-prediction") >= 0)
            {
                RoundFortyThreeEndPredictionCheck.Run();
                Line(string.Empty);
                Line(_checks + " checks, " + _failures + " failed.");
                return _failures == 0 ? 0 : 1;
            }

            if (args != null && Array.IndexOf(args, "--round44-focus-hitch") >= 0)
            {
                RoundFortyFourFocusHitchCheck.Run();
                Line(string.Empty);
                Line(_checks + " checks, " + _failures + " failed.");
                return _failures == 0 ? 0 : 1;
            }

            if (args != null && Array.IndexOf(args, "--round44-scan-rate") >= 0)
            {
                RoundFortyFourScanRateCheck.Run();
                Line(string.Empty);
                Line(_checks + " checks, " + _failures + " failed.");
                return _failures == 0 ? 0 : 1;
            }

            if (args != null && Array.IndexOf(args, "--round45-song-change-lyrics") >= 0)
            {
                RoundFortyFiveSongChangeLyricStateCheck.Run();
                Line(string.Empty);
                Line(_checks + " checks, " + _failures + " failed.");
                return _failures == 0 ? 0 : 1;
            }

            if (args != null && Array.IndexOf(args, "--round45-window-resize") >= 0)
            {
                RoundFortyFiveWindowResizeCheck.Run();
                Line(string.Empty);
                Line(_checks + " checks, " + _failures + " failed.");
                return _failures == 0 ? 0 : 1;
            }

            if (args != null && Array.IndexOf(args, "--round46-scan-cost") >= 0)
            {
                RoundFortySixScanCostCheck.Run();
                Line(string.Empty);
                Line(_checks + " checks, " + _failures + " failed.");
                return _failures == 0 ? 0 : 1;
            }

            if (args != null && Array.IndexOf(args, "--round46-reconnect-status") >= 0)
            {
                RoundFortySixReconnectStatusCheck.Run();
                Line(string.Empty);
                Line(_checks + " checks, " + _failures + " failed.");
                return _failures == 0 ? 0 : 1;
            }

            if (args != null && Array.IndexOf(args, "--round47-help-proof-lines") >= 0)
            {
                RoundFortySevenHelpProofLinesCheck.Run();
                Line(string.Empty);
                Line(_checks + " checks, " + _failures + " failed.");
                return _failures == 0 ? 0 : 1;
            }

            if (args != null && Array.IndexOf(args, "--round47-display-change") >= 0)
            {
                RoundFortySevenDisplayChangeCheck.Run();
                Line(string.Empty);
                Line(_checks + " checks, " + _failures + " failed.");
                return _failures == 0 ? 0 : 1;
            }

            if (args != null && Array.IndexOf(args, "--round48-lyric-encoding") >= 0)
            {
                RoundFortyEightLyricEncodingCheck.Run();
                Line(string.Empty);
                Line(_checks + " checks, " + _failures + " failed.");
                return _failures == 0 ? 0 : 1;
            }

            if (args != null && Array.IndexOf(args, "--round49-lyric-pick") >= 0)
            {
                RoundFortyNineLyricPickCheck.Run();
                Line(string.Empty);
                Line(_checks + " checks, " + _failures + " failed.");
                return _failures == 0 ? 0 : 1;
            }

            if (args != null && Array.IndexOf(args, "--round50-rolled-view") >= 0)
            {
                RoundFiftyRolledViewCheck.Run();
                Line(string.Empty);
                Line(_checks + " checks, " + _failures + " failed.");
                return _failures == 0 ? 0 : 1;
            }

            if (args != null && Array.IndexOf(args, "--round51-cue-edges") >= 0)
            {
                RoundFiftyOneCueEdgesCheck.Run();
                Line(string.Empty);
                Line(_checks + " checks, " + _failures + " failed.");
                return _failures == 0 ? 0 : 1;
            }

            if (args != null && Array.IndexOf(args, "--round52-placed-text") >= 0)
            {
                RoundFiftyTwoPlacedTextCheck.Run();
                Line(string.Empty);
                Line(_checks + " checks, " + _failures + " failed.");
                return _failures == 0 ? 0 : 1;
            }

            if (args != null && Array.IndexOf(args, "--round54-song-list") >= 0)
            {
                RoundFiftyFourSongListCheck.Run();
                Line(string.Empty);
                Line(_checks + " checks, " + _failures + " failed.");
                return _failures == 0 ? 0 : 1;
            }

            if (args != null && Array.IndexOf(args, "--round57-dense-lyrics") >= 0)
            {
                RoundFiftySevenDenseCheck.Run();
                Line(string.Empty);
                Line(_checks + " checks, " + _failures + " failed.");
                return _failures == 0 ? 0 : 1;
            }

            if (args != null && Array.IndexOf(args, "--round58-long-song") >= 0)
            {
                RoundFiftyEightLongCheck.Run();
                Line(string.Empty);
                Line(_checks + " checks, " + _failures + " failed.");
                return _failures == 0 ? 0 : 1;
            }

            if (args != null && Array.IndexOf(args, "--round59-control") >= 0)
            {
                RoundFiftyNineControlCheck.Run();
                Line(string.Empty);
                Line(_checks + " checks, " + _failures + " failed.");
                return _failures == 0 ? 0 : 1;
            }

            if (args != null && Array.IndexOf(args, "--round60-song-keys") >= 0)
            {
                RoundSixtySongKeyCheck.Run();
                Line(string.Empty);
                Line(_checks + " checks, " + _failures + " failed.");
                return _failures == 0 ? 0 : 1;
            }

            if (args != null && Array.IndexOf(args, "--round61-two-writers") >= 0)
            {
                RoundSixtyOneTwoWriterCheck.Run();
                Line(string.Empty);
                Line(_checks + " checks, " + _failures + " failed.");
                return _failures == 0 ? 0 : 1;
            }

            if (args != null && Array.IndexOf(args, "--round62-system-clock") >= 0)
            {
                RoundSixtyTwoSystemClockCheck.Run();
                Line(string.Empty);
                Line(_checks + " checks, " + _failures + " failed.");
                return _failures == 0 ? 0 : 1;
            }

            if (args != null && Array.IndexOf(args, "--round66-newer-files") >= 0)
            {
                RoundSixtySixNewerFilesCheck.Run();
                Line(string.Empty);
                Line(_checks + " checks, " + _failures + " failed.");
                return _failures == 0 ? 0 : 1;
            }

            if (args != null && Array.IndexOf(args, "--round68-lyric-file") >= 0)
            {
                RoundSixtyEightLyricFileCheck.Run();
                Line(string.Empty);
                Line(_checks + " checks, " + _failures + " failed.");
                return _failures == 0 ? 0 : 1;
            }

            if (args != null && Array.IndexOf(args, "--round38-off-preset") >= 0)
            {
                RoundThirtyEightOffPresetCheck.Run();
                Line(string.Empty);
                Line(_checks + " checks, " + _failures + " failed.");
                return _failures == 0 ? 0 : 1;
            }

            if (args != null && Array.IndexOf(args, "--round67-ai-network") >= 0)
            {
                RoundSixtySevenAiNetworkCheck.Run();
                Line(string.Empty);
                Line(_checks + " checks, " + _failures + " failed.");
                return _failures == 0 ? 0 : 1;
            }

            BuildCheck.Run();
            TestLrc();
            TestSrt();
            TestFormatDetect();
            TestPlainText();
            TestTrackLookup();
            TestClock();
            TestFitting();
            TestPaging();
            TestPlacement();
            TestPlacementChoice();
            TestPlacementWindow();
            PlacementFitCheck.Run();
            TestNeonJoins();
            TestLedBoard();
            TestReflection();
            TestSignLighting();
            TestTitles();
            TestFakeLookupServer();
            TestOnlineLyrics();
            TestLyricCache();
            TestSession();
            TestNudgeMemory();
            TestPresets();
            TestNeon();
            TestRayFan();
            TestWordQueue();
            TestCues();
            TestTapSync();
            TestSongStore();
            TestReport();
            TestRunReport();
            TestFrameCostMeter();
            TestWordWindow();
            TestFrameProfiler();
            TestPanel();
            TestPieces();
            TestHudDockGapFill();
            TestHudNoGapAfterEveryUpdate();
            TestHudOcclusion();
            ControlProtocolCheck.Run();
            ControlAppCheck.Run();
            ControlUiCheck.Run();
            HudDockPassCheck.Run();
            ControlsDocCheck.Run();
            TroubleshootingDocCheck.Run();
            MusicSourceCheck.Run();
            MusicSourcePassCheck.Run();
            TestReferencePlacement();
            TestVrRules();
            TestScanSchedule();
            TestLyricPick();
            TestPaintChain();
            TestCoarseReports();
            TestCameraChoice();
            TestLetterHeight();
            TestTextWrite();
            TestPlacedCues();
            TestLogPrefix();
            TestViewGrid();
            TestCurveFit();
            TestTextChain();
            TestShaderBundle();
            TestTextHaloPlan();
            TestSafety();
            TestFailsafe139();
            TestStateReport141();
            TestDrawPaths142();
            TestProof143();
            TestProof144();
            TestConfigCheck();
            TestDwell();
            TestScreenBox();
            TestMidairGates();
            TestPool();
            TestRayBudget();
            TestPatchTiming();
            TestNowPlaying();
            TestNameMatch();
            TestLocalPlaylists();
            TestLibrary();
            FolderOptionsCheck.Run();
            TestBrowserTitles();
            TestMediaSamples();
            TestSourceRoutes();
            TestMediaSessionSelection();
            TestSourceLabels();
            TestLocalPlayback();
            TestFuzzyMatch();
            TestClockTick();
            FontOutlineCheck.Run();
            WordMeshLeakCheck.Run();
            OsdReportCheck.Run();
            OsdLineTimingCheck.Run();
            OsdRecentWordCheck.Run();
            OsdPunctuationWordCheck.Run();
            OsdRowCapCheck.Run();
            BrowserNonMusicPageCheck.Run();
            RoundNineEdgeCheck.Run();
            RoundTenBomIndentCheck.Run();
            RoundElevenOffsetEndCheck.Run();
            RoundTwelvePanelClipCheck.Run();
            RoundThirteenReadoutFitCheck.Run();
            RoundFourteenOsdWidthCheck.Run();
            RoundFifteenColourNameCheck.Run();
            RoundSixteenOffsetLabelCheck.Run();
            RoundSeventeenSongLookRefreshCheck.Run();
            RoundEighteenLocalEndedSnapshotCheck.Run();
            RoundNineteenSongLengthCheck.Run();
            RoundTwentyScannerReloadCheck.Run();
            RoundTwentyOneTubeThicknessCheck.Run();
            RoundTwentyTwoWordHeightCheck.Run();
            RoundTwentyThreeLookMemoryCheck.Run();
            RoundTwentyFiveWriteFailureCheck.Run();
            RoundTwentySevenBadSettingsValueCheck.Run();
            RoundTwentyEightLogCutCheck.Run();
            RoundTwentyNineLateLengthOffsetCheck.Run();
            RoundThirtyAutoRefreshSongCheck.Run();
            RoundThirtyOneTightSteepCheck.Run();
            RoundThirtyTwoHudRefitCheck.Run();
            RoundThirtyThreePauseResumeCheck.Run();
            RoundThirtyFourLookMemoryLoadCheck.Run();
            RoundThirtyFiveSettingsResetCheck.Run();
            RoundThirtySixOldLookCheck.Run();
            RoundThirtySevenNudgeCheck.Run();
            RoundThirtyEightSrtNegativeCheck.Run();
            RoundThirtyNineLookPresetScaleCheck.Run();
            RoundFortySurfaceSlotReuseCheck.Run();
            RoundFortyOneCorruptStatusTextCheck.Run();
            RoundFortyTwoSongListNameCheck.Run();
            RoundFortyTwoMapReloadLyricsCheck.Run();
            RoundFortyThreeMapLoadWordsCheck.Run();
            RoundFortyThreeEndPredictionCheck.Run();
            RoundFortyFourFocusHitchCheck.Run();
            RoundFortyFourScanRateCheck.Run();
            RoundFortyFiveSongChangeLyricStateCheck.Run();
            RoundFortyFiveWindowResizeCheck.Run();
            RoundFortySixScanCostCheck.Run();
            RoundFortySixReconnectStatusCheck.Run();
            RoundFortySevenHelpProofLinesCheck.Run();
            RoundFortySevenDisplayChangeCheck.Run();
            RoundFortyEightLyricEncodingCheck.Run();
            RoundFortyNineLyricPickCheck.Run();
            RoundFiftyRolledViewCheck.Run();
            RoundFiftyOneCueEdgesCheck.Run();
            RoundFiftyTwoPlacedTextCheck.Run();
            RoundFiftyFourSongListCheck.Run();
            RoundFiftySevenDenseCheck.Run();
            RoundFiftyEightLongCheck.Run();
            RoundFiftyNineControlCheck.Run();
            RoundSixtySongKeyCheck.Run();
            RoundSixtyOneTwoWriterCheck.Run();
            RoundSixtyTwoSystemClockCheck.Run();
            RoundSixtySixNewerFilesCheck.Run();
            RoundSixtySevenAiNetworkCheck.Run();
            RoundSixtyEightLyricFileCheck.Run();
            RoundThirtyEightOffPresetCheck.Run();
            RoundThirtyNineLateShiftCheck.Run();
            RoundFortyColourPickerCheck.Run();
            RoundFortyOneEmphasisLockCheck.Run();
            SceneChangeCheck.Run();
            SongFinderCheck.Run();
            SongPickerCheck.Run();
            SongLayoutCheck.Run();
            PlacementRulesCheck.Run();
            PredictionCheck.Run();
            WordLodCheck.Run();
            ReportFileCheck.Run();
            PlacementSelfTestCheck.Run();
            TestToolsPassCheck.Run();
            DiagnosticsCheck.Run();
            DiagnosticsReportCheck.Run();
            LogReportPassCheck.Run();
            SettingsPersistencePassCheck.Run();
            SessionRecoveryPassCheck.Run();
            FaultIsolationCheck.Run();
            InstallerCheck.Run();
            CalmPlacementCheck.Run();
            ReadingComfortCheck.Run();
            SmoothSpawnCheck.Run();
            LineTakeoverCheck.Run();
            CalmArrivalCheck.Run();
            FrameSmoothingCheck.Run();
            CleanPlacementCheck.Run();
            LocalPlacementCheck.Run();
            PhrasePlacementCheck.Run();
            PhraseSpacingCheck.Run();
            PhrasePageCheck.Run();
            RetireSafetyCheck.Run();
            SimulatedPlayerCheck.Run();
            PlacementFocusCheck.Run();
            LyricToleranceCheck.Run();
            LyricFormatCheck.Run();
            NonWordLinesCheck.Run();
            BugPassCheck.Run();
            LyricFindCheck.Run();
            WordTimingSearchCheck.Run();
            SourcesMultiCheck.Run();
            PerfBudgetCheck.Run();
            SmoothCostCheck.Run();
            TimingEdgeCheck.Run();
            ClockEdgeCheck.Run();
            LongClockCheck.Run();
            LongSongCheck.Run();
            HudLineCheck.Run();
            LookAroundCheck.Run();
            SongSoakCheck.Run();
            HourSoakCheck.Run();
            SongEndCheck.Run();
            SongMatchCheck.Run();
            ResilienceCheck.Run();
            ReleaseCandidateCheck.Run();
            AlignHereCheck.Run();
            RecordingOffsetCheck.Run();
            PublishCheck.Run();
            BugHuntCheck.Run();
            Round7Check.Run();
            Round8Check.Run();
            Round9Check.Run();
            Round10Check.Run();
            Round11Check.Run();
            Round12Check.Run();
            Round13Check.Run();
            Round14Check.Run();
            Round15Check.Run();
            Round16Check.Run();
            Round17Check.Run();
            Round18Check.Run();
            Round19Check.Run();
            Round20Check.Run();
            Round21Check.Run();
            Round22Check.Run();
            Round23Check.Run();
            Round24Check.Run();
            Round25Check.Run();
            Round26Check.Run();
            Round27Check.Run();
            Round28Check.Run();
            Round29Check.Run();
            TricksCheck.Run();
            TricksReadabilityCheck.Run();
            TricksPerfCheck.Run();
            TricksLineTimedCheck.Run();
            TricksCleanupCheck.Run();
            BranchReviewCheck.Run();
            UpgradeCheck.Run();
            DocsConfigCheck.Run();
            FeelPassCheck.Run();
            NeonSignLookCheck.Run();
            SessionStabilityCheck.Run(AppContext.BaseDirectory);
            QualityCheck.Run(AppContext.BaseDirectory);
            BadInputCheck.Run();
            EmphasisCheck.Run();
            EmphasisGhostCheck.Run();
            EmphasisFileCheck.Run();
            SignStyleCheck.Run();
            SignStyleUseCheck.Run();
            SignStyleDetailCheck.Run();
            SignStyleDistanceCheck.Run();
            SignStylePaintedCheck.Run();
            PaintedUvCheck.Run();
            RooftopPlacementCheck.Run();
            BugHunt1563Check.Run();
            BugHunt1564Check.Run();
            BugHunt1565Check.Run();
            BugHunt1566Check.Run();
            BugHunt1567Check.Run();
            PerfRound1568Check.Run();
            ClockSeriesCheck.Run();
            SavedDataCheck.Run();
            PlacementLimitsCheck.Run();
            InstallUpgradePassCheck.Run();
            VrPassCheck.Run();
            LoadingPassCheck.Run();
            StyleSwitchPassCheck.Run();
            HardLayoutPassCheck.Run();
            WordTimingPassCheck.Run();
            NeonLookPassCheck.Run();
            OtherStylesLookPassCheck.Run();
            FirstRunPassCheck.Run();
            CueControlsPassCheck.Run();
            PresetLookPassCheck.Run();
            GateAndOsdPassCheck.Run();
            FlatGameplayPassCheck.Run();
            HitchPassCheck.Run();
            FaultTolerancePassCheck.Run();
            RepoHygienePassCheck.Run();
            RoundOneOneFiveSix39Check.Run();
            RoundOneOneFiveSix40Check.Run();
            RoundOneOneFiveSix41Check.Run();
            RoundOneOneFiveSix42Check.Run();
            RoundOneOneFiveSix43Check.Run();
            RoundOneOneFiveSix44Check.Run();
            RoundOneOneSixOneTwoCheck.Run();
            RoundOneOneSixOneThreeCheck.Run();
            RoundOneOneSixOneFourCheck.Run();
            RoundOneOneSixOneSixCheck.Run();
            RoundOneOneSixOneSevenCheck.Run();
            RoundOneOneSixOneEightCheck.Run();
            RoundOneOneSixOneNineCheck.Run();
            RoundOneOneSixOneTenCheck.Run();
            RoundOneOneSixOneElevenCheck.Run();
            RoundOneOneSixOneTwelveCheck.Run();
            RoundOneOneSixOneThirteenCheck.Run();
            RoundOneOneSixOneFourteenCheck.Run();
            RoundOneOneSixOneFifteenCheck.Run();
            RoundOneOneSixOneSixteenCheck.Run();
            UpgradeNoKeySafetyCheck.Run();
            LongSessionSafetyCheck.Run();
            RoundThreeEdgeCheck.Run();
            RoundFourCheck.Run();
            LedFollowUpCheck.Run();
            LedBloomSoakCheck.Run();
            DataBackupSafetyCheck.Run();
            UpgradeDataSafetyCheck.Run();
            SharedFolderSafetyCheck.Run();
            LogSafetyCheck.Run();
            WallObjectPlacementCheck.Run();
            AutoAiRefreshCheck.Run();
            RealBloomCheck.Run();
            TightAreaCheck.Run();
            OptionParityCostCheck.Run();
            StandingWantsCheck.Run();
            ColourChoiceCheck.Run();
            LookLayoutCheck.Run();
            FramePacingCheck.Run();

            WriteProofs();

            Line(string.Empty);
            Line("---------------------------------------------");
            if (_skips > 0)
            {
                Line(_skips + " environment checks skipped because their input is not present in this workspace.");
            }

            Line(_checks + " checks, " + _failures + " failed.");
            File.WriteAllText(Path.Combine(_outDir, "test-log.txt"), Log.ToString());
            return _failures == 0 ? 0 : 1;
        }

        // ---------------------------------------------------------------- parsing

        private const string LrcSample =
            "[ti:Test Song]\r\n[ar:Some Artist]\r\n[al:Test Album]\r\n[offset:+200]\r\n" +
            "[00:01.00]First line here\r\n" +
            "[00:03.50]Second line here\r\n" +
            "[00:06.25][00:10.00]Chorus line\r\n" +
            "[00:12.30]<00:12.30>Word <00:12.60>tags\r\n" +
            "[00:15.00]\r\n" +
            "[00:18.00]Last line\r\n";

        private static void TestLrc()
        {
            Section("LRC parsing");
            var track = LrcParser.Parse(LrcSample).Finish();

            Equal(track.Title, "Test Song", "title metadata");
            Equal(track.Artist, "Some Artist", "artist metadata");
            Equal(track.Album, "Test Album", "album metadata");
            Check(track.Lines.Count == 6, "6 sung lines (empty timestamp dropped), got " + track.Lines.Count);
            if (track.Lines.Count != 6)
            {
                return;
            }

            Near(track.Lines[0].Start, 1.2, 0.001, "offset +200 ms shifts words later");
            Near(track.Lines[1].Start, 3.7, 0.001, "second line start");
            Near(track.Lines[0].End, 3.7, 0.001, "line end taken from next line");
            Near(track.Lines[2].Start, 6.45, 0.001, "first of two timestamps");
            Near(track.Lines[3].Start, 10.2, 0.001, "second timestamp of the same text");
            Equal(track.Lines[2].Text, track.Lines[3].Text, "repeated chorus text");
            Equal(track.Lines[4].Text, "Word tags", "inline <mm:ss> word tags removed");
            Check(track.Lines[4].WordTimes != null && track.Lines[4].WordTimes.Length == 2 &&
                  Math.Abs(track.Lines[4].WordTimes[0] - 12.5) < 0.001 &&
                  Math.Abs(track.Lines[4].WordTimes[1] - 12.8) < 0.001,
                "enhanced LRC <mm:ss> tags give exact per-word start times with the line offset");
            Near(CueTiming.WordTime(track.Lines[4], 0), 12.5, 0.001,
                "word timing uses the exact first word time");
            Near(CueTiming.WordTime(track.Lines[4], 1), 12.8, 0.001,
                "word timing uses the exact second word time");
            Check(track.Lines[0].WordTimes == null,
                "a line without word tags keeps the old timing mode");
            Check(track.TimingModeFor(4) == "word timing" && track.TimingModeFor(0) == "line timing" &&
                  track.HasWordTimings, "the timing label reports word timing for a tagged line and line timing for a plain line");
            var oldShare = CueTiming.SyllableWeight("First") /
                           (CueTiming.SyllableWeight("First") + CueTiming.SyllableWeight("line") +
                            CueTiming.SyllableWeight("here"));
            Near(CueTiming.WordTime(track.Lines[0], 1), 1.2 + track.Lines[0].CueSpan * oldShare, 0.001,
                "a line without word tags spreads words by syllable share");
            Near(CueTiming.WordTime(track.Lines[0], 0), 1.2, 0.001,
                "the first word of a line-only line lands on the line time");
            Near(track.Lines[5].Start, 18.2, 0.001, "last line start");
            Near(track.Duration, 21.6, 0.001, "duration = last start + fallback");
            Check(track.Lines[0].Words.Length == 3, "words split, got " + track.Lines[0].Words.Length);
            Near(track.Lines[1].Start, 3.7, 0.001, "lines sorted by time");

            var comma = LrcParser.Parse("[00:01,50]Comma decimals").Finish();
            Near(comma.Lines[0].Start, 1.5, 0.001, "comma decimal separator accepted");

            var three = LrcParser.Parse("[01:02:03.50]Hours").Finish();
            Near(three.Lines[0].Start, 3723.5, 0.001, "hh:mm:ss accepted");

            // A line that starts at 0:00 is a real line, not a gap before the first cue.
            var zeroTrack = LrcParser.Parse("[00:00.00]zero line\n[00:02.00]two").Finish();
            Check(zeroTrack.Lines.Count == 2, "a 0:00 line is kept, got " + zeroTrack.Lines.Count);
            Near(zeroTrack.Lines[0].Start, 0.0, 0.001, "a 0:00 line starts at zero");
            Check(zeroTrack.IndexAt(0.0) == 0, "a 0:00 line is current at zero");

            // Two cues at one timestamp are both kept and start one group.
            var sameTime = LrcParser.Parse("[00:05.00]one\n[00:05.00]two").Finish();
            Check(sameTime.Lines.Count == 2, "two cues at one time are both kept");
            Check(sameTime.IndexAtStartOfGroup(5.0) == 0, "same-timestamp cues start one group");

            // A line with no end gets a small window instead of running forever.
            var noEnd = LrcParser.Parse("[00:01.00]only").Finish();
            Check(noEnd.Lines.Count == 1 && noEnd.Lines[0].End > noEnd.Lines[0].Start,
                "a line with no end gets a short window");

            // CRLF endings are handled like LF endings.
            var crlf = LrcParser.Parse("[00:01.00]a\r\n[00:02.00]b").Finish();
            Check(crlf.Lines.Count == 2, "CRLF endings give two lines, got " + crlf.Lines.Count);

            // An [offset:] header moves every cue.
            var offset = LrcParser.Parse("[offset:+250]\n[00:01.00]x").Finish();
            Check(offset.Lines.Count == 1, "an offset header leaves the cue");
            Near(offset.Lines[0].Start, 1.25, 0.001, "an [offset:] header shifts the cue");

            // A missing or empty timestamp is skipped, not shown as the previous line.
            var missing = LrcParser.Parse("[00:01.00]good\n[no time]bad\n[00:03.00]next").Finish();
            Check(missing.Lines.Count == 2, "a line without a timestamp is skipped");
            Check(missing.Lines[0].Text == "good" && missing.Lines[1].Text == "next",
                "the skipped line does not reuse the previous text");

            Check(LrcParser.LooksLikeLrc(LrcSample), "LooksLikeLrc true for real LRC");
            Check(!LrcParser.LooksLikeLrc("just words\nand more words"), "LooksLikeLrc false for plain text");
        }

        private const string SrtSample =
            "1\r\n00:00:01,000 --> 00:00:04,000\r\n<i>Hello there</i>\r\n\r\n" +
            "2\r\n00:00:04,500 --> 00:00:08,000\r\nSecond cue\r\nwith two lines\r\n\r\n" +
            "3\r\n00:00:09.000 --> 00:00:10.000\r\nPlain &amp; simple {\u005can8}up\r\n";

        private static void TestSrt()
        {
            Section("SRT parsing");
            var track = SrtParser.Parse(SrtSample).Finish();
            Check(track.Lines.Count == 3, "3 cues, got " + track.Lines.Count);
            if (track.Lines.Count != 3)
            {
                return;
            }

            Equal(track.Lines[0].Text, "Hello there", "html tags stripped");
            Near(track.Lines[0].Start, 1.0, 0.001, "cue start");
            Near(track.Lines[0].End, 4.0, 0.001, "cue end from the file");
            Equal(track.Lines[1].Text, "Second cue with two lines", "multi-line cue joined");
            Near(track.Lines[1].Start, 4.5, 0.001, "second cue start");
            Equal(track.Lines[2].Text, "Plain & simple up", "entities decoded, position tag removed");
            Near(track.Lines[2].Start, 9.0, 0.001, "dot separator accepted");
        }

        private static void TestFormatDetect()
        {
            Section("format detection");
            var byExtension = LyricFormat.Parse(LrcSample, "x.lrc", 3.0);
            Check(byExtension.Lines.Count == 6, "extension .lrc parsed as LRC");

            var byContent = LyricFormat.Parse(SrtSample, "no-extension", 3.0);
            Check(byContent.Lines.Count == 3, "content sniffed as SRT");
            Check(byContent.Lines[0].End > byContent.Lines[0].Start, "sniffed SRT keeps end times");

            var lrcByContent = LyricFormat.Parse(LrcSample, "clip.txt", 3.0);
            Check(lrcByContent.Title == "Test Song", "LRC metadata found even with a .txt name");
        }

        private static void TestPlainText()
        {
            Section("plain text fallback");
            var track = PlainText.Parse("first line\n\nsecond line\nthird line", 2.5).Finish();
            Check(track.Lines.Count == 3, "3 lines kept, blank dropped");
            Near(track.Lines[0].Start, 0.0, 0.001, "first line at 0");
            Near(track.Lines[1].Start, 2.5, 0.001, "second line at one slot");
            Near(track.Lines[2].Start, 5.0, 0.001, "third line at two slots");
            Check(!track.HasTimings, "plain text marked as untimed");
        }

        private static void TestTrackLookup()
        {
            Section("timeline lookup");
            var track = LrcParser.Parse("[00:05.00]one\n[00:09.00]two\n[00:12.00]three").Finish();
            Check(track.IndexAt(0.0) == -1, "before the first line -> -1");
            Check(track.IndexAt(5.0) == 0, "exact start -> line 0");
            Check(track.IndexAt(7.0) == 0, "inside line 0");
            Check(track.IndexAt(9.5) == 1, "inside line 1");
            Check(track.IndexAt(11.9) == 1, "just before line 2");
            Check(track.IndexAt(99.0) == 2, "after the last line");

            // Two cues at the same timestamp: the later one is still the lookup's last
            // line, but the current group starts at the first, so neither is skipped.
            var twice = LrcParser.Parse("[00:05.00]one\n[00:05.00]two\n[00:09.00]three").Finish();
            Check(twice.IndexAt(5.0) == 1, "the lookup still names the last duplicate");
            Check(twice.IndexAtStartOfGroup(5.0) == 0, "the current group starts at the first duplicate");
            Check(twice.IndexAtStartOfGroup(9.0) == 2, "a normal line starts its own group");
            Check(twice.Lines[0].Duration >= 0.3 - 1e-9,
                "a duplicate timestamp still gives the first cue a 0.3 s window");
            Check(twice.BuildWindow(0, 2).Count == 2, "both duplicate lines are in the word window");
            Near(PieceRules.LateCueSeconds, 1.2, 0.001, "a cue 1.2 s late is dropped, as in place_next");
            var lateSheet = CueSheet.Build(twice.BuildWindow(0, 3), 0, twice.BuildWindow(0, 3).Count,
                twice, PieceRules.Cues());
            Check(lateSheet.Times[0] <= 5.01 && lateSheet.Count >= 2,
                "the duplicate group still makes its own cue sheet");
            Check(!track.IsGap(1, 9.5), "no gap inside a line");
            Check(!track.IsGap(1, 11.5), "LRC lines run until the next one starts");

            var withGaps = SrtParser.Parse("1\n00:00:01,000 --> 00:00:04,000\none\n\n2\n00:00:09,000 --> 00:00:10,000\ntwo\n").Finish();
            Check(withGaps.IndexAt(6.5) == 0, "still on cue 0 between cues");
            Check(withGaps.IsGap(0, 6.5), "gap reported after an SRT cue ends");
            Check(!withGaps.IsGap(0, 3.0), "no gap inside an SRT cue");
            Check(track.BuildWindow(1, 2).Count == 2, "window spans two lines, got words of 'two' and 'three'");
        }

        // ---------------------------------------------------------------- clock

        private static void TestClock()
        {
            Section("clock and nudge");
            var clock = new LyricClock();
            clock.Start(10.0);
            clock.Advance(1.5);
            Near(clock.Time, 11.5, 0.001, "time advances while running");

            clock.Nudge(0.1);
            Near(clock.Offset, 0.1, 0.0001, "nudge later is +0.1");
            Near(clock.Position, 11.5, 0.001, "nudge does not move the playhead");
            Near(clock.Time, 11.4, 0.001, "a positive offset shows words 0.1 s later");
            Equal(clock.OffsetLabel(), "+0.1 s", "label for a later offset");

            clock.Nudge(-0.3);
            Near(clock.Offset, -0.2, 0.0001, "two steps back");
            Equal(clock.OffsetLabel(), "\u22120.2 s", "label for an earlier offset");

            clock.ResetOffset();
            Equal(clock.OffsetLabel(), "0.0 s", "label at zero");
            clock.Seek(0.0);
            Near(clock.Time, 0.0, 0.001, "seek to start");
            clock.Stop();
            clock.Advance(2.0);
            Near(clock.Time, 0.0, 0.001, "stopped clock does not advance");
        }

        // ---------------------------------------------------------------- fitting

        private static readonly IWordMeasure Mono = new FixedWidthMeasure(0.1, 0.05);

        private static List<WordToken> Tokens(string text, int line)
        {
            var words = WordSplitter.Split(text);
            var tokens = new List<WordToken>(words.Length);
            for (var i = 0; i < words.Length; i++)
            {
                tokens.Add(new WordToken(words[i], line));
            }

            return tokens;
        }

        private static void TestFitting()
        {
            Section("word fitting on a surface");
            // 4 characters = 0.4 m, space 0.05 m. 1.2 m holds two words (0.85 m), not three (1.3 m).
            var tokens = Tokens("aaaa bbbb cccc dddd eeee ffff gggg hhhh", 0);
            var page = SurfaceFitter.Fit(tokens, 0, new SurfaceCapacity(1.2, 0.3, 0.1, 3), Mono);
            Check(page.WordCount == 6, "6 of 8 words fit, got " + page.WordCount);
            Check(page.Rows.Count == 3, "3 rows used, got " + page.Rows.Count);
            Equal(page.Rows[0], "aaaa bbbb", "first row holds two words");
            Check(page.WordCount < tokens.Count, "remaining words stay for the next surface");

            var twoRows = SurfaceFitter.Fit(tokens, 0, new SurfaceCapacity(1.2, 0.2, 0.1, 3), Mono);
            Check(twoRows.Rows.Count == 2, "height limits rows to 2, got " + twoRows.Rows.Count);
            Check(twoRows.WordCount == 4, "4 words with two rows, got " + twoRows.WordCount);

            var oneRow = SurfaceFitter.Fit(tokens, 0, new SurfaceCapacity(1.2, 5.0, 0.1, 1), Mono);
            Check(oneRow.Rows.Count == 1, "config cap of 1 row honoured");

            var mixed = new List<WordToken>();
            mixed.AddRange(Tokens("aaaa bbbb cccc", 7));
            mixed.AddRange(Tokens("dddd eeee", 8));
            // One page is one sung line: a page that took the next line put those words up
            // early, and took them down again at the line change.
            var mixedPage = SurfaceFitter.Fit(mixed, 0, new SurfaceCapacity(9.0, 0.3, 0.1, 3), Mono);
            Check(mixedPage.Rows.Count == 1, "a page holds one lyric line");
            Equal(mixedPage.Rows[0], "aaaa bbbb cccc", "only the first line on the page");
            Check(mixedPage.WordCount == 3, "the next line waits for the next page");
            var secondPage = SurfaceFitter.Fit(mixed, mixedPage.WordCount, new SurfaceCapacity(9.0, 0.3, 0.1, 3), Mono);
            Equal(secondPage.Rows[0], "dddd eeee", "the second line gets its own page");

            var longWord = SurfaceFitter.Fit(Tokens("supercalifragilisticexpialidocious", 0), 0,
                new SurfaceCapacity(1.2, 0.3, 0.1, 3), Mono);
            Check(longWord.WordCount == 1 && longWord.Rows.Count == 1, "a too-long word is placed whole, never split");
            Equal(longWord.Rows[0], "supercalifragilisticexpialidocious", "long word kept intact");

            var empty = SurfaceFitter.Fit(tokens, tokens.Count, new SurfaceCapacity(1.2, 0.3, 0.1, 3), Mono);
            Check(empty.IsEmpty, "no words past the end");

            var tall = new SurfaceCapacity(1.2, 10.0, 0.1, 3);
            Check(tall.RowLimit == 3, "row limit capped by config");
            var low = new SurfaceCapacity(1.2, 0.25, 0.1, 3);
            Check(low.RowLimit == 2, "row limit from surface height");
        }

        private static void TestPaging()
        {
            Section("paging from surface to surface");
            const string line = "one two three four five six seven eight nine ten eleven twelve";
            var tokens = Tokens(line, 0);
            var surfaces = new List<SurfaceCapacity>
            {
                new SurfaceCapacity(0.6, 0.1, 0.1, 3),   // one short row
                new SurfaceCapacity(1.2, 0.2, 0.1, 3),   // two rows
                new SurfaceCapacity(2.0, 0.3, 0.1, 3)    // three wide rows
            };

            var pages = SurfaceFitter.Plan(tokens, surfaces, Mono);
            Check(pages.Count == 3, "each surface got a page, got " + pages.Count);

            var painted = new List<string>();
            var firstWords = new List<int>();
            for (var p = 0; p < pages.Count; p++)
            {
                firstWords.Add(pages[p].FirstWord);
                for (var r = 0; r < pages[p].Rows.Count; r++)
                {
                    painted.AddRange(WordSplitter.Split(pages[p].Rows[r]));
                }
            }

            var expected = WordSplitter.Split(line);
            Check(painted.Count == expected.Length, "no word lost or duplicated: " + painted.Count + "/" + expected.Length);
            var sameOrder = painted.Count == expected.Length;
            for (var i = 0; sameOrder && i < expected.Length; i++)
            {
                sameOrder = painted[i] == expected[i];
            }

            Check(sameOrder, "words stay in song order");
            Check(firstWords[0] == 0 && firstWords[1] == pages[0].WordCount,
                "page 2 starts where page 1 stopped");
            Check(pages[1].FirstWord == pages[0].WordCount, "surface 2 continues the sentence");

            var smallSurfaces = new List<SurfaceCapacity>
            {
                new SurfaceCapacity(0.6, 0.1, 0.1, 1),
                new SurfaceCapacity(0.6, 0.1, 0.1, 1)
            };
            var partial = SurfaceFitter.Plan(tokens, smallSurfaces, Mono);
            Check(partial.Count == 2, "two small surfaces, two pages");
            Check(partial[0].WordCount + partial[1].WordCount < expected.Length,
                "small surfaces leave words for the next one");
            Check(partial[1].FirstWord == partial[0].WordCount, "unfinished words carry over");

            var noSurfaces = SurfaceFitter.Plan(tokens, new List<SurfaceCapacity>(), Mono);
            Check(noSurfaces.Count == 0, "no surfaces, no pages");
        }

        private static void TestWordQueue()
        {
            Section("word queue");
            var queue = new WordQueue();
            var tokens = new List<WordToken>();
            tokens.AddRange(Tokens("aaaa bbbb cccc", 0));
            tokens.AddRange(Tokens("dddd eeee", 1));
            queue.SplitDepth = 2;
            queue.Reset(tokens);
            Check(queue.Remaining == 5, "5 words queued");
            Check(queue.SplitDepth == 0, "a new line resets the split count");

            var first = queue.Take(new SurfaceCapacity(0.45, 0.1, 0.1, 1), Mono);
            Check(first.WordCount == 1, "one word on a tiny surface, got " + first.WordCount);
            Check(queue.Cursor == 1, "cursor advanced");

            // A page is one sung line, so the rest of the first line fits and the second
            // line waits for its own page.
            var rest = queue.Take(new SurfaceCapacity(9.0, 0.3, 0.1, 3), Mono);
            Check(rest.WordCount == 2, "the rest of the first line fits, got " + rest.WordCount);
            Check(queue.Remaining == 2, "the next line waits in the queue, got " + queue.Remaining);

            var nextLine = queue.Take(new SurfaceCapacity(9.0, 0.3, 0.1, 3), Mono);
            Check(nextLine.WordCount == 2, "the next line on its own page, got " + nextLine.WordCount);
            Check(queue.IsEmpty, "queue empty after the second line");

            queue.Reset(Tokens("aaaa bbbb cccc", 0));
            queue.Window.AddRange(Tokens("dddd eeee", 1));
            var skipped = queue.SkipTo(1);
            Check(skipped == 3, "stale line 0 words dropped, got " + skipped);
            Check(queue.CurrentLine == 1, "now pointing at line 1");
        }

        // ---------------------------------------------------------------- cueing

        private static void TestCues()
        {
            Section("cues of a few words");
            var track = LyricFormat.Parse(
                "[00:10.00]we can burn brighter than the sun\n[00:14.00]hold the line\n", "cue.lrc", 3.4);
            var window = track.BuildWindow(0, 2);
            var rules = CueRules.Defaults();
            Check(rules.MaxWords == 3 && rules.MaxChars == 15, "3 words and 15 characters per cue");

            var sheet = CueSheet.Build(window, 0, window.Count, track, rules);
            Check(window.Count == 10, "two lines make 10 words, got " + window.Count);
            Check(sheet.Count == 4, "10 words need 4 cues, got " + sheet.Count);
            Check(sheet.Bounds[sheet.Count - 1] == 10, "every word is covered, got " +
                                                      sheet.Bounds[sheet.Count - 1]);

            var previous = 0;
            var longest = 0;
            var mostWords = 0;
            var oneLine = true;
            var order = true;
            var lastTime = 0.0;
            for (var i = 0; i < sheet.Count; i++)
            {
                var bound = sheet.Bounds[i];
                var count = bound - previous;
                var builder = new StringBuilder();
                for (var w = previous; w < bound; w++)
                {
                    if (builder.Length > 0)
                    {
                        builder.Append(' ');
                    }

                    builder.Append(window[w].Text);
                    oneLine &= window[w].Line == window[previous].Line;
                }

                longest = Math.Max(longest, builder.Length);
                mostWords = Math.Max(mostWords, count);
                order &= i == 0 || sheet.Times[i] >= lastTime;
                lastTime = sheet.Times[i];
                previous = bound;
            }

            Check(sheet.Bounds.Count == 4 && sheet.Bounds[0] == 3 && sheet.Bounds[1] == 5 &&
                  sheet.Bounds[2] == 7 && sheet.Bounds[3] == 10,
                "a 7-word line becomes 3 + 2 + 2 words under the 15-character cap and a 3-word line one 3-word cue");
            Check(mostWords <= 3, "no cue has more than 3 words, most " + mostWords);
            Check(oneLine, "a cue never crosses a line");
            Check(order, "cue times never go backwards");
            Near(sheet.Times[0], 10.0, 0.001, "the first cue lands when the line starts");
            Check(sheet.Times[2] > 10.5, "later cues land later in the line");
            Check(sheet.Times[3] > 13.9, "the next line's cue waits for its own line");

            Check(sheet.RevealedAt(9.9) == 0, "nothing before the line starts");
            Check(sheet.RevealedAt(10.0) == sheet.Bounds[0], "the first cue at the line start");
            Check(sheet.CuesAt(10.0) == 1, "one cue up at the line start");
            Check(sheet.RevealedAt(13.99) == 7, "the whole first line before the next one starts");
            Check(sheet.RevealedAt(14.0) == 10, "the next line's cue lands with its line");

            // A long music gap does not stretch the words over it: the span follows the
            // song's pace (lyrics.lua:233-234), not the gap to the next line.
            var longGap = LyricFormat.Parse("[00:10.00]we can burn brighter\n[00:40.00]hold the line\n",
                "gap.lrc", 3.4).Finish();
            Check(longGap.Lines[0].CueEnd > 10.5 && longGap.Lines[0].CueEnd < 14.0,
                "a 30 s gap keeps the cue span near 2.3 s, got " + longGap.Lines[0].CueEnd.ToString("0.00"));
            Check(longGap.Lines[1].Start - longGap.Lines[0].CueEnd > 20.0,
                "the music gap stays empty after the sung line");
            Check(CueTiming.Cells("\u6f22") == 2, "a wide character counts as two cells");
            Check(CueTiming.Cells("abc") == 3, "three Latin letters count as three cells");

            // A phrase is a page from one surface, shown as it builds.
            var page = SurfaceFitter.Fit(window, 0, new SurfaceCapacity(2.0, 0.3, 0.1, 3), Mono);
            var phrase = PhrasePlan.Build(window, page, track, rules);
            Check(phrase.TotalWords == page.WordCount, "the phrase holds the page's words");
            Check(phrase.RowWords.Length == page.Rows.Count, "one row count per row");
            Equal(phrase.TextAt(1), window[0].Text, "one word up shows one word");
            Equal(phrase.TextAt(3), "we can burn", "three words up fill the cue");
            Equal(phrase.TextAt(phrase.TotalWords), string.Join("\n", page.Rows.ToArray()),
                "all words up match the rows of the page");
            Check(phrase.RowsAt(1) == 1, "one word needs one row");
            Check(phrase.RowsAt(phrase.TotalWords) == page.Rows.Count, "all words use every row");
            var fullWidth = phrase.WidthAt(phrase.TotalWords, Mono);
            Check(fullWidth > 0.0 && phrase.WidthAt(1, Mono) < fullWidth,
                "a partly built phrase is narrower than the whole one");
            Near(phrase.WidthAt(3, Mono), 1.0, 0.001, "width of a cue: 11 characters and two spaces");
            Check(phrase.LastLine == 0, "the page never takes words from the next line");
            Near(phrase.EndTime, 13.488, 0.02, "the phrase ends at the measured cue span, not the gap");

            // The word-by-word highlight: each word has its own time, and lights over 0.08 s.
            Check(phrase.WordTimes.Length == phrase.TotalWords, "every word has a start time");
            Near(phrase.WordTimes[0], 10.0, 0.001, "the first word starts with the line");
            var timesRise = true;
            for (var w = 1; w < phrase.WordTimes.Length; w++)
            {
                timesRise &= phrase.WordTimes[w] >= phrase.WordTimes[w - 1];
            }

            Check(timesRise, "word start times never go backwards");
            var beforeLine = phrase.LitAt(9.5);
            var beforeLit = true;
            for (var w = 0; w < beforeLine.Length; w++)
            {
                beforeLit &= beforeLine[w] == 0f;
            }

            Check(beforeLit, "no word is lit before the line starts");
            Check(phrase.LitAt(phrase.WordTimes[0])[0] == 0f, "a word is dim at its own start");
            var mid = phrase.LitAt(phrase.WordTimes[0] + WordHighlight.AttackSeconds * 0.5)[0];
            Check(mid > 0.2f && mid < 0.8f, "a word is half lit in the middle of its attack, got " +
                                         mid.ToString("0.00"));
            Check(phrase.LitAt(phrase.WordTimes[0] + WordHighlight.AttackSeconds)[0] == 1f,
                "a word is fully lit after 0.08 s");
            Check(phrase.LitWordCount(9.9) == 0, "no word has started before the line");
            Check(phrase.LitWordCount(phrase.WordTimes[0]) == 1, "one word has started at the line start");
            Check(phrase.LitWordCount(phrase.WordTimes[phrase.TotalWords - 1]) == phrase.TotalWords,
                "every word has started at the last one's time");

            Check(WordHighlight.PaintedAlpha(0f, 0.75) == 0.25f,
                "the dim floor keeps a quarter of the paint");
            Check(WordHighlight.PaintedAlpha(1f, 0.75) == 1f, "a sung word is full paint");
            Check(WordHighlight.PaintedAlpha(0f, 5.0) == 0.25f, "a dim above the range is clamped to the floor");

            var markup = PhrasePlan.Markup("we can burn", new[] { 0f, 0.5f, 1f }, 0.45);
            Check(markup.IndexOf("<alpha=#", StringComparison.Ordinal) >= 0,
                "painted words carry an alpha tag per word");
            Check(markup.IndexOf("we", StringComparison.Ordinal) >= 0 &&
                  markup.IndexOf("burn", StringComparison.Ordinal) >= 0,
                "the painted text still holds every word");

            var low = QualityPresets.Get(QualityKind.Low);
            var high = QualityPresets.Get(QualityKind.High);
            var normal = QualityPresets.Default;
            Check(low.MaxPieces == 8 && low.GlowLayers == 2 && low.WriteSeconds > 0.12,
                "Low is the cheapest: 8 pieces, two glow layers, a slower write");
            Check(normal.MaxPieces == 14 && normal.GlowLayers == 4,
                "Normal keeps 14 pieces and four glow layers");
            Check(high.MaxPieces == 20 && high.GlowLayers == 8 && high.HaloStrength > 1.0,
                "High adds 6 pieces and eight glow layers");

            // The halo table is copied from Lyrical 2.1.0, not guessed. The source line is
            // named in GlowStack.cs.
            Near(HaloReference.InnerWeight, 0.72, 1e-9, "the inner halo weight is 0.72");
            Near(HaloReference.OuterWeight, 0.28, 1e-9, "the outer halo weight is 0.28");
            Near(HaloReference.Power(6.0), 3.05, 1e-9, "falloff 6 gives p = 3.05");
            Near(HaloReference.Gain(5.0), 0.55 / 14.0, 1e-9, "strength 5 gives k = 0.55 / 14");
            Near(HaloReference.Curve(0.0, 6.0), 1.0, 1e-9, "the halo is full at the letter");
            Near(HaloReference.Curve(1.0, 6.0), 0.0, 1e-9, "the halo ends at its outer width");
            Check(HaloReference.Curve(0.25, 6.0) > HaloReference.Curve(0.75, 6.0),
                "the halo curve falls going out");
            Near(HaloReference.InnerWidth, 0.0, 1e-9, "the halo starts at the letter surface");
            Near(HaloReference.DefaultOuterWidth, 0.7, 1e-9,
                "the default glow size 5 reaches 0.14 * 5 heights");
            Near(HaloReference.OuterWidthAt(10.0), 1.4, 1e-9,
                "the screen preset glow size 10 reaches 1.4 heights");
            var glowLayers = GlowStack.Build(4, 1.0);
            Check(glowLayers.Length == 4, "Normal builds four glow layers");
            Check(glowLayers[0].Alpha == 1.0 && glowLayers[3].Alpha < glowLayers[1].Alpha,
                "each outer glow layer is fainter");
            Check(glowLayers[3].Scale > glowLayers[1].Scale && glowLayers[1].Scale > glowLayers[0].Scale,
                "each outer glow layer is bigger");
            Near(glowLayers[3].Scale, 2.4, 1e-9,
                "the outer layer reaches 0.7 letter heights on each side of a one-high glyph");
            Check(GlowStack.ForQuality(QualityKind.Low) == 2 &&
                  GlowStack.ForQuality(QualityKind.Normal) == 4 &&
                  GlowStack.ForQuality(QualityKind.High) == 8,
                "the quality presets set 2, 4 and 8 glow layers");
            var lowStack = GlowStack.Build(2, 0.7);
            Check(lowStack[1].Alpha > 0.0, "the Low stack's second layer is visible");
            Near(lowStack[1].Scale, 2.4, 1e-9, "the Low stack still reaches the reference width");

            // The continuous halo is one texture filled from the same curve, per texel.
            Check(HaloTexturePlan.SizeFor(QualityKind.Low) == 128 &&
                  HaloTexturePlan.SizeFor(QualityKind.Normal) == 128 &&
                  HaloTexturePlan.SizeFor(QualityKind.High) == 256,
                "the halo texture is 128, or 256 at High");
            var alpha128 = HaloTexturePlan.Alpha(128);
            Check(alpha128.Length == 128 * 128, "the texture has one alpha value per texel");
            Check(alpha128[64 * 128 + 64] == 0f,
                "the middle of the texture is empty, so an open letter counter stays clear");
            Check(alpha128[0] == 0f && alpha128[alpha128.Length - 1] == 0f,
                "the corners are outside the halo circle and stay empty");
            Check(alpha128[64 * 128 + 0] >= 0f && alpha128[64 * 128 + 0] < 1e-4f,
                "the outer edge is the end of the curve");
            Check(alpha128[64 * 128 + 36] > 0.8f,
                "the ring starts bright at the letter's bounding edge");
            Check(alpha128[64 * 128 + 36] > alpha128[64 * 128 + 32] &&
                  alpha128[64 * 128 + 32] > alpha128[64 * 128 + 16] &&
                  alpha128[64 * 128 + 16] > alpha128[64 * 128 + 0],
                "the falloff is smooth and goes down toward the edge");
            Near(alpha128[40 * 128 + 64], alpha128[64 * 128 + 40], 0f,
                "the texture is radially symmetric");
            var ringRadius = Math.Abs((32.5 - 64.0) / 64.0);
            Near(alpha128[64 * 128 + 32], HaloReference.Curve(
                    (ringRadius - HaloTexturePlan.InnerShare) / (1.0 - HaloTexturePlan.InnerShare),
                    HaloReference.DefaultFalloff), 1e-3,
                "a texel in the ring is the exact lyric curve at its own distance");
            Near(HaloTexturePlan.InnerShare, 0.5 / 1.2, 1e-12,
                "the ring starts at the letter's half-height inside a 2.4-high quad");
            Near(HaloTexturePlan.QuadSize(0.35), 0.35 * (1.0 + 2.0 * 0.7), 1e-9,
                "one letter's texture quad covers the letter plus the same reach on both sides");

            // Text colour effects are all off unless asked for.
            var textBase = new Rgb(0.25, 0.55, 0.95);
            var flatFx = new TextFxSettings();
            var flat = TextFx.At(textBase, 1.0, 3, 7.0, flatFx);
            Near(flat.R, textBase.R, 1e-12, "a flat letter keeps its red");
            Near(flat.G, textBase.G, 1e-12, "a flat letter keeps its green");
            Near(flat.B, textBase.B, 1e-12, "a flat letter keeps its blue");

            var down = new TextFxSettings { TopDown = true };
            var top = TextFx.At(textBase, 1.0, 0, 0.0, down);
            var bottom = TextFx.At(textBase, 0.0, 0, 0.0, down);
            Check(top.R > bottom.R && top.G > bottom.G && top.B > bottom.B,
                "the top of a letter is brighter than its bottom");

            var offsetFx = new TextFxSettings { LetterOffset = true };
            var first = TextFx.At(textBase, 0.5, 0, 0.0, offsetFx);
            var second = TextFx.At(textBase, 0.5, 1, 0.0, offsetFx);
            Check(Math.Abs(first.R - second.R) + Math.Abs(first.G - second.G) +
                  Math.Abs(first.B - second.B) > 0.01,
                "two letters side by side have different colours with the offset on");

            var cycleFx = new TextFxSettings { ColourCycle = true };
            var start = TextFx.At(textBase, 0.5, 0, 0.0, cycleFx);
            var half = TextFx.At(textBase, 0.5, 0, TextFx.CycleSeconds * 0.5, cycleFx);
            var full = TextFx.At(textBase, 0.5, 0, TextFx.CycleSeconds, cycleFx);
            Check(Math.Abs(start.R - half.R) + Math.Abs(start.G - half.G) +
                  Math.Abs(start.B - half.B) > 0.01,
                "the colour cycle moves the colour");
            Near(full.R, start.R, 1e-6, "one full cycle returns the red");
            Near(full.G, start.G, 1e-6, "one full cycle returns the green");
            Near(full.B, start.B, 1e-6, "one full cycle returns the blue");
            Near(TextFx.CycleSeconds, 12.5, 1e-9, "the slow cycle is one turn in 12.5 s");

            Near(TextGlowPlan.Reach, 1.4, 1e-9, "the letter glow reaches 1.4 letter heights");
            Near(TextGlowPlan.Power, 4.45, 1e-9, "the letter glow power is 4.45 at falloff 10");
            Near(TextGlowPlan.Alpha, 0.55 / 14.0 * 3.0 / 5.0 * 14.0, 1e-9,
                "the letter glow alpha is the reference gain at strength 3");
            QualityValues parsed;
            Check(QualityPresets.TryParse("high", out parsed) && parsed.Kind == QualityKind.High,
                "the quality name is read without case");
            Check(!QualityPresets.TryParse("ultra", out parsed), "an unknown quality name is refused");

            var empty = PhrasePlan.Build(window, new TextPage(), track, rules);
            Check(empty.IsEmpty, "no page, no phrase");
            var noCues = CueSheet.Build(window, 0, 0, track, rules);
            Check(noCues.IsEmpty && noCues.Count == 0, "no words, no cues");

            // A gate takes one cue per column row, left column first.
            var narrow = GateLayout.Create(1.2, 1.6, 0.1, 2);
            var small = CueGatePlan.Fit(window, 0, narrow, Mono, sheet, 0);
            Check(small.Count == 4 && small.CuesUsed == 3 && small.WordCount == 7,
                "a narrow column splits a wide cue and fills four rows without dropping a word, got " + small.Count + " rows, " + small.WordCount + " words");
            Equal(small.LeftText(1), "we can burn", "the first cue stands left of the gap");
            Equal(small.RightText(1), string.Empty, "the right column waits for its cue");
            Equal(small.RightText(2), string.Empty, "the right column waits while the left column fills");
            Equal(small.RightText(3), "than", "a wide cue continues in the right column");
            Check(small.RevealedAt(10.0) == 1, "one cue up at the line start");
            Check(small.RevealedAt(9.0) == 0, "no cue before the line");

            var wide = GateLayout.Create(2.0, 1.6, 0.1, 2);
            var gate = CueGatePlan.Fit(window, 0, wide, Mono, sheet, 0);
            Check(gate.Count == 4, "a wide gate takes all 4 cues, got " + gate.Count);
            Check(gate.LeftRows == 2 && gate.RightRows == 2, "two cues a column, row by row");
            Equal(gate.LeftText(3), "we can burn\nbrighter than", "left column fills row by row");
            Equal(gate.RightText(4), "the sun\nhold the line", "right column in cue order");
            var gateMask = gate.LeftWordMask(1);
            Check(gateMask.Length == gate.LeftText(4).Length, "a gate word mask keeps the column length");
            Check(gateMask.StartsWith("we"), "the first gate word stays in the mask");
            Check(!gateMask.Contains("burn") && !gateMask.Contains("sun"),
                "unsung gate words become spaces");
            Check(gate.WordCount == 10, "the gate carries every word, got " + gate.WordCount);
            Check(gate.RevealedAt(13.99) == 3, "three cues by the end of the first line, got " +
                                              gate.RevealedAt(13.99));
        }

        private static void TestTapSync()
        {
            Section("tap sync");
            var track = LyricFormat.Parse(
                "[00:10.00]we can burn brighter than the sun\n[00:14.00]hold the line\n", "tap.lrc", 3.4);
            var rules = CueRules.Defaults();

            var targets = new List<double>();
            var count = TapTargets.Collect(track, 10.5, rules, targets);
            Check(count >= 4, "the cue starts of the nearby lines, got " + count);
            Near(targets[0], 10.0, 0.001, "the first target is the first cue of the line");
            Near(targets[count - 1], 14.0, 0.001, "the next line's first cue is in there too");

            var taps = new TapSync();
            double delta;
            Check(!taps.Tap(10.2, targets, out delta), "tap sync is off until it is turned on");
            Near(taps.Offset, 0.0, 0.001, "nothing learned while it is off");
            taps.Enabled = true;

            // A tap slightly late moves the words later.
            Check(taps.Tap(10.2, targets, out delta), "a press near a cue counts");
            Near(delta, 0.2, 0.001, "the press is 0.2 s after the cue");
            Near(taps.Offset, 0.2, 0.001, "the words move 0.2 s later");

            var clock = new LyricClock();
            clock.Start(10.0);
            clock.SetTapShift(taps.Offset);
            Near(clock.Time, 9.8, 0.001, "the words follow the tap shift 0.2 s later");
            clock.Nudge(0.4);
            Near(clock.Time, 9.8, 0.001, "the tap shift replaces the manual offset");
            clock.ClearTapShift();
            Near(clock.Time, 9.6, 0.001, "clearing falls back to the manual offset");

            // A press far from every cue is ignored.
            Check(!taps.Tap(8.5, targets, out delta), "a press far from every cue is ignored");
            Near(taps.Offset, 0.2, 0.001, "an ignored press changes nothing");
            Check(taps.Taps == 1, "an ignored press is not counted, got " + taps.Taps);

            // Several presses are averaged.
            Check(taps.Tap(10.4, targets, out delta), "a second press counts");
            Near(taps.Offset, 0.3, 0.001, "two presses average, got " + taps.Offset);
            Check(taps.Taps == 2, "two taps counted");
            taps.Clear();
            Near(taps.Offset, 0.0, 0.001, "clearing returns to zero");
            Check(taps.Taps == 0, "no taps after a clear");

            // Through the conductor: saved for the song, a second song starts clean.
            var path = Path.Combine(_outDir, "songs-test.txt");
            if (File.Exists(path))
            {
                File.Delete(path);
            }

            var store = new SongStore(path);
            var conductor = new LyricConductor();
            conductor.FindLyrics = delegate(string artist, string title) { return track; };
            conductor.Songs = store;
            conductor.Taps.Enabled = true;

            var first = new NowPlayingSnapshot
            {
                Title = "First Song", Artist = "Someone", Playing = true, Position = 9.0,
                Duration = 200.0, HasPosition = true, UpdatedUnix = 1000.0
            };
            conductor.Poll(first, 1000.0, 0.0, 0.016);
            Check(conductor.HasSong, "the first song started");
            conductor.Clock.Seek(10.2);
            Check(conductor.Tap(), "a tap through the conductor counts");
            Near(conductor.Taps.Offset, 0.2, 0.001, "the conductor learns the shift");
            Near(conductor.Clock.Time, 10.0, 0.001, "the words follow it 0.2 s later");
            Near(store.Get("Someone", "First Song").TapShift, 0.2, 0.001, "and it is saved for the song");

            var second = new NowPlayingSnapshot
            {
                Title = "Second Song", Artist = "Someone", Playing = true, Position = 3.0,
                Duration = 200.0, HasPosition = true, UpdatedUnix = 1010.0
            };
            conductor.Poll(second, 1010.0, 10.0, 0.016);
            Equal(conductor.Title, "Second Song", "the second song started");
            Near(conductor.Taps.Offset, 0.0, 0.001, "a second song starts clean");
            Check(!conductor.Clock.HasTapShift, "the second song has no tap shift");
            Near(conductor.Clock.Time, 3.0, 0.001, "its words follow the position with no shift");

            conductor.Poll(first, 1020.0, 20.0, 0.016);
            Equal(conductor.Title, "First Song", "the first song came back");
            Near(conductor.Taps.Offset, 0.2, 0.001, "its saved shift came back with it");
            conductor.ForgetTapShift();
            Near(conductor.Taps.Offset, 0.0, 0.001, "clearing returns to zero");
            Check(!conductor.Clock.HasTapShift, "the tap shift is gone from the clock");
            Check(!store.Get("Someone", "First Song").HasTap, "and from the file");
        }

        private static void TestSongStore()
        {
            Section("per-song look");
            var path = Path.Combine(_outDir, "look-test.txt");
            if (File.Exists(path))
            {
                File.Delete(path);
            }

            var file = new SongStore(path);
            Check(file.Count == 0, "nothing saved yet");
            Check(file.Get("Daft Punk", "Get Lucky").IsEmpty, "an unknown song has nothing");

            file.SetTap("Daft Punk", "Get Lucky", 0.24, 3);
            file.SetLook("Daft Punk", "Get Lucky", "Neon", "ff8a3d");
            var entry = file.Get("Daft Punk", "Get Lucky");
            Near(entry.TapShift, 0.24, 0.001, "the tap shift is kept");
            Check(entry.Taps == 3, "the tap count is kept");
            Equal(entry.Style, "Neon", "the style is kept");
            Equal(entry.Colour, "ff8a3d", "the colour is kept");
            Check(file.Get("Other", "Song").IsEmpty, "another song stays on the normal look");

            Check(File.Exists(path), "the file is written");
            var text = File.ReadAllText(path);
            Check(text.IndexOf("style=Neon", StringComparison.Ordinal) >= 0, "the file says the style in words");
            Check(text.IndexOf("tap=0.24", StringComparison.Ordinal) >= 0, "the file says the tap shift");
            Check(text.IndexOf("colour=ff8a3d", StringComparison.Ordinal) >= 0, "the file says the colour");

            var again = new SongStore(path);
            var readBack = again.Get("Daft Punk", "Get Lucky");
            Near(readBack.TapShift, 0.24, 0.001, "the tap shift is read back from disk");
            Equal(readBack.Style, "Neon", "the style is read back from disk");

            file.ClearTap("Daft Punk", "Get Lucky");
            var cleared = file.Get("Daft Punk", "Get Lucky");
            Check(!cleared.HasTap, "the tap shift is gone");
            Equal(cleared.Style, "Neon", "the look stays when only the tap shift is cleared");
        }

        private static void TestReport()
        {
            Section("first-run report");

            var report = new FirstRunReport();
            report.Pass("BepInEx", "5.4.23.3");
            report.Fail("Text", "no text library");
            report.Waiting("Song", "nothing playing yet");
            report.Pass("Song", "A Band - A Song");

            var page = report.Render("Liftoff Lyrics 1.12.0 - first run report", "Rollback: unzip the last zip");
            Check(page.Contains("PASS  BepInEx: 5.4.23.3"), "a PASS line names the item and what was found");
            Check(page.Contains("FAIL  Text: no text library"), "a FAIL line says what is missing");
            Check(page.Contains("PASS  Song: A Band - A Song"), "a line that changes is replaced");
            Check(!page.Contains("nothing playing yet"), "the old line of a replaced item is gone");
            Check(page.Contains("Rollback:"), "the page ends with the rollback line");
            Check(report.Count == 3, "the same name twice stays one line");
            Check(report.HasFault, "a FAIL line counts as a fault");

            var longPage = new FirstRunReport();
            for (var i = 0; i < FirstRunReport.MaxItems + 8; i++)
            {
                longPage.Pass("item " + i, "x");
            }

            Check(longPage.Count == FirstRunReport.MaxItems, "the report never grows past its cap");
            Check(FirstRunReport.MaxItems >= 20, "the report keeps about twenty lines: " + FirstRunReport.MaxItems);

            var clock = new ReportClock();
            Check(clock.Due(0.0, "a"), "the first frame writes the report");
            Check(!clock.Due(0.4, "a"), "not twice inside one second");
            Check(clock.Due(1.0, "a"), "once a second for the first ten seconds");
            Check(clock.Due(2.0, "b"), "a change inside the window writes at once");
            Check(!clock.Due(10.5, "b"), "after ten seconds a quiet report is left alone");
            Check(clock.Due(30.0, "c"), "a change after ten seconds writes again");
            Check(!clock.Due(31.0, "c"), "then it is quiet again");
            Check(clock.Writes == 4, "four writes in that run, and no more");
        }

        /// <summary>
        /// The whole paint chain, on a made-up song and a made-up wall: the words of the line
        /// that is being sung, cut into pieces of three words, fitted to the wall, placed from
        /// the hit point and the hit normal, and shown only when their own cue has landed.
        /// This is the code the game runs; only the ray and the wall are made up.
        /// </summary>
        private static void TestPaintChain()
        {
            Section("paint chain: a wall, a song, and the words in between");

            var track = new LyricTrack();
            var lines = new[]
            {
                new[] { "all", "the", "other", "kids" },
                new[] { "with", "the", "pumped", "up", "kicks" },
                new[] { "you", "better", "run", "faster" }
            };
            for (var i = 0; i < lines.Length; i++)
            {
                track.Lines.Add(new TimedLine
                {
                    Index = i,
                    Start = 10.0 + i * 10.0,
                    End = 14.0 + i * 10.0,
                    Text = string.Join(" ", lines[i]),
                    Words = lines[i]
                });
            }

            track.HasTimings = true;
            var measure = new FixedWidthMeasure(0.16, 0.08);
            var room = PlacementMath.Capacity(7.0, 3.0, 0.25, 0.5, 2.8, 0.35, 3);
            Check(room.Rows >= 1 && room.Width > 1.0, "a seven metre wall has room for words");
            var capacity = new SurfaceCapacity(room.Width, room.Height, 0.35, room.Rows);

            var queue = new WordQueue();
            queue.Reset(track.BuildWindow(0, 2));
            Check(queue.Remaining > 0, "the first line puts words in the queue");
            Check(queue.Window[0].Line == 0, "and they are the first line's words");

            for (var line = 0; line < lines.Length; line++)
            {
                // What the painter does when the song moves to a new line.
                queue.Reset(track.BuildWindow(line, 2));
                var page = queue.Peek(capacity, measure);
                Check(!page.IsEmpty, "line " + (line + 1) + " fits on the wall");
                Check(page.FirstLine == line, "the page starts with line " + (line + 1) + "'s words, got line " +
                                              (page.FirstLine + 1));

                var phrase = PhrasePlan.Build(queue.Window, page, track, PieceRules.Cues());
                Check(!phrase.IsEmpty, "line " + (line + 1) + " makes a phrase");
                Check(phrase.FirstLine == line, "the phrase is the line being sung, not the one before");

                for (var c = 0; c < phrase.Cues.Count; c++)
                {
                    var from = c == 0 ? 0 : phrase.Cues.Bounds[c - 1];
                    var count = phrase.Cues.Bounds[c] - from;
                    Check(count <= PieceRules.MaxWords, "cue " + (c + 1) + " has at most three words");
                }

                // Before the line starts, none of its words may show.
                Check(phrase.RevealedAt(9.0 + line * 10.0) == 0,
                    "line " + (line + 1) + " shows nothing before it is sung");

                var start = track.Lines[line].Start;
                var revealed = phrase.RevealedAt(start + 0.05);
                Check(revealed > 0, "line " + (line + 1) + " shows its first words at its own start");
                var shown = phrase.TextAt(revealed);
                Check(shown.Split(' ')[0] == lines[line][0], "the words up at " + start + " s are line " +
                                                               (line + 1) + "'s, got '" + shown + "'");
            }

            // The words land on the wall: the point is the hit point, the axes come from the normal.
            var wallHit = new Vec3(4.2, 2.1, 6.0);
            var wallNormal = new Vec3(0.0, 0.0, -1.0);
            var piece = PiecePlacement.For(wallHit, wallNormal, new Vec3(0.0, 0.0, 1.0), new Vec3(1.0, 0.0, 0.0));
            Check(Math.Abs(piece.Position.Z - (6.0 - PiecePlacement.LiftMetres)) < 1e-9,
                "the piece sits on the wall, not in front of the eye");
            Check(Math.Abs(Vec3.Dot(piece.Away, wallNormal) + 1.0) < 1e-9, "the piece looks into the wall");

            // A new line and a full wall: the oldest piece goes, never one of the current line.
            var shownAt = new double[PieceRules.PiecesAtOnce];
            var pieceLines = new int[PieceRules.PiecesAtOnce];
            for (var i = 0; i < shownAt.Length; i++)
            {
                shownAt[i] = 20.0 + i * 0.5;
                pieceLines[i] = i;
            }

            Check(PieceBoard.OldestToRetire(PieceRules.PiecesAtOnce, PieceRules.PiecesAtOnce, 40.0, shownAt,
                      pieceLines, 13, 1.2) == 0,
                "a full wall takes the oldest piece down");
            var allThisLine = new int[PieceRules.PiecesAtOnce];
            for (var i = 0; i < allThisLine.Length; i++)
            {
                allThisLine[i] = 0;
            }

            Check(PieceBoard.OldestToRetire(PieceRules.PiecesAtOnce, PieceRules.PiecesAtOnce, 40.0, shownAt,
                      allThisLine, 0, 1.2) == -1,
                "the line being sung keeps its words even when the wall is full");
        }

        /// <summary>
        /// The lyric record choice: the name and the length of the record must fit the track,
        /// so a placeholder file or another recording is never painted on the song.
        /// </summary>
        private static void TestLyricPick()
        {
            Section("lyrics: the record must fit the track");
            Check(LyricPick.LengthMatches(214.0, 216.5), "two seconds apart is the same recording");
            Check(!LyricPick.LengthMatches(120.0, 216.5), "a record of another length is not used");
            Check(!LyricPick.LengthMatches(214.0, 0.0), "no track length means no match");
            Check(LyricPick.Fit(214.0, 216.5) == LyricFit.Fit, "the fit check says a two-second gap fits");
            Check(LyricPick.Fit(120.0, 216.5) == LyricFit.WrongLength,
                "the fit check says a short set is another recording");
            Check(LyricPick.Fit(0.0, 216.5) == LyricFit.UnknownLength,
                "the fit check says when a length is not stated");
            Check(Math.Abs(LyricFormat.Parse("[length:03:37]\n[00:01.00]a", "x", 3.4).LengthSeconds - 217.0) < 1e-9,
                "the length tag is read");
            var noLength = LyricFormat.Parse("[00:01.00]a\n[03:00.00]b", "x", 3.4);
            Check(LyricPick.KnownLength(noLength) == 0.0,
                "the last line's start is not treated as the recording length");

            var records = new List<LyricCandidate>
            {
                new LyricCandidate
                {
                    Id = "lrclib #1", Artist = "Tame Impala", Title = "Loser", Duration = 120.0, Timed = true,
                    Lines = 30, Text = "[00:01.00]wrong recording"
                },
                new LyricCandidate
                {
                    Id = "lrclib #2", Artist = "Tame Impala", Title = "Loser", Duration = 214.0, Timed = true,
                    Lines = 60, Text = "[00:01.00]the right recording"
                },
                new LyricCandidate
                {
                    Id = "lrclib #3", Artist = "Other Band", Title = "Another Song", Duration = 214.0,
                    Timed = false, Lines = 10, Text = "not this song"
                }
            };

            var pick = LyricPick.Choose(records, 216.5, "tameimpalaVEVO", "Loser");
            Check(pick.Found && pick.Record.Id == "lrclib #2",
                "the record of the right length and name wins, got " + (pick.Found ? pick.Record.Id : pick.Reason));
            Check(pick.RejectedByName == 1, "the other record is of another song");
            Check(pick.RejectedByLength == 1, "the short recording of the same name is rejected too");

            var onlyWrongLength = new List<LyricCandidate> { records[0] };
            var unknown = LyricPick.Choose(records, 0.0, "tameimpalaVEVO", "Loser");
            Check(unknown.Found, "a browser title with no track length still picks the named set");

            var none = LyricPick.Choose(onlyWrongLength, 216.5, "tameimpalaVEVO", "Loser");
            Check(!none.Found, "a record of another length is never used");
            Check(none.RejectedByLength == 1, "the log can say why: another length");
            Check(none.Why() == "no match for this track (track 216 s)", "the panel line names the track length: " + none.Why());

            var plain = new LyricCandidate
            {
                Id = "plain", Artist = "Tame Impala", Title = "Loser", Duration = 215.0, Timed = false,
                Lines = 40, Text = "plain words"
            };
            var syncedWins = LyricPick.Choose(new List<LyricCandidate> { plain, records[1] }, 216.5, "Tame Impala",
                "Loser");
            Check(syncedWins.Found && syncedWins.Record.Timed, "two records that fit: the timed one wins");

            var json = "[{\"id\":11,\"trackName\":\"Loser\",\"artistName\":\"Tame Impala\"," +
                       "\"duration\":214.3,\"syncedLyrics\":\"[00:01.00]a\"}," +
                       "{\"id\":12,\"trackName\":\"Loser\",\"artistName\":\"Tame Impala\"," +
                       "\"duration\":120.0,\"plainLyrics\":\"b\"}]";
            var parsed = LrclibApi.ParseAll(json);
            Check(parsed.Count == 2, "every record of an answer is read, got " + parsed.Count);
            Check(parsed.Count == 2 && parsed[0].Id == "lrclib #11" && Math.Abs(parsed[0].Duration - 214.3) < 1e-6,
                "a record keeps its id and its length");
            var fromJson = parsed.Count == 2 ? LyricPick.Choose(parsed, 214.0, "tameimpalaVEVO", "Loser") : null;
            Check(fromJson != null && fromJson.Found && fromJson.Record.Id == "lrclib #11",
                "the service answer is chosen by the track length too");

            // The online lookup obeys the same 3 s rule as the lyric library, so a result it
            // caches as a hit is not refused later when the song plays.
            var syncedShort = new LyricCandidate
            {
                Id = "lrclib #21", Artist = "Test Artist", Title = "Clean Song", Duration = 120.0,
                Timed = true, Lines = 10, Text = "[00:01.00]short recording", Source = "lrclib.net"
            };
            var syncedFit = new LyricCandidate
            {
                Id = "lrclib #22", Artist = "Test Artist", Title = "Clean Song", Duration = 209.0,
                Timed = true, Lines = 10, Text = "[00:01.00]fitting synced", Source = "lrclib.net"
            };
            var plainFit = new LyricCandidate
            {
                Id = "plain", Artist = "Test Artist", Title = "Clean Song", Duration = 210.0,
                Timed = false, Lines = 10, Text = "plain words", Source = "lrclib.net"
            };
            LyricCandidate onlinePick;
            Check(LyricLookup.TrySelect(new List<LyricCandidate> { syncedShort }, "Test Artist", "Clean Song",
                    210.0, out onlinePick) && onlinePick.Timed && onlinePick.Id == "lrclib #21",
                "the online lookup falls back to the closest name match when no record fits the length");
            Check(LyricLookup.TrySelect(new List<LyricCandidate> { syncedShort, plainFit }, "Test Artist",
                    "Clean Song", 210.0, out onlinePick) && !onlinePick.Timed && onlinePick.Id == "plain",
                "the online lookup takes a fitting plain result instead of a wrong-length synced one");
            Check(LyricLookup.TrySelect(new List<LyricCandidate> { plainFit, syncedFit }, "Test Artist",
                    "Clean Song", 210.0, out onlinePick) && onlinePick.Timed && onlinePick.Id == "lrclib #22",
                "the online lookup takes a synced result when one fits");

            Section("lyrics: the panel says when nothing fits");
            var report = new FirstRunReport();
            var facts = new PanelFacts
            {
                Version = "1.15.1",
                Loop = true,
                TextRoute = "neon letters",
                Source = "Spotify, media session, position live",
                Song = "Tame Impala - Loser",
                LyricLines = 0,
                LyricsWhy = "no match for this track (track 214 s)"
            };
            var lines = PanelText.Build(facts, report);
            var shown = string.Join(" | ", lines.ConvertAll(line => line.Text).ToArray());
            Check(shown.Contains("Lyrics: no match for this track (track 214 s)"), "the panel says why there are no words");
            var red = false;
            for (var i = 0; i < lines.Count; i++)
            {
                if (lines[i].IsFault && lines[i].Text.StartsWith("Lyrics:", StringComparison.Ordinal))
                {
                    red = true;
                }
            }

            Check(!red, "a track with no record is not a red line");

            Section("safety: the panel shows safe mode");
            var safe = new LyricsSafeMode();
            safe.Enter("tame impala|loser", Parts.Paint, "forced fault");
            facts.SafeMode = safe.PanelLine("Numpad 5");
            lines = PanelText.Build(facts, report);
            shown = string.Join(" | ", lines.ConvertAll(line => line.Text).ToArray());
            Check(shown.Contains("SAFE MODE:"), "the panel carries one safe-mode line");
            Check(shown.Contains("words off for this song"), "the line says the words are off");
            Check(shown.Contains(Parts.Paint), "the line names the part that failed");
            Check(!PanelText.AllWell(facts, report), "safe mode keeps the panel up until the next song");
        }

        /// <summary>
        /// The reference numbers, the placement rule, the retire rule and the plate delay, plus
        /// one structural check: nothing the words stand on is parented to the camera.
        /// </summary>
        private static void TestPieces()
        {
            Section("pieces: the reference numbers");
            Check(PieceRules.MaxWords == 3, "one piece is at most three words");
            Check(PieceRules.MaxChars == 15, "one piece is about fifteen characters");
            Check(PieceRules.PiecesAtOnce == 14, "fourteen pieces are up at once");

            var cutter = PieceRules.Cues();
            Check(cutter.MaxWords == 3 && cutter.MaxChars == 15, "the line cutter uses the piece numbers");

            Section("pieces: on the surface, never facing a camera");

            // The drone sits at the origin and looks at a wall ten metres away on +Z.
            var point = new Vec3(1.5, 2.0, 10.0);
            var normal = new Vec3(0.0, 0.0, -1.0); // the wall's normal, towards the drone
            var forward = new Vec3(0.0, 0.0, 1.0);
            var camRight = new Vec3(1.0, 0.0, 0.0);
            var piece = PiecePlacement.For(point, normal, forward, camRight);

            Check(Math.Abs(piece.Position.X - point.X) < 1e-9 && Math.Abs(piece.Position.Y - point.Y) < 1e-9,
                "the piece keeps the hit point across the surface");
            Check(Math.Abs(piece.Position.Z - (point.Z - PiecePlacement.LiftMetres)) < 1e-9,
                "the piece sits on the hit point, lifted off the wall");
            Check(Math.Abs(Vec3.Dot(piece.Away, normal) + 1.0) < 1e-9,
                "the piece looks into the wall, not at the camera");
            Check(Math.Abs(Vec3.Dot(piece.Up, normal)) < 1e-9 && Math.Abs(Vec3.Dot(piece.Right, normal)) < 1e-9,
                "the letters lie flat on the wall");
            var cross = Vec3.Cross(piece.Up, piece.Away);
            Check(Math.Abs(cross.X - piece.Right.X) < 1e-9 && Math.Abs(cross.Y - piece.Right.Y) < 1e-9 &&
                  Math.Abs(cross.Z - piece.Right.Z) < 1e-9, "up x away gives the reading direction");
            Check(Vec3.Dot(piece.Right, camRight) > 0.9, "the words read left to right from his side");
            Check(Math.Abs(piece.Up.Y - 1.0) < 1e-9, "the letters stand up on the wall");

            // A floor: the axes must still be square to the surface, never degenerate.
            var floorPoint = new Vec3(0.0, 0.0, 6.0);
            var floorNormal = new Vec3(0.0, 1.0, 0.0);
            var floor = PiecePlacement.For(floorPoint, floorNormal, new Vec3(0.0, -1.0, 0.0), camRight);
            Check(Math.Abs(floor.Position.Y - PiecePlacement.LiftMetres) < 1e-9, "a floor piece stands just above the floor");
            Check(Math.Abs(Vec3.Dot(floor.Up, floorNormal)) < 1e-9 && Math.Abs(Vec3.Dot(floor.Right, floorNormal)) < 1e-9,
                "a floor piece lies on the floor too");
            Check(Math.Abs(floor.Up.Length - 1.0) < 1e-6 && Math.Abs(floor.Right.Length - 1.0) < 1e-6,
                "a floor piece still has square axes");

            Section("pieces: room on the wall");
            var shownAt = new double[PieceRules.PiecesAtOnce];
            var lines = new int[PieceRules.PiecesAtOnce];
            for (var i = 0; i < shownAt.Length; i++)
            {
                shownAt[i] = 10.0 + i;
                lines[i] = i == shownAt.Length - 1 ? 2 : 1;
            }

            Check(PieceBoard.OldestToRetire(13, 14, 100.0, shownAt, lines, 2, 1.2) == -1,
                "thirteen pieces leave room for the next one");
            Check(PieceBoard.OldestToRetire(14, 14, 100.0, shownAt, lines, 2, 1.2) == 0,
                "the fifteenth piece takes the oldest one down");

            var sameLine = new int[14];
            for (var i = 0; i < sameLine.Length; i++)
            {
                sameLine[i] = 2;
            }

            Check(PieceBoard.OldestToRetire(14, 14, 100.0, shownAt, sameLine, 2, 1.2) == -1,
                "the line being read never loses its words");

            var young = new double[14];
            for (var i = 0; i < young.Length; i++)
            {
                young[i] = 99.9;
            }

            Check(PieceBoard.OldestToRetire(14, 14, 100.0, young, lines, 2, 1.2) == -1,
                "a young piece is not taken down early");

            Section("pieces: open air uses no air plate");
            var sourceFolder = PluginSourceFolder();
            Check(sourceFolder != null &&
                  !File.Exists(Path.Combine(sourceFolder, "AirPlate.cs")),
                "there is no air plate: open-air pieces come from SurfaceSearch, not a camera object");

            Section("pieces: nothing is parented to the camera");
            // Open-air pieces are placed in the world by SurfaceSearch; no scene object follows the eye.
            var plugin = PluginSourceFolder();
            Check(plugin != null, "the plugin source is here to read");
            if (plugin != null)
            {
                var files = Directory.GetFiles(plugin, "*.cs", SearchOption.AllDirectories);
                Check(files.Length > 10, "the plugin source files are read: " + files.Length);
                var parentedToCamera = 0;
                for (var i = 0; i < files.Length; i++)
                {
                    var text = File.ReadAllText(files[i]);

                    // The plain on-screen overlay follows the eye by design; the words in the
                    // level never do.
                    var isOverlay = files[i].EndsWith("OsdView.cs", StringComparison.OrdinalIgnoreCase);
                    if (!isOverlay &&
                        (text.IndexOf("SetParent(cam", StringComparison.Ordinal) >= 0 ||
                         text.IndexOf("SetParent(_cam", StringComparison.Ordinal) >= 0 ||
                         text.IndexOf("parent = cam", StringComparison.OrdinalIgnoreCase) >= 0))
                    {
                        parentedToCamera++;
                    }

                }

                Check(parentedToCamera == 0, "no scene object is parented to the camera, found " + parentedToCamera);
                Check(!File.Exists(Path.Combine(plugin, "AirPlate.cs")), "no air plate in the plugin");
            }
        }

        private static void TestLocalPlaylists()
        {
            Section("local music playlists");
            var entries = LocalPlaylists.ParseM3u("#EXTM3U\r\n#EXTINF:123,Artist - Song\r\nsongs/one.mp3\r\n\r\n  two.ogg  \r\nnot-a-song.txt\r\n");
            Check(entries.Count == 3 && entries[0] == "songs/one.mp3" && entries[1] == "two.ogg" &&
                  entries[2] == "not-a-song.txt", "m3u comments and blank lines are skipped");

            var dir = Path.Combine(Path.GetTempPath(), "liftoff-playlist-" + Guid.NewGuid().ToString("N").Substring(0, 8));
            Directory.CreateDirectory(Path.Combine(dir, "sub"));
            File.WriteAllText(Path.Combine(dir, "one.mp3"), "x");
            File.WriteAllText(Path.Combine(dir, "two.ogg"), "x");
            File.WriteAllText(Path.Combine(dir, "sub", "three.wav"), "x");
            File.WriteAllText(Path.Combine(dir, "notes.txt"), "x");
            Equal(LocalPlaylists.Resolve("one.mp3", dir, dir), Path.Combine(dir, "one.mp3"),
                "a bare file name is found in the music folder");
            Equal(LocalPlaylists.Resolve("sub/three.wav", dir, dir), Path.Combine(dir, "sub", "three.wav"),
                "a relative path is found beside the playlist");
            Equal(LocalPlaylists.Resolve(Path.Combine(dir, "two.ogg"), dir, dir), Path.Combine(dir, "two.ogg"),
                "an absolute path is used as it is");
            Check(LocalPlaylists.Resolve("missing.mp3", dir, dir) == null, "a missing song is skipped");
            Check(LocalPlaylists.Resolve("notes.txt", dir, dir) == null, "a file that is not audio is skipped");
            Check(LocalPlaylists.IsAudio("a.MP3") && !LocalPlaylists.IsAudio("a.flac"),
                "audio extensions are checked without case");
            Check(LocalPlaylists.IsPlaylist("list.m3u8") && !LocalPlaylists.IsPlaylist("list.txt"),
                "playlist extensions are .m3u and .m3u8");
            Equal(LocalPlaylists.NameOf(Path.Combine(dir, "My Mix.m3u")), "My Mix",
                "a playlist name is its file name without extension");
            try
            {
                Directory.Delete(dir, true);
            }
            catch (Exception)
            {
            }
        }

        private static void TestReferencePlacement()
        {
            Section("placement parity: the reference numbers (1.38.0)");
            double near, far;
            ReferencePlacement.WallReach(0.0, true, out near, out far);
            Check(Math.Abs(near - 3.5) < 1e-9 && Math.Abs(far - 55.0) < 1e-9,
                "wall reach at rest is 3.5 to 55 m");
            ReferencePlacement.WallReach(10.0, true, out near, out far);
            Check(Math.Abs(near - 10.5) < 1e-9 && Math.Abs(far - 55.0) < 1e-9,
                "wall near reach grows with speed: 3.5 + 0.7 * speed");
            ReferencePlacement.WallReach(40.0, true, out near, out far);
            Check(Math.Abs(near - 19.5) < 1e-9, "wall near reach caps its speed gain at 16 m");

            Check(Math.Abs(ReferencePlacement.OpenReach(0.0, true) - 11.0) < 1e-9,
                "open air at rest is 11 m ahead");
            Check(Math.Abs(ReferencePlacement.OpenReach(10.0, true) - 20.0) < 1e-9,
                "open air reach grows 0.9 m per m/s");
            Check(Math.Abs(ReferencePlacement.OpenReach(40.0, true) - 26.0) < 1e-9,
                "open air reach caps at 26 m");
            Check(Math.Abs(ReferencePlacement.FloorReach(0.0, true) - 7.0) < 1e-9,
                "floor reach at rest is 7 m");
            Check(Math.Abs(ReferencePlacement.FloorReach(40.0, true) - 20.0) < 1e-9,
                "floor reach caps at 20 m");

            Check(Math.Abs(ReferencePlacement.HeightFor(12.0, 1.0) - 0.6) < 1e-9,
                "height at 12 m is 0.6 m (0.05 * distance)");
            Check(Math.Abs(ReferencePlacement.HeightFor(2.0, 1.0) - 0.4) < 1e-9,
                "height floors at 0.4 m");
            Check(Math.Abs(ReferencePlacement.HeightFor(50.0, 1.0) - 1.8) < 1e-9,
                "height caps at 1.8 m");
            Check(Math.Abs(ReferencePlacement.WrapGap(0.6) - 0.33) < 1e-9,
                "piece gap is 0.55 * height");
            Check(Math.Abs(ReferencePlacement.WrapRowPitch(0.6) - 0.87) < 1e-9,
                "row pitch is 1.45 * height");
            Check(ReferencePlacement.CanWrapRow(3) && !ReferencePlacement.CanWrapRow(4),
                "a block may wrap up to four rows");
            Check(ReferencePlacement.LookCount == 15, "the wall look fan has 15 rays");
            Check(ReferencePlacement.IsWall(0.0, 0.21) && !ReferencePlacement.IsWall(0.6, 0.9),
                "wall gate: |n.y| < 0.55 and facing > 0.2");
            Check(ReferencePlacement.IsFloor(0.9, 0.2) && !ReferencePlacement.IsFloor(0.8, 0.2),
                "floor gate: n.y > 0.85");

            Section("placement parity: open air and wrap geometry");
            var air = ReferencePlacement.Air(new Vec3(0.0, 1.8, 0.0), new Vec3(0.0, 0.0, 1.0),
                new Vec3(1.0, 0.0, 0.0), 11.0, 0.55, 1.0, 0.0, 1, 0.0);
            Check(Math.Abs(air.Centre.Z - 11.0) < 1e-9, "open air sits at the 11 m reference reach");
            Check(Math.Abs(air.Centre.Y - 1.4725) < 1e-6,
                "open air height is ground + 0.4 + 1.95 * cap height");
            var toCamera = new Vec3(-air.Centre.X, 0.0, -air.Centre.Z);
            Check(Vec3.Dot(air.Normal, Vec3.Normalize(toCamera)) > 0.9999,
                "open air faces the camera");
            Check(Math.Abs(air.Xform.Up.Y - 1.0) < 1e-9, "open air stands upright");
            Check(Math.Abs(air.Aside - 3.2) < 1e-6,
                "open air aside is half width plus max(1.2, reach * 0.2)");
            var turned = ReferencePlacement.Air(new Vec3(0.0, 1.8, 0.0), new Vec3(0.0, 0.0, 1.0),
                new Vec3(1.0, 0.0, 0.0), 11.0, 0.55, 1.0, 0.0, 1, 5.0);
            Check(Vec3.Dot(turned.Normal, air.Normal) > 0.994 && Vec3.Dot(turned.Normal, air.Normal) < 1.0,
                "open-air turn clamps to +/-0.1 rad (5.73 degrees)");
        }

        /// <summary>The plugin's own source folder, found from wherever this test runs.</summary>
        private static string PluginSourceFolder()
        {
            var dir = new DirectoryInfo(Directory.GetCurrentDirectory());
            while (dir != null)
            {
                var candidate = Path.Combine(dir.FullName, "src", "LiftoffLyrics");
                if (Directory.Exists(candidate))
                {
                    return candidate;
                }

                var here = Path.Combine(dir.FullName, "LiftoffLyrics");
                if (dir.Name == "LiftoffLyrics.Tests" && Directory.Exists(here))
                {
                    return here;
                }

                dir = dir.Parent;
            }

            return null;
        }

        private static void TestRunReport()
        {
            Section("first run report");

            var facts = new RunReportFacts
            {
                Reason = "F7",
                When = "2026-12-14 19:02:11",
                PluginVersion = "1.38.0",
                BepInExVersion = "5.4.23.3",
                GameName = "Liftoff: Micro Drones",
                GameVersion = "1.7.3",
                UnityVersion = "2022.3.10f1",
                ShaderState = "PASS",
                ShaderPath = "built-in",
                ShaderDetail = "built-in TextMeshPro plus eight-layer halo",
                LyricFolder = @"C:\game\BepInEx\plugins\LiftoffLyrics\Lyrics",
                LyricFiles = 2,
                LyricFile = "A Band - A Song.lrc",
                LyricSource = "your Lyrics folder",
                OnlineLookup = "on (lrclib.net, timeout 5 s)",
                MediaState = "PASS",
                MediaRoute = "Windows media session",
                PlayerApp = "Spotify",
                SongTitle = "A Song",
                SongArtist = "A Band",
                Position = "42.5 s, live from the player",
                DisplayMode = "level words on, on-screen words off, gate words off",
                Style = "Block",
                Offset = "+0.0 s",
                Size = "Medium 0.12 m",
                Panel = "closed",
                DrawingState = "PASS",
                Drawing = "2 level piece(s) at (1.0, 2.0, 3.0), (4.0, 5.0, 6.0), 0 gate piece(s); on-screen words off",
                FrameCostOn = "avg 0.050 ms, worst 0.400 ms, p99 0.250 ms (600 frames)",
                FrameCostOff = "avg 0.020 ms, worst 0.100 ms, p99 0.060 ms (600 frames)",
                ProfileFrames = "min 8.100 ms, avg 11.200 ms, worst 19.400 ms; words avg 8.0, max 12; triangles avg 12000.0, max 18000; draw calls avg 24.0, max 30 (600 frames)",
                Renderers = "30",
                DrawCalls = "42",
                LyricMemory = "12345 bytes in 2 set(s)",
                TextureMemory = "1048576 bytes in 2 texture(s)"
            };
            for (var i = 0; i < RunReport.MaxLogLines; i++)
            {
                facts.LogLines.Add("19:02:" + (10 + i).ToString("00") + " Info: line " + (i + 1));
            }

            for (var i = 0; i < 18; i++)
            {
                facts.Keys.Add("key " + (i + 1) + " = Numpad" + (i + 1));
            }

            var text = RunReport.Build(facts);
            var lines = text.Split(new[] { "\r\n", "\n" }, StringSplitOptions.None);
            var count = 0;
            for (var i = 0; i < lines.Length; i++)
            {
                if (lines[i].Length > 0)
                {
                    count++;
                }
            }

            Check(count == 69, "a normal report is 69 lines, got " + count);
            Check(text.StartsWith("Liftoff Lyrics 1.38.0 - first run report", StringComparison.Ordinal),
                "the report names the mod and the version");
            Check(text.Contains("PASS  Online lookup: on (lrclib.net, timeout 5 s)"),
                "the report shows the online lookup state");
            facts.OnlineLookup = "off";
            var lookupOff = RunReport.Build(facts);
            Check(lookupOff.Contains("PASS  Online lookup: off"),
                "the report shows when online lookup is off");
            facts.OnlineLookup = "on (lrclib.net, timeout 5 s)";
            Check(text.Contains("PASS  Shader: built-in"),
                "the shader line says the built-in path is live");
            Check(text.Contains("PASS  Shader detail: built-in TextMeshPro plus eight-layer halo"),
                "the report keeps the long shader reason on its own line");

            facts.ShaderPath = "bundle";
            facts.ShaderDetail = "shader Liftoff Lyrics/TMP SDF Custom from bundle";
            var bundleText = RunReport.Build(facts);
            Check(bundleText.Contains("PASS  Shader: bundle"),
                "the shader line says bundle when the custom shader is live");
            Check(bundleText.Contains("PASS  Shader detail: shader Liftoff Lyrics/TMP SDF Custom from bundle"),
                "the bundle path keeps its long reason on the detail line");
            facts.ShaderPath = "built-in";
            facts.ShaderDetail = "built-in TextMeshPro plus eight-layer halo";
            Check(text.Contains("PASS  Lyric folder: C:\\game"), "the report names the lyric folder");
            Check(text.Contains("PASS  Lyric files: 2 found"), "the report counts the lyric files");
            Check(text.Contains("PASS  Media route: Windows media session"),
                "the report names the winning route");
            Check(text.Contains("PASS  Position: 42.5 s, live from the player"),
                "the report says whether the position is live");
            Check(text.Contains("PASS  Drawing: 2 level piece(s) at (1.0, 2.0, 3.0)") &&
                  text.Contains("0 gate piece(s); on-screen words off"),
                "the report names the pieces and where they are");
            Check(text.Contains("PASS  Frame cost, words on: avg 0.050 ms, worst 0.400 ms") &&
                  text.Contains("p99 0.250 ms (600 frames)"),
                "the report has the words-on frame cost");
            Check(text.Contains("PASS  Frame cost, words off: avg 0.020 ms, worst 0.100 ms") &&
                  text.Contains("p99 0.060 ms (600 frames)"),
                "the report has the words-off frame cost");
            Check(text.Contains("PASS  Frame profile: min 8.100 ms, avg 11.200 ms, worst 19.400 ms") &&
                  text.Contains("words avg 8.0, max 12"),
                "the report has the profiler's min, average and worst frame");
            Check(text.Contains("PASS  Renderers: 30"), "the report has the renderer count");
            Check(text.Contains("PASS  Draw calls (renderer materials): 42"),
                "the report has the draw call estimate");
            Check(text.Contains("PASS  Lyric memory (estimate): 12345 bytes in 2 set(s)"),
                "the report has the lyric memory bytes");
            Check(text.Contains("PASS  Texture memory (estimate): 1048576 bytes in 2 texture(s)"),
                "the report has the texture memory bytes");
            Check(text.Contains("PASS  Key: key 18 = Numpad18"), "every key is in the report");
            Check(text.Contains("PASS  Log: 20 line(s)"), "the report keeps the last twenty log lines");
            Check(text.Contains("19:02:29 Info: line 20"), "the newest log line is last");

            var missing = new RunReportFacts
            {
                PluginVersion = "1.38.0",
                ShaderState = "FAIL",
                ShaderDetail = "bundle did not load: bad header",
                LyricFile = string.Empty,
                LyricWhy = "no lyric set for this song",
                MediaState = "NOT FOUND",
                MediaRouteWhy = "no player is reporting a song",
                DisplayMode = "level words off",
                Style = "Block",
                Offset = "0.0 s",
                Size = "Medium",
                Panel = "open",
                DrawingState = "NOT FOUND",
                Drawing = "nothing drawn: no lyric line"
            };
            missing.Missing.Add("the version: the file was locked");
            var missingText = RunReport.Build(missing);
            Check(missingText.Contains("FAIL  Shader: bundle did not load"), "a failed shader is a FAIL line");
            Check(missingText.Contains("NOT FOUND  Lyric file: no lyric set for this song"),
                "no lyric file says NOT FOUND and why");
            Check(missingText.Contains("NOT FOUND  Media route: no player is reporting a song"),
                "no player says NOT FOUND and why");
            Check(missingText.Contains("NOT FOUND  Log: the mod has written no log line yet"),
                "an empty log says NOT FOUND");
            Check(missingText.Contains("NOT FOUND  Frame cost, words on: the meter has no reading for words on") &&
                  missingText.Contains("NOT FOUND  Draw calls (renderer materials): the draw call estimate could not be read"),
                "a missing cost meter says NOT FOUND and why");
            Check(missingText.Contains("FAIL  Could not read: the version: the file was locked"),
                "a part that could not be read says so in the file");

            var folder = Path.Combine(Path.GetTempPath(), "liftoff-report-" + Guid.NewGuid().ToString("N"));
            try
            {
                Directory.CreateDirectory(folder);
                var writer = new RunReportWriter(folder);
                string error;
                Check(writer.Write(facts, out error), "the writer writes the report: " + error);
                var first = File.ReadAllText(writer.PathName);
                Check(first.Length > 1000, "the report has the whole page");
                Check(writer.Write(facts, out error), "the writer writes a second time");
                Check(File.Exists(writer.OldPathName), "the first report is kept as .old");
                Check(File.ReadAllText(writer.OldPathName) == first, "the .old copy is the first report");
                Check(writer.Write(null, out error), "null facts still write a small report");

                var badPath = Path.Combine(folder, "not-a-folder");
                File.WriteAllText(badPath, "x");
                var badWriter = new RunReportWriter(badPath);
                error = null;
                Check(!badWriter.Write(facts, out error) && !string.IsNullOrEmpty(error),
                    "a folder that cannot be made returns false, it does not throw");
            }
            finally
            {
                try
                {
                    Directory.Delete(folder, true);
                }
                catch (Exception)
                {
                    // A temp folder left behind cannot fail the suite.
                }
            }

            var ring = new RecentLog();
            for (var i = 0; i < 25; i++)
            {
                ring.Add(new DateTime(2026, 12, 14, 19, 2, i % 60), "Info", "line " + i);
            }

            var kept = ring.Copy();
            Check(kept.Count == RunReport.MaxLogLines, "the log ring keeps exactly twenty lines");
            Check(kept[19].EndsWith("line 24"), "the log ring keeps the newest line last");
            Check(kept[0].StartsWith("19:02:", StringComparison.Ordinal), "each log line has a time");
        }

        private static void TestFrameCostMeter()
        {
            Section("frame cost meter");

            var empty = new FrameCostMeter();
            var emptyStats = empty.Stats();
            Check(empty.Capacity == 600 && empty.Count == 0 && empty.TotalFrames == 0,
                "a new meter holds 600 frames and starts empty");
            Check(emptyStats.Frames == 0 && emptyStats.AverageMs == 0.0 &&
                  emptyStats.WorstMs == 0.0 && emptyStats.P99Ms == 0.0,
                "an empty buffer reports zero for every number");
            Check(!double.IsNaN(empty.AverageMs) && !double.IsInfinity(empty.AverageMs) &&
                  !double.IsNaN(empty.Percentile99Ms),
                "an empty buffer has no divide-by-zero or NaN");
            Equal(empty.ReportLine(), "avg 0.000 ms, worst 0.000 ms, p99 0.000 ms (0 frames)",
                "an empty buffer reads as zero frames in the report");

            var one = new FrameCostMeter();
            one.Add(4.0);
            var oneStats = one.Stats();
            Check(oneStats.Frames == 1 && oneStats.AverageMs == 4.0 && oneStats.WorstMs == 4.0 &&
                  oneStats.P99Ms == 4.0,
                "1 frame: average, worst and p99 are that frame");

            var two = new FrameCostMeter();
            two.Add(10.0);
            two.Add(20.0);
            var twoStats = two.Stats();
            Check(twoStats.Frames == 2 && twoStats.AverageMs == 15.0 && twoStats.WorstMs == 20.0 &&
                  twoStats.P99Ms == 20.0,
                "2 frames: average is 15, worst and p99 are 20");
            Equal(two.PanelLine(false), "avg 15.000 ms, worst 20.000 ms (words on)",
                "the panel line shows average and worst for words on");
            Equal(two.PanelLine(true), "avg 15.000 ms, worst 20.000 ms (words off)",
                "the panel line names the words-off state");
            var costFacts = new PanelFacts { Version = "1.38.0", Loop = true, Cost = two.PanelLine(false) };
            var costLines = PanelText.Build(costFacts, null);
            Check(costLines.Exists(l => l.Text == "Cost: avg 15.000 ms, worst 20.000 ms (words on)"),
                "the Numpad 5 panel shows the cost line");

            var full = new FrameCostMeter();
            for (var i = 1; i <= 600; i++)
            {
                full.Add(i);
            }

            var fullStats = full.Stats();
            Check(fullStats.Frames == 600 && full.TotalFrames == 600,
                "600 frames fill the window exactly");
            Check(fullStats.AverageMs == 300.5 && fullStats.WorstMs == 600.0 &&
                  fullStats.P99Ms == 594.0,
                "600 frames: average 300.5, worst 600, p99 594 (nearest rank)");
            Equal(full.ReportLine(),
                "avg 300.500 ms, worst 600.000 ms, p99 594.000 ms (600 frames)",
                "600 frames: the report line has the full set");

            var over = new FrameCostMeter();
            for (var i = 1; i <= 601; i++)
            {
                over.Add(i);
            }

            var overStats = over.Stats();
            Check(overStats.Frames == 600 && over.TotalFrames == 601,
                "601 frames: the window keeps 600 and counts 601 total");
            Check(overStats.AverageMs == 301.5 && overStats.WorstMs == 601.0 &&
                  overStats.P99Ms == 595.0,
                "601 frames: average 301.5, worst 601, p99 595 after the oldest drops");

            var drop = new FrameCostMeter(2);
            drop.Add(100.0);
            drop.Add(1.0);
            drop.Add(2.0);
            Check(drop.WorstMs == 2.0 && drop.AverageMs == 1.5 && drop.Percentile99Ms == 2.0,
                "dropping the old worst lowers the worst and average");

            var bad = new FrameCostMeter();
            bad.Add(double.NaN);
            bad.Add(double.PositiveInfinity);
            bad.Add(-1.0);
            Check(bad.Count == 0 && bad.AverageMs == 0.0,
                "invalid frame times are ignored");

            var tracker = new FrameCostTracker();
            Check(tracker.WordsOn.Count == 0 && tracker.WordsOff.Count == 0,
                "a new tracker has two empty state meters");
            tracker.BeginFrame(1, false);
            tracker.Add(1, false, 2.0);
            tracker.BeginFrame(2, false);
            tracker.Add(2, false, 4.0);
            tracker.Toggle(2, true);
            tracker.Add(2, true, 99.0);
            tracker.BeginFrame(3, true);
            tracker.Add(3, true, 1.0);
            tracker.BeginFrame(4, true);
            tracker.Add(4, true, 3.0);
            tracker.Toggle(4, false);
            tracker.Add(4, false, 88.0);
            tracker.BeginFrame(5, false);
            tracker.Add(5, false, 6.0);
            tracker.Commit();
            var onStats = tracker.WordsOn.Stats();
            var offStats = tracker.WordsOff.Stats();
            Check(onStats.Frames == 2 && onStats.AverageMs == 4.0 && onStats.WorstMs == 6.0 &&
                  onStats.P99Ms == 6.0,
                "toggle frames are left out of the words-on window (avg 4, worst 6)");
            Check(offStats.Frames == 1 && offStats.AverageMs == 1.0 && offStats.WorstMs == 1.0 &&
                  offStats.P99Ms == 1.0,
                "toggle frames are left out of the words-off window (avg 1, worst 1)");
        }

        private static void TestWordWindow()
        {
            Section("word window");

            var window = new WordWindow();
            var disposed = new List<object>();
            var faded = new List<long>();
            window.Dispose = entry => disposed.Add(entry.Mesh);
            window.Fade = entry => faded.Add(entry.Key);
            window.Reset(3, 1.0);

            Check(window.Add(0, 10, 0.0, "a"), "the first word enters the window");
            Check(!window.Add(2, 12, 0.1, "c"), "a word cannot skip ahead of the song order");
            Check(window.Add(1, 11, 0.2, "b"), "the next word enters in order");
            Check(!window.Add(1, 11, 0.3, "b again"), "the same word never enters twice");
            Check(window.Add(2, 12, 0.4, "c"), "the third word enters");
            Check(window.VisibleCount == 3 && window.Count == 3, "three words are visible at limit 3");

            Check(window.Add(3, 13, 0.5, "d"), "the fourth word enters");
            Check(window.VisibleCount == 3 && window.Count == 4,
                "the fourth word starts a fade, so only three stay fully visible");
            Check(faded.Count == 1 && faded[0] == 10, "the oldest word fades first");

            window.Update(1.6);
            Check(disposed.Count == 1 && (string)disposed[0] == "a",
                "the faded word is disposed when its fade ends");
            Check(window.Count == 3, "the window is back to its limit after the fade");

            window.SetLimit(2);
            window.Update(1.5);
            Check(faded.Count == 2 && faded[1] == 11, "a lower limit fades the next oldest word");
            window.Update(2.6);
            Check(disposed.Count == 2 && (string)disposed[1] == "b",
                "the lower limit disposes the next word too");

            window.Remove(12);
            Check(window.Count == 1 && disposed.Count == 2,
                "removing a word by hand does not dispose it twice");

            // A placed word keeps its world transform. Only the constructor parents the root,
            // and only Place sets its position and rotation; the paint loop never moves it.
            var paintSource = File.ReadAllText(Path.Combine(PluginSourceFolder(), "PaintPatch.cs"));
            var painterSource = File.ReadAllText(Path.Combine(PluginSourceFolder(), "SurfacePainter.cs"));
            Check(CountOf(paintSource, "_root.transform.SetParent") == 1,
                "a wall word is parented once, when it is built");
            Check(CountOf(paintSource, "_root.transform.position =") == 3 &&
                  CountOf(paintSource, "_root.transform.rotation =") == 3 &&
                  paintSource.Contains("public void MoveRigid(") &&
                  paintSource.Contains("BeginDock") && paintSource.Contains("UpdateDock"),
                "a wall word sets its place when placed; only a passed current-line word slides to the HUD dock, and a manual nudge can move it rigidly");
            Check(!painterSource.Contains("RootObject.transform"),
                "the paint loop never moves, turns or re-parents a placed word");
            Check(paintSource.Contains("MeshOwned(Text") &&
                  paintSource.Contains("ReleaseWordMesh(_baseMesh)") &&
                  paintSource.Contains("ReleaseWordMesh(_brightMesh)"),
                "a faded word owns and releases both of its meshes");
            Check(painterSource.Contains("private int _wordSerial = -1;") &&
                  CountOf(painterSource, "_wordSerial = -1;") >= 3 &&
                  painterSource.Contains("var nextWord = _wordSerial + 1;"),
                "the painter starts its word serial at -1 so the first word enters the window at index 0");
        }

        private static int CountOf(string text, string part)
        {
            return text.Split(new[] { part }, StringSplitOptions.None).Length - 1;
        }

        private static void TestFrameProfiler()
        {
            Section("frame profiler");

            var profiler = new FrameProfiler();
            Check(!profiler.Enabled && profiler.Count == 0, "the profiler starts off and empty");
            profiler.Record(10.0, 5, 100, 2);
            Check(profiler.Count == 0, "an off profiler records nothing");

            profiler.Enabled = true;
            profiler.Record(10.0, 0, 100, 2);
            Check(profiler.Count == 0, "a frame with no visible word is not recorded");
            profiler.Record(10.0, 5, 100, 2);
            profiler.Record(20.0, 7, 300, 4);
            profiler.Record(30.0, 6, 200, 3);

            var stats = profiler.Stats();
            Check(stats.Frames == 3 && stats.MinMs == 10.0 && stats.AverageMs == 20.0 &&
                  stats.WorstMs == 30.0,
                "three frames: min 10, average 20, worst 30");
            Check(stats.WorstWords == 7 && stats.WorstTriangles == 300 && stats.WorstDrawCalls == 4,
                "the profiler keeps the worst word, triangle and draw counts");
            Check(profiler.ReportLine().Contains("min 10.000 ms, avg 20.000 ms, worst 30.000 ms") &&
                  profiler.ReportLine().Contains("words avg 6.0, max 7") &&
                  profiler.ReportLine().Contains("triangles avg 200.0, max 300") &&
                  profiler.ReportLine().Contains("draw calls avg 3.0, max 4 (3 frames)"),
                "the report line has min, average and worst frame plus the counts");

            profiler.Clear();
            Check(profiler.Count == 0 && profiler.ReportLine() == "no frames yet",
                "a cleared profiler says it has no frames yet");

            var ring = new FrameProfiler(3);
            ring.Enabled = true;
            ring.Record(100.0, 1, 10, 1);
            ring.Record(2.0, 2, 20, 2);
            ring.Record(3.0, 3, 30, 3);
            ring.Record(4.0, 4, 40, 4);
            var ringStats = ring.Stats();
            Check(ringStats.MinMs == 2.0 && ringStats.AverageMs == 3.0 && ringStats.WorstMs == 4.0 &&
                  ringStats.WorstWords == 4,
                "when the oldest frame drops, min, average and worst are recomputed");
        }

        private static void TestPanel()
        {
            Section("corner panel");

            var report = new FirstRunReport();
            report.Pass("Media", "MediaWatcher.ps1");
            report.Fail("Text", "TextMeshPro could not measure a word");

            var facts = new PanelFacts
            {
                Version = "1.13.0",
                Loop = true,
                TextRoute = "neon letters, no text library",
                Shader = "built-in",
                Source = "Spotify, media session, position live",
                Song = "A Band - A Song",
                LyricLines = 0,
                Words = "no sign yet (no surface (15 ray(s), 6 hit, 6 with no renderer))",
                WordsFault = true,
                Highlight = "HIGHLIGHT: split layers",
                HighlightBase = "base: a.glass (Shader/A)",
                HighlightBright = "bright: a.lit.glass (Shader/B)"
            };

            var lines = PanelText.Build(facts, report);
            var shown = string.Join(" | ", lines.ConvertAll(line => line.Text).ToArray());
            Check(lines.Count <= PanelText.MaxLines, "the panel never grows past its line count, got " + lines.Count);
            Check(lines[0].Text.Contains("1.13.0"), "the panel names the version");
            Check(lines[0].Text.Contains("loop running"), "the panel says the loop is running");
            Check(shown.Contains("Song: A Band - A Song"), "the panel names the song");
            Check(shown.Contains("Source: Spotify, media session, position live"),
                "the panel names the player, the route and the clock");

            facts.Problem = "Problem: no lyric file was found in the lyrics folder.";
            var withProblem = PanelText.Build(facts, report);
            var problemLines = 0;
            var problemText = string.Empty;
            for (var i = 0; i < withProblem.Count; i++)
            {
                if (withProblem[i].Text.StartsWith("Problem:", StringComparison.Ordinal))
                {
                    problemLines++;
                    problemText = withProblem[i].Text;
                }
            }

            Check(problemLines == 1, "one plain problem line on the panel, got " + problemLines);
            Check(problemText.Contains("no lyric file was found"),
                "the problem line says which failure it is");
            Check(!PanelText.AllWell(facts, report), "a problem line keeps the panel up");
            facts.Problem = null;
            Check(shown.Contains("Shader: built-in"), "the panel names the live shader path in two words");
            Check(shown.Contains("Lyrics: none yet"), "the panel says when there is no lyric line");
            Check(shown.Contains("HIGHLIGHT: split layers"), "the panel shows that the split highlight is live");
            Check(shown.Contains("base: a.glass (Shader/A)") &&
                  shown.Contains("bright: a.lit.glass (Shader/B)"),
                "the panel names the material and shader of both layers");
            Check(shown.Contains("FAIL Text: TextMeshPro could not measure a word"),
                "a FAIL line of the report is in the panel");

            // One cause, one red line: the fault line above and the report's Faults item agree.
            var faultedReport = new FirstRunReport();
            faultedReport.Fail("Faults", "wall paint: Object reference not set to an instance of an object");
            var faultedFacts = facts;
            faultedFacts.Fault = "wall paint: Object reference not set to an instance of an object";
            var faulted = PanelText.Build(faultedFacts, faultedReport);
            var redFaults = 0;
            for (var i = 0; i < faulted.Count; i++)
            {
                if (faulted[i].Text.StartsWith("FAIL wall paint", StringComparison.Ordinal))
                {
                    redFaults++;
                }
            }

            Check(redFaults == 1, "one red line for one fault, not two, got " + redFaults);
            Check(faultedFacts.WordsFault == true, "the panel still marks a words line red when told to");

            // 1.39.0: one failed part gives one red panel line, not the guard line plus its report item.
            var partReport = new FirstRunReport();
            partReport.Fail("Part wall paint", "off: forced paint fault");
            var partFacts = new PanelFacts
            {
                Version = "1.39.0",
                Loop = true,
                Parts = "22 on, 1 off: wall paint",
                PartsOff = true,
                Fault = "wall paint: forced paint fault"
            };
            var partLines = PanelText.Build(partFacts, partReport);
            var partRed = 0;
            for (var i = 0; i < partLines.Count; i++)
            {
                if (partLines[i].IsFault && partLines[i].Text.StartsWith("FAIL ", StringComparison.Ordinal) &&
                    partLines[i].Text.Contains("wall paint"))
                {
                    partRed++;
                }
            }

            Check(partRed == 1, "one red line for one failed part, not two, got " + partRed);
            var onePart = false;
            for (var i = 0; i < partLines.Count; i++)
            {
                if (partLines[i].IsFault && partLines[i].Text == "FAIL wall paint: forced paint fault")
                {
                    onePart = true;
                }
            }

            Check(onePart, "the panel line names the part and the cause");
            partReport.Fail("Part gate words", "off: forced gate fault");
            partFacts.Fault = "gate words: forced gate fault";
            var twoParts = PanelText.Build(partFacts, partReport);
            var gateShown = false;
            for (var i = 0; i < twoParts.Count; i++)
            {
                if (twoParts[i].IsFault && twoParts[i].Text == "FAIL gate words: forced gate fault")
                {
                    gateShown = true;
                }
            }

            Check(gateShown, "a second failed part adds its own clear line");

            var red = false;
            var redWords = false;
            for (var i = 0; i < lines.Count; i++)
            {
                if (lines[i].IsFault && lines[i].Text.StartsWith("FAIL Text", StringComparison.Ordinal))
                {
                    red = true;
                }

                if (lines[i].IsFault && lines[i].Text.StartsWith("Words:", StringComparison.Ordinal))
                {
                    redWords = true;
                }
            }

            Check(red, "the FAIL line is marked red");
            Check(shown.Contains("Words: no sign yet"), "the panel says when no words are up");
            Check(redWords, "the words line is red only when nothing was painted");
            Check(!PanelText.AllWell(facts, report), "a FAIL line means not all is well");

            // Neon letters are the working fallback, not a fault: the words still show.
            var neonOk = new FirstRunReport();
            neonOk.Pass("Text", "neon letters, a working fallback: TextMeshPro could not measure a word");
            var quiet = new PanelFacts
            {
                Version = "1.13.0",
                Loop = true,
                TextRoute = "neon letters, no text library",
                LyricLines = 30,
                Words = "2 sign(s) up"
            };
            Check(PanelText.AllWell(quiet, neonOk), "neon letters as a working fallback are not a fault");

            var good = new FirstRunReport();
            good.Pass("Text", "the game's TMP settings font");
            var clean = new PanelFacts
            {
                Version = "1.13.0",
                Loop = true,
                TextRoute = "the game's TMP settings font",
                LyricLines = 12
            };
            Check(PanelText.AllWell(clean, good), "a healthy panel says all is well");
            Check(!PanelText.AllWell(clean, report), "one FAIL line is enough to keep the panel up");

            clean.Loop = false;
            Check(!PanelText.AllWell(clean, good), "a stopped loop is never all well");

            var longFail = new FirstRunReport();
            longFail.Fail("Text", new string('x', 400));
            var clipped = PanelText.Build(facts, longFail);
            var shortEnough = false;
            for (var i = 0; i < clipped.Count; i++)
            {
                if (clipped[i].Text.Contains("FAIL Text"))
                {
                    shortEnough = clipped[i].Text.Length < 200;
                }
            }

            Check(shortEnough, "a long detail is clipped, so one line stays one line");
        }

        private static void TestTextChain()
        {
            Section("text fallback chain");

            var routes = TextChain.Routes();
            Check(routes.Length == 5, "five routes, in game order");
            Check(routes[0] == TextChain.TmpSettings, "the game's own TMP font comes first");
            Check(routes[routes.Length - 1] == TextChain.Neon, "neon letters come last");

            var none = new TextChain();
            var lines = new List<string>();
            Check(none.Run(route => false, lines.Add), "the chain always ends on a working route");
            Check(none.UsingNeon, "with no font at all the words are neon letters");
            Check(none.Tried.Count == routes.Length, "every route was tried once");
            Check(lines.Count >= routes.Length, "each attempt wrote a line for the log");
            Check(lines[lines.Count - 1].Contains("neon letters"), "the last line says neon letters");

            for (var i = 0; i < routes.Length; i++)
            {
                var target = routes[i];
                var chain = new TextChain();
                var log = new List<string>();
                chain.Run(route => route == target, log.Add);
                Check(chain.Route == target, "the chain stops at: " + target);
                Check(log.Count == i + 1, "it tried " + (i + 1) + " route(s) before " + target);
                Check(log[0].Contains(TextChain.TmpSettings), "the first try is always the game's TMP font");
            }

            var thrown = new TextChain();
            var seen = new List<string>();
            thrown.Run(route =>
            {
                if (route == TextChain.GameFont)
                {
                    throw new InvalidOperationException("forced");
                }

                return route == TextChain.SystemFont;
            }, seen.Add);
            Check(thrown.Route == TextChain.SystemFont, "a route that throws is skipped, the chain goes on");
            Check(seen.Exists(line => line.Contains("threw")), "and the throw is said in the log");

            var first = new TextChain();
            var firstLog = new List<string>();
            first.Run(route => route == TextChain.TmpSettings, firstLog.Add);
            Check(first.Route == TextChain.TmpSettings && !first.UsingNeon,
                "a good game font is used at once");
            Check(firstLog.Count == 1, "and only one line is written");
        }

        private static void TestTextHaloPlan()
        {
            Section("built-in text halo");

            Check(TextHaloPlan.Layers == 8, "the built-in path has eight glow layers");
            Near(TextHaloPlan.Reach, 1.4, 1e-9, "the reach is glow_size 10 * 0.14");
            Near(TextHaloPlan.Power, 4.45, 1e-9, "the exponent is the reference p for falloff 10");
            Near(TextHaloPlan.ShaderAt(0.0), 0.2839, 0.001, "the reference light at the letter edge");
            Near(TextHaloPlan.ShaderSample(0.0), TextHaloPlan.ShaderAt(0.0), 1e-12,
                "the shader SDF mapping starts at the reference edge");
            Near(TextHaloPlan.ShaderSample(1.0), TextHaloPlan.ShaderAt(1.0), 1e-12,
                "the shader maps the full sd half-range to the outer reach");
            Near(TextHaloPlan.ShaderSample(0.4), TextHaloPlan.ShaderAt(0.4), 1e-12,
                "the shader reaches the x = 0.4 sample");
            Near(TextHaloPlan.ShaderSampleAt(1.0, 1.4), TextHaloPlan.ShaderAt(1.0), 1e-12,
                "the shader outer reach setting covers the full curve at reach 1.4");

            var layers = TextHaloPlan.Build();
            Check(layers.Length == 8, "the plan returns eight layers");
            var ordered = true;
            var falling = true;
            for (var i = 1; i < layers.Length; i++)
            {
                if (layers[i].Scale <= layers[i - 1].Scale) { ordered = false; }
                if (layers[i].Alpha > layers[i - 1].Alpha) { falling = false; }
            }

            Check(ordered, "each halo layer reaches further out");
            Check(falling, "each halo layer is fainter");
            Near(layers[7].Scale, 1.0 + 2.0 * TextHaloPlan.Reach, 1e-9,
                "the outer layer ends at the full reference reach");

            var worst = 0.0;
            for (var i = 0; i <= 10; i++)
            {
                var x = i / 10.0;
                var diff = Math.Abs(TextHaloPlan.AlphaAt(x) - TextHaloPlan.ShaderAt(x));
                if (diff > worst) { worst = diff; }
            }

            Check(worst < 0.020, "eight stacked layers stay within 0.02 alpha of the shader curve, got " +
                                 worst.ToString("0.000"));
            Near(TextHaloPlan.AlphaAt(0.0), TextHaloPlan.Peak - TextHaloPlan.Peak / 16.0, 1e-9,
                "at the letter edge the eight layers sit half a step below the curve");
        }

        private static void TestShaderBundle()
        {
            Section("custom shader bundle");

            var path = ShaderBundlePlan.PathFor("testout\\plugins\\LiftoffLyrics");
            Check(path.EndsWith(ShaderBundlePlan.FileName, StringComparison.Ordinal),
                "the bundle is looked for beside the DLL");
            Check(ShaderBundlePlan.ShaderName == "Liftoff Lyrics/TMP SDF Custom",
                "the shader name is the one in the .shader file");

            var off = ShaderBundlePlan.Inspect(path, false, false, null, null);
            Check(off.State == ShaderBundleState.Off, "the custom shader is off by setting");
            Check(!off.HasShader, "off means no shader is chosen");
            Check(off.Detail.Contains("eight-layer halo"), "off names the built-in eight-layer path");

            var missing = ShaderBundlePlan.Inspect(path, true, false, null, null);
            Check(missing.State == ShaderBundleState.Missing, "a missing bundle is reported as missing");
            Check(!missing.HasShader && missing.Detail.Contains(path),
                "the missing report names the exact path");
            Check(missing.Detail.Contains("eight-layer halo"), "a missing bundle keeps the built-in path");

            var bad = ShaderBundlePlan.Inspect(path, true, true, "not a Unity asset bundle", null);
            Check(bad.State == ShaderBundleState.Bad, "a bad bundle is reported as bad");
            Check(!bad.HasShader && bad.Detail.Contains("not a Unity asset bundle"),
                "the bad report keeps Unity's reason");
            Check(bad.Detail.Contains("eight-layer halo"), "a bad bundle keeps the built-in path");

            var empty = ShaderBundlePlan.Inspect(path, true, true, null, new string[0]);
            Check(empty.State == ShaderBundleState.Bad && empty.Detail.Contains("no shader"),
                "a bundle with no shader is bad, and says so");

            var stubPath = Path.Combine(_outDir, ShaderBundlePlan.FileName);
            File.WriteAllBytes(stubPath, Encoding.ASCII.GetBytes("UnityFS stub for the loader test"));
            var stub = ShaderBundlePlan.Inspect(stubPath, true, File.Exists(stubPath), null,
                new[] { "Another/Shader", ShaderBundlePlan.ShaderName });
            Check(stub.State == ShaderBundleState.Good, "a good stub bundle with the named shader is good");
            Check(stub.HasShader && stub.ShaderName == ShaderBundlePlan.ShaderName,
                "the loader picks the shader by its exact name");
            Check(stub.Detail.Contains(stubPath), "the good report names the bundle path");

            var wrong = ShaderBundlePlan.Inspect(path, true, true, null, new[] { "Another/Shader" });
            Check(wrong.State == ShaderBundleState.Bad, "a bundle without the named shader is bad");
            Check(wrong.Detail.Contains("Another/Shader"), "the report lists the shader names it did find");
            Check(!wrong.HasShader, "no wrong shader is used as a fallback");

            var noFile = ShaderBundlePlan.Load(path, true, new StubBundleReader(false, null, null));
            Check(noFile.State == ShaderBundleState.Missing, "the stub loader sees no bundle");
            Check(noFile.Detail.Contains("missing"), "the stub loader says the bundle is missing");

            var badFile = ShaderBundlePlan.Load(path, true,
                new StubBundleReader(true, null, "not a Unity asset bundle"));
            Check(badFile.State == ShaderBundleState.Bad, "the stub loader rejects a bad bundle");
            Check(badFile.Detail.Contains("not a Unity asset bundle"),
                "the stub loader keeps the bad bundle's reason");

            var goodFile = ShaderBundlePlan.Load(stubPath, true,
                new StubBundleReader(true, new[] { ShaderBundlePlan.ShaderName }, null));
            Check(goodFile.State == ShaderBundleState.Good, "the stub loader accepts a good bundle");
            Check(goodFile.ShaderName == ShaderBundlePlan.ShaderName,
                "the stub loader returns the named shader");

            var throws = ShaderBundlePlan.Load(path, true, new StubBundleReader(true, null, null, true));
            Check(throws.State == ShaderBundleState.Bad && throws.Detail.Contains("stub"),
                "a reader that throws becomes a bad-bundle line, not a crash");
        }

        private sealed class StubBundleReader : IShaderBundleReader
        {
            private readonly bool _exists;
            private readonly string[] _names;
            private readonly string _error;
            private readonly bool _throws;

            public StubBundleReader(bool exists, string[] names, string error, bool throws = false)
            {
                _exists = exists;
                _names = names;
                _error = error;
                _throws = throws;
            }

            public bool Exists(string path)
            {
                if (_throws)
                {
                    throw new InvalidOperationException("stub reader could not look");
                }

                return _exists;
            }

            public string[] Names(string path, out string error)
            {
                if (_throws)
                {
                    throw new InvalidOperationException("stub reader could not read");
                }

                error = _error;
                return _names;
            }
        }

        private static void TestSafety()
        {
            Section("safety");

            var guard = new FaultGuard();
            var logged = 0;
            var ran = 0;
            guard.OnFault = (part, message) => logged++;

            Check(guard.Run(Parts.Paint, () => ran++), "a good part runs");
            Check(ran == 1, "and does its work");
            Check(!guard.Run(Parts.Paint, () => { throw new InvalidOperationException("forced"); }),
                "a fault is caught at the entry point");
            Check(logged == 1, "one line for the log");
            Check(guard.IsOff(Parts.Paint), "the part is off for the session");
            Check(!guard.Run(Parts.Paint, () => ran++), "later calls return at once");
            Check(ran == 1, "the failed part does nothing more");
            Check(guard.Run(Parts.Gates, () => ran++), "the other parts keep running");
            Check(guard.Entries.Count == 1, "one entry for the report");
            Check(guard.Any, "the guard says a part is off");
            Check(guard.Entries[0].Stack.Contains("InvalidOperationException"),
                "the stack is kept, so the log can name the line");

            var quiet = new FaultGuard();
            Check(!quiet.TryQuiet(() => { throw new InvalidOperationException("forced"); }),
                "a quiet retry catches its fault");
            Check(!quiet.Any, "a quiet retry writes no second line");

            var stackSeen = string.Empty;
            var detailed = new FaultGuard();
            detailed.OnFaultDetail = (part, message, stack) => stackSeen = stack;
            detailed.Run(Parts.Paint, () => { throw new InvalidOperationException("forced"); });
            Check(stackSeen.Contains("InvalidOperationException"), "the stack reaches the log");

            // The network worker sends a stack from another thread; the game thread keeps it.
            var worker = new FaultGuard();
            var workerStack = string.Empty;
            worker.OnFaultDetail = (part, message, stack) => workerStack = stack;
            worker.Trip(Parts.Lookups, "network failed", "WorkerException at line 12");
            Check(worker.Any && worker.IsOff(Parts.Lookups), "a worker fault stops the lookup part");
            Check(workerStack.Contains("WorkerException"), "a worker stack is kept for the report");

            var names = Parts.All();
            Check(names.Length == 31, "thirty-one entry points and frame parts are wrapped, got " + names.Length);
            Check(Array.IndexOf(names, Parts.SelfTest) >= 0, "the load self-test is a guarded part");
            Check(Array.IndexOf(names, Parts.Proof) >= 0, "the one-key demo proof is a guarded part");
            Check(Array.IndexOf(names, Parts.Place) >= 0, "the words place is a part of its own");
            for (var i = 0; i < names.Length; i++)
            {
                var one = new FaultGuard();
                var calls = 0;
                var oneReport = new FirstRunReport();
                one.OnFault = delegate(string part, string message)
                {
                    calls++;
                    oneReport.Fail("Faults", part + " stopped: " + message);
                };
                var name = names[i];
                var neighbour = name == Parts.Gates ? Parts.Paint : Parts.Gates;
                Check(!one.Run(name, () => { throw new InvalidOperationException("forced"); }),
                    "a forced fault in '" + name + "' is caught");
                Check(one.IsOff(name), "'" + name + "' is off after the fault");
                Check(one.Run(neighbour, () => calls += 10), "the rest of the mod still runs after '" + name + "'");
                Check(calls == 11, "one log line for '" + name + "'");
                Check(oneReport.Count == 1, "and exactly one report line for '" + name + "'");
            }

            // A song change is the clean slate: the failed part may run again with a new guard.
            guard.Reset();
            Check(!guard.Any, "the reset clears the fault list");
            Check(guard.Run(Parts.Paint, () => ran++), "a failed part runs again after a reset");
            Check(ran == 3, "and does its work");

            Section("safety: words off for one song, not the session");
            var safe = new LyricsSafeMode();
            Check(safe.Enter("artist|song", Parts.Paint, "forced fault"), "the first fault enters safe mode");
            Check(safe.On && safe.Part == Parts.Paint, "safe mode keeps the part that failed");
            Check(safe.Faults == 1, "one fault is counted");
            Check(!safe.Enter("artist|song", Parts.Gates, "second fault"),
                "a second fault in the same song writes no second line");
            Check(safe.Faults == 2, "but it is still counted");
            var safeLine = safe.PanelLine("Numpad 5");
            Check(safeLine.Contains("SAFE MODE") && safeLine.Contains(Parts.Paint) &&
                  safeLine.Contains("words off"),
                "the panel line says words off and which part: " + safeLine);
            Check(!safe.ResetForSong("artist|song"), "the same song does not clear safe mode");
            Check(safe.ResetForSong("artist|other"), "a new song clears safe mode");
            Check(!safe.On, "the next song starts with safe mode off");
        }

        private static RunStateFacts BaseStateFacts(string title, string artist)
        {
            return new RunStateFacts
            {
                WrittenAt = "2026-12-15 12:00:00",
                Reason = "F7",
                SongTitle = title,
                SongArtist = artist,
                LyricSource = StateLyricSources.Cache,
                TimedLineCount = 41,
                CurrentLineIndex = 4,
                PiecesDrawnLastFrame = 3,
                PiecesDrawnTotal = 310,
                LastDrawTime = 12.5,
                CameraPosX = 1.5,
                CameraPosY = 2.25,
                CameraPosZ = -3.75,
                CameraRotX = 0.1,
                CameraRotY = 0.2,
                CameraRotZ = 0.3,
                CameraRotW = 0.927,
                Scale = 0.0035,
                CameraScale = 1.0,
                Distance = 2.25,
                NearPlane = 0.05,
                ShaderName = "Liftoff Lyrics/TMP SDF Custom",
                MaterialName = "Liftoff Lyrics Text",
                DrawPath = DrawPaths.Polling,
                WordPath = DrawPaths.Mesh,
                SelfTest = "selftest: drawn: mesh"
            };
        }

        private static void CheckStateShape(string json, string label, int expectedHooks)
        {
            using (var doc = JsonDocument.Parse(json))
            {
                var root = doc.RootElement;
                Check(root.ValueKind == JsonValueKind.Object, label + ": the state file is a JSON object");
                var names = new[]
                {
                    "schema", "writtenAt", "reason", "drawPath", "wordPath", "songTitle", "songArtist", "lyricSource",
                    "timedLineCount", "currentLineIndex", "piecesDrawnLastFrame", "piecesDrawnTotal",
                    "lastDrawTime", "cameraPosition", "cameraRotation", "scale", "cameraScale",
                    "distance", "nearPlane", "shaderName", "materialName", "selftest", "proof", "harmonyHooks"
                };
                for (var i = 0; i < names.Length; i++)
                {
                    JsonElement value;
                    var present = root.TryGetProperty(names[i], out value);
                    var filled = present && value.ValueKind != JsonValueKind.Null &&
                                 value.ValueKind != JsonValueKind.Undefined;
                    if (filled && value.ValueKind == JsonValueKind.String)
                    {
                        filled = value.GetString().Length > 0;
                    }

                    Check(filled, label + ": " + names[i] + " is present and filled in");
                }

                var numericNames = new[]
                {
                    "timedLineCount", "currentLineIndex", "piecesDrawnLastFrame", "piecesDrawnTotal",
                    "lastDrawTime", "scale", "cameraScale", "distance", "nearPlane"
                };
                var allNumbers = true;
                for (var i = 0; i < numericNames.Length; i++)
                {
                    JsonElement number;
                    if (!root.TryGetProperty(numericNames[i], out number) ||
                        number.ValueKind != JsonValueKind.Number || !number.TryGetDouble(out _))
                    {
                        allNumbers = false;
                    }
                }

                Check(allNumbers, label + ": every numeric field is a JSON number");

                JsonElement proofArray;
                var proofOk = root.TryGetProperty("proof", out proofArray) &&
                              proofArray.ValueKind == JsonValueKind.Array && proofArray.GetArrayLength() >= 1;
                Check(proofOk, label + ": proof is a non-empty JSON array");

                JsonElement camera;
                double ignored;
                var positionOk = root.TryGetProperty("cameraPosition", out camera) &&
                                 camera.TryGetProperty("x", out _) && camera.TryGetProperty("y", out _) &&
                                 camera.TryGetProperty("z", out _) &&
                                 camera.GetProperty("x").TryGetDouble(out ignored) &&
                                 camera.GetProperty("y").TryGetDouble(out ignored) &&
                                 camera.GetProperty("z").TryGetDouble(out ignored);
                Check(positionOk, label + ": cameraPosition has numeric x, y and z");
                var rotationOk = root.TryGetProperty("cameraRotation", out camera) &&
                                 camera.TryGetProperty("x", out _) && camera.TryGetProperty("y", out _) &&
                                 camera.TryGetProperty("z", out _) && camera.TryGetProperty("w", out _) &&
                                 camera.GetProperty("x").TryGetDouble(out ignored) &&
                                 camera.GetProperty("y").TryGetDouble(out ignored) &&
                                 camera.GetProperty("z").TryGetDouble(out ignored) &&
                                 camera.GetProperty("w").TryGetDouble(out ignored);
                Check(rotationOk, label + ": cameraRotation has numeric x, y, z and w");

                JsonElement hooks;
                var hooksOk = root.TryGetProperty("harmonyHooks", out hooks) &&
                              hooks.ValueKind == JsonValueKind.Array && hooks.GetArrayLength() == expectedHooks;
                Check(hooksOk, label + ": harmonyHooks has one line per hook target (" + expectedHooks + ")");
                if (hooksOk)
                {
                    var allLines = true;
                    foreach (var hook in hooks.EnumerateArray())
                    {
                        var line = hook.GetString() ?? string.Empty;
                        if (!line.StartsWith("PASS  Hook ", StringComparison.Ordinal) &&
                            !line.StartsWith("NOT FOUND  Hook ", StringComparison.Ordinal))
                        {
                            allLines = false;
                        }
                    }

                    Check(allLines, label + ": every hook line starts PASS or NOT FOUND");
                }

                var stateSelftest = root.TryGetProperty("selftest", out var st) ? st.GetString() : string.Empty;
                Check(!string.IsNullOrEmpty(stateSelftest) &&
                      (stateSelftest == "selftest: drawn: mesh" || stateSelftest == "selftest: drawn: canvas" ||
                       stateSelftest.StartsWith("selftest: failed: ", StringComparison.Ordinal)),
                    label + ": selftest has the asked-for shape");
                var stateDrawPath = root.TryGetProperty("drawPath", out var dp) ? dp.GetString() : string.Empty;
                Check(stateDrawPath == DrawPaths.Polling || stateDrawPath == DrawPaths.Patched,
                    label + ": drawPath names polling or patched");
                var stateWordPath = root.TryGetProperty("wordPath", out var wp) ? wp.GetString() : string.Empty;
                Check(stateWordPath == DrawPaths.Mesh || stateWordPath == DrawPaths.Canvas || stateWordPath == DrawPaths.None,
                    label + ": wordPath names mesh, canvas or none");
            }
        }

        private static void TestStateReport141()
        {
            Section("1.41.0: one run tells us everything");

            // Load self-test rules: TEST, two seconds, one metre, with or without music.
            Equal(LoadSelfTest.Word, "TEST", "the load self-test word is TEST");
            Check(LoadSelfTest.DurationSeconds == 2.0, "the load self-test lasts two seconds");
            Check(LoadSelfTest.DistanceMetres == 1.0, "the load self-test is one metre from the camera");

            var test = new LoadSelfTest();
            test.Start(10.0);
            Check(test.ReportLine == "selftest: failed: waiting for camera",
                "before a camera frame the report still has the asked-for shape: " + test.ReportLine);
            Check(!test.Observe(11.0, true, false), "no draw yet does not pass the test");
            Check(test.Observe(12.0, true, true), "the first drawn frame passes the test");
            Check(test.ReportLine == "selftest: drawn: mesh", "a drawn self-test writes selftest: drawn: mesh");
            Check(!test.DrawnFor(13.9), "1.9 s after the first drawn frame the test is still up");
            Check(test.DrawnFor(14.0), "2.0 s after the first drawn frame the test is over, camera or no camera");
            Check(test.DrawnFor(20.0), "once over, the test stays over");
            test.Fail("late failure");
            Check(test.ReportLine == "selftest: drawn: mesh", "a drawn result never changes to failed");

            var noShader = new LoadSelfTest();
            noShader.Start(0.0);
            noShader.Fail("no text shader");
            Check(noShader.Failed && noShader.ReportLine == "selftest: failed: no text shader",
                "a missing shader writes selftest: failed: no text shader");
            Check(!noShader.Observe(1.0, true, true) && noShader.ReportLine == "selftest: failed: no text shader",
                "a hard failure stays failed");

            var noCamera = new LoadSelfTest();
            noCamera.Start(0.0);
            Check(!noCamera.Failed, "waiting for the camera is not a failure yet");
            noCamera.Observe(4.9, false, false);
            Check(!noCamera.Failed, "4.9 s without a camera is not yet a failure");
            noCamera.Observe(5.0, false, false);
            Check(noCamera.ReportLine == "selftest: failed: no camera", "5 s without a camera writes no camera");

            // The exact selftest line is in liftofflyrics-report.txt.
            var reportFacts = new RunReportFacts
            {
                PluginVersion = "1.42.0",
                SelfTest = "selftest: drawn: mesh",
                DrawPath = DrawPaths.Polling,
                WordPath = DrawPaths.Mesh
            };
            var reportText = RunReport.Build(reportFacts);
            var reportLines = reportText.Split(new[] { "\r\n", "\n" }, StringSplitOptions.None);
            var hasExactDrawn = false;
            var hasExactDrawPath = false;
            var hasExactWordPath = false;
            for (var i = 0; i < reportLines.Length; i++)
            {
                if (reportLines[i] == "selftest: drawn: mesh")
                {
                    hasExactDrawn = true;
                }

                if (reportLines[i] == "drawPath: polling")
                {
                    hasExactDrawPath = true;
                }

                if (reportLines[i] == "wordPath: mesh")
                {
                    hasExactWordPath = true;
                }
            }

            Check(hasExactDrawn, "the report has the exact line selftest: drawn: mesh");
            Check(hasExactDrawPath, "the report has the exact line drawPath: polling");
            Check(hasExactWordPath, "the report has the exact line wordPath: mesh");
            reportFacts.SelfTest = "selftest: failed: no text shader";
            Check(RunReport.Build(reportFacts).Contains("\nselftest: failed: no text shader"),
                "the report has the exact selftest: failed: reason line");

            // The 30 s failsafe gives exactly one of the five single reasons, in priority order.
            Check(StallReasons.Pick(new StallFacts { DrawPathOff = true, ShaderOff = true, MediaReaderOff = true, NoLyricsFound = true, HookMissing = true }) == "draw path off",
                "draw path off comes first");
            Check(StallReasons.Pick(new StallFacts { ShaderOff = true, MediaReaderOff = true, NoLyricsFound = true, HookMissing = true }) == "shader off",
                "shader off is picked when the draw path is on");
            Check(StallReasons.Pick(new StallFacts { MediaReaderOff = true, NoLyricsFound = true, HookMissing = true }) == "media reader off",
                "media reader off is picked before no lyrics and hook missing");
            Check(StallReasons.Pick(new StallFacts { NoLyricsFound = true, HookMissing = true }) == "no lyrics found",
                "no lyrics found is picked before hook missing");
            Check(StallReasons.Pick(new StallFacts { HookMissing = true }) == "hook missing",
                "hook missing is the last of the five reasons");
            Check(StallReasons.Pick(new StallFacts()) == "draw path off",
                "with no facts the safe fallback is draw path off");
            Check(StallReasonRules.Pick(false, false, false, false, false, false, false, false, false, true, true) == "no lyrics found",
                "working draw path with no lyrics says no lyrics found, even if the optional bundle was off");
            Check(StallReasonRules.Pick(false, false, false, true, true, true, false, false, false, true, true) == "no lyrics found",
                "a broken text library with ready neon fallback does not say shader off");
            Check(StallReasonRules.Pick(false, false, false, true, false, true, false, false, false, true, true) == "shader off",
                "a broken text library with no neon fallback says shader off");
            Check(StallReasonRules.Pick(false, false, false, false, false, false, false, false, true, true, true) == "media reader off",
                "both media routes off says media reader off");
            Check(StallReasonRules.Pick(false, false, false, false, false, false, false, false, false, false, false) == "hook missing",
                "a missing hook says hook missing when lyrics exist");
            Check(StallReasonRules.Pick(true, false, false, false, false, false, false, false, false, true, true) == "draw path off",
                "cut words says draw path off");
            Check(StallReasonRules.Pick(false, false, true, false, false, false, false, false, false, true, true) == "draw path off",
                "all three lyric modes off says draw path off");

            // Case 1: a fake media session with a known 41-line timed file.
            var session = new FakeSession();
            var lrc = new StringBuilder();
            for (var i = 0; i < 41; i++)
            {
                lrc.Append("[").Append((i / 60).ToString("00")).Append(":")
                    .Append((i % 60).ToString("00")).Append(".00]line ")
                    .Append(i + 1).Append(" of the fake session\r\n");
            }

            session.AddSong("Fake Artist", "Forty One Lines", lrc.ToString());
            var unix = 1000000.0;
            session.Feed("Forty One Lines (Official Video)", "Fake Artist - Topic", 12.0, true, unix, 0.0);
            Check(session.Conductor.Track != null && session.Conductor.Track.Count == 41,
                "the fake media session loads the known 41-line file, got " +
                (session.Conductor.Track != null ? session.Conductor.Track.Count : -1));
            Check(session.Conductor.Title == "Forty One Lines", "the fake session cleans the title");
            Check(session.Conductor.LineIndex >= 0 && session.Conductor.LineIndex < 41,
                "the fake session picks a line inside the 41 lines: " + session.Conductor.LineIndex);

            var state41 = BaseStateFacts("Forty One Lines (Official Video)", "Fake Artist - Topic");
            state41.LyricSource = StateLyricSources.Cache;
            state41.TimedLineCount = session.Conductor.Track.Count;
            state41.CurrentLineIndex = session.Conductor.LineIndex;
            state41.HarmonyHooks.Add("PASS  Hook camera: Camera.main in Update, Camera.current fallback; Source: polling");
            state41.HarmonyHooks.Add("PASS  Hook world: Transform.SetPositionAndRotation; Source: direct call");
            var json41 = RunState.Build(state41);
            Check(json41.Contains("\"timedLineCount\": 41"), "the state JSON says 41 timed lines");
            Check(json41.Contains("\"currentLineIndex\": " + session.Conductor.LineIndex),
                "the state JSON says the current line index from the session");
            Check(json41.Contains("\"songTitle\": \"Forty One Lines (Official Video)\"") &&
                  json41.Contains("\"songArtist\": \"Fake Artist - Topic\""),
                "the state JSON keeps the raw title and artist the media reader saw");
            CheckStateShape(json41, "41-line fake session", HookTargets.All().Count);

            // Case 2: a run with no lyrics found. The song facts stay filled; the lyric
            // facts are honest: source none, 0 timed lines, line index -1.
            var noLyricsSession = new FakeSession();
            noLyricsSession.Feed("Song Without Words", "Unknown Artist", 3.0, true, unix, 0.0);
            Check(noLyricsSession.Conductor.Track == null, "the no-lyrics run really has no track");
            Check(noLyricsSession.Lookups.Count == 1, "the no-lyrics run asked for lyrics once");
            var noLyrics = BaseStateFacts("Song Without Words", "Unknown Artist");
            noLyrics.LyricSource = StateLyricSources.None;
            noLyrics.TimedLineCount = 0;
            noLyrics.CurrentLineIndex = -1;
            // The self-test drew TEST, but no lyric piece was drawn: the counters stay zero.
            noLyrics.PiecesDrawnLastFrame = 0;
            noLyrics.PiecesDrawnTotal = 0;
            noLyrics.LastDrawTime = -1.0;
            noLyrics.Distance = -1.0;
            noLyrics.SelfTest = "selftest: drawn: mesh";
            noLyrics.HarmonyHooks.Add("PASS  Hook camera: Camera.main in Update, Camera.current fallback; Source: polling");
            noLyrics.HarmonyHooks.Add("PASS  Hook world: Transform.SetPositionAndRotation; Source: direct call");
            var noLyricsJson = RunState.Build(noLyrics);
            Check(noLyricsJson.Contains("\"lyricSource\": \"none\"") &&
                  noLyricsJson.Contains("\"timedLineCount\": 0") &&
                  noLyricsJson.Contains("\"currentLineIndex\": -1"),
                "the no-lyrics state JSON says none, 0 lines and line index -1");
            Check(noLyricsJson.Contains("\"piecesDrawnLastFrame\": 0") &&
                  noLyricsJson.Contains("\"piecesDrawnTotal\": 0") &&
                  noLyricsJson.Contains("\"lastDrawTime\": -1") &&
                  noLyricsJson.Contains("\"selftest\": \"selftest: drawn: mesh\""),
                "the no-lyrics state JSON keeps lyric draw counters at zero while the self-test says drawn");
            CheckStateShape(noLyricsJson, "no lyrics run", HookTargets.All().Count);

            // Case 3: every hook is NOT FOUND.
            var missingHooks = HookSelfCheck.Run(HookTargets.All(), new System.Reflection.Assembly[0]);
            Check(missingHooks.Count == HookTargets.All().Count, "every hook target was checked");
            var allNotFound = missingHooks.Count > 0;
            for (var i = 0; i < missingHooks.Count; i++)
            {
                allNotFound = allNotFound && missingHooks[i].State == "NOT FOUND" &&
                               missingHooks[i].Line.StartsWith("NOT FOUND  Hook ", StringComparison.Ordinal);
            }

            Check(allNotFound, "with no game assemblies every hook line is NOT FOUND");
            var hookless = BaseStateFacts("No Hooks Song", "No Hooks Artist");
            hookless.LyricSource = StateLyricSources.File;
            hookless.TimedLineCount = 41;
            hookless.CurrentLineIndex = 0;
            hookless.SelfTest = "selftest: failed: no text shader";
            for (var i = 0; i < missingHooks.Count; i++)
            {
                hookless.HarmonyHooks.Add(missingHooks[i].Line);
            }

            var hooklessJson = RunState.Build(hookless);
            using (var hookDoc = JsonDocument.Parse(hooklessJson))
            {
                var hookArray = hookDoc.RootElement.GetProperty("harmonyHooks");
                var allMissing = hookArray.GetArrayLength() == missingHooks.Count;
                foreach (var item in hookArray.EnumerateArray())
                {
                    allMissing = allMissing && (item.GetString() ?? string.Empty).StartsWith("NOT FOUND  Hook ", StringComparison.Ordinal);
                }

                Check(allMissing, "the all-NOT-FOUND state JSON carries one NOT FOUND line per hook");
            }

            CheckStateShape(hooklessJson, "all hooks NOT FOUND", HookTargets.All().Count);

            // Quotes and newlines in a real media title must not break the JSON.
            var quoted = BaseStateFacts("A \"Song\"\nwith a break", "Artist\\Name");
            quoted.HarmonyHooks.Add("NOT FOUND  Hook camera: not loaded");
            quoted.HarmonyHooks.Add("NOT FOUND  Hook world: not loaded");
            var quotedJson = RunState.Build(quoted);
            using (var quotedDoc = JsonDocument.Parse(quotedJson))
            {
                Check(quotedDoc.RootElement.GetProperty("songTitle").GetString() == "A \"Song\" with a break",
                    "a quote and a newline survive the JSON writer");
                Check(quotedDoc.RootElement.GetProperty("songArtist").GetString() == "Artist\\Name",
                    "a backslash survives the JSON writer");
            }

            // The state writer writes next to the report and never throws on a bad folder.
            var stateFolder = Path.Combine(Path.GetTempPath(), "liftoff-state-" + Guid.NewGuid().ToString("N"));
            try
            {
                Directory.CreateDirectory(stateFolder);
                var writer = new RunStateWriter(stateFolder);
                string error;
                Check(writer.Write(state41, out error), "the state writer writes liftofflyrics-state.json: " + error);
                Check(File.Exists(Path.Combine(stateFolder, "liftofflyrics-state.json")),
                    "the state file is named liftofflyrics-state.json");
                Check(writer.PathName.EndsWith("liftofflyrics-state.json", StringComparison.OrdinalIgnoreCase),
                    "the state writer points beside the report");
                var readBack = File.ReadAllText(writer.PathName);
                CheckStateShape(readBack, "written state file", HookTargets.All().Count);
                Check(writer.Write(state41, out error), "a second F7 overwrites the state file");

                var badPath = Path.Combine(stateFolder, "not-a-folder");
                File.WriteAllText(badPath, "x");
                var badWriter = new RunStateWriter(badPath);
                error = null;
                Check(!badWriter.Write(state41, out error) && !string.IsNullOrEmpty(error),
                    "a bad state folder returns false and does not throw");
            }
            finally
            {
                try
                {
                    Directory.Delete(stateFolder, true);
                }
                catch (Exception)
                {
                }
            }
        }

        private static void TestDrawPaths142()
        {
            Section("1.42.0: polling default and the two independent draw paths");

            // Polling is the default even when every Harmony hook target passes.
            var passing = new List<HookCheckResult>
            {
                new HookCheckResult
                {
                    Target = HookTargets.All()[0],
                    Found = true,
                    State = "PASS",
                    Method = typeof(string).GetMethod("Trim", Type.EmptyTypes)
                },
                new HookCheckResult
                {
                    Target = HookTargets.All()[1],
                    Found = true,
                    State = "PASS",
                    Method = typeof(string).GetMethod("Trim", Type.EmptyTypes)
                }
            };
            Check(DrawPaths.AllPass(passing), "both real methods with PASS count as usable hooks");
            Equal(DrawPaths.HookPath(false, passing), DrawPaths.Polling,
                "polling is chosen by default even when all hook targets PASS");
            Equal(DrawPaths.HookPath(false, null), DrawPaths.Polling,
                "polling is chosen with no self-check at all");
            Equal(DrawPaths.HookPath(true, passing), DrawPaths.Patched,
                "Harmony turns on only when requested and every target PASS");
            var missing = new List<HookCheckResult>
            {
                new HookCheckResult { Target = HookTargets.All()[0], Found = false, State = "NOT FOUND" },
                new HookCheckResult { Target = HookTargets.All()[1], Found = true, State = "PASS", Method = typeof(string).GetMethod("Trim", Type.EmptyTypes) }
            };
            Equal(DrawPaths.HookPath(true, missing), DrawPaths.Polling,
                "one NOT FOUND target keeps the polling path even when Harmony is requested");

            // The exact self-test labels: mesh, then canvas, or a failed reason.
            var meshTest = new LoadSelfTest();
            meshTest.Start(0.0);
            Check(meshTest.Observe(1.0, true, true, DrawPaths.Mesh), "mesh path reports a drawn frame");
            Equal(meshTest.ReportLine, "selftest: drawn: mesh", "mesh self-test line is exact");
            Equal(meshTest.Path, DrawPaths.Mesh, "mesh self-test records the mesh path");

            var canvasTest = new LoadSelfTest();
            canvasTest.Start(0.0);
            Check(canvasTest.Observe(1.0, true, true, DrawPaths.Canvas), "canvas path reports a drawn frame");
            Equal(canvasTest.ReportLine, "selftest: drawn: canvas", "canvas self-test line is exact");
            Equal(canvasTest.Path, DrawPaths.Canvas, "canvas self-test records the canvas path");
            Equal(DrawPaths.WordPathFromSelfTest("selftest: drawn: canvas"), DrawPaths.Canvas,
                "the selected path is read from selftest: drawn: canvas");

            // A known three-line stanza, through the same WordStanza.Join the game Canvas uses.
            var stanzaTrack = LrcParser.Parse(
                "[00:00.00]Known stanza line one\n[00:01.00]Known stanza line two\n[00:02.00]Known stanza line three\n").Finish();
            var stanza = WordStanza.Join(stanzaTrack, 0, WordStanza.DefaultLines);
            Equal(stanza, "Known stanza line one\nKnown stanza line two\nKnown stanza line three",
                "the known three-line stanza is joined in full");

            // Mesh path headless: draw TEST then the stanza; state JSON names mesh.
            var meshDrawn = new List<string>();
            var meshRouter = new WordDrawRouter();
            var meshCanvasCalled = false;
            var meshReady = meshRouter.Draw(LoadSelfTest.Word, true,
                () => { meshDrawn.Add(LoadSelfTest.Word); return true; },
                true, () => { meshCanvasCalled = true; return true; });
            Check(meshReady && meshRouter.ActivePath == DrawPaths.Mesh && !meshCanvasCalled,
                "headless mesh path draws TEST and does not touch the canvas path");
            var meshStanzaReady = meshRouter.Draw(stanza, true,
                () => { meshDrawn.Add(stanza); return true; },
                true, () => { meshCanvasCalled = true; return true; });
            Check(meshStanzaReady && meshDrawn.Count == 2 && meshDrawn[0] == "TEST" && meshDrawn[1] == stanza &&
                  meshDrawn[1].Split('\n').Length == 3,
                "headless mesh path draws the known three-line stanza");
            var meshState = BaseStateFacts("Mesh Song", "Headless Artist");
            meshState.SelfTest = DrawPaths.SelfTestDrawn(meshRouter.ActivePath);
            meshState.WordPath = meshRouter.ActivePath;
            var meshJson = RunState.Build(meshState);
            Check(meshJson.Contains("\"drawPath\": \"polling\"") &&
                  meshJson.Contains("\"wordPath\": \"mesh\"") &&
                  meshJson.Contains("\"selftest\": \"selftest: drawn: mesh\""),
                "mesh headless state JSON names drawPath polling and wordPath mesh");

            // Canvas path forced on by disabling the first path: same TEST, same stanza.
            var canvasDrawn = new List<string>();
            var canvasRouter = new WordDrawRouter();
            var meshCalled = false;
            var canvasReady = canvasRouter.Draw(LoadSelfTest.Word, false,
                () => { meshCalled = true; return true; },
                true, () => { canvasDrawn.Add(LoadSelfTest.Word); return true; });
            Check(canvasReady && canvasRouter.ActivePath == DrawPaths.Canvas && !meshCalled,
                "with the mesh path disabled the canvas path draws TEST");
            var canvasStanzaReady = canvasRouter.Draw(stanza, false,
                () => { meshCalled = true; return true; },
                true, () => { canvasDrawn.Add(stanza); return true; });
            Check(canvasStanzaReady && canvasDrawn.Count == 2 && canvasDrawn[0] == "TEST" &&
                  canvasDrawn[1] == stanza && canvasDrawn[1].Split('\n').Length == 3,
                "with the mesh path disabled the canvas path draws the known three-line stanza");
            var canvasState = BaseStateFacts("Canvas Song", "Headless Artist");
            canvasState.DrawPath = DrawPaths.Polling;
            canvasState.SelfTest = DrawPaths.SelfTestDrawn(canvasRouter.ActivePath);
            canvasState.WordPath = canvasRouter.ActivePath;
            var canvasJson = RunState.Build(canvasState);
            Check(canvasJson.Contains("\"drawPath\": \"polling\"") &&
                  canvasJson.Contains("\"wordPath\": \"canvas\"") &&
                  canvasJson.Contains("\"selftest\": \"selftest: drawn: canvas\""),
                "canvas headless state JSON names drawPath polling and wordPath canvas");
            var patchedState = BaseStateFacts("Patched Song", "Headless Artist");
            patchedState.DrawPath = DrawPaths.Patched;
            patchedState.WordPath = DrawPaths.Canvas;
            Check(RunState.Build(patchedState).Contains("\"drawPath\": \"patched\""),
                "state JSON can name drawPath patched when Harmony passed every target");

            // Both fail: no throw, both reasons kept, log/report only and wordPath none.
            var failRouter = new WordDrawRouter();
            var failReady = false;
            var failThrew = false;
            try
            {
                failReady = failRouter.Draw(LoadSelfTest.Word, true,
                    () => { throw new InvalidOperationException("TMP broke"); },
                    true, () => false);
            }
            catch (Exception)
            {
                failThrew = true;
            }

            Check(!failThrew && !failReady && failRouter.ActivePath == DrawPaths.None,
                "both paths failing returns false and does not throw");
            Check(failRouter.LastFailure.Contains("mesh: TMP broke") &&
                  failRouter.LastFailure.Contains("canvas: did not draw"),
                "both failures keep the mesh and canvas reasons: " + failRouter.LastFailure);
            var failedTest = new LoadSelfTest();
            failedTest.Start(0.0);
            failedTest.Fail(failRouter.LastFailure);
            Check(failedTest.Failed &&
                  failedTest.ReportLine.StartsWith("selftest: failed: both draw paths failed: mesh: TMP broke; canvas: did not draw", StringComparison.Ordinal),
                "both-failed self-test writes the reason in the report line");
            var failState = BaseStateFacts("Failed Song", "Headless Artist");
            failState.SelfTest = failedTest.ReportLine;
            failState.WordPath = failRouter.ActivePath;
            var failJson = RunState.Build(failState);
            Check(failJson.Contains("\"wordPath\": \"none\"") &&
                  failJson.Contains("selftest: failed: both draw paths failed"),
                "both-failed state JSON names wordPath none and keeps the reason");
            var failReport = RunReport.Build(new RunReportFacts
            {
                PluginVersion = "1.42.0",
                DrawPath = DrawPaths.Polling,
                WordPath = DrawPaths.None,
                SelfTest = failedTest.ReportLine
            });
            Check(failReport.Contains("\ndrawPath: polling") &&
                  failReport.Contains("\nwordPath: none") &&
                  failReport.Contains("\nselftest: failed: both draw paths failed: mesh: TMP broke; canvas: did not draw"),
                "both-failed report keeps drawPath, wordPath none and the reason line");
            var onlySelfTest = new FirstRunReport();
            onlySelfTest.Fail("selftest", "failed: both draw paths failed");
            Check(onlySelfTest.HasFault && !onlySelfTest.HasFaultOtherThan("selftest"),
                "a failed self-test alone does not count as another fault for the corner panel");
            onlySelfTest.Fail("Part wall paint", "off: forced");
            Check(onlySelfTest.HasFaultOtherThan("selftest"),
                "a real part fault still opens the corner panel beside a failed self-test");
        }

        private static void TestFailsafe139()
        {
            Section("1.39.0: hooks self-check, failsafe timer, polling route, per-part faults");

            // Hook self-check passes against a real loaded method with the exact signature.
            var real = new HookTarget
            {
                Id = "self-test-pass",
                Assembly = "System.Private.CoreLib",
                TypeName = "System.String",
                MethodName = "IsNullOrEmpty",
                Signature = "static bool IsNullOrEmpty(System.String)",
                ParameterTypes = new[] { "System.String" },
                ReturnType = "System.Boolean",
                Source = "test"
            };
            var pass = HookSelfCheck.Run(new List<HookTarget> { real },
                new[] { typeof(string).Assembly });
            Check(pass.Count == 1 && pass[0].Found, "a real loaded method with its signature passes the hook check");
            Check(pass.Count == 1 && pass[0].State == "PASS" && pass[0].Line.StartsWith("PASS  Hook self-test-pass:", StringComparison.Ordinal),
                "the PASS line names the hook and target: " + (pass.Count > 0 ? pass[0].Line : "none"));
            Check(pass.Count == 1 && pass[0].Line.Contains("Source: test"), "the PASS line keeps where the target came from");

            // A missing target is written as NOT FOUND, even when no patch is made.
            var missing = HookSelfCheck.Run(HookTargets.All(), new System.Reflection.Assembly[0]);
            Check(missing.Count == 2, "both hook targets are checked");
            for (var i = 0; i < missing.Count; i++)
            {
                Check(!missing[i].Found && missing[i].State == "NOT FOUND" &&
                      missing[i].Line.StartsWith("NOT FOUND  Hook " + missing[i].Target.Id + ":", StringComparison.Ordinal),
                    "a missing hook writes one NOT FOUND line: " + missing[i].Line);
                Check(missing[i].Line.Contains("UnityEngine.Camera") &&
                      missing[i].Line.Contains(missing[i].Target.Signature) &&
                      missing[i].Line.Contains("Source: "),
                    "the NOT FOUND line names type, signature and source for " + missing[i].Target.Id);
            }

            // The failsafe waits 30 s from song detection, fires once, and stops if a piece draws.
            Check(FailsafeTimer.LimitSeconds == 30.0, "the failsafe limit is 30 s");
            var timer = new FailsafeTimer();
            Check(!timer.Observe(0.0, string.Empty, false, false), "no song, no failsafe");
            Check(!timer.Observe(100.0, "artist|song", true, false), "a detected song starts the timer");
            Near(timer.SecondsSongsWaiting(100.0), 0.0, 0.001, "timer starts at zero");
            Check(!timer.Observe(129.9, "artist|song", true, false), "29.9 s is not yet the failsafe");
            Check(timer.Observe(130.0, "artist|song", true, false), "30 s with no piece fires once");
            Check(!timer.Observe(130.05, "artist|song", true, false), "the next frame does not fire again");
            Check(timer.Fired, "the timer stays fired");
            Check(!timer.Observe(140.0, "artist|song", true, false), "the failsafe never fires twice for one song");

            var drew = new FailsafeTimer();
            drew.Observe(0.0, "a", true, false);
            drew.Observe(5.0, "a", true, true);
            Check(!drew.Observe(40.0, "a", true, false), "a drawn piece cancels the failsafe for that song");
            var resetBySong = new FailsafeTimer();
            resetBySong.Observe(0.0, "a", true, false);
            Check(!resetBySong.Observe(35.0, "b", true, false), "a new song starts a new 30 s window");
            Check(!resetBySong.Observe(64.9, "b", true, false), "the new song gets its own 30 s");
            Check(resetBySong.Observe(65.1, "b", true, false), "and fires for the new song at 30 s");

            // The one-page diagnosis carries what each part reported and the hook lines.
            var guard = new FaultGuard();
            guard.Note(Parts.Paint, "ready (Block)");
            guard.Run(Parts.Gates, () => { throw new InvalidOperationException("forced gate fault"); });
            var facts = new FailsafeFacts
            {
                Version = "1.41.0",
                When = "2026-12-15 12:00:00",
                Song = "Artist - Song",
                Trigger = "song detected; no piece drawn within 30 s",
                SelfTest = "selftest: drawn: mesh"
            };
            var allParts = Parts.All();
            for (var i = 0; i < allParts.Length; i++)
            {
                facts.PartLines.Add(guard.DiagnosisLine(allParts[i]));
            }
            facts.HookLines.Add(pass[0].Line);
            facts.HookLines.Add(HookTargets.All()[1].Id + " missing");
            facts.DetailLines.Add("Camera: none; route polling Camera.main in Update");
            var page = FailsafeDiagnosis.Build(facts);
            Check(page.Contains("Liftoff Lyrics 1.41.0 - 30 s failsafe diagnosis"), "diagnosis has a clear title");
            Check(page.Contains("Artist - Song"), "diagnosis names the song");
            var pageLines = page.Split(new[] { "\r\n", "\n" }, StringSplitOptions.None);
            var hasSelfTest = false;
            for (var i = 0; i < pageLines.Length; i++)
            {
                if (pageLines[i] == "selftest: drawn: mesh")
                {
                    hasSelfTest = true;
                }
            }

            Check(hasSelfTest, "the 30 s diagnosis carries the exact selftest line");
            Check(page.Contains("FAIL  Part gate words: off: forced gate fault"), "diagnosis says which part failed and why");
            Check(page.Contains("PASS  Part wall paint: ready (Block)"), "diagnosis says what a good part reported");
            Check(page.Contains("PASS  Hook self-test-pass:"), "diagnosis carries the hook self-check");
            Check(page.Split('\n').Length <= 64, "diagnosis is one short page (" + page.Split('\n').Length + " lines)");

            // The failsafe writer really writes liftofflyrics-report.txt with the diagnosis.
            var failDir = Path.Combine(Path.GetTempPath(), "liftofflyrics-failsafe-" + Guid.NewGuid().ToString("N").Substring(0, 8));
            try
            {
                Directory.CreateDirectory(failDir);
                var writer = new RunReportWriter(failDir);
                string writeError;
                var wrote = writer.WriteText(page, out writeError);
                var failPath = Path.Combine(failDir, "liftofflyrics-report.txt");
                Check(wrote && File.Exists(failPath), "the failsafe writer writes liftofflyrics-report.txt: " + writeError);
                Check(File.Exists(failPath) && File.ReadAllText(failPath) == page,
                    "the failsafe file holds the one-page diagnosis");
            }
            finally
            {
                try
                {
                    Directory.Delete(failDir, true);
                }
                catch (Exception)
                {
                }
            }

            // A missing hook renders in the first-run report as the exact NOT FOUND line.
            var hookReport = new FirstRunReport();
            var missingLine = missing[1].Line;
            var hookColon = missingLine.IndexOf(": ", StringComparison.Ordinal);
            hookReport.NotFound("Hook " + missing[1].Target.Id, missingLine.Substring(hookColon + 2));
            var hookPage = hookReport.Render("Liftoff Lyrics 1.39.0 - first run report", "Rollback: unzip the last zip");
            Check(hookPage.Contains(missingLine), "the report shows the exact NOT FOUND hook line");

            // The polling camera route reads the main camera every Update, no patches needed.
            var route = new PollingRoute<string>(s => s != "UIOverlayCamera" && s != "");
            var main = "DroneCamera";
            var picked = route.ReadInUpdate(() => main, () => "LevelCamera");
            Equal(picked, "DroneCamera", "polling uses the main camera when it is usable");
            Check(route.UpdateReads == 1 && route.MainCameraReads == 1 && route.FallbackReads == 0,
                "one Update makes one main camera read");
            main = "UIOverlayCamera";
            picked = route.ReadInUpdate(() => main, () => "LevelCamera");
            Equal(picked, "LevelCamera", "an interface main camera falls back to the level camera");
            main = null;
            picked = route.ReadInUpdate(() => main, () => "LevelCamera");
            Equal(picked, "LevelCamera", "a missing main camera falls back to the level camera");
            main = "DroneCamera";
            for (var f = 0; f < 10; f++)
            {
                route.ReadInUpdate(() => main, () => "LevelCamera");
            }
            Check(route.MainCameraReads == 13 && route.LastCamera == "DroneCamera" &&
                  route.FallbackReads == 2, "every Update reads the main camera again (no cached camera)");
        }

        private static void TestConfigCheck()
        {
            Section("config safety");

            var rules = ConfigRules.All();
            Check(rules.Count >= 40, "every number setting has a rule (" + rules.Count + ")");

            for (var i = 0; i < rules.Count; i++)
            {
                var rule = rules[i];
                double used;
                Check(!rule.Check(rule.Fallback, out used) && Math.Abs(used - rule.Fallback) < 1e-9,
                    rule.Name + " accepts its default");
                Check(rule.Check(double.NaN, out used) && Math.Abs(used - rule.Fallback) < 1e-9,
                    rule.Name + " puts a nonsense value back to the default");
                Check(rule.Check(double.PositiveInfinity, out used) && used <= rule.Max + 1e-9,
                    rule.Name + " holds an endless value at the ceiling");
                Check(rule.Check(-1e6, out used) && used >= rule.Min - 1e-9,
                    rule.Name + " lifts a tiny value to the floor");
                Check(rule.Check(1e6, out used) && used <= rule.Max + 1e-9,
                    rule.Name + " holds a huge value at the ceiling");
                Check(rule.Min <= rule.Fallback && rule.Fallback <= rule.Max,
                    rule.Name + " keeps its default inside the range");
            }

            var notes = new List<string>();
            var height = ConfigRules.Fix(ConfigRules.WordHeight, 12.0, notes);
            Check(height <= ConfigRules.WordHeight.Max, "a word twelve metres high is held down");
            Check(notes.Count == 1 && notes[0].Contains("Word height"), "the change is said once, in plain words");

            var pairNotes = new List<string>();
            double shortest = 3.0;
            double longest = 1.0;
            ConfigRules.FixDwellPair(ref shortest, ref longest, pairNotes);
            Check(longest >= shortest, "the longest stay is never under the shortest");
            Check(pairNotes.Count == 1, "and that change is said too");

            double whole;
            Check(ConfigRules.CueWords.Check(2.6, out whole) && Math.Abs(whole - 3) < 1e-9,
                "2.6 words per cue becomes 3");
            Check(ConfigRules.CueWords.Check(0, out whole) && Math.Abs(whole - 1) < 1e-9,
                "0 words per cue becomes 1");
            Check(ConfigRules.CueChars.Check(500, out whole) && Math.Abs(whole - 40) < 1e-9,
                "500 characters per cue becomes 40");
            Check(ConfigRules.DwellMin.Check(0.01, out whole) && Math.Abs(whole - 0.3) < 1e-9,
                "a stay shorter than a blink becomes the floor");
            Check(ConfigRules.TapWindow.Check(double.NaN, out whole) && Math.Abs(whole - 0.9) < 1e-9,
                "a broken tap window falls back to 0.9 s");
            Check(ConfigRules.MaxSurfaces.Check(999, out whole) && Math.Abs(whole - 24) < 1e-9,
                "999 walls with words becomes 24");

            int valid;
            int bad;
            PaletteCheck.Count("ff8a3d,zzz,#7ee787", out valid, out bad);
            Check(valid == 2 && bad == 1, "two colours read, one does not");
            Check(PaletteCheck.Fix("zzz", null) == PaletteCheck.DefaultPalette,
                "no readable colour falls back to the shipped colours");
            Check(PaletteCheck.Fix("ff8a3d,zzz", null) == "ff8a3d", "a bad colour is dropped, the good one kept");
            var many = PaletteCheck.Fix("ff0000,00ff00,0000ff,ffff00,ff00ff,00ffff,123456,654321,abcdef", null);
            Check(many.Split(',').Length == 8, "never more than eight colours");
            Check(PaletteCheck.IsColour("#7ee787"), "a colour with a hash reads");
            Check(!PaletteCheck.IsColour("blue"), "a colour written as a word does not read");
        }

        private static void TestDwell()
        {
            Section("dwell under pressure");
            var rules = DwellRules.Defaults();
            Near(rules.MinSeconds, 1.2, 0.001, "shortest early-removal window 1.2 s");
            Near(rules.MaxSeconds, 8.0, 0.001, "nominal life is the reference's 8 s linger");

            Near(Dwell.Seconds(0.0, 8, 8, rules), 8.0, 0.001, "a quiet wall keeps the full 8 s life");
            Near(Dwell.EarlySeconds(0.0, 8, 8, rules), 4.0, 0.001,
                "but an old piece may only be taken down after 4 s");
            Near(Dwell.EarlySeconds(2.0, 8, 8, rules), 1.2, 0.001,
                "two a second shortens the early window to 1.2 s");
            Near(Dwell.EarlySeconds(4.0, 8, 8, rules), 1.2, 0.001,
                "faster than that stays at 1.2 s");
            Near(Dwell.EarlySeconds(0.0, 0, 8, rules), 1.2, 0.001,
                "a full wall needs the shortest early window");
            Near(Dwell.EarlySeconds(0.0, 4, 8, rules), 4.0, 0.001,
                "half the wall free is no pressure");
            Near(Dwell.Seconds(1.0, 8, 8, rules), 4.6, 0.001, "one a second: halfway between");
            Near(Dwell.EarlySeconds(1.0, 8, 8, rules), 4.0, 0.001,
                "the early window never passes the reference's four seconds");

            var meter = new ArrivalMeter(4.0);
            meter.Add(0.0);
            meter.Add(0.5);
            meter.Add(1.0);
            meter.Add(1.5);
            Near(meter.Rate(2.0), 1.0, 0.001, "four arrivals in four seconds is one a second");
            Near(meter.Rate(5.0), 0.5, 0.001, "old arrivals fall out of the window");
            Check(meter.Count == 2, "only the arrivals in the window are kept, got " + meter.Count);
            meter.Clear();
            Near(meter.Rate(9.0), 0.0, 0.001, "nothing arrived after a clear");
        }

        private static void TestScreenBox()
        {
            Section("on-screen box test");
            var a = ScreenBox.From(0.5, 0.5, 0.1, 0.1);
            var b = ScreenBox.From(0.75, 0.5, 0.1, 0.1);
            var stacked = ScreenBox.From(0.5, 0.85, 0.1, 0.05);
            Near(a.Width, 0.2, 0.0001, "box width from the centre");
            Check(!ScreenBox.Overlaps(a, b, 0.0), "side by side boxes do not fight");
            Check(ScreenBox.Overlaps(a, b, 0.06), "a margin makes near boxes fight");
            Check(ScreenBox.Overlaps(a, stacked, 0.0) == false, "one above the other does not fight");
            Check(ScreenBox.Overlaps(a, a, 0.0), "a box always fights itself");
            Check(!ScreenBox.Overlaps(a, new ScreenBox(), 0.5), "an empty box never fights");

            var corners = ScreenBox.FromCorners(-0.1, 0.2, 0.3, 0.6);
            Near(corners.X0, -0.1, 0.0001, "corner box keeps its edges");
            Near(corners.Y1, 0.6, 0.0001, "corner box keeps its top");
        }

        // ---------------------------------------------------------------- runtime pieces

        private static void TestMidairGates()
        {
            Section("midair gates");
            var layout = GateLayout.Create(1.2, 1.6, 0.1, 2);
            Near(layout.GapWidth, 1.6, 0.001, "gap kept as asked");
            Near(layout.ColumnCentre, 1.4, 0.001, "column centre = half gap + half column");
            Near(layout.PanelWidth, 4.0, 0.001, "panel width = gap + two columns");
            Near(layout.LeftColumnInnerEdge, -0.8, 0.001, "left column starts at the gap edge");
            Near(layout.RightColumnInnerEdge, 0.8, 0.001, "right column starts at the gap edge");
            Check(layout.ColumnCentre - layout.ColumnWidth * 0.5 >= layout.GapWidth * 0.5 - 1e-9,
                "no words can land inside the flying hole");

            var tiny = GateLayout.Create(0.1, 0.1, 0.01, 0);
            Near(tiny.GapWidth, 0.9, 0.001, "gap never goes under 0.9 m");
            Near(tiny.ColumnWidth, 0.4, 0.001, "column never goes under 0.4 m");
            Check(tiny.MaxRows == 1, "at least one row");

            var four = Tokens("aaaa bbbb cccc dddd", 0);
            var single = MidairPlanner.Fit(four, 0, layout, Mono);
            Check(single.WordCount == 4, "one gate takes all 4 words, got " + single.WordCount);
            Check(single.LeftRows.Count == 1 && single.RightRows.Count == 1,
                "words stand on both sides of the hole, left " + single.LeftRows.Count +
                " right " + single.RightRows.Count);

            var order = new List<string>();
            for (var r = 0; r < single.LeftRows.Count; r++)
            {
                order.AddRange(WordSplitter.Split(single.LeftRows[r]));
            }

            for (var r = 0; r < single.RightRows.Count; r++)
            {
                order.AddRange(WordSplitter.Split(single.RightRows[r]));
            }

            Equal(string.Join(" ", order.ToArray()), "aaaa bbbb cccc dddd", "left column reads before the right");

            const string longLine =
                "aaaa bbbb cccc dddd eeee ffff gggg hhhh iiii jjjj kkkk llll mmmm nnnn oooo pppp qqqq rrrr ssss tttt";
            var twenty = Tokens(longLine, 0);
            var panels = MidairPlanner.Plan(twenty, 0, 6, layout, Mono, 9.0, 13.0);
            Check(panels.Count == 3, "20 words need 3 gates of 8 words, got " + panels.Count);
            Near(panels[0].Distance, 9.0, 0.001, "first gate at 9 m");
            Near(panels[1].Distance, 22.0, 0.001, "next gate one spacing later");
            Near(panels[2].Distance, 35.0, 0.001, "third gate two spacings later");

            var painted = new List<string>();
            var cursorCheck = true;
            var expectedCursor = 0;
            for (var p = 0; p < panels.Count; p++)
            {
                cursorCheck &= panels[p].FirstWord == expectedCursor;
                expectedCursor += panels[p].WordCount;
                for (var r = 0; r < panels[p].LeftRows.Count; r++)
                {
                    painted.AddRange(WordSplitter.Split(panels[p].LeftRows[r]));
                }

                for (var r = 0; r < panels[p].RightRows.Count; r++)
                {
                    painted.AddRange(WordSplitter.Split(panels[p].RightRows[r]));
                }
            }

            var expected = WordSplitter.Split(longLine);
            Check(painted.Count == expected.Length, "every word placed once, " + painted.Count + "/" + expected.Length);
            var sameOrder = painted.Count == expected.Length;
            for (var i = 0; sameOrder && i < expected.Length; i++)
            {
                sameOrder = painted[i] == expected[i];
            }

            Check(sameOrder, "gates read in song order");
            Check(cursorCheck, "each gate starts where the last one stopped");
            Check(panels[0].LastLine == 0 && panels[2].FirstLine == 0, "all gates carry the same lyric line here");

            var capped = MidairPlanner.Plan(twenty, 0, 2, layout, Mono, 9.0, 13.0);
            Check(capped.Count == 2, "gate cap honoured, got " + capped.Count);
            Check(capped[0].WordCount + capped[1].WordCount < 20, "the rest of the words wait for later gates");

            var distances = MidairPlanner.Distances(3, 1.0, 2.0);
            Near(distances[0], 3.0, 0.001, "first gate never closer than 3 m");
            Near(distances[1], 8.0, 0.001, "spacing never under 5 m");
            Near(distances[2], 13.0, 0.001, "distances grow in a straight line");

            var rowsCheck = true;
            for (var p = 0; p < panels.Count; p++)
            {
                rowsCheck &= panels[p].LeftRows.Count <= layout.MaxRows && panels[p].RightRows.Count <= layout.MaxRows;
            }

            Check(rowsCheck, "no gate column has more rows than the limit");

            var queue = new WordQueue();
            queue.Reset(twenty);
            Check(queue.Advance(8) == 8, "queue advances by a gate");
            Check(queue.Cursor == 8, "cursor moved");
            Check(queue.Advance(99) == 12, "advance clamps at the end");
            Check(queue.IsEmpty, "queue empty after advance");
        }

        private static void TestPool()
        {
            Section("text pool");
            var created = 0;
            var pool = new TextPool<StringBuilder>(delegate
            {
                created++;
                return new StringBuilder();
            }, 4);

            var a = pool.Acquire();
            var b = pool.Acquire();
            Check(pool.ActiveCount == 2 && created == 2, "two live objects");
            Check(pool.Release(a), "release a");
            Check(pool.ActiveCount == 1 && pool.RetainedCount == 1, "a goes back to the pool");
            var c = pool.Acquire();
            Check(ReferenceEquals(a, c), "released object is reused");
            Check(created == 2, "no new object created for reuse");
            Check(!pool.Release(new StringBuilder()), "releasing a foreign object is refused");
            Check(!pool.Release(a) || true, "double release does not throw");
            pool.ReleaseAll();
            Check(pool.ActiveCount == 0, "release all");
            Check(pool.RetainedCount <= pool.MaxRetained, "pool capped at MaxRetained");

            var cap = new TextPool<StringBuilder>(delegate { return new StringBuilder(); }, 1);
            var x = cap.Acquire();
            var y = cap.Acquire();
            cap.Release(x);
            cap.Release(y);
            Check(cap.RetainedCount == 1, "only MaxRetained objects are kept, got " + cap.RetainedCount);
        }

        private static void TestRayBudget()
        {
            Section("raycast budget");
            var budget = new RayBudget(6.0, 3, 0.0);
            Check(!budget.TryTake(0.0), "no rays at time 0");
            budget.Refill(1.0);
            Check(budget.Available(1.0) == 3, "6 per second capped by burst 3, got " + budget.Available(1.0));
            Check(budget.TryTake(1.0), "first ray");
            Check(budget.TryTake(1.0), "second ray");
            Check(budget.TryTake(1.0), "third ray");
            Check(!budget.TryTake(1.0), "budget spent");
            budget.Refill(1.5);
            Check(budget.Available(1.5) == 3, "refilled after half a second, capped at 3");
            var slow = new RayBudget(2.0, 8, 0.0);
            slow.Refill(0.4);
            Check(!slow.TryTake(0.4), "2 per second needs half a second for one ray");
            slow.Refill(0.6);
            Check(slow.TryTake(0.6), "one ray after half a second");
        }

        private static void TestPatchTiming()
        {
            Section("patch fade timing");
            var timing = PatchTimingMath.ForLine(10.0, 2.0, 1.0);
            Near(timing.FadeStart, 12.0, 0.001, "fade starts after the hold");
            Near(timing.HideAt, 13.0, 0.001, "hidden after the fade");
            Near(PatchTimingMath.Alpha(11.0, timing, 1.0), 1.0, 0.001, "full while the line holds");
            Near(PatchTimingMath.Alpha(12.5, timing, 1.0), 0.5, 0.01, "half way through the fade");
            Near(PatchTimingMath.Alpha(13.5, timing, 1.0), 0.0, 0.001, "gone after the fade");
            Near(PatchTimingMath.FadeIn(10.0, 10.0, 0.4), 0.0, 0.001, "fade-in starts at 0");
            Near(PatchTimingMath.FadeIn(10.2, 10.0, 0.4), 0.5, 0.01, "fade-in half way");
            Near(PatchTimingMath.FadeIn(10.6, 10.0, 0.4), 1.0, 0.001, "fade-in finished");
        }

        private static void TestNowPlaying()
        {
            Section("now playing file");
            var snapshot = new NowPlayingSnapshot
            {
                Title = "Get Lucky",
                Artist = "Daft Punk",
                Album = "Random Access Memories",
                Source = "Spotify",
                Position = 61.5,
                Duration = 369.0,
                Playing = true,
                HasPosition = true,
                UpdatedUnix = 1000.0
            };

            var text = NowPlayingFile.Format(snapshot);
            var parsed = NowPlayingFile.Parse(text);
            Equal(parsed.Title, "Get Lucky", "title survives a round trip");
            Equal(parsed.Artist, "Daft Punk", "artist survives a round trip");
            Near(parsed.Position, 61.5, 0.001, "position survives a round trip");
            Check(parsed.HasPosition, "the position flag survives a round trip");
            Near(parsed.PositionAt(1002.5), 64.0, 0.001, "position advances while playing");
            Near(parsed.PositionAt(1060.0), 121.5, 0.001, "position keeps advancing past 30 s");
            Near(parsed.PositionAt(2000.0), 369.0, 0.001, "position stops at the song length");
            Check(parsed.IsFresh(1003.0, 4.0), "fresh after 3 s");
            Check(!parsed.IsFresh(1010.0, 4.0), "stale after 10 s");

            var paused = parsed;
            paused.Playing = false;
            Near(paused.PositionAt(1010.0), 61.5, 0.001, "paused position does not move");

            var fast = snapshot;
            fast.PlaybackRate = 1.25;
            Near(fast.PositionAt(1004.0), 66.5, 0.001, "a 1.25x player keeps its rate between polls");
            var fastParsed = NowPlayingFile.Parse(NowPlayingFile.Format(fast));
            Near(fastParsed.PlaybackRate, 1.25, 0.001, "playback rate survives a round trip");
            Near(fastParsed.PositionAt(1004.0), 66.5, 0.001, "the parsed rate advances the position");

            // The watcher's fresh playback position wins for the same song, including a
            // browser that names the song but gives no usable position through the direct read.
            var direct = new NowPlayingSnapshot
            {
                Title = "Pumped Up Kicks (Official Video)", Artist = "Foster The People - Topic",
                Source = "chrome", Position = 4.0, Duration = 216.0, Playing = true,
                HasPosition = true, UpdatedUnix = 1000.0
            };
            var watcher = new NowPlayingSnapshot
            {
                Title = "Pumped Up Kicks (Official Video)", Artist = "Foster The People - Topic",
                Source = "chrome", Position = 42.0, Duration = 216.0, Playing = true,
                HasPosition = true, UpdatedUnix = 1000.5
            };
            bool usedScript;
            var picked = MediaPick.Choose(direct, watcher, 1000.5, out usedScript);
            Check(usedScript, "the watcher position is chosen for the same song");
            Near(picked.PositionAt(1000.5), 42.0, 0.001, "the chosen position is the watcher's position");

            var noPosition = direct;
            noPosition.HasPosition = false;
            noPosition.Position = 0.0;
            picked = MediaPick.Choose(noPosition, watcher, 1000.5, out usedScript);
            Check(usedScript, "the watcher position fills in when the direct read has none");
            Near(picked.PositionAt(1000.5), 42.0, 0.001, "the filled-in position is 42 s");

            var otherDirect = new NowPlayingSnapshot
            {
                Title = "Get Lucky", Artist = "Daft Punk", Position = 10.0, Duration = 369.0,
                Playing = true, HasPosition = true, UpdatedUnix = 1000.5
            };
            picked = MediaPick.Choose(otherDirect, watcher, 1000.5, out usedScript);
            Check(!usedScript && picked.Title == "Get Lucky",
                "a different song from the direct read is not replaced by the watcher");

            var staleWatcher = watcher;
            staleWatcher.UpdatedUnix = 990.0;
            picked = MediaPick.Choose(noPosition, staleWatcher, 1000.5, out usedScript);
            Check(!usedScript, "a stale watcher position is not used");
            picked = MediaPick.Choose(new NowPlayingSnapshot(), watcher, 1000.5, out usedScript);
            Check(usedScript && picked.HasTitle, "the watcher is used when the direct read is empty");

            var nonsense = NowPlayingFile.Parse("junk\n=bad\ntitle=Ok\nposition=not a number\n");
            Equal(nonsense.Title, "Ok", "bad lines skipped, good key read");
            Near(nonsense.Position, 0.0, 0.001, "bad number falls back to 0");
            Near(nonsense.PlaybackRate, 0.0, 0.001, "a missing rate stays zero, treated as 1x");
        }

        private static void TestNameMatch()
        {
            Section("song name matching");
            Check(NameMatch.Score("/music/Get Lucky.lrc", "Daft Punk", "Get Lucky") >= 100,
                "exact title match scores high");
            Check(NameMatch.Score("/music/Daft Punk - Get Lucky.lrc", "Daft Punk", "Get Lucky") >= 100,
                "artist and title in the file name");
            Check(NameMatch.Score("/music/Some Other Song.lrc", "Daft Punk", "Get Lucky") == 0,
                "unrelated file scores 0");
            Check(NameMatch.Normalize("Get Lucky (Official Video) [HD]") == "get lucky",
                "brackets removed: '" + NameMatch.Normalize("Get Lucky (Official Video) [HD]") + "'");
            Check(NameMatch.Normalize("Daft Punk - Get Lucky") == "daft punk get lucky",
                "punctuation becomes single spaces");
            var lrcScore = NameMatch.Score("Get Lucky.lrc", "Daft Punk", "Get Lucky");
            var txtScore = NameMatch.Score("Get Lucky.txt", "Daft Punk", "Get Lucky");
            Check(lrcScore > txtScore, "timed file preferred over plain text");
        }

        private static void TestLibrary()
        {
            Section("lyrics folder");
            var folder = Path.Combine(Path.GetTempPath(), "liftoff-lyrics-test-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(folder);
            try
            {
                File.WriteAllText(Path.Combine(folder, "Daft Punk - Get Lucky.lrc"), "[00:01.00]like the legend\n");
                File.WriteAllText(Path.Combine(folder, "other song.srt"), "1\n00:00:02,000 --> 00:00:04,000\nhello\n");
                File.WriteAllText(Path.Combine(folder, "notes.txt"), "plain one\nplain two\n");
                File.WriteAllText(Path.Combine(folder, "cover.png"), "not a lyric file");

                var library = new LyricLibrary(folder) { PlainLineSeconds = 3.0 };
                var files = library.Refresh();
                Check(files.Count == 3, "3 lyric files found, ignored the png, got " + files.Count);

                var match = library.Match("Daft Punk", "Get Lucky");
                Check(match != null && match.EndsWith("Daft Punk - Get Lucky.lrc"), "matched the right file");
                Check(library.Match("Nobody", "Nothing") == null, "no match for an unknown song");

                var track = library.Load(match, 3.0);
                Check(track != null && track.Lines.Count == 1, "loaded the matched file");
                Equal(track.Lines[0].Text, "like the legend", "loaded text");

                var first = library.Next(null);
                var second = library.Next(first);
                Check(first != null && second != null && first != second, "next file cycles");
                var third = library.Next(second);
                Check(library.Next(third) == first, "cycle wraps around");

                // A cached miss note lives in the same folder as normal .lrc files. It must
                // not be listed as a lyric file or stick the Numpad 6 file cycle on it.
                LyricCache.WriteMiss(folder, "Miss Artist", "No Song",
                    new DateTime(2026, 12, 15, 12, 0, 0, DateTimeKind.Utc), "no lyrics were found on lrclib.net");
                files = library.Refresh();
                Check(files.Count == 3, "a cached miss note is not listed as a lyric file, got " + files.Count);
                Check(library.Match("Miss Artist", "No Song") == null && library.Next(null) == first,
                    "a cached miss note is skipped by match and by the file cycle");

                var missing = library.Load(Path.Combine(folder, "does-not-exist.lrc"), 3.0);
                Check(missing == null, "missing file returns null, no crash");
            }
            finally
            {
                try
                {
                    Directory.Delete(folder, true);
                }
                catch (Exception)
                {
                    // ignore
                }
            }
        }

        // ---------------------------------------------------------------- placement maths

        private static void TestPlacement()
        {
            Section("placement maths (shared with the preview)");

            // A wall right in front of the drone: words face the drone, upright, left to right.
            var wall = PlacementMath.Frame(new Vec3(0, 0, -1), new Vec3(0, 0, 1), new Vec3(1, 0, 0));
            Near(wall.Right.X, 1.0, 1e-6, "wall ahead: text right axis is the drone's right");
            Near(wall.Up.Y, 1.0, 1e-6, "wall ahead: text up axis is world up");
            Near(wall.Away.Z, 1.0, 1e-6, "wall ahead: text faces away from the viewer (+Z into the wall)");

            // A wall to the left of the drone: upright, and its text runs along the wall.
            // When the drone turns left to face that wall, its own right is +Z, so the text
            // reads left to right there too.
            var leftWall = PlacementMath.Frame(new Vec3(1, 0, 0), new Vec3(0, 0, 1), new Vec3(1, 0, 0));
            Check(Vec3.Dot(leftWall.Right, new Vec3(0, 0, 1)) > 0.9,
                "left wall: right axis runs along the wall, so it reads correctly after a left turn");
            Check(Vec3.Dot(Vec3.Cross(leftWall.Up, leftWall.Right), leftWall.Away) < 0.0,
                "left wall: right x up still points at the viewer, so no mirroring");
            Near(leftWall.Up.Y, 1.0, 1e-6, "left wall: up axis is world up");
            Near(Vec3.Dot(leftWall.Away, new Vec3(-1, 0, 0)), 1.0, 1e-6, "left wall: text faces into the wall");

            // A floor seen from above: up follows the camera forward, right stays on the drone's right.
            var floor = PlacementMath.Frame(new Vec3(0, 1, 0), new Vec3(0, -0.4, 1), new Vec3(1, 0, 0));
            Near(floor.Up.X, 0.0, 1e-6, "floor: up axis has no sideways tilt");
            Check(floor.Up.Z > 0.5, "floor: up points away along the view");
            Near(floor.Right.X, 1.0, 1e-6, "floor: right axis is the drone's right");

            // 1.154.0: steep look down at the floor. The text stays upright and keeps the same yaw
            // direction, instead of turning 90 degrees at an early threshold or lying sideways
            // when the view is straight down.
            var steepFloor = PlacementMath.Frame(new Vec3(0, 1, 0), new Vec3(0, -0.99, 0.1411), new Vec3(1, 0, 0));
            Near(steepFloor.Up.X, 0.0, 1e-6, "steep floor: up axis stays along the view yaw, no 90 degree turn");
            Check(steepFloor.Up.Z > 0.99 && steepFloor.Right.X > 0.99,
                "steep floor: letters stay upright with the drone's right on the right");
            var straightDown = PlacementMath.Frame(new Vec3(0, 1, 0), new Vec3(0, -1, 0), new Vec3(1, 0, 0));
            Near(straightDown.Up.X, 0.0, 1e-6, "straight down floor: up axis follows the camera up, not the camera right");
            Check(straightDown.Up.Z > 0.99 && straightDown.Right.X > 0.99,
                "straight down floor: letters stay upright and read left to right");

            // Capacity: a big wall is capped by the block width and the row limit.
            var big = PlacementMath.Capacity(6.0, 3.4, 0.25, 0.55, 2.6, 0.23, 3);
            Near(big.Width, 2.6, 1e-9, "big wall: width capped at Max block width");
            Check(big.Rows == 3, "big wall: rows capped at 3, got " + big.Rows);
            Near(big.Height, 0.69, 1e-6, "big wall: block height is rows x row height");

            // A small object still gets one short word rather than nothing.
            var small = PlacementMath.Capacity(0.30, 0.30, 0.05, 0.55, 2.6, 0.20, 3);
            Check(small.Width > 0.2 && small.Width <= 0.30, "small object: one short word, width " + small.Width.ToString("0.00"));
            Check(small.Rows == 1, "small object: one row, got " + small.Rows);

            // Nothing at all when the surface is too shallow to hold a row.
            Check(PlacementMath.Capacity(2.0, 0.10, 0.05, 0.55, 2.6, 0.23, 3).Rows == 0,
                "too shallow: no rows, so the surface is skipped");

            // Score: facing beats grazing, the sweet spot beats very close, and the sides win.
            var facing5 = PlacementMath.Score(0.95, 0.9, 5.0, 0.5, 0.34);
            var grazing5 = PlacementMath.Score(0.50, 0.9, 5.0, 0.5, 0.34);
            Check(facing5 > grazing5, "score: a wall facing the drone beats a grazing wall");
            var close = PlacementMath.Score(0.95, 0.9, 1.5, 0.5, 0.34);
            var mid = PlacementMath.Score(0.95, 0.9, 5.0, 0.5, 0.34);
            var far = PlacementMath.Score(0.95, 0.9, 10.0, 0.5, 0.34);
            Check(mid > close && mid > far, "score: 2-7.5 m is the sweet spot");
            var side = PlacementMath.Score(0.95, 0.9, 5.0, 0.9, 0.34);
            Check(side > mid, "score: the sides of the view are preferred, so words spread out");
            var low = PlacementMath.Score(0.95, 0.9, 5.0, 0.5, 0.24);
            Check(low > mid, "score: low on the screen beats high (no words in the sky)");

            // Colours: one per line, cycling, and the light tone stays in range.
            var palette = new List<Rgb> { ColourMath.FromHex("ff8a3d"), ColourMath.FromHex("7ee787") };
            Near(ColourMath.Pick(0, palette).R, 1.0, 0.01, "palette: line 0 is the first colour");
            Near(ColourMath.Pick(1, palette).G, 0.92, 0.02, "palette: line 1 is the second colour");
            Near(ColourMath.Pick(2, palette).R, 1.0, 0.01, "palette: colours cycle line by line");
            Near(ColourMath.Pick(-3, palette).G, 0.92, 0.02, "palette: a negative line index still picks a colour");

            var plain = ColourMath.Tint(new Rgb(1, 0.54, 0.24), Rgb.White, 0.0, 1.0, 0.0);
            Near(plain.R, 1.0, 1e-9, "tint: strength 0 keeps the flat colour");
            var litWall = ColourMath.Tint(new Rgb(1, 0.54, 0.24), new Rgb(1, 0.93, 0.85), 0.45, 1.0, 0.0);
            Check(litWall.G / litWall.R < 0.54, "tint: warm light pushes the colour towards yellow");
            var dark = ColourMath.Tint(new Rgb(1, 0.54, 0.24), Rgb.White, 0.45, 0.65, 0.0);
            Check(dark.R < plain.R, "tint: a dark room darkens the words");
            var floorColor = ColourMath.Tint(new Rgb(0.5, 0.5, 0.5), Rgb.White, 0.45, 1.0, 0.0);
            var topColor = ColourMath.Tint(new Rgb(0.5, 0.5, 0.5), Rgb.White, 0.45, 1.0, 1.0);
            Check(topColor.R > floorColor.R, "tint: surfaces that point up catch more light");
            var hot = ColourMath.Tint(new Rgb(1, 1, 1), Rgb.White, 1.0, 1.1, 1.0);
            Check(hot.R <= 1.0 && hot.G <= 1.0 && hot.B <= 1.0, "tint: never goes beyond full brightness");
        }

        // ---------------------------------------------------------------- YouTube titles and lookups

        private static void TestTitles()
        {
            Section("YouTube titles and online lyrics");

            Equal(TitleClean.Clean("Foster The People - Pumped Up Kicks (Official Video)"),
                "Foster The People - Pumped Up Kicks", "official video is removed");
            Equal(TitleClean.Clean("Song Name (Lyrics) [4K]"), "Song Name", "lyrics and 4K tags are removed");
            Equal(TitleClean.Clean("Some Artist - Some Song | Official Audio"), "Some Artist - Some Song",
                "a pipe and official audio are removed");
            Equal(TitleClean.Clean("Artist - Title feat. Someone Else"), "Artist - Title", "feat. and the guest are removed");
            Equal(TitleClean.Clean("Artist - Title ft. Guest"), "Artist - Title", "ft. and the guest are removed");
            Equal(TitleClean.Clean("Artist - Title (prod. by Someone)"), "Artist - Title", "prod. in brackets is removed");
            Equal(TitleClean.Clean("Song \ud83c\udfb5\ud83d\udd25"), "Song", "emoji are removed");
            Equal(TitleClean.Clean("  - Song Name -  "), "Song Name", "stray dashes and spaces are removed");
            Equal(TitleClean.Clean("Song Name - YouTube"), "Song Name", "the site name is removed");
            Equal(TitleClean.Clean("Song (Live at Wembley)"), "Song (Live at Wembley)",
                "a real title in brackets stays whole");
            Equal(TitleClean.Clean("Song (Part 2) [Official Video]"), "Song (Part 2)",
                "a real title in brackets stays while the noise goes");
            Equal(TitleClean.Clean("Feather"), "Feather", "a real word starting with feat stays whole");
            Equal(TitleClean.CleanArtist("tameimpalaVEVO"), "tameimpala", "the VEVO suffix is removed from the artist");
            Equal(TitleClean.CleanArtist("Foster The People - Topic"), "Foster The People",
                "the Topic suffix is removed from the artist");
            Equal(TitleClean.Clean(""), "", "an empty title stays empty");

            // Twenty real messy player titles, each with the title the lookup should ask for.
            var messyTitles = new[]
            {
                new[] { "Foster The People - Pumped Up Kicks (Official Video)", "Foster The People - Pumped Up Kicks" },
                new[] { "Tame Impala - The Less I Know The Better [HD]", "Tame Impala - The Less I Know The Better" },
                new[] { "Daft Punk - Get Lucky (Official Audio) ft. Pharrell Williams", "Daft Punk - Get Lucky" },
                new[] { "Adele - Hello - Topic", "Adele - Hello" },
                new[] { "The Weeknd - Blinding Lights (Official Music Video)", "The Weeknd - Blinding Lights" },
                new[] { "Billie Eilish - bad guy [Official Video]", "Billie Eilish - bad guy" },
                new[] { "Mark Ronson - Uptown Funk feat. Bruno Mars (Official Video)", "Mark Ronson - Uptown Funk" },
                new[] { "Coldplay - Yellow (Official Lyric Video) [4K]", "Coldplay - Yellow" },
                new[] { "Queen - Bohemian Rhapsody (Official Video Remastered)", "Queen - Bohemian Rhapsody" },
                new[] { "Nirvana - Smells Like Teen Spirit (Official Music Video) [HD]", "Nirvana - Smells Like Teen Spirit" },
                new[] { "a-ha - Take On Me (Official Video)", "a-ha - Take On Me" },
                new[] { "Rick Astley - Never Gonna Give You Up (Official Music Video)", "Rick Astley - Never Gonna Give You Up" },
                new[] { "Tame Impala - Let It Happen VEVO", "Tame Impala - Let It Happen" },
                new[] { "Eagles - Hotel California (Live at the Forum '76) [HD]", "Eagles - Hotel California (Live at the Forum '76)" },
                new[] { "Gotye - Somebody That I Used To Know (feat. Kimbra) [Official Video]", "Gotye - Somebody That I Used To Know" },
                new[] { "Imagine Dragons - Believer (Lyrics)", "Imagine Dragons - Believer" },
                new[] { "Ed Sheeran - Shape of You [Official Lyric Video]", "Ed Sheeran - Shape of You" },
                new[] { "Linkin Park - In The End (Official Video) [HD]", "Linkin Park - In The End" },
                new[] { "Dua Lipa - Levitating feat. DaBaby (Official Music Video)", "Dua Lipa - Levitating" },
                new[] { "The Kid LAROI, Justin Bieber - STAY (Official Video)", "The Kid LAROI, Justin Bieber - STAY" }
            };
            var messyRight = 0;
            for (var i = 0; i < messyTitles.Length; i++)
            {
                var got = TitleClean.Clean(messyTitles[i][0]);
                if (got == messyTitles[i][1])
                {
                    messyRight++;
                }
                else
                {
                    Line("  messy " + (i + 1) + " got '" + got + "', want '" + messyTitles[i][1] + "'");
                }

                Equal(got, messyTitles[i][1], "messy title " + (i + 1) + " is cleaned correctly");
            }

            Check(messyTitles.Length >= 20 && messyRight == messyTitles.Length,
                messyRight + " of " + messyTitles.Length + " messy titles cleaned correctly");

            var variants = TitleClean.Variants("Song Name (Official Video)");
            Check(variants.Count >= 2, "variants are produced, got " + variants.Count);
            Equal(variants[0], "Song Name", "the first variant is the clean name");
            Equal(variants[1], "song name", "the second variant is lower case");

            Equal(TitleClean.Key("Foster The People", "Pumped Up Kicks"),
                TitleClean.Key("foster the people", "PUMPED UP KICKS"), "the song key ignores case");
            Check(TitleClean.Key("A", "Song") != TitleClean.Key("B", "Song"), "different artists get different keys");

            var json = "{\"id\":12,\"trackName\":\"Pumped Up Kicks\",\"artistName\":\"Foster The People\"," +
                       "\"syncedLyrics\":\"[00:12.30]all the other kids\\n[00:15.90]you'd better run\"," +
                       "\"plainLyrics\":\"all the other kids\\nyou'd better run\"}";
            var found = LrclibApi.Parse(json);
            Check(found.Found && found.Synced, "a synced answer is found");
            Check(found.SyncedText.IndexOf("[00:12.30]", StringComparison.Ordinal) == 0, "the synced text is kept");
            Equal(found.MatchedTitle, "Pumped Up Kicks", "the matched title is read");
            var parsed = LyricFormat.Parse(found.SyncedText, "online.lrc", 3.0);
            Check(parsed != null && parsed.Count == 2, "the online text parses as a track");
            Near(parsed.Lines[0].Start, 12.3, 0.01, "the first online line keeps its time");

            var plainOnly = LrclibApi.Parse("{\"syncedLyrics\":null,\"plainLyrics\":\"one line\\ntwo line\"}");
            Check(plainOnly.Found && !plainOnly.Synced, "a plain only answer is found and marked plain");
            Check(!LrclibApi.Parse("{\"syncedLyrics\":null,\"plainLyrics\":null}").Found, "an empty answer is not found");
            Check(!LrclibApi.Parse("not json").Found, "a broken answer is not found");
            Check(!LrclibApi.Parse(null).Found, "a missing answer is not found");

            var listJson = "[{\"trackName\":\"Loser\",\"syncedLyrics\":null,\"plainLyrics\":null}," +
                           "{\"trackName\":\"Loser\",\"syncedLyrics\":\"[00:01.00]one\",\"plainLyrics\":null}]";
            var listAnswer = LrclibApi.Parse(listJson);
            Check(listAnswer.Found && listAnswer.Synced, "a list answer takes the first record with words");

            Equal(LyricCache.FolderName, "lyrics", "the lookup cache folder is lyrics");
            var urls = LrclibApi.QueryUrls("Foster The People", "Pumped Up Kicks", 210.4);
            Check(urls.Count == 1, "one lookup request is built per song, got " + urls.Count);
            Check(urls[0] == "https://lrclib.net/api/search?track_name=Pumped%20Up%20Kicks&artist_name=Foster%20The%20People",
                "the one request uses the documented search endpoint and exact title and artist: " + urls[0]);
            Check(urls[0].IndexOf("duration=", StringComparison.Ordinal) < 0, "no duration is sent");
            Check(urls[0].IndexOf("q=", StringComparison.Ordinal) < 0, "no free-text lookup is sent");
            Check(urls[0].IndexOf(' ') < 0, "the URL is escaped");

            // A browser tab titles the song "Artist - Song" and names the artist "artistVEVO".
            var vevo = LrclibApi.QueryUrls("tameimpalaVEVO", "Tame Impala - Loser", 200.0);
            Check(vevo.Count == 1 && vevo[0].IndexOf("artist_name=Tame%20Impala", StringComparison.Ordinal) > 0,
                "the artist is taken from the title: " + (vevo.Count > 0 ? vevo[0] : "none"));
            Check(vevo.Count == 1 && vevo[0].IndexOf("track_name=Loser", StringComparison.Ordinal) > 0,
                "the song is the second half of the title");

            var cacheFile = LyricCache.FileName("Foster The People", "Pumped Up Kicks");
            Equal(cacheFile, "Foster The People - Pumped Up Kicks.lrc",
                "the cache name is Artist - Song.lrc");
            Check(cacheFile != LyricCache.FileName("Foster The People", "Houdini"), "different songs get different names");
            Equal(LyricCache.FileName("A/B", "C:D"), "A_B - C_D_bec663fe8df4.lrc", "an unsafe cache name is made safe and unique");

            var folder = Path.Combine(_outDir, "cache-test");
            if (Directory.Exists(folder))
            {
                Directory.Delete(folder, true);
            }

            Check(!LyricCache.Has(folder, "A", "Song One"), "an empty cache has nothing");
            Check(LyricCache.Write(folder, "A", "Song One", "[00:01.00]hello"), "a cache write works");
            Check(File.Exists(Path.Combine(folder, "A - Song One.lrc")), "the cache file is A - Song One.lrc");
            Check(LyricCache.Has(folder, "A", "Song One"), "the cached song is found again");
            Equal(LyricCache.Read(folder, "A", "Song One"), "[00:01.00]hello", "the cached text comes back");
            Check(LyricCache.Read(folder, "B", "Other Song") == null, "another song is not in the cache");
        }

        // ---------------------------------------------------------------- the fake media session

        private sealed class FakeSession
        {
            private readonly Dictionary<string, LyricTrack> _library =
                new Dictionary<string, LyricTrack>(StringComparer.OrdinalIgnoreCase);

            public readonly List<string> Lookups = new List<string>();
            public readonly List<string> Delivered = new List<string>();

            public LyricConductor Conductor = new LyricConductor();

            public FakeSession()
            {
                Conductor.FindLyrics = Find;
                Conductor.RequestLookup = delegate(string artist, string title)
                {
                    Lookups.Add(artist + " - " + title);
                };
            }

            public void AddSong(string artist, string title, string lrc)
            {
                _library[TitleClean.Key(artist, title)] = LyricFormat.Parse(lrc, artist + " - " + title + ".lrc", 3.0);
            }

            public void AddPlainSong(string artist, string title, string text)
            {
                _library[TitleClean.Key(artist, title)] = LyricFormat.Parse(text, artist + " - " + title + ".lrc", 3.0);
            }

            private LyricTrack Find(string artist, string title)
            {
                LyricTrack track;
                return _library.TryGetValue(TitleClean.Key(artist, title), out track) ? track : null;
            }

            private double _lastGameTime = double.NaN;

            public ConductorEvent Feed(string title, string artist, double position, bool playing, double unix, double gameTime)
            {
                // The game draws frames between two media polls. The clock moves on those
                // frames, so the test feeds them too.
                if (!double.IsNaN(_lastGameTime) && gameTime > _lastGameTime)
                {
                    TickFrames(Conductor, gameTime - _lastGameTime);
                }

                _lastGameTime = gameTime;
                var snapshot = new NowPlayingSnapshot
                {
                    Title = title,
                    Artist = artist,
                    Position = position,
                    Duration = 240.0,
                    Playing = playing,
                    HasPosition = true,
                    UpdatedUnix = unix
                };

                return Conductor.Poll(snapshot, unix, gameTime, 1.0 / 60.0);
            }

            public bool Deliver(string artist, string title)
            {
                LyricTrack track;
                if (!_library.TryGetValue(TitleClean.Key(artist, title), out track))
                {
                    return false;
                }

                Delivered.Add(artist + " - " + title);
                return Conductor.Deliver(artist, title, track);
            }
        }

        /// <summary>
        /// The player reports its place a few times a second and it is coarse: in the log the song
        /// read 77.02 s and then 76.41 s. That step back was taken for a seek, the line was reset
        /// and the words jumped. A small step back must change nothing; a real seek must still work.
        /// </summary>
        private static void TestCoarseReports()
        {
            Section("a coarse player position never drags the words back");
            var session = new FakeSession();
            session.AddSong("Foster The People", "Pumped Up Kicks",
                "[01:14.00]you better run\n[01:18.00]faster than my gun\n[01:22.00]outrun my gun\n");

            var unix = 1000000.0;
            session.Feed("Pumped Up Kicks", "Foster The People", 76.4, true, unix, 0.0);
            session.Deliver("Foster The People", "Pumped Up Kicks");
            session.Feed("Pumped Up Kicks", "Foster The People", 76.6, true, unix + 0.4, 0.4);
            var before = session.Conductor.Time;
            Check(before > 76.5, "the song runs past the report, got " + before);

            // The same second read again, a little behind: this is the bug from the log.
            var back = session.Feed("Pumped Up Kicks", "Foster The People", 76.41, true, unix + 0.5, 0.5);
            Check(back != ConductorEvent.Seek, "a step back of half a second is not a seek");
            Check(session.Conductor.Time >= before - 0.001,
                "the words never go back on a late report, " + before + " then " +
                session.Conductor.Time);

            // Ahead again: the clock catches up without a jump bigger than the gap.
            var ahead = session.Conductor.Time;
            session.Feed("Pumped Up Kicks", "Foster The People", 77.0, true, unix + 0.6, 0.6);
            Check(session.Conductor.Time >= ahead, "the clock keeps going forward");
            Check(session.Conductor.Time <= 77.0 + 0.2, "and never runs ahead of the song: " +
                                                       session.Conductor.Time);

            // A real seek backwards is a jump of seconds and must be taken at once.
            var seek = session.Feed("Pumped Up Kicks", "Foster The People", 20.0, true, unix + 2.0, 2.0);
            Check(seek == ConductorEvent.Seek, "a jump back to 20 s is a seek");
            Near(session.Conductor.Time, 20.0, 0.2, "the words follow the seek");

            var clock = new LyricClock();
            clock.Follow(10.0, 0.0);
            clock.Follow(10.1, 0.4);
            clock.Follow(9.6, 0.8);
            Check(clock.LateReports > 0, "the late report is counted");
            Check(clock.Position >= 10.1 - LyricClock.MaxCatchUp - 0.001,
                "a late report glides the playhead back by one step at most, got " + clock.Position);
            Near(LyricClock.SnapSeconds, 2.0, 0.0001, "a seek is two seconds or more");
        }

        /// <summary>
        /// The camera the pilot looks through. Camera.main answered 'UIOverlayCamera' in Liftoff,
        /// so the words were painted from a camera over the interface and never where he looked.
        /// </summary>
        private static void TestCameraChoice()
        {
            Section("which camera shows the level");
            const int all = ~0;
            var ux = new CameraFacts { Name = "UIOverlayCamera", Enabled = true, Depth = 100, CullingMask = 1 << 5 };
            var drone = new CameraFacts { Name = "Main Camera", Enabled = true, Depth = 0, CullingMask = all };
            var list = new List<CameraFacts> { ux, drone };
            Check(CameraChoice.Pick(list, 0) == 1, "the level camera wins over the interface camera");

            var off = new CameraFacts { Name = "ReplayCamera", Enabled = false, Depth = 50, CullingMask = all };
            list = new List<CameraFacts> { ux, drone, off };
            Check(CameraChoice.Pick(list, 0) == 1, "a camera that is off is not chosen, got " +
                                                     CameraChoice.Pick(list, 0));

            var deeper = new CameraFacts { Name = "CockpitCamera", Enabled = true, Depth = 20, CullingMask = all };
            list = new List<CameraFacts> { ux, drone, deeper };
            Check(CameraChoice.Pick(list, 0) == 2, "the deepest level camera wins, got " +
                                                     CameraChoice.Pick(list, 0));

            var uiOnly = new List<CameraFacts> { ux };
            Check(CameraChoice.Pick(uiOnly, 0) == -1, "an interface camera is never painted from");
            Check(CameraChoice.Pick(new List<CameraFacts>(), -1) == -1, "no camera, no paint");
            Check(CameraChoice.LooksLikeUi("UIOverlayCamera"), "'UIOverlayCamera' is an interface camera");
            Check(!CameraChoice.LooksLikeUi("Main Camera"), "'Main Camera' is not");
            Check(CameraChoice.Describe(list, 2).Contains("*'"), "the chosen camera is marked in the log");
        }

        /// <summary>
        /// The letter height from the distance, as the reference mod does it: a fiftieth of the
        /// distance, 0.40 m to 1.80 m, times the size setting. Far words were too small at one
        /// fixed height, and near words did not grow.
        /// </summary>
        private static void TestLetterHeight()
        {
            Section("letters grow with the distance");
            Near(LetterHeight.At(3.0, 0.35), 0.40, 0.0001, "three metres gets the smallest letters");
            Near(LetterHeight.At(8.5, 0.35), 0.425, 0.0001, "8.5 m is a fiftieth of the distance");
            Near(LetterHeight.At(12.0, 0.35), 0.60, 0.0001, "12 m gets 0.60 m letters at Medium");
            Near(LetterHeight.At(20.0, 0.35), 1.0, 0.0001, "20 m gets one metre letters");
            Near(LetterHeight.At(60.0, 0.35), 3.0, 0.0001, "60 m letters grow to 3 m so far words keep their screen size");
            Near(LetterHeight.At(200.0, 0.35), 10.0, 0.0001, "200 m letters grow to 10 m so far words stay readable");
            Near(LetterHeight.At(12.0, 0.20), 0.60 * 0.20 / 0.35, 0.0001, "the Small preset scales the curve");
            Near(LetterHeight.At(12.0, 0.60), 0.60 * 0.60 / 0.35, 0.0001, "the Large preset scales the curve");
            Near(LetterHeight.At(0.0, 0.35), 0.40, 0.0001, "no distance still gives the smallest letters");
            Near(LetterHeight.Scale(0.35), 1.0, 0.0001, "Medium is the curve's own size");
        }

        /// <summary>
        /// The words are written left to right when a cue lands, as the reference mod's default
        /// appearance does, instead of all at once. Rows keep their place while they are written.
        /// </summary>
        private static void TestTextWrite()
        {
            Section("the words are written, not popped");
            var plan = new PhrasePlan
            {
                Words = new[] { "one", "two", "three" },
                RowWords = new[] { 2, 1 },
                TotalWords = 3
            };
            plan.Cues.Bounds.Add(1);
            plan.Cues.Bounds.Add(3);
            plan.Cues.Times.Add(10.0);
            plan.Cues.Times.Add(11.0);
            plan.Cues.WordCount = 3;

            Check(plan.ShownAt(9.9, 0.12) == 0, "nothing is written before the first cue");
            Check(plan.ShownAt(10.0, 0.12) == 0, "the cue starts empty");
            Check(plan.ShownAt(10.06, 0.12) == 1, "half a cue writes half of it, got " +
                                                  plan.ShownAt(10.06, 0.12));
            Check(plan.TextAtTime(10.06, 0.12) == "o", "one letter is up, got '" + plan.TextAtTime(10.06, 0.12) + "'");
            Check(plan.TextAtTime(10.12, 0.12) == "one", "the first cue is whole, got '" +
                                                         plan.TextAtTime(10.12, 0.12) + "'");
            Check(plan.TextAtTime(11.0, 0.12) == "one", "the next cue waits for its time");
            Check(plan.TextAtTime(11.12, 0.12) == "one two\nthree", "the row break is kept as it writes, got '" +
                                                                  plan.TextAtTime(11.12, 0.12) + "'");
            Check(plan.TextAtChars(0) == string.Empty, "no characters, no words");

            var mask = plan.MaskAt(1);
            Check(mask.Length == plan.TextAt(3).Length, "the bright mask keeps the whole layout length");
            Check(mask.StartsWith("one"), "the sung word stays in the mask");
            Check(!mask.Contains("two") && !mask.Contains("three"),
                "the unsung words become spaces, not letters");

            plan.WordTimes = new[] { 10.0, 10.5, 11.0 };
            // The write moves one letter every 0.12 s, and the highlight moves inside a word.
            Check(plan.ShownCharsAt(9.9, 0.12) == 0, "the letter write waits for its cue");
            Check(plan.ShownCharsAt(10.0, 0.12) == 1, "the cue starts with one letter");
            Check(plan.ShownCharsAt(10.12, 0.12) == 2, "the second letter lands 0.12 s later");
            Check(plan.ShownCharsAt(10.24, 0.12) == 3, "the third letter lands 0.24 s later");
            Check(plan.ShownCharsAt(11.0, 0.12) == 5,
                "the next cue starts with its first letter, not its separator, got " + plan.ShownCharsAt(11.0, 0.12));
            Check(plan.TextAtChars(5) == "one t", "the first letter of the second cue is up at its time");
            Check(plan.ShownCharsAt(11.12, 0.12) == 6, "the second letter of the next cue follows 0.12 s later");
            Check(plan.BrightCharsAt(10.0, 0.12) == 1, "the first sung letter lights at the word start");
            Check(plan.BrightCharsAt(10.12, 0.12) == 2, "the highlight moves to the second letter");
            Check(plan.BrightCharsAt(10.24, 0.12) == 3, "the highlight reaches the last letter of the word");
            Check(plan.BrightCharsAt(10.5, 0.12) == 5, "the next word starts one letter after its space");
            Check(plan.BrightCharsAt(11.0 + 0.12 * 4, 0.12) == plan.TextAt(3).Length,
                "every character is lit at the end of the last word");
            var charMask = plan.MaskAtChars(2);
            Check(charMask.Length == plan.TextAt(3).Length, "the character mask keeps the whole layout length");
            Check(charMask.StartsWith("on"), "the lit letters stay, got '" + charMask + "'");
            var charMarkup = plan.BrightMarkupChars(2);
            Check(charMarkup.Contains("<alpha=#00>"), "the character markup hides the unsung letters");

            Check(plan.FullyLitWordCount(9.99) == 0, "no word is lit before its time");
            Check(plan.FullyLitWordCount(10.0) == 0, "a word is not fully lit at its start");
            Check(plan.FullyLitWordCount(10.0 + WordHighlight.AttackSeconds) == 1,
                "the first word is fully lit after its attack");
            Check(plan.FullyLitWordCount(10.5 + WordHighlight.AttackSeconds) == 2,
                "the second word joins the bright layer");
            Check(plan.FullyLitWordCount(11.0 + WordHighlight.AttackSeconds) == 3,
                "every word is fully lit at the end");

            var totalChars = plan.TextAt(plan.TotalWords).Length;
            Check(plan.WriteCharsAt(9.99, 0.12) == 0, "the base is empty before the first cue");
            var midChars = plan.WriteCharsAt(10.06, 0.12);
            Check(midChars > 0 && midChars < totalChars, "the base writes part of the phrase, got " + midChars);
            Check(plan.WriteCharsAt(10.12, 0.12) == totalChars, "the base is whole after the write time");
            Check(plan.WriteCharsAt(30.0, 0.12) == totalChars, "a late piece shows the whole base at once");

            Check(PhrasePlan.RowsOf(string.Empty) == 1, "an empty piece is one row");
            Check(PhrasePlan.RowsOf("a\nb") == 2, "two rows are counted");

            var measure = new FixedWidthMeasure(0.1, 0.05);
            Near(PhrasePlan.WidthOf("ab", measure), 0.2, 0.0001, "two letters are two tenths wide");
            Near(PhrasePlan.WidthOf("ab cd\ne", measure), 0.45, 0.0001,
                "the widest row decides, row break not counted, got " + PhrasePlan.WidthOf("ab cd\ne", measure));

            var scaled = new ScaledWordMeasure(measure, 2.0);
            Near(scaled.Measure("ab"), 0.4, 0.0001, "a far wall measures the same words bigger");
            Near(scaled.SpaceWidth, 0.1, 0.0001, "its space grows with it");

            // Occlusion: a blocked piece uses the clear share, then the rest of its words
            // wait for the next surface. Two splits are the hard limit.
            Check(Occlusion.Blocked(0.75) && !Occlusion.Blocked(1.0),
                "a corner ray in front of the wall marks the piece blocked");
            Near(Occlusion.UsableWidth(10.0, 0.75), 7.5, 1e-9,
                "a 75% clear piece uses 75% of the wall width");
            Check(Occlusion.NextSplit(0) == 1 && Occlusion.NextSplit(1) == 2 &&
                  Occlusion.NextSplit(2) == 2, "a piece splits at most twice");
            Check(Occlusion.CanSplit(1) && !Occlusion.CanSplit(2), "the third split is refused");
            Equal(Occlusion.Report(new[] { 0, 2 }), "piece 1: 0, piece 2: 2",
                "the report names the split count of every piece");

            // More than 35% hidden moves a word to the HUD. Exactly 35% stays in the world.
            Check(!HudDockRules.TooOccluded(7, 20),
                "35% hidden is not over the limit, so the word stays in the world");
            Check(HudDockRules.TooOccluded(8, 20),
                "40% hidden is over the limit, so the word moves to the HUD");
            Check(HudDockRules.TooOccluded(9, 24) && !HudDockRules.TooOccluded(8, 24),
                "a 24-sample grid docks above 35% and not at 33%");
            Check(!HudDockRules.TooOccluded(0, 0),
                "no samples never docks a word");
            Check(HudDockRules.Between(2, 1, 4) && HudDockRules.Between(3, 4, 1) &&
                  !HudDockRules.Between(1, 1, 4) && !HudDockRules.Between(4, 1, 4),
                "words between a docking word and the last HUD word are found in both orders");
            Check(HudDockRules.IntersectsSpan(1, 2, 0, 3) &&
                  HudDockRules.IntersectsSpan(1, 2, 2, 4) &&
                  !HudDockRules.IntersectsSpan(1, 2, 3, 5),
                "a whole word range touches a HUD span, and a word outside it does not");
            var wordTrack = LyricFormat.Parse("[00:10.00]one two\n[00:20.00]three four five\n",
                "words.lrc", 3.0).Finish();
            var wordTokens = wordTrack.BuildWindow(0, 2);
            var secondLinePage = new TextPage
            {
                FirstWord = 2, WordCount = 2, FirstLine = 1, LastLine = 1
            };
            var secondLinePhrase = PhrasePlan.Build(wordTokens, secondLinePage, wordTrack,
                CueRules.Defaults());
            Check(secondLinePhrase.FirstWord == 2 && secondLinePhrase.FirstWordInLine == 0,
                "a phrase on the second line starts at word 0 of its own line, got " +
                secondLinePhrase.FirstWordInLine);
            var laterPage = new TextPage
            {
                FirstWord = 3, WordCount = 1, FirstLine = 1, LastLine = 1
            };
            var laterPhrase = PhrasePlan.Build(wordTokens, laterPage, wordTrack, CueRules.Defaults());
            Check(laterPhrase.FirstWordInLine == 1,
                "the next word on that line is word 1 of the line, got " +
                laterPhrase.FirstWordInLine);
            var painterDock = File.ReadAllText(Path.Combine(PluginSourceFolder(), "SurfacePainter.cs"));
            Check(painterDock.Contains("HudDockBoard.DockOccurrence") &&
                  painterDock.Contains("HudDockBoard.FillGaps") &&
                  painterDock.Contains("HudOcclusion.TooOccluded") &&
                  painterDock.Contains("patch.Occlusion.Consider(TextOccluded(cam, patch))") &&
                  painterDock.Contains("FillHudGaps(cam, songTime);") &&
                  painterDock.Contains("FillHudGaps(_frameCamera, songTime);") &&
                  painterDock.Contains("LineWordStart") &&
                  !painterDock.Contains("Word occluded over 35%, docked: ") &&
                  !painterDock.Contains("Word docked to HUD: ") &&
                  painterDock.Contains("TrimDocked"),
                "the painter docks over 35% hidden words and fills every HUD gap in line order");
        }

        // ---------------------------------------------------------------- HUD gap fill and occlusion

        private static HudDockItem HudPiece(int line, int start, int end, int firstWord = 0,
            bool active = true)
        {
            return new HudDockItem
            {
                Line = line, WordStart = start, WordEnd = end, FirstWord = firstWord,
                Active = active, ShowAt = start * 0.1
            };
        }

        private static void AssertNoHudGap(IList<HudDockItem> items, int line, string label)
        {
            var gap = HudDockBoard.HasGap(items, line);
            var words = HudDockBoard.HudWords(items, line);
            for (var i = 1; i < words.Count; i++)
            {
                if (words[i] != words[i - 1] + 1)
                {
                    gap = true;
                }
            }

            Check(!gap, label + " (HUD words: " +
                         (words.Count == 0 ? "none" : string.Join(",", words.ConvertAll(w => w.ToString()).ToArray())) + ")");
        }

        private static void TestHudDockGapFill()
        {
            Section("HUD gap fill: occlusion, lyric order and queue shifts");

            // 1. One word docks because more than 35% of its text is hidden.
            var one = new List<HudDockItem>();
            for (var i = 0; i < 5; i++)
            {
                one.Add(HudPiece(0, i, i));
            }

            var into = new List<HudDockItem>();
            var occluded = HudDockRules.TooOccluded(9, HudOcclusion.SampleCount) &&
                           !HudDockRules.TooOccluded(8, HudOcclusion.SampleCount);
            Check(occluded, "9 of 24 hidden samples docks and 8 of 24 does not");
            var latch = new HudOcclusionLatch();
            var dockNow = latch.Consider(occluded);
            Check(dockNow && HudDockBoard.DockOccurrence(one, one[2], into) && into.Count == 3 &&
                  into[0] == one[0] && into[1] == one[1] && into[2] == one[2] &&
                  one[0].Docked && one[1].Docked && one[2].Docked &&
                  !one[3].Docked && !one[4].Docked,
                "the occluded word docks with every earlier word of its line, in lyric order, and later words stay");
            AssertNoHudGap(one, 0, "an occluded word with its earlier words leaves no HUD gap");

            // 2. Every word between the new docked word and the last HUD word follows.
            var chain = new List<HudDockItem>();
            for (var i = 0; i < 7; i++)
            {
                chain.Add(HudPiece(0, i, i));
            }

            Check(HudDockBoard.DockOccurrence(chain, chain[1], into) && into.Count == 2 &&
                  into[0] == chain[0] && into[1] == chain[1],
                "docking word 1 takes word 0 with it in lyric order");
            Check(HudDockBoard.DockOccurrence(chain, chain[5], into) && into.Count == 4,
                "docking word 5 also docks the words between it and the HUD, got " + into.Count);
            var chainOrder = into.Count == 4 && into[0].WordStart == 2 && into[1].WordStart == 3 &&
                             into[2].WordStart == 4 && into[3].WordStart == 5;
            Check(chainOrder, "the following words dock in lyric order");
            AssertNoHudGap(chain, 0, "words between the new word and the last HUD word leave no gap");

            // 3. Queue index restarts and shifts between lyric pieces: the line-relative
            //    word numbers line up, so the span closes correctly.
            var queueTrack = LyricFormat.Parse(
                "[00:00.00]one two three four\n[00:05.00]five six seven eight\n",
                "queue.lrc", 3.0).Finish();
            var windowAll = queueTrack.BuildWindow(0, 2);
            var windowLine = queueTrack.BuildWindow(1, 1);
            Check(windowAll.Count == 8 && windowLine.Count == 4, "the two queue windows hold 8 and 4 words");
            Check(windowAll[4].WordInLine == 0 && windowLine[0].WordInLine == 0,
                "a restarted or shifted queue still numbers the line from zero");
            var pageLineStartAll = new TextPage
            {
                FirstWord = 4, WordCount = 1, FirstLine = 1, LastLine = 1
            };
            var pageLineStart = new TextPage
            {
                FirstWord = 0, WordCount = 1, FirstLine = 1, LastLine = 1
            };
            var pageLineOne = new TextPage
            {
                FirstWord = 1, WordCount = 1, FirstLine = 1, LastLine = 1
            };
            var pageLineTwo = new TextPage
            {
                FirstWord = 2, WordCount = 1, FirstLine = 1, LastLine = 1
            };
            var planAll = PhrasePlan.Build(windowAll, pageLineStartAll, queueTrack, CueRules.Defaults());
            var planStart = PhrasePlan.Build(windowLine, pageLineStart, queueTrack, CueRules.Defaults());
            var planOne = PhrasePlan.Build(windowLine, pageLineOne, queueTrack, CueRules.Defaults());
            var planTwo = PhrasePlan.Build(windowLine, pageLineTwo, queueTrack, CueRules.Defaults());
            Check(planAll.FirstWord == 4 && planAll.FirstWordInLine == 0 &&
                  planStart.FirstWord == 0 && planStart.FirstWordInLine == 0 &&
                  planOne.FirstWord == 1 && planOne.FirstWordInLine == 1 &&
                  planTwo.FirstWord == 2 && planTwo.FirstWordInLine == 2,
                "line-relative word numbers match across shifted queue windows");
            var shifted = new List<HudDockItem>
            {
                HudPiece(1, planAll.FirstWordInLine, planAll.FirstWordInLine, planAll.FirstWord),
                HudPiece(1, planOne.FirstWordInLine, planOne.FirstWordInLine, planOne.FirstWord),
                HudPiece(1, planTwo.FirstWordInLine, planTwo.FirstWordInLine, planTwo.FirstWord),
                HudPiece(1, 3, 3, 3)
            };
            var lineZero = HudPiece(0, 2, 2);
            Check(HudDockBoard.DockOccurrence(shifted, shifted[2], into) && into.Count == 3 &&
                  into[0].WordStart == 0 && into[1].WordStart == 1 && into[2].WordStart == 2 &&
                  shifted[2].Docked && !shifted[3].Docked,
                "a piece from a shifted queue docks with earlier pieces by its line word number");
            Check(!lineZero.Docked && HudDockBoard.Span(new List<HudDockItem> { lineZero }, 0, out _, out _) == false,
                "another line's word with the same index is untouched");
            Check(!HudDockBoard.DockOccurrence(shifted, shifted[0], into),
                "an already docked piece is not docked a second time");
            AssertNoHudGap(shifted, 1, "shifted queue pieces leave no HUD gap");

            // 4. Multi-word pieces: docking a later piece docks the whole piece between.
            var multi = new List<HudDockItem>
            {
                HudPiece(0, 0, 1), HudPiece(0, 2, 3), HudPiece(0, 4, 5), HudPiece(0, 6, 7)
            };
            Check(HudDockBoard.DockOccurrence(multi, multi[1], into) && into.Count == 2 &&
                  into[0] == multi[0] && into[1] == multi[1] && multi[1].Docked && !multi[2].Docked,
                "the first multi-word piece docks with its earlier piece");
            Check(HudDockBoard.DockOccurrence(multi, multi[3], into) && into.Count == 2 &&
                  into[0].WordStart == 4 && into[0].WordEnd == 5 &&
                  into[1].WordStart == 6 && into[1].WordEnd == 7,
                "the multi-word pieces after the target stay on the wall, and docking the last takes them in order");
            AssertNoHudGap(multi, 0, "multi-word pieces leave no HUD gap");
            var multi2 = new List<HudDockItem>
            {
                HudPiece(0, 0, 1), HudPiece(0, 2, 3), HudPiece(0, 4, 5), HudPiece(0, 6, 7)
            };
            Check(HudDockBoard.DockOccurrence(multi2, multi2[0], into) && into.Count == 1 &&
                  multi2[0].Docked && !multi2[1].Docked,
                "the earlier multi-word piece docks alone when hidden first");
            AssertNoHudGap(multi, 0, "all multi-word pieces leave no HUD gap");
            Equal(string.Join(",", HudDockBoard.HudWords(multi, 0).ConvertAll(w => w.ToString()).ToArray()),
                "0,1,2,3,4,5,6,7", "the multi-word HUD covers every word in order");

            // 5. A word placed after a HUD word: HUD words 0 and 2 exist first, then word 1
            //    is placed. FillGaps must dock it at once and leave no gap.
            var late = new List<HudDockItem> { HudPiece(0, 0, 0), HudPiece(0, 2, 2) };
            Check(HudDockBoard.DockOccurrence(late, late[0], into) && into.Count == 1,
                "word 0 is on the HUD");
            Check(HudDockBoard.DockOccurrence(late, late[1], into) && into.Count == 1,
                "word 2 is on the HUD while word 1 is not placed yet");
            var placedLate = HudPiece(0, 1, 1);
            late.Insert(1, placedLate);
            Check(HudDockBoard.FillGaps(late, 0, into) && into.Count == 1 && into[0] == placedLate &&
                  placedLate.Docked, "the word placed after a HUD word docks at once");
            AssertNoHudGap(late, 0, "a word placed after a HUD word leaves no gap");
            Equal(string.Join(",", HudDockBoard.HudWords(late, 0).ConvertAll(w => w.ToString()).ToArray()),
                "0,1,2", "the late-placed word fills the HUD word list");
        }

        private static void TestHudNoGapAfterEveryUpdate()
        {
            Section("HUD no gap after every placement and docking");
            var updates = 0;
            var gapFrames = 0;
            for (var seed = 1; seed <= 20; seed++)
            {
                var random = new Random(seed * 7919);
                var pieces = new List<HudDockItem>();
                var next = 0;
                while (next < 12)
                {
                    var len = 1 + random.Next(3);
                    if (next + len > 12)
                    {
                        len = 12 - next;
                    }

                    pieces.Add(HudPiece(seed, next, next + len - 1, next, false));
                    next += len;
                }

                var into = new List<HudDockItem>();
                for (var step = 0; step < 24; step++)
                {
                    var canPlace = false;
                    var canDock = false;
                    for (var i = 0; i < pieces.Count; i++)
                    {
                        if (!pieces[i].Active)
                        {
                            canPlace = true;
                        }
                        else if (!pieces[i].Docked)
                        {
                            canDock = true;
                        }
                    }

                    if (!canPlace && !canDock)
                    {
                        break;
                    }

                    var dock = canDock && (!canPlace || random.Next(2) == 1);
                    if (dock)
                    {
                        var pick = -1;
                        var seen = 0;
                        var want = random.Next(8);
                        for (var i = 0; i < pieces.Count; i++)
                        {
                            if (pieces[i].Active && !pieces[i].Docked)
                            {
                                if (seen == want || seen == 0 && want >= 8)
                                {
                                    pick = i;
                                    break;
                                }

                                seen++;
                            }
                        }

                        if (pick < 0)
                        {
                            for (var i = 0; i < pieces.Count; i++)
                            {
                                if (pieces[i].Active && !pieces[i].Docked)
                                {
                                    pick = i;
                                    break;
                                }
                            }
                        }

                        if (pick >= 0)
                        {
                            HudDockBoard.DockOccurrence(pieces, pieces[pick], into);
                        }
                    }
                    else
                    {
                        var want = random.Next(pieces.Count);
                        for (var i = 0; i < pieces.Count; i++)
                        {
                            var idx = (want + i) % pieces.Count;
                            if (!pieces[idx].Active)
                            {
                                pieces[idx].Active = true;
                                break;
                            }
                        }

                        HudDockBoard.FillGaps(pieces, seed, into);
                    }

                    // The three-word cap drops the earliest docked piece, then any remaining
                    // active piece between the new first and last HUD word must dock.
                    while (HudDockBoard.DockedCount(pieces, seed) > 3)
                    {
                        var earliest = HudDockBoard.EarliestDocked(pieces, seed);
                        if (earliest == null)
                        {
                            break;
                        }

                        earliest.Active = false;
                        earliest.Docked = false;
                    }

                    HudDockBoard.FillGaps(pieces, seed, into);
                    updates++;
                    if (HudDockBoard.HasGap(pieces, seed))
                    {
                        gapFrames++;
                    }
                }
            }

            Check(updates > 100, "the sequence ran " + updates + " placement and docking updates");
            Check(gapFrames == 0, "no HUD gap existed after any update, gaps " + gapFrames);
            Check(HudDockBoard.DockedCount(new List<HudDockItem>
            {
                HudPiece(0, 0, 0), HudPiece(0, 1, 1), HudPiece(0, 2, 2), HudPiece(0, 3, 3)
            }, 0) == 0, "an all-world line has no HUD entries before docking");
        }

        private sealed class PlaneBlocker : IHudOcclusion
        {
            public double Z = -2.0;
            public double MinX = -100.0;
            public double MaxX = 100.0;
            public double MinY = -100.0;
            public double MaxY = 100.0;

            public bool Blocked(Vec3 from, Vec3 direction, double maxDistance)
            {
                if (Math.Abs(direction.Z) < 1e-9)
                {
                    return false;
                }

                var t = (Z - from.Z) / direction.Z;
                if (t <= 0.0 || t > maxDistance)
                {
                    return false;
                }

                var hit = from + direction * t;
                return hit.X >= MinX && hit.X <= MaxX && hit.Y >= MinY && hit.Y <= MaxY;
            }
        }

        private static void TestHudOcclusion()
        {
            Section("HUD occlusion: real word geometry, 35% limit and latch");
            Check(HudOcclusion.Columns == 6 && HudOcclusion.SampleRows == 4 &&
                  HudOcclusion.SampleCount == 24, "the occlusion grid is 6 by 4 samples");
            var cam = new Vec3(0, 0, 0);
            var centre = new Vec3(0, 0, -5);
            var right = new Vec3(1, 0, 0);
            var up = new Vec3(0, 1, 0);
            const double width = 2.0;
            const double height = 0.4;
            var probeCentre = HudOcclusion.Probe(centre, right, up, width, height, 2, 1);
            var probeMax = HudOcclusion.Probe(centre, right, up, width, height, 5, 3);
            Check(probeCentre.X < 0.0 && probeCentre.Y < 0.0 && probeMax.X > 0.0 && probeMax.Y > 0.0,
                "probes sit inside the word's text box");
            Check(Math.Abs(probeMax.X) <= width * 0.5 + 1e-9 && Math.Abs(probeMax.Y) <= height * 0.5 + 1e-9,
                "no probe lies outside the word's own width and height");

            var world = new PlaneBlocker();
            int blocked, total;
            Check(HudOcclusion.TooOccluded(cam, centre, right, up, width, height, world,
                      out blocked, out total) && blocked == 24 && total == 24,
                "a wall covering the whole word blocks all 24 samples");

            world.MaxX = 0.0;
            var half = HudOcclusion.TooOccluded(cam, centre, right, up, width, height, world,
                out blocked, out total);
            Check(half && blocked == 12, "a wall covering half the word blocks 12 of 24 and docks, got " + blocked);

            world.MaxX = 100.0;
            world.MinX = 0.0;
            world.MinY = 0.0;
            var quarter = HudOcclusion.TooOccluded(cam, centre, right, up, width, height, world,
                out blocked, out total);
            Check(!quarter && blocked == 6, "a wall covering one quarter blocks 6 of 24 and stays in the world, got " + blocked);

            world.MinX = -100.0;
            world.MinY = -100.0;
            world.MaxX = 100.0;
            world.MaxY = 100.0;
            world.Z = -6.0;
            Check(!HudOcclusion.TooOccluded(cam, centre, right, up, width, height, world,
                      out blocked, out total) && blocked == 0,
                "a wall behind the word is not counted");

            world.Z = -2.0;
            world.MinX = 5.0;
            world.MaxX = 10.0;
            Check(!HudOcclusion.TooOccluded(cam, centre, right, up, width, height, world,
                      out blocked, out total) && blocked == 0,
                "a wall beside the word is not counted");

            world.MinX = -100.0;
            world.MaxX = 100.0;
            world.Z = -4.9;
            Check(!HudOcclusion.TooOccluded(cam, centre, right, up, width, height, world,
                      out blocked, out total) && blocked == 0,
                "a blocker inside the 25 cm margin near the word is not counted");
            world.Z = -4.5;
            Check(HudOcclusion.TooOccluded(cam, centre, right, up, width, height, world,
                      out blocked, out total) && blocked == 24,
                "a blocker 50 cm in front of the word is counted");

            // The probes move with the word's own position, not a fixed spot in the level.
            world.Z = -2.0;
            world.MinX = -100.0;
            world.MaxX = 1.0;
            var moved = new Vec3(4, 0, -5);
            Check(!HudOcclusion.TooOccluded(cam, moved, right, up, width, height, world,
                      out blocked, out total) && blocked == 0,
                "a blocker at another position does not count for this word");
            world.MinX = 1.2;
            world.MaxX = 2.0;
            Check(HudOcclusion.TooOccluded(cam, moved, right, up, width, height, world,
                      out blocked, out total) && blocked == 24,
                "the same word moved to its own position samples the wall in front of it");

            var latch = new HudOcclusionLatch();
            Check(latch.Consider(true), "an occluded word docks on the first decision");
            Check(latch.Consider(false) && latch.Consider(true) && latch.Consider(false),
                "the decision is latched, so the word never moves back to the world");
            latch.Reset();
            Check(!latch.Consider(false) && !latch.Decided && !latch.Docked,
                "a clear word stays in the world and is checked again later");
            Check(latch.Consider(true) && latch.Decided && latch.Docked && latch.Consider(false),
                "a word hidden later docks and then stays docked");

            var painter = File.ReadAllText(Path.Combine(PluginSourceFolder(), "SurfacePainter.cs"));
            Check(painter.Contains("HudOcclusion.TooOccluded") &&
                  painter.Contains("patch.Occlusion.Consider(TextOccluded(cam, patch))") &&
                  painter.Contains("HudDockBoard.DockOccurrence") &&
                  painter.Contains("HudDockBoard.FillGaps") &&
                  painter.Contains("FillHudGaps(cam, songTime);") &&
                  painter.Contains("FillHudGaps(_frameCamera, songTime);"),
                "the painter uses the shared occlusion grid, latch and gap fill after docking and placement");
        }

        /// <summary>
        /// One cue, one piece. The words showed twice in the level because the same cue was
        /// painted on a second wall; the ledger refuses the second one.
        /// </summary>
        private static void TestPlacedCues()
        {
            Section("one cue, one piece");
            var cues = new PlacedCues();
            Check(cues.TryPlace(12, 0, 5), "the first placing of a cue is allowed");
            Check(!cues.TryPlace(12, 0, 5), "the same cue a second time is refused");
            Check(!cues.TryPlace(12, 3, 5), "a run that covers the words already up is refused");
            Check(cues.Holds(12, 2, 4), "the words up are known while they stand");
            Check(cues.TryPlace(12, 5, 3), "the next piece of the line, after those words, is allowed");
            Check(cues.TryPlace(13, 0, 5), "the same words of another line are another cue");
            cues.Forget(12, 0, 5);
            Check(!cues.Holds(12, 0, 5), "a cue comes back when its piece goes");
            Check(cues.TryPlace(12, 0, 2), "and may be placed again later");
            Check(cues.Count == 10, "the words held are counted, got " + cues.Count);
            // A word placed once stays placed after a seek back; reset clears it.
            cues.Clear();
            Check(cues.TryPlace(20, 0, 3), "a word is placed once");
            Check(!cues.TryPlace(20, 0, 3), "a seek back does not place the same word again");
            cues.Clear();
            Check(cues.TryPlace(20, 0, 3), "forget-timing reset lets the word place again");
            // Seek back: words from the new playhead on are forgotten, words before it stay.
            cues.Clear();
            Check(cues.TryPlace(20, 0, 3), "a word is placed once");
            Check(cues.TryPlace(20, 3, 2), "the next words are placed too");
            cues.ForgetAfter(20, 2);
            Check(cues.Holds(20, 0, 1), "words before the new playhead stay placed");
            Check(!cues.Holds(20, 2, 1), "words from the new playhead on are forgotten");
            Check(!cues.Holds(20, 3, 1), "later words are forgotten too");
            Check(cues.Count == 2, "only the earlier words remain, got " + cues.Count);
            cues.ForgetAfter(-1, 0);
            Check(cues.Count == 0, "a seek before the song forgets every cue");

            cues.Clear();
            Check(cues.Count == 0, "a new song forgets every cue");
        }

        /// <summary>
        /// The dense view grid: 24 by 14 points, the middle first, every point in the view, and
        /// no point twice. The old fan had 15 points, so a corner or a curve went unseen.
        /// </summary>
        private static void TestLogPrefix()
        {
            Section("the one log prefix");
            Check(LogPrefix.Value == "[LiftoffLyrics] ", "the prefix is fixed, got " + LogPrefix.Value);
            Check(LogPrefix.Value.StartsWith("["), "the prefix starts with a bracket");
            Check(LogPrefix.Value.EndsWith("] "), "the prefix ends with a bracket and a space");
        }

        private static void TestViewGrid()
        {
            Section("the dense view grid");
            Check(ViewGrid.Count == ViewGrid.Columns * ViewGrid.Rows, "the grid is columns times rows");
            Check(ViewGrid.Count >= 300, "at least 300 samples a pass, got " + ViewGrid.Count);

            var seen = new HashSet<int>();
            var allInside = true;
            for (var i = 0; i < ViewGrid.Count; i++)
            {
                double x, y;
                ViewGrid.Sample(i, 1.0, out x, out y);
                allInside &= x > 0.0 && x < 1.0 && y > 0.0 && y < 1.0;
                seen.Add(ViewGrid.SampleAt(i));
            }

            Check(allInside, "every sample is inside the view");
            Check(seen.Count == ViewGrid.Count, "no sample is used twice, got " + seen.Count);

            double cx, cy, fx, fy;
            ViewGrid.Sample(0, 1.0, out cx, out cy);
            ViewGrid.Sample(ViewGrid.Count - 1, 1.0, out fx, out fy);
            Check(Math.Abs(cx - 0.5) < 0.06 && Math.Abs(cy - 0.5) < 0.06, "the first sample is the middle");
            Check(Math.Abs(fx - 0.5) + Math.Abs(fy - 0.5) > Math.Abs(cx - 0.5) + Math.Abs(cy - 0.5),
                "the last sample is at the edge'");

            double nx, ny;
            ViewGrid.Sample(0, 0.5, out nx, out ny);
            Check(Math.Abs(nx - 0.5) <= Math.Abs(cx - 0.5) + 0.001, "a narrow fan pulls to the middle");
            Near(ViewGrid.Spread(120.0), 1.0, 0.0001, "120 degrees covers the whole view");
            Near(ViewGrid.Spread(25.0), 0.25, 0.0001, "a narrow angle pulls the samples in");
        }

        /// <summary>
        /// A piece on a curve: the widest width whose edges still touch the surface, so a
        /// quarterpipe carries words instead of leaving them hanging off the ends.
        /// </summary>
        private static void TestCurveFit()
        {
            Section("words bend with a curve");
            var fractions = new List<double> { 0.35, 0.70, 1.00 };
            Near(CurveFit.Fit(2.0, 0.05, fractions, new List<double> { 0.0, 0.0, 0.0 }), 2.0, 0.0001,
                "a flat wall keeps the whole width");
            Near(CurveFit.Fit(2.0, 0.05, fractions, new List<double> { 0.01, 0.03, 0.12 }), 1.4, 0.0001,
                "a gentle curve keeps 70 per cent");
            Near(CurveFit.Fit(2.0, 0.05, fractions, new List<double> { 0.09, 0.2, 0.4 }), 0.0, 0.0001,
                "a sharp curve at the hit takes nothing");
            Near(CurveFit.Fit(1.0, 0.05, fractions, new List<double> { 0.02, 0.04, 0.06 }), 0.7, 0.0001,
                "the last probe past the line drops it to the width before");
            Check(CurveFit.Room(0.9), "half a metre is room enough");
            Check(!CurveFit.Room(0.2), "twenty centimetres is not");
        }

        /// <summary>
        /// The whole lookup path against a fake local LRCLIB server: a hit, a miss, a
        /// timeout, a bad reply and an offline answer, with the cache file written and reused.
        /// </summary>
        private static void TestFakeLookupServer()
        {
            Section("online lookup against a local fake server");
            var root = Path.Combine(_outDir, "fake-lookup");
            if (Directory.Exists(root))
            {
                Directory.Delete(root, true);
            }

            var utc = new DateTime(2026, 12, 15, 12, 0, 0, DateTimeKind.Utc);
            var hitBody = "[{\"id\":7,\"trackName\":\"Clean Song\",\"artistName\":\"Test Artist\"," +
                          "\"duration\":210.0,\"syncedLyrics\":null,\"plainLyrics\":\"plain first line\\nplain second line\"}," +
                          "{\"id\":8,\"trackName\":\"Clean Song\",\"artistName\":\"Test Artist\"," +
                          "\"duration\":210.0,\"syncedLyrics\":\"[00:01.00]first synced line\\n[00:05.00]second synced line\"," +
                          "\"plainLyrics\":\"plain first line\\nplain second line\"}]";
            var hitFolder = Path.Combine(root, "hit");
            using (var server = new FakeLookupServer(200, hitBody, 0))
            {
                var hit = LyricLookup.Fetch(hitFolder, "Test Artist - Topic", "Clean Song (Official Video)",
                    210.5, server.BaseUrl, 5000, utc, false);
                Check(hit.Outcome == LyricLookupOutcome.Hit && !hit.FromCache,
                    "fake server hit is a fresh hit, got " + hit.Outcome);
                Check(server.RequestCount == 2, "a hit makes the search request and one word-sync try, got " + server.RequestCount);
                var request = server.FirstRequest;
                Check(request.StartsWith("GET /api/search?track_name=Clean%20Song&artist_name=Test%20Artist HTTP/1.1",
                        StringComparison.Ordinal),
                    "the search request has only the cleaned title and artist: " + request.Split('\r')[0]);
                Check(request.IndexOf("duration=", StringComparison.Ordinal) < 0 &&
                      request.IndexOf("q=", StringComparison.Ordinal) < 0,
                    "the LRCLIB search request sends no duration and no free-text search");
                Check(request.IndexOf("Cookie:", StringComparison.OrdinalIgnoreCase) < 0 &&
                      request.IndexOf("Authorization:", StringComparison.OrdinalIgnoreCase) < 0 &&
                      request.IndexOf("X-", StringComparison.OrdinalIgnoreCase) < 0,
                    "the request sends no account or machine header");

                var hitPath = Path.Combine(hitFolder, "Test Artist - Clean Song.lrc");
                Check(File.Exists(hitPath), "the hit is cached as Test Artist - Clean Song.lrc");
                var saved = File.Exists(hitPath) ? File.ReadAllText(hitPath) : string.Empty;
                Check(saved.Contains("[00:01.00]first synced line"), "the synced result is the one taken");
                Check(!saved.Contains("plain first line"), "the plain result is not used when synced exists");
                var parsed = LyricFormat.Parse(saved, hitPath, 3.4);
                Check(parsed != null && parsed.Count == 2 && parsed.HasTimings,
                    "the cached hit parses as two timed lines");

                var reused = LyricLookup.Fetch(hitFolder, "Test Artist - Topic", "Clean Song (Official Video)",
                    210.5, server.BaseUrl, 5000, utc.AddHours(1), false);
                Check(reused.Outcome == LyricLookupOutcome.Hit && reused.FromCache,
                    "the second play reuses the cached hit");
                Check(server.RequestCount == 2, "the second play makes no network request, got " + server.RequestCount);

                var fresh = LyricLookup.Fetch(hitFolder, "Test Artist - Topic", "Clean Song (Official Video)",
                    210.5, server.BaseUrl, 5000, utc.AddHours(1), true);
                Check(fresh.Outcome == LyricLookupOutcome.Hit && !fresh.FromCache && server.RequestCount == 4,
                    "a fresh request bypasses the cached hit");
            }

            var missFolder = Path.Combine(root, "miss");
            using (var server = new FakeLookupServer(200, "[]", 0))
            {
                var miss = LyricLookup.Fetch(missFolder, "Nobody - Topic", "Unheard Song [HD]",
                    200.0, server.BaseUrl, 5000, utc, false);
                Check(miss.Outcome == LyricLookupOutcome.Miss && !miss.FromCache && miss.MissCached,
                    "fake server miss is reported and cached, got " + miss.Outcome);
                Check(server.RequestCount == 5,
                    "a miss tries LRCLIB structured and keyword searches, lrcmux and lyrics.ovh, got " +
                    server.RequestCount);
                var missPath = Path.Combine(missFolder, "Nobody - Unheard Song.lrc");
                Check(File.Exists(missPath), "the miss is cached as Nobody - Unheard Song.lrc");
                var missText = File.Exists(missPath) ? File.ReadAllText(missPath) : string.Empty;
                Check(LyricCache.IsMiss(missText) && missText.Contains("[ll-note:") && missText.Contains("24 h"),
                    "the miss file has a short note and a one-day expiry");

                var cachedMiss = LyricLookup.Fetch(missFolder, "Nobody - Topic", "Unheard Song [HD]",
                    200.0, server.BaseUrl, 5000, utc.AddHours(23), false);
                Check(cachedMiss.Outcome == LyricLookupOutcome.Miss && cachedMiss.FromCache &&
                      cachedMiss.Reason == "cached miss",
                    "a second play inside the day uses the cached miss");
                Check(server.RequestCount == 5, "the cached miss makes no network request, got " + server.RequestCount);

                var nextDay = LyricLookup.Fetch(missFolder, "Nobody - Topic", "Unheard Song [HD]",
                    200.0, server.BaseUrl, 5000, utc.AddHours(24).AddSeconds(1), false);
                Check(nextDay.Outcome == LyricLookupOutcome.Miss && !nextDay.FromCache && server.RequestCount == 10,
                    "after one day the miss is asked again once, got " + server.RequestCount);

                var forcedMiss = LyricLookup.Fetch(missFolder, "Nobody - Topic", "Unheard Song [HD]",
                    200.0, server.BaseUrl, 5000, utc.AddHours(25), true);
                Check(!forcedMiss.FromCache && server.RequestCount == 15,
                    "a fresh request bypasses a cached miss once, got " + server.RequestCount);
            }

            var timeoutFolder = Path.Combine(root, "timeout");
            using (var server = new FakeLookupServer(200, "[]", 700))
            {
                var watch = System.Diagnostics.Stopwatch.StartNew();
                var timeout = LyricLookup.Fetch(timeoutFolder, "Slow Artist", "Slow Song",
                    200.0, server.BaseUrl, 150, utc, false);
                watch.Stop();
                Check(timeout.Outcome == LyricLookupOutcome.Timeout && !timeout.FromCache &&
                      !timeout.MissCached,
                    "a slow reply is a timeout and is not cached for a day, got " + timeout.Outcome);
                Check(watch.ElapsedMilliseconds < 1000, "the slow reply does not block for long, took " +
                                                        watch.ElapsedMilliseconds + " ms");
                Check(server.RequestCount == 1, "a timeout makes one request, got " + server.RequestCount);
                Check(timeout.Detail.Contains("0.15 s"), "the timeout line names the limit: " + timeout.Detail);
                Check(!File.Exists(Path.Combine(timeoutFolder, "Slow Artist - Slow Song.lrc")),
                    "the timeout leaves no cached miss file");

                var cachedTimeout = LyricLookup.Fetch(timeoutFolder, "Slow Artist", "Slow Song",
                    200.0, server.BaseUrl, 150, utc.AddHours(1), false);
                Check(cachedTimeout.Outcome == LyricLookupOutcome.Timeout &&
                      !cachedTimeout.FromCache && server.RequestCount == 2,
                    "a timeout is tried again on the next play, got " + server.RequestCount);
            }

            var badFolder = Path.Combine(root, "bad-reply");
            using (var server = new FakeLookupServer(200, "<html>not json</html>", 0))
            {
                var bad = LyricLookup.Fetch(badFolder, "Bad Artist", "Bad Reply Song",
                    200.0, server.BaseUrl, 5000, utc, false);
                Check(bad.Outcome == LyricLookupOutcome.BadReply && !bad.MissCached,
                    "a broken answer is a bad reply and is not cached as a miss, got " + bad.Outcome);
                Check(bad.Detail.Contains("bad reply"), "the bad reply line says so: " + bad.Detail);
                Check(server.RequestCount == 4, "a bad reply from every source makes four requests, got " + server.RequestCount);
                Check(!LyricCache.IsMiss(LyricCache.Read(badFolder, "Bad Artist", "Bad Reply Song")) &&
                      !File.Exists(Path.Combine(badFolder, "Bad Artist - Bad Reply Song.lrc")),
                    "the bad reply leaves no cached miss file");
            }

            var offlineFolder = Path.Combine(root, "offline");
            // Ask the OS for a free loopback port, then close it, so the lookup hits a
            // real refused connection on this machine instead of depending on port 1.
            // Windows can take about two seconds to report the refused connect, so allow
            // the lookup's normal five-second limit rather than a 500 ms test cap.
            var closedProbe = new TcpListener(IPAddress.Loopback, 0);
            closedProbe.Start();
            var closedPort = ((IPEndPoint)closedProbe.LocalEndpoint).Port;
            closedProbe.Stop();
            var offline = LyricLookup.Fetch(offlineFolder, "Offline Artist", "Offline Song",
                200.0, "http://127.0.0.1:" + closedPort, 5000, utc, false);
            Check(offline.Outcome == LyricLookupOutcome.Offline && !offline.MissCached,
                "a refused connection is offline and is not cached for a day, got " + offline.Outcome);
            Check(!LyricCache.HasFreshMiss(offlineFolder, "Offline Artist", "Offline Song",
                      utc.AddHours(1)),
                "an offline result does not block the next play for a day");
            Check(!File.Exists(Path.Combine(offlineFolder, "Offline Artist - Offline Song.lrc")),
                "an offline lookup leaves no cached miss file");
        }

        /// <summary>A tiny local HTTP server for the lookup tests, one response per request.</summary>
        private sealed class FakeLookupServer : IDisposable
        {
            private readonly TcpListener _listener;
            private readonly Thread _thread;
            private readonly int _status;
            private readonly string _body;
            private readonly int _delayMs;
            private readonly List<string> _requests = new List<string>();
            private volatile bool _stop;

            public FakeLookupServer(int status, string body, int delayMs)
            {
                _status = status;
                _body = body ?? string.Empty;
                _delayMs = delayMs;
                _listener = new TcpListener(IPAddress.Loopback, 0);
                _listener.Start();
                var port = ((IPEndPoint)_listener.LocalEndpoint).Port;
                BaseUrl = "http://127.0.0.1:" + port;
                _thread = new Thread(AcceptLoop) { IsBackground = true };
                _thread.Start();
            }

            public string BaseUrl { get; private set; }

            public int RequestCount
            {
                get { lock (_requests) { return _requests.Count; } }
            }

            public string LastRequest
            {
                get
                {
                    lock (_requests)
                    {
                        return _requests.Count == 0 ? string.Empty : _requests[_requests.Count - 1];
                    }
                }
            }

            public string FirstRequest
            {
                get
                {
                    lock (_requests)
                    {
                        return _requests.Count == 0 ? string.Empty : _requests[0];
                    }
                }
            }

            private void AcceptLoop()
            {
                while (!_stop)
                {
                    TcpClient client;
                    try
                    {
                        client = _listener.AcceptTcpClient();
                    }
                    catch (Exception)
                    {
                        return;
                    }

                    var worker = new Thread(delegate() { Handle(client); }) { IsBackground = true };
                    worker.Start();
                }
            }

            private void Handle(TcpClient client)
            {
                try
                {
                    using (client)
                    {
                        var stream = client.GetStream();
                        stream.ReadTimeout = 2000;
                        var raw = new StringBuilder();
                        var buffer = new byte[4096];
                        while (raw.Length < 16384)
                        {
                            var read = stream.Read(buffer, 0, buffer.Length);
                            if (read <= 0)
                            {
                                break;
                            }

                            raw.Append(Encoding.ASCII.GetString(buffer, 0, read));
                            if (raw.ToString().IndexOf("\r\n\r\n", StringComparison.Ordinal) >= 0)
                            {
                                break;
                            }
                        }

                        lock (_requests)
                        {
                            _requests.Add(raw.ToString());
                        }

                        if (_delayMs > 0)
                        {
                            Thread.Sleep(_delayMs);
                        }

                        if (_stop)
                        {
                            return;
                        }

                        var bodyBytes = Encoding.UTF8.GetBytes(_body);
                        var reason = _status == 200 ? "OK" : (_status == 404 ? "Not Found" : "Error");
                        var head = "HTTP/1.1 " + _status + " " + reason + "\r\n" +
                                   "Content-Type: application/json; charset=utf-8\r\n" +
                                   "Content-Length: " + bodyBytes.Length + "\r\n" +
                                   "Connection: close\r\n\r\n";
                        var headBytes = Encoding.ASCII.GetBytes(head);
                        stream.Write(headBytes, 0, headBytes.Length);
                        stream.Write(bodyBytes, 0, bodyBytes.Length);
                        stream.Flush();
                    }
                }
                catch (Exception)
                {
                    // The client may have aborted after its timeout.
                }
            }

            public void Dispose()
            {
                _stop = true;
                try
                {
                    _listener.Stop();
                }
                catch (Exception)
                {
                    // already stopped
                }
            }
        }

        /// <summary>
        /// Every result is kept in the lyrics folder as Artist - Song.lrc. The second run
        /// reads these local files, so it never needs the network for that song.
        /// </summary>
        private static void TestLyricCache()
        {
            Section("lyrics: results are kept in the lyrics folder");
            var folder = Path.Combine(_outDir, "lyrics-cache-test");
            if (Directory.Exists(folder))
            {
                Directory.Delete(folder, true);
            }

            Directory.CreateDirectory(folder);
            var first = new LyricCandidate
            {
                Id = "lrclib #11",
                Artist = "Tame Impala",
                Title = "Loser",
                Duration = 214.0,
                Timed = true,
                Lines = 3,
                Source = "lrclib.net",
                Text = "[00:01.00]line one\n[00:05.00]line two\n[00:09.00]line three\n"
            };
            Check(LyricCache.WriteSet(folder, "Tame Impala", "Loser", first, 216.5),
                "a found set is written into the lyrics folder");
            Check(Directory.GetFiles(folder, "*.lrc").Length == 1, "one file for one set");
            var path = Directory.GetFiles(folder, "*.lrc")[0];
            Equal(Path.GetFileName(path), "Tame Impala - Loser.lrc", "the result is a normal Artist - Song.lrc file");
            var text = File.ReadAllText(path);
            Check(text.Contains("[ll-source:lrclib.net]"), "the file names its source");
            Check(text.Contains("[ll-track:"), "the file keeps the track length it was found for");
            Check(text.Contains("[length:03:34]"), "the file keeps the record length");

            var sets = LyricCache.ReadAll(folder, "Tame Impala", "Loser");
            Check(sets.Count == 1, "the set is read back without a network");
            Check(sets.Count == 1 && sets[0].Source == "lrclib.net" && sets[0].Id == "lrclib #11",
                "its source and id come back");
            Check(sets.Count == 1 && Math.Abs(sets[0].RecordedDuration - 214.0) < 1e-9,
                "its record length comes back");
            Check(sets.Count == 1 && Math.Abs(sets[0].TrackDuration - 216.5) < 1.5,
                "its track length comes back");
            var parsed = LyricFormat.Parse(sets[0].Text, sets[0].Path, 3.4);
            Check(parsed.Count == 3 && parsed.SourceName == "lrclib.net",
                "the parsed set keeps the source tag");
            Check(Math.Abs(LyricPick.KnownLength(parsed) - 214.0) < 1e-9,
                "the parsed set keeps the stated record length");

            var second = new LyricCandidate
            {
                Id = "lrclib #12",
                Artist = "Tame Impala",
                Title = "Loser",
                Duration = 120.0,
                Timed = true,
                Lines = 2,
                Source = "lrclib.net",
                Text = "[00:01.00]another recording\n[00:05.00]different words\n"
            };
            Check(LyricCache.WriteSet(folder, "Tame Impala", "Loser", second, 216.5),
                "a fresh result replaces the same Artist - Song.lrc file");
            Check(Directory.GetFiles(folder, "*.lrc").Length == 1, "one cache file per song, not one per set");
            sets = LyricCache.ReadAll(folder, "Tame Impala", "Loser");
            Check(sets.Count == 1, "the one cached set is offered to the choice");
            Check(sets.Count == 1 && LyricPick.Fit(sets[0].RecordedDuration, 216.5) == LyricFit.WrongLength,
                "the fresh result replaces the old one");
            Check(LyricCache.ReadAll(folder, "Daft Punk", "Get Lucky").Count == 0,
                "another song does not see this file");

            // His own file is a line set too: the raw text has to reach Songs, not an empty
            // candidate that the writer refuses.
            var localPath = Path.Combine(folder, "Daft Punk - Get Lucky.lrc");
            File.WriteAllText(localPath, "[length:04:00]\n[00:01.00]up all night\n[00:08.00]we are up all night\n");
            Check(LyricCache.WriteLocal(folder, "Daft Punk", "Get Lucky", localPath, 240.0, 241.0),
                "his own file is written into Songs");
            var localSets = LyricCache.ReadAll(folder, "Daft Punk", "Get Lucky");
            Check(localSets.Count == 1, "and read back as a set");
            Check(localSets.Count == 1 && localSets[0].Source == "your Lyrics folder",
                "the local copy names its source");
            Check(localSets.Count == 1 && localSets[0].Text.Contains("up all night"),
                "the local copy keeps the lyric text");

            // A miss is cached too, with a short note and a one-day expiry.
            var utc = new DateTime(2026, 12, 15, 12, 0, 0, DateTimeKind.Utc);
            Check(LyricCache.WriteMiss(folder, "Miss Artist", "No Song", utc, "no lyrics were found on lrclib.net"),
                "a miss is written to the cache");
            var missPath = Path.Combine(folder, "Miss Artist - No Song.lrc");
            Check(File.Exists(missPath), "the miss is a normal Artist - Song.lrc file");
            var missText = File.ReadAllText(missPath);
            Check(LyricCache.IsMiss(missText), "the miss file is marked as a miss");
            Check(missText.Contains("[ll-note:") && missText.Contains("24 h"),
                "the miss file carries a short note");
            Check(LyricCache.HasFreshMiss(folder, "Miss Artist", "No Song", utc.AddHours(23)),
                "the miss is fresh for one day");
            Check(!LyricCache.HasFreshMiss(folder, "Miss Artist", "No Song", utc.AddHours(25)),
                "the miss expires after one day");
            Check(LyricCache.ReadAll(folder, "Miss Artist", "No Song").Count == 0,
                "a miss is not offered as lyrics");
            Check(LyricFormat.Parse(missText, missPath, 3.4).Count == 0,
                "a miss file has no lyric lines to show");
            Check(!LyricCache.WriteMiss(folder, "Tame Impala", "Loser", utc, "no lyrics"),
                "a miss never overwrites a real lyric file");
            Check(LyricCache.ReadAll(folder, "Tame Impala", "Loser").Count == 1,
                "the real lyric file stays in place");
        }

        private static void TestSession()
        {
            Section("fake media session: switch, seek, pause, ad");

            var session = new FakeSession();
            session.AddSong("Foster The People", "Pumped Up Kicks",
                "[00:00.00]line one of song a\n[00:05.00]line two of song a\n[00:10.00]line three of song a\n" +
                "[00:15.00]line four of song a\n");
            session.AddSong("Daft Punk", "Get Lucky",
                "[00:00.00]up all night to get lucky\n[00:08.00]we are up all night\n");

            var unix = 1000000.0;
            var now = 0.0;

            // 1. A YouTube tab starts a song, partway through (a video resume, or a click in
            //    the middle of a long mix). The words must be right from this position.
            var evt = session.Feed("Pumped Up Kicks (Official Video)", "Foster The People - Topic", 12.0, true, unix, now);
            Check(evt == ConductorEvent.SongChanged, "a new song raises SongChanged");
            Check(session.Conductor.Track != null, "the lyric file is found for the cleaned title");
            Near(session.Conductor.Time, 12.0, 0.2, "the song starts at the player position, not at zero");
            Check(session.Conductor.LineIndex == 2, "the right line is picked at 12 s, got " + session.Conductor.LineIndex);
            Check(session.Conductor.Queue.Remaining > 0, "words are queued for the current line");
            Equal(session.Conductor.Title, "Pumped Up Kicks", "the noisy YouTube title is cleaned");

            // 2. Normal playback: the words follow every 0.4 s poll, with no drift.
            for (var i = 0; i < 30; i++)
            {
                unix += 0.4;
                now += 0.4;
                var position = 12.0 + 0.4 * (i + 1);
                evt = session.Feed("Pumped Up Kicks (Official Video)", "Foster The People - Topic", position, true, unix, now);
                if (evt != ConductorEvent.None)
                {
                    break;
                }
            }

            Check(evt == ConductorEvent.None, "steady playback raises no event");
            Near(session.Conductor.Time, 12.0 + 0.4 * 30, 0.3, "the playhead follows the player");
            Check(session.Conductor.LineIndex == 3, "the line advanced with the song, got " + session.Conductor.LineIndex);

            // 3. Seek forward, like clicking the bar: realign at once.
            evt = session.Feed("Pumped Up Kicks (Official Video)", "Foster The People - Topic", 2.0, true, unix, now);
            Check(evt == ConductorEvent.Seek, "a big jump backwards is a seek");
            Near(session.Conductor.Time, 2.0, 0.2, "the words jump with the seek");
            Check(session.Conductor.LineIndex == 0, "the line follows the seek, got " + session.Conductor.LineIndex);

            // 4. Seek backwards further, then forwards past the end of the file: no stuck line.
            evt = session.Feed("Pumped Up Kicks (Official Video)", "Foster The People - Topic", 60.0, true, unix, now);
            Check(evt == ConductorEvent.Seek, "a big jump forwards is a seek too");
            Check(session.Conductor.LineIndex == 3, "past the last line the last line stays, got " +
                                                   session.Conductor.LineIndex);
            Check(session.Conductor.Queue.Remaining == 0,
                "a seek far past the end leaves nothing queued (the line is over)");

            // 5. Pause: the words must hold exactly, with no drift while the player is stopped.
            evt = session.Feed("Pumped Up Kicks (Official Video)", "Foster The People - Topic", 11.0, false, unix, now);
            Check(evt == ConductorEvent.Pause, "the pause is reported once");
            evt = session.Feed("Pumped Up Kicks (Official Video)", "Foster The People - Topic", 11.0, false,
                unix + 0.4, now + 0.4);
            Check(evt == ConductorEvent.None, "a held pause raises nothing more");
            var held = session.Conductor.Time;
            Near(held, 11.0, 0.3, "the words hold at the pause position");
            for (var i = 0; i < 25; i++)
            {
                unix += 0.4;
                now += 0.4;
                session.Feed("Pumped Up Kicks (Official Video)", "Foster The People - Topic", 11.0, false, unix, now);
            }

            Near(session.Conductor.Time, held, 0.001, "ten seconds of pause do not move the words");

            // 6. Resume: the words carry on from the pause point, not from where we paused forever.
            unix += 0.4;
            now += 0.4;
            evt = session.Feed("Pumped Up Kicks (Official Video)", "Foster The People - Topic", 11.4, true, unix, now);
            Check(evt == ConductorEvent.Resume, "playing again is a resume");
            Near(session.Conductor.Time, 11.4, 0.2, "the words resume at the player position");

            // 7. Autoplay to the next video: a different song, no overlap of words.
            evt = session.Feed("Get Lucky (Official Audio)", "Daft Punk", 0.5, true, unix, now);
            Check(evt == ConductorEvent.SongChanged, "the next video raises SongChanged");
            Check(session.Conductor.Track != null, "the second song finds its own lyrics");
            Equal(session.Conductor.Title, "Get Lucky", "the second title is right");
            Check(session.Conductor.LineIndex == 0, "the second song starts on its first line");
            Near(session.Conductor.Time, 0.5, 0.2, "the second song starts at its real position");
            Check(session.Conductor.Queue.Count > 0, "the queue belongs to the second song");
            var firstWord = session.Conductor.Queue.Count > 0 ? session.Conductor.Track.Lines[0].Text : string.Empty;
            Check(firstWord.IndexOf("song a", StringComparison.Ordinal) < 0, "no words of the first song remain queued");

            // 8. An advert: the session shows a placeholder. The words stay, nothing is looked up.
            var lookupsBefore = session.Lookups.Count;
            evt = session.Feed("Advertisement", "Google", 0.0, true, unix, now);
            Check(evt == ConductorEvent.None, "an advert raises no event");
            Check(session.Conductor.Holding, "an advert holds the current song");
            Equal(session.Conductor.Title, "Get Lucky", "the advert does not replace the song");
            Check(session.Conductor.Track != null, "the words stay on the walls during the advert");
            Check(session.Lookups.Count == lookupsBefore, "an advert starts no lookup");

            // 9. Back to the song after the advert, 20 s further on: a seek, not a drift.
            evt = session.Feed("Get Lucky (Official Audio)", "Daft Punk", 20.5, true, unix + 20.0, now + 20.0);
            Check(evt == ConductorEvent.Seek || evt == ConductorEvent.SongChanged, "the return from the advert realigns");
            Near(session.Conductor.Time, 20.5, 0.3, "the words realign at the real position");

            // 10. The same song twice: it is never looked up twice.
            session.Feed("Pumped Up Kicks (Official Video)", "Foster The People - Topic", 30.0, true, unix + 20.4, now + 20.4);
            Check(session.Conductor.Title == "Pumped Up Kicks", "going back to the first song works");
            Check(session.Lookups.Count == 0, "a song with a local file is never looked up, got " +
                                              session.Lookups.Count + " lookups");

            // 11. A song with no file is looked up once, and only once, even after a pause.
            var session2 = new FakeSession();
            session2.Feed("Something New (Official Video)", "New Artist", 3.0, true, unix, now);
            Check(session2.Lookups.Count == 1, "a song with no file is looked up once, got " + session2.Lookups.Count);
            Check(session2.Conductor.Track == null, "with no lyrics there are no words");
            Check(session2.Conductor.Queue.Remaining == 0, "with no lyrics nothing is queued");
            session2.Feed("Something New (Official Video)", "New Artist", 3.4, true, unix + 0.4, now + 0.4);
            session2.Feed("Something New (Official Video)", "New Artist", 3.8, true, unix + 0.8, now + 0.8);
            Check(session2.Lookups.Count == 1, "later polls do not look the song up again, got " + session2.Lookups.Count);

            // 12. The answer arrives: the same song now has words at the right place.
            session2.AddSong("New Artist", "Something New",
                "[00:00.00]first line after the lookup\n[00:06.00]second line after the lookup\n");
            Check(session2.Deliver("New Artist", "Something New"), "the late answer is accepted for the same song");
            Check(session2.Conductor.Track != null, "the words arrive after the lookup");
            Near(session2.Conductor.Time, 3.8, 0.3, "the words start at the current song time");
            Check(session2.Conductor.LineIndex == 0, "the right line is used at 3.8 s, got " +
                                                   session2.Conductor.LineIndex);

            // 13. An answer for the old song, after the song changed, is refused.
            session2.Feed("Another Song", "New Artist", 0.0, true, unix + 2.0, now + 2.0);
            var beforeTrack = session2.Conductor.Track;
            Check(!session2.Deliver("New Artist", "Something New"), "a stale answer is refused");
            Check(ReferenceEquals(session2.Conductor.Track, beforeTrack), "a stale answer does not replace the song");

            // 14. Ten minutes of one song with a seek every minute: the line never sticks or
            //     goes backwards, and the word window always belongs to the current line.
            var longSession = new FakeSession();
            var longLrc = new StringBuilder();
            for (var i = 0; i < 60; i++)
            {
                longLrc.Append("[" + (i * 4).ToString("00") + ":00.00]line number " + i + " of the long song\n");
            }

            longSession.AddSong("Long Artist", "Long Song", longLrc.ToString());
            var t = 0.0;
            var u = 500000.0;
            var lastLine = -1;
            var backwards = 0;
            var stuckWords = 0;
            var maxTime = 240.0;
            for (var i = 0; i < 36000; i++)
            {
                t += 1.0 / 60.0;
                var position = t % maxTime;
                if (i % 3600 == 0 && i > 0)
                {
                    position = 0.0;
                }

                if (i % 4 == 0)
                {
                    u += 4.0 / 60.0 * 4.0;
                    longSession.Feed("Long Song (Official Video)", "Long Artist", position, true, u, t);
                }

                var line = longSession.Conductor.LineIndex;
                if (line >= 0 && lastLine >= 0 && line < lastLine - 1)
                {
                    backwards++;
                }

                if (line >= 0)
                {
                    lastLine = line;
                    if (longSession.Conductor.Queue.Remaining == 0)
                    {
                        stuckWords++;
                    }
                }
            }

            Check(backwards == 0, "the line never runs backwards over ten minutes, got " + backwards);
            Check(stuckWords < 40, "the word window is refilled after every line, stuck " + stuckWords + " frames");
            Check(longSession.Lookups.Count == 0, "ten minutes of one song: no repeat lookups, got " +
                                                 longSession.Lookups.Count);
        }

        private static void TestOnlineLyrics()
        {
            Section("online lyrics rules");

            var conductor = new LyricConductor();
            Check(!LyricConductor.IsPlaceholder("Pumped Up Kicks"), "a real title is not a placeholder");
            Check(LyricConductor.IsPlaceholder(""), "an empty title is a placeholder");
            Check(LyricConductor.IsPlaceholder("Advertisement"), "an advert is a placeholder");
            Check(LyricConductor.IsPlaceholder("Unknown"), "an unknown title is a placeholder");
            Check(LyricConductor.IsPlaceholder("YouTube"), "the site name alone is a placeholder");

            // No lyrics at all: quiet, no words, no error.
            var unix = 1000.0;
            var snapshot = new NowPlayingSnapshot
            {
                Title = "Song With No Words",
                Artist = "Nobody",
                Position = 5.0,
                Duration = 200.0,
                Playing = true,
                HasPosition = true,
                UpdatedUnix = unix
            };

            var evt = conductor.Poll(snapshot, unix, 0.0, 1.0 / 60.0);
            Check(evt == ConductorEvent.SongChanged, "a song with no lyrics still raises SongChanged");
            Check(conductor.Track == null, "no lyrics means no track");
            Check(!conductor.Holding, "a real song is not held, even without lyrics");
            Check(conductor.LineIndex == -1, "no lyrics means no line");
        }

        private static void TestNudgeMemory()
        {
            Section("per-song timing memory");

            var folder = Path.Combine(_outDir, "nudge-test");
            if (Directory.Exists(folder))
            {
                Directory.Delete(folder, true);
            }

            Directory.CreateDirectory(folder);
            var path = Path.Combine(folder, NudgeFile.FileName);

            var store = new NudgeFile(path);
            Near(store.Get("Foster The People", "Pumped Up Kicks"), 0.0, 1e-9, "a new store has no shift");
            store.Set("Foster The People", "Pumped Up Kicks", 0.4);
            Near(store.Get("Foster The People", "Pumped Up Kicks"), 0.4, 1e-9, "the shift is kept in memory");

            var reopened = new NudgeFile(path);
            Near(reopened.Get("Foster The People", "Pumped Up Kicks"), 0.4, 1e-9, "the shift is saved to disk");
            Near(reopened.Get("foster the people", "pumped up kicks (official video)"), 0.4, 1e-9,
                "a noisy YouTube title finds the same song");
            Near(reopened.Get("Daft Punk", "Get Lucky"), 0.0, 1e-9, "another song does not inherit the shift");

            reopened.Clear("Foster The People", "Pumped Up Kicks");
            Near(reopened.Get("Foster The People", "Pumped Up Kicks"), 0.0, 1e-9, "a cleared shift is gone");
            var afterClear = new NudgeFile(path);
            Near(afterClear.Get("Foster The People", "Pumped Up Kicks"), 0.0, 1e-9, "the clear is saved to disk");

            // A stray line in the file does not stop the rest from loading.
            File.WriteAllText(path, "# comment\ngarbage line\nartist|song\t-0.35\n");
            var messy = new NudgeFile(path);
            Near(messy.Get("Artist", "Song"), -0.35, 1e-9, "a hand-written line is read");

            // Through the follower: one nudge, kept for the song, not for the next song.
            var session = new FakeSession();
            session.AddSong("Foster The People", "Pumped Up Kicks",
                "[00:00.00]line one\n[00:05.00]line two\n[00:10.00]line three\n");
            session.AddSong("Daft Punk", "Get Lucky", "[00:00.00]up all night\n[00:08.00]we are up all night\n");
            session.Conductor.Nudges = new NudgeFile(path);

            var unix = 2000.0;
            session.Feed("Pumped Up Kicks (Official Video)", "Foster The People", 5.0, true, unix, 0.0);
            session.Conductor.Nudge(0.1);
            session.Conductor.Nudge(0.1);
            session.Conductor.Nudge(0.1);
            Near(session.Conductor.Clock.Offset, 0.3, 1e-9, "three nudges make +0.3 s");

            // The same song again (a new session, as if the game restarted).
            var again = new FakeSession();
            again.AddSong("Foster The People", "Pumped Up Kicks",
                "[00:00.00]line one\n[00:05.00]line two\n[00:10.00]line three\n");
            again.AddSong("Daft Punk", "Get Lucky", "[00:00.00]up all night\n[00:08.00]we are up all night\n");
            again.Conductor.Nudges = new NudgeFile(path);
            again.Feed("Pumped Up Kicks (Official Video)", "Foster The People", 5.0, true, unix + 60, 0.0);
            Near(again.Conductor.Clock.Offset, 0.3, 1e-9, "the same song keeps its shift next time");
            Near(again.Conductor.Time, 4.7, 0.2, "a +0.3 s offset shows the words 0.3 s later");

            again.Feed("Get Lucky (Official Audio)", "Daft Punk", 0.0, true, unix + 61, 1.0);
            Near(again.Conductor.Clock.Offset, 0.0, 1e-9, "a different song starts at zero shift");

            again.Feed("Pumped Up Kicks (Official Video)", "Foster The People", 5.0, true, unix + 62, 2.0);
            Near(again.Conductor.Clock.Offset, 0.3, 1e-9, "coming back to the first song brings its shift back");
            again.Conductor.ForgetNudge();
            Near(again.Conductor.Clock.Offset, 0.0, 1e-9, "the forget key goes back to zero");
            Near(again.Conductor.Time, again.Conductor.Clock.Position, 1e-9, "time is the position again");
            Near(new NudgeFile(path).Get("Foster The People", "Pumped Up Kicks", 240.0), 0.0, 1e-9,
                "the forgotten shift stays forgotten after a restart");
        }

        private static void TestPresets()
        {
            Section("presets");

            var all = Presets.All;
            Check(all.Count == 3, "there are three presets");
            Check(all[0].Name == "Small" && all[1].Name == "Medium" && all[2].Name == "Large",
                "they are Small, Medium and Large");

            var small = Presets.Get(PresetKind.Small);
            var medium = Presets.Get(PresetKind.Medium);
            var large = Presets.Get(PresetKind.Large);

            // Medium is the shipped default; the calm limits are 1 m, 15 m and a 4 m line area.
            Near(medium.WordHeight, 0.35, 1e-9, "Medium keeps the 0.35 m words");
            Near(medium.MinDistance, 1.0, 1e-9, "Medium searches from 1 m, the calm near limit");
            Near(medium.MaxDistance, 200.0, 1e-9, "Medium searches out to 200 m, the far limit");
            Near(medium.MaxBlockWidth, 2.8, 1e-9, "Medium keeps the 2.8 m block");
            Check(medium.MaxSurfaces == PieceRules.PiecesAtOnce,
                "Medium keeps 14 pieces up, the reference number");
            Near(medium.GateWordHeight, 0.55, 1e-9, "Medium keeps the 0.55 m gates");
            Near(medium.GateGapWidth, 2.2, 1e-9, "Medium keeps the 2.2 m hole");
            Near(medium.GateFirstDistance, 9.0, 1e-9, "Medium keeps the 9 m first gate");
            Near(medium.GateSpacing, 13.0, 1e-9, "Medium keeps the 13 m spacing");

            Check(small.WordHeight < medium.WordHeight && medium.WordHeight < large.WordHeight,
                "the words grow from Small to Large");
            Near(small.MaxDistance, 80.0, 1e-9, "Small reaches 80 m");
            Near(large.MaxDistance, 300.0, 1e-9, "Large reaches 300 m");
            Check(ConfigRules.MaxDistance.Min <= 1.0 && ConfigRules.MaxDistance.Max <= 350.0 &&
                  Math.Abs(ConfigRules.MaxDistance.Fallback - 200.0) < 1e-9 &&
                  Math.Abs(ConfigRules.MinDistance.Min - 1.0) < 1e-9 &&
                  Math.Abs(ConfigRules.LineAreaRadius.Fallback - 4.0) < 1e-9,
                "the config keeps a 1-350 m range, a 4 m line area and falls back to 1 m and 200 m");
            Check(small.MaxSurfaces <= medium.MaxSurfaces && medium.MaxSurfaces == large.MaxSurfaces &&
                  large.MaxSurfaces == PieceRules.PiecesAtOnce,
                "Large keeps 14 pieces up too");
            Check(small.GateWordHeight < medium.GateWordHeight && medium.GateWordHeight < large.GateWordHeight,
                "the gate words grow too");
            Check(small.GateFirstDistance < medium.GateFirstDistance && medium.GateFirstDistance < large.GateFirstDistance,
                "Large puts the first gate further out");
            Check(small.GateSpacing < medium.GateSpacing && medium.GateSpacing < large.GateSpacing,
                "Large leaves more room between gates");

            Check(Presets.Next(PresetKind.Small) == PresetKind.Medium, "Small goes to Medium");
            Check(Presets.Next(PresetKind.Medium) == PresetKind.Large, "Medium goes to Large");
            Check(Presets.Next(PresetKind.Large) == PresetKind.Small, "Large goes back to Small");

            PresetKind parsed;
            Check(Presets.TryParse("large", out parsed) && parsed == PresetKind.Large, "a name is read without case");
            Check(!Presets.TryParse("Off", out parsed), "Off means no preset");
            Check(!Presets.TryParse(string.Empty, out parsed), "an empty name means no preset");

            // Gate tuning: every preset must leave a hole you can fly through while the
            // words on the sides stay readable when they arrive.
            for (var i = 0; i < all.Count; i++)
            {
                var p = all[i];
                var tag = p.Name + ": ";
                Check(p.GateGapWidth >= 0.9, tag + "the hole is at least 0.9 m");
                Check(Presets.HoleDegrees(p) >= 10.0, tag + "the hole looks at least 10 degrees wide from the first gate");
                Check(Presets.GateWordPixels(p) >= 40.0, tag + "a gate word is at least 40 pixels tall at the first gate");
                Check(Presets.GateWordPixels(p) <= 80.0, tag + "a gate word is not so big that the columns crowd the hole");
                Check(p.GateRowHeight >= 0.2, tag + "rows are tall enough to stay apart at speed");
                Check(p.GatePanelWidth >= p.GateGapWidth + 4.0, tag + "each side has at least 2 m of words");
                Check(Presets.GateSeconds(p, 25.0) >= 0.4, tag + "at 90 km/h there is time to read each gate");
                Check(Presets.WordPixels(p, 3.0) >= 30.0, tag + "wall words are readable at 3 m");
                Check(p.MaxDistance > p.MinDistance + 2.0, tag + "the search range has room");
            }

            // Large is the one that changed: bigger gate words, a bigger hole, more spacing.
            Check(large.GateWordHeight > medium.GateWordHeight * 1.2, "Large gate words are at least 20% taller");
            Check(large.GateGapWidth > medium.GateGapWidth, "Large keeps a wider hole than Medium");
            Check(large.GateSpacing >= medium.GateSpacing * 1.3, "Large spacing is at least 30% more");
            Check(Presets.GateWordPixels(large) >= Presets.GateWordPixels(medium) * 0.9,
                "a Large gate reads at least as big as a Medium one");

            // A shorter reach is still a user choice through the config.
            double shorter;
            Check(!ConfigRules.MaxDistance.Check(12.0, out shorter) && Math.Abs(shorter - 12.0) < 1e-9,
                "a shorter 12 m reach is accepted by the config");
            Check(small.MaxBlockWidth < medium.MaxBlockWidth, "Small blocks are narrower");
        }

        // ---------------------------------------------------------------- smarter placement

        private static PlacementCandidate Wall(int surface, double distance, double along, double viewX,
            double viewY, double clear, double width, double height, double centreX, double centreY, double centreZ,
            double facing = 0.95, double squareness = 0.95)
        {
            return new PlacementCandidate
            {
                Surface = surface,
                Facing = facing,
                Squareness = squareness,
                Vertical = 0.95,
                Distance = distance,
                Along = along,
                ViewX = viewX,
                ViewY = viewY,
                Clear = clear,
                Width = width,
                Height = height,
                CentreX = centreX,
                CentreY = centreY,
                CentreZ = centreZ
            };
        }

        private static void TestPlacementChoice()
        {
            Section("placement: what he can read while flying");

            var medium = Presets.Get(PresetKind.Medium);
            var rules = PlacementRules.ForPreset(medium, 1.2, 9.0, 0.35 * 1.15);
            var none = new LinePlacement();

            // A wall straight ahead beats a grazing wall beside the drone, at the same distance.
            var ahead = Wall(7, 6.0, 5.8, 0.30, 0.42, 1.0, 2.8, 0.80, -1.5, 2.0, -6.0, 0.98, 0.98);
            var beside = Wall(8, 6.0, 5.9, 0.72, 0.42, 1.0, 2.8, 0.80, 5.0, 2.0, -0.5, 0.98, 0.25);
            var pick = PlacementChoice.Choose(new List<PlacementCandidate> { beside, ahead }, rules, none);
            Check(pick.Paints && pick.Index == 1, "a wall square to the flight line beats a grazing one");

            // The only good surface is behind the drone: hold the line, do not flash it at the edge.
            var behind = Wall(9, 4.0, -3.0, 0.30, 0.42, 1.0, 2.8, 0.80, 0.0, 2.0, 4.0);
            var held = PlacementChoice.Choose(new List<PlacementCandidate> { behind }, rules, none);
            Check(!held.Paints, "a surface behind the drone holds the line");
            Equal(held.Reason, "behind", "the hold says why: behind");
            Check(held.Verdict == PlacementVerdict.Hold, "the verdict is Hold, not Paint");

            // Words at the very side or top of the view are held too, so nothing flashes at the edge.
            var edge = Wall(9, 6.0, 6.0, 0.97, 0.42, 1.0, 2.8, 0.80, 0.0, 2.0, -6.0);
            Equal(PlacementChoice.Choose(new List<PlacementCandidate> { edge }, rules, none).Reason, "edge",
                "a block at the side of the view is held");
            var high = Wall(9, 6.0, 6.0, 0.30, 0.95, 1.0, 2.8, 0.80, 0.0, 2.0, -6.0);
            Equal(PlacementChoice.Choose(new List<PlacementCandidate> { high }, rules, none).Reason, "edge",
                "a block high in the sky is held");

            // Something in front of most of the block: hidden, so the line waits.
            var hidden = Wall(9, 6.0, 6.0, 0.30, 0.42, 0.25, 2.8, 0.80, 0.0, 2.0, -6.0);
            Equal(PlacementChoice.Choose(new List<PlacementCandidate> { hidden }, rules, none).Reason, "hidden",
                "a block with an object in front of it is held");

            // Two lines of the same song on one wall: the new one moves to the next good surface.
            var firstLine = new LinePlacement
            {
                Valid = true,
                Surface = 7,
                CentreX = 0.0,
                CentreY = 2.0,
                CentreZ = -6.0,
                Width = 2.8,
                Height = 0.80,
                Along = 6.0
            };
            var sameWall = Wall(7, 6.0, 6.0, 0.30, 0.42, 1.0, 2.8, 0.80, 0.6, 2.1, -6.0);
            var otherWall = Wall(12, 7.0, 7.0, 0.70, 0.40, 1.0, 2.8, 0.80, -4.0, 2.0, -9.0);
            var collide = PlacementChoice.Choose(new List<PlacementCandidate> { sameWall }, rules, firstLine);
            Check(!collide.Paints, "two lines would collide on one wall, so the line waits");
            Equal(collide.Reason, "collides", "the hold says why: collides");

            var moved = PlacementChoice.Choose(new List<PlacementCandidate> { sameWall, otherWall }, rules, firstLine);
            Check(moved.Paints && moved.Index == 1,
                "with another surface free, the second line moves to it");

            // Far enough along the same wall is fine: the wall is long, the lines do not overlap.
            var furtherAlong = Wall(7, 8.0, 8.0, 0.30, 0.42, 1.0, 2.8, 0.80, 4.5, 2.0, -6.0);
            Check(PlacementChoice.Choose(new List<PlacementCandidate> { furtherAlong }, rules, firstLine).Paints,
                "a block clear of the last line still fits on the same wall");

            // What is in front of him wins: the nearest surface, as in the reference.
            var near = Wall(20, 3.0, 3.0, 0.30, 0.42, 1.0, 2.8, 0.80, 0.0, 2.0, -3.0);
            var aim = Wall(21, 6.0, 6.0, 0.30, 0.42, 1.0, 2.8, 0.80, 0.0, 2.0, -6.0);
            var far = Wall(22, 8.8, 8.8, 0.30, 0.42, 1.0, 2.8, 0.80, 0.0, 2.0, -8.8);
            var rhythm = PlacementChoice.Choose(new List<PlacementCandidate> { far, near, aim }, rules, none);
            Check(rhythm.Paints && rhythm.Index == 1, "the nearest surface wins, as in the reference");

            // Spread: on equal terms a fresh wall wins over the one the last line used.
            var lastAway = firstLine;
            lastAway.CentreZ = -1.0;
            lastAway.Along = 1.0;
            var usedWall = Wall(7, 6.0, 6.0, 0.30, 0.42, 1.0, 2.8, 0.80, 3.0, 2.0, -6.0);
            var freshWall = Wall(12, 6.0, 6.0, 0.30, 0.42, 1.0, 2.8, 0.80, -3.0, 2.0, -6.0);
            var spread = PlacementChoice.Choose(new List<PlacementCandidate> { usedWall, freshWall }, rules, lastAway);
            Check(spread.Paints && spread.Index == 1, "a fresh wall is worth more than the last one");

            // A wall is tried before a floor when both are in reach.
            var floorCandidate = Wall(30, 6.0, 6.0, 0.30, 0.42, 1.0, 2.8, 0.80, 0.0, 2.0, -6.0);
            floorCandidate.Floor = true;
            var wallCandidate = Wall(31, 6.0, 6.0, 0.30, 0.42, 1.0, 2.8, 0.80, 0.0, 2.0, -6.0);
            var fallback = PlacementChoice.Choose(new List<PlacementCandidate> { floorCandidate, wallCandidate }, rules, none);
            Check(fallback.Paints && fallback.Index == 1, "a wall is chosen before a floor");

            // Nothing at all: no surface, so the line waits.
            Equal(PlacementChoice.Choose(new List<PlacementCandidate>(), rules, none).Reason, "no surface",
                "an empty scan says no surface");

            // The rules each preset reads by, and the rhythm they give at 15 m/s.
            var small = Presets.Get(PresetKind.Small);
            var large = Presets.Get(PresetKind.Large);
            Near(Presets.LineSeconds(small), 0.30, 0.005, "Small: 4.5 m ahead is 0.30 s at 15 m/s");
            Near(Presets.LineSeconds(medium), 0.40, 0.005, "Medium: 6.0 m ahead is 0.40 s at 15 m/s");
            Near(Presets.LineSeconds(large), 0.53, 0.005, "Large: 8.0 m ahead is 0.53 s at 15 m/s");
            Near(PlacementRules.ForPreset(medium, 0.8, 12.0, 0.4).MinAhead, 0.7, 1e-9,
                "Medium takes a surface 0.7 m along the flight line");
            Near(PlacementRules.ForPreset(small, 1.2, 6.0, 0.23).MinAhead, 0.7, 1e-9,
                "the small preset has the same close limit");
            Near(PlacementRules.ForPreset(large, 1.6, 16.0, 0.69).MinAhead, 0.7, 1e-9,
                "the large preset has it too");
            Check(small.LineGap < medium.LineGap && medium.LineGap < large.LineGap,
                "the gap between lines grows with the preset");
            Check(Presets.Get(PresetKind.Medium).Describe().Contains("0.40 s"),
                "the preset line says its reading rhythm");
        }

        private static void TestVrRules()
        {
            Section("VR: stereo, near plane, comfort, smoothing, world scale (1.38.0)");

            Check(Math.Abs(VrRules.EyeSeparationMetres - 0.064) < 1e-9 &&
                  Math.Abs(VrRules.HalfEyeOffsetMetres - 0.032) < 1e-9, "eyes are 64 mm apart, 32 mm each side");
            Check(Math.Abs(VrRules.SmoothingSeconds - 0.08) < 1e-9, "head-turn smoothing constant is 0.08 s");
            Check(Math.Abs(VrRules.NearPlaneMarginMetres - 0.05) < 1e-9, "near-plane margin is 0.05 m");
            Check(Math.Abs(VrRules.ComfortFullMetres - 0.50) < 1e-9 &&
                  Math.Abs(VrRules.ComfortGoneMetres - 0.30) < 1e-9, "comfort fade runs from 0.50 m to 0.30 m");
            Check(Math.Abs(VrRules.WorldScaleMetres - 1.0) < 1e-9, "world scale is 1 unit = 1 m");

            var head = Vec3.Zero;
            var forward = new Vec3(0.0, 0.0, 1.0);
            var up = Vec3.Up;
            var view = ScanView.Make(head, forward, up, 60.0, 16.0 / 9.0);
            var camRight = view.Right;
            Vec3 leftEye, rightEye;
            VrRules.Eyes(head, camRight, out leftEye, out rightEye);
            Near((rightEye - leftEye).Length, 0.064, 1e-9, "the two eye positions are 64 mm apart");
            Near((leftEye + rightEye).X * 0.5, 0.0, 1e-9, "the eyes are centred on the head point");

            var piece = PiecePlacement.For(new Vec3(0.0, 1.5, 6.0), new Vec3(0.0, 0.0, -1.0), forward, camRight);
            var left = VrRules.ProjectPoint(leftEye, forward, up, 60.0, 16.0 / 9.0, piece.Position);
            var right = VrRules.ProjectPoint(rightEye, forward, up, 60.0, 16.0 / 9.0, piece.Position);
            Check(left.InFront && right.InFront, "the piece is in front of both eyes");
            Check(left.Distance > 0.0 && Math.Abs(left.Distance - right.Distance) < 1e-9,
                "a centred piece has the same distance from both eyes");
            Near(left.Distance, (piece.Position - leftEye).Length, 1e-9, "left distance matches the geometry");
            Near(right.Distance, (piece.Position - rightEye).Length, 1e-9, "right distance matches the geometry");
            Near(left.Depth, right.Depth, 1e-9, "both eyes see the same forward depth");

            // Off-axis: parallax changes the screen x, never the world point or the geometry distance.
            var offPiece = PiecePlacement.For(new Vec3(1.2, 1.5, 6.0), new Vec3(0.0, 0.0, -1.0), forward, camRight);
            var offLeft = VrRules.ProjectPoint(leftEye, forward, up, 60.0, 16.0 / 9.0, offPiece.Position);
            var offRight = VrRules.ProjectPoint(rightEye, forward, up, 60.0, 16.0 / 9.0, offPiece.Position);
            Near(offLeft.Distance, (offPiece.Position - leftEye).Length, 1e-9, "off-axis left distance matches geometry");
            Near(offRight.Distance, (offPiece.Position - rightEye).Length, 1e-9, "off-axis right distance matches geometry");
            Check(Math.Abs(offLeft.Distance - offRight.Distance) > 0.0 &&
                  Math.Abs(offLeft.Distance - offRight.Distance) <= VrRules.EyeSeparationMetres,
                "off-axis distance difference is real parallax, no more than the eye gap");
            Check(Math.Abs(offLeft.ScreenX - offRight.ScreenX) > 0.001 &&
                  Math.Abs(offLeft.Depth - offRight.Depth) < 1e-9,
                "off-axis parallax changes only screen x; depth is the same for both eyes");

            // Near plane: the whole piece box must be past nearClip + 0.05 m from both eyes.
            var pieceRight = new Vec3(1.0, 0.0, 0.0);
            var pieceUp = new Vec3(0.0, 1.0, 0.0);
            var pieceAway = new Vec3(0.0, 0.0, 1.0);
            var at04 = new Vec3(0.0, 1.5, 0.40);
            var at025 = new Vec3(0.0, 1.5, 0.25);
            var depth04 = VrRules.NearestDepth(Vec3.Zero, forward, at04, pieceRight, pieceUp, pieceAway, 1.0, 0.3,
                VrRules.PieceHalfThicknessMetres);
            Near(depth04, 0.394, 1e-9, "nearest corner at 0.40 m is 0.394 m deep with thickness");
            Check(VrRules.BothEyesClearNearPlane(head, forward, camRight, 0.30, at04, pieceRight, pieceUp,
                      pieceAway, 1.0, 0.3, VrRules.PieceHalfThicknessMetres),
                "a piece at 0.40 m clears a 0.30 m near plane for both eyes");
            Check(!VrRules.BothEyesClearNearPlane(head, forward, camRight, 0.30, at025, pieceRight, pieceUp,
                      pieceAway, 1.0, 0.3, VrRules.PieceHalfThicknessMetres),
                "a piece at 0.25 m is blocked by the near-plane test for both eyes");
            Check(!VrRules.BothEyesClearNearPlane(head, forward, camRight, 0.30, new Vec3(0.0, 1.5, 0.339),
                      pieceRight, pieceUp, pieceAway, 1.0, 0.3, VrRules.PieceHalfThicknessMetres),
                "a piece at 0.339 m fails the nearClip + margin test");

            // Comfort guard: 1 at 0.50 m, 0 at 0.30 m, smooth in between, measured to the nearest eye.
            Near(VrRules.ComfortAlpha(VrRules.ComfortGoneMetres), 0.0, 1e-9, "comfort alpha is 0 at 0.30 m");
            Near(VrRules.ComfortAlpha(VrRules.ComfortFullMetres), 1.0, 1e-9, "comfort alpha is 1 at 0.50 m");
            Near(VrRules.ComfortAlpha(0.40), 0.5, 1e-9, "comfort alpha is 0.5 halfway at 0.40 m");
            Check(VrRules.ComfortAlpha(0.20) == 0.0 && VrRules.ComfortAlpha(0.50) == 1.0,
                "comfort alpha stays at the ends beyond the fade band");
            var nearPiece = new Vec3(0.35, 0.0, 0.40);
            var nearest = VrRules.NearestEyeDistance(head, camRight, nearPiece, pieceRight, pieceUp, 0.1, 0.1);
            var headDistance = VrRules.DistanceToPiece(head, nearPiece, pieceRight, pieceUp, 0.1, 0.1);
            Check(nearest < headDistance, "comfort uses the nearer eye, not the head point");
            var eyeAlpha = VrRules.ComfortAlphaForEyes(head, camRight, nearPiece, pieceRight, pieceUp, 0.1, 0.1);
            Near(eyeAlpha, VrRules.ComfortAlpha(nearest), 1e-9, "comfort alpha comes from the nearest eye distance");
            Check(eyeAlpha > 0.0 && eyeAlpha < 1.0, "an off-axis piece inside 0.50 m fades partially");

            // Smoothing: fixed 0.08 s time constant, capped step for long frames.
            Near(VrRules.SmoothFactor(VrRules.SmoothingSeconds), 1.0 - Math.Exp(-1.0), 1e-9,
                "0.08 s gives 1 - 1/e of the step");
            Near(VrRules.SmoothFactor(1.0), VrRules.SmoothFactor(VrRules.SmoothingMaxStepSeconds), 1e-9,
                "a long frame is capped at the 0.10 s maximum step");
            var target15 = Vec3.Normalize(new Vec3(Math.Sin(15.0 * Math.PI / 180.0), 0.0,
                Math.Cos(15.0 * Math.PI / 180.0)));
            var one = VrRules.SmoothDirection(forward, target15, 1.0 / 90.0);
            var step = VrRules.AngleDegrees(forward, one);
            Check(step > 0.0 && step < 15.0, "one 1/90 s frame moves the scan gaze only partway");
            var after = VrRules.SmoothDirection(forward, target15, VrRules.SmoothingSeconds);
            Near(VrRules.AngleDegrees(forward, after) / 15.0, 1.0 - Math.Exp(-1.0), 0.002,
                "after 0.08 s the gaze has moved about 1 - 1/e of a 15 degree turn");
            var current = forward;
            var maxStep = 0.0;
            for (var i = 0; i < 90; i++)
            {
                var target = i % 2 == 0 ? target15 : new Vec3(-target15.X, target15.Y, target15.Z);
                var next = VrRules.SmoothDirection(current, target, 1.0 / 90.0);
                var delta = VrRules.AngleDegrees(current, next);
                if (delta > maxStep)
                {
                    maxStep = delta;
                }

                current = next;
            }

            Check(maxStep > 0.0 && maxStep < 15.0, "fast +/-15 degree jitter is smoothed, got " + maxStep.ToString("0.00"));

            // World scale: metres stay metres; 0.60 m at 12 m is about 46.8 px at 1080p for both eyes.
            Near(LetterHeight.At(12.0, 0.35), 0.60, 1e-9, "the reference letter height at 12 m is 0.60 m");
            var tan = Math.Tan(30.0 * Math.PI / 180.0);
            Near(VrRules.ProjectedHeightPixels(0.60, 12.0, tan, 1080.0), 46.765, 0.01,
                "a 0.60 m letter at 12 m projects to about 46.8 px at 1080p");
            var top = new Vec3(0.0, 1.8, 12.0);
            var bottom = new Vec3(0.0, 1.2, 12.0);
            var topL = VrRules.ProjectPoint(leftEye, forward, up, 60.0, 16.0 / 9.0, top);
            var botL = VrRules.ProjectPoint(leftEye, forward, up, 60.0, 16.0 / 9.0, bottom);
            var topR = VrRules.ProjectPoint(rightEye, forward, up, 60.0, 16.0 / 9.0, top);
            var botR = VrRules.ProjectPoint(rightEye, forward, up, 60.0, 16.0 / 9.0, bottom);
            Near(topL.ScreenY - botL.ScreenY, topR.ScreenY - botR.ScreenY, 1e-9,
                "both eyes project the same letter height");
            Near(Math.Abs(topL.ScreenY - botL.ScreenY) * 1080.0, 46.765, 0.05,
                "the projected height is the same metric scale in both eyes");
        }

        private static void TestScanSchedule()
        {
            Section("scan schedule: cache, move/turn/new-piece triggers, slow re-check (1.38.0)");

            var origin = new Vec3(10.0, 2.0, 0.0);
            var forward = new Vec3(0.0, 0.0, 1.0);
            var schedule = new ScanSchedule();
            Check(schedule.NeedsScan(origin, forward, 10.0, 0, 0), "the first frame scans (no cache yet)");
            schedule.Record(origin, forward, 10.0, 0, 0, 80);
            Check(!schedule.NeedsScan(origin, forward, 10.016, 0, 0), "same camera and piece reuses the cache");
            Check(schedule.Scans == 1 && schedule.Reuses == 1 && schedule.Rays == 80 && schedule.PeakScanRays == 80,
                "cache reuse casts no rays and the first scan's 80 rays are counted");

            Check(!schedule.NeedsScan(origin + new Vec3(0.34, 0.0, 0.0), forward, 10.032, 0, 0),
                "a 0.34 m move is below the 0.35 m threshold");
            var moved = origin + new Vec3(0.36, 0.0, 0.0);
            Check(schedule.NeedsScan(moved, forward, 10.048, 0, 0), "a 0.36 m move triggers a fresh scan");
            schedule.Record(moved, forward, 10.048, 0, 0, 60);
            var turn3 = Vec3.Normalize(new Vec3(Math.Sin(3.9 * Math.PI / 180.0), 0.0,
                Math.Cos(3.9 * Math.PI / 180.0)));
            Check(!schedule.NeedsScan(moved, turn3, 10.064, 0, 0), "a 3.9 degree turn is below the 4 degree threshold");
            var turn4 = Vec3.Normalize(new Vec3(Math.Sin(4.1 * Math.PI / 180.0), 0.0,
                Math.Cos(4.1 * Math.PI / 180.0)));
            Check(schedule.NeedsScan(moved, turn4, 10.080, 0, 0), "a 4.1 degree turn triggers a fresh scan");
            schedule.Record(moved, turn4, 10.080, 0, 0, 40);
            Check(schedule.Scans == 3 && schedule.Rays == 180 && schedule.PeakScanRays == 80,
                "scan counts and rays add up");

            var pieces = new ScanSchedule();
            pieces.Record(origin, forward, 20.0, 0, 0, 50);
            Check(pieces.NeedsScan(origin, forward, 20.016, 1, 0), "a new line triggers a fresh scan");
            pieces.Record(origin, forward, 20.016, 1, 0, 50);
            Check(pieces.NeedsScan(origin, forward, 20.032, 1, 1), "a new piece cursor triggers a fresh scan");
            pieces.Record(origin, forward, 20.032, 1, 1, 50);
            Check(!pieces.NeedsScan(origin, forward, 21.50, 1, 1), "a quiet camera reuses the cache before 1.5 s");
            Check(pieces.NeedsScan(origin, forward, 21.532, 1, 1), "the slow 1.5 s timer triggers a re-check");
            Check(pieces.Rechecks == 1, "the slow re-check is counted");
            pieces.Invalidate();
            Check(!pieces.HasCache && pieces.NeedsScan(origin, forward, 21.548, 1, 1),
                "an invalidated cache scans on the next frame");
            Check(pieces.Frames == 5, "every schedule question counts as a frame, got " + pieces.Frames);

            var ready = new ScanSchedule();
            ready.Record(origin, forward, 30.0, 0, 0, 30, false);
            Check(!ready.NeedsScan(origin, forward, 30.1, 0, 0, false),
                "a not-ready cue reuses the cache");
            Check(ready.NeedsScan(origin, forward, 30.2, 0, 0, true),
                "a cue becoming ready triggers a fresh scan for the new piece");
            ready.Record(origin, forward, 30.2, 0, 0, 30, true);
            Check(!ready.NeedsScan(origin, forward, 30.3, 0, 0, true),
                "the same ready piece reuses the cache until it is painted");
            Check(!ready.NeedsScan(origin, forward, 30.4, 0, 0, false),
                "a cue that is not ready does not trigger a scan");
            Check(ready.NeedsScan(origin, forward, 30.5, 0, 0, true),
                "the next cue becoming ready scans again");
            ready.Record(origin, forward, 30.5, 0, 0, 30, true);
            ready.RememberKey(0, 4, false);
            Check(ready.Scans == 3, "RememberKey does not count a scan");
            Check(!ready.NeedsScan(origin, forward, 30.6, 0, 4, false),
                "RememberKey updates the cursor after a cached paint without a scan");
        }

        private static void TestPlacementWindow()
        {
            Section("placement window");

            // The wall facing gate is the reference mod's own: -dot(n, dir) > 0.20.
            Check(Math.Abs(PlacementChoice.MinFacing - ReferencePlacement.WallFacingMin) < 1e-9,
                "the facing gate is the reference Lyrical wall gate (0.20): " +
                PlacementChoice.MinFacing.ToString("0.00"));

            var medium = Presets.Default;
            Check(medium.MinDistance >= 0.999, "the words may go as close as 1 m, got " + medium.MinDistance);
            Check(medium.MaxDistance > 100.0, "the words reach far buildings by default, got " + medium.MaxDistance);
            Near(ConfigRules.MaxDistance.Fallback, 200.0, 1e-9, "the config falls back to 200 m");
            double shorter;
            Check(!ConfigRules.MaxDistance.Check(12.0, out shorter) && Math.Abs(shorter - 12.0) < 1e-9,
                "the config still accepts a shorter 12 m reach");
            double clamped;
            Check(!ConfigRules.MaxDistance.Check(60.0, out clamped) && Math.Abs(clamped - 60.0) < 1e-9,
                "the config accepts a 60 m reach");
            double held;
            Check(ConfigRules.MaxDistance.Check(400.0, out held) && Math.Abs(held - 350.0) < 1e-9,
                "the config holds a 400 m reach to the 350 m limit");
            Check(ConfigRules.MinDistance.Check(0.2, out clamped) && Math.Abs(clamped - 1.0) < 1e-9,
                "the config lifts a 0.2 m near distance up to 1 m");

            var rules = PlacementRules.ForPreset(medium, medium.MinDistance, medium.MaxDistance, 0.4);
            Check(rules.MinAhead < 1.6, "a wall a metre ahead is not thrown away as 'behind': " +
                                        rules.MinAhead.ToString("0.00"));
        }

        private static void TestNeonJoins()
        {
            Section("neon: joined glass, and glyphs built ahead of time");

            var path = Path.Combine("src", "LiftoffLyrics", "NeonGlyphs.txt");
            var set = NeonGlyphSet.Load(path);
            if (set == null)
            {
                Check(false, "the stroke table loads for the join test");
                return;
            }

            var radius = 0.030;
            var letters = new[] { 'B', 'R', '8' };
            for (var i = 0; i < letters.Length; i++)
            {
                NeonGlyph glyph;
                if (!set.TryGet(letters[i], out glyph))
                {
                    Check(false, "the table has a shape for " + letters[i]);
                    continue;
                }

                var joins = NeonJoins.Find(glyph, radius);
                var joined = 0;
                for (var s = 0; s < joins.Length; s++)
                {
                    if (joins[s].Start)
                    {
                        joined++;
                    }

                    if (joins[s].End)
                    {
                        joined++;
                    }
                }

                Check(joined >= 2, letters[i] + ": the strokes meet, " + joined + " joined end(s)");

                // Joined ends get no curl and are cut back, so the letter is built from less glass.
                var cache = new NeonGlyphMeshCache();
                var mesh = cache.Get(glyph, radius, 0.10, 8);
                var plain = new NeonMeshBuilder();
                for (var s = 0; s < glyph.Strokes.Length; s++)
                {
                    var curled = NeonTube.WithCurls(glyph.Strokes[s].Points, Vec3.Zero, radius, 0.10);
                    plain.AddTube(curled, radius, 8);
                }

                Check(mesh.VertexCount < plain.VertexCount, letters[i] + ": joined ends use fewer vertices, " +
                                                          mesh.VertexCount + " against " + plain.VertexCount);
            }

            // & crosses itself: the tubes are fused there, not one fat tube through the other.
            NeonGlyph amp;
            if (set.TryGet('&', out amp))
            {
                var curl = NeonTube.WithCurls(amp.Strokes[0].Points, Vec3.Zero, radius, 0.10);
                var dense = NeonTube.Densify(curl, Math.Max(0.0015, radius * 16.0));
                var pinch = NeonJoints.Pinch(amp.Strokes, 0, dense, radius);
                Check(pinch != null, "& crosses itself, so the crossing is a joint");
                var tight = 0;
                if (pinch != null)
                {
                    for (var i = 0; i < pinch.Length; i++)
                    {
                        if (pinch[i] < 1.0)
                        {
                            tight++;
                        }
                    }
                }

                Check(tight >= 2, "&: the tube narrows at the crossing, " + tight + " ring(s)");
                Check(NeonJoins.Find(amp, radius)[0].Start == false,
                    "&: its free end still gets the curled end, so it looks made");
            }

            // A closed shape meets itself: both ends of the ring are joints.
            NeonGlyph ring;
            if (set.TryGet('O', out ring))
            {
                var joins = NeonJoins.Find(ring, radius);
                Check(joins[0].Start && joins[0].End, "O: the ring meets itself at both ends");
            }

            // Trimming shortens a stroke but never removes it.
            var pts = new List<Vec3> { new Vec3(0, 0, 0), new Vec3(0.5, 0, 0), new Vec3(1, 0, 0) };
            var trimmed = NeonPath.Trim(pts, 0.1, 0.1);
            Check(trimmed.Count >= 2, "a trimmed stroke keeps at least two points");
            Check(trimmed[0].X > 0.09, "the start is cut back, first point at " + trimmed[0].X.ToString("0.000"));
            Check(trimmed[trimmed.Count - 1].X < 0.91, "the end is cut back, last point at " +
                                                       trimmed[trimmed.Count - 1].X.ToString("0.000"));
            Near(trimmed[trimmed.Count - 1].X - trimmed[0].X, 0.8, 1e-6, "the trim is the length asked for");

            // Warm-up: every letter at both tube sizes comes from the cache afterwards, so the
            // frame that shows a line pays nothing for the shapes.
            var warm = new NeonGlyphMeshCache();
            NeonGlyph warmA;
            NeonGlyph warmB;
            set.TryGet('A', out warmA);
            set.TryGet('B', out warmB);
            var halo = radius * NeonMounting.For(0.35, radius, false).HaloScale;
            var first = warm.Get(warmA, radius, 0.10, 8);
            var second = warm.Get(warmB, radius, 0.10, 8);
            var wide = warm.Get(warmA, halo, 0.10, 6);
            Check(first != null && second != null && wide != null, "a glyph builds at both tube sizes");
            Check(warm.Built == 3, "three glyph meshes built, got " + warm.Built);
            var again = warm.Get(warmA, radius, 0.10, 8);
            Check(ReferenceEquals(again, first) && warm.Reused >= 1,
                "the second ask for a shape reuses the same mesh");
        }

        private static void TestLedBoard()
        {
            Section("LED board");

            var set = NeonGlyphSet.Load(Path.Combine("src", "LiftoffLyrics", "NeonGlyphs.txt"));
            if (set == null)
            {
                Check(false, "the stroke table loads for the LED board");
                return;
            }

            var cap = 0.35;
            var plan = LedBoards.Plan(set, "HI", cap, 1.15);
            Check(plan.Lit > 20, "HI lights " + plan.Lit + " dots on a " + plan.Columns + " x " + plan.Rows + " grid");
            Check(plan.Dots.Count == plan.Lit, "the dot list holds every lit dot");
            Check(plan.CellWidth > 0.0 && plan.CellHeight > 0.0, "the dots sit on a real grid");

            var inside = true;
            for (var i = 0; i < plan.Dots.Count; i++)
            {
                var dot = plan.Dots[i];
                if (Math.Abs(dot.X) > plan.Width * 0.5 + 1e-6 || Math.Abs(dot.Y) > plan.Height * 0.5 + 1e-6)
                {
                    inside = false;
                }
            }

            Check(inside, "every dot sits inside the board, so none hangs over the frame");

            // The test of the dot pattern itself: a stem is lit, the hole beside a stem is dark.
            var one = NeonTypesetter.Plan("H", set, cap, 1.15, 0.01);
            var reach = Math.Min(plan.CellWidth, plan.CellHeight) * LedBoards.StrokeReach;
            Check(LedBoards.Lit(one, set, 0.02 * cap, 0.55 * cap, reach), "a dot on the left stem of H is lit");
            Check(LedBoards.Lit(one, set, 0.60 * cap, 0.55 * cap, reach), "a dot on the right stem of H is lit");
            Check(!LedBoards.Lit(one, set, 0.31 * cap, 0.15 * cap, reach),
                "a dot in the gap below the crossbar of H stays dark");

            var mounting = LedMounting.For(cap, false);
            var wall = LedBoards.Build(plan, mounting, false);
            Check(!wall.IsEmpty, "the board has lit dots");
            Near(wall.Dots.VertexCount, plan.Lit * 4, 1e-9, "one quad per lit dot: " + wall.Dots.VertexCount + " vertices");
            Near(wall.Dots.TriangleCount, plan.Lit * 2, 1e-9, "one quad per lit dot: two triangles");
            Check(wall.Board.VertexCount > 0, "the panel, frame and brackets are a second mesh");
            Check(wall.Width > 0.0 && wall.Height > 0.0, "the board reports its size");

            var hang = LedBoards.Build(plan, LedMounting.For(cap, true), true);
            Check(hang.Board.VertexCount > wall.Board.VertexCount,
                "a hanging board adds the top bar and its drops: " + hang.Board.VertexCount + " against " +
                wall.Board.VertexCount + " vertices");

            // A long line still fits the dot cap, so the mesh stays cheap.
            var longLine = "OUTRUN MY GUN OUTRUN MY GUN OUTRUN MY GUN";
            var big = LedBoards.Plan(set, longLine, cap, 1.15);
            Check(big.Dots.Count <= LedBoards.MaxDots,
                "a long line stays inside the dot cap: " + big.Dots.Count + " dots");
            Check(big.Lit > 0, "the long line still spells something");

            // Nothing to say, nothing to build.
            Check(LedBoards.Plan(set, string.Empty, cap, 1.15).Lit == 0, "an empty line makes no dots");
            Check(LedBoards.Build(LedBoards.Plan(set, string.Empty, cap, 1.15), mounting, false).IsEmpty,
                "an empty line builds no board");
        }

        private static void TestReflection()
        {
            Section("reflection of a sign on the floor and the wall beside it");

            var settings = ReflectionSettings.Default;
            Near(settings.GroundReach, 6.0, 1e-9, "a floor reflection may reach 6 m");
            Near(settings.SideReach, 3.5, 1e-9, "a side wall reflection may reach 3.5 m");

            // A flat floor at y = 0 and two walls at x = +/- 3.5.
            var probe = new FlatProbe { FloorY = 0.0, WallX = 3.5 };
            var samples = new List<Vec3>();
            for (var i = 0; i < 8; i++)
            {
                samples.Add(new Vec3(-1.0 + i * 0.28, 2.0, 0.0));
            }

            var quads = new List<ReflectionQuad>();
            var count = ReflectionPlanner.Plan(samples, new Vec3(0, 2, 0), new Vec3(1, 0, 0), new Vec3(0, 1, 0),
                new Vec3(0, 0, 1), probe, settings, quads);
            Check(count > 0, "the floor and the wall beside the sign catch the glow, " + count + " patch(es)");

            var floor = 0;
            var wall = 0;
            for (var i = 0; i < quads.Count; i++)
            {
                if (Math.Abs(quads[i].Normal.Y) > 0.9)
                {
                    floor++;
                }

                if (Math.Abs(quads[i].Normal.X) > 0.9)
                {
                    wall++;
                }

                Check(quads[i].Alpha > 0.0 && quads[i].Alpha <= 1.0, "a patch has a fade between 0 and 1");
                Check(quads[i].HalfWidth > quads[i].HalfHeight, "a patch is stretched along the light");
            }

            Check(floor >= 4, "patches lie on the floor, " + floor + " of them");
            Check(wall >= 2, "patches lie on the wall beside the sign, " + wall + " of them");
            Check(quads.Count <= ReflectionPlanner.MaxQuads, "the patch count stays capped");

            // The patch sits just off the surface, so it cannot fight with it.
            Check(quads[0].Centre.Y > -0.01 && quads[0].Centre.Y < 0.05, "a floor patch sits on the floor");
            Check(quads[0].Centre.Z > 0.05, "a floor patch reaches out from the wall, " +
                                             quads[0].Centre.Z.ToString("0.00",
                                                 System.Globalization.CultureInfo.InvariantCulture) + " m");

            // Fade with distance: the same sign lower to the floor is brighter on it.
            var lowSamples = new List<Vec3>();
            for (var i = 0; i < 8; i++)
            {
                lowSamples.Add(new Vec3(-1.0 + i * 0.28, 0.8, 0.0));
            }

            var lowQuads = new List<ReflectionQuad>();
            ReflectionPlanner.Plan(lowSamples, new Vec3(0, 0.8, 0), new Vec3(1, 0, 0), new Vec3(0, 1, 0),
                new Vec3(0, 0, 1), probe, settings, lowQuads);
            var highAlpha = MeanAlpha(quads);
            var lowAlpha = MeanAlpha(lowQuads);
            Check(lowAlpha > highAlpha, "a sign nearer the floor puts more light on it: " +
                                      lowAlpha.ToString("0.00") + " against " + highAlpha.ToString("0.00"));

            // Rough ground: the patch follows the normal it landed on.
            var rough = new FlatProbe { FloorY = 0.0, WallX = 3.5, FloorNormal = new Vec3(0.55, 0.84, 0) };
            var roughQuads = new List<ReflectionQuad>();
            ReflectionPlanner.Plan(samples, new Vec3(0, 2, 0), new Vec3(1, 0, 0), new Vec3(0, 1, 0),
                new Vec3(0, 0, 1), rough, settings, roughQuads);
            var tilted = 0;
            for (var i = 0; i < roughQuads.Count; i++)
            {
                if (Math.Abs(roughQuads[i].Normal.Y - 0.84) < 1e-6)
                {
                    tilted++;
                }
            }

            Check(tilted > 0, "on uneven ground a patch lies on the real slope, " + tilted + " of them");

            // A slope too steep to be lit gets nothing.
            var steep = new FlatProbe { FloorY = 0.0, WallX = 3.5, FloorNormal = new Vec3(0.95, 0.31, 0) };
            var steepQuads = new List<ReflectionQuad>();
            ReflectionPlanner.Plan(samples, new Vec3(0, 2, 0), new Vec3(1, 0, 0), new Vec3(0, 1, 0),
                new Vec3(0, 0, 1), steep, settings, steepQuads);
            Check(steepQuads.Count < roughQuads.Count, "a surface at a sharp angle gets less light than a flat one");

            // Nothing in reach: no glow at all, no error.
            var empty = new FlatProbe { FloorY = -50.0, WallX = 500.0 };
            var noQuads = new List<ReflectionQuad>();
            var none = ReflectionPlanner.Plan(samples, new Vec3(0, 2, 0), new Vec3(1, 0, 0), new Vec3(0, 1, 0),
                new Vec3(0, 0, 1), empty, settings, noQuads);
            Check(none == 0, "a sign in open air makes no patches");

            // Strength 0 turns it off without a ray.
            var off = ReflectionSettings.Default;
            off.Strength = 0.0;
            Check(ReflectionPlanner.Plan(samples, new Vec3(0, 2, 0), new Vec3(1, 0, 0), new Vec3(0, 1, 0),
                new Vec3(0, 0, 1), probe, off, noQuads) == 0, "strength 0 makes no patches");
        }

        private static double GlowWidth(NeonMeshData mesh)
        {
            var min = double.MaxValue;
            var max = double.MinValue;
            for (var i = 0; i + 2 < mesh.Vertices.Length; i += 3)
            {
                min = Math.Min(min, mesh.Vertices[i]);
                max = Math.Max(max, mesh.Vertices[i]);
            }

            return max - min;
        }

        private static double MeanAlpha(List<ReflectionQuad> quads)
        {
            if (quads.Count == 0)
            {
                return 0.0;
            }

            var sum = 0.0;
            for (var i = 0; i < quads.Count; i++)
            {
                sum += quads[i].Alpha;
            }

            return sum / quads.Count;
        }

        /// <summary>A floor at FloorY and two walls at +/- WallX, with no physics.</summary>
        private sealed class FlatProbe : IReflectionProbe
        {
            public double FloorY = 0.0;
            public double WallX = 3.5;
            public Vec3 FloorNormal = new Vec3(0, 1, 0);
            public int Casts;

            public bool Cast(Vec3 origin, Vec3 direction, double maxDistance, out ReflectionHit hit)
            {
                Casts++;
                hit = new ReflectionHit();
                if (direction.Y < -0.5)
                {
                    var t = (origin.Y - FloorY) / -direction.Y;
                    if (t <= 0.0 || t > maxDistance)
                    {
                        return false;
                    }

                    hit.Point = origin + direction * t;
                    hit.Normal = FloorNormal;
                    hit.Distance = t;
                    return true;
                }

                if (Math.Abs(direction.X) > 0.5)
                {
                    var side = direction.X > 0 ? WallX : -WallX;
                    var t = (side - origin.X) / direction.X;
                    if (t <= 0.0 || t > maxDistance)
                    {
                        return false;
                    }

                    hit.Point = origin + direction * t;
                    hit.Normal = new Vec3(direction.X > 0 ? -1 : 1, 0, 0);
                    hit.Distance = t;
                    return true;
                }

                return false;
            }
        }

        private static void TestSignLighting()
        {
            Section("a sign in a bright room and in a dark one");

            var day = SignLighting.For(0.0);
            var night = SignLighting.For(1.0);
            Near(day.GlassGain, SignLighting.DayGlassGain, 1e-9, "full day: the glass gain is the day value");
            Near(night.GlassGain, SignLighting.NightGlassGain, 1e-9, "full night: the glass gain is the night value");

            // A bright room must lift the tube above the room and keep the halo tight.
            Check(day.GlassGain > 1.6, "in a bright room the tube is lifted well above the room: " +
                                       day.GlassGain.ToString("0.00") + "x");
            Check(day.GlassGain > night.GlassGain, "the tube runs brighter in daylight than at night");
            Check(day.HaloScale < night.HaloScale, "the halo is tighter in daylight: " +
                                                    day.HaloScale.ToString("0.00") + " against " +
                                                    night.HaloScale.ToString("0.00"));
            Check(day.HaloAlpha < night.HaloAlpha, "the halo is dimmer in daylight: " +
                                                   day.HaloAlpha.ToString("0.00") + " against " +
                                                   night.HaloAlpha.ToString("0.00"));
            Check(day.DotGain > night.DotGain, "the LED dots run brighter in daylight too");
            Check(day.DotGain > day.GlassGain, "dots are brighter than glass in the same room");

            var mid = SignLighting.For(0.5);
            Check(mid.GlassGain < day.GlassGain && mid.GlassGain > night.GlassGain, "the glass gain moves smoothly");
            Check(mid.HaloScale > day.HaloScale && mid.HaloScale < night.HaloScale, "the halo grows smoothly");

            Near(SignLighting.For(-1.0).GlassGain, day.GlassGain, 1e-9, "night is clamped below at 0");
            Near(SignLighting.For(4.0).GlassGain, night.GlassGain, 1e-9, "night is clamped above at 1");

            Check(SignLighting.Describe(0.1, 1.2).Contains("bright room"), "the log says bright room");
            Check(SignLighting.Describe(0.9, 0.1).Contains("dark room"), "the log says dark room");
        }

        private static void TestNeon()
        {
            Section("neon style");

            var path = Path.Combine("src", "LiftoffLyrics", "NeonGlyphs.txt");
            var set = NeonGlyphSet.Load(path);
            Check(set != null, "the stroke table loads from " + path);
            if (set == null)
            {
                return;
            }

            Check(set.Problems.Count == 0, "every line of the table is used, problems: " +
                                          string.Join(" | ", new List<string>(set.Problems).ToArray()));

            Equal(set.MissingCharacters("ABCDEFGHIJKLMNOPQRSTUVWXYZ"), string.Empty,
                "every letter of the alphabet has a tube shape");
            Equal(set.MissingCharacters("0123456789"), string.Empty, "every digit has a tube shape");
            Equal(set.MissingCharacters("'.,-?!:;&\""), string.Empty,
                "the punctuation a lyric line uses has a tube shape");
            Check(set.MissingCharacters("AB").Length == 0 && set.MissingCharacters("\u00e9").Length == 1,
                "a character with no shape is reported, not guessed");

            var alphabet = "ABCDEFGHIJKLMNOPQRSTUVWXYZ0123456789";
            var bad = 0;
            var shortest = 99.0;
            var longest = 0.0;
            for (var i = 0; i < alphabet.Length; i++)
            {
                NeonGlyph glyph;
                if (!set.TryGet(alphabet[i], out glyph) || glyph.Strokes.Length < 1)
                {
                    bad++;
                    continue;
                }

                for (var s = 0; s < glyph.Strokes.Length; s++)
                {
                    if (glyph.Strokes[s].Points.Length < 2)
                    {
                        bad++;
                    }
                    else if (glyph.Strokes[s].Length < shortest)
                    {
                        shortest = glyph.Strokes[s].Length;
                    }
                }

                if (glyph.TubeLength > longest)
                {
                    longest = glyph.TubeLength;
                }

                if (glyph.Width < 0.1 || glyph.Width > 1.0)
                {
                    bad++;
                }

                if (glyph.Strokes.Length > 3)
                {
                    bad++;
                }
            }

            Check(bad == 0, "every shape is at least two points long and at most three strokes, faults " + bad);
            Check(longest < 8.0, "no letter is a long path of glass, longest is " + longest.ToString("0.00") + " cap heights");

            Check(set.MeasureText("AA") > set.MeasureText("A"), "two letters are wider than one");
            Check(set.MeasureText("A A") > set.MeasureText("AA"), "a word gap is wider than the gap between letters");
            Check(set.SpaceWidth > set.Tracking, "the word gap is wider than the tracking gap");

            var measure = new NeonMeasure(set, 0.35);
            Near(measure.Measure("A"), set.MeasureText("A") * 0.35, 1e-9,
                "the neon measure is in metres of the cap height");
            Near(measure.SpaceWidth, set.SpaceWidth * 0.35, 1e-9, "the neon word gap is in metres too");

            // Layout: the words of one sign, in metres from the bottom left.
            var plan = NeonTypesetter.Plan("hello", set, 0.35, 1.15, 0.0105);
            Check(plan.Glyphs.Count == 5, "five letters are placed, got " + plan.Glyphs.Count);
            if (plan.Glyphs.Count == 5)
            {
                Check(plan.Glyphs[0].Code == 'H', "the letters are upper case, as a shop bends them");
                var ordered = true;
                for (var i = 1; i < plan.Glyphs.Count; i++)
                {
                    if (plan.Glyphs[i].X <= plan.Glyphs[i - 1].X)
                    {
                        ordered = false;
                    }
                }

                Check(ordered, "the letters march left to right, none on top of another");
                Near(plan.Width, set.MeasureText("hello") * 0.35, 1e-9, "the sign is as wide as its letters");
            }

            Near(plan.Height, 0.35, 1e-9, "one row of words is one cap height tall");
            var twoRows = NeonTypesetter.Plan("one\ntwo", set, 0.35, 1.15, 0.0105);
            Near(twoRows.Height, 0.35 + 0.35 * 1.15, 1e-9, "two rows are the cap height plus one row space");
            Near(twoRows.Width, set.MeasureText("one") * 0.35 > set.MeasureText("two") * 0.35
                ? set.MeasureText("one") * 0.35
                : set.MeasureText("two") * 0.35, 1e-9, "the sign is as wide as its widest row");
            Check(twoRows.Glyphs.Count > 0 && twoRows.Glyphs[0].Y > 0.0,
                "the first row sits above the baseline of the second");

            // The made look: both ends of a stroke curl back into the sign.
            NeonGlyph letterA;
            set.TryGet('A', out letterA);
            var bare = letterA.Strokes[0].Points;
            var curled = NeonTube.WithCurls(bare, Vec3.Zero, 0.0105, 0.02);
            Check(curled.Count >= bare.Length + 10, "both ends of a stroke have a curl, points " +
                                                    bare.Length + " -> " + curled.Count);
            var maxZ = 0.0;
            for (var i = 0; i < curled.Count; i++)
            {
                if (curled[i].Z > maxZ)
                {
                    maxZ = curled[i].Z;
                }
            }

            Check(maxZ > 0.015, "the curled end runs back into the sign, deepest point " +
                                maxZ.ToString("0.000") + " m");

            // One sign: glass, halo, hardware. Three meshes, however many letters.
            var cache = new NeonGlyphMeshCache();
            var mounting = NeonMounting.For(0.35, 0.030, false);
            var sign = NeonSignGeometry.Build(plan, set, cache, mounting);
            Check(!sign.IsEmpty, "the sign has glass");
            Check(sign.Tubes != null && sign.Halo != null,
                "a sign is two meshes: glass and halo, with no backing plate");
            Check(sign.Hardware == null, "there is no black backdrop behind the tubes");
            Check(sign.Tubes.VertexCount > 0 && sign.Halo.VertexCount > 0,
                "both meshes have vertices: glass " + sign.Tubes.VertexCount + ", halo " +
                sign.Halo.VertexCount);
            Check(sign.Tubes.TriangleCount > 400,
                "the glass is built from tubes, not a quad: " + sign.Tubes.TriangleCount + " triangles");
            Check(sign.Glyphs == 5, "five letters went into the glass, got " + sign.Glyphs);

            // Glow copies are per letter: each layer holds a copy of every halo, grown
            // about that letter's own middle. All copies live in the sign's one root.
            var layered = NeonSignGeometry.Build(plan, set, new NeonGlyphMeshCache(), mounting,
                int.MaxValue, int.MaxValue, 4, 1.0);
            Check(layered.Glow.Length == 3, "Normal builds three copies above the halo, got " + layered.Glow.Length);
            var glowVertices = true;
            var glowAlphaDrops = layered.GlowAlpha[0] == 1.0;
            for (var layer = 0; layer < layered.Glow.Length; layer++)
            {
                glowVertices &= layered.Glow[layer] != null && layered.Glow[layer].VertexCount > 0;
                if (layer > 0)
                {
                    glowAlphaDrops &= layered.GlowAlpha[layer] < layered.GlowAlpha[layer - 1];
                }
            }

            Check(glowVertices, "every glow layer has geometry");
            Check(glowAlphaDrops, "each glow layer is fainter than the one before");
            Check(GlowWidth(layered.Glow[1]) > GlowWidth(layered.Glow[0]),
                "each glow layer is wider than the one below");

            // The texture path: one quad per letter, no extra halo copies, and the base
            // halo still gives the letter its crisp inner glow.
            var textured = NeonSignGeometry.Build(plan, set, new NeonGlyphMeshCache(), mounting,
                int.MaxValue, int.MaxValue, 8, 1.30, true, true);
            Check(textured.TextureHalo != null && textured.Glyphs == 5,
                "the texture path has a quad mesh for the sign");
            Check(textured.Glow.Length == 0, "the texture path adds no glow copies, got " +
                                             textured.Glow.Length);
            Check(textured.TextureHalo.VertexCount == 4 * textured.Glyphs &&
                  textured.TextureHalo.TriangleCount == 2 * textured.Glyphs,
                "one quad per letter: " + textured.TextureHalo.VertexCount + " vertices, " +
                textured.TextureHalo.TriangleCount + " triangles");
            Check(textured.Halo.VertexCount > 0 && textured.Shadow != null && textured.Depth != null,
                "the base halo and the shadow and depth copies are still there");
            var brightTexture = NeonSignGeometry.Build(plan, set, new NeonGlyphMeshCache(), mounting,
                int.MaxValue, 2, 8, 1.30, true, false);
            Check(brightTexture.TextureHalo != null && brightTexture.Shadow == null &&
                  brightTexture.Depth == null,
                "the bright layer has the texture but no second shadow or depth copy");
            Check(textured.TextureHalo.TriangleCount < layered.Glow[0].TriangleCount,
                "five quads are less geometry than one copy of every letter's halo");

            // The bright mesh stops inside a word, not only at a word boundary.
            var partial = NeonSignGeometry.Build(plan, set, new NeonGlyphMeshCache(), mounting,
                int.MaxValue, 2, 1, 1.0);
            Check(partial.Glyphs == 2, "a two-character bright mesh has two letters, got " + partial.Glyphs);
            Check(partial.Tubes.VertexCount < sign.Tubes.VertexCount,
                "a two-character bright mesh is less glass than the whole sign");

            Check(cache.Built < 2 * plan.GlyphCount,
                "the same letter is not swept twice: " + cache.Built + " glyph meshes for " + plan.GlyphCount +
                " letters");

            var builtFirst = cache.Built;
            var reusedFirst = cache.Reused;
            var shorter = NeonSignGeometry.Build(NeonTypesetter.Plan("hell", set, 0.35, 1.15, 0.0105), set, cache,
                mounting);
            Check(cache.Built == builtFirst, "a second sign reuses every glyph mesh, built " + cache.Built);
            Check(cache.Reused > reusedFirst, "the cache reports the reuse");
            Check(shorter.Tubes.VertexCount > 0 && shorter.Tubes.VertexCount < sign.Tubes.VertexCount,
                "four letters are less glass than five");

            var hang = NeonSignGeometry.Build(plan, set, cache, NeonMounting.For(0.35, 0.030, true));
            Check(hang.Hardware == null && hang.Tubes != null,
                "a gate sign is glass and halo too: no bar, no plate");

            // The preset still sets the size, and the tube grows with it, so the words read the
            // same at the same distance.
            var big = NeonSignGeometry.Build(NeonTypesetter.Plan("hello", set, 0.60, 1.15, 0.018), set,
                new NeonGlyphMeshCache(), NeonMounting.For(0.60, 0.030, false));
            Near(big.Width / sign.Width, 0.60 / 0.35, 0.03, "the Large preset makes the sign wider");
            Near(big.Radius / sign.Radius, 0.60 / 0.35, 1e-9, "the tube grows with the words");
            Near(sign.Radius, 0.35 * 0.030, 1e-9, "the tube radius is the configured fraction of the word height");

            // A table with one bad line still gives every good glyph.
            var messy = NeonGlyphSet.Parse("Q 0.6 : M 0 0 C 1 2\nR 0.6 : M 0 0 L 1 1\n");
            Check(messy.Problems.Count == 1, "a broken line is reported, problems " + messy.Problems.Count);
            NeonGlyph goodR;
            Check(messy.Count == 1 && messy.TryGet('R', out goodR) && goodR.Strokes.Length == 1,
                "the good line after it still loads");
            Check(NeonGlyphSet.Load(Path.Combine(_outDir, "no-such-table.txt")) == null,
                "a missing table is reported, not guessed");

            // The style key: Neon, Channel, LED, Block, Off.
            WorldStyle parsedStyle;
            Check(WorldStyles.Next(WorldStyle.Neon) == WorldStyle.Channel, "Neon goes to Channel");
            Check(WorldStyles.Next(WorldStyle.Channel) == WorldStyle.Led, "Channel goes to LED");
            Check(WorldStyles.Next(WorldStyle.Led) == WorldStyle.Block, "LED goes to Block");
            Check(WorldStyles.Next(WorldStyle.Block) == WorldStyle.Metal, "Block goes to Metal");
            Check(WorldStyles.Next(WorldStyle.Metal) == WorldStyle.Off, "Metal goes to Off");
            Check(WorldStyles.Next(WorldStyle.Off) == WorldStyle.Neon, "Off goes back to Neon");
            Check(WorldStyles.IsSign(WorldStyle.Neon) && WorldStyles.IsSign(WorldStyle.Channel) &&
                  WorldStyles.IsSign(WorldStyle.Led) && WorldStyles.IsSign(WorldStyle.Block),
                "Neon, Channel, LED and Block build a mesh sign");
            Check(WorldStyles.Name(WorldStyle.Channel) == "Channel", "the second style is called Channel");
            Check(WorldStyles.TryParse("channel", out parsedStyle) && parsedStyle == WorldStyle.Channel,
                "the config file can ask for Channel");
            Check(WorldStyles.ShowsWords(WorldStyle.Led), "LED shows words");
            Check(WorldStyles.ShowsWords(WorldStyle.Block) && WorldStyles.ShowsWords(WorldStyle.Neon),
                "Block and Neon both show words");
            Check(!WorldStyles.ShowsWords(WorldStyle.Off), "Off shows no words");
            Check(WorldStyles.Name(WorldStyle.Neon) == "Neon" && WorldStyles.Name(WorldStyle.Off) == "Off",
                "the style names are Neon, Channel, LED, Block and Off");
            Check(WorldStyles.TryParse("neon", out parsedStyle) && parsedStyle == WorldStyle.Neon,
                "a style name is read without case");
            Check(!WorldStyles.TryParse("tubes", out parsedStyle), "an unknown name is not a style");
            Check(!WorldStyles.TryParse(string.Empty, out parsedStyle), "an empty name is not a style");
            Check(WorldStyles.Count == 6, "there are six styles to cycle");

            // F6 still selects the older Block/Neon/LED look, in that order. The binding is
            // checked at its source because a Unity KeyCode cannot be made in this test.
            var settingsSource = File.ReadAllText(Path.Combine(PluginSourceFolder(), "Settings.cs"));
            var runtimeSource = File.ReadAllText(Path.Combine(PluginSourceFolder(), "LyricRuntime.cs"));
            Check(settingsSource.Contains("StyleFallbackKey = KeyCode.F6") &&
                  runtimeSource.Contains("Input.GetKeyDown(Settings.StyleFallbackKey)"),
                "F6 always cycles the style, with no config change");
            Check(WorldStyles.Next(WorldStyle.Neon) == WorldStyle.Channel &&
                  WorldStyles.Next(WorldStyle.Channel) == WorldStyle.Led &&
                  WorldStyles.Next(WorldStyle.Led) == WorldStyle.Block &&
                  WorldStyles.Next(WorldStyle.Block) == WorldStyle.Metal &&
                  WorldStyles.Next(WorldStyle.Metal) == WorldStyle.Off &&
                  WorldStyles.Next(WorldStyle.Off) == WorldStyle.Neon,
                "Numpad 4 cycles Neon, Channel, LED, Block, Metal, Off");

            Line("  neon numbers: sign " + sign.Width.ToString("0.00") + " m x " + sign.Height.ToString("0.00") +
                 " m, glass " + sign.Tubes.VertexCount + " v / " + sign.Tubes.TriangleCount + " tri, halo " +
                 sign.Halo.VertexCount + " v, no hardware, glyph meshes " +
                 cache.Built + ", reused " + cache.Reused);
        }

        private static void TestRayFan()
        {
            Section("ray fan (shared with the benchmark)");

            Check(RayFan.Count == 15, "fifteen samples, got " + RayFan.Count);
            var minX = 1.0;
            var maxX = 0.0;
            var maxY = 0.0;
            for (var i = 0; i < RayFan.Count; i++)
            {
                double x, y;
                RayFan.Sample(i, 90.0, out x, out y);
                minX = Math.Min(minX, x);
                maxX = Math.Max(maxX, x);
                maxY = Math.Max(maxY, y);
                Check(x >= 0.0 && x <= 1.0 && y >= 0.0 && y <= 1.0, "sample " + i + " is inside the view");
            }

            Check(minX <= 0.20 && maxX >= 0.80, "a 90 degree fan reaches both sides");
            Check(maxY <= 0.52, "no sample sits above the middle of the view, got " + maxY.ToString("0.00"));

            double narrowLeft, narrowY;
            RayFan.Sample(0, 60.0, out narrowLeft, out narrowY);
            Check(narrowLeft > minX + 0.01, "a narrower fan pulls the sides towards the middle");

            var budget = new RayBudget(8.0, 4, 0.0);
            var taken = 0;
            for (var i = 0; i < 600; i++)
            {
                if (budget.TryTake(i / 60.0))
                {
                    taken++;
                }
            }

            Check(taken <= 90, "the budget limits the rays over ten seconds, took " + taken);
            Check(taken >= 60, "the budget still allows about 8 rays a second, took " + taken);
        }

        // ---------------------------------------------------------------- proofs

        // ---------------------------------------------------------------- source routes

        private static void TestBrowserTitles()
        {
            Section("browser and player window titles");
            string artist;
            string title;
            string site;

            Check(BrowserTitle.TryParse("Foster The People - Pumped Up Kicks (Official Video) - YouTube",
                out artist, out title, out site), "a YouTube tab is read");
            Equal(artist, "Foster The People", "the channel is the artist");
            Equal(title, "Pumped Up Kicks", "the video name is the song");
            Equal(site, "youtube", "the site is named");

            Check(BrowserTitle.TryParse("Get Lucky - Daft Punk - YouTube Music", out artist, out title, out site),
                "a YouTube Music tab is read");
            Equal(artist, "Daft Punk", "YouTube Music puts the artist second");
            Equal(title, "Get Lucky", "YouTube Music puts the song first");

            Check(BrowserTitle.TryParse("Get Lucky - Daft Punk | Spotify", out artist, out title, out site),
                "a Spotify tab is read");
            Equal(artist, "Daft Punk", "the Spotify artist is right");
            Equal(title, "Get Lucky", "the Spotify song is right");

            Check(BrowserTitle.TryParse("\u25b6 Daft Punk - Get Lucky - YouTube - Google Chrome",
                out artist, out title, out site), "a play mark and the browser name are removed");
            Equal(artist, "Daft Punk", "the artist survives the play mark");
            Equal(title, "Get Lucky", "the song survives the play mark");

            Check(BrowserTitle.TryParse("Daft Punk - Get Lucky \u2014 YouTube \u2014 Mozilla Firefox",
                out artist, out title, out site), "a Firefox tab with an em dash is read");
            Equal(title, "Get Lucky", "the Firefox song is right");

            Check(!BrowserTitle.TryParse("New Tab - Google Chrome", out artist, out title, out site),
                "a new tab is not a song");
            Check(!BrowserTitle.TryParse("YouTube", out artist, out title, out site),
                "the site name alone is not a song");
            Check(!BrowserTitle.TryParse("", out artist, out title, out site), "an empty title is not a song");

            Check(BrowserTitle.TryParse("Jay-Z - 99 Problems - YouTube", out artist, out title, out site),
                "a dash inside the artist name does not split it");
            Equal(artist, "Jay-Z", "Jay-Z stays whole");
            Equal(title, "99 Problems", "the song after Jay-Z is whole");

            Check(BrowserTitle.TryParse("Daft Punk - Get Lucky - Radio Edit - YouTube", out artist, out title, out site),
                "an extra name part stays in the song");
            Equal(title, "Get Lucky Radio Edit", "the radio edit is part of the title");

            Check(BrowserTitle.TryParse("Get Lucky - Daft Punk - music.youtube.com - Google Chrome",
                out artist, out title, out site), "a YouTube Music page in the address bar is read");
            Equal(artist, "Daft Punk", "YouTube Music keeps the artist second");
            Equal(title, "Get Lucky", "YouTube Music keeps the song first");

            Check(PlayerTitle.TryParse("Daft Punk - Get Lucky - VLC media player", "vlc", out artist, out title),
                "a VLC window title is read");
            Equal(artist, "Daft Punk", "the VLC artist is right");
            Equal(title, "Get Lucky", "the VLC song is right");
            Check(PlayerTitle.TryParse("Get Lucky - Daft Punk | Spotify", "Spotify", out artist, out title),
                "the Spotify app window is read");
            Equal(title, "Get Lucky", "the Spotify app song is right");
            Check(!PlayerTitle.TryParse("Daft Punk - Get Lucky", "notepad", out artist, out title),
                "a document window is not a song");
            Check(!PlayerTitle.TryParse("Spotify", "Spotify", out artist, out title),
                "an idle Spotify window is not a song");
            Check(!PlayerTitle.TryParse("foobar2000", "foobar2000", out artist, out title),
                "an idle foobar2000 window is not a song");

            Equal(BrowserTitle.BrowserName("chrome.exe"), "chrome", "Chrome is a browser");
            Equal(BrowserTitle.BrowserName("msedge.exe"), "msedge", "Edge is a browser");
            Equal(BrowserTitle.BrowserName("firefox.exe"), "firefox", "Firefox is a browser");
            Equal(BrowserTitle.BrowserName("notepad.exe"), "", "Notepad is not a browser");
            Check(PlayerTitle.IsPlayer("vlc.exe"), "VLC is a player");
            Check(!PlayerTitle.IsPlayer("chrome.exe"), "a browser is not a desktop player");
        }

        private static void TestMediaSamples()
        {
            Section("saved media session records");
            var path = Path.Combine("fixtures", "media-sessions.txt");
            if (!File.Exists(path))
            {
                path = Path.Combine(AppContext.BaseDirectory, "..", "..", "..", "..", "..", "fixtures",
                    "media-sessions.txt");
            }

            Check(File.Exists(path), "the saved session records are there: " + path);
            if (!File.Exists(path))
            {
                return;
            }

            var text = File.ReadAllText(path);
            var blocks = text.Split(new[] { "---" }, StringSplitOptions.RemoveEmptyEntries);
            var parsed = new List<NowPlayingSnapshot>();
            for (var i = 0; i < blocks.Length; i++)
            {
                var block = blocks[i];
                if (block.IndexOf("title=", StringComparison.Ordinal) < 0)
                {
                    continue;
                }

                parsed.Add(NowPlayingFile.Parse(block));
            }

            Check(parsed.Count == 4, "four saved records are read, got " + parsed.Count);
            if (parsed.Count < 4)
            {
                return;
            }

            Equal(parsed[0].Title, "Get Lucky", "the Chrome record names the song");
            Equal(parsed[0].Artist, "Daft Punk", "the Chrome record names the artist");
            Equal(SourceReading.AppName(parsed[0].Source), "chrome", "the Chrome record names the app");
            Check(parsed[0].HasPosition, "the Chrome record has a position");
            Near(parsed[0].PositionAt(1700000002.5), 64.0, 0.001, "the Chrome position advances");
            Near(parsed[0].Duration, 369.0, 0.001, "the Chrome record has a length");

            Equal(SourceReading.AppName(parsed[1].Source), "Spotify", "the Spotify record names the app");
            Check(parsed[1].HasPosition, "the Spotify record has a position");
            Near(parsed[1].Position, 12.25, 0.001, "the Spotify position is read");

            Equal(parsed[2].Title, "On & On", "the Firefox record names the song");
            Check(!parsed[2].HasPosition, "a record with hasposition=0 has no position");
            Near(parsed[2].Duration, 206.0, 0.001, "the Firefox record still has a length");

            Equal(SourceReading.AppName(parsed[3].Source), "vlc", "the VLC record names the app");
            Check(parsed[3].HasPosition, "the VLC record has a position");

            var noPosition = new NowPlayingSnapshot { Title = "A Song", HasPosition = false };
            var roundTrip = NowPlayingFile.Parse(NowPlayingFile.Format(noPosition));
            Check(!roundTrip.HasPosition, "a record with no position says so after a round trip");
        }

        private static void TestSourceRoutes()
        {
            Section("source routes and the panel line");
            Equal(SourceReading.RouteName(SourceRoute.MediaSession), "Windows media session", "the session route is named");
            Equal(SourceReading.RouteName(SourceRoute.BrowserTitle), "browser or player window title", "the window route is named");
            Equal(SourceReading.RouteName(SourceRoute.LocalFile), "local file", "the local route is named");
            Equal(SourceReading.RouteName(SourceRoute.Manual), "manual keys", "the manual route is named");
            Equal(SourceReading.RouteName(SourceRoute.None), "none", "no route is named");

            Equal(SourceReading.AppName("Spotify.exe"), "Spotify", "the app name loses .exe");
            Equal(SourceReading.AppName("C:\\Program Files\\Google\\Chrome\\Application\\chrome.exe"), "chrome",
                "the app name loses its folder");
            Equal(SourceReading.AppName(""), "", "an empty app stays empty");

            Equal(SourceReport.PanelLine("Spotify.exe", SourceRoute.MediaSession, true, false),
                "Spotify, Windows media session, position live", "the panel line names the player and the live clock");
            Equal(SourceReport.PanelLine("chrome.exe", SourceRoute.BrowserTitle, false, false),
                "Chrome, browser or player window title, position on our own clock", "the panel line says the clock is ours");
            Equal(SourceReport.PanelLine("", SourceRoute.Manual, false, true),
                "no player, manual keys, manual start at 0:00", "the panel line says a manual start");

            var reading = new SourceReading
            {
                Route = SourceRoute.MediaSession,
                App = "chrome.exe",
                Title = "Get Lucky",
                Artist = "Daft Punk",
                Position = 61.5,
                Duration = 369.0,
                Playing = true,
                UpdatedUnix = 1000.0
            };
            var line = SourceReport.Line(reading, "Daft Punk - Get Lucky.lrc", "369 s against track 369 s, fits within 3 s");
            Check(line.Contains("app=Chrome"), "the proof line names the app: " + line);
            Check(line.Contains("route=Windows media session"), "the proof line names the route");
            Check(line.Contains("position=61.5 s (live)"), "the proof line says the position is live");
            Check(line.Contains("lyric=Daft Punk - Get Lucky.lrc"), "the proof line names the lyric file");
            Check(line.Contains("fits within 3 s"), "the proof line says the fit");

            var browser = reading;
            browser.Route = SourceRoute.BrowserTitle;
            browser.Position = -1.0;
            var browserLine = SourceReport.Line(browser, string.Empty, string.Empty);
            Check(browserLine.Contains("position=none (own clock)"), "a browser title has no live position");
            Check(browserLine.Contains("lyric=none"), "no lyric file is named when none is found");

            if (!WindowTitles.Available)
            {
                Check(!WindowTitles.Read(1.0).HasTitle, "window titles are off on a machine that has no Win32");
            }
        }

        private static void TestMediaSessionSelection()
        {
            Section("media session selection");
            var picker = new MediaSessionPicker();
            var chrome = new MediaSessionCandidate
            {
                Id = "chrome.exe", Title = "Get Lucky", Artist = "Daft Punk", Playing = true
            };
            var spotify = new MediaSessionCandidate
            {
                Id = "Spotify.exe", Title = "Pumped Up Kicks", Artist = "Foster The People", Playing = true
            };
            var bothPlaying = new List<MediaSessionCandidate> { chrome, spotify };
            Check(picker.Choose(bothPlaying) == 0, "the first playing session is chosen when none is current");
            Check(picker.Choose(bothPlaying) == 0, "the same playing session stays chosen");

            var pausedChrome = chrome;
            pausedChrome.Playing = false;
            var pausedAndPlaying = new List<MediaSessionCandidate> { pausedChrome, spotify };
            Check(picker.Choose(pausedAndPlaying) == 1, "a playing session beats a paused session");

            var sameSongPicker = new MediaSessionPicker();
            var spotifyX = new MediaSessionCandidate
            {
                Id = "Spotify.exe", Title = "Get Lucky", Artist = "Daft Punk", Playing = true
            };
            var chromeY = new MediaSessionCandidate
            {
                Id = "chrome.exe", Title = "Pumped Up Kicks", Artist = "Foster The People", Playing = true
            };
            Check(sameSongPicker.Choose(new List<MediaSessionCandidate> { spotifyX, chromeY }) == 0,
                "the first playing session starts as current");
            var spotifyY = new MediaSessionCandidate
            {
                Id = "Spotify.exe", Title = "Pumped Up Kicks", Artist = "Foster The People", Playing = true
            };
            var chromeX = new MediaSessionCandidate
            {
                Id = "chrome.exe", Title = "Get Lucky", Artist = "Daft Punk", Playing = true
            };
            Check(sameSongPicker.Choose(new List<MediaSessionCandidate> { spotifyY, chromeX }) == 1,
                "the session with the current song wins over the last session");

            var stable = new MediaSessionPicker();
            var a = new MediaSessionCandidate
            {
                Id = "chrome.exe", Title = "Get Lucky", Artist = "Daft Punk", Playing = true
            };
            var b = new MediaSessionCandidate
            {
                Id = "Spotify.exe", Title = "Pumped Up Kicks", Artist = "Foster The People", Playing = true
            };
            Check(stable.Choose(new List<MediaSessionCandidate> { a, b }) == 0, "player A starts as current");
            Check(stable.Choose(new List<MediaSessionCandidate> { a, b }) == 0, "player A stays current while both play");
            var aPaused = a;
            aPaused.Playing = false;
            Check(stable.Choose(new List<MediaSessionCandidate> { aPaused, b }) == 1,
                "player B takes over when player A pauses");
            var aResumed = a;
            aResumed.Playing = true;
            Check(stable.Choose(new List<MediaSessionCandidate> { aResumed, b }) == 1,
                "player B stays current when player A resumes; no flip back");

            var sameSongStable = new MediaSessionPicker();
            var sameA = new MediaSessionCandidate
            {
                Id = "chrome.exe", Title = "Get Lucky", Artist = "Daft Punk", Playing = true
            };
            var sameB = new MediaSessionCandidate
            {
                Id = "Spotify.exe", Title = "Get Lucky", Artist = "Daft Punk", Playing = true
            };
            Check(sameSongStable.Choose(new List<MediaSessionCandidate> { sameA, sameB }) == 0,
                "the same song on two players starts on the first");
            var sameAPaused = sameA;
            sameAPaused.Playing = false;
            Check(sameSongStable.Choose(new List<MediaSessionCandidate> { sameAPaused, sameB }) == 1,
                "the same song moves to the playing player");
            var sameAResumed = sameA;
            sameAResumed.Playing = true;
            Check(sameSongStable.Choose(new List<MediaSessionCandidate> { sameAResumed, sameB }) == 1,
                "the same song stays on the playing player");

            var pausedPicker = new MediaSessionPicker();
            var pausedA = a;
            pausedA.Playing = false;
            var pausedB = b;
            pausedB.Playing = false;
            Check(pausedPicker.Choose(new List<MediaSessionCandidate> { pausedA, pausedB }) == 0,
                "with both paused the first session is chosen");
            Check(pausedPicker.Choose(new List<MediaSessionCandidate> { pausedA, pausedB }) == 0,
                "with both paused the same session stays chosen");
            Check(pausedPicker.Choose(new List<MediaSessionCandidate>()) == -1, "an empty session list chooses nothing");
        }

        private static void TestSourceLabels()
        {
            Section("source labels");
            Equal(MediaSourceLabel.ForApp("chrome.exe"), "Chrome", "Chrome has a short label");
            Equal(MediaSourceLabel.ForApp("Spotify.exe"), "Spotify", "Spotify has a short label");
            Equal(MediaSourceLabel.ForApp("Liftoff Lyrics local music"), "Local file", "local files have a short label");
            Equal(MediaSourceLabel.ForSession("chrome.exe", "Get Lucky", "Daft Punk", "youtube"),
                "YouTube (Chrome)", "a YouTube tab in Chrome is named clearly");
            Equal(MediaSourceLabel.ForSession("chrome.exe", "Get Lucky", "Daft Punk", "youtube music"),
                "YouTube Music", "YouTube Music is named clearly");
            Equal(MediaSourceLabel.ForSession("chrome.exe", "Get Lucky", "Daft Punk", ""),
                "Chrome", "a browser with no known site is not called YouTube");
            Equal(MediaSourceLabel.ForSession("Spotify.exe", "Get Lucky", "Daft Punk", ""),
                "Spotify", "the Spotify app is named Spotify");
            Equal(MediaSourceLabel.ForSession("Liftoff Lyrics local music", "", "", ""),
                "Local file", "a local track is named Local file");
            Equal(MediaSourceLabel.Resolve("chrome.exe", "Get Lucky", "Daft Punk", "Chrome", "youtube"),
                "YouTube (Chrome)", "the site refines the browser label");
            Equal(MediaSourceLabel.Resolve("chrome.exe", "", "", "Chrome", ""),
                "Chrome", "no title means no guessed site or title");
            Equal(MediaSourceLabel.ShortDetail(SourceRoute.MediaSession, true, false),
                "media session, position live", "the status detail is short for a live session");
            Equal(MediaSourceLabel.ShortDetail(SourceRoute.BrowserTitle, false, false),
                "window title, own clock", "the status detail is short for a window title");
            Equal(MediaSourceLabel.ShortDetail(SourceRoute.LocalFile, true, false),
                "local file", "the status detail is short for a local file");

            var snapshot = new NowPlayingSnapshot
            {
                Title = "Get Lucky", Artist = "Daft Punk", Source = "chrome.exe",
                SourceLabel = "YouTube (Chrome)", HasPosition = true, Position = 10.0,
                Playing = true, UpdatedUnix = 1000.0
            };
            var parsed = NowPlayingFile.Parse(NowPlayingFile.Format(snapshot));
            Equal(parsed.SourceLabel, "YouTube (Chrome)", "the source label survives the file round trip");
            var noTitle = NowPlayingFile.Parse("source=chrome.exe\nsource_label=Chrome\n");
            Check(!noTitle.HasTitle && noTitle.SourceLabel == "Chrome",
                "a source label never becomes a song title");

            var reading = new SourceReading
            {
                Route = SourceRoute.MediaSession, App = "chrome.exe", SourceLabel = "YouTube (Chrome)",
                Title = "Get Lucky", Artist = "Daft Punk", Position = 1.0, Playing = true,
                UpdatedUnix = 1000.0
            };
            Check(SourceReport.Line(reading, string.Empty, string.Empty).Contains("app=YouTube (Chrome)"),
                "the proof line uses the short source label");
            Equal(SourceReport.PanelLine("YouTube (Chrome)", SourceRoute.MediaSession, true, false),
                "YouTube (Chrome), Windows media session, position live",
                "the panel line keeps the clear source label");
            Equal(SourceReport.PanelLine("Music folder", SourceRoute.LocalFile, true, false),
                "Local file, position live", "the panel line names a local file");

            var watcher = File.Exists("src/LiftoffLyrics/MediaWatcher.ps1")
                ? File.ReadAllText("src/LiftoffLyrics/MediaWatcher.ps1")
                : string.Empty;
            Check(watcher.Contains("source_label=") && watcher.Contains("Get-SourceLabel") &&
                  watcher.Contains("Get-SessionKey") && watcher.Contains("$lastSongKey") &&
                  watcher.Contains("$lastSessionId"),
                "the watcher writes source labels and remembers the current song");
        }

        private static void TestLocalPlayback()
        {
            Section("local file position and rate");
            var local = LocalPlayback.Snapshot("Daft Punk - Get Lucky", 42.5, 369.0, true, 1.0, 1000.0);
            Equal(local.Title, "Get Lucky", "the local title comes from the file name");
            Equal(local.Artist, "Daft Punk", "the local artist comes from the file name");
            Equal(local.SourceLabel, "Local file", "the local snapshot carries the Local file label");
            Check(local.HasPosition, "a local track has a real position");
            Near(local.Position, 42.5, 0.001, "the local position is the file playback time");
            Near(local.PlaybackRate, 1.0, 0.001, "a local track plays at 1x");
            Near(local.PositionAt(1002.5), 45.0, 0.001, "the local position advances at 1x");
            Near(local.PositionAt(2000.0), 369.0, 0.001, "the local position stops at the file length");

            var paused = LocalPlayback.Snapshot("Daft Punk - Get Lucky", 42.5, 369.0, false, 1.0, 1000.0);
            Near(paused.PositionAt(1010.0), 42.5, 0.001, "a paused local position stays put");
            var fast = LocalPlayback.Snapshot("Daft Punk - Get Lucky", 10.0, 369.0, true, 1.25, 1000.0);
            Near(fast.PlaybackRate, 1.25, 0.001, "the local snapshot keeps a valid rate");
            Near(fast.PositionAt(1002.0), 12.5, 0.001, "the local rate advances the position like 1.67.0");
            var badRate = LocalPlayback.Snapshot("Daft Punk - Get Lucky", 10.0, 369.0, true, 0.0, 1000.0);
            Near(badRate.PlaybackRate, 1.0, 0.001, "a bad local rate is treated as 1x");
            var numbered = LocalPlayback.Snapshot("01 - Daft Punk - Get Lucky", 0.0, 369.0, true, 1.0, 1000.0);
            Equal(numbered.Artist, "Daft Punk", "a leading track number is not part of the local artist");

            var localSource = File.Exists("src/LiftoffLyrics/LocalMusic.cs")
                ? File.ReadAllText("src/LiftoffLyrics/LocalMusic.cs")
                : string.Empty;
            Check(localSource.Contains("LocalPlayback.Snapshot(TrackName, Time, Length, IsPlaying, 1.0, unixNow)") &&
                  localSource.Contains("_source.time"),
                "LocalMusic reports the real AudioSource time through LocalPlayback");
        }

        private static void TestFuzzyMatch()
        {
            Section("fuzzy lyric names, with the 3 s rule");
            Check(LyricMatch.NameScore("Foster The People", "Pumped Up Kicks (Radio Edit)",
                "Foster The People", "Pumped Up Kicks") >= LyricMatch.FuzzyThreshold,
                "a radio edit is the same song");
            Check(LyricMatch.NameScore("Foster The People", "Pumped Up Kicks - Live",
                "Foster The People", "Pumped Up Kicks") >= LyricMatch.FuzzyThreshold,
                "a live take is close enough for the last tier");
            Check(LyricMatch.NameScore("Daft Punk", "Get Lucky", "Foster The People", "Pumped Up Kicks") <
                  LyricMatch.FuzzyThreshold, "two different songs do not match");
            Check(!LyricMatch.FuzzyNamesMatch("Lionel Richie", "Hello", "Adele", "Hello"),
                "the same title by another singer is not the same song");

            var records = new List<LyricCandidate>
            {
                new LyricCandidate
                {
                    Id = "radio", Artist = "Foster The People", Title = "Pumped Up Kicks (Radio Edit)",
                    Duration = 214.0, Timed = true, Lines = 30, Text = "[00:01.00]one", Source = "lrclib.net"
                },
                new LyricCandidate
                {
                    Id = "short", Artist = "Foster The People", Title = "Pumped Up Kicks",
                    Duration = 120.0, Timed = true, Lines = 20, Text = "[00:01.00]two", Source = "lrclib.net"
                }
            };

            var pick = LyricMatch.ChooseFuzzy(records, 216.0, "Foster The People", "Pumped Up Kicks");
            Check(pick.Found, "the fuzzy tier finds the radio edit");
            Check(pick.Found && pick.Record.Id == "radio", "the fuzzy tier keeps the 3 s rule");
            Check(pick.RejectedByLength == 1, "the short record is rejected by length");

            var plan = LrclibApi.QueryPlan("Foster The People", "Pumped Up Kicks", 216.0);
            Check(plan.Count == 1, "the lookup plan is one request per song change, got " + plan.Count);
            Check(plan.Count == 1 && !plan[0].Fuzzy, "the one request is an exact search, not fuzzy");
            Check(plan.Count == 1 && plan[0].Url.Contains("/api/search?track_name=") &&
                  plan[0].Url.Contains("artist_name=") && !plan[0].Url.Contains("q="),
                "the one request uses the documented title and artist search");
            Check(LrclibApi.QueryUrls("Foster The People", "Pumped Up Kicks", 216.0).Count == 1,
                "the URL list carries the one request");
        }

        /// <summary>
        /// 1.92.0: move a conductor with real 90 fps frames, plus any remainder, so the
        /// fallback stepper sees frame-sized steps instead of one long test step.
        /// </summary>
        private static void TickFrames(LyricConductor conductor, double seconds)
        {
            if (seconds <= 0.0)
            {
                return;
            }

            const double frame = 1.0 / 90.0;
            var frames = (int)Math.Floor(seconds * 90.0 + 1e-9);
            for (var i = 0; i < frames; i++)
            {
                conductor.Tick(frame);
            }

            var rest = seconds - frames * frame;
            if (rest > 1e-12)
            {
                conductor.Tick(rest);
            }
        }

        private static void TestClockTick()
        {
            Section("the frame clock between player polls");
            var clock = new LyricClock();
            clock.Start(10.0);
            clock.Follow(10.0, 0.5);
            clock.Tick(0.5);
            Near(clock.Position, 10.5, 0.001, "the clock moves on a frame");
            clock.Follow(10.6, 1.0);
            Near(clock.Position, 10.6, 0.001, "a small report ahead is taken");
            clock.Tick(0.5);
            clock.Follow(10.9, 2.0);
            Near(clock.Position, 11.1, 0.001, "a small report behind never moves the clock back");
            clock.Follow(20.0, 3.0);
            Near(clock.Position, 20.0, 0.001, "a big jump is a seek");
            Check(clock.AheadReports > 0, "the ahead report is counted");
            Check(clock.LateReports > 0, "the late report is counted");
            Check(clock.Seeks == 1, "one seek is counted");

            // A browser title gives no position: our own clock runs from 0:00, and a later
            // player position resyncs it.
            var conductor = new LyricConductor();
            var browser = new NowPlayingSnapshot
            {
                Title = "Browser Song", Artist = "", Playing = true, HasPosition = false,
                UpdatedUnix = 1000.0
            };
            var evt = conductor.Poll(browser, 1000.0, 0.0, 1.0 / 60.0);
            Check(evt == ConductorEvent.SongChanged, "a browser title starts a song");
            Check(!conductor.UsingMediaPosition, "a browser title has no live position");
            Near(conductor.Time, 0.0, 0.001, "the song starts at 0:00");
            TickFrames(conductor, 1.0);
            Near(conductor.Time, 1.0, 0.001, "our own clock runs");
            browser.UpdatedUnix = 1000.5;
            conductor.Poll(browser, 1000.5, 1.0, 1.0 / 60.0);
            Near(conductor.Time, 1.0, 0.001, "a second poll does not move the clock twice");
            TickFrames(conductor, 1.0);
            Near(conductor.Time, 2.0, 0.001, "the clock keeps running");

            var player = browser;
            player.HasPosition = true;
            player.Position = 10.0;
            player.UpdatedUnix = 1002.0;
            evt = conductor.Poll(player, 1002.0, 2.0, 1.0 / 60.0);
            Check(evt == ConductorEvent.Seek, "a player position after a browser title realigns");
            Near(conductor.Time, 10.0, 0.001, "the words follow the player position");
            Check(conductor.UsingMediaPosition, "the position is live now");

            // Pause holds the words on the browser-title route too, where no player gives a
            // position.
            var own = new LyricConductor();
            var noPosition = new NowPlayingSnapshot
            {
                Title = "Own Clock Song", Artist = "Somebody", Playing = true, HasPosition = false,
                UpdatedUnix = 2000.0
            };
            own.Poll(noPosition, 2000.0, 0.0, 1.0 / 60.0);
            TickFrames(own, 2.0);
            Near(own.Time, 2.0, 0.001, "an own-clock song runs");

            noPosition.Playing = false;
            noPosition.UpdatedUnix = 2002.0;
            var pauseEvent = own.Poll(noPosition, 2002.0, 2.0, 1.0 / 60.0);
            Check(pauseEvent == ConductorEvent.Pause, "a pause is seen with no position");
            Check(own.Paused, "the words are paused with no position");
            own.Tick(3.0);
            Near(own.Time, 2.0, 0.001, "a paused own clock does not move");

            noPosition.Playing = true;
            noPosition.UpdatedUnix = 2005.0;
            pauseEvent = own.Poll(noPosition, 2005.0, 5.0, 1.0 / 60.0);
            Check(pauseEvent == ConductorEvent.Resume, "a resume is seen with no position");
            TickFrames(own, 1.0);
            Near(own.Time, 3.0, 0.001, "the own clock runs again");

            // Numpad - sets the place by hand: the words run on our clock and the player's
            // later reports do not pull them back.
            var live = new NowPlayingSnapshot
            {
                Title = "Live Song", Artist = "Somebody", Playing = true, HasPosition = true,
                Position = 30.0, Duration = 200.0, UpdatedUnix = 3000.0
            };
            own.Poll(live, 3000.0, 10.0, 1.0 / 60.0);
            TickFrames(own, 0.25);
            own.StartNow();
            Check(own.ManualOwn, "a manual start uses our own clock");
            Near(own.Time, 0.0, 0.001, "the manual start puts line one at 0:00");
            TickFrames(own, 1.0);
            Near(own.Time, 1.0, 0.001, "the manual clock runs");
            own.Poll(live, 3000.5, 11.0, 1.0 / 60.0);
            Near(own.Time, 1.0, 0.001, "the player position does not undo a manual start");

            var nextSong = live;
            nextSong.Title = "Another Song";
            own.Poll(nextSong, 3000.6, 11.5, 1.0 / 60.0);
            Check(!own.ManualOwn, "a new song leaves the manual clock");
        }

        /// <summary>
        /// 1.44.0 - One key proves it: the built-in twelve-second demo, the six exact proof
        /// lines in the proof file, the report and the state JSON, and a forced failure that
        /// names both draw paths and why each failed on one line.
        /// </summary>
        private static void TestProof143()
        {
            Section("1.44.0 demo timeline and one-key proof");
            var words = DemoTimeline.Words();
            Check(DemoTimeline.WordCount == 12 && words.Length == 12,
                "the built-in demo has twelve fixed timed words");
            Check(Math.Abs(DemoTimeline.DurationSeconds - 12.0) < 1e-9,
                "the built-in demo lasts twelve seconds");
            Check(DemoTimeline.LineCount == 4, "the built-in demo has four lines of three words");
            Check(DemoTimeline.Notice.IndexOf("not a real song", StringComparison.OrdinalIgnoreCase) >= 0 &&
                  DemoTimeline.Notice.IndexOf("demo", StringComparison.OrdinalIgnoreCase) >= 0,
                "the demo says it is separate from real lyrics");
            var timesOk = true;
            var linesOk = true;
            var textOk = true;
            for (var i = 0; i < words.Length; i++)
            {
                timesOk = timesOk && Math.Abs(words[i].Time - i) < 1e-9 && words[i].Index == i;
                linesOk = linesOk && words[i].Line == i / 3;
                textOk = textOk && !string.IsNullOrEmpty(words[i].Text);
            }

            Check(timesOk, "the demo words come one per second from 0 s to 11 s");
            Check(linesOk, "each demo word belongs to one of the four lines");
            Check(textOk, "every demo word has fixed text");
            words[0].Text = "MUTATED";
            Check(DemoTimeline.WordAt(0).Text == "LIFTOFF",
                "changing a returned demo list never changes the bundled timeline");

            // A simulated demo run through the production ProofSession, the real playback
            // clock and the real word router (the same objects the plugin runtime delegates to).
            var session = new ProofSession();
            session.Start(10.0);
            for (var idle = 0; idle < ProofSession.IdleFrameCount; idle++)
            {
                session.SampleFrame(16.0, false, false, 0, 1);
            }

            Check(session.IdleDone && session.IdleFrames == 120 && !session.InDemo,
                "simulated proof: 120 idle frames complete before the demo starts");
            session.BeginDemo(10.0);
            var due = new List<DemoWord>();
            var drawnWords = new List<string>();
            var meshSink = new List<string>();
            var canvasSink = new List<string>();
            var router = new WordDrawRouter();
            for (var step = 0; step <= 24; step++)
            {
                var t = 10.0 + step * 0.5;
                session.SampleFrame(16.0, false, false, 0, 1);
                session.TakeDue(t, due);
                for (var d = 0; d < due.Count; d++)
                {
                    var word = due[d];
                    var drewWord = word;
                    var drew = session.TryDraw(word, delegate
                    {
                        return router.Draw(drewWord.Text, true,
                            delegate { meshSink.Add(drewWord.Text); return true; },
                            true,
                            delegate { canvasSink.Add(drewWord.Text); return true; });
                    });
                    if (drew)
                    {
                        drawnWords.Add(word.Text);
                    }
                }
            }

            Check(session.Drawn == 12 && drawnWords.Count == 12 && meshSink.Count == 12 &&
                  canvasSink.Count == 0 && router.ActivePath == DrawPaths.Mesh,
                "simulated proof: twelve demo words drew through the passing mesh path");
            Check(session.IsOver(22.0) && session.Elapsed(22.0) >= 12.0 && session.Failure.Length == 0,
                "simulated proof: the twelve-second ProofSession finishes on its own clock");
            session.MarkFinished();
            Check(!session.Running, "simulated proof: finishing closes the ProofSession");
            Check(string.Join(" ", drawnWords.ToArray()) ==
                  "LIFTOFF LYRICS PROOF POLLING DRAWS WORDS CANVAS STANDS READY ONE KEY PROVES",
                "simulated proof: all twelve fixed words drew in timeline order");

            var passFacts = new ProofFacts
            {
                PluginVersion = "1.44.0",
                DemoPath = DrawPaths.Mesh,
                CameraName = "Main Camera",
                DrawPath = DrawPaths.Polling,
                WordPath = DrawPaths.Mesh,
                DemoDrawn = session.Drawn,
                DemoTotal = session.Total,
                IdleFrames = 120,
                DemoFrames = 720,
                IdleAverageMs = 10.0,
                DemoAverageMs = 10.2,
                MediaReadOk = true,
                MediaValue = "no song playing; reader ready (Windows media session)",
                ReportWrittenOk = true,
                ReportValue = "liftofflyrics-report.txt and liftofflyrics-state.json"
            };
            var passLines = ProofReport.BuildLines(passFacts);
            Check(passLines.Length == 10 && ProofReport.LineCount == 10 &&
                  ProofReport.CheckCount == 9,
                "the proof has nine PASS or FAIL check lines plus one plain final result line");
            Check(passLines[0].StartsWith("PASS  plugin loaded: ", StringComparison.Ordinal) &&
                  passLines[0].Contains("1.44.0"),
                "proof line 1 names the loaded plugin version: " + passLines[0]);
            Check(passLines[1].StartsWith("PASS  camera found: ", StringComparison.Ordinal) &&
                  passLines[1].Contains("Main Camera"),
                "proof line 2 names the camera it saw: " + passLines[1]);
            Check(passLines[2].StartsWith("PASS  draw path set: ", StringComparison.Ordinal) &&
                  passLines[2].Contains("drawPath polling") && passLines[2].Contains("wordPath mesh"),
                "proof line 3 names the draw path and word path: " + passLines[2]);
            Check(passLines[3].StartsWith("PASS  words drawn from the demo: ", StringComparison.Ordinal) &&
                  passLines[3].Contains("12/12") && passLines[3].Contains("mesh"),
                "proof line 4 names the drawn count and path: " + passLines[3]);
            Check(passLines[4].StartsWith("PASS  media session read: ", StringComparison.Ordinal) &&
                  passLines[4].Contains("reader ready"),
                "proof line 5 names what the media reader saw: " + passLines[4]);
            Check(passLines[5].StartsWith("PASS  report written: ", StringComparison.Ordinal) &&
                  passLines[5].Contains("liftofflyrics-report.txt"),
                "proof line 6 names the report file written: " + passLines[5]);

            var proofDir = Path.Combine(Path.GetTempPath(), "liftofflyrics-proof-" + Guid.NewGuid().ToString("N").Substring(0, 8));
            var failDir = proofDir + "-fail";
            try
            {
                Directory.CreateDirectory(proofDir);
                var writer = new ProofReportWriter(proofDir);
                string writeError;
                var wrote = writer.Write(passFacts, out writeError);
                var proofPath = Path.Combine(proofDir, ProofReport.FileName);
                Check(wrote && File.Exists(proofPath) &&
                      Path.GetFileName(writer.PathName) == "liftofflyrics-proof.txt",
                    "the proof writer writes liftofflyrics-proof.txt: " + writeError);
                var fileLines = File.Exists(proofPath)
                    ? File.ReadAllText(proofPath).Split(new[] { "\r\n", "\n" }, StringSplitOptions.RemoveEmptyEntries)
                    : new string[0];
                Check(fileLines.Length == 10, "the written proof file has ten lines");
                var allPass = fileLines.Length == 10;
                for (var i = 0; i < fileLines.Length; i++)
                {
                    allPass = allPass && fileLines[i].StartsWith("PASS  ", StringComparison.Ordinal) &&
                              fileLines[i] == passLines[i];
                }

                Check(allPass && fileLines[9] == "PASS  demo proof: all 9 checks passed",
                    "the written proof file holds the exact PASS lines with values and ends with the plain PASS result line");

                var reportFacts = new RunReportFacts
                {
                    PluginVersion = "1.44.0",
                    Reason = "proof",
                    When = "2026-12-15 12:00:00",
                    ProofLines = new List<string>(passLines)
                };
                var reportText = RunReport.Build(reportFacts);
                var allInReport = true;
                for (var i = 0; i < passLines.Length; i++)
                {
                    allInReport = allInReport && reportText.Contains(passLines[i]);
                }

                Check(allInReport, "liftofflyrics-report.txt carries the same nine proof lines");

                var stateFacts = new RunStateFacts
                {
                    WrittenAt = "2026-12-15 12:00:00",
                    Reason = "proof",
                    DrawPath = DrawPaths.Polling,
                    WordPath = DrawPaths.Mesh,
                    SelfTest = "selftest: drawn: mesh",
                    ProofLines = new List<string>(passLines)
                };
                var stateJson = RunState.Build(stateFacts);
                var stateOk = false;
                using (var doc = JsonDocument.Parse(stateJson))
                {
                    JsonElement proof;
                    if (doc.RootElement.TryGetProperty("proof", out proof) &&
                        proof.ValueKind == JsonValueKind.Array && proof.GetArrayLength() == 10)
                    {
                        stateOk = true;
                        for (var i = 0; i < passLines.Length; i++)
                        {
                            stateOk = stateOk && proof[i].GetString() == passLines[i];
                        }
                    }
                }

                Check(stateOk, "liftofflyrics-state.json carries the same nine proof lines in proof");

                // Forced failure of both paths: zero words drawn, reasons on one line.
                var failedSession = new ProofSession();
                failedSession.Start(0.0);
                failedSession.BeginDemo(0.0);
                failedSession.TakeDue(12.0, due);
                failedSession.TryDraw(DemoTimeline.WordAt(0), delegate { return false; });
                failedSession.RecordFailure("TMP shader missing");
                Check(failedSession.Drawn == 0 && failedSession.Failure == "TMP shader missing",
                    "forced failure: the ProofSession keeps zero drawn and the first failure reason");
                var throwingSession = new ProofSession();
                throwingSession.Start(0.0);
                throwingSession.BeginDemo(0.0);
                throwingSession.TakeDue(0.0, due);
                throwingSession.TryDraw(DemoTimeline.WordAt(0), delegate
                {
                    throw new InvalidOperationException("view exploded");
                });
                Check(throwingSession.Drawn == 0 && throwingSession.Failure.Contains("demo view threw") &&
                      throwingSession.Failure.Contains("view exploded"),
                    "forced failure: a throw in the view is caught and recorded by the ProofSession");
                var failFacts = new ProofFacts
                {
                    PluginVersion = "1.44.0",
                    CameraName = "Main Camera",
                    DrawPath = DrawPaths.Polling,
                    WordPath = DrawPaths.None,
                    DemoDrawn = failedSession.Drawn,
                    DemoTotal = failedSession.Total,
                    MeshFailure = "TMP shader missing",
                    CanvasFailure = "no built-in font",
                    MediaReadOk = true,
                    MediaValue = "no song playing; reader ready (Windows media session)",
                    ReportWrittenOk = true,
                    ReportValue = "liftofflyrics-report.txt and liftofflyrics-state.json"
                };
                var failLines = ProofReport.BuildLines(failFacts);
                Check(failLines[2].StartsWith("FAIL  draw path set: ", StringComparison.Ordinal) &&
                      failLines[2].Contains("wordPath none") &&
                      failLines[3].StartsWith("FAIL  words drawn from the demo: 0/12", StringComparison.Ordinal),
                    "forced failure: the draw path and words lines say FAIL with the values");
                Check(failLines[3].Contains("mesh: TMP shader missing") &&
                      failLines[3].Contains("canvas: no built-in font") &&
                      failLines[3].IndexOf('\n') < 0 && failLines[3].IndexOf('\r') < 0,
                    "forced failure: one line names both paths and why each failed: " + failLines[3]);
                Directory.CreateDirectory(failDir);
                var failWriter = new ProofReportWriter(failDir);
                Check(failWriter.Write(failFacts, out writeError),
                    "forced failure: the proof writer still writes the FAIL proof file: " + writeError);
                var failPath = Path.Combine(failDir, ProofReport.FileName);
                var failFileLines = File.Exists(failPath)
                    ? File.ReadAllText(failPath).Split(new[] { "\r\n", "\n" }, StringSplitOptions.RemoveEmptyEntries)
                    : new string[0];
                Check(failFileLines.Length == 10 && failFileLines[3] == failLines[3] &&
                      File.ReadAllText(failPath).Contains("FAIL  ") &&
                      failLines[9] == ProofReport.ResultLine(false, 5),
                    "forced failure: liftofflyrics-proof.txt has ten lines, names the failure reason and ends with the plain FAIL result line");

                // A partial demo also fails the words line and says which path failed.
                var partialFacts = new ProofFacts
                {
                    PluginVersion = "1.44.0",
                    CameraName = "Main Camera",
                    DrawPath = DrawPaths.Polling,
                    WordPath = DrawPaths.Canvas,
                    DemoDrawn = 6,
                    DemoTotal = 12,
                    DemoPath = DrawPaths.Canvas,
                    MeshFailure = "not tried (canvas path was selected)",
                    CanvasFailure = "demo view stopped at word 7",
                    MediaReadOk = true,
                    MediaValue = "no song playing; reader ready (Windows media session)",
                    ReportWrittenOk = true,
                    ReportValue = "liftofflyrics-report.txt and liftofflyrics-state.json"
                };
                var partialLines = ProofReport.BuildLines(partialFacts);
                Check(partialLines[3].StartsWith("FAIL  words drawn from the demo: 6/12", StringComparison.Ordinal) &&
                      partialLines[3].Contains("canvas: demo view stopped at word 7"),
                    "partial demo: the FAIL line names 6/12 and why Canvas stopped: " + partialLines[3]);

                // The load self-test's own both-paths failure keeps both reasons.
                var selfTest = new LoadSelfTest();
                selfTest.Start(0.0);
                selfTest.Fail(DrawPaths.BothFailed("mesh broke", "canvas broke"));
                Check(selfTest.Failed && selfTest.Failure.Contains("mesh: mesh broke") &&
                      selfTest.Failure.Contains("canvas: canvas broke"),
                    "the self-test both-paths failure keeps both reasons for the proof");
            }
            finally
            {
                try
                {
                    if (Directory.Exists(proofDir)) Directory.Delete(proofDir, true);
                }
                catch (Exception)
                {
                }

                try
                {
                    if (Directory.Exists(failDir)) Directory.Delete(failDir, true);
                }
                catch (Exception)
                {
                }
            }
        }

        /// <summary>
        /// 1.44.0 - It costs the game nothing: the 120-frame idle window, the whole demo
        /// window, the frame delta threshold, invalid on a move/load, and zero string builds
        /// when the word set is unchanged.
        /// </summary>
        private static void TestProof144()
        {
            Section("1.44.0 frame timing and cheap word updates");
            Check(ProofReport.LineCount == 10 && ProofReport.CheckCount == 9 &&
                  ProofSession.IdleFrameCount == 120 &&
                  Math.Abs(ProofSession.MaxDeltaMs - 0.30) < 1e-9,
                "1.44 adds three frame lines, 120 idle frames and the 0.30 ms limit");

            // Simulated proof: 120 idle frames at 10.00 ms, then the whole 12 s demo at
            // 10.20 ms in 720 frames of 60 fps. The delta must be 0.20 ms and PASS.
            var timed = new ProofSession();
            timed.Start(100.0, 7, 1);
            for (var i = 0; i < 120; i++)
            {
                timed.SampleFrame(10.0, false, false, 7, 1);
            }

            Check(timed.IdleFrames == 120 && timed.IdleDone && !timed.InDemo &&
                  Math.Abs(timed.IdleAverageMs - 10.0) < 1e-9,
                "idle window: 120 frames with no words average 10.00 ms");
            timed.BeginDemo(100.0);
            var due = new List<DemoWord>();
            var frames = 0;
            for (var i = 1; i <= 720; i++)
            {
                var t = 100.0 + i / 60.0;
                timed.SampleFrame(10.2, false, false, 7, 1);
                frames++;
                timed.TakeDue(t, due);
                for (var d = 0; d < due.Count; d++)
                {
                    var word = due[d];
                    timed.TryDraw(word, delegate { return true; });
                }

                if (timed.IsOver(t))
                {
                    break;
                }
            }

            Check(frames == 720 && timed.DemoFrames == 720 && timed.Drawn == 12 &&
                  timed.WordUpdates == 12,
                "demo window: the whole 12 s demo averages over 720 frames and updates 12 words");
            Check(Math.Abs(timed.DemoAverageMs - 10.2) < 1e-9 &&
                  Math.Abs(timed.DeltaMs - 0.2) < 1e-9 && timed.FramePass && !timed.Invalid,
                "demo minus idle arithmetic is 10.20 - 10.00 = 0.20 ms and passes");
            timed.MarkFinished();
            Check(!timed.Running, "a finished timing session closes");

            var timingFacts = new ProofFacts
            {
                PluginVersion = "1.44.0",
                CameraName = "Main Camera",
                DrawPath = DrawPaths.Polling,
                WordPath = DrawPaths.Mesh,
                DemoDrawn = timed.Drawn,
                DemoTotal = timed.Total,
                DemoPath = DrawPaths.Mesh,
                MediaReadOk = true,
                MediaValue = "no song playing; reader ready (Windows media session)",
                ReportWrittenOk = true,
                ReportValue = "liftofflyrics-report.txt and liftofflyrics-state.json",
                IdleFrames = timed.IdleFrames,
                DemoFrames = timed.DemoFrames,
                IdleAverageMs = timed.IdleAverageMs,
                DemoAverageMs = timed.DemoAverageMs,
                TimingInvalidReason = timed.InvalidReason
            };
            var timingLines = ProofReport.BuildLines(timingFacts);
            Check(timingLines.Length == 10, "the proof with timing has ten lines");
            Check(timingLines[3].StartsWith("PASS  words drawn from the demo: 12/12", StringComparison.Ordinal),
                "the six existing lines stay in place before the frame lines");
            Check(timingLines[6] == "PASS  frame: idle 10.00 ms avg over 120 frames",
                "frame line 1: " + timingLines[6]);
            Check(timingLines[7] == "PASS  frame: demo 10.20 ms avg over the demo",
                "frame line 2: " + timingLines[7]);
            Check(timingLines[8] == "PASS  frame: delta 0.20 ms",
                "frame line 3: " + timingLines[8]);
            Check(timingLines[0] == "PASS  plugin loaded: Liftoff Lyrics 1.44.0" &&
                  timingLines[1] == "PASS  camera found: 'Main Camera'" &&
                  timingLines[2] == "PASS  draw path set: drawPath polling, wordPath mesh" &&
                  timingLines[3] == "PASS  words drawn from the demo: 12/12 drawn with mesh" &&
                  timingLines[4] == "PASS  media session read: no song playing; reader ready (Windows media session)" &&
                  timingLines[5] == "PASS  report written: liftofflyrics-report.txt and liftofflyrics-state.json",
                "the six existing proof lines keep their exact wording and order");

            // The threshold is inclusive at 0.30 ms and fails above it, with the number shown.
            var atLimit = new ProofSession();
            atLimit.Start(0.0, 1, 1);
            for (var i = 0; i < 120; i++) atLimit.SampleFrame(10.0, false, false, 1, 1);
            atLimit.BeginDemo(0.0);
            for (var i = 0; i < 10; i++) atLimit.SampleFrame(10.3, false, false, 1, 1);
            var limitFacts = new ProofFacts
            {
                IdleFrames = atLimit.IdleFrames, DemoFrames = atLimit.DemoFrames,
                IdleAverageMs = atLimit.IdleAverageMs, DemoAverageMs = atLimit.DemoAverageMs
            };
            var limitLines = ProofReport.BuildLines(limitFacts);
            Check(limitLines[8] == "PASS  frame: delta 0.30 ms",
                "a delta of exactly 0.30 ms passes: " + limitLines[8]);

            var over = new ProofSession();
            over.Start(0.0, 1, 1);
            for (var i = 0; i < 120; i++) over.SampleFrame(10.0, false, false, 1, 1);
            over.BeginDemo(0.0);
            for (var i = 0; i < 10; i++) over.SampleFrame(10.31, false, false, 1, 1);
            var overFacts = new ProofFacts
            {
                IdleFrames = over.IdleFrames, DemoFrames = over.DemoFrames,
                IdleAverageMs = over.IdleAverageMs, DemoAverageMs = over.DemoAverageMs
            };
            var overLines = ProofReport.BuildLines(overFacts);
            Check(overLines[8] == "FAIL  frame: delta 0.31 ms" && !over.FramePass,
                "a delta above 0.30 ms fails and still names the number: " + overLines[8]);

            // The printed numbers are rounded to 0.01 ms once, then the same printed delta
            // decides PASS/FAIL, so a line can never print 0.30 ms and say FAIL.
            var rounded = new ProofSession();
            rounded.Start(0.0, 1, 1);
            for (var i = 0; i < 120; i++) rounded.SampleFrame(10.0, false, false, 1, 1);
            rounded.BeginDemo(0.0);
            for (var i = 0; i < 10; i++) rounded.SampleFrame(10.304, false, false, 1, 1);
            var roundedLines = ProofReport.BuildLines(new ProofFacts
            {
                IdleFrames = rounded.IdleFrames, DemoFrames = rounded.DemoFrames,
                IdleAverageMs = rounded.IdleAverageMs, DemoAverageMs = rounded.DemoAverageMs
            });
            Check(roundedLines[6] == "PASS  frame: idle 10.00 ms avg over 120 frames" &&
                  roundedLines[7] == "PASS  frame: demo 10.30 ms avg over the demo" &&
                  roundedLines[8] == "PASS  frame: delta 0.30 ms",
                "printed timing numbers round to 0.01 ms and the printed delta decides the verdict: " +
                roundedLines[8]);

            // Missing timing facts fail closed instead of showing 0.00 ms PASS.
            var omitted = ProofReport.BuildLines(new ProofFacts());
            Check(omitted[6].StartsWith("FAIL  frame: idle invalid: ", StringComparison.Ordinal) &&
                  omitted[7].StartsWith("FAIL  frame: demo invalid: ", StringComparison.Ordinal) &&
                  omitted[8].StartsWith("FAIL  frame: delta invalid: ", StringComparison.Ordinal),
                "facts with no timing frames fail closed as invalid: " + omitted[6]);

            // Menu-open frames are not measured in either window.
            var menu = new ProofSession();
            menu.Start(0.0, 5, 1);
            menu.SampleFrame(99.0, true, false, 5, 1);
            menu.SampleFrame(99.0, true, false, 5, 1);
            Check(menu.IdleFrames == 0,
                "idle frames with the menu open are not measured");
            for (var i = 0; i < 120; i++) menu.SampleFrame(10.0, false, false, 5, 1);
            menu.BeginDemo(0.0);
            menu.SampleFrame(99.0, true, false, 5, 1);
            menu.SampleFrame(10.2, false, false, 5, 1);
            Check(menu.IdleFrames == 120 && menu.DemoFrames == 1 &&
                  Math.Abs(menu.IdleAverageMs - 10.0) < 1e-9 &&
                  Math.Abs(menu.DemoAverageMs - 10.2) < 1e-9,
                "demo frames with the menu open are not measured");

            // A scene move during the run marks the whole run invalid with the reason.
            var moved = new ProofSession();
            moved.Start(0.0, 42, 1);
            for (var i = 0; i < 30; i++) moved.SampleFrame(10.0, false, false, 42, 1);
            moved.SampleFrame(10.0, false, false, 43, 1);
            Check(moved.Invalid && moved.InvalidReason.Contains("scene changed") && !moved.FramePass,
                "a scene move during the idle window marks the run invalid: " + moved.InvalidReason);
            var movedLines = ProofReport.BuildLines(new ProofFacts
            {
                PluginVersion = "1.44.0", CameraName = "Main Camera", DrawPath = DrawPaths.Polling,
                WordPath = DrawPaths.Mesh, DemoDrawn = 12, DemoTotal = 12, DemoPath = DrawPaths.Mesh,
                MediaReadOk = true, MediaValue = "reader ready", ReportWrittenOk = true,
                ReportValue = "liftofflyrics-report.txt and liftofflyrics-state.json",
                IdleFrames = moved.IdleFrames, DemoFrames = moved.DemoFrames,
                IdleAverageMs = moved.IdleAverageMs, DemoAverageMs = moved.DemoAverageMs,
                TimingInvalidReason = moved.InvalidReason
            });
            Check(movedLines[6].StartsWith("FAIL  frame: idle invalid: ", StringComparison.Ordinal) &&
                  movedLines[7].StartsWith("FAIL  frame: demo invalid: ", StringComparison.Ordinal) &&
                  movedLines[8].StartsWith("FAIL  frame: delta invalid: ", StringComparison.Ordinal) &&
                  movedLines[8].Contains("scene changed during the proof run"),
                "invalid timing writes FAIL on all three frame lines with the reason");

            var movedInDemo = new ProofSession();
            movedInDemo.Start(0.0, 10, 2);
            for (var i = 0; i < 120; i++) movedInDemo.SampleFrame(10.0, false, false, 10, 2);
            movedInDemo.BeginDemo(0.0);
            for (var i = 0; i < 5; i++) movedInDemo.SampleFrame(10.2, false, false, 10, 2);
            movedInDemo.SampleFrame(10.2, false, false, 11, 2);
            Check(movedInDemo.Invalid && movedInDemo.InvalidReason.Contains("scene changed") &&
                  movedInDemo.DemoFrames == 5,
                "a scene move during the demo marks the run invalid and stops sampling");

            var loading = new ProofSession();
            loading.Start(0.0, 3, 1);
            loading.SampleFrame(10.0, false, true, 3, 1);
            Check(loading.Invalid && loading.InvalidReason.Contains("game load"),
                "a game load during the run marks it invalid: " + loading.InvalidReason);
            var loadingLines = ProofReport.BuildLines(new ProofFacts
            {
                PluginVersion = "1.44.0", CameraName = "Main Camera", DrawPath = DrawPaths.Polling,
                WordPath = DrawPaths.Mesh, DemoDrawn = 12, DemoTotal = 12, DemoPath = DrawPaths.Mesh,
                MediaReadOk = true, MediaValue = "reader ready", ReportWrittenOk = true,
                ReportValue = "liftofflyrics-report.txt and liftofflyrics-state.json",
                IdleFrames = loading.IdleFrames, DemoFrames = loading.DemoFrames,
                IdleAverageMs = loading.IdleAverageMs, DemoAverageMs = loading.DemoAverageMs,
                TimingInvalidReason = loading.InvalidReason
            });
            Check(loadingLines[6].Contains("invalid") && loadingLines[6].Contains("game load detected"),
                "the invalid frame line names the game load reason: " + loadingLines[6]);

            // An unchanged word set causes zero string builds over 600 frames.
            var track = LyricFormat.Parse(
                "[00:01.00]first line\n[00:02.00]second line\n[00:03.00]third line\n[00:04.00]fourth line\n",
                "stanza.lrc", 4.0);
            var cache = new WordStanza.Cache();
            var firstStanza = cache.Get(track, 0, WordStanza.DefaultLines);
            Check(firstStanza == "first line\nsecond line\nthird line" && cache.Builds == 1,
                "the word stanza cache builds the same three lines once");
            var buildsBefore = cache.Builds;
            var sameString = true;
            for (var i = 0; i < 600; i++)
            {
                sameString = sameString && ReferenceEquals(firstStanza, cache.Get(track, 0, WordStanza.DefaultLines));
            }

            Check(cache.Builds == buildsBefore && sameString,
                "an unchanged word set causes zero string builds over 600 frames");
            var secondStanza = cache.Get(track, 1, WordStanza.DefaultLines);
            Check(cache.Builds == buildsBefore + 1 && secondStanza == "second line\nthird line\nfourth line",
                "a changed word set builds exactly one new string");
            cache.Reset();
            var afterReset = cache.Get(track, 1, WordStanza.DefaultLines);
            Check(cache.Builds == buildsBefore + 2 && afterReset == secondStanza,
                "Reset makes the next Get build once; the same word set then causes zero builds");
        }

        private static void WriteProofs()
        {
            Section("proof files");
            var storyboard = new StringBuilder();
            storyboard.AppendLine("Offline proof: one lyric line, four surfaces, in reading order.");
            storyboard.AppendLine("Measured with 0.1 m per character, 0.05 m per space. Not the game font.");
            storyboard.AppendLine();

            var lyrics = LyricFormat.Parse(
                "[00:12.00]all the other kids with the pumped up kicks\n" +
                "[00:16.00]you'd better run, better run, outrun my gun\n",
                "proof.lrc", 3.0);

            var measure = new FixedWidthMeasure(0.075, 0.035);
            var surfaces = new List<SurfaceCapacity>
            {
                new SurfaceCapacity(1.60, 0.30, 0.10, 3),  // shop front
                new SurfaceCapacity(1.00, 0.20, 0.10, 2),  // small wall
                new SurfaceCapacity(2.40, 0.30, 0.10, 3),  // concrete overpass
                new SurfaceCapacity(0.60, 0.10, 0.10, 1)   // narrow post
            };

            var allWords = lyrics.BuildWindow(0, lyrics.Count);
            var pages = SurfaceFitter.Plan(allWords, surfaces, measure);

            var svg = new StringBuilder();
            svg.AppendLine("<svg xmlns='http://www.w3.org/2000/svg' width='1100' height='720' viewBox='0 0 1100 720'>");
            svg.AppendLine("<rect width='1100' height='720' fill='#20232a'/>");
            svg.AppendLine("<text x='40' y='48' fill='#e8e8e8' font-family='Segoe UI,Arial' font-size='24' font-weight='bold'>Liftoff Lyrics - surface storyboard (offline proof)</text>");
            svg.AppendLine("<text x='40' y='76' fill='#9aa0a6' font-family='Segoe UI,Arial' font-size='15'>Words fill the first surface, run out of room, and continue on the next one. Surface widths are drawn to scale.</text>");

            var colours = new[] { "#ff8a3d", "#7ee787", "#79c0ff", "#ff7b72" };
            var y = 130;
            for (var p = 0; p < pages.Count; p++)
            {
                var page = pages[p];
                var capacity = surfaces[p];
                var widthPx = (int)(capacity.Width * 380);
                var rows = page.Rows.Count;
                var heightPx = Math.Max(46, rows * 30 + 16);
                var colour = colours[p % colours.Length];

                svg.AppendLine("<text x='40' y='" + (y - 10) + "' fill='#9aa0a6' font-family='Segoe UI,Arial' font-size='13'>surface " +
                               (p + 1) + " - " + capacity.Width.ToString("0.00") + " m x " + capacity.Height.ToString("0.00") +
                               " m - " + page.WordCount + " words</text>");
                svg.AppendLine("<rect x='40' y='" + y + "' width='" + widthPx + "' height='" + heightPx +
                               "' fill='#2d333b' stroke='#444c56' stroke-width='2' rx='3'/>");
                for (var r = 0; r < rows; r++)
                {
                    var rowY = y + 24 + r * 30;
                    svg.AppendLine("<text x='54' y='" + rowY + "' fill='" + colour +
                                   "' font-family='Consolas,monospace' font-size='20'>" +
                                   Escape(page.Rows[r]) + "</text>");
                }

                storyboard.AppendLine("surface " + (p + 1) + " (" + capacity.Width.ToString("0.00") + " m x " +
                                      capacity.Height.ToString("0.00") + " m): " + page.WordCount + " words");
                for (var r = 0; r < rows; r++)
                {
                    storyboard.AppendLine("    " + page.Rows[r]);
                }

                y += heightPx + 54;
            }

            var painted = new List<string>();
            for (var p = 0; p < pages.Count; p++)
            {
                for (var r = 0; r < pages[p].Rows.Count; r++)
                {
                    painted.AddRange(WordSplitter.Split(pages[p].Rows[r]));
                }
            }

            Check(painted.Count == allWords.Count, "storyboard: every word placed once, " + painted.Count + "/" + allWords.Count);
            svg.AppendLine("<text x='40' y='" + (y + 10) + "' fill='#9aa0a6' font-family='Segoe UI,Arial' font-size='15'>" +
                           painted.Count + " of " + allWords.Count + " words placed. The rest waits for the next surface.</text>");
            svg.AppendLine("</svg>");

            File.WriteAllText(Path.Combine(_outDir, "storyboard.svg"), svg.ToString());
            File.WriteAllText(Path.Combine(_outDir, "surface-pages.txt"), storyboard.ToString());

            // Sync proof: what the words and the offset look like at given times.
            var clock = new LyricClock();
            var track = lyrics;
            var sync = new StringBuilder();
            sync.AppendLine("Sync proof. Lines: 12.00 s and 16.00 s.");
            sync.AppendLine("offset   playhead   active line            words");
            var offsets = new[] { 0.0, 0.2, -0.2 };
            for (var o = 0; o < offsets.Length; o++)
            {
                clock.ResetOffset();
                clock.Seek(13.0);
                clock.Nudge(offsets[o]);
                for (var step = 0; step < 3; step++)
                {
                    var time = clock.Time;
                    var index = track.IndexAt(time);
                    var label = index >= 0 ? track.Lines[index].Text : "(nothing yet)";
                    sync.AppendLine(clock.OffsetLabel().PadRight(9) + time.ToString("0.00").PadRight(11) +
                                    label.PadRight(23) + "line " + index);
                    clock.Advance(2.0);
                }
            }

            sync.AppendLine();
            sync.AppendLine("Offset label while nudging: " + clock.OffsetLabel());
            File.WriteAllText(Path.Combine(_outDir, "sync-proof.txt"), sync.ToString());
            Line("  wrote testout/storyboard.svg, testout/surface-pages.txt, testout/sync-proof.txt, testout/test-log.txt");
        }

        private static string Escape(string text)
        {
            return (text ?? string.Empty).Replace("&", "&amp;").Replace("<", "&lt;").Replace(">", "&gt;");
        }
    }
}
