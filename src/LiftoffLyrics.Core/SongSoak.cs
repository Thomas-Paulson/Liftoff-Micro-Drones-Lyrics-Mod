using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.Text;

namespace LiftoffLyrics.Core
{
    /// <summary>One snapshot of the live painter state during the full-song soak.</summary>
    public sealed class SongSoakCounts
    {
        public int Live;
        public int Fading;
        public int Taken;
        public int Patches;
        public int Cached;
        public int HudBoxes;
        public int HudItems;
        public int Docked;
        public int Timers;

        public int Total
        {
            get { return Live + Fading; }
        }

        public string Describe()
        {
            return "live " + Live + ", fading " + Fading + ", taken " + Taken +
                   ", patches " + Patches + ", cached " + Cached +
                   ", HUD boxes " + HudBoxes + ", HUD items " + HudItems +
                   ", docked " + Docked + ", timers " + Timers;
        }
    }

    /// <summary>Numbers from the 1.88.0 full-song soak.</summary>
    public sealed class SongSoakResult
    {
        public int Frames;
        public double Seconds;
        public int Phrases;
        public int ThreeWordPhrases;
        public int PhrasesPlaced;
        public int MaxLiveAtOnce;
        public int MaxLive;
        public int MaxFading;
        public int MaxTaken;
        public int MaxPatches;
        public int MaxCached;
        public int MaxHudBoxes;
        public int MaxHudItems;
        public int MaxDocked;
        public int MaxTimers;
        public SongSoakCounts Before = new SongSoakCounts();
        public SongSoakCounts Peak = new SongSoakCounts();
        public SongSoakCounts After = new SongSoakCounts();
        public int CueMisses;
        public double WorstCueDelay;
        public int AppearMisses;
        public double WorstAppearDelay;
        public int Duplicates;
        public int Skipped;
        public int FallbackPhrases;
        public int DockedPhrases;
        public int GapFillCalls;
        public int GapFillHits;
        public int ExpectedPhrases = SongSoak.PhraseCount;
        public int LineCount = SongSoak.LineCount;
        public double LineSpacingSeconds = SongSoak.LineSpacingSeconds;
        public double FirstLineAt = SongSoak.FirstLineAt;
        public string Title = "Liftoff Lyrics 1.106.0 full-song soak";
        public bool LongSong;
        public bool HourSong;
        public double WorstFrameMs;
        public double FirstQuarterMeanMs;
        public double LastQuarterMeanMs;
        public bool TimingOk = true;
        public long FrameAllocBytes;
        public long PlaceAllocBytes;
        public long SearchAllocBytes;
        public long FallbackAllocBytes;
        public int CandidateSpots;

        public bool Clean
        {
            get
            {
                return Phrases == ExpectedPhrases &&
                       ThreeWordPhrases == ExpectedPhrases &&
                       PhrasesPlaced == ExpectedPhrases &&
                       (!LongSong || TimingOk) &&
                       Skipped == 0 && Duplicates == 0 && CueMisses == 0 &&
                       AppearMisses == 0 &&
                       MaxLive <= SongSoak.MaxLiveLimit &&
                       MaxLiveAtOnce <= SongSoak.MaxPatchesLimit &&
                       MaxPatches <= SongSoak.MaxPatchesLimit &&
                       MaxTaken <= SongSoak.MaxPatchesLimit &&
                       MaxCached <= SongSoak.MaxCachedLimit &&
                       MaxHudBoxes <= SongSoak.MaxHudBoxesLimit &&
                       MaxHudItems <= SongSoak.MaxPatchesLimit &&
                       MaxTimers <= SongSoak.MaxTimersLimit &&
                       After.Live == 0 && After.Fading == 0 && After.Taken == 0 &&
                       After.Patches == 0 && After.HudBoxes == 0 &&
                       After.HudItems == 0 && After.Docked == 0 &&
                       After.Timers == 0 && After.Cached <= SongSoak.MaxCachedLimit;
            }
        }

        public string ToText()
        {
            var inv = CultureInfo.InvariantCulture;
            var text = new StringBuilder();
            text.AppendLine(Title);
            text.AppendLine("Song: " + Phrases + " phrases of 3 words, " + LineCount +
                            " lines, " + LineSpacingSeconds.ToString("0.0", inv) +
                            " s apart, " + Seconds.ToString("0.0", inv) + " s at " +
                            SongSoak.FramesPerSecond + " fps");
            text.AppendLine("Player: walk, turn, stand still");
            text.AppendLine("Phrases placed: " + PhrasesPlaced + " / " + Phrases);
            text.AppendLine("Max live at once: " + MaxLiveAtOnce + " (live " + MaxLive +
                            ", fading " + MaxFading + ")");
            text.AppendLine("Max taken spots: " + MaxTaken);
            text.AppendLine("Max painter patches: " + MaxPatches);
            text.AppendLine("Max cached objects: " + MaxCached + " (cap " +
                            SongSoak.MaxCachedLimit + ")");
            text.AppendLine("Max HUD boxes: " + MaxHudBoxes + " (HUD list items " +
                            MaxHudItems + ")");
            text.AppendLine("Max timers: " + MaxTimers);
            text.AppendLine("Before: " + Before.Describe());
            text.AppendLine("After: " + After.Describe());
            text.AppendLine("Cue misses: " + CueMisses + " (worst placement delay " +
                            WorstCueDelay.ToString("0.000", inv) + " s)");
            text.AppendLine("Appear misses: " + AppearMisses + " (worst appear delay " +
                            WorstAppearDelay.ToString("0.000", inv) + " s)");
            text.AppendLine("Duplicates: " + Duplicates);
            text.AppendLine("Skipped: " + Skipped);
            text.AppendLine("Fallback phrases: " + FallbackPhrases);
            text.AppendLine("Docked phrases: " + DockedPhrases);
            text.AppendLine("HUD gap fill calls: " + GapFillCalls + ", hits: " + GapFillHits);
            text.AppendLine("Frame time: worst " + WorstFrameMs.ToString("0.000", inv) +
                            " ms, first quarter mean " + FirstQuarterMeanMs.ToString("0.0000", inv) +
                            " ms, last quarter mean " + LastQuarterMeanMs.ToString("0.0000", inv) +
                            " ms (no slowdown " + (TimingOk ? "yes" : "no") + ")");
            text.AppendLine("Limits: live <= " + SongSoak.MaxLiveLimit +
                            ", live+fading <= " + SongSoak.MaxPatchesLimit +
                            ", patches <= " + SongSoak.MaxPatchesLimit +
                            ", taken <= " + SongSoak.MaxPatchesLimit +
                            ", cached <= " + SongSoak.MaxCachedLimit +
                            ", HUD boxes <= " + SongSoak.MaxHudBoxesLimit +
                            ", timers <= " + SongSoak.MaxTimersLimit +
                            "; after song live/taken/patches/HUD/timers = 0");
            text.AppendLine("Result: " + (Clean ? "PASS" : "FAIL"));
            return text.ToString();
        }

