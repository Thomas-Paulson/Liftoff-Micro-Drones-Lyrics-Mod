using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Threading;
using LiftoffLyrics.Core;

namespace LiftoffLyrics.Tests
{
    /// <summary>
    /// 1.161.10 checks for remembered per-song look choices: off is free and reads or
    /// writes nothing, on restores only hand-set preset, sign scale and distance values,
    /// a hand change mid song wins and is saved, bad files fall back cleanly, caps hold,
    /// writes stay off the frame thread, and the display path is unchanged while off.
    /// </summary>
    internal static class RoundOneOneSixOneNineCheck
    {
        private const string TitleA = "Known Song";
        private const string ArtistA = "Liftoff Lyrics";
        private const string TitleB = "Other Song";
        private const string ArtistB = "Liftoff Lyrics";

        private static string KeyA
        {
            get { return TitleClean.StoredKey(TitleClean.Key(ArtistA, TitleA)); }
        }

        private static string KeyB
        {
            get { return TitleClean.StoredKey(TitleClean.Key(ArtistB, TitleB)); }
        }

        public static void Run()
        {
            Program.Section("1.161.10 remembered song look: control, cache, precedence, cost and parity");
            ControlChecks();
            StoreChecks();
            CapChecks();
            FallbackChecks();
            OffChecks();
            RestoreChecks();
            HandChangeChecks();
            PrecedenceChecks();
            WiringChecks();
            BackgroundChecks();
            CostChecks();

            Directory.CreateDirectory("testout");
            File.WriteAllText(Path.Combine("testout", "round-1.161.10.txt"),
                "1.161.10 song look memory checks passed.\n");
        }

        // ------------------------------------------------------------------ control

        private static void ControlChecks()
        {
            var defaults = new ControlStatus();
            var defaultText = ControlProtocol.FormatStatus(defaults);
            var on = new ControlStatus { RememberSongLook = true };
            var onText = ControlProtocol.FormatStatus(on);
            ControlStatus parsedDefault;
            ControlStatus parsedOn;
            string parseProblem;
            ControlSetting setOn;
            ControlSetting setBad;
            string setProblem;
            var offOk = ControlSettings.RememberSongLookDefault == false &&
                        ControlSettings.RememberSongLookKey == "remember_song_look" &&
                        defaults.RememberSongLook == false;
            var parsedDefaultOk = ControlProtocol.TryParseStatus(defaultText, out parsedDefault, out parseProblem) &&
                                  parsedDefault.RememberSongLook == false;
            var parsedOnOk = ControlProtocol.TryParseStatus(onText, out parsedOn, out parseProblem) &&
                             parsedOn.RememberSongLook == true;
            Program.Check(offOk && defaultText.IndexOf("remember_song_look", StringComparison.Ordinal) < 0 &&
                          onText.Contains("remember_song_look=on") && parsedDefaultOk && parsedOnOk &&
                          ControlSettings.TryParseSet(ControlSettings.RememberSongLookKey, "on", out setOn, out setProblem) &&
                          setOn.BoolValue && !ControlSettings.TryParseSet(ControlSettings.RememberSongLookKey, "loud", out setBad, out setProblem),
                "control: remember song look defaults off, is absent from the default status text, reports on, parses back and is a bool key");

            var settings = Read("src", "LiftoffLyrics", "Settings.cs");
            var runtime = Read("src", "LiftoffLyrics", "LyricRuntime.cs");
            var form = Read("app", "LiftoffLyricsControl", "MainForm.cs");
            var bindAt = settings.IndexOf("RememberSongLook = config.Bind(style, \"Remember song look\", false,",
                StringComparison.Ordinal);
            var labelAt = form.IndexOf("\"Remember song look (default off)\"", StringComparison.Ordinal);
            var previewAt = form.IndexOf("\"Faint next line preview (default off)\"", StringComparison.Ordinal);
            var spotsAt = form.IndexOf("\"Remember lyric spots (default off)\"", StringComparison.Ordinal);
            var aiAt = form.IndexOf("\"AI emphasis (uses Groq) (default off)\"", StringComparison.Ordinal);
            var labelChecks = bindAt >= 0 && settings.Contains("public readonly ConfigEntry<bool> RememberSongLook;") &&
                              runtime.Contains("_rememberSongLookOn = settings.RememberSongLook.Value;") &&
                              runtime.Contains("case ControlSettings.RememberSongLookKey:") &&
                              runtime.Contains("status.RememberSongLook = _settings.RememberSongLook.Value;") &&
                              labelAt >= 0 && previewAt >= 0 && spotsAt >= 0 && aiAt >= 0 &&
                              labelAt > spotsAt && labelAt - spotsAt < 500 &&
                              form.Contains("_chkRememberSongLook.Checked = ControlSettings.RememberSongLookDefault") &&
                              form.Contains("_chkRememberSongLook.Checked = status.RememberSongLook") &&
                              form.Contains("ControlSettings.RememberSongLookKey");
            Program.Check(labelChecks,
                "control and wiring: config default off, Look-tab label \"Remember song look (default off)\" next to the other new toggles, status sync and runtime switch");
        }

