using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using BepInEx.Configuration;
using LiftoffLyrics.Core;
using UnityEngine;

namespace LiftoffLyrics
{
    /// <summary>
    /// Every number the mod uses, in BepInEx/config/com.freebuff.liftofflyrics.cfg.
    /// Keys default to the number pad, with F1..F3 and F7..F10 for the main actions.
    /// </summary>
    public sealed class Settings
    {
        /// <summary>F6 also steps the word style, even when the saved key is another key.</summary>
        public const KeyCode StyleFallbackKey = KeyCode.F6;

        private readonly ConfigFile _source;
        private readonly string _pluginFolder;

        /// <summary>The file these settings came from; save it when the menu closes.</summary>
        public ConfigFile Source
        {
            get { return _source; }
        }

        public readonly ConfigEntry<int> SettingsVersion;
        public readonly ConfigEntry<bool> KeysMovedToNumberPad;
        public readonly ConfigEntry<bool> KeysMovedForPanel;
        public readonly ConfigEntry<string> StartPreset;
        public readonly ConfigEntry<bool> PaintOnStart;

        /// <summary>
        /// Harmony camera hooks are off by default: the polling route (Camera.main in Update,
        /// media on its worker thread) draws with no patches. When true, the load-time hook
        /// self-check still has to report PASS for every target before any patch is made.
        /// </summary>
        public readonly ConfigEntry<bool> UseHarmonyHooks;
        public readonly ConfigEntry<bool> MusicOnStart;
        public readonly ConfigEntry<bool> OsdOnStart;
        public ConfigEntry<float> RaysPerSecond;
        public readonly ConfigEntry<int> MaxActiveSurfaces;

        /// <summary>Most wall words that may be fully visible at once. The current line may set a lower cap.</summary>
        public readonly ConfigEntry<int> MaxVisibleWords;

        /// <summary>Off by default. Records frame time, words, triangles and draw calls while a word is up.</summary>
        public readonly ConfigEntry<bool> ProfileFrames;

        /// <summary>1.156.18: off by default. Adds detail to the log for 120 s, then turns itself off.</summary>
        public readonly ConfigEntry<bool> DiagnosticLog;

        /// <summary>Off by default. F9 shows the nearest word's score, runner-up, clear share and height.</summary>
        public readonly ConfigEntry<bool> PlacementDebugOnStart;

        /// <summary>On by default. Counts flight cells and predicts a line spot when the model is sure.</summary>
        public readonly ConfigEntry<bool> PredictivePlacementOn;

        /// <summary>Share of past visits that must match the current move before a prediction is used.</summary>
        public readonly ConfigEntry<float> PredictionConfidence;

        /// <summary>Off by default. Draws a faint outline of the predicted line before the real line appears.</summary>
        public readonly ConfigEntry<bool> GhostLineOn;
        public readonly ConfigEntry<float> MaxPaintPerScan;

        /// <summary>How far a curved surface may fall away from the piece, in metres.</summary>
        public readonly ConfigEntry<float> CurveFlatness;

        public readonly ConfigEntry<float> WordHeight;
        public readonly ConfigEntry<bool> HudDocking;
        public readonly ConfigEntry<bool> HudOcclusionDocking;
        /// <summary>1.143.0: off by default. Wall words keep the wall angle and never turn.</summary>
        public readonly ConfigEntry<bool> SurfaceFacesPlayer;
        /// <summary>1.143.0: Normal or Tricks (fixed words, collision, no HUD, 10 s hold).</summary>
        public readonly ConfigEntry<string> TextMode;
        public readonly ConfigEntry<int> MaxRowsPerSurface;
        public readonly ConfigEntry<float> LineSpacing;
        public readonly ConfigEntry<float> SurfaceMargin;
        public readonly ConfigEntry<float> MaxBlockWidth;
        public readonly ConfigEntry<float> MinBlockWidth;
        public readonly ConfigEntry<float> MinDistance;
        public readonly ConfigEntry<float> MaxDistance;
        public readonly ConfigEntry<float> LineAreaRadius;
        public readonly ConfigEntry<float> LineAhead;
        public readonly ConfigEntry<float> LineGap;
        public readonly ConfigEntry<float> ViewAngleDegrees;
        public readonly ConfigEntry<int> LookaheadLines;

        public readonly ConfigEntry<float> PaintHoldSeconds;
        public readonly ConfigEntry<float> FadeSeconds;
        public readonly ConfigEntry<float> FadeInSeconds;
        public readonly ConfigEntry<float> LineCatchUpSeconds;

        /// <summary>How much an unsung word is dimmed, from 0 to 0.75.</summary>
        public readonly ConfigEntry<float> HighlightDim;

        /// <summary>1.60.0: on by default. The current word is a little brighter than the rest of the line.</summary>
        public readonly ConfigEntry<bool> BrightCurrentWord;

        /// <summary>Cost preset: pieces, glow layers, halo strength and the write speed together.</summary>
        public readonly ConfigEntry<string> Quality;

        /// <summary>The quality numbers in force this session.</summary>
        public QualityValues QualityNow;

        public readonly ConfigEntry<string> StartStyle;
        public readonly ConfigEntry<string> SignStyleName;
        public readonly ConfigEntry<float> NeonTubeRatio;

        /// <summary>The new 1.56 neon sign look: tube thickness, glow, plate, shadow and quality.</summary>
        public readonly ConfigEntry<float> NeonTubeThickness;
        public readonly ConfigEntry<float> NeonGlowStrength;
        public readonly ConfigEntry<bool> NeonPlate;
        public readonly ConfigEntry<bool> NeonShadow;
        public readonly ConfigEntry<string> NeonLookQualityName;

        /// <summary>1.157.0: the physical sign style now in use. A bad value reads as Neon.</summary>
        public SignStyle SignStyleNow
        {
            get
            {
                return SignStyles.ParseOrDefault(SignStyleName != null ? SignStyleName.Value : null);
            }
        }

        public NeonLookSettings LookNow
        {
            get
            {
                NeonLookQuality kind;
                if (!NeonLookProfiles.TryParse(NeonLookQualityName.Value, out kind))
                {
                    kind = NeonLookQuality.Normal;
                }

                var look = NeonLookSettings.Default;
                look.TubeThickness = NeonTubeThickness.Value;
                look.GlowStrength = NeonGlowStrength.Value;
                look.Plate = NeonPlate.Value;
                look.Shadow = NeonShadow.Value;
                look.Quality = kind;
                return look;
            }
        }
        public readonly ConfigEntry<string> NeonGlyphFile;
        public readonly ConfigEntry<string> Palette;

        /// <summary>On by default. Gold, warm white, brighter tubes and one smooth swell on emphasis words.</summary>
        public readonly ConfigEntry<bool> EmphasisColour;

        /// <summary>Off by default. Only the most recent word takes the chosen colour, until the next lands.</summary>
        public readonly ConfigEntry<bool> MostRecentColour;

        /// <summary>Chosen emphasis accent colour as six hex digits. Default gold ffd23a.</summary>
        public readonly ConfigEntry<string> EmphasisAccentColour;

        /// <summary>Chosen most-recent-word colour as six hex digits. Default warm white fff1d0.</summary>
        public readonly ConfigEntry<string> MostRecentColourHex;

        /// <summary>Off by default. Allows the companion app to make AI emphasis marks with Groq. The plugin itself never calls the network.</summary>
        public readonly ConfigEntry<bool> AiEmphasis;

        /// <summary>Off by default. With AI emphasis on, the companion app adds AI marks for each song by itself, with no button press.</summary>
        public readonly ConfigEntry<bool> AiEmphasisAuto;

        /// <summary>Off by default. Remembers good line spots per song and map and reuses them when still safe.</summary>
        public readonly ConfigEntry<bool> RememberSpots;

        /// <summary>Off by default. Shows a very faint preview of the next few words at the next line's safe planned spot.</summary>
        public readonly ConfigEntry<bool> NextLinePreview;

        /// <summary>Off by default. Remembers the preset, distance and word height (sign scale) he set by hand for each song.</summary>
        public readonly ConfigEntry<bool> RememberSongLook;

        /// <summary>1.161.16 off by default. Lets the small nudge keys move or turn the showing line.</summary>
        public readonly ConfigEntry<bool> NudgeLine;

        /// <summary>1.161.16 off by default. Keeps a fresh line spot out of the middle of the view.</summary>
        public readonly ConfigEntry<bool> KeepCentreClear;

        /// <summary>Off by default. Stops lyric drawing and all lyric work while the game is paused or a menu is open.</summary>
        public readonly ConfigEntry<bool> QuietWhilePaused;

        /// <summary>Off by default. Holds a finished line for a fixed 1.5 seconds after its last word is due, never past the next line.</summary>
        public readonly ConfigEntry<bool> HoldFinishedLines;

        /// <summary>On by default. Uses the game's own bloom with HDR emissive values above white when a real bloom pass is confirmed.</summary>
        public readonly ConfigEntry<bool> RealBloom;