        /// <summary>1.92.0: a short summary of the 8 minute, 300 phrase long-song run.</summary>
        public string ToLongSummary()
        {
            var inv = CultureInfo.InvariantCulture;
            var text = new StringBuilder();
            text.AppendLine("Liftoff Lyrics 1.106.0 long-song check");
            text.AppendLine("Song: " + Phrases + " phrases of 3 words, " + LineCount +
                            " lines, " + Seconds.ToString("0.0", inv) + " s (" +
                            (Seconds / 60.0).ToString("0.00", inv) + " min) at " +
                            SongSoak.FramesPerSecond + " fps");
            text.AppendLine("Phrases placed: " + PhrasesPlaced + " / " + Phrases +
                            " (skipped " + Skipped + ", duplicates " + Duplicates + ")");
            text.AppendLine("Cue timing: " + CueMisses + " misses, worst delay " +
                            WorstCueDelay.ToString("0.0000", inv) + " s (one frame = " +
                            SongSoak.CueToleranceSeconds.ToString("0.0000", inv) + " s)");
            text.AppendLine("Appear timing: " + AppearMisses + " misses, worst delay " +
                            WorstAppearDelay.ToString("0.0000", inv) + " s");
            text.AppendLine("Max live at once: " + MaxLiveAtOnce + " (live " + MaxLive +
                            ", fading " + MaxFading + "), patches " + MaxPatches +
                            ", taken " + MaxTaken + ", cached " + MaxCached + "/" +
                            SongSoak.MaxCachedLimit + ", HUD boxes " + MaxHudBoxes +
                            ", timers " + MaxTimers);
            text.AppendLine("Frame time: worst " + WorstFrameMs.ToString("0.000", inv) +
                            " ms, first quarter mean " + FirstQuarterMeanMs.ToString("0.0000", inv) +
                            " ms, last quarter mean " + LastQuarterMeanMs.ToString("0.0000", inv) +
                            " ms, slowdown " + (TimingOk ? "none" : "seen"));
            text.AppendLine("After: " + After.Describe());
            text.AppendLine("Result: " + (Clean ? "PASS" : "FAIL"));
            return text.ToString();
        }
    }

    /// <summary>Numbers from one 1.96.0 end-of-song check.</summary>
    public sealed class SongEndResult
    {
        public string Scenario = string.Empty;
        public int Phrases;
        public int PhrasesPlaced;
        public double Seconds;
        public int Frames;
        public double LastLineStart;
        public double LastLineFadeStart;
        public double LastLineHideAt;
        public double LastCueEnd;
        public double LastPhraseCue;
        public double LastPhrasePlacedAt = -1.0;
        public int LastLineLiveBeforeFade;
        public int LastLineFadingMid;
        public double StopAt = -1.0;
        public int StopFrames;
        public bool HeldDuringStop = true;
        public bool RequireAll = true;
        public double ClearAt = -1.0;
        public bool StayedClear = true;
        public SongSoakCounts Before = new SongSoakCounts();
        public SongSoakCounts DuringStop = new SongSoakCounts();
        public SongSoakCounts After = new SongSoakCounts();

        public bool ActiveZero
        {
            get
            {
                return After.Live == 0 && After.Fading == 0 && After.Taken == 0 &&
                       After.Patches == 0 && After.HudBoxes == 0 && After.HudItems == 0 &&
                       After.Docked == 0 && After.Timers == 0;
            }
        }

        public bool PacketOk
        {
            get
            {
                return (!RequireAll || PhrasesPlaced == Phrases) && ClearAt >= 0.0 &&
                       StayedClear && HeldDuringStop && ActiveZero &&
                       After.Cached <= SongSoak.MaxCachedLimit;
            }
        }

        public string ToText()
        {
            var inv = CultureInfo.InvariantCulture;
            var text = new StringBuilder();
            text.AppendLine("Liftoff Lyrics 1.106.0 song end check: " + Scenario);
            text.AppendLine("Phrases placed: " + PhrasesPlaced + " / " + Phrases);
            text.AppendLine("Last line: start " + LastLineStart.ToString("0.000", inv) +
                            " s, cue end " + LastCueEnd.ToString("0.000", inv) +
                            " s, fade start " + LastLineFadeStart.ToString("0.000", inv) +
                            " s, hide " + LastLineHideAt.ToString("0.000", inv) +
                            " s, last phrase cue " + LastPhraseCue.ToString("0.000", inv) +
                            " s, placed " + LastPhrasePlacedAt.ToString("0.000", inv) + " s");
            text.AppendLine("Live last-line phrases before fade: " + LastLineLiveBeforeFade +
                            ", fading at mid fade: " + LastLineFadingMid);
            if (StopAt >= 0.0)
            {
                text.AppendLine("Stop at " + StopAt.ToString("0.000", inv) + " s, held " +
                                StopFrames + " frames, stable " + (HeldDuringStop ? "yes" : "no") +
                                ", counts " + DuringStop.Describe());
            }

            text.AppendLine("Cleared at: " + (ClearAt >= 0.0 ? ClearAt.ToString("0.000", inv) + " s" : "not cleared") +
                            ", stayed clear: " + (StayedClear ? "yes" : "no"));
            text.AppendLine("Before: " + Before.Describe());
            text.AppendLine("After: " + After.Describe());
            text.AppendLine("Cached patches: " + After.Cached + " (limit " +
                            SongSoak.MaxCachedLimit + ")");
            text.AppendLine("Result: " + (PacketOk ? "PASS" : "FAIL"));
            return text.ToString();
        }
    }

    /// <summary>
    /// 1.88.0 full-song soak: 60 phrases of 3 words over 15 lines and about 3.4 minutes at
    /// 90 frames per second. The player walks, turns and stands still. The run uses the real
    /// surface search, phrase layout, line timing, word window, HUD docking and HUD gap fill
    /// code. It counts live and fading phrases, taken spots, painter patches, cached patch
    /// objects, HUD boxes and timers, and checks that the counts return to zero after the
    /// last phrase has fully faded.
    /// </summary>
    public static class SongSoak
    {
        public const int FramesPerSecond = 90;
        public const int PhraseCount = 60;
        public const int WordsPerPhrase = 3;
        public const int PhrasesPerLine = 3;
        public const int WordsPerLine = 9;
        public const int LineCount = 20;
        public const double LineSpacingSeconds = 10.5;
        public const double FirstLineAt = 5.0;
        public const double FadeSeconds = 1.2;
        public const double FadeInSeconds = SmoothArrivalRules.WordFadeInSeconds;
        public const int MaxLiveLimit = 12;
        public const int MaxPatchesLimit = 14;
        public const int MaxCachedLimit = 16;
        public const int MaxHudBoxesLimit = 3;
        public const int MaxTimersLimit = 12;
        public const double CueToleranceSeconds = 1.0 / FramesPerSecond + 1e-9;
        public const double AppearToleranceSeconds = 1.0 / FramesPerSecond + FadeInSeconds + 1e-9;
        public const int LongPhraseCount = 300;
        public const int LongLineCount = 100;
        public const double LongLineSpacingSeconds = 4.8;
        public const double LongFirstLineAt = 0.0;
        public const double LongWorstFrameLimitMs = 50.0;
        public const int HourLineCount = 11;
        public const double HourLineSpacingSeconds = 10.9;
        public const double HourFirstLineAt = 5.0;

        /// <summary>1.95.0: optional allocation probe for the hour-soak check.</summary>
        public static Func<long> AllocationProbe;

        private sealed class PhraseCue
        {
            public int Index;
            public int Line;
            public int Cursor;
            public int Count;
            public string Text = string.Empty;
            public double CueTime;
        }

        private sealed class SoakPatch
        {
            public bool Active;
            public int LineIndex;
            public int FirstWord;
            public int LineWordStart;
            public int LineWordEnd;
            public int WordsHeld;
            public long[] WordKeys = new long[0];
            public long WordKey;
            public bool InWindow;
            public PatchTiming Timing;
            public bool Fading;
            public bool Docked;
            public bool WasSeen;
            public int HudSlot;
            public double SongShowAt;
            public double Alpha;
            public double FirstVisibleAt = -1.0;
            public double PlacedAt;
            public double CueTime;
            public int PhraseIndex = -1;
            public bool Fallback;
            public string Text = string.Empty;
            public int ColliderId;
            public Vec3 Position;
            public Vec3 Centre;
            public Vec3 Right;
            public Vec3 Up;
            public Vec3 Normal;
            public double Width;
            public double Height;
            public readonly HudDockItem Hud = new HudDockItem();