        // ------------------------------------------------------------------ cache

        private static void StoreChecks()
        {
            var root = Temp("ll-songlook-store-");
            try
            {
                var path = Path.Combine(root, SongLookStore.FileName);
                var store = new SongLookStore();
                store.Put(new SongLookRecord
                {
                    Key = KeyA,
                    Preset = "Large",
                    HasScale = true,
                    Scale = 0.50,
                    HasDistance = true,
                    Distance = 150.0
                });
                store.Put(new SongLookRecord
                {
                    Key = KeyB,
                    Preset = "Small"
                });

                string error;
                var saved = SongLookStore.Save(path, store, out error);
                var loaded = SongLookStore.Load(path);
                var a = loaded.Get(KeyA);
                var b = loaded.Get(KeyB);
                var text = SongLookStore.BuildText(store);
                Program.Check(saved && string.IsNullOrEmpty(error) && loaded.Count == 2 && a != null && b != null &&
                              a.Preset == "Large" && a.HasScale && Math.Abs(a.Scale - 0.50) < 0.001 &&
                              a.HasDistance && Math.Abs(a.Distance - 150.0) < 0.001 &&
                              b.Preset == "Small" && !b.HasScale && !b.HasDistance &&
                              File.Exists(path) && text.StartsWith(SongLookStore.Header) &&
                              Path.GetFileName(path) == "SongLooks.txt",
                    "cache write and read: SongLooks.txt round-trips the song key, hand-set preset, sign scale and distance and keeps its header next to Songs.txt");
            }
            finally
            {
                Cleanup(root);
            }
        }