        /// <summary>Off by default. Uses a usable game neon sign material on the lyric signs when one is found.</summary>
        public readonly ConfigEntry<bool> UseGameNeonMaterial;

        /// <summary>Off by default. In a tight area, lets upright readable words sit on steep wall angles near the player.</summary>
        public readonly ConfigEntry<bool> SteepTightWalls;

        public readonly ConfigEntry<float> OutlineWidth;
        public readonly ConfigEntry<float> SceneLightTint;

        /// <summary>Use the TextMeshPro material glow when the game's font material has it.</summary>
        public readonly ConfigEntry<bool> LetterGlow;

        /// <summary>Optional text colour effects. All three start off, so the old look is unchanged.</summary>
        public readonly ConfigEntry<bool> GradientTopDown;
        public readonly ConfigEntry<bool> LetterColourOffset;
        public readonly ConfigEntry<bool> ColourCycle;

        /// <summary>
        /// The custom TMP SDF shader path. Off by default, so a missing bundle changes nothing.
        /// The numbers are the reference files' values; they only reach a shader when this is on.
        /// </summary>
        public readonly ConfigEntry<bool> UseCustomShader;
        public readonly ConfigEntry<int> ShaderGradientStops;
        public readonly ConfigEntry<string> ShaderGradientColours;
        public readonly ConfigEntry<float> ShaderScrollSpeed;
        public readonly ConfigEntry<float> ShaderGlowPower;
        public readonly ConfigEntry<float> ShaderBevelDepth;

        public readonly ConfigEntry<bool> UseGameFont;
        public readonly ConfigEntry<string> FontName;
        /// <summary>1.143.0: imported font file for the word styles (.ttf). Empty uses Fonts\ or the shipped font.</summary>
        public readonly ConfigEntry<string> FontFile;
        public readonly ConfigEntry<float> OsdHeight;
        public readonly ConfigEntry<float> OsdDistance;
        public readonly ConfigEntry<float> OsdOffsetY;

        public readonly ConfigEntry<bool> MidairOnStart;
        public readonly ConfigEntry<int> MaxMidairPanels;
        public readonly ConfigEntry<float> MidairWordHeight;
        public readonly ConfigEntry<float> MidairColumnWidth;
        public readonly ConfigEntry<float> MidairGapWidth;
        public readonly ConfigEntry<int> MidairRows;
        public readonly ConfigEntry<float> MidairFirstDistance;
        public readonly ConfigEntry<float> MidairSpacing;
        public readonly ConfigEntry<float> MidairMaxAge;

        public readonly ConfigEntry<string> SongFolder;
        public readonly ConfigEntry<string> LyricsFolder;
        public readonly ConfigEntry<double> PlainLineSeconds;
        public readonly ConfigEntry<bool> StartMediaWatcher;

        public readonly ConfigEntry<bool> ReadMediaDirectly;
        public readonly ConfigEntry<float> MediaPollSeconds;
        public readonly ConfigEntry<bool> RememberTiming;
        public readonly ConfigEntry<bool> LookupOnline;
        public readonly ConfigEntry<string> CacheFolder;
        public readonly ConfigEntry<int> KeepCachedSongs;
        public readonly ConfigEntry<float> LookupTimeout;

        public readonly ConfigEntry<KeyCode> KeyPaint;
        public readonly ConfigEntry<KeyCode> KeyOsd;
        public readonly ConfigEntry<KeyCode> KeyMidair;
        public readonly ConfigEntry<KeyCode> KeyNextFile;
        public readonly ConfigEntry<KeyCode> KeyStartNow;
        public readonly ConfigEntry<KeyCode> KeyEarlier;
        public readonly ConfigEntry<KeyCode> KeyLater;
        public readonly ConfigEntry<KeyCode> KeyForgetOffset;
        public readonly ConfigEntry<KeyCode> KeyPreset;
        public readonly ConfigEntry<KeyCode> KeyStyle;
        public readonly ConfigEntry<KeyCode> KeyFlatView;
        public readonly ConfigEntry<KeyCode> KeyPlayPause;
        public readonly ConfigEntry<KeyCode> KeyTap;
        public readonly ConfigEntry<KeyCode> KeyAlign;
        public readonly ConfigEntry<KeyCode> KeyPanel;
        public readonly ConfigEntry<KeyCode> KeyStatusCard;
        public readonly ConfigEntry<KeyCode> KeyReport;
        public readonly ConfigEntry<KeyCode> KeyProof;
        public readonly ConfigEntry<KeyCode> KeyMenu;
        public readonly ConfigEntry<KeyCode> KeySongPicker;
        public readonly ConfigEntry<KeyCode> KeyPlacementDebug;
        public readonly ConfigEntry<KeyCode> KeySelfTest;
        public readonly ConfigEntry<KeyCode> KeyControlWindow;
        public readonly ConfigEntry<KeyCode> KeyWordsToggle;
        public readonly ConfigEntry<KeyCode> KeyNudgeLeft;
        public readonly ConfigEntry<KeyCode> KeyNudgeRight;
        public readonly ConfigEntry<KeyCode> KeyNudgeTurnLeft;
        public readonly ConfigEntry<KeyCode> KeyNudgeTurnRight;
        public readonly ConfigEntry<KeyCode> KeyNudgeReset;
        public readonly ConfigEntry<string> RememberedSong;
        public readonly ConfigEntry<int> SongPickerScroll;
        public readonly ConfigEntry<string> RecentSongs;
        public readonly ConfigEntry<bool> TapSyncOnStart;
        public readonly ConfigEntry<int> CueWords;
        public readonly ConfigEntry<int> CueChars;
        public readonly ConfigEntry<float> WriteSeconds;
        public readonly ConfigEntry<float> DwellShortest;
        public readonly ConfigEntry<float> DwellLongest;
        public readonly ConfigEntry<float> TapWindow;

        public Color[] PaletteColors;

        // 1.156.31: live per-song look overrides. The config entries above stay the start look;
        // a song with a saved look applies its own palette, emphasis, recent colour and fit box
        // here without changing the saved start settings.
        private string _lookPaletteText;
        private Color[] _lookPaletteColors;
        private bool? _lookEmphasis;
        private bool? _lookRecent;
        private float? _lookFitBox;

        public string ActivePaletteText
        {
            get { return string.IsNullOrEmpty(_lookPaletteText) ? Palette.Value : _lookPaletteText; }
        }

        public Color[] ActivePaletteColors
        {
            get { return _lookPaletteColors != null ? _lookPaletteColors : PaletteColors; }
        }

        public bool ActiveEmphasis
        {
            get { return _lookEmphasis.HasValue ? _lookEmphasis.Value : EmphasisColour.Value; }
        }

        public bool ActiveRecent
        {
            get { return _lookRecent.HasValue ? _lookRecent.Value : MostRecentColour.Value; }
        }

        /// <summary>The chosen emphasis accent colour in force, always safe hex.</summary>
        public string EmphasisColourHexNow
        {
            get
            {
                return PaletteCheck.SafeColour(
                    EmphasisAccentColour != null ? EmphasisAccentColour.Value : null,
                    PaletteCheck.EmphasisGold);
            }
        }

        /// <summary>The chosen most-recent-word colour in force, always safe hex.</summary>
        public string RecentColourHexNow
        {
            get
            {
                return PaletteCheck.SafeColour(
                    MostRecentColourHex != null ? MostRecentColourHex.Value : null,
                    PaletteCheck.MostRecentColour);
            }
        }

        public float ActiveMaxBlockWidth
        {
            get { return _lookFitBox.HasValue ? _lookFitBox.Value : MaxBlockWidth.Value; }
        }

        public void ApplySongLookOverrides(string palette, bool hasEmphasis, bool emphasis,
            bool hasRecent, bool recent, bool hasFitBox, float fitBox)
        {
            _lookPaletteText = string.Empty;
            _lookPaletteColors = null;
            if (!string.IsNullOrEmpty(palette) && PaletteCheck.IsColour(palette.Split(',')[0]))
            {
                _lookPaletteText = palette;
                _lookPaletteColors = ParsePalette(palette);
            }

            _lookEmphasis = hasEmphasis ? (bool?)emphasis : null;
            _lookRecent = hasRecent ? (bool?)recent : null;
            _lookFitBox = hasFitBox ? (float?)fitBox : null;
        }

        public void SetEmphasisOverride(bool value)
        {
            _lookEmphasis = value;
        }

        public void SetRecentOverride(bool value)
        {
            _lookRecent = value;
        }

        public void SetFitBoxOverride(float value)
        {
            _lookFitBox = value;
        }

        public void ClearSongLookOverrides()
        {
            _lookPaletteText = string.Empty;
            _lookPaletteColors = null;
            _lookEmphasis = null;
            _lookRecent = null;
            _lookFitBox = null;
        }