            public void Release()
            {
                Active = false;
                InWindow = false;
                Docked = false;
                WasSeen = false;
                HudSlot = 0;
                LineWordStart = 0;
                LineWordEnd = 0;
                WordsHeld = 0;
                WordKeys = Array.Empty<long>();
                WordKey = 0;
                Fading = false;
                Alpha = 0.0;
                FirstVisibleAt = -1.0;
                PlacedAt = 0.0;
                CueTime = 0.0;
                PhraseIndex = -1;
                Fallback = false;
                Text = string.Empty;
                Hud.Active = false;
                Hud.Fading = false;
                Hud.Docked = false;
                Hud.Tag = null;
            }
        }

        private struct PlayerPose
        {
            public Vec3 Position;
            public Vec3 Forward;
        }

        private sealed class SoakState
        {
            private readonly LyricTrack _track;
            private readonly ScanSettings _settings;
            private readonly PlacementRules _rules;
            private readonly FontWordMeasure _measure;
            private readonly ScaledWordMeasure _layoutMeasure;
            private readonly FakeSurfaceRoom _room;
            private readonly SurfaceSearch _search;
            private readonly SongSoakResult _result;
            private readonly List<SoakPatch> _patches = new List<SoakPatch>(12);
            private readonly List<SoakPatch> _spare = new List<SoakPatch>(16);
            private readonly List<Vec3> _taken = new List<Vec3>(12);
            private readonly List<ScreenBox> _boxes = new List<ScreenBox>(12);
            private readonly List<PlacedWordShape> _wordShapes = new List<PlacedWordShape>(12);
            private readonly List<HudDockItem> _hudItems = new List<HudDockItem>(16);
            private readonly List<HudDockItem> _hudChain = new List<HudDockItem>(4);
            private readonly List<SoakPatch> _dockTargets = new List<SoakPatch>(4);
            private readonly List<SoakPatch> _dockOrder = new List<SoakPatch>(4);
            private readonly SongSoakCounts _frameCounts = new SongSoakCounts();
            private static readonly Comparison<SoakPatch> DockOrder = CompareDockOrder;
            private readonly List<SurfaceHitData> _hits = new List<SurfaceHitData>(4);
            private readonly WordWindow _window = new WordWindow();
            private readonly PlacedCues _placed = new PlacedCues();
            private readonly HashSet<int> _placedOnce = new HashSet<int>();
            private LinePlacement _lastPlacement;
            private PhrasePageAnchor _pageAnchor = new PhrasePageAnchor();
            private SoakPatch _pageAnchorPatch;
            private SoakPatch _lastPlacedPatch;
            private int _wordSerial = -1;
            private int _lastLine = -1;
            private int _currentLine = -1;

            public SoakState(LyricTrack track, ScanSettings settings, PlacementRules rules,
                FontWordMeasure measure, FakeSurfaceRoom room, SongSoakResult result)
            {
                _track = track;
                _settings = settings;
                _rules = rules;
                _measure = measure;
                _layoutMeasure = new ScaledWordMeasure(measure, 1.0);
                _room = room;
                _result = result;
                _search = new SurfaceSearch(settings);
                _window.Reset(MaxLiveLimit, FadeSeconds);
                _window.Fade = delegate(WordWindow.Entry entry)
                {
                    var patch = entry.Mesh as SoakPatch;
                    if (patch == null)
                    {
                        return;
                    }

                    patch.Fading = true;
                    if (patch.Timing.HideAt <= 0.0)
                    {
                        patch.Timing = new PatchTiming
                        {
                            ShowAt = patch.Timing.ShowAt,
                            FadeStart = entry.FadeStart,
                            HideAt = entry.DisposeAt
                        };
                    }
                };
                _window.Dispose = delegate(WordWindow.Entry entry)
                {
                    var patch = entry.Mesh as SoakPatch;
                    if (patch != null && LineLife.CanRetire(patch.Timing, entry.DisposeAt))
                    {
                        Retire(patch);
                    }
                };
                _window.CanFade = delegate(WordWindow.Entry entry, double songTime)
                {
                    var patch = entry.Mesh as SoakPatch;
                    return patch == null || !LineLife.InOwnTime(patch.Timing, songTime);
                };
            }

            public SongSoakCounts Counts()
            {
                var counts = new SongSoakCounts();
                FillCounts(counts);
                return counts;
            }

            public int PlacedCount
            {
                get { return _result.PhrasesPlaced; }
            }

            public int LiveOnLine(int line)
            {
                var count = 0;
                for (var i = 0; i < _patches.Count; i++)
                {
                    if (_patches[i].Active && !_patches[i].Fading && _patches[i].LineIndex == line)
                    {
                        count++;
                    }
                }

                return count;
            }

            public int FadingOnLine(int line)
            {
                var count = 0;
                for (var i = 0; i < _patches.Count; i++)
                {
                    if (_patches[i].Active && _patches[i].Fading && _patches[i].LineIndex == line)
                    {
                        count++;
                    }
                }

                return count;
            }

            /// <summary>1.96.0: fade every phrase out on the game clock, as the player does.</summary>
            public void FadeOutAll(double at, double seconds)
            {
                var fade = Math.Max(0.05, seconds);
                _lastLine = -1;
                _currentLine = -1;
                _hudItems.Clear();
                _hudChain.Clear();
                _dockTargets.Clear();
                for (var i = 0; i < _patches.Count; i++)
                {
                    var patch = _patches[i];
                    if (!patch.Active)
                    {
                        continue;
                    }

                    patch.Timing = new PatchTiming
                    {
                        ShowAt = 0.0,
                        FadeStart = at,
                        HideAt = at + fade
                    };
                    patch.SongShowAt = at - 10.0;
                    patch.Fading = true;
                }
            }

            private void FillCounts(SongSoakCounts counts)
            {
                counts.Live = 0;
                counts.Fading = 0;
                counts.Taken = 0;
                counts.Patches = 0;
                counts.Cached = 0;
                counts.HudBoxes = 0;
                counts.HudItems = 0;
                counts.Docked = 0;
                counts.Timers = 0;
                for (var i = 0; i < _patches.Count; i++)
                {
                    var patch = _patches[i];
                    if (patch.Fading)
                    {
                        counts.Fading++;
                    }
                    else
                    {
                        counts.Live++;
                    }

                    if (patch.Docked)
                    {
                        counts.Docked++;
                    }
                }

                counts.Taken = _taken.Count;
                counts.Patches = _patches.Count;
                counts.Cached = _spare.Count;
                counts.HudItems = _hudItems.Count;
                counts.HudBoxes = counts.Docked;
                counts.Timers = _window.Count;
            }

            public void RecordCounts()
            {
                FillCounts(_frameCounts);
                var c = _frameCounts;
                if (c.Live > _result.MaxLive) _result.MaxLive = c.Live;
                if (c.Fading > _result.MaxFading) _result.MaxFading = c.Fading;
                if (c.Total > _result.MaxLiveAtOnce) _result.MaxLiveAtOnce = c.Total;
                if (c.Taken > _result.MaxTaken) _result.MaxTaken = c.Taken;
                if (c.Patches > _result.MaxPatches) _result.MaxPatches = c.Patches;
                if (c.Cached > _result.MaxCached) _result.MaxCached = c.Cached;
                if (c.HudBoxes > _result.MaxHudBoxes) _result.MaxHudBoxes = c.HudBoxes;
                if (c.HudItems > _result.MaxHudItems) _result.MaxHudItems = c.HudItems;
                if (c.Docked > _result.MaxDocked) _result.MaxDocked = c.Docked;
                if (c.Timers > _result.MaxTimers) _result.MaxTimers = c.Timers;
                if (c.Live > _result.Peak.Live) _result.Peak.Live = c.Live;
                if (c.Fading > _result.Peak.Fading) _result.Peak.Fading = c.Fading;
                if (c.Taken > _result.Peak.Taken) _result.Peak.Taken = c.Taken;
                if (c.Patches > _result.Peak.Patches) _result.Peak.Patches = c.Patches;
                if (c.Cached > _result.Peak.Cached) _result.Peak.Cached = c.Cached;
                if (c.HudBoxes > _result.Peak.HudBoxes) _result.Peak.HudBoxes = c.HudBoxes;
                if (c.HudItems > _result.Peak.HudItems) _result.Peak.HudItems = c.HudItems;
                if (c.Docked > _result.Peak.Docked) _result.Peak.Docked = c.Docked;
                if (c.Timers > _result.Peak.Timers) _result.Peak.Timers = c.Timers;
            }