        private static void CapChecks()
        {
            var root = Temp("ll-songlook-caps-");
            try
            {
                var big = new SongLookStore();
                var keys = new List<string>();
                for (var i = 0; i < SongLookStore.MaxSongs + 5; i++)
                {
                    var capKey = TitleClean.StoredKey(TitleClean.Key("Liftoff Lyrics", "Cap Song " + i));
                    keys.Add(capKey);
                    big.Put(new SongLookRecord
                    {
                        Key = capKey,
                        Preset = "Medium",
                        HasScale = true,
                        Scale = 0.10 + (i % 5) * 0.01
                    });
                }

                var oldestGone = big.Get(keys[0]) == null && big.Get(keys[4]) == null;
                var newestKept = big.Get(keys[SongLookStore.MaxSongs + 4]) != null;
                var path = Path.Combine(root, SongLookStore.FileName);
                string error;
                SongLookStore.Save(path, big, out error);
                var loaded = SongLookStore.Load(path);
                var lines = 0;
                foreach (var raw in File.ReadAllText(path).Replace("\r\n", "\n").Split('\n'))
                {
                    if (raw.StartsWith("look\t", StringComparison.Ordinal))
                    {
                        lines++;
                    }
                }

                var clamped = new SongLookStore();
                var wildKey = TitleClean.StoredKey(TitleClean.Key("Liftoff Lyrics", "Wild"));
                clamped.Put(new SongLookRecord
                {
                    Key = wildKey,
                    Preset = "NotAPreset",
                    HasScale = true,
                    Scale = 99.0,
                    HasDistance = true,
                    Distance = 9999.0
                });
                var wild = clamped.Get(wildKey);
                Program.Check(SongLookStore.MaxSongs == SpotCache.MaxSongs && big.Count == SongLookStore.MaxSongs &&
                              oldestGone && newestKept && loaded.Count == SongLookStore.MaxSongs &&
                              lines == SongLookStore.MaxSongs &&
                              wild != null && !wild.HasPreset &&
                              wild.HasScale && Math.Abs(wild.Scale - ControlSettings.WordHeightMax) < 0.001 &&
                              wild.HasDistance && Math.Abs(wild.Distance - ControlSettings.MaxDistanceMax) < 0.001,
                    "caps: the look cache keeps at most " + SongLookStore.MaxSongs +
                    " songs like the spot cache, drops the oldest, survives save and load, and clamps scale and distance to their limits");
            }
            finally
            {
                Cleanup(root);
            }
        }

        private static void FallbackChecks()
        {
            var root = Temp("ll-songlook-bad-");
            try
            {
                var missing = SongLookStore.Load(Path.Combine(root, "missing.txt"));
                var emptyPath = SongLookStore.Load(string.Empty);
                var missingOk = missing.Count == 0 && emptyPath.Count == 0;

                var corruptPath = Path.Combine(root, "corrupt.txt");
                File.WriteAllText(corruptPath, "not a cache\r\nlook\tbroken\r\npreset=Large\r\n");
                var corrupt = SongLookStore.Load(corruptPath);
                var corruptOk = corrupt.Count == 0;

                var mixedPath = Path.Combine(root, "mixed.txt");
                File.WriteAllText(mixedPath,
                    "\uFEFF" + SongLookStore.Header + "\r\n" +
                    "look\t" + KeyA + "\tpreset=Large\tbogus=x\tscale=NaN\tdistance=150\r\n" +
                    "broken line without tabs\r\n" +
                    "look\t" + KeyB + "\tpreset=NoSuchPreset\r\n" +
                    "look\t" + KeyB + "\tpreset=Small\r\n");
                var mixed = SongLookStore.Load(mixedPath);
                var a = mixed.Get(KeyA);
                var b = mixed.Get(KeyB);
                var goodKept = mixed.Count == 2 && a != null && a.Preset == "Large" && !a.HasScale &&
                               a.HasDistance && Math.Abs(a.Distance - 150.0) < 0.001 &&
                               b != null && b.Preset == "Small";

                var save = 0;
                var load = 0;
                var memory = new SongLookMemory(root, null,
                    delegate(string p)
                    {
                        load++;
                        return SongLookStore.Load(corruptPath);
                    },
                    delegate(string p, SongLookStore snapshot)
                    {
                        save++;
                    });
                memory.Update(TitleA, ArtistA, true);
                var fallback = load == 1 && save == 0 && memory.Active &&
                               memory.Current != null && memory.Current.IsEmpty && !memory.HasSavedLook;
                Program.Check(missingOk && corruptOk && goodKept && fallback,
                    "missing and corrupt files fall back cleanly: no throw, bad lines skipped, good lines kept, and a bad file gives the normal defaults with no write");
            }
            finally
            {
                Cleanup(root);
            }
        }

        // ------------------------------------------------------------------ off