        /// <summary>Every key the mod reads, for the clash check and the report.</summary>
        public List<KeyValuePair<string, ConfigEntry<KeyCode>>> KeyList()
        {
            return new List<KeyValuePair<string, ConfigEntry<KeyCode>>>
            {
                new KeyValuePair<string, ConfigEntry<KeyCode>>("words on the level", KeyPaint),
                new KeyValuePair<string, ConfigEntry<KeyCode>>("on-screen words", KeyOsd),
                new KeyValuePair<string, ConfigEntry<KeyCode>>("gate words", KeyMidair),
                new KeyValuePair<string, ConfigEntry<KeyCode>>("next lyric file (long press or second press: fresh online lookup)", KeyNextFile),
                new KeyValuePair<string, ConfigEntry<KeyCode>>("this song starts now", KeyStartNow),
                new KeyValuePair<string, ConfigEntry<KeyCode>>("words earlier", KeyEarlier),
                new KeyValuePair<string, ConfigEntry<KeyCode>>("words later", KeyLater),
                new KeyValuePair<string, ConfigEntry<KeyCode>>("word style", KeyStyle),
                new KeyValuePair<string, ConfigEntry<KeyCode>>("forget the timing", KeyForgetOffset),
                new KeyValuePair<string, ConfigEntry<KeyCode>>("next preset", KeyPreset),
                new KeyValuePair<string, ConfigEntry<KeyCode>>("test view", KeyFlatView),
                new KeyValuePair<string, ConfigEntry<KeyCode>>("play or pause", KeyPlayPause),
                new KeyValuePair<string, ConfigEntry<KeyCode>>("tap the beat", KeyTap),
                new KeyValuePair<string, ConfigEntry<KeyCode>>("align the first line to now", KeyAlign),
                new KeyValuePair<string, ConfigEntry<KeyCode>>("the diagnostic panel", KeyPanel),
                new KeyValuePair<string, ConfigEntry<KeyCode>>("the status card", KeyStatusCard),
                new KeyValuePair<string, ConfigEntry<KeyCode>>("write the report", KeyReport),
                new KeyValuePair<string, ConfigEntry<KeyCode>>("run the demo proof", KeyProof),
                new KeyValuePair<string, ConfigEntry<KeyCode>>("the settings menu", KeyMenu),
                new KeyValuePair<string, ConfigEntry<KeyCode>>("the song picker", KeySongPicker),
                new KeyValuePair<string, ConfigEntry<KeyCode>>("the placement debug overlay", KeyPlacementDebug),
                new KeyValuePair<string, ConfigEntry<KeyCode>>("the placement self-test screen", KeySelfTest),
                new KeyValuePair<string, ConfigEntry<KeyCode>>("the control window", KeyControlWindow),
                new KeyValuePair<string, ConfigEntry<KeyCode>>("all words off and on for the cost meter", KeyWordsToggle),
                new KeyValuePair<string, ConfigEntry<KeyCode>>("nudge the line left", KeyNudgeLeft),
                new KeyValuePair<string, ConfigEntry<KeyCode>>("nudge the line right", KeyNudgeRight),
                new KeyValuePair<string, ConfigEntry<KeyCode>>("turn the line left", KeyNudgeTurnLeft),
                new KeyValuePair<string, ConfigEntry<KeyCode>>("turn the line right", KeyNudgeTurnRight),
                new KeyValuePair<string, ConfigEntry<KeyCode>>("reset the nudged line (with Ctrl: reset the song spots)", KeyNudgeReset)
            };
        }

        /// <summary>
        /// Older builds used the F row, which the game and the VR mods also use. A saved file
        /// is moved to the number pad once, so nothing has to be edited by hand.
        /// </summary>
        private void MoveKeysOffTheFRow(string keys)
        {
            if (KeysMovedToNumberPad.Value)
            {
                return;
            }

            Move(KeyPaint, KeyCode.F7, KeyCode.Keypad1);
            Move(KeyOsd, KeyCode.F8, KeyCode.Keypad2);
            Move(KeyMidair, KeyCode.F11, KeyCode.Keypad3);
            Move(KeyStyle, KeyCode.F6, KeyCode.Keypad4);
            Move(KeyPreset, KeyCode.F2, KeyCode.Keypad5);
            Move(KeyEarlier, KeyCode.F5, KeyCode.Keypad7);
            Move(KeyLater, KeyCode.F12, KeyCode.Keypad8);
            Move(KeyForgetOffset, KeyCode.F4, KeyCode.Keypad9);
            Move(KeyNextFile, KeyCode.F9, KeyCode.Keypad0);
            Move(KeyStartNow, KeyCode.F10, KeyCode.KeypadPlus);
            Move(KeyFlatView, KeyCode.F3, KeyCode.KeypadMultiply);
            KeysMovedToNumberPad.Value = true;
        }

        /// <summary>
        /// 1.13.0 gave Numpad 0 to the settings menu and Numpad 5 to the panel. A saved file
        /// keeps its old next-file and preset keys, so those two move once, by themselves.
        /// </summary>
        private void MoveKeysForThePanel(string keys)
        {
            if (KeysMovedForPanel.Value)
            {
                return;
            }

            Move(KeyNextFile, KeyCode.Keypad0, KeyCode.Keypad6);
            Move(KeyPreset, KeyCode.Keypad5, KeyCode.KeypadDivide);
            KeysMovedForPanel.Value = true;
        }

        private static void Move(ConfigEntry<KeyCode> entry, KeyCode was, KeyCode now)
        {
            if (entry.Value == was)
            {
                entry.Value = now;
            }
        }