            public void UpdateFrame(double t, ScanView view, int currentLine)
            {
                _currentLine = currentLine;
                AgePatches(t);
                _window.SetLimit(MaxLiveLimit);
                _window.Update(t);
                UpdateDock(t, view);
            }

            private void AgePatches(double t)
            {
                for (var i = _patches.Count - 1; i >= 0; i--)
                {
                    var patch = _patches[i];
                    if (!patch.Active)
                    {
                        Retire(patch);
                        continue;
                    }

                    if (patch.Timing.HideAt > 0.0 && t >= patch.Timing.FadeStart - 1e-9)
                    {
                        patch.Fading = true;
                    }

                    var target = CalmPlacement.Alpha(t, patch.SongShowAt, patch.Timing, FadeInSeconds);
                    if (target <= 0.002 && patch.Timing.HideAt > 0.0 && t >= patch.Timing.HideAt)
                    {
                        patch.Fading = true;
                        Retire(patch);
                        continue;
                    }

                    patch.Alpha = target;
                    if (target > 0.002 && patch.FirstVisibleAt < 0.0)
                    {
                        patch.FirstVisibleAt = t;
                        var appearDelay = t - patch.CueTime;
                        if (appearDelay > _result.WorstAppearDelay)
                        {
                            _result.WorstAppearDelay = appearDelay;
                        }

                        if (appearDelay > AppearToleranceSeconds + 1e-9)
                        {
                            _result.AppearMisses++;
                        }
                    }
                }
            }

            private void UpdateDock(double t, ScanView view)
            {
                if (_currentLine < 0)
                {
                    _hudItems.Clear();
                    _hudChain.Clear();
                    _dockTargets.Clear();
                    return;
                }

                SyncHudItems();
                ReorderDocked(_currentLine);
                _dockTargets.Clear();
                for (var i = 0; i < _patches.Count; i++)
                {
                    var patch = _patches[i];
                    if (patch == null || !patch.Active || patch.Docked)
                    {
                        continue;
                    }

                    if (patch.Fading || patch.LineIndex != _currentLine)
                    {
                        continue;
                    }

                    double x, y, z;
                    var onScreen = view.Project(patch.Centre, out x, out y, out z) &&
                                   z > 0.01 && x >= -0.05 && x <= 1.05 &&
                                   y >= -0.05 && y <= 1.05;
                    if (patch.Alpha > 0.02 && onScreen)
                    {
                        patch.WasSeen = true;
                    }

                    if (patch.SongShowAt > t + 0.05)
                    {
                        continue;
                    }

                    if (patch.WasSeen && !onScreen)
                    {
                        _dockTargets.Add(patch);
                    }
                }

                if (_dockTargets.Count > 0)
                {
                    _dockTargets.Sort(DockOrder);
                    for (var i = 0; i < _dockTargets.Count; i++)
                    {
                        DockPatch(_dockTargets[i], t);
                    }

                    _dockTargets.Clear();
                }

                FillHudGaps(t);
            }

            private void SyncHudItems()
            {
                _hudItems.Clear();
                for (var i = 0; i < _patches.Count; i++)
                {
                    var patch = _patches[i];
                    if (patch == null)
                    {
                        continue;
                    }

                    var hud = patch.Hud;
                    hud.Line = patch.LineIndex;
                    hud.WordStart = patch.LineWordStart;
                    hud.WordEnd = patch.LineWordEnd;
                    hud.FirstWord = patch.FirstWord;
                    hud.ShowAt = patch.SongShowAt;
                    hud.Active = patch.Active;
                    hud.Fading = patch.Fading;
                    hud.Docked = patch.Docked;
                    hud.Tag = patch;
                    if (hud.Active)
                    {
                        _hudItems.Add(hud);
                    }
                }
            }

            private void DockPatch(SoakPatch patch, double t)
            {
                if (patch == null || !patch.Active || patch.Docked)
                {
                    return;
                }

                SyncHudItems();
                if (!HudDockBoard.DockOccurrence(_hudItems, patch.Hud, t, _hudChain))
                {
                    return;
                }

                DockHudChain();
                TrimDocked(patch.LineIndex, t);
            }

            private void FillHudGaps(double t)
            {
                if (_currentLine < 0)
                {
                    return;
                }

                SyncHudItems();
                _result.GapFillCalls++;
                if (!HudDockBoard.FillGaps(_hudItems, _currentLine, t, _hudChain))
                {
                    return;
                }

                _result.GapFillHits++;
                DockHudChain();
                TrimDocked(_currentLine, t);
            }

            private void DockHudChain()
            {
                for (var i = 0; i < _hudChain.Count; i++)
                {
                    var patch = _hudChain[i].Tag as SoakPatch;
                    if (patch != null && patch.Active && !patch.Docked)
                    {
                        patch.Docked = true;
                        patch.Hud.Docked = true;
                        _result.DockedPhrases++;
                    }
                }

                _hudChain.Clear();
            }

            private void TrimDocked(int line, double t)
            {
                while (DockedCount(line) > MaxHudBoxesLimit)
                {
                    SoakPatch earliest = null;
                    for (var i = 0; i < _patches.Count; i++)
                    {
                        var patch = _patches[i];
                        if (patch == null || !patch.Active || !patch.Docked ||
                            patch.LineIndex != line)
                        {
                            continue;
                        }

                        if (earliest == null ||
                            patch.LineWordStart < earliest.LineWordStart ||
                            (patch.LineWordStart == earliest.LineWordStart &&
                             patch.SongShowAt < earliest.SongShowAt))
                        {
                            earliest = patch;
                        }
                    }

                    if (earliest == null || !LineLife.CanRetire(earliest.Timing, t))
                    {
                        break;
                    }

                    Retire(earliest);
                }

                ReorderDocked(line);
            }

            private int DockedCount(int line)
            {
                var count = 0;
                for (var i = 0; i < _patches.Count; i++)
                {
                    var patch = _patches[i];
                    if (patch != null && patch.Active && patch.Docked &&
                        patch.LineIndex == line)
                    {
                        count++;
                    }
                }

                return count;
            }

            private void ReorderDocked(int line)
            {
                _dockOrder.Clear();
                for (var i = 0; i < _patches.Count; i++)
                {
                    var patch = _patches[i];
                    if (patch != null && patch.Active && patch.Docked &&
                        patch.LineIndex == line)
                    {
                        _dockOrder.Add(patch);
                    }
                }

                if (_dockOrder.Count == 0)
                {
                    return;
                }

                _dockOrder.Sort(DockOrder);
                for (var i = 0; i < _dockOrder.Count; i++)
                {
                    _dockOrder[i].HudSlot = i;
                }
            }

            private static int CompareDockOrder(SoakPatch a, SoakPatch b)
            {
                var byWord = a.LineWordStart.CompareTo(b.LineWordStart);
                if (byWord != 0)
                {
                    return byWord;
                }

                var byFirst = a.FirstWord.CompareTo(b.FirstWord);
                return byFirst != 0 ? byFirst : a.SongShowAt.CompareTo(b.SongShowAt);
            }