        private static void OffChecks()
        {
            var root = Temp("ll-songlook-off-");
            try
            {
                var path = Path.Combine(root, SongLookStore.FileName);
                var loads = 0;
                var saves = 0;
                var memory = new SongLookMemory(root, null,
                    delegate(string p)
                    {
                        loads++;
                        throw new InvalidOperationException("off must not read the file");
                    },
                    delegate(string p, SongLookStore snapshot)
                    {
                        saves++;
                        throw new InvalidOperationException("off must not write the file");
                    });
                var before = GC.GetAllocatedBytesForCurrentThread();
                var start = Stopwatch.GetTimestamp();
                const int frames = 200000;
                for (var i = 0; i < frames; i++)
                {
                    memory.Update(TitleA, ArtistA, false);
                }

                var ms = (Stopwatch.GetTimestamp() - start) * 1000.0 / Stopwatch.Frequency;
                var alloc = GC.GetAllocatedBytesForCurrentThread() - before;
                var notesOff = !memory.NotePresetChanged("Large") &&
                               !memory.NoteScaleChanged(0.50) &&
                               !memory.NoteDistanceChanged(140.0);
                var ok = loads == 0 && saves == 0 && !memory.Active && notesOff &&
                         !File.Exists(path) && alloc == 0;
                Program.Check(ok,
                    "off cost is zero: " + frames.ToString(CultureInfo.InvariantCulture) +
                    " off frames made " + loads + " reads and " + saves +
                    " writes, allocated " + alloc + " bytes, and hand notes do nothing");
                Program.Note("song look memory off cost over " + frames.ToString(CultureInfo.InvariantCulture) +
                             " frames: " + ms.ToString("0.000", CultureInfo.InvariantCulture) +
                             " ms total, " + alloc + " bytes allocated");
            }
            finally
            {
                Cleanup(root);
            }
        }

        // ------------------------------------------------------------------ restore and precedence

        private static void RestoreChecks()
        {
            var root = Temp("ll-songlook-restore-");
            try
            {
                var path = Path.Combine(root, SongLookStore.FileName);
                var store = new SongLookStore();
                store.Put(new SongLookRecord
                {
                    Key = KeyA,
                    Preset = "Large",
                    HasScale = true,
                    Scale = 0.58,
                    HasDistance = true,
                    Distance = 140.0
                });
                string error;
                SongLookStore.Save(path, store, out error);

                var loads = 0;
                var memory = new SongLookMemory(root, null,
                    delegate(string p)
                    {
                        loads++;
                        return SongLookStore.Load(p);
                    },
                    null);
                memory.Update(TitleA, ArtistA, true);
                var known = loads == 1 && memory.Active && memory.HasSavedLook && memory.SongKey == KeyA &&
                            memory.Current.Preset == "Large" && memory.Current.HasScale &&
                            Math.Abs(memory.Current.Scale - 0.58) < 0.001 &&
                            memory.Current.HasDistance && Math.Abs(memory.Current.Distance - 140.0) < 0.001;
                var plan = SongLookPrecedence.Plan(memory.Current, true, false, false, true, true, true);
                var restored = known && plan.HasPreset && plan.Preset == "Large" &&
                               plan.HasScale && Math.Abs(plan.Scale - 0.58) < 0.001 &&
                               plan.HasDistance && Math.Abs(plan.Distance - 140.0) < 0.001;
                Program.Check(restored,
                    "on restores saved values for a known song: the hand-set preset, sign scale and distance load once and plan a restore when the mod would otherwise use defaults");

                memory.ResetForSongChange();
                memory.Update(TitleB, ArtistB, true);
                var other = loads == 1 && memory.Active && memory.SongKey == KeyB &&
                            !memory.HasSavedLook && memory.Current != null && memory.Current.IsEmpty;
                var emptyPlan = SongLookPrecedence.Plan(memory.Current, true, false, false, true, true, true);
                var runtime = Norm(Read("src", "LiftoffLyrics", "LyricRuntime.cs"));
                var resetWired = runtime.Contains("ResetMemoryAppliedLook(true, true, true);") &&
                                 runtime.Contains("private bool ResetMemoryAppliedLook(bool preset, bool scale, bool distance)");
                Program.Check(other && emptyPlan.IsEmpty && resetWired,
                    "a different song keeps defaults: no saved look gives an empty plan and the runtime resets values that the previous song's memory filled in");
            }
            finally
            {
                Cleanup(root);
            }
        }