        public Settings(ConfigFile config, string pluginFolder)
        {
            _source = config;
            _pluginFolder = pluginFolder ?? string.Empty;
            var general = "1 - General";
            SettingsVersion = config.Bind(general, SettingsFileGuard.VersionKey,
                SettingsFileGuard.CurrentVersion,
                "Set by the mod. An older file keeps its known values and gets the new defaults; a corrupt file is copied to a backup.");
            Quality = config.Bind(general, "Quality (Low, Normal or High)", "Normal",
                "Cost preset. Low keeps 8 pieces with 2 glow layers and a slower 0.20 s per letter; " +
                "Normal keeps 14 pieces and 4 layers at 0.12 s; High keeps 20 pieces, 8 layers " +
                "at 0.08 s. It sets the pieces, the glow layers, the halo strength and the write " +
                "speed together. The corner panel shows which one is active.");
            StartPreset = config.Bind(general, "Start preset (Small, Medium, Large or Off)", "Medium",
                "Small, Medium or Large sets word size, search distance and how many surfaces carry " +
                "words. Medium is the shipped default. Use Off to keep your own numbers below.");
            PaintOnStart = config.Bind(general, "Paint on surfaces at start", true,
                "Start with words painted on the level as soon as the game loads. On, so the " +
                "words show with no key press. Set false to start with no paint.");
            UseHarmonyHooks = config.Bind(general, "Use Harmony camera hooks (advanced)", false,
                "Off by default: the mod polls Camera.main in Update and reads the song on the " +
                "media worker thread, with no Harmony patches. Set true to let the load-time hook " +
                "self-check turn Harmony patches on, only when every hook target reports PASS. " +
                "If one target is NOT FOUND or a patch throws, all patches are removed and polling stays active.");
            MusicOnStart = config.Bind(general, "Play the song in the Music folder at start", false,
                "Off by default: the mod waits for Numpad - or the settings menu (Numpad 0) to play the " +
                "song in the Music folder. On: the first song file in the Music folder starts when the " +
                "game loads, and its lyric file with the same name is used. Put one song file " +
                "(.ogg, .wav or .mp3) in the Song folder and its lyric file in the Lyrics folder " +
                "(or beside the song). The words follow that audio exactly.");
            OsdOnStart = config.Bind(general, "On-screen lyrics at start", false,
                "Start with the current lyric line on screen in front of you. Off by default; " +
                "Numpad 2 toggles it during a flight and the choice is saved.");
            // A dense scan: the grid is 24 by 14, so one pass of the whole view costs 336 rays.
            // 600 a second looks again about twice a second, which finds a corner or a curve
            // while he flies at it. Lower it if the frame time falls on a slow machine.
            RaysPerSecond = config.Bind(general, "Rays per second", 600f,
                "Surface search cost. 600 looks over the whole view about twice a second; 120 is " +
                "cheaper but finds fewer places. Keep it between 100 and 4000. Values under 100 " +
                "are raised to 600 so the dense scan still finds walls.");
            if (RaysPerSecond.Value < 100f)
            {
                // The old search used 30 a second for a fan of 15 points. The grid needs more,
                // so any saved value under 100 is raised to the dense scan of 600 on load.
                RaysPerSecond.Value = 600f;
            }

            CurveFlatness = config.Bind(general, "Curve flatness (m)", 0.05f,
                "How far a surface may fall away from flat and still carry words. 0.05 m keeps " +
                "the piece on a quarterpipe or a rounded planter; 0.02 m is stricter (smaller " +
                "pieces on curves), 0.12 m is looser.");
            MaxActiveSurfaces = config.Bind(general, "Max surfaces with words", 14,
                "Pieces of words that can be up at the same time. 14 is the reference number; " +
                "the oldest goes when the next one needs room. Keep it between 1 and 24.");
            MaxVisibleWords = config.Bind(general, "Visible words", 12,
                "Most wall words that may be fully visible at once. The current lyric line may " +
                "set a lower cap: a three-word line keeps three words. The oldest word fades " +
                "when the next one needs room. Keep it between 1 and 24.");
            ProfileFrames = config.Bind(general, "Profile frames", false,
                "Off by default. While a wall word is visible, records frame time in ms, " +
                "visible words, triangles and draw calls. Press F7 to write the min, average " +
                "and worst frame to liftofflyrics-report.txt. When off it costs one bool check.");
            DiagnosticLog = config.Bind(general, "Diagnostic log", false,
                "Off by default. Adds detail to logs\\LiftoffLyrics.log so a bug can be found " +
                "without a rebuild. It turns itself off after " + LogPolicy.DiagnosticSeconds +
                " seconds. Use the F2 debug switch or set true in this file before starting; " +
                "normal play logs only the start line and errors.");
            MaxPaintPerScan = config.Bind(general, "New surfaces per scan", 2f,
                "How many new surfaces one scan may paint. 1 is calm, 2 fills the view faster.");
            PlacementDebugOnStart = config.Bind(general, "Placement debug overlay at start", false,
                "Off by default. When on, the F9 placement overlay starts visible. F9 toggles it. " +
                "It shows the word nearest the view: spot score, runner-up score, clear share and height, " +
                "and the predictive model's choice.");
            PredictivePlacementOn = config.Bind(general, "Predictive placement", true,
                "On by default. Records the flight every half second and counts visits, moves and good " +
                "line spots in 2 m map cells for each of 8 facings. When a line is due and enough past " +
                "visits match the current move, the stored spot is validated and used first. A low " +
                "confidence or a refused spot uses the normal per-letter placement. Off stops all " +
                "recording and prediction.");
            PredictionConfidence = config.Bind(general, "Prediction confidence", 0.60f,
                "The share of past visits at the same cell and facing that must match the current move " +
                "before a predicted spot is used. 0.60 means 60 percent, with at least 3 visits. " +
                "Range 0.50 to 0.95.");
            GhostLineOn = config.Bind(general, "Ghost line", false,
                "Off by default. When on, draws a faint outline of the predicted line where the model " +
                "expects it, before the real line appears. It never counts as a placement; a real word " +
                "never overlaps the outline, and it disappears when the real line appears. When off " +
                "it costs one bool check.");

            var paint = "2 - Placement";
            WordHeight = config.Bind(paint, "Word height (m)", 0.35f,
                "The size of the letters: 0.35 m is the reference size, the Medium preset. Letters " +
                "grow with the distance, as the skate mod does: a fiftieth of the distance, held " +
                "between 0.40 m and 1.80 m, times this setting. 0.20 m gives smaller words, 0.60 m " +
                "bigger ones.");
            HudDocking = config.Bind(paint, "HUD docking", true,
                "On by default. Words that leave the view or are hidden dock to the left HUD. " +
                "Off keeps new words in the world. Existing HUD words stay until the line ends.");
            HudOcclusionDocking = config.Bind(paint, "Occlusion HUD docking (over 35% hidden)", true,
                "On by default. When more than 35% of a word is hidden by world geometry in front " +
                "of it, the word docks to the HUD with no HUD gaps. Off keeps it in the world unless " +
                "it leaves the view.");
            SurfaceFacesPlayer = config.Bind(paint, "Surface text faces the player", false,
                "Legacy setting kept for old configs. It has no effect: apart from floor and " +
                "ceiling words, world words always turn to face you.");
            TextMode = config.Bind(paint, "Text mode (Normal or Tricks)", "Normal",
                "Normal keeps words following you and docking to the HUD. Tricks: every word " +
                "stands in the air far ahead with collision, stays fixed in the world, never " +
                "docks to the HUD, and disappears after 10 s. A word fades away and loses its " +
                "collision when the drone gets within 4 m, so you can fly tricks through it. " +
                "The companion app has this switch.");
            // A bad Text mode value is put back and reported by SettingsCheck at start.
            MaxRowsPerSurface = config.Bind(paint, "Rows per surface", 3,
                "Most rows of words on one surface.");
            LineSpacing = config.Bind(paint, "Row spacing", 1.15f,
                "Space between rows, as a multiple of the word height.");
            SurfaceMargin = config.Bind(paint, "Surface margin (m)", 0.25f,
                "Keep the words this far from the edge of the surface.");
            MaxBlockWidth = config.Bind(paint, "Max block width (m)", 2.8f,
                "A block never gets wider than this, however big the wall is.");
            MinBlockWidth = config.Bind(paint, "Min block width (m)", 0.55f,
                "Surfaces narrower than this get one short word instead of nothing.");
            MinDistance = config.Bind(paint, "Min distance (m)", 1f,
                "Do not paint a word closer than this from you. Kept between 1 and 15 m; " +
                "1 m is the shipped default.");
            MaxDistance = config.Bind(paint, "Max distance (m)", 200f,
                "Do not paint a word further than this from you. Kept between 1 and 350 m; " +
                "200 m is the shipped default, and far words grow with distance to keep their screen size.");
            LineAreaRadius = config.Bind(paint, "Line area radius (m)", 4f,
                "Every word of one line stays within this distance of the first word of that " +
                "line, so your eyes stay in one place. Kept between 1 and 15 m; 4 m is the " +
                "shipped default.");
            LineAhead = config.Bind(paint, "Next line ahead (m)", 6f,
                "How far ahead of the drone a new line of words is aimed, in metres. One line, one " +
                "place: at 15 m/s this reads as one line every 0.40 s. The size presets set it.");
            LineGap = config.Bind(paint, "Gap between lines (m)", 4f,
                "The least a new line goes past the last one, so two lines never fight for one " +
                "wall. The size presets set it.");
            ViewAngleDegrees = config.Bind(paint, "View fan (degrees)", 90f,
                "Spread of the surface search across the view. 90 covers the sides too.");
            LookaheadLines = config.Bind(paint, "Lookahead lines", 2,
                "How many lyric lines can be painted ahead of the song.");

            var timing = "3 - Timing";
            CueWords = config.Bind(timing, "Words per cue", 3,
                "A line arrives in cues of a few words. 3 is the shipped default; 1 is one word at " +
                "a time, 6 is a whole short line at once. Kept between 1 and 6.");
            CueChars = config.Bind(timing, "Characters per cue", 15,
                "A cue stops at this many characters, spaces counted. Kept between 6 and 40.");
            WriteSeconds = config.Bind(timing, "Letter write time (s)", 0.12f,
                "The whole dim base paints in over this many seconds, instead of " +
                "appearing whole. 0.12 s is the reference mod's speed. Kept between 0.01 and 1 s.");
            DwellShortest = config.Bind(timing, "Shortest time a piece stays (s)", 1.2f,
                "When the wall is full or pieces arrive fast, a piece may go after this long. " +
                "This is the early-removal window, not the nominal life. Kept between 0.3 and 3 s.");
            DwellLongest = config.Bind(timing, "Longest time a piece stays (s)", 8.0f,
                "From its cue time a piece lives this long, as the reference's linger does. " +
                "Kept between 1 and 8 s; 8 s is the reference default. It does not follow the " +
                "song's pace. Never under the shortest time.");
            TapWindow = config.Bind(timing, "Tap window (s)", 0.9f,
                "A tap counts when it lands within this many seconds of a cue start. Kept between " +
                "0.2 and 3 s.");
            PaintHoldSeconds = config.Bind(timing, "Keep words after the line ends (s)", 2.5f,
                "Words stay on the wall this long after the line stops, then fade.");
            FadeSeconds = config.Bind(timing, "Fade out (s)", 1.2f,
                "Fade time after the hold. 1.2 s is the reference mod's fade; it reads as the words " +
                "thinning into the wall, not switching off.");
            FadeInSeconds = config.Bind(timing, "Fade in (s)", 0.25f,
                "Fade in when words appear. 0.25 s is the shipped default; kept between 0.10 " +
                "and 0.60 s so a word never snaps in or crawls in.");
            LineCatchUpSeconds = config.Bind(timing, "Line catch up (s)", 1.5f,
                "If the oldest waiting line is more than this many seconds behind its cue, drop " +
                "it and move to the next waiting line. The line currently due is never dropped. " +
                "Kept between 0.5 and 3.0 s; 1.5 s is the default.");
            HighlightDim = config.Bind(timing, "Dim unsung words (0 to 0.75)", 0.45f,
                "A word that is up but not sung yet is dim; it lights over 0.08 s as the song " +
                "reaches it. 0.45 leaves 55% of the paint, 75% of the glass and 55% of the halo; " +
                "the dot grid keeps 68%. The top is 0.75, so the paint never drops below 25% and " +
                "stays readable.");
            BrightCurrentWord = config.Bind(timing, "Bright current word", true,
                "On by default. The word being sung is a little brighter than the rest of the " +
                "line, so it is easy to follow. The rest of the line stays even. Turn it off to " +
                "keep the whole line even.");

            var style = "4 - Look";
            StartStyle = config.Bind(style, "Word style (Neon, Channel, LED, Block or Metal)", "LED",
                "Word style. LED is a flat panel of small lit dots; Neon is round glass tubes; " +
                "Channel is deep channel letters; Block is flat block letters; Metal is deep " +
                "industrial metal 3D letters with heavy steel sides. Off shows no words. Each " +
                "style uses the outline font; put your own .ttf in the Fonts folder beside the " +
                "plugin or set Outline font file.");
            // A bad Word style value is put back and reported by SettingsCheck at start.
            SignStyleName = config.Bind(style, "Sign style (Neon, Rooftop, Industrial, Marquee or Bracket)",
                "Neon",
                "Physical sign style for the words. Neon is the current look and the default. Rooftop is " +
                "a steel scaffold sign with lattice braces, feet and bolted letter boards. Industrial is " +
                "deep channel letters with a steel trim lip, dark acrylic back and a neon tube inside. " +
                "Marquee is a painted metal can with chipped paint, border bulbs and bulb letters. " +
                "Bracket is thick round neon tubes on a steel wall bracket with clips and a transformer. " +
                "Painted is one thick extruded metal letter with weathered blue paint, a raised painted rim and an inset white plastic face. " +
                "A bad value falls back to Neon. F6 word styles still work on top; Off shows no words.");
            SignStyleName.Value = SignStyles.Name(SignStyles.ParseOrDefault(SignStyleName.Value));
            NeonTubeRatio = config.Bind(style, "Neon tube radius (fraction of word height)", 0.030f,
                "Radius of one glass tube, as a fraction of the capital letter height. 0.030 gives " +
                "a 10 mm radius on 0.35 m letters. It follows the size preset, so words stay " +
                "readable at the same distance.");
            NeonTubeThickness = config.Bind(style, "Neon tube thickness (fraction of word height)", 0.032f,
                "Thickness of the new neon round tube as a fraction of the letter height. 0.032 gives " +
                "about 11 mm on 0.35 m letters. Kept between 0.012 and 0.060. The same size is used " +
                "on every letter of a word.");
            NeonGlowStrength = config.Bind(style, "Neon glow strength", 1.0f,
                "Screen-space glow on the sign, from 0 (off) to 2. 1.0 is the shipped default. The " +
                "glow grows a little when you get closer (1.30x at 1 m, 1.00x at 10 m, 0.85x at 15 m " +
                "at strength 1.0).");
            NeonPlate = config.Bind(style, "Neon backing plate", true,
                "Thin dark backing plate and small standoffs behind every neon sign, at the surface " +
                "angle. On curved walls the plate bends with the letters.");
            NeonShadow = config.Bind(style, "Neon shadow and wall spill", true,
                "Soft shadow of the plate and tubes on the wall, plus the faint glow spill around the " +
                "sign. Off keeps the wall clean.");
            NeonLookQualityName = config.Bind(style, "Neon look quality (Low, Normal or High)", "Normal",
                "Geometry cost for the neon look. " + NeonLookProfiles.AllDescriptions() + ".");
            NeonGlyphFile = config.Bind(style, "Neon stroke table", "NeonGlyphs.txt",
                "File with the tube shapes of each letter, next to the plugin. Add your own shapes " +
                "there; no rebuild is needed.");
            Palette = config.Bind(style, "Line colours", "ff8a3d,7ee787,79c0ff,ff7b72,f2cc60,e6a0ff",
                "Colours used piece by piece, as hex, comma separated. Each new word group takes the next colour.");
            EmphasisColour = config.Bind(style, "Emphasis colour", true,
                "On by default. Emphasis words use gold " + PaletteCheck.EmphasisGold +
                " or warm white " + PaletteCheck.EmphasisWarmWhite + ", a brighter tube and one smooth " +
                "swell. Strong words may also use taller letters chosen before placement. Off makes " +
                "emphasis words look the same as every other word. A bad value uses the default, on.");
            MostRecentColour = config.Bind(style, "Most recent word colour", false,
                "Off by default. Every word keeps its normal colour except the single most recent word, " +
                "which uses " + PaletteCheck.MostRecentColour + " until the next word lands. No movement " +
                "and no extra glow. A bad value uses the default, off.");
            EmphasisAccentColour = config.Bind(style, "Emphasis accent colour (hex)",
                PaletteCheck.EmphasisGold,
                "Chosen emphasis accent colour as six hex digits, default gold " + PaletteCheck.EmphasisGold +
                ". Warm white " + PaletteCheck.EmphasisWarmWhite + " stays for the softer accent words. " +
                "A bad value uses the default, " + PaletteCheck.EmphasisGold + ".");
            MostRecentColourHex = config.Bind(style, "Most recent word colour (hex)",
                PaletteCheck.MostRecentColour,
                "Chosen most recent word colour as six hex digits, default warm white " +
                PaletteCheck.MostRecentColour + ". A bad value uses the default, " +
                PaletteCheck.MostRecentColour + ".");
            EmphasisAccentColour.Value = PaletteCheck.SafeColour(EmphasisAccentColour.Value,
                PaletteCheck.EmphasisGold);
            MostRecentColourHex.Value = PaletteCheck.SafeColour(MostRecentColourHex.Value,
                PaletteCheck.MostRecentColour);
            AiEmphasis = config.Bind(style, "AI emphasis (uses Groq)", false,
                "Off by default. On: the companion app can make AI emphasis marks for the current song " +
                "with Groq and save the .emph.json and .emph.txt next to the lyrics. The plugin never " +
                "calls the network; it only reads those files. A bad value uses the default, off.");
            AiEmphasisAuto = config.Bind(style, "AI emphasis automatic", false,
                "Off by default. On with AI emphasis (uses Groq): the companion app adds AI marks for " +
                "each new song by itself, with no button press. The plugin refreshes the current song " +
                "when its lyric, emphasis or audio file changes. A missing key, network error or " +
                "bad answer leaves the song on rule-based emphasis with one plain log line. " +
                "A bad value uses the default, off.");
            RememberSpots = config.Bind(style, "Remember lyric spots", false,
                "Off by default. On: remembers the spot each lyric line used in LineSpots.txt next to " +
                "Songs.txt and reuses it the next time the same song plays on the same map, after a " +
                "fresh safety check. Off: the cache file is never read or written. A bad value uses the default, off.");
            NextLinePreview = config.Bind(style, "Next line preview", false,
                "Off by default. On: in the last 1.5 s before the next lyric line starts, shows the first " +
                "few words very faintly at the safe planned spot, with no glow, effects or shadow. It " +
                "disappears the moment the real line starts and never overlaps live words. Off: no " +
                "preview draw and no extra work. A bad value uses the default, off.");
            RememberSongLook = config.Bind(style, "Remember song look", false,
                "Off by default. On: remembers the preset, max search distance and word height (sign " +
                "scale) you set by hand for each song in SongLooks.txt next to Songs.txt and restores " +
                "them when that song plays, unless AI emphasis or an active preset takes over. Only " +
                "hand-set values are saved. Off: the file is never read or written. A bad value uses the default, off.");
            NudgeLine = config.Bind(style, "Nudge the current line", false,
                "Off by default. On: the nudge keys (default [ and ] slide, ; and ' turn, Backspace resets " +
                "this line; Ctrl with Backspace resets the song spots) and the companion app buttons move " +
                "the showing line by one small step along its surface or turn it a few degrees. The moved " +
                "spot is checked by the normal rules, then saved to LineSpots.txt for the next play, " +
                "with the same background write as spot memory. A blocked spot falls back to fresh " +
                "placement. Off: the keys do nothing and cost nothing. A bad value uses the default, off.");
            KeepCentreClear = config.Bind(style, "Keep the middle of the view clear", false,
                "Off by default. On: a fresh line spot that would cover the middle of the view is moved " +
                "to the nearest safe spot clearly to one side or above, within the normal distance and " +
                "size limits. If no clear spot exists, the normal spot is kept. Saved spots and spots " +
                "nudged by hand are never moved. A bad value uses the default, off.");
            QuietWhilePaused = config.Bind(style, "Quiet while paused or in a menu", false,
                "Off by default. On: while the game is paused or a menu is open, the lyrics stop " +
                "drawing and all lyric work stops; no lines, no preview, no card. On resume the " +
                "current line returns at its spot with no skipped-time replay and no jump ahead. " +
                "Off: the same behaviour as before, including lines staying up while paused.");
            HoldFinishedLines = config.Bind(style, "Hold finished lines a little longer", false,
                "Off by default. On: after a line's last word is due, the finished line stays on " +
                "screen for 1.5 more seconds, then fades normally. The next line still wins: if it " +
                "starts during the hold, the old line goes. Word timing and the song clock do not " +
                "change. Off: the exact timing of 1.161.15.");
            RealBloom = config.Bind(style, "Real bloom (HDR emissive)", true,
                "On by default. When the game has a confirmed bloom pass on an HDR camera, the neon " +
                "signs write HDR emission above white and the painted halo layers are not drawn, so " +
                "the glow comes from the game's own bloom. If no real bloom is confirmed, the old " +
                "painted halo stays and the look is unchanged. Off: exact old look.");
            UseGameNeonMaterial = config.Bind(style, "Use game neon material", false,
                "Off by default. On: uses a usable neon sign material found in the running game " +
                "(name, shader, emission colour and intensity) on the lyric signs, cloned for the " +
                "mod with HDR emission. If the game has no usable neon material, our own material " +
                "is kept and the report says why.");
            SteepTightWalls = config.Bind(style, "Steep wall words in tight areas", false,
                "Off by default. On: when three short probes find a tight area (close walls on both " +
                "sides, a narrow gap or a low ceiling such as a hallway), words may sit on walls at a " +
                "steep angle to the view direction as long as they stay upright, flat on the wall, " +
                "near the player and readable (not squashed by foreshortening). Off, or in an open " +
                "area, placement is exactly as before. The probes run only when a placement is chosen, " +
                "never per frame.");
            OutlineWidth = config.Bind(style, "Outline width", 0.18f,
                "Dark outline around the letters, as a fraction of the glyph. 0 turns it off. " +
                "0.18 gives the painted look; 0.10 is thin, 0.30 is heavy.");
            SceneLightTint = config.Bind(style, "Scene light tint", 0.45f,
                "How much the scene light colours the words. 0 = flat colour, 1 = fully lit.");
            LetterGlow = config.Bind(style, "Letter glow (TextMeshPro)", true,
                "Use the TextMeshPro font material's glow, driven by Lyrical's glow numbers, when " +
                "the game's shader has _GlowColor, _GlowOuter and _GlowPower. The glow follows the " +
                "letter shape. If the shader lacks them, the report says so and Neon keeps its ring.");
            GradientTopDown = config.Bind(style, "Top-to-bottom letter gradient", false,
                "OFF by default. Bright at the top of each letter and darker at the bottom, drawn " +
                "with vertex colours. It applies to painted text, not the Neon mesh.");
            LetterColourOffset = config.Bind(style, "Per-letter colour offset", false,
                "OFF by default. Each letter turns a little further round the colour wheel, so a " +
                "phrase runs through colours. It applies to painted text.");
            ColourCycle = config.Bind(style, "Slow colour cycle", false,
                "OFF by default. The letter colours turn slowly through the wheel. The step matches " +
                "the reference's flowing colour: one turn in 12.5 s. It applies to painted text.");
            UseCustomShader = config.Bind(style, "Custom TMP shader", false,
                "OFF by default: TextMeshPro plus the built-in eight-layer halo gives the full " +
                "look, so no Unity build and no bundle are needed. On: if " +
                "LiftoffLyricsShaders.bundle exists beside the DLL, the mod uses its " +
                "Liftoff Lyrics/TMP SDF Custom shader for painted, OSD and gate text. " +
                "If the bundle or shader is missing, the built-in path stays and the report " +
                "and panel say so.");
            ShaderGradientStops = config.Bind(style, "Custom shader gradient stops",
                CustomShaderDefaults.Stops,
                "2, 3 or 4 stops. 4 is the reference maximum (wshader.lua:509-512, clamped 1..4) " +
                "and uses all four colours below. Only used when Custom TMP shader is on.");
            ShaderGradientColours = config.Bind(style, "Custom shader gradient colours",
                CustomShaderDefaults.Colours,
                "Four hex colours, comma separated, from the Jade preset: line colour 55cfa6, " +
                "grad_colour a9f66c, grad_mid1 72f6a4, grad_mid2 ffd23a (screen.lua:62). " +
                "The first N colours are used for N stops. Only used when Custom TMP shader is on.");
            ShaderScrollSpeed = config.Bind(style, "Custom shader scroll speed",
                CustomShaderDefaults.ScrollSpeed,
                "How fast the gradient scrolls, as the reference's 0.08 RGB flow factor " +
                "(shaders/lyrics.hlsl:162). 0.08 is one turn in 12.5 s; 0 freezes it. " +
                "Only used when Custom TMP shader is on.");
            ShaderGlowPower = config.Bind(style, "Custom shader glow power",
                CustomShaderDefaults.GlowPower,
                "The reference's glow falloff: p = 1.3 + (falloff - 1) * 0.35, so the 10 preset " +
                "gives 4.45 (lyrics.hlsl:1162-1163; wshader.lua:517-518). Lower is a wider glow. " +
                "Only used when Custom TMP shader is on.");
            ShaderBevelDepth = config.Bind(style, "Custom shader bevel depth",
                CustomShaderDefaults.BevelDepth,
                "Bevel depth as a share of the letter height. The Jade preset's depth is 10 " +
                "(screen.lua:62), so 0.10. 0 turns the bevel off. Only used when Custom TMP " +
                "shader is on.");

            var text = "5 - Text";
            UseGameFont = config.Bind(text, "Use the game font", true,
                "Use the game's own TextMeshPro font when it has one. Else the Windows font below.");
            FontName = config.Bind(text, "Windows font name", "Arial Black",
                "Font used when the game font is missing or not usable. A bold, wide face " +
                "(Arial Black, Segoe UI Black) looks closest to the painted words in the video.");
            FontFile = config.Bind(text, "Outline font file", "",
                "Your own font file for every word style (.ttf). Empty: the first .ttf in the " +
                "Fonts folder beside the plugin, else ArchivoBlack-Regular.ttf. A file name without " +
                "a path is looked up beside the plugin and in Fonts.");
            OsdHeight = config.Bind(text, "On-screen text height (m at 0.5 m)", 0.022f,
                "Height of the on-screen lyrics.");
            OsdDistance = config.Bind(text, "On-screen distance (m)", 0.5f,
                "How far in front of the eye the overlay sits.");
            OsdOffsetY = config.Bind(text, "On-screen height offset (m)", -0.13f,
                "Negative moves the overlay down, out of the middle of the view.");

            var midair = "6 - Midair gates";
            MidairOnStart = config.Bind(midair, "Midair gates at start", false,
                "Start with the words standing in the air as gates to fly through.");
            MaxMidairPanels = config.Bind(midair, "Max gates at once", 4,
                "Keep it between 1 and 6. Older gates are retired when the limit is reached.");
            MidairWordHeight = config.Bind(midair, "Word height (m)", 0.55f,
                "Big words, so they are readable at flying speed. 0.55 m at 9 m reads well.");
            MidairColumnWidth = config.Bind(midair, "Column width (m)", 3.6f,
                "Width of each of the two word columns on a gate. Room for about two words per row.");
            MidairGapWidth = config.Bind(midair, "Centre gap (m)", 2.2f,
                "Clear hole in the middle of a gate. 0.9 m is the minimum. Fly through this.");
            MidairRows = config.Bind(midair, "Rows per column", 2, "Most rows of words on each side.");
            MidairFirstDistance = config.Bind(midair, "First gate distance (m)", 9f,
                "How far ahead the nearest gate is placed.");
            MidairSpacing = config.Bind(midair, "Gate spacing (m)", 13f,
                "Distance between gates along your flight direction. Minimum 5 m.");
            MidairMaxAge = config.Bind(midair, "Gate lifetime (s)", 25f,
                "A gate fades out after this long, even if you never fly through it.");

            var files = "7 - Lyrics";
            SongFolder = config.Bind(files, "Song folder", FolderRules.DefaultSongFolder,
                "Folder with song files (.ogg, .wav, .mp3) and playlists, relative to the plugin folder " +
                "or a full path. To keep songs and lyrics in one folder, set this to the same folder " +
                "as Lyrics folder.");
            LyricsFolder = config.Bind(files, "Lyrics folder", FolderRules.DefaultLyricsFolder,
                "Folder with .lrc/.srt/.vtt/.txt files and the online lookup cache, relative to the " +
                "plugin folder or a full path. Lyrics beside the song files are found too. To keep " +
                "songs and lyrics in one folder, set this to the same folder as Song folder.");
            PlainLineSeconds = config.Bind(files, "Seconds per line for plain .txt", 3.4,
                "Used only for .txt files that have no time stamps.");
            StartMediaWatcher = config.Bind(files, "Start the media watcher script", true,
                "Starts MediaWatcher.ps1 next to the DLL. It reads the same Windows media session " +
                "and writes nowplaying.txt with the playback position. Its fresh position is " +
                "preferred for YouTube and other browsers when the direct read has none. If the " +
                "session gives no title, the browser or player window title is read instead.");
            ReadMediaDirectly = config.Bind(files, "Read the Windows media session directly", true,
                "Read the Windows media session (title, artist, album, playback status, position " +
                "if reported, source app) from C# with no PowerShell. If it fails, " +
                "MediaWatcher.ps1 is used instead and the log says which route ran.");
            MediaPollSeconds = config.Bind(files, "Media poll (s)", 0.5f,
                "How often the media session is read, at most twice a second. 0.5 s is smooth " +
                "and cheap. The frame clock smooths the position between polls.");
            RememberTiming = config.Bind(files, "Remember timing per song", true,
                "Keep your per-song timing offset (Numpad 7/8, Align first line to now, or the " +
                "Timing buttons in the F2 control window) in LyricOffsets.txt next to the plugin. " +
                "Default 0.0 s.");

            var online = "8 - Online lyrics";
            LookupOnline = config.Bind(online, "Look up lyrics online", true,
                "When a song has no lyric file, ask LRCLIB, lrcmux and lyrics.ovh for the words. " +
                "Free, no account, no key. Only the cleaned title and artist are sent. On by " +
                "default; off stops all " +
                "online lookups. The answer is cached in the lyrics folder, so the next play needs " +
                "no network.");
            // The config name stays "Cache folder" so an older config is read. The default
            // is the lyrics folder, as Artist - Song.lrc, so a cached song is a normal file.
            CacheFolder = config.Bind(online, "Cache folder", LyricCache.FolderName,
                "Folder for lookup results, relative to the plugin folder or a full path. The default " +
                "is the Lyrics folder; each result is Artist - Song.lrc. A miss is kept for one day.");
            KeepCachedSongs = config.Bind(online, "Keep cached songs", 200,
                "Oldest lookup cache files are deleted past this many files when the cache folder " +
                "is separate. 0 keeps everything.");
            LookupTimeout = config.Bind(online, "Lookup timeout (s)", 5f,
                "How long one lookup may take, up to 5 s. It runs in the background, so it never " +
                "blocks the game. A slower reply is reported as a timeout.");

            var keys = "9 - Keys";
            KeysMovedToNumberPad = config.Bind(keys, "Keys moved to the number pad", false,
                "Set by the mod once. It moves a saved F-row key to the number pad.");
            KeysMovedForPanel = config.Bind(keys, "Keys moved for the panel", false,
                "Set by the mod once. It moves next file and next size off Numpad 0 and Numpad 5.");
            // The number pad, because the F row belongs to the game and to the VR mods.
            KeyPaint = config.Bind(keys, "Toggle surface paint", KeyCode.Keypad1,
                "Default Numpad 1. Words on the level.");
            KeyOsd = config.Bind(keys, "Toggle on-screen lyrics", KeyCode.Keypad2,
                "Default Numpad 2. Shows or hides the current lyric line on screen, clear of the HUD.");
            KeyMidair = config.Bind(keys, "Toggle midair gates", KeyCode.Keypad3,
                "Default Numpad 3. Words between the gates.");
            KeyNextFile = config.Bind(keys, "Next lyric file", KeyCode.Keypad6,
                "Default Numpad 6. A short press cycles lyric sets or files; a long press or a " +
                "second press fetches fresh lyrics online for the current song.");
            KeyStartNow = config.Bind(keys, "This song starts now", KeyCode.KeypadPlus,
                "Default Numpad +.");
            KeyEarlier = config.Bind(keys, "Words 100 ms earlier", KeyCode.Keypad7,
                "Default Numpad 7.");
            KeyLater = config.Bind(keys, "Words 100 ms later", KeyCode.Keypad8,
                "Default Numpad 8.");
            // 1.153.0: 1.141.0 and older saved a custom word-style key under
            // "Word style (LED only)". Carry that binding to the renamed key.
            var styleKeyDefault = KeyCode.Keypad4;
            var savedLegacyStyleKey = SettingsUpgrade.ReadLegacyStyleKey(config.ConfigFilePath);
            if (!string.IsNullOrEmpty(savedLegacyStyleKey))
            {
                KeyCode parsedStyleKey;
                if (Enum.TryParse(savedLegacyStyleKey, true, out parsedStyleKey) &&
                    Enum.IsDefined(typeof(KeyCode), parsedStyleKey))
                {
                    styleKeyDefault = parsedStyleKey;
                }
            }

            KeyStyle = config.Bind(keys, "Word style", styleKeyDefault,
                "Default Numpad 4. Steps through the word styles. Shift with it steps the colour.");
            KeyForgetOffset = config.Bind(keys, "Forget the timing for this song", KeyCode.Keypad9,
                "Default Numpad 9.");
            KeyPreset = config.Bind(keys, "Next preset", KeyCode.KeypadDivide,
                "Default Numpad /. Small, Medium, Large. The settings menu changes it too.");
            KeyPlayPause = config.Bind(keys, "Play or pause the local song", KeyCode.KeypadMinus,
                "Default Numpad -. With no song file in Music, Numpad - starts the current song " +
                "from 0:00 (manual route). With a file there, it plays or pauses that file. " +
                "Next song in that folder: the next lyric file key.");
            KeyFlatView = config.Bind(keys, "Flat-screen test view", KeyCode.KeypadMultiply,
                "Default Numpad *. Walls, then gates, then off. For the monitor only; it switches off in VR.");

            MoveKeysOffTheFRow(keys);
            KeyPanel = config.Bind(keys, "The diagnostic panel", KeyCode.Keypad5,
                "Default Numpad 5. The corner panel: version, loop, text route, Source line " +
                "(player, route, position live or own clock), song, " +
                "lyric lines, the cue and every FAIL line in red. It fades after ten seconds when " +
                "nothing is wrong, and stays while something is.");
            KeyStatusCard = config.Bind(keys, "The status card", KeyCode.BackQuote,
                "Default ~ (the backquote key, left of 1). Shows a small card in the bottom-right corner for a few seconds with the mod version and the new switches that are on. Press it again to hide it. Nothing is drawn unless pressed.");
            KeyReport = config.Bind(keys, "Write the first run report", KeyCode.F7,
                "Default F7. Numpad Enter always works too. Writes " +
                "liftofflyrics-report.txt and liftofflyrics-state.json in the game root, and " +
                "keeps the previous report as liftofflyrics-report.txt.old. Run Collect.bat after " +
                "a first test and send send-me.zip.");
            KeyProof = config.Bind(keys, "Run the 12 second demo proof", KeyCode.KeypadPeriod,
                "Default Numpad . (period). Stops the current song line, plays the built-in 12 second " +
                "demo with whichever draw path passed the self-test, and writes liftofflyrics-proof.txt " +
                "with nine PASS or FAIL check lines and one plain final PASS or FAIL line. No music and no internet are needed.");
            KeyWordsToggle = config.Bind(keys, "All words off and on (cost meter)", KeyCode.KeypadEquals,
                "Default Numpad =. Turns every word off, then back on, while the cost meter keeps " +
                "counting, so one flight gives both numbers in liftofflyrics-report.txt.");
            KeyNudgeLeft = config.Bind(keys, "Nudge the line left", KeyCode.LeftBracket,
                "Default [. Only works when Nudge the current line is on. Slides the showing line 0.10 m left along its surface.");
            KeyNudgeRight = config.Bind(keys, "Nudge the line right", KeyCode.RightBracket,
                "Default ]. Only works when Nudge the current line is on. Slides the showing line 0.10 m right along its surface.");
            KeyNudgeTurnLeft = config.Bind(keys, "Turn the line left", KeyCode.Semicolon,
                "Default ;. Only works when Nudge the current line is on. Turns the showing line 5 degrees left on its surface.");
            KeyNudgeTurnRight = config.Bind(keys, "Turn the line right", KeyCode.Quote,
                "Default '. Only works when Nudge the current line is on. Turns the showing line 5 degrees right on its surface.");
            KeyNudgeReset = config.Bind(keys, "Reset the nudged line", KeyCode.Backspace,
                "Default Backspace. Only works when Nudge the current line is on. Puts the current line back to fresh placement; Ctrl with it clears every saved spot for this song.");
            KeyMenu = config.Bind(keys, "The settings menu", KeyCode.Keypad0,
                "Default Numpad 0. Each setting with a key, saved when the menu closes.");
            KeySongPicker = config.Bind(keys, "The song picker", KeyCode.F8,
                "Default F8. Opens the song list with title, artist and length. Type to search, " +
                "Up/Down or the stick scrolls, Enter plays, Tab sorts by title, artist or length, " +
                "Backspace deletes and Esc closes. The last picked song and the scroll place are kept.");
            KeyPlacementDebug = config.Bind(keys, "The placement debug overlay", KeyCode.F9,
                "Default F9. Off by default. Shows the word nearest your view: spot score, " +
                "runner-up score, clear share and height. Press F9 again to hide it.");
            KeySelfTest = config.Bind(keys, "The placement self-test screen", KeyCode.F10,
                "Default F10. Runs the eleven placement checks near the player and shows PASS or " +
                "FAIL on a panel in front of you. Press F10 again or Esc to close it. While open, " +
                "Numpad Enter writes logs\\selftest-<time>.txt.");
            KeyControlWindow = config.Bind(keys, "The mouse control window", KeyCode.F2,
                "Default F2. Opens a movable mouse-driven window with the settings, the style " +
                "look, the debug switches and the ranked placement grades for the next words. " +
                "The game cursor is shown while it is open. Press F2 again to close it.");
            MoveKeysForThePanel(keys);
            KeyTap = config.Bind(keys, "Tap the beat", KeyCode.F1,
                "Default F1. The first press turns tap sync on; then press it on the beat of a line " +
                "and the words move to match, averaged over the presses. " +
                "With Remember timing per song on, the tap shift is saved for this song; with it off, it applies live only and is not saved. " +
                "Ctrl with it forgets the tap shift. Shift with the style key " +
                "(Numpad 4 or F6) is the next line colour.");
            KeyAlign = config.Bind(keys, "Align first line to now", KeyCode.F3,
                "Default F3. While the first sung line of a song with an extra beginning (long " +
                "intro, spoken intro or video intro) is starting, press once. " +
                "With Remember timing per song on, the mod saves the offset for this audio length so line one starts now; with it off, it applies live only and is not saved. " +
                "It never guesses an intro. Numpad 9 or the Reset button undoes it.");
            TapSyncOnStart = config.Bind(general, "Tap sync at start", false,
                "Start with tap sync listening, so the first F1 press is a tap. Off by default: the " +
                "first press turns it on.");

            var picker = "10 - Song picker";
            RememberedSong = config.Bind(picker, "Last picked song", string.Empty,
                "Set by the mod when a song is picked. The picker selects it next time. " +
                "A missing or bad value is cleared and the first song is used.");
            SongPickerScroll = config.Bind(picker, "Song picker scroll row", 0,
                "Set by the mod when the picker closes or a song is picked. A negative or out of " +
                "range value falls back to the top row.");
            RecentSongs = config.Bind(picker, "Recent songs", string.Empty,
                "Set by the mod when a song is played. The last ten songs show at the top of the " +
                "picker list. Paths are separated by |. A bad or endless value is cleaned.");
            // Bad song picker memory values are put back and reported by SettingsCheck at start.
            // 1.7.0 made F6 the word-style key, so the "100 ms later" nudge moved to F12.
            // A config file from an older version still says F6 for both: one key, one job.
            if (KeyStyle.Value == KeyLater.Value)
            {
                KeyLater.Value = KeyCode.F12;
                KeysMigrated = true;
            }

            ApplyQuality();

            PaletteColors = ParsePalette(Palette.Value);

            // Older versions called the folder Cache or Songs, and the default lyric folder
            // was Lyrics. Move those old defaults to the new lowercase lyrics folder.
            if (string.Equals(CacheFolder.Value, "Cache", StringComparison.OrdinalIgnoreCase) ||
                string.Equals(CacheFolder.Value, "Songs", StringComparison.OrdinalIgnoreCase))
            {
                CacheFolder.Value = LyricCache.FolderName;
            }

            if (string.Equals(LyricsFolder.Value, "Lyrics", StringComparison.Ordinal))
            {
                LyricsFolder.Value = FolderRules.DefaultLyricsFolder;
            }

            ResolveFolders();
        }