            public void PlacePhrase(PhraseCue phrase, double t, ScanView view)
            {
                if (phrase.Line != _lastLine)
                {
                    _lastLine = phrase.Line;
                    _lastPlacement = new LinePlacement();
                    _pageAnchor = new PhrasePageAnchor();
                    _pageAnchorPatch = null;
                }

                var tokens = _track.BuildWindow(phrase.Line, 1);
                var count = phrase.Count;
                var text = PhrasePlacement.Text(tokens, phrase.Cursor, count);
                var keys = PlacedCues.Keys(tokens, phrase.Cursor, count);
                if (!_placedOnce.Add(phrase.Index))
                {
                    _result.Duplicates++;
                    return;
                }

                if (!_placed.TryPlace(keys))
                {
                    _result.Duplicates++;
                    return;
                }

                _taken.Clear();
                for (var i = 0; i < _patches.Count; i++)
                {
                    _taken.Add(_patches[i].Position);
                }

                CollectBoxes(view);
                var anchor = PageAnchorFor(view);
                var query = new WordQuery
                {
                    Word = text,
                    Measure = _measure,
                    BaseWordHeight = _settings.WordHeight,
                    Style = WorldStyle.Neon,
                    MarginShare = 0.10,
                    MinMargin = SurfaceGuard.AroundWordGapMetres,
                    PlacedBoxes = _boxes,
                    PlacedWords = _wordShapes,
                    AllowSplit = false,
                    MinReadableCapShare = 0.018,
                    EyeLevelRange = 2.0,
                    LineAreaRadius = 4.0,
                    NoShrink = true,
                    PageAnchor = anchor
                };

                _hits.Clear();
                var searchProbe = AllocationProbe;
                var searchAllocStart = searchProbe != null ? searchProbe() : 0L;
                _search.Collect(view, _room, _taken, _lastPlacement, _rules, phrase.Line, 1, t,
                    _hits, null, 0.0, null, null, query);
                if (searchProbe != null)
                {
                    _result.SearchAllocBytes += searchProbe() - searchAllocStart;
                }

                _result.CandidateSpots += _search.LastClearanceCandidates;

                SurfaceHitData hit = default(SurfaceHitData);
                var found = false;
                for (var i = 0; i < _hits.Count; i++)
                {
                    var candidate = _hits[i];
                    if (!candidate.WordValid || candidate.Clear <= 0.01)
                    {
                        continue;
                    }

                    var layout = LayoutFor(tokens, phrase.Cursor, count, candidate);
                    if (layout.Count == count && Fits(candidate, layout))
                    {
                        hit = candidate;
                        found = true;
                        break;
                    }
                }

                if (!found)
                {
                    var fallbackProbe = AllocationProbe;
                    var fallbackAllocStart = fallbackProbe != null ? fallbackProbe() : 0L;
                    PhraseLayout fallbackLayout = null;
                    for (var slot = 0; slot < 96; slot++)
                    {
                        var air = FallbackPlacement.NearPlayer(view, text, _measure,
                            _settings.WordHeight, _settings.LineSpacing, slot,
                            "song soak: no wall spot", _boxes, _wordShapes, _room,
                            default(ScreenBox));
                        if (!air.WordValid || !air.Fallback)
                        {
                            continue;
                        }

                        if (fallbackLayout == null)
                        {
                            fallbackLayout = LayoutFor(tokens, phrase.Cursor, count, air);
                        }

                        if (fallbackLayout.Count == count && Fits(air, fallbackLayout))
                        {
                            hit = air;
                            found = true;
                            break;
                        }
                    }

                    if (fallbackProbe != null)
                    {
                        _result.FallbackAllocBytes += fallbackProbe() - fallbackAllocStart;
                    }
                }

                if (!found)
                {
                    _result.Skipped++;
                    _placed.Forget(keys);
                    return;
                }

                var finalLayout = LayoutFor(tokens, phrase.Cursor, count, hit);
                var timing = LineLife.ForLine(_track, phrase.Line, FadeSeconds);
                var lineStart = _track.Lines[phrase.Line].Start;
                if (t > lineStart && timing.FadeStart < t)
                {
                    var delay = t - lineStart;
                    timing.FadeStart += delay;
                    timing.HideAt += delay;
                }

                var patch = Rent();
                patch.Active = true;
                patch.LineIndex = phrase.Line;
                patch.FirstWord = phrase.Cursor;
                patch.LineWordStart = phrase.Cursor;
                patch.LineWordEnd = phrase.Cursor + count - 1;
                patch.WordsHeld = count;
                patch.WordKeys = keys;
                patch.WordKey = keys.Length > 0 ? keys[0] : 0;
                patch.ColliderId = hit.ColliderId;
                patch.Position = hit.Point;
                patch.Centre = hit.Point;
                patch.Right = hit.Right;
                patch.Up = hit.Up;
                patch.Normal = hit.Normal;
                patch.Width = finalLayout.Width;
                patch.Height = finalLayout.Height;
                patch.SongShowAt = Math.Max(t, phrase.CueTime);
                patch.Timing = timing;
                patch.Fading = false;
                patch.Docked = false;
                patch.WasSeen = false;
                patch.HudSlot = 0;
                patch.Alpha = 0.0;
                patch.FirstVisibleAt = -1.0;
                patch.PlacedAt = t;
                patch.CueTime = phrase.CueTime;
                patch.PhraseIndex = phrase.Index;
                patch.Fallback = hit.Fallback;
                patch.Text = text;
                patch.Hud.Line = patch.LineIndex;
                patch.Hud.WordStart = patch.LineWordStart;
                patch.Hud.WordEnd = patch.LineWordEnd;
                patch.Hud.FirstWord = patch.FirstWord;
                patch.Hud.ShowAt = patch.SongShowAt;
                patch.Hud.Active = true;
                patch.Hud.Fading = false;
                patch.Hud.Docked = false;
                patch.Hud.Tag = patch;
                _patches.Add(patch);
                _boxes.Add(WordPlacement.BoxFor(view, patch.Centre, patch.Right, patch.Up,
                    patch.Width, patch.Height));
                _wordShapes.Add(ShapeFor(patch));
                _lastPlacedPatch = patch;
                _lastPlacement = new LinePlacement
                {
                    Valid = true,
                    Line = phrase.Line,
                    Surface = hit.ColliderId,
                    CentreX = hit.Point.X,
                    CentreY = hit.Point.Y,
                    CentreZ = hit.Point.Z,
                    Width = hit.Width,
                    Height = hit.Height,
                    Along = hit.Along
                };
                if (!hit.Fallback && !hit.Rescue && hit.ColliderId > 0 && finalLayout.OneRow)
                {
                    _pageAnchor = PhrasePagePlacement.AnchorFor(hit, finalLayout.Width);
                    _pageAnchorPatch = patch;
                }
                else
                {
                    _pageAnchor = new PhrasePageAnchor();
                    _pageAnchorPatch = patch;
                }

                var nextWord = _wordSerial + 1;
                if (!_window.Add(nextWord, patch.WordKey, t, patch))
                {
                    _placed.Forget(keys);
                    Retire(patch);
                    _result.Skipped++;
                    return;
                }

                _wordSerial = nextWord;
                patch.InWindow = true;
                _result.PhrasesPlaced++;
                if (hit.Fallback)
                {
                    _result.FallbackPhrases++;
                }

                var cueDelay = t - phrase.CueTime;
                if (cueDelay > _result.WorstCueDelay)
                {
                    _result.WorstCueDelay = cueDelay;
                }

                if (cueDelay > CueToleranceSeconds + 1e-9)
                {
                    _result.CueMisses++;
                }
            }

            private PhraseLayout LayoutFor(IList<WordToken> tokens, int cursor, int count,
                SurfaceHitData hit)
            {
                var baseHeight = _settings.WordHeight > 0.0001
                    ? _settings.WordHeight
                    : LetterHeight.Reference;
                _layoutMeasure.Set(_measure, hit.CapHeight / baseHeight);
                return PhrasePlacement.Layout(tokens, cursor, count, _layoutMeasure, hit.CapHeight,
                    hit.RowHeight);
            }