        private static void HandChangeChecks()
        {
            var root = Temp("ll-songlook-hand-");
            try
            {
                var path = Path.Combine(root, SongLookStore.FileName);
                var store = new SongLookStore();
                store.Put(new SongLookRecord { Key = KeyA, Preset = "Small" });
                string error;
                SongLookStore.Save(path, store, out error);
                var saves = 0;
                var memory = new SongLookMemory(root, null, null,
                    delegate(string p, SongLookStore snapshot)
                    {
                        saves++;
                        SongLookStore.Save(p, snapshot, out error);
                    });
                memory.Update(TitleA, ArtistA, true);
                var firstPreset = memory.Current.Preset == "Small";
                var scaleSaved = memory.NoteScaleChanged(0.47);
                var afterScale = memory.Current.Preset == "Small" && memory.Current.HasScale &&
                                 Math.Abs(memory.Current.Scale - 0.47) < 0.001;
                var distanceSaved = memory.NoteDistanceChanged(115.0);
                var afterDistance = memory.Current.HasDistance &&
                                    Math.Abs(memory.Current.Distance - 115.0) < 0.001;
                var reloadAfterManual = SongLookStore.Load(path).Get(KeyA);
                var manualOk = reloadAfterManual != null && reloadAfterManual.Preset == "Small" &&
                               reloadAfterManual.HasScale && Math.Abs(reloadAfterManual.Scale - 0.47) < 0.001 &&
                               reloadAfterManual.HasDistance && Math.Abs(reloadAfterManual.Distance - 115.0) < 0.001;

                // Newest hand choice: picking a preset clears older manual overrides and saves it.
                var presetSaved = memory.NotePresetChanged("Large");
                var reloadAfterPreset = SongLookStore.Load(path).Get(KeyA);
                var newest = presetSaved && memory.Current.Preset == "Large" &&
                             !memory.Current.HasScale && !memory.Current.HasDistance &&
                             reloadAfterPreset != null && reloadAfterPreset.Preset == "Large" &&
                             !reloadAfterPreset.HasScale && !reloadAfterPreset.HasDistance;
                Program.Check(firstPreset && scaleSaved && afterScale && distanceSaved && afterDistance &&
                              manualOk && saves == 3 && newest,
                    "hand changes mid song update the saved value: sign scale and distance save, and a newer hand-picked preset wins and clears older manual overrides");
            }
            finally
            {
                Cleanup(root);
            }
        }

        private static void PrecedenceChecks()
        {
            var saved = new SongLookRecord
            {
                Key = KeyA,
                Preset = "Large",
                HasScale = true,
                Scale = 0.50,
                HasDistance = true,
                Distance = 150.0
            };
            var ai = SongLookPrecedence.Plan(saved, true, true, false, true, true, true);
            var activePreset = SongLookPrecedence.Plan(saved, true, false, true, false, true, true);
            var nonDefaultScale = SongLookPrecedence.Plan(saved, true, false, false, true, false, true);
            var off = SongLookPrecedence.Plan(saved, false, false, false, true, true, true);
            var defaultPlan = SongLookPrecedence.Plan(saved, true, false, false, true, true, true);
            Program.Check(ai.IsEmpty && activePreset.IsEmpty && off.IsEmpty &&
                          !nonDefaultScale.HasScale && nonDefaultScale.HasPreset &&
                          nonDefaultScale.HasDistance &&
                          defaultPlan.HasPreset && defaultPlan.HasScale && defaultPlan.HasDistance,
                "precedence: off, active AI emphasis and an active preset win; a field is restored only when the mod would otherwise use its default");

            var runtime = Norm(Read("src", "LiftoffLyrics", "LyricRuntime.cs"));
            var restore = Between(runtime, "private void RestoreSongLook()", "private bool ResetMemoryAppliedLook");
            var neverTouchesAi = !restore.Contains("AiEmphasis.Value =") &&
                                 !restore.Contains("SaveSongLook()") &&
                                 !restore.Contains("SetEmphasisOverride") &&
                                 !restore.Contains("SetRecentOverride");
            var usesPolicy = runtime.Contains("_settings.AiEmphasis.Value,") &&
                             runtime.Contains("SongLookPrecedence.Plan(saved, true, _settings.AiEmphasis.Value,");
            Program.Check(usesPolicy && neverTouchesAi &&
                          runtime.Contains("if (HasSong())\n            {\n                SaveSongLook();\n            }\n\n            NoteLookPresetChanged();"),
                "precedence wiring: restore uses the shared policy, an active preset or AI emphasis is not fought, and the existing song look path still runs unchanged");
        }