        /// <summary>
        /// Resolve the song, lyric and cache folders from the config. Called after the settings
        /// check cleans the folder values, so an empty or bad folder goes to its default.
        /// </summary>
        public void ResolveFolders()
        {
            SongFolderPath = FolderRules.Resolve(_pluginFolder, SongFolder.Value, FolderRules.DefaultSongFolder);
            LyricsFolderPath = FolderRules.Resolve(_pluginFolder, LyricsFolder.Value, FolderRules.DefaultLyricsFolder);
            CacheFolderPath = FolderRules.ResolveCache(_pluginFolder, CacheFolder.Value, LyricsFolderPath);
        }

        /// <summary>
        /// 1.156.19: every saved key goes back to its shipped default, including helper keys
        /// the mod binds for migration, so no straggler stays in the config file.
        /// </summary>
        public void ResetToDefaults()
        {
            if (_source == null)
            {
                return;
            }

            var fields = typeof(Settings).GetFields(BindingFlags.Public | BindingFlags.Instance);
            for (var i = 0; i < fields.Length; i++)
            {
                if (!typeof(ConfigEntryBase).IsAssignableFrom(fields[i].FieldType))
                {
                    continue;
                }

                var entry = fields[i].GetValue(this) as ConfigEntryBase;
                if (entry == null)
                {
                    continue;
                }

                try
                {
                    entry.BoxedValue = entry.DefaultValue;
                }
                catch (Exception)
                {
                    // One bad entry must not stop the other keys from resetting.
                }
            }

            try
            {
                SettingsVersion.Value = SettingsFileGuard.CurrentVersion;
            }
            catch (Exception)
            {
                // The version is written on save as well.
            }

            KeysMigrated = false;
            ApplyQuality();
            ClearSongLookOverrides();
            PaletteColors = ParsePalette(Palette.Value);
            ResolveFolders();
        }

