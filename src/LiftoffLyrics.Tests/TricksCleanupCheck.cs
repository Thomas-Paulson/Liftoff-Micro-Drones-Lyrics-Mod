using System;
using System.IO;
using LiftoffLyrics.Core;

namespace LiftoffLyrics.Tests
{
    /// <summary>
    /// 1.149.0 Tricks cleanup checks: pause and stop clear fixed Tricks words and collision,
    /// a live mode switch removes old words, F6 style changes clear old pieces and collision,
    /// the last Tricks word has a finite fade, a new song drops the old prediction cache, and
    /// a paused or stopped song places no due word.
    /// </summary>
    internal static class TricksCleanupCheck
    {
        public static void Run()
        {
            Program.Section("Tricks cleanup: pause, mode, style, last fade, new song prediction");
            var runtime = Norm(Read("src", "LiftoffLyrics", "LyricRuntime.cs"));
            var painter = Norm(Read("src", "LiftoffLyrics", "SurfacePainter.cs"));
            var patch = Norm(Read("src", "LiftoffLyrics", "PaintPatch.cs"));
            var predictor = Norm(Read("src", "LiftoffLyrics", "PredictionRuntime.cs"));
            var engineSource = Norm(Read("src", "LiftoffLyrics.Core", "FlightPrediction.cs"));
            var conductor = Norm(Read("src", "LiftoffLyrics.Core", "LyricConductor.cs"));
            var neonSign = Norm(Read("src", "LiftoffLyrics", "NeonSign.cs"));
            var neonWorkshop = Norm(Read("src", "LiftoffLyrics", "NeonWorkshop.cs"));

            // Pause: a Tricks pause clears painter, gate, ghost and canvas words; Normal keeps
            // its hold and still finishes any half-written base word.
            var pauseBlock = Between(runtime, "else if (evt == ConductorEvent.Pause)", "LogCueLine();");
            Program.Check(pauseBlock.Contains("TextModes.IsTricks(_settings.TextMode.Value)") &&
                          pauseBlock.Contains("ClearWordsForChange();") &&
                          pauseBlock.Contains("_painter.FinishHalfPlaced();") &&
                          pauseBlock.IndexOf("ClearWordsForChange();", StringComparison.Ordinal) <
                          pauseBlock.IndexOf("_painter.FinishHalfPlaced();", StringComparison.Ordinal),
                "1.149.0: pausing in Tricks mode clears every fixed word and its collision; Normal pause still finishes a half-placed word");
            var clearBlock = Between(runtime, "private void ClearWordsForChange()", "private void FadeOldWords");
            var painterClear = Between(painter, "public void Clear()", "public void FinishHalfPlaced()");
            var retireBlock = Between(painter, "private void Retire(int index)", "private void ClearEmptyState()");
            var releaseBlock = Between(patch, "public void Release()", "public void Dispose()");
            Program.Check(clearBlock.Contains("_painter.Clear()") && clearBlock.Contains("_midair.Clear()") &&
                          clearBlock.Contains("_prediction.ClearGhost()") &&
                          clearBlock.Contains("_canvasWords.Hide()") &&
                          painterClear.Contains("Retire(i)") &&
                          retireBlock.Contains("patch.Release()") &&
                          releaseBlock.Contains("_collider.enabled = false;") &&
                          releaseBlock.Contains("_root.layer = 0;"),
                "1.149.0: a Tricks pause clear retires every piece, disables its collider and restores its layer");

            // Live mode switch from the companion app removes old words in both directions.
            var modeBlock = Between(runtime, "case ControlSettings.ModeKey:", "case ControlSettings.SurfaceFacesKey:");
            Program.Check(modeBlock.Contains("_settings.TextMode.Value = mode;") &&
                          modeBlock.Contains("!string.Equals(beforeMode, mode, StringComparison.OrdinalIgnoreCase)") &&
                          modeBlock.Contains("ClearWordsForChange();"),
                "1.149.0: switching Normal or Tricks mode while words are live clears the old words cleanly");

            // F6 and the companion style key go through the painter style setter, which clears
            // every old piece; retires disable their colliders.
            var nextStyle = Between(runtime, "private void NextStyle(double now)", "private bool CanShow");
            var applyLook = Between(runtime, "private void ApplyLook(WorldStyle style", "private void ApplyColour()");
            var styleSetter = Between(painter, "public WorldStyle Style", "private IWordMeasure Measure");
            Program.Check(nextStyle.Contains("_painter.Style = style;") &&
                          applyLook.Contains("_painter.Style = style;") &&
                          styleSetter.Contains("if (_style == value)") &&
                          styleSetter.Contains("Clear();") &&
                          painterClear.Contains("Retire(i)") &&
                          releaseBlock.Contains("_collider.enabled = false;"),
                "1.149.0: F6 or a style change clears live Tricks pieces and turns their collision off");
            var styles = new WorldStyle[]
            {
                WorldStyle.Neon, WorldStyle.Channel, WorldStyle.Led, WorldStyle.Block,
                WorldStyle.Metal, WorldStyle.Off
            };
            var cycle = new bool[styles.Length];
            var styleOk = WorldStyles.Count == styles.Length;
            var walk = WorldStyle.Neon;
            for (var step = 0; step < WorldStyles.Count && styleOk; step++)
            {
                var next = WorldStyles.Next(walk);
                if (next != styles[(step + 1) % styles.Length])
                {
                    styleOk = false;
                }

                cycle[Array.IndexOf(styles, next)] = true;
                walk = next;
            }

            for (var i = 0; i < cycle.Length; i++)
            {
                styleOk = styleOk && cycle[i];
            }

            Program.Check(styleOk && walk == WorldStyle.Neon,
                "1.149.0: every F6 press moves to a different style and cycles through all six styles, so its setter always clears");

            // Last Tricks word fade: every Tricks word has a finite fade after its 10 s hold,
            // and the end-of-song fade runs on the game clock so a stopped clock still clears.
            var fadeSeconds = 0.3;
            var linePlace = 12.0;
            var timing = new PatchTiming
            {
                ShowAt = 0.0,
                FadeStart = linePlace + TextModes.TricksHoldSeconds,
                HideAt = linePlace + TextModes.TricksHoldSeconds + fadeSeconds
            };
            var span = timing.HideAt - timing.FadeStart;
            Program.Check(timing.HideAt > timing.FadeStart && !double.IsInfinity(timing.HideAt) &&
                          PatchTimingMath.Alpha(timing.FadeStart, timing, span) >= 1.0 - 1e-9 &&
                          Math.Abs(PatchTimingMath.Alpha(timing.FadeStart + span * 0.5, timing, span) - 0.5) < 1e-9 &&
                          PatchTimingMath.Alpha(timing.HideAt, timing, span) <= 1e-9 &&
                          PatchTimingMath.Alpha(timing.HideAt + 5.0, timing, span) <= 1e-9 &&
                          !LineLife.CanRetire(timing, timing.FadeStart + span * 0.5) &&
                          LineLife.CanRetire(timing, timing.HideAt),
                "1.149.0: a Tricks last word fades after its hold and can retire at its hide time, never staying forever");
            var endNow = 50.0;
            var endTiming = new PatchTiming { ShowAt = 0.0, FadeStart = endNow, HideAt = endNow + fadeSeconds };
            var endedBlock = Between(runtime, "if (evt == ConductorEvent.Ended)", "else if (_conductor.SongKey != before)");
            var fadeOutBlock = Between(painter, "public void FadeOut(double now, double seconds)", "public void Update(");
            var ageBlock = Between(painter, "private void AgePatches(", "private void PlaceRest(");
            Program.Check(endedBlock.Contains("FadeOldWords(now, Math.Max(0.05f, fade));") &&
                          Between(runtime, "private void FadeOldWords(", "private void DrainLookups()")
                              .Contains("_painter.FadeOut(now, seconds)") &&
                          fadeOutBlock.Contains("patch.FadeOutByGame = true;") &&
                          fadeOutBlock.Contains("FadeStart = now, HideAt = now + fade") &&
                          ageBlock.Contains("var clock = patch.FadeOutByGame ? now : songTime;") &&
                          ageBlock.Contains("SmoothFrameClock.CanRetire(patch.FadeAlpha)") &&
                          PatchTimingMath.Alpha(endNow, endTiming, fadeSeconds) >= 1.0 - 1e-9 &&
                          PatchTimingMath.Alpha(endNow + fadeSeconds, endTiming, fadeSeconds) <= 1e-9 &&
                          LineLife.CanRetire(endTiming, endNow + fadeSeconds),
                "1.149.0: at song end the last Tricks words fade on the game clock and retire even when the song clock is stopped");

            // New song prediction cache: same map and a different song starts with no old cells.
            var folder = Path.Combine("testout", "tricks-cleanup-prediction");
            if (Directory.Exists(folder))
            {
                Directory.Delete(folder, true);
            }

            Directory.CreateDirectory(folder);
            var engine = new PredictionEngine();
            engine.Configure(true, 0.60, folder);
            engine.Open("Song One", "Map A");
            engine.Sample(0.0, new Vec3(0.5, 1.7, 0.5), new Vec3(0, 0, 1), Vec3.Up);
            engine.Sample(0.5, new Vec3(0.5, 1.7, 0.5), new Vec3(0, 0, 1), Vec3.Up);
            var savedOld = engine.Cache.CellCount == 1 && engine.Save();
            var oldPath = engine.FilePath;
            engine.Forget();
            var forgotClean = engine.Cache.CellCount == 0 && engine.SongKey.Length == 0 &&
                              engine.MapKey.Length == 0 && engine.FilePath.Length == 0 &&
                              engine.LastDecision.Why.IndexOf("waiting for a lyric line", StringComparison.Ordinal) >= 0;
            engine.Open("Song Two", "Map A");
            Program.Check(savedOld && forgotClean && engine.Cache.CellCount == 0 &&
                          engine.FilePath != oldPath &&
                          engine.LoadNote.IndexOf("missing", StringComparison.OrdinalIgnoreCase) >= 0,
                "1.149.0: a new song on the same map clears the prediction cache and never loads the old song cells");
            var songChangeBlock = Between(runtime, "if (_conductor.SongKey != before)", "else if (evt == ConductorEvent.Seek)");
            Program.Check(songChangeBlock.Contains("_prediction.ResetForSongChange();") &&
                          songChangeBlock.IndexOf("_prediction.ResetForSongChange();", StringComparison.Ordinal) <
                          songChangeBlock.IndexOf("ClearWordsForChange();", StringComparison.Ordinal) &&
                          Between(predictor, "public void ResetForMapChange()", "public void SceneReset()")
                              .Contains("_engine.Forget()") &&
                          Between(predictor, "public void ResetForMapChange()", "public void SceneReset()")
                              .Contains("_songKey = string.Empty") &&
                          Between(predictor, "public void ResetForMapChange()", "public void SceneReset()")
                              .Contains("ClearGhost()") &&
                          Between(engineSource, "public void Forget()", "public void ResetPose()")
                              .Contains("Cache = new PredictionCache()"),
                "1.149.0: the new-song path forgets the prediction engine and clears the ghost before any new word");

            // Pause and stop: a paused song places no new word and the conductor does not ask
            // for repeated pauses; the painter checks playing before the line gate and placement.
            var updateCore = Between(painter, "private void UpdateCore(", "private void ");
            var pausedAt = updateCore.IndexOf("if (!playing)", StringComparison.Ordinal);
            var gateAt = updateCore.IndexOf("if (lineIndex != _seenLine)", StringComparison.Ordinal);
            Program.Check(updateCore.Contains("if (track == null)") && pausedAt > 0 &&
                          gateAt > pausedAt &&
                          runtime.Contains("_painter.Update(_now, _conductor.Time, _conductor.Clock.Running,") &&
                          Between(conductor, "private ConductorEvent EndSong()", "private void UpdateLines()")
                              .Contains("_clock.Stop();"),
                "1.149.0: while a song is paused or stopped the painter places no due word and the clock stays stopped");
            var track = LyricFormat.Parse(
                "[00:00.00]first line here\n[00:10.00]second line here\n[00:20.00]third line here\n",
                "tricks-pause.lrc", 3.4).Finish();
            var flow = new LyricConductor
            {
                LookaheadLines = 1,
                LeadSeconds = 0.05,
                CueRules = CueRules.Defaults(),
                SeekThreshold = 2.0,
                FindLyrics = (artist, title) => track
            };
            var startEvt = flow.Poll(Snapshot("Pause Song", 1.0, 1.0, true, 40.0), 1.0, 1.0, 0.4);
            flow.Poll(Snapshot("Pause Song", 2.0, 2.0, true, 40.0), 2.0, 2.0, 0.4);
            var pauseEvt = flow.Poll(Snapshot("Pause Song", 2.1, 2.1, false, 40.0), 2.1, 2.1, 0.4);
            var pausedAtTime = flow.Time;
            var queueAtPause = flow.Queue.Remaining;
            var repeatEvt = flow.Poll(Snapshot("Pause Song", 2.1, 2.2, false, 40.0), 2.2, 2.2, 0.4);
            flow.Tick(0.05);
            Program.Check(startEvt == ConductorEvent.SongChanged && pauseEvt == ConductorEvent.Pause &&
                          repeatEvt == ConductorEvent.None && flow.Paused &&
                          Math.Abs(flow.Time - pausedAtTime) < 0.001 &&
                          flow.Queue.Remaining == queueAtPause,
                "1.149.0: a paused song freezes its clock and queue and does not raise repeated pause work");

            // 1.150.0: a disposed sign leaves the workshop's live list, still frees its
            // reflection, materials and root, and a scene reset walks backwards while the
            // callback removes each sign so no sign is skipped.
            var signDisposeAt = neonSign.IndexOf("public void Dispose()", StringComparison.Ordinal);
            var rootDestroyAt = neonSign.IndexOf("Object.Destroy(_root);", signDisposeAt, StringComparison.Ordinal);
            var releasedAt = neonSign.IndexOf("released(this);", signDisposeAt, StringComparison.Ordinal);
            var workshopReset = Between(neonWorkshop, "public void ResetForSceneChange()", "public void Dispose()");
            Program.Check(neonSign.Contains("public Action<NeonSign> Released;") &&
                          signDisposeAt >= 0 && rootDestroyAt > signDisposeAt && releasedAt > rootDestroyAt &&
                          neonSign.Contains("_reflection.Dispose();") &&
                          neonSign.Contains("Object.Destroy(_coreMaterial);") &&
                          neonSign.Contains("Object.Destroy(_glassMaterial);") &&
                          neonWorkshop.Contains("sign.Released = ForgetSign;") &&
                          Between(neonWorkshop, "private void ForgetSign(NeonSign sign)", "public void ResetForSceneChange()")
                              .Contains("_signs.Remove(sign);") &&
                          workshopReset.Contains("for (var i = _signs.Count - 1; i >= 0; i--)") &&
                          workshopReset.Contains("_signs[i].Dispose();") &&
                          workshopReset.Contains("_signs.Clear();"),
                "1.150.0: disposed signs leave the workshop sign list, free their objects and are all cleared on a scene reset");

            // 1.150.0: after Tricks, the spare pool trims back to the Normal mode cap, so
            // switching or clearing releases extra pooled patches and their signs instead of
            // keeping them or disposing every later Normal retire.
            var trimBlock = Between(painter, "private void TrimSpare()", "private void RetireSoon(");
            var patchDispose = Between(patch, "public void Dispose()", "public bool IsAlive");
            Program.Check(trimBlock.Contains("var cap = MaxSurfaces + 2;") &&
                          trimBlock.Contains("for (var i = _spare.Count - 1; i >= cap; i--)") &&
                          trimBlock.Contains("_spare.RemoveAt(i);") &&
                          trimBlock.Contains("patch.Dispose();") &&
                          painterClear.Contains("TrimSpare();") &&
                          retireBlock.Contains("_spare.Count < MaxSurfaces + 2") &&
                          retireBlock.Contains("TrimSpare();") &&
                          patchDispose.Contains("_sign.Dispose();") &&
                          patchDispose.Contains("_brightSign.Dispose();") &&
                          patchDispose.Contains("UnityEngine.Object.Destroy(_root);") &&
                          painter.Contains("return TricksMode ? Mathf.Max(24, set) : set;"),
                "1.150.0: changing from Tricks to a smaller cap trims spare patches and disposes their signs, meshes and roots");
        }

        private static NowPlayingSnapshot Snapshot(string title, double position, double unix,
            bool playing, double duration)
        {
            return new NowPlayingSnapshot
            {
                Artist = "Tricks Cleanup",
                Title = title,
                Position = position,
                Duration = duration,
                HasPosition = true,
                Playing = playing,
                UpdatedUnix = unix
            };
        }

        private static string Norm(string text)
        {
            return text.Replace("\r\n", "\n").Replace('\r', '\n');
        }

        private static string Between(string text, string start, string end)
        {
            var from = text.IndexOf(start, StringComparison.Ordinal);
            if (from < 0)
            {
                return string.Empty;
            }

            var to = text.IndexOf(end, from + start.Length, StringComparison.Ordinal);
            return to < 0 ? text.Substring(from) : text.Substring(from, to - from);
        }

        private static string Read(params string[] parts)
        {
            var path = Path.Combine(parts);
            return File.Exists(path) ? File.ReadAllText(path) : string.Empty;
        }
    }
}