        private static void WiringChecks()
        {
            var runtime = Norm(Read("src", "LiftoffLyrics", "LyricRuntime.cs"));
            var mouse = Norm(Read("src", "LiftoffLyrics", "MouseWindow.cs"));
            var store = Norm(Read("src", "LiftoffLyrics.Core", "SongLookMemory.cs"));
            var offGate = runtime.Contains("if (_rememberSongLookOn)\n            {\n                _isolation.Run(Parts.Paint, _now, _stepSongLookMemory);\n            }");
            var oncePerSong = runtime.Contains("if (key.Length == 0 || string.Equals(key, _appliedLookKey, StringComparison.Ordinal))") &&
                              runtime.Contains("_appliedLookKey = key;\n            RestoreSongLook();");
            var hooks = runtime.Contains("WindowWordHeightChanged()") &&
                        runtime.Contains("WindowMaxDistanceChanged()") &&
                        runtime.Contains("NoteLookScaleChanged();") &&
                        runtime.Contains("NoteLookDistanceChanged();") &&
                        runtime.Contains("NoteLookPresetChanged();") &&
                        runtime.Contains("case ControlSettings.WordHeightKey:") &&
                        runtime.Contains("case ControlSettings.MaxDistanceKey:") &&
                        mouse.Contains("_runtime.WindowWordHeightChanged();") &&
                        mouse.Contains("_runtime.WindowMaxDistanceChanged();");
            var handOnlyOff = runtime.Contains("!_settings.RememberSongLook.Value)") &&
                              store.Contains("if (!enabled)") &&
                              store.Contains("if (!_active || _current == null");
            Program.Check(offGate && oncePerSong && hooks && handOnlyOff,
                "wiring and mid-song rule: off skips the whole frame step, the restore runs once per song key, and hand preset, word-height and distance hooks save only while on");
        }

        private static void BackgroundChecks()
        {
            var core = Norm(Read("src", "LiftoffLyrics.Core", "SongLookMemory.cs"));
            var runtime = Norm(Read("src", "LiftoffLyrics", "LyricRuntime.cs"));
            var queued = core.Contains("BackgroundFileWriter.Queue(delegate") &&
                         core.Contains("SongLookStore.SaveBackground(path, snapshot);");
            var noFrameWrite = !runtime.Contains("File.WriteAllText") && !runtime.Contains("SongLookStore.Save(");
            var root = Temp("ll-songlook-bg-");
            try
            {
                var path = Path.Combine(root, SongLookStore.FileName);
                var worker = 0;
                var caller = Thread.CurrentThread.ManagedThreadId;
                BackgroundFileWriter.Queue(delegate
                {
                    worker = Thread.CurrentThread.ManagedThreadId;
                });
                BackgroundFileWriter.Flush(3000);
                var snapshot = new SongLookStore();
                snapshot.Put(new SongLookRecord { Key = KeyA, HasScale = true, Scale = 0.44 });
                SongLookStore.SaveBackground(path, snapshot);
                var flushed = BackgroundFileWriter.Flush(3000);
                var loaded = SongLookStore.Load(path);
                Program.Check(queued && noFrameWrite && flushed && worker != 0 && worker != caller &&
                              loaded.Count == 1 && loaded.Get(KeyA) != null &&
                              Math.Abs(loaded.Get(KeyA).Scale - 0.44) < 0.001,
                    "background write only: look saves go through the background file writer, never the frame thread, and the worker writes SongLooks.txt");
            }
            finally
            {
                Cleanup(root);
            }
        }