        /// <summary>
        /// Read the quality name and write its four numbers into the live entries. A bad name
        /// falls back to Normal; nothing else changes.
        /// </summary>
        public void ApplyQuality()
        {
            QualityValues quality;
            if (!QualityPresets.TryParse(Quality.Value, out quality))
            {
                quality = QualityPresets.Default;
            }

            QualityNow = quality;
            MaxActiveSurfaces.Value = quality.MaxPieces;
            WriteSeconds.Value = (float)quality.WriteSeconds;
        }

        /// <summary>Unsung brightness, clamped to the readable range.</summary>
        public float DimLevel
        {
            get { return (float)WordHighlight.ClampDim(HighlightDim.Value); }
        }

        public string SongFolderPath { get; private set; }

        public string LyricsFolderPath { get; private set; }

        /// <summary>The folder that keeps every lyric line set, with its length and source.</summary>
        public string CacheFolderPath { get; private set; }

        /// <summary>True when an old config had F6 for two jobs and the nudge was moved to F12.</summary>
        public bool KeysMigrated { get; private set; }

        /// <summary>Metres between row origins.</summary>
        public float RowHeight
        {
            get
            {
                // 1.156.21: keep a real gap between wrapped rows at every allowed spacing.
                var spacing = Math.Max(LineSpacing.Value, (float)LetterRow.MinRowSpacing);
                return Mathf.Max(0.01f, WordHeight.Value * spacing);
            }
        }