            private static bool Fits(SurfaceHitData hit, PhraseLayout layout)
            {
                return hit.WordValid && layout != null && layout.Count > 0 &&
                       layout.Width <= hit.Width + 0.01 &&
                       layout.Height <= hit.Height + 0.01;
            }

            private void CollectBoxes(ScanView view)
            {
                _boxes.Clear();
                _wordShapes.Clear();
                for (var i = 0; i < _patches.Count; i++)
                {
                    var patch = _patches[i];
                    _boxes.Add(WordPlacement.BoxFor(view, patch.Centre, patch.Right, patch.Up,
                        patch.Width, patch.Height));
                    _wordShapes.Add(ShapeFor(patch));
                }
            }

            private static PlacedWordShape ShapeFor(SoakPatch patch)
            {
                return new PlacedWordShape
                {
                    ColliderId = patch.ColliderId,
                    Centre = patch.Centre,
                    Right = patch.Right,
                    Up = patch.Up,
                    Normal = patch.Normal,
                    Width = patch.Width,
                    Height = patch.Height,
                    WordCount = patch.WordsHeld
                };
            }

            private PhrasePageAnchor PageAnchorFor(ScanView view)
            {
                if (_pageAnchor == null || !_pageAnchor.Valid || _pageAnchorPatch == null)
                {
                    return null;
                }

                if (!_pageAnchorPatch.Active || _pageAnchorPatch.Docked ||
                    !_patches.Contains(_pageAnchorPatch))
                {
                    return null;
                }

                var box = WordPlacement.BoxFor(view, _pageAnchorPatch.Centre,
                    _pageAnchorPatch.Right, _pageAnchorPatch.Up, _pageAnchorPatch.Width,
                    _pageAnchorPatch.Height);
                if (!PhrasePagePlacement.IsOnScreen(box))
                {
                    return null;
                }

                return PhrasePagePlacement.FollowMode(view, _pageAnchor) != PageFollowMode.None
                    ? _pageAnchor
                    : null;
            }

            private SoakPatch Rent()
            {
                if (_spare.Count > 0)
                {
                    var last = _spare.Count - 1;
                    var patch = _spare[last];
                    _spare.RemoveAt(last);
                    return patch;
                }

                return new SoakPatch();
            }

            private void Retire(SoakPatch patch)
            {
                if (patch == null)
                {
                    return;
                }

                if (patch.InWindow)
                {
                    _window.Remove(patch.WordKey);
                    patch.InWindow = false;
                }

                _placed.Forget(patch.WordKeys);
                var index = _patches.IndexOf(patch);
                if (index >= 0)
                {
                    _patches.RemoveAt(index);
                }

                if (ReferenceEquals(patch, _lastPlacedPatch))
                {
                    _lastPlacedPatch = null;
                }

                if (ReferenceEquals(patch, _pageAnchorPatch))
                {
                    _pageAnchor = new PhrasePageAnchor();
                    _pageAnchorPatch = null;
                }

                patch.Release();
                if (_spare.Count < MaxPatchesLimit + 2)
                {
                    _spare.Add(patch);
                }

                if (_patches.Count == 0)
                {
                    ClearEmptyState();
                }
            }

            private void ClearEmptyState()
            {
                _taken.Clear();
                _boxes.Clear();
                _wordShapes.Clear();
                _hudItems.Clear();
                _hudChain.Clear();
                _dockTargets.Clear();
                _lastPlacedPatch = null;
                _pageAnchor = new PhrasePageAnchor();
                _pageAnchorPatch = null;
            }
        }

        public static SongSoakResult Run(TrueTypeFont font)
        {
            return Run(font, LineCount, LineSpacingSeconds, FirstLineAt, false);
        }

        /// <summary>
        /// 1.92.0: an 8 minute song with 100 lines and 300 phrases at 90 fps. It uses the
        /// same real placement, fade, retire and HUD code as the 1.88.0 soak.
        /// </summary>
        public static SongSoakResult RunLongSong(TrueTypeFont font)
        {
            return Run(font, LongLineCount, LongLineSpacingSeconds, LongFirstLineAt, true);
        }

        /// <summary>
        /// 1.95.0: one song of the one-hour session. Thirty of these make about one hour
        /// of play, with the same real placement, fade, retire and HUD code as the soak.
        /// </summary>
        public static SongSoakResult RunHourSong(TrueTypeFont font)
        {
            return Run(font, HourLineCount, HourLineSpacingSeconds, HourFirstLineAt, false, true);
        }

        private static SongSoakResult Run(TrueTypeFont font, int lineCount, double lineSpacing,
            double firstLineAt, bool longSong, bool hourSong = false)
        {
            if (font == null)
            {
                throw new ArgumentNullException("font");
            }

            var track = BuildTrack(lineCount, lineSpacing, firstLineAt);
            var settings = BuildSettings();
            var rules = BuildRules(settings);
            var measure = new FontWordMeasure(font, settings.WordHeight);
            var room = BuildRoom();
            var phrases = BuildPhrases(track);
            var result = new SongSoakResult();
            result.ExpectedPhrases = phrases.Count;
            result.LineCount = lineCount;
            result.LineSpacingSeconds = lineSpacing;
            result.FirstLineAt = firstLineAt;
            result.LongSong = longSong;
            result.HourSong = hourSong;
            result.Title = hourSong
                ? "Liftoff Lyrics 1.106.0 hour soak song"
                : (longSong
                    ? "Liftoff Lyrics 1.106.0 long-song soak"
                    : "Liftoff Lyrics 1.106.0 full-song soak");
            result.Phrases = phrases.Count;
            for (var i = 0; i < phrases.Count; i++)
            {
                if (phrases[i].Count == WordsPerPhrase)
                {
                    result.ThreeWordPhrases++;
                }
            }

            var state = new SoakState(track, settings, rules, measure, room, result);
            result.Before = state.Counts();
            var lastTiming = LineLife.ForLine(track, track.Count - 1, FadeSeconds);
            var endTime = lastTiming.HideAt + 1.0;
            var frames = (int)Math.Ceiling(endTime * FramesPerSecond);
            result.Frames = frames;
            result.Seconds = frames / (double)FramesPerSecond;
            var nextPhrase = 0;
            var quarter = Math.Max(1, frames / 4);
            var firstQuarterMs = 0.0;
            var lastQuarterMs = 0.0;
            var firstQuarterFrames = 0;
            var lastQuarterFrames = 0;
            for (var frame = 0; frame < frames; frame++)
            {
                var frameStart = Stopwatch.GetTimestamp();
                var t = frame / (double)FramesPerSecond;
                var pose = longSong ? LongPoseAt(t) : PoseAt(t);
                var view = ScanView.Make(pose.Position, pose.Forward, Vec3.Up, 60.0, 16.0 / 9.0);
                var currentLine = track.IndexAt(t);
                var probe = AllocationProbe;
                var frameAllocStart = probe != null ? probe() : 0L;
                state.UpdateFrame(t, view, currentLine);
                if (probe != null)
                {
                    result.FrameAllocBytes += probe() - frameAllocStart;
                }

                while (nextPhrase < phrases.Count &&
                       phrases[nextPhrase].CueTime <= t + 1e-9)
                {
                    var placeAllocStart = probe != null ? probe() : 0L;
                    state.PlacePhrase(phrases[nextPhrase], t, view);
                    if (probe != null)
                    {
                        result.PlaceAllocBytes += probe() - placeAllocStart;
                    }

                    nextPhrase++;
                }

                state.RecordCounts();
                var frameMs = (Stopwatch.GetTimestamp() - frameStart) * 1000.0 /
                              Stopwatch.Frequency;
                if (frameMs > result.WorstFrameMs)
                {
                    result.WorstFrameMs = frameMs;
                }

                if (frame < quarter)
                {
                    firstQuarterMs += frameMs;
                    firstQuarterFrames++;
                }

                if (frame >= frames - quarter)
                {
                    lastQuarterMs += frameMs;
                    lastQuarterFrames++;
                }
            }

            result.FirstQuarterMeanMs = firstQuarterFrames > 0
                ? firstQuarterMs / firstQuarterFrames
                : 0.0;
            result.LastQuarterMeanMs = lastQuarterFrames > 0
                ? lastQuarterMs / lastQuarterFrames
                : 0.0;
            // 1.92.0: a single desktop or VM scheduling pause can spike one frame, so the
            // slowdown test compares the mean frame cost of the first and last quarters.
            result.TimingOk = result.FirstQuarterMeanMs > 0.0 &&
                              result.LastQuarterMeanMs <= result.FirstQuarterMeanMs * 2.0 + 0.005;
            result.After = state.Counts();
            return result;
        }