        // ------------------------------------------------------------------ cost

        private static void CostChecks()
        {
            var root = Temp("ll-songlook-cost-");
            try
            {
                var path = Path.Combine(root, SongLookStore.FileName);
                var store = new SongLookStore();
                store.Put(new SongLookRecord
                {
                    Key = KeyA,
                    Preset = "Large",
                    HasScale = true,
                    Scale = 0.58,
                    HasDistance = true,
                    Distance = 140.0
                });
                string error;
                SongLookStore.Save(path, store, out error);

                var loads = 0;
                var saves = 0;
                var memory = new SongLookMemory(root, null,
                    delegate(string p)
                    {
                        loads++;
                        return SongLookStore.Load(p);
                    },
                    delegate(string p, SongLookStore snapshot)
                    {
                        saves++;
                    });
                memory.Update(TitleA, ArtistA, false);
                for (var i = 0; i < 2000; i++)
                {
                    memory.Update(TitleA, ArtistA, false);
                }

                const int frames = 200000;
                var offBefore = GC.GetAllocatedBytesForCurrentThread();
                var offStart = Stopwatch.GetTimestamp();
                for (var i = 0; i < frames; i++)
                {
                    memory.Update(TitleA, ArtistA, false);
                }

                var offMs = (Stopwatch.GetTimestamp() - offStart) * 1000.0 / Stopwatch.Frequency;
                var offAlloc = GC.GetAllocatedBytesForCurrentThread() - offBefore;
                var offCounts = loads == 0 && saves == 0;

                memory.Update(TitleA, ArtistA, true);
                for (var i = 0; i < 2000; i++)
                {
                    memory.Update(TitleA, ArtistA, true);
                }

                var onBefore = GC.GetAllocatedBytesForCurrentThread();
                var onStart = Stopwatch.GetTimestamp();
                for (var i = 0; i < frames; i++)
                {
                    memory.Update(TitleA, ArtistA, true);
                }

                var onMs = (Stopwatch.GetTimestamp() - onStart) * 1000.0 / Stopwatch.Frequency;
                var onAlloc = GC.GetAllocatedBytesForCurrentThread() - onBefore;
                var onOk = memory.Active && memory.HasSavedLook && loads == 1 && saves == 0;
                Program.Check(offCounts && offAlloc == 0 && onOk && onAlloc == 0 && onMs < 250.0,
                    "frame cost: off does no read, write or allocation; on does no read, write or allocation on steady frames over " +
                    frames.ToString(CultureInfo.InvariantCulture) + " frames (off " + offAlloc +
                    " bytes, on " + onAlloc + " bytes)");
                Program.Note("song look memory cost over " + frames.ToString(CultureInfo.InvariantCulture) +
                             " frames: off " + offMs.ToString("0.000", CultureInfo.InvariantCulture) +
                             " ms total, on " + onMs.ToString("0.000", CultureInfo.InvariantCulture) +
                             " ms total, " + offAlloc + " / " + onAlloc + " bytes allocated");
            }
            finally
            {
                Cleanup(root);
            }
        }

        // ------------------------------------------------------------------ helpers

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
            return File.ReadAllText(Path.Combine(parts));
        }

        private static string Norm(string text)
        {
            return text.Replace("\r\n", "\n").Replace('\r', '\n');
        }

        private static string Temp(string prefix)
        {
            var path = Path.Combine(Path.GetTempPath(), prefix + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(path);
            return path;
        }

        private static void Cleanup(string root)
        {
            try
            {
                if (Directory.Exists(root))
                {
                    Directory.Delete(root, true);
                }
            }
            catch (Exception)
            {
                // A temp cleanup failure must not fail the checks.
            }
        }
    }
}