        /// <summary>One colour from six or eight hex digits, or null when it is not hex.</summary>
        public static Color? ParseColour(string value)
        {
            if (string.IsNullOrEmpty(value))
            {
                return null;
            }

            var text = value.Trim();
            if (text.Length > 0 && text[0] == '#')
            {
                text = text.Substring(1);
            }

            if (text.Length != 6 && text.Length != 8)
            {
                return null;
            }

            int packed;
            if (!int.TryParse(text, System.Globalization.NumberStyles.HexNumber,
                    System.Globalization.CultureInfo.InvariantCulture, out packed))
            {
                return null;
            }

            var r = ((packed >> 16) & 0xFF) / 255f;
            var g = ((packed >> 8) & 0xFF) / 255f;
            var b = (packed & 0xFF) / 255f;
            return new Color(r, g, b, 1f);
        }

        /// <summary>The same colour as six hex digits, for the per-song file.</summary>
        public static string HexColour(Color colour)
        {
            var r = Mathf.Clamp(Mathf.RoundToInt(colour.r * 255f), 0, 255);
            var g = Mathf.Clamp(Mathf.RoundToInt(colour.g * 255f), 0, 255);
            var b = Mathf.Clamp(Mathf.RoundToInt(colour.b * 255f), 0, 255);
            return r.ToString("x2") + g.ToString("x2") + b.ToString("x2");
        }