        /// <summary>1.96.0: last line holds for its whole own time, fades normally and clears.</summary>
        public static SongEndResult RunEndLastLine(TrueTypeFont font)
        {
            var track = BuildTrack(6, 5.0, 1.0);
            var last = LineLife.ForLine(track, track.Count - 1, FadeSeconds);
            return RunEndScenario(font, "last line hold and fade", track, last.HideAt + 1.5,
                -1.0, 0.0, true);
        }

        /// <summary>1.96.0: player stop/close during the last line holds, fades and clears.</summary>
        public static SongEndResult RunEndStopDuringLastLine(TrueTypeFont font)
        {
            var track = BuildTrack(6, 5.0, 1.0);
            var last = LineLife.ForLine(track, track.Count - 1, FadeSeconds);
            var stopAt = last.FadeStart - 0.05;
            var total = stopAt + 2.0 + FadeSeconds + 1.5;
            return RunEndScenario(font, "stop during last line", track, total,
                stopAt, 2.0, false);
        }

        /// <summary>1.96.0: lyrics end before the music (instrumental outro), counts stay zero.</summary>
        public static SongEndResult RunEndShortLyrics(TrueTypeFont font)
        {
            var track = BuildTrack(4, 3.0, 1.0);
            return RunEndScenario(font, "lyrics shorter than track", track, 30.0,
                -1.0, 0.0, true);
        }

        /// <summary>1.96.0: the same song played again at once starts clean from 0:00.</summary>
        public static void RunEndRepeatSameSong(TrueTypeFont font, out SongEndResult first,
            out SongEndResult second)
        {
            var track = BuildTrack(5, 4.0, 1.0);
            var last = LineLife.ForLine(track, track.Count - 1, FadeSeconds);
            var total = last.HideAt + 1.2;
            first = RunEndScenario(font, "repeat same song (first play)", track, total,
                -1.0, 0.0, true);
            second = RunEndScenario(font, "repeat same song (second play from 0:00)", track, total,
                -1.0, 0.0, true);
        }

        private static bool ActiveZero(SongSoakCounts counts)
        {
            return counts != null &&
                   counts.Live == 0 && counts.Fading == 0 && counts.Taken == 0 &&
                   counts.Patches == 0 && counts.HudBoxes == 0 && counts.HudItems == 0 &&
                   counts.Docked == 0 && counts.Timers == 0;
        }

        private static SongEndResult RunEndScenario(TrueTypeFont font, string scenario,
            LyricTrack track, double totalSeconds, double stopAt, double stopHold,
            bool requireAll)
        {
            if (font == null)
            {
                throw new ArgumentNullException("font");
            }

            var settings = BuildSettings();
            var rules = BuildRules(settings);
            var measure = new FontWordMeasure(font, settings.WordHeight);
            var room = BuildRoom();
            var phrases = BuildPhrases(track);
            var soak = new SongSoakResult();
            soak.ExpectedPhrases = phrases.Count;
            soak.Phrases = phrases.Count;
            soak.Title = "Liftoff Lyrics 1.106.0 song end check";
            var state = new SoakState(track, settings, rules, measure, room, soak);
            var lastLine = track.Count - 1;
            var lastTiming = LineLife.ForLine(track, lastLine, FadeSeconds);
            var result = new SongEndResult();
            result.Scenario = scenario;
            result.RequireAll = requireAll;
            result.StopAt = stopAt;
            result.Phrases = phrases.Count;
            result.LastLineStart = track.Lines[lastLine].Start;
            result.LastLineFadeStart = lastTiming.FadeStart;
            result.LastLineHideAt = lastTiming.HideAt;
            result.LastCueEnd = track.Lines[lastLine].CueEnd;
            result.LastPhraseCue = phrases.Count > 0 ? phrases[phrases.Count - 1].CueTime : 0.0;
            result.Before = state.Counts();
            var frames = (int)Math.Ceiling(totalSeconds * FramesPerSecond);
            var holdEnd = stopAt >= 0.0 ? stopAt + stopHold : -1.0;
            var nextPhrase = 0;
            var fading = false;
            var holdStarted = false;
            var holdFirst = (SongSoakCounts)null;
            var clearEligible = false;
            var fadeStartForSample = stopAt >= 0.0 ? stopAt : lastTiming.FadeStart;
            for (var frame = 0; frame < frames; frame++)
            {
                var gameT = frame / (double)FramesPerSecond;
                var inHold = stopAt >= 0.0 && gameT >= stopAt - 1e-9 && gameT < holdEnd - 1e-9;
                var inFade = stopAt >= 0.0 && gameT >= holdEnd - 1e-9;
                var t = gameT;
                if (stopAt >= 0.0)
                {
                    if (inHold)
                    {
                        t = stopAt;
                    }
                    else if (inFade)
                    {
                        if (!fading)
                        {
                            state.FadeOutAll(stopAt, FadeSeconds);
                            fading = true;
                        }

                        t = stopAt + (gameT - holdEnd);
                    }
                }

                var pose = PoseAt(t);
                var view = ScanView.Make(pose.Position, pose.Forward, Vec3.Up, 60.0, 16.0 / 9.0);
                var currentLine = track.IndexAt(t);
                state.UpdateFrame(t, view, currentLine);
                if (!inFade)
                {
                    while (nextPhrase < phrases.Count &&
                           phrases[nextPhrase].CueTime <= t + 1e-9)
                    {
                        var beforePlaced = state.PlacedCount;
                        state.PlacePhrase(phrases[nextPhrase], t, view);
                        if (state.PlacedCount > beforePlaced && nextPhrase == phrases.Count - 1)
                        {
                            result.LastPhrasePlacedAt = t;
                        }

                        nextPhrase++;
                    }
                }

                var counts = state.Counts();
                var live = state.LiveOnLine(lastLine);
                if (t < lastTiming.FadeStart - 1e-9 && live > result.LastLineLiveBeforeFade)
                {
                    result.LastLineLiveBeforeFade = live;
                }

                if (t > fadeStartForSample + 0.10 && t < fadeStartForSample + FadeSeconds - 0.10)
                {
                    var fadingNow = state.FadingOnLine(lastLine);
                    if (fadingNow > result.LastLineFadingMid)
                    {
                        result.LastLineFadingMid = fadingNow;
                    }
                }

                if (inHold)
                {
                    if (!holdStarted)
                    {
                        holdStarted = true;
                        holdFirst = counts;
                        result.DuringStop = counts;
                        result.StopFrames = 1;
                    }
                    else
                    {
                        result.StopFrames++;
                        if (!SameActive(holdFirst, counts))
                        {
                            result.HeldDuringStop = false;
                        }
                    }
                }

                if (!clearEligible && (nextPhrase >= phrases.Count ||
                    (stopAt >= 0.0 && fading && t >= stopAt + FadeSeconds + 1e-6)))
                {
                    clearEligible = true;
                }

                if (clearEligible)
                {
                    if (ActiveZero(counts))
                    {
                        if (result.ClearAt < 0.0)
                        {
                            result.ClearAt = t;
                        }
                    }
                    else if (result.ClearAt >= 0.0)
                    {
                        result.StayedClear = false;
                    }
                }
            }

            result.Frames = frames;
            result.Seconds = frames / (double)FramesPerSecond;
            result.PhrasesPlaced = state.PlacedCount;
            result.After = state.Counts();
            if (result.DuringStop == null)
            {
                result.DuringStop = new SongSoakCounts();
            }

            if (result.DuringStop.Live + result.DuringStop.Fading <= 0)
            {
                result.HeldDuringStop = stopAt < 0.0;
            }

            return result;
        }