        public static Color[] ParsePalette(string value)
        {
            var colours = new List<Color>();
            if (!string.IsNullOrEmpty(value))
            {
                var parts = value.Split(',', ';');
                for (var i = 0; i < parts.Length; i++)
                {
                    var text = parts[i].Trim();
                    if (text.Length == 0)
                    {
                        continue;
                    }

                    if (text[0] == '#')
                    {
                        text = text.Substring(1);
                    }

                    if (text.Length != 6 && text.Length != 8)
                    {
                        continue;
                    }

                    int packed;
                    if (!int.TryParse(text, System.Globalization.NumberStyles.HexNumber,
                            System.Globalization.CultureInfo.InvariantCulture, out packed))
                    {
                        continue;
                    }

                    var r = ((packed >> 16) & 0xFF) / 255f;
                    var g = ((packed >> 8) & 0xFF) / 255f;
                    var b = (packed & 0xFF) / 255f;
                    var a = text.Length == 8 ? ((packed >> 24) & 0xFF) / 255f : 1f;
                    colours.Add(new Color(r, g, b, a));
                }
            }

            if (colours.Count == 0)
            {
                colours.Add(new Color(1f, 0.62f, 0.28f));
                colours.Add(new Color(0.55f, 0.95f, 0.6f));
            }

            return colours.ToArray();
        }
    }

}