        private static bool SameActive(SongSoakCounts a, SongSoakCounts b)
        {
            return a.Live == b.Live && a.Fading == b.Fading && a.Taken == b.Taken &&
                   a.Patches == b.Patches && a.HudBoxes == b.HudBoxes &&
                   a.HudItems == b.HudItems && a.Docked == b.Docked &&
                   a.Timers == b.Timers;
        }

        private static LyricTrack BuildTrack(int lineCount, double lineSpacing, double firstLineAt)
        {
            var text = new StringBuilder();
            for (var i = 0; i < lineCount; i++)
            {
                var start = firstLineAt + i * lineSpacing;
                text.Append('[').Append(FormatTime(start)).Append(']');
                text.AppendLine("we can fly hold me now go go go");
            }

            return LyricFormat.Parse(text.ToString(), "song-soak.lrc", 3.4).Finish();
        }

        private static string FormatTime(double seconds)
        {
            var minutes = (int)(seconds / 60.0);
            var rest = seconds - minutes * 60.0;
            return minutes.ToString("00", CultureInfo.InvariantCulture) + ":" +
                   rest.ToString("00.00", CultureInfo.InvariantCulture);
        }

        private static List<PhraseCue> BuildPhrases(LyricTrack track)
        {
            var list = new List<PhraseCue>();
            var rules = CueRules.Defaults();
            // This soak models the fixed 3-word cue sheet, not emphasis cue isolation.
            rules.Emphasis = false;
            for (var line = 0; line < track.Count; line++)
            {
                var tokens = track.BuildWindow(line, 1);
                var sheet = CueSheet.Build(tokens, 0, tokens.Count, track, rules);
                var cursor = 0;
                for (var c = 0; c < sheet.Count; c++)
                {
                    var count = sheet.Bounds[c] - cursor;
                    if (count <= 0)
                    {
                        continue;
                    }

                    var phrase = new PhraseCue();
                    phrase.Index = list.Count;
                    phrase.Line = line;
                    phrase.Cursor = cursor;
                    phrase.Count = count;
                    phrase.Text = PhrasePlacement.Text(tokens, cursor, count);
                    phrase.CueTime = sheet.Times[c];
                    list.Add(phrase);
                    cursor = sheet.Bounds[c];
                }
            }

            return list;
        }

        private static FakeSurfaceRoom BuildRoom()
        {
            var room = new FakeSurfaceRoom();
            room.Quad(new Vec3(0.0, 2.5, 8.0), new Vec3(1, 0, 0), new Vec3(0, 1, 0),
                20.0, 5.0, "front wall", "wall");
            room.Quad(new Vec3(8.0, 2.5, 0.0), new Vec3(0, 0, -1), new Vec3(0, 1, 0),
                20.0, 5.0, "right wall", "wall");
            room.Quad(new Vec3(0.0, 2.5, -8.0), new Vec3(-1, 0, 0), new Vec3(0, 1, 0),
                20.0, 5.0, "back wall", "wall");
            room.Quad(new Vec3(-8.0, 2.5, 0.0), new Vec3(0, 0, 1), new Vec3(0, 1, 0),
                20.0, 5.0, "left wall", "wall");
            return room;
        }

        private static ScanSettings BuildSettings()
        {
            var settings = ScanSettings.Defaults();
            var preset = Presets.Default;
            settings.MinDistance = preset.MinDistance;
            settings.MaxDistance = preset.MaxDistance;
            settings.SurfaceMargin = 0.15;
            settings.MaxBlockWidth = preset.MaxBlockWidth;
            settings.MinBlockWidth = 0.55;
            settings.RowHeight = preset.RowHeight;
            settings.WordHeight = preset.WordHeight;
            settings.LineSpacing = preset.RowHeight / preset.WordHeight;
            settings.MaxRowsPerSurface = 3;
            settings.ViewAngleDegrees = 110.0;
            settings.CurveFlatness = 0.05;
            settings.RaysPerSecond = 600.0;
            settings.MaxSampleRays = 96;
            settings.KeptCandidates = 12;
            return settings;
        }

        private static PlacementRules BuildRules(ScanSettings settings)
        {
            var rules = PlacementRules.ForPreset(Presets.Default, settings.MinDistance,
                settings.MaxDistance, settings.RowHeight);
            rules.MinClear = 1.0;
            return rules;
        }

        /// <summary>1.92.0: a smooth loop around the room for the 8 minute song.</summary>
        private static PlayerPose LongPoseAt(double t)
        {
            var angle = t / 40.0 * Math.PI * 2.0;
            var pose = new PlayerPose();
            pose.Position = new Vec3(3.0 * Math.Sin(angle), 1.7, 3.0 * Math.Cos(angle));
            pose.Forward = new Vec3(Math.Cos(angle), 0.0, -Math.Sin(angle));
            return pose;
        }

        private static PlayerPose PoseAt(double t)
        {
            var yaw = 0.0;
            if (t < 25.0)
            {
                yaw = 0.0;
            }
            else if (t < 40.0)
            {
                yaw = 90.0 * Smooth((t - 25.0) / 15.0);
            }
            else if (t < 85.0)
            {
                yaw = 90.0;
            }
            else if (t < 100.0)
            {
                yaw = 90.0 + 90.0 * Smooth((t - 85.0) / 15.0);
            }
            else if (t < 145.0)
            {
                yaw = 180.0;
            }
            else if (t < 160.0)
            {
                yaw = 180.0 + 90.0 * Smooth((t - 145.0) / 15.0);
            }
            else if (t < 190.0)
            {
                yaw = 270.0;
            }
            else if (t < 205.0)
            {
                yaw = 270.0 + 90.0 * Smooth((t - 190.0) / 15.0);
            }
            else
            {
                yaw = 360.0;
            }

            var x = 0.0;
            var z = -2.0;
            if (t < 25.0)
            {
                x = 0.0;
                z = -2.0 + 4.0 * (t / 25.0);
            }
            else if (t < 40.0)
            {
                x = 0.0;
                z = 2.0;
            }
            else if (t < 70.0)
            {
                x = 2.0 * ((t - 40.0) / 30.0);
                z = 2.0;
            }
            else if (t < 100.0)
            {
                x = 2.0;
                z = 2.0;
            }
            else if (t < 130.0)
            {
                x = 2.0;
                z = 2.0 - 4.0 * ((t - 100.0) / 30.0);
            }
            else if (t < 145.0)
            {
                x = 2.0;
                z = -2.0;
            }
            else if (t < 175.0)
            {
                x = 2.0 - 4.0 * ((t - 145.0) / 30.0);
                z = -2.0;
            }
            else if (t < 205.0)
            {
                x = -2.0;
                z = -2.0;
            }
            else
            {
                x = -2.0;
                z = -2.0 + 4.0 * ((t - 205.0) / 15.0);
            }

            var radians = yaw * Math.PI / 180.0;
            var pose = new PlayerPose();
            pose.Position = new Vec3(x, 1.7, z);
            pose.Forward = new Vec3(Math.Sin(radians), 0.0, Math.Cos(radians));
            return pose;
        }

        private static double Smooth(double t)
        {
            if (t <= 0.0)
            {
                return 0.0;
            }

            if (t >= 1.0)
            {
                return 1.0;
            }

            return t * t * (3.0 - 2.0 * t);
        }
    }
}
