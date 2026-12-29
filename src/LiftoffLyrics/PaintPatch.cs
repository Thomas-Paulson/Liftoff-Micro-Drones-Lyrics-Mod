using System;
using System.Collections.Generic;
using LiftoffLyrics.Core;
using UnityEngine;

namespace LiftoffLyrics
{
    /// <summary>
    /// One phrase painted on one surface. The dim base holds every word of the piece. A
    /// second, separate object holds the words the song has reached; it sits a little in
    /// front of the base. Both layers are font-outline signs, so no style falls back to a
    /// plain text mesh. The root is fixed in the world. It is never parented to a camera.
    /// </summary>
    internal sealed class PaintPatch
    {
        private readonly GameObject _root;
        private readonly TextRig _rig;
        private readonly NeonWorkshop _workshop;
        private readonly Settings _settings;

        private NeonSign _sign;
        private NeonSign _brightSign;
        private BoxCollider _collider;
        private NeonSignMesh _baseMesh;
        private NeonSignMesh _brightMesh;
        private string _fullText = string.Empty;
        private IWordMeasure _measure;
        private float _fullWidth;
        private float _fullSignWidth;
        private float _fullSignMinY;
        private float _fullSignMaxY;
        private int _baseChars = -1;
        private int _brightChars = -1;
        private int _brightStart = -1;
        private readonly List<LetterSlot> _curveSlots = new List<LetterSlot>(16);

        /// <summary>The shared stage meter, set by the painter before the first mesh build.</summary>
        public StageCostProfiler StageCosts;

        /// <summary>The current mesh level for this word.</summary>
        public WordLodLevel LodLevel = WordLodLevel.Close;

        /// <summary>Tracks the level so a same-level frame does not rebuild the mesh.</summary>
        public readonly WordLodTracker Lod = new WordLodTracker();

        private Color _colour = Color.white;
        private Color _baseColour = Color.white;
        private Color _hudColour = Color.white;
        private Color _recentColour = Color.white;
        private Color _brightColour = Color.white;
        private EmphasisMark _emphasis;
        private Color _emphasisFxColour = Color.white;
        private int _emphasisLocalWord = -1;
        private float _emphasisShown;
        private float _emphasisBloomShown;
        private float _emphasisGhostShown;
        private Quaternion _rotation = Quaternion.identity;
        private Vector3 _textCentre;
        private float _scale = 1f;
        private float _alpha = 1f;
        private float _writeProgress = 1f;
        private float _phraseWidth = 0.1f;
        private float _rowHeight = 0.4f;
        private int _phraseRows = 1;

        public bool Active;
        public int LineIndex;
        public int FirstWord;

        /// <summary>First and last word positions within the lyric line, for HUD order and gap fill.</summary>
        public int LineWordStart;
        public int LineWordEnd;
        public int WordsHeld;
        public long[] WordKeys = new long[0];
        public int ColliderId;
        public long WordKey;
        public bool InWindow;
        public PatchTiming Timing;

        /// <summary>True when this current-line word has flown into the camera-left dock.</summary>
        public bool Docked;

        /// <summary>True after the piece has been visible on screen at least once.</summary>
        public bool WasSeen;

        /// <summary>Fixed dock slot and wrapped row for the old overlay and reports.</summary>
        public int HudSlot;
        public int HudRow;

        /// <summary>1.94.0: true for the fading copy left at the old wall spot.</summary>
        public bool FadingGhost;

        /// <summary>1.161.16: true when this piece sits on a steep wall in a tight area.</summary>
        public bool TightSteep;

        /// <summary>
        /// 1.143.3: true when the Tricks near fade applies to this piece. A word placed at
        /// or beyond TricksNearFadeMinMetres keeps the near fade; a close backup word skips
        /// it so it is never invisible when it appears, and only the comfort guard hides it.
        /// </summary>
        public bool TricksNearFade = true;

        /// <summary>
        /// 1.143.5: shown near-fade alpha, eased by the smooth frame clock. It starts at 1
        /// so a new or close backup word never snaps to a lower value on its first frame.
        /// </summary>
        public float TricksNearShown = 1f;

        /// <summary>1.93.0: true once the HUD line layout has fixed this docked word's place.</summary>
        public bool HudPlaced;

        /// <summary>1.93.0: fixed viewport centre X, Y and cap share for the docked word.</summary>
        public double HudViewportX = HudDockRules.CentreLeftX;
        public double HudViewportY = 0.5;
        public double HudCapShare = HudDockRules.CapShare;

        /// <summary>The same piece as the shared HUD gap rules see it.</summary>
        public readonly HudDockItem Hud = new HudDockItem();

        /// <summary>1.153.0: reusable world rectangle for placement and collision checks.</summary>
        public readonly PlacedWordShape Shape = new PlacedWordShape();

        /// <summary>One latch for the occlusion decision over this word's life.</summary>
        public readonly HudOcclusionLatch Occlusion = new HudOcclusionLatch();

        /// <summary>Game time of this word's next occlusion check; 0 checks at once.</summary>
        public double NextOcclusionCheck;

        /// <summary>0 at the old world spot, 1 at the dock.</summary>
        public float DockProgress;

        /// <summary>Current root scale, 1 for a world sign and smaller for a docked sign.</summary>
        public float RootScale = 1f;

        private Vector3 _dockFromPosition;
        private Quaternion _dockFromRotation = Quaternion.identity;
        private float _dockFromScale = 1f;

        /// <summary>Game time the piece was placed: used for the placement rhythm.</summary>
        public double ShowAt;

        /// <summary>Song time of the piece's first cue: its life and fade are in song time.</summary>
        public double SongShowAt;

        /// <summary>A fade asked for by a song change or a seek runs on the game clock.</summary>
        public bool FadeOutByGame;

        /// <summary>This piece is on its way out and must not be chosen again.</summary>
        public bool Fading;

        /// <summary>1.65.0: the fade alpha shown on the last frame. The target uses real cue time, but this moves at most 0.05 per frame and holds on a hitch frame.</summary>
        public float FadeAlpha;

        /// <summary>1.154.0: shown overlap-guard alpha, stepped toward its target so a hidden word fades instead of popping.</summary>
        public float OverlapShown = 1f;

        private bool _inView = true;
        private float _distanceAlpha = 1f;
        private float _comfortAlpha = 1f;
        private float _overlapAlpha = 1f;
        private Vector3 _dockCameraPosition;
        private Vector3 _dockCameraForward = Vector3.forward;
        private bool _dockHasCamera;

        private float VisibleAlpha
        {
            get { return _alpha * _distanceAlpha * _comfortAlpha * _overlapAlpha; }
        }

        /// <summary>Game time the piece first went behind the camera, or 0.</summary>
        public double BehindAt;

        public Vector3 Position;
        /// <summary>1.113.0: the surface point and box this piece was placed with, for replacement.</summary>
        public Vector3 PlacementSurfacePoint;
        public float PlacementBoxWidth;
        public float PlacementBoxHeight;
        public int PlacementBoxRows = 1;
        public float RowHeight;
        public float CapHeight = 0.35f;
        public string Text = string.Empty;
        /// <summary>1.156.15: full phrase length, cached so the frame reveal loop builds no string.</summary>
        public int FullChars
        {
            get { return string.IsNullOrEmpty(_fullText) ? 0 : _fullText.Length; }
        }
        public WorldStyle Style = WorldStyle.Neon;

        /// <summary>The per-letter curve profile, so each letter follows the local surface.</summary>
        public CurveProfile Curve;
        public Vector3 CurveSurfaceCentre;
        public Vector3 CurveNormal = Vector3.forward;
        public Vector3 CurveRight = Vector3.right;
        public Vector3 CurveUp = Vector3.up;
        public Vector3 CurveAway = Vector3.forward;
        public float CurveLift;

        /// <summary>Placement numbers kept for the F9 debug overlay and the fault report.</summary>
        public double WordScore;
        public bool HasRunnerUp;
        public double RunnerUpScore;
        public double WordClear;
        public float SpotHeight;
        public string SurfaceType = string.Empty;
        public string PickReason = string.Empty;

        /// <summary>How many times a blocker split this piece; 0 to 2.</summary>
        public int SplitCount;

        /// <summary>The cues of this phrase, so the song can light its words one by one.</summary>
        public PhrasePlan Phrase;

        /// <summary>Cues of the phrase that are up.</summary>
        public int Revealed;

        /// <summary>Characters of the base that are written.</summary>
        public int ShownChars;

        /// <summary>Characters of the phrase that are fully lit.</summary>
        public int LitChars;

        /// <summary>First character of the bright current-word layer, and its length.</summary>
        public int BrightStart;
        public int BrightCount;

        /// <summary>Kept for the preview and tests that still count whole words.</summary>
        public int LitWords;

        public PaintPatch(TextRig rig, Transform parent, string name, Settings settings, NeonWorkshop workshop)
        {
            _rig = rig;
            _workshop = workshop;
            _settings = settings;
            _root = new GameObject(name);
            _root.transform.SetParent(parent, false);
            Hide();
            _root.SetActive(false);
        }

        public GameObject RootObject
        {
            get { return _root; }
        }

        /// <summary>1.143.0: true once this piece got a collision box in Tricks mode.</summary>
        public bool HasCollider
        {
            get { return _collider != null; }
        }

        /// <summary>
        /// 1.143.4: true while the piece is really drawn: active, in view, root on, visible
        /// alpha, and the base sign shown. It does not depend on the fade flag, so a drawn
        /// piece never loses its box while fading out.
        /// </summary>
        public bool IsDrawn
        {
            get
            {
                return Active && _inView && _root != null && _root.activeSelf &&
                       VisibleAlpha > 0.02f && _writeProgress > 0.01f &&
                       ((_sign != null && _sign.IsShown) ||
                        (_brightSign != null && _brightSign.IsShown));
            }
        }

        /// <summary>
        /// 1.143.4: Tricks collision follows the drawn word, so a drawn word always has a
        /// box and a hidden word never blocks the drone.
        /// </summary>
        public bool ShowsCollision
        {
            get { return TextModes.TricksCollisionOn(IsDrawn, FadingGhost); }
        }

        /// <summary>
        /// 1.143.0: Tricks mode collision. On adds one solid box over the word so the drone
        /// can hit it and fly tricks around it. The box sits on the raycast-ignore layer, so
        /// word placement and occlusion checks still see the wall behind it.
        /// </summary>
        public void SetCollision(bool on)
        {
            if (_root == null)
            {
                return;
            }

            if (!on && _collider == null)
            {
                return;
            }

            if (_collider == null)
            {
                _collider = _root.AddComponent<BoxCollider>();
                _collider.isTrigger = false;
            }

            _collider.enabled = on;
            _root.layer = on ? TextModes.CollisionLayer : 0;
            if (!on)
            {
                return;
            }

            var scale = Mathf.Max(0.0001f, RootScale);
            var width = Mathf.Max(0.10f, _phraseWidth * scale);
            var height = Mathf.Max(0.10f, _rowHeight * Mathf.Max(1, _phraseRows) * scale);
            var depth = Mathf.Clamp(CapHeight * 0.45f, 0.12f, 0.55f) * scale;
            // Local +Z points away from the viewer (into the wall for a wall sign), so the
            // box covers the text face at z = 0 and the letter body behind it.
            _collider.center = new Vector3(0f, 0f, depth * 0.5f);
            _collider.size = new Vector3(width, height, depth);
        }

        public Color Colour
        {
            get { return _colour; }
        }

        public Color BaseColour
        {
            get { return _baseColour; }
        }

        public EmphasisMark EmphasisMarkInUse
        {
            get { return _emphasis; }
        }

        public bool MostRecent
        {
            get { return _mostRecent; }
        }

        private bool _mostRecent;

        public Quaternion Rotation
        {
            get { return _rotation; }
        }

        /// <summary>Full width of the whole phrase, so a partly written one keeps its left edge.</summary>
        public float PhraseWidth
        {
            get { return _phraseWidth; }
        }

        public int PhraseRows
        {
            get { return _phraseRows; }
        }

        /// <summary>Where the full phrase sits. The two layers offset from this point.</summary>
        public Vector3 TextCentre
        {
            get { return _textCentre; }
        }

        /// <summary>The shader actually used by this piece's base layer.</summary>
        public string ActiveShaderName
        {
            get { return _sign != null && _sign.IsShown ? _sign.CoreShaderName : "none"; }
        }

        /// <summary>The material actually used by this piece's base layer.</summary>
        public string ActiveMaterialName
        {
            get { return _sign != null && _sign.IsShown ? _sign.CoreMaterialName : "none"; }
        }

        /// <summary>Every sign style needs the workshop; there is no text fallback.</summary>
        private bool WantsSign
        {
            get { return WorldStyles.IsSign(Style) && _workshop != null && _workshop.Ready; }
        }

        /// <summary>Put the phrase on a surface. The base and the bright layer follow.</summary>
        public void Place(Vector3 anchor, Quaternion rotation, float scale, string text, Color colour,
            PatchTiming timing, int colliderId, int lineIndex, double showAt, float capHeight,
            PhrasePlan phrase, float phraseWidth, int phraseRows, float rowHeight, int revealed,
            int shownChars, WordLodLevel lod = WordLodLevel.Close,
            EmphasisMark emphasis = default(EmphasisMark), int emphasisLocalWord = -1,
            Color? hudColour = null)
        {
            _inView = true;
            _root.SetActive(true);
            Docked = false;
            WasSeen = false;
            HudSlot = 0;
            HudRow = 0;
            FadingGhost = false;
            HudPlaced = false;
            HudViewportX = HudDockRules.CentreLeftX;
            HudViewportY = 0.5;
            HudCapShare = HudDockRules.CapShare;
            DockProgress = 0f;
            RootScale = 1f;
            _root.transform.localScale = Vector3.one;
            _rotation = rotation;
            Position = anchor;
            _textCentre = anchor;
            _scale = scale;
            Store(colour, timing, colliderId, lineIndex, showAt, capHeight, phrase, phraseWidth, phraseRows,
                rowHeight, revealed, shownChars);
            _emphasis = emphasis;
            _emphasisFxColour = EmphasisColourFor(emphasis);
            _emphasisLocalWord = emphasisLocalWord;
            _emphasisShown = 0f;
            _emphasisBloomShown = 0f;
            _emphasisGhostShown = 0f;
            _mostRecent = false;
            _recentColour = Color.white;
            _hudColour = hudColour ?? colour;
            _brightColour = colour;
            LodLevel = lod;
            Lod.Reset(lod);

            _fullText = phrase != null ? phrase.TextAt(phrase.TotalWords) : (text ?? string.Empty);
            _measure = _workshop != null && _workshop.Ready
                ? _workshop.MeasureFor(CapHeight)
                : null;
            if (_measure == null)
            {
                _measure = _rig.MeasureForScale(scale);
            }

            _fullWidth = (float)Mathf.Max(0.05f, (float)PhrasePlan.WidthOf(_fullText, _measure));
            // Measure only: do not build the word mesh here, because SetBase builds it once.
            _fullSignWidth = _fullWidth;
            _fullSignMinY = 0f;
            _fullSignMaxY = CapHeight;

            _baseChars = -1;
            _brightChars = -1;
            _brightStart = -1;

            _root.transform.position = anchor;
            _root.transform.rotation = rotation;

            if (WantsSign && _brightSign == null)
            {
                // Create the bright sign now, so the report can name both layers at paint time.
                _brightSign = _workshop.Create(_root.transform, "lit", true);
            }
        }

        private void Store(Color colour, PatchTiming timing, int colliderId, int lineIndex, double showAt,
            float capHeight, PhrasePlan phrase, float phraseWidth, int phraseRows, float rowHeight, int revealed,
            int shownChars)
        {
            _colour = colour;
            _baseColour = colour;
            Timing = timing;
            ColliderId = colliderId;
            LineIndex = lineIndex;
            FirstWord = phrase != null ? phrase.FirstWord : 0;
            LineWordStart = phrase != null ? phrase.FirstWordInLine : 0;
            LineWordEnd = phrase != null
                ? phrase.FirstWordInLine + Mathf.Max(1, phrase.TotalWords) - 1
                : 0;
            WordsHeld = phrase != null ? phrase.TotalWords : 0;
            Hud.Line = LineIndex;
            Hud.WordStart = LineWordStart;
            Hud.WordEnd = LineWordEnd;
            Hud.FirstWord = FirstWord;
            Hud.ShowAt = showAt;
            Hud.Active = true;
            Hud.Fading = false;
            Hud.Docked = false;
            Hud.Tag = this;
            Occlusion.Reset();
            NextOcclusionCheck = 0.0;
            ShowAt = showAt;
            CapHeight = Mathf.Max(0.02f, capHeight);
            Phrase = phrase;
            _phraseWidth = Mathf.Max(0.02f, phraseWidth);
            _phraseRows = Mathf.Max(1, phraseRows);
            _rowHeight = Mathf.Max(0.01f, rowHeight);
            RowHeight = _rowHeight;
            Revealed = revealed;
            ShownChars = shownChars;
            LitChars = 0;
            LitWords = 0;
            BrightStart = 0;
            BrightCount = 0;
            SplitCount = 0;
            Curve = null;
            Fading = false;
            TricksNearFade = true;
            TricksNearShown = 1f;
            Docked = false;
            WasSeen = false;
            HudSlot = 0;
            HudRow = 0;
            FadingGhost = false;
            HudPlaced = false;
            HudViewportX = HudDockRules.CentreLeftX;
            HudViewportY = 0.5;
            HudCapShare = HudDockRules.CapShare;
            DockProgress = 0f;
            RootScale = 1f;
            Active = true;
            FadeAlpha = 0f;
            _alpha = 0f;
            // 1.161.77: a reused piece must not keep the old word's hidden overlap level.
            OverlapShown = 1f;
            _overlapAlpha = 1f;
            _distanceAlpha = 1f;
            _comfortAlpha = 1f;
        }

        /// <summary>
        /// Finish the base write before a pause, so no word is left half written on the wall.
        /// The bright sung prefix stays where the song stopped.
        /// </summary>
        public void FinishBaseWrite()
        {
            if (!Active || Phrase == null)
            {
                return;
            }

            // 1.111.0: use the full phrase length, not the partly written Text. A phrase
            // that is half written finishes every word; one not started yet stays empty
            // until its cue.
            var full = string.IsNullOrEmpty(_fullText) ? 0 : _fullText.Length;
            if (ShownChars > 0 && ShownChars != full)
            {
                SetBase(full);
            }

            SetWriteProgress(1f);
        }

        /// <summary>
        /// Show the base written up to <paramref name="chars"/> characters. The base is dim;
        /// the words stand on the wall before the song reaches them.
        /// </summary>
        public void SetBase(int chars)
        {
            if (!Active || Phrase == null)
            {
                return;
            }

            var total = _fullText.Length;
            chars = chars < 0 ? 0 : (chars > total ? total : chars);
            if (chars == _baseChars)
            {
                return;
            }

            _baseChars = chars;
            ShownChars = chars;
            Text = chars >= total ? _fullText : Phrase.TextAtChars(chars);
            if (string.IsNullOrEmpty(Text) || !WantsSign)
            {
                HideBase();
                return;
            }

            var meshStart = StageCosts != null ? System.Diagnostics.Stopwatch.GetTimestamp() : 0;
            // 1.143.0: flat words share one cached mesh; only a curved word owns a fresh one.
            var mesh = Curve != null && Curve.HasCurve
                ? _workshop.MeshOwned(Text, CapHeight, false, Style, LodLevel)
                : _workshop.MeshShared(Text, CapHeight, false, Style, LodLevel);
            if (StageCosts != null)
            {
                StageCosts.Add(StageCostProfiler.BuildMesh,
                    (System.Diagnostics.Stopwatch.GetTimestamp() - meshStart) * 1000.0 /
                    System.Diagnostics.Stopwatch.Frequency);
            }
            if (mesh == null || mesh.Core == null)
            {
                HideBase();
                return;
            }

            ApplyCurve(mesh);
            if (_baseMesh != null)
            {
                _workshop.ReleaseWordMesh(_baseMesh);
            }

            _baseMesh = mesh;
            if (_sign == null)
            {
                _sign = _workshop.Create(_root.transform, "sign");
            }

            if (_brightSign == null)
            {
                _brightSign = _workshop.Create(_root.transform, "lit", true);
            }

            // The prefix keeps the full phrase's left edge, so a letter never moves once placed.
            var position = SignOrigin(0f);
            var full = chars >= total;
            _sign.Show(mesh, _colour, position, _rotation, _workshop, _rotation * Vector3.back, full,
                Style, true);
            // 1.60.0: the line's base stays even; the bright layer marks only the current word.
            _sign.SetDim(0f);
            _sign.SetAlpha(VisibleAlpha * _writeProgress);
            NoteHighlight();
        }

        /// <summary>
        /// Show the first <paramref name="chars"/> characters on the bright layer (old prefix API).
        /// </summary>
        public void SetBright(int chars)
        {
            SetBrightRange(0, chars);
        }

        /// <summary>
        /// 1.60.0: show only the current word's character range on the bright layer. The mesh
        /// keeps the full phrase layout, so the bright letters sit exactly over the base.
        /// </summary>
        public void SetBrightRange(int start, int count)
        {
            if (!Active || Phrase == null)
            {
                return;
            }

            var total = _fullText.Length;
            start = start < 0 ? 0 : (start > total ? total : start);
            count = count < 0 ? 0 : (start + count > total ? total - start : count);
            if (start == _brightStart && count == _brightChars)
            {
                return;
            }

            _brightStart = start;
            _brightChars = count;
            BrightStart = start;
            BrightCount = count;
            LitChars = count;
            LitWords = count > 0 ? 1 : 0;
            if (count <= 0 || !WantsSign)
            {
                HideBright();
                return;
            }

            var meshStart = StageCosts != null ? System.Diagnostics.Stopwatch.GetTimestamp() : 0;
            var mesh = Curve != null && Curve.HasCurve
                ? _workshop.BrightRange(_fullText, start, count, CapHeight, false, Style, LodLevel)
                : _workshop.BrightRangeShared(_fullText, start, count, CapHeight, false, Style, LodLevel);
            if (StageCosts != null)
            {
                StageCosts.Add(StageCostProfiler.BuildMesh,
                    (System.Diagnostics.Stopwatch.GetTimestamp() - meshStart) * 1000.0 /
                    System.Diagnostics.Stopwatch.Frequency);
            }
            if (mesh == null || mesh.Core == null)
            {
                HideBright();
                return;
            }

            ApplyCurve(mesh);
            if (_brightMesh != null)
            {
                _workshop.ReleaseWordMesh(_brightMesh);
            }

            _brightMesh = mesh;
            if (_brightSign == null)
            {
                _brightSign = _workshop.Create(_root.transform, "lit", true);
            }

            // The bright mesh is planned on the full phrase, so its glyph positions are
            // already the base's own. Only the 12 mm step toward the camera remains.
            var position = SignOrigin(0f) + (_rotation * Vector3.back) * _workshop.BrightLift;
            _brightSign.Show(mesh, _brightColour, position, _rotation, _workshop, _rotation * Vector3.back,
                true, Style, true);
            _brightSign.SetDim(0f);
            _brightSign.SetAlpha(VisibleAlpha);
            NoteHighlight();
        }

        /// <summary>Share of the view height covered by one cap height at the camera.</summary>
        public double ScreenShare(Camera cam)
        {
            if (cam == null)
            {
                return 0.0;
            }

            var up = _rotation * Vector3.up * (CapHeight * 0.5f * RootScale);
            var a = cam.WorldToViewportPoint(_textCentre - up);
            var b = cam.WorldToViewportPoint(_textCentre + up);
            if (a.z <= 0.01f || b.z <= 0.01f)
            {
                return 0.0;
            }

            return System.Math.Abs(b.y - a.y);
        }

        /// <summary>The screen-space glow grows a little when the viewer gets closer.</summary>
        public void SetViewDistance(float distanceMetres)
        {
            if (_sign != null)
            {
                _sign.SetViewDistance(distanceMetres);
            }

            if (_brightSign != null)
            {
                _brightSign.SetViewDistance(distanceMetres);
            }
        }

        /// <summary>Change level only when the distance and screen size really ask for it.</summary>
        public bool TryUpdateLod(double distanceMetres, double screenShare, WordLodBudget budget)
        {
            if (!Active || budget == null || !WantsSign)
            {
                return false;
            }

            // The simpler mesh may only take over while the word is fading, so the level
            // change is never seen as a pop on a fully shown word.
            if (!WordLodFade.CanSwitch(VisibleAlpha, Fading))
            {
                return false;
            }

            return ApplyLod(distanceMetres, screenShare, budget);
        }

        /// <summary>
        /// 1.156.10: check the fade gate before projecting the word for ScreenShare. Most
        /// fully shown words cannot switch level, so they no longer spend two viewport
        /// projections per frame just to be rejected.
        /// </summary>
        public bool TryUpdateLod(Camera cam, double distanceMetres, WordLodBudget budget)
        {
            if (!Active || budget == null || !WantsSign)
            {
                return false;
            }

            if (!WordLodFade.CanSwitch(VisibleAlpha, Fading))
            {
                return false;
            }

            return ApplyLod(distanceMetres, ScreenShare(cam), budget);
        }

        private bool ApplyLod(double distanceMetres, double screenShare, WordLodBudget budget)
        {
            if (!Lod.Update(distanceMetres, screenShare, budget))
            {
                return false;
            }

            LodLevel = Lod.Level;
            RebuildLodMesh();
            return true;
        }

        private void RebuildLodMesh()
        {
            if (!WantsSign)
            {
                return;
            }

            if (_baseChars > 0 && !string.IsNullOrEmpty(Text))
            {
                    var meshStart = StageCosts != null ? System.Diagnostics.Stopwatch.GetTimestamp() : 0;
                    var mesh = Curve != null && Curve.HasCurve
                        ? _workshop.MeshOwned(Text, CapHeight, false, Style, LodLevel)
                        : _workshop.MeshShared(Text, CapHeight, false, Style, LodLevel);
                    if (StageCosts != null)
                    {
                        StageCosts.Add(StageCostProfiler.BuildMesh,
                            (System.Diagnostics.Stopwatch.GetTimestamp() - meshStart) * 1000.0 /
                            System.Diagnostics.Stopwatch.Frequency);
                    }
                    if (mesh != null && mesh.Core != null)
                    {
                        ApplyCurve(mesh);
                        if (_baseMesh != null)
                    {
                        _workshop.ReleaseWordMesh(_baseMesh);
                    }

                    _baseMesh = mesh;
                    if (_sign == null)
                    {
                        _sign = _workshop.Create(_root.transform, "sign");
                    }

                    if (_brightSign == null)
                    {
                        _brightSign = _workshop.Create(_root.transform, "lit", true);
                    }

                    var position = SignOrigin(0f);
                    var full = _baseChars >= _fullText.Length;
                    _sign.Show(mesh, _colour, position, _rotation, _workshop, _rotation * Vector3.back,
                        full, Style, true);
                    _sign.SetDim(0f);
                    _sign.SetAlpha(VisibleAlpha * _writeProgress);
                }
            }

            if (_brightChars > 0)
            {
                    var meshStart = StageCosts != null ? System.Diagnostics.Stopwatch.GetTimestamp() : 0;
                    var mesh = Curve != null && Curve.HasCurve
                        ? _workshop.BrightRange(_fullText, System.Math.Max(0, _brightStart), _brightChars,
                            CapHeight, false, Style, LodLevel)
                        : _workshop.BrightRangeShared(_fullText, System.Math.Max(0, _brightStart), _brightChars,
                            CapHeight, false, Style, LodLevel);
                    if (StageCosts != null)
                    {
                        StageCosts.Add(StageCostProfiler.BuildMesh,
                            (System.Diagnostics.Stopwatch.GetTimestamp() - meshStart) * 1000.0 /
                            System.Diagnostics.Stopwatch.Frequency);
                    }
                    if (mesh != null && mesh.Core != null)
                    {
                        ApplyCurve(mesh);
                        if (_brightMesh != null)
                    {
                        _workshop.ReleaseWordMesh(_brightMesh);
                    }

                    _brightMesh = mesh;
                    if (_brightSign == null)
                    {
                        _brightSign = _workshop.Create(_root.transform, "lit", true);
                    }

                    var position = SignOrigin(0f) + (_rotation * Vector3.back) * _workshop.BrightLift;
                    _brightSign.Show(mesh, _brightColour, position, _rotation, _workshop,
                        _rotation * Vector3.back, true, Style, true);
                    _brightSign.SetDim(0f);
                    _brightSign.SetAlpha(VisibleAlpha);
                }
            }

            NoteHighlight();
        }

        /// <summary>
        /// Bend each letter of an owned mesh onto its local curve frame, keeping the word level.
        /// Flat words do nothing. The root stays fixed, so the letters still never move after
        /// placement.
        /// </summary>
        private void ApplyCurve(NeonSignMesh mesh)
        {
            if (mesh == null || Curve == null || !Curve.HasCurve || Curve.Letters.Count == 0 ||
                _measure == null || string.IsNullOrEmpty(_fullText))
            {
                return;
            }

            var slots = _curveSlots;
            slots.Clear();
            double endX;
            if (!LetterRow.Place(_fullText, 0.0, 1000.0, _measure, CapHeight, slots, out endX) ||
                slots.Count != Curve.Letters.Count || slots.Count == 0)
            {
                return;
            }

            var midY = (_fullSignMinY + _fullSignMaxY) * 0.5f;
            var halfWidth = _fullSignWidth * 0.5f;
            var baseC = CurveSurfaceCentre + CurveNormal * CurveLift;
            BendMesh(mesh.Core, slots, midY, halfWidth, baseC);
            BendMesh(mesh.Halo, slots, midY, halfWidth, baseC);
            BendMesh(mesh.Hardware, slots, midY, halfWidth, baseC);
            BendMesh(mesh.Metal, slots, midY, halfWidth, baseC);
            BendMesh(mesh.Paint, slots, midY, halfWidth, baseC);
            BendMesh(mesh.Detail, slots, midY, halfWidth, baseC);
            BendMesh(mesh.TextureHalo, slots, midY, halfWidth, baseC);
            BendMesh(mesh.Shadow, slots, midY, halfWidth, baseC);
            BendMesh(mesh.Depth, slots, midY, halfWidth, baseC);
            for (var i = 0; i < mesh.Glow.Length; i++)
            {
                BendMesh(mesh.Glow[i], slots, midY, halfWidth, baseC);
            }
        }

        private void BendMesh(UnityEngine.Mesh mesh, List<LetterSlot> slots, float midY, float halfWidth,
            Vector3 baseC)
        {
            if (mesh == null || Curve == null)
            {
                return;
            }

            var vertices = mesh.vertices;
            if (vertices == null || vertices.Length == 0)
            {
                return;
            }

            var normals = mesh.normals;
            var hasNormals = normals != null && normals.Length == vertices.Length;
            for (var i = 0; i < vertices.Length; i++)
            {
                var v = vertices[i];
                var slotIndex = 0;
                while (slotIndex + 1 < slots.Count &&
                       v.x > (float)((slots[slotIndex].CentreX + slots[slotIndex + 1].CentreX) * 0.5))
                {
                    slotIndex++;
                }

                var pose = Curve.Letters[slotIndex < Curve.Letters.Count ? slotIndex : Curve.Letters.Count - 1];
                var pc = V(pose.Centre);
                var pn = V(pose.Normal);
                var pr = V(pose.Right);
                var pu = V(pose.Up);
                var pa = V(pose.Away);
                var dx = v.x - (float)slots[slotIndex].CentreX;
                var dy = v.y - midY;
                var dz = v.z;
                var rel = (pc + pn * CurveLift - baseC) + pr * dx + pu * dy + pa * dz;
                vertices[i] = new Vector3(Vector3.Dot(rel, CurveRight) + halfWidth,
                    Vector3.Dot(rel, CurveUp) + midY, Vector3.Dot(rel, CurveAway));
                if (hasNormals)
                {
                    var n = normals[i];
                    var worldN = pr * n.x + pu * n.y + pa * n.z;
                    normals[i] = new Vector3(Vector3.Dot(worldN, CurveRight),
                        Vector3.Dot(worldN, CurveUp), Vector3.Dot(worldN, CurveAway));
                }
            }

            mesh.vertices = vertices;
            if (hasNormals)
            {
                mesh.normals = normals;
            }

            mesh.RecalculateBounds();
        }

        private static Vector3 V(Vec3 value)
        {
            return new Vector3((float)value.X, (float)value.Y, (float)value.Z);
        }

        /// <summary>The left edge of the full phrase, with the mesh's own vertical middle.</summary>
        private Vector3 SignOrigin(float offsetX)
        {
            return _textCentre + _rotation * new Vector3(-_fullSignWidth * 0.5f + offsetX,
                -(_fullSignMinY + _fullSignMaxY) * 0.5f, 0f);
        }

        /// <summary>
        /// The colour for the named effect path, parsed once when the mark is set. The
        /// per-frame update reads this field, so it never builds a colour string or parses
        /// a colour on a frame.
        /// </summary>
        private static Color EmphasisColourFor(EmphasisMark emphasis)
        {
            if (emphasis.Fx == EmphasisFx.Colour)
            {
                return Settings.ParseColour(emphasis.ColourHex) ?? Color.white;
            }

            return Color.white;
        }

        private float DimLevel
        {
            get { return _settings != null ? _settings.DimLevel : 0.45f; }
        }

        /// <summary>Kept for the caller; the sign colours are set when the sign is shown.</summary>
        public void UpdateColourMotion(double now)
        {
        }

        /// <summary>Apply a menu change to a word that is already up.</summary>
        public void RefreshTextLook()
        {
            SetAlpha(_alpha);
        }

        private void HideBase()
        {
            if (_sign != null)
            {
                _sign.Hide();
            }
        }

        private void HideBright()
        {
            if (_brightSign != null)
            {
                _brightSign.Hide();
            }
        }

        private void NoteHighlight()
        {
            if (_sign != null && _brightSign != null)
            {
                HighlightReport.Note(WorldStyles.Name(Style), _sign.CoreMaterialName, _sign.CoreShaderName,
                    _brightSign.CoreMaterialName, _brightSign.CoreShaderName);
                return;
            }

            HighlightReport.Note(WorldStyles.Name(Style), "none", "none", "none", "none");
        }

        /// <summary>The room's light for both signs. Called a few times a second, not per frame.</summary>
        public void RefreshLight(double now)
        {
            if (_sign != null && _sign.IsShown)
            {
                _sign.RefreshLight(_workshop, _sign.RootObject.transform.position,
                    _rotation * Vector3.back, now, false);
            }

            if (_brightSign != null && _brightSign.IsShown)
            {
                _brightSign.RefreshLight(_workshop, _brightSign.RootObject.transform.position,
                    _rotation * Vector3.back, now, false);
            }
        }

        /// <summary>0 hides the piece, 1 shows it fully.</summary>
        public void SetAlpha(float alpha)
        {
            if (!Active)
            {
                return;
            }

            _alpha = Mathf.Clamp01(alpha);
            var visible = VisibleAlpha;
            if (_sign != null && _sign.IsShown)
            {
                _sign.SetAlpha(visible * _writeProgress);
            }

            if (_brightSign != null && _brightSign.IsShown)
            {
                _brightSign.SetAlpha(visible);
            }
        }

        /// <summary>
        /// Lyrical fades a piece from 70 m to 90 m (`wsh_alpha`: opacity * (90 - dist) / 20).
        /// Keep that multiplier separate from the piece's own fade so either can change first.
        /// </summary>
        public void SetDistanceAlpha(float alpha)
        {
            var value = Mathf.Clamp01(alpha);
            if (Mathf.Abs(value - _distanceAlpha) < 0.004f)
            {
                return;
            }

            _distanceAlpha = value;
            SetAlpha(_alpha);
        }

        /// <summary>
        /// Comfort guard and near-plane visibility, kept apart from the fade and distance alpha so
        /// each can change without disturbing the others. 0 hides the whole piece.
        /// </summary>
        public void SetComfortAlpha(float alpha)
        {
            var value = Mathf.Clamp01(alpha);
            if (Mathf.Abs(value - _comfortAlpha) < 0.004f)
            {
                return;
            }

            _comfortAlpha = value;
            SetAlpha(_alpha);
        }

        /// <summary>0 hides this piece because another piece would overlap it on screen.</summary>
        public void SetOverlapAlpha(float alpha)
        {
            var value = Mathf.Clamp01(alpha);
            if (Mathf.Abs(value - _overlapAlpha) < 0.004f)
            {
                return;
            }

            _overlapAlpha = value;
            SetAlpha(_alpha);
        }

        /// <summary>
        /// How far the base has painted in: a short fade of the whole phrase, not a rebuild
        /// of its letters. 1 means fully shown.
        /// </summary>
        public void SetWriteProgress(float progress)
        {
            if (!Active)
            {
                return;
            }

            _writeProgress = Mathf.Clamp01(progress);
            SetAlpha(_alpha);
        }

        /// <summary>
        /// Most-recent-word colour on the bright layer only. The base sign keeps its normal
        /// colour, so older words in the same phrase are never special. Only colour changes;
        /// nothing moves and no glow is added.
        /// </summary>
        public void SetMostRecent(bool on, Color recentColour)
        {
            // 1.161.16: an emphasised word always keeps the emphasis colour, so the
            // most-recent colour never overrides it.
            if (!EmphasisEffect.MostRecentAllowed(_emphasis.IsEmphasised, FadingGhost))
            {
                on = false;
            }

            var target = on ? recentColour : _colour;
            var changed = _mostRecent != on ||
                          Mathf.Abs(_brightColour.r - target.r) > 0.001f ||
                          Mathf.Abs(_brightColour.g - target.g) > 0.001f ||
                          Mathf.Abs(_brightColour.b - target.b) > 0.001f;
            _mostRecent = on;
            if (on)
            {
                _recentColour = recentColour;
            }

            _brightColour = target;
            if (!changed)
            {
                return;
            }

            if (_brightSign != null && _brightSign.IsShown)
            {
                _brightSign.SetColour(target);
            }
        }

        /// <summary>
        /// HUD words keep today's look: drop emphasis colour, tube mix and swell, and return to
        /// the normal palette colour. No geometry changes.
        /// </summary>
        public void ClearEmphasis()
        {
            if (_emphasis.IsEmphasised || _emphasisShown > 0f || _emphasisBloomShown > 0f ||
                _emphasisGhostShown > 0f)
            {
                _emphasis = default(EmphasisMark);
                _emphasisFxColour = Color.white;
                _emphasisLocalWord = -1;
                _emphasisShown = 0f;
                _emphasisBloomShown = 0f;
                _emphasisGhostShown = 0f;
                _baseColour = _hudColour;
                if (_sign != null)
                {
                    _sign.SetEmphasis(0f, 0f, 0f);
                    _sign.SetEmphasisGhost(0f);
                    _sign.SetEmphasisPose(1f);
                }

                if (_brightSign != null)
                {
                    _brightSign.SetEmphasis(0f, 0f, 0f);
                    _brightSign.SetEmphasisPose(1f);
                }
            }

            if (_colour != _hudColour)
            {
                _colour = _hudColour;
                if (_sign != null && _sign.IsShown)
                {
                    _sign.SetColour(_hudColour);
                }
            }

            var bright = _mostRecent ? _recentColour : _hudColour;
            if (Mathf.Abs(_brightColour.r - bright.r) > 0.001f ||
                Mathf.Abs(_brightColour.g - bright.g) > 0.001f ||
                Mathf.Abs(_brightColour.b - bright.b) > 0.001f)
            {
                _brightColour = bright;
                if (_brightSign != null && _brightSign.IsShown)
                {
                    _brightSign.SetColour(bright);
                }
            }
        }

        /// <summary>
        /// Put back the emphasis colour and base after the emphasis colour setting is turned
        /// on again. Only colour and emphasis state change; no letter moves and no mesh is built.
        /// </summary>
        public void RestoreEmphasis(EmphasisMark emphasis, int localWord)
        {
            if (!Active || FadingGhost || !emphasis.IsEmphasised)
            {
                return;
            }

            _emphasis = emphasis;
            _emphasisFxColour = EmphasisColourFor(emphasis);
            _emphasisLocalWord = localWord;
            _emphasisShown = 0f;
            _emphasisBloomShown = 0f;
            _emphasisGhostShown = 0f;
            var accentHex = _settings != null ? _settings.EmphasisColourHexNow : PaletteCheck.EmphasisGold;
            _baseColour = Settings.ParseColour(
                PaletteCheck.ResolveEmphasisColour(emphasis.ColourHex, accentHex)) ?? _hudColour;
            _colour = _baseColour;
            // 1.161.16: emphasis colour always wins over the most-recent colour.
            _mostRecent = false;
            _brightColour = _colour;

            if (_sign != null && _sign.IsShown)
            {
                _sign.SetColour(_colour);
            }

            if (_brightSign != null && _brightSign.IsShown)
            {
                _brightSign.SetColour(_brightColour);
            }
        }

        /// <summary>
        /// Apply a new chosen emphasis colour to a word that is already emphasised. Only
        /// the colours change; nothing moves and no mesh is built.
        /// </summary>
        public void RefreshEmphasisColour()
        {
            if (!Active || FadingGhost || !_emphasis.IsEmphasised)
            {
                return;
            }

            var accentHex = _settings != null ? _settings.EmphasisColourHexNow : PaletteCheck.EmphasisGold;
            var next = Settings.ParseColour(
                PaletteCheck.ResolveEmphasisColour(_emphasis.ColourHex, accentHex)) ?? _hudColour;
            _baseColour = next;
            _colour = next;
            _brightColour = _colour;
            if (_sign != null && _sign.IsShown)
            {
                _sign.SetColour(_colour);
            }

            if (_brightSign != null && _brightSign.IsShown)
            {
                _brightSign.SetColour(_brightColour);
            }
        }

        /// <summary>
        /// Advance the one smooth emphasis swell on the shared frame clock. A hitch holds it.
        /// Only colours and alpha change here; no mesh is built or moved.
        /// </summary>
        public void UpdateEmphasis(double songTime, bool hitch, double frameSeconds)
        {
            if (!Active || !_emphasis.IsEmphasised || FadingGhost)
            {
                if (_emphasisShown > 0f || _emphasisBloomShown > 0f || _emphasisGhostShown > 0f)
                {
                    _emphasisShown = 0f;
                    _emphasisBloomShown = 0f;
                    _emphasisGhostShown = 0f;
                    if (_sign != null)
                    {
                        _sign.SetEmphasis(0f, 0f, 0f);
                        _sign.SetEmphasisGhost(0f);
                        _sign.SetEmphasisPose(1f);
                    }

                    if (_brightSign != null)
                    {
                        _brightSign.SetEmphasis(0f, 0f, 0f);
                        _brightSign.SetEmphasisPose(1f);
                    }
                }

                return;
            }

            var start = Phrase != null && _emphasisLocalWord >= 0 &&
                        _emphasisLocalWord < Phrase.WordTimes.Length
                ? Phrase.WordTimes[_emphasisLocalWord]
                : SongShowAt;
            var elapsed = songTime - start;
            // Persistent bloom for every emphasised word once its time arrives. It is a
            // material-only change, so no letter moves and no mesh is built.
            var bloomTarget = elapsed >= 0.0 ? 1.0 : 0.0;
            _emphasisBloomShown = (float)SmoothFrameClock.StepFade(_emphasisBloomShown, bloomTarget, hitch,
                frameSeconds, EmphasisEffect.LandRiseSeconds);
            // 1.161.16: the extra emphasis look. Ghost copies fade in with the word and
            // fade out when it stops; the sign gets a small centred bulge. Both are
            // cheap material values and a small centred scale on the existing pooled signs.
            var ghostTarget = elapsed >= 0.0 ? 1.0 : 0.0;
            _emphasisGhostShown = (float)SmoothFrameClock.StepFade(_emphasisGhostShown, ghostTarget, hitch,
                frameSeconds, EmphasisEffect.LandRiseSeconds);
            var bulge = (float)EmphasisEffect.Bulge(_emphasisBloomShown);
            if (_sign != null)
            {
                _sign.SetEmphasisGhost(_emphasisGhostShown);
                _sign.SetEmphasisPose(bulge);
            }

            if (_brightSign != null)
            {
                _brightSign.SetEmphasisPose(bulge);
            }

            var bloom = _emphasis.BloomGain * _emphasisBloomShown;
            if (_emphasis.Fx != EmphasisFx.None)
            {
                // File or AI effect: the same tube and halo materials, with named looks
                // (glow, dim, colour, pulse, flicker, bright tube, outline, size swell).
                var seed = _emphasisLocalWord * 31 + (int)Math.Floor(start * 7.0);
                var fxTarget = EmphasisEffect.FxLevel(_emphasis.Fx, elapsed, seed);
                var fxShown = SmoothFrameClock.StepFade(_emphasisShown, fxTarget, hitch, frameSeconds,
                    EmphasisEffect.LandRiseSeconds);
                _emphasisShown = (float)fxShown;
                var fxGain = (float)EmphasisEffect.FxGain(_emphasis.Fx, fxShown);
                var fxWhite = (float)_emphasis.GasWhiteMix;
                var fxDim = (float)EmphasisEffect.FxDim(_emphasis.Fx, fxShown);
                var fxGlow = (float)Math.Min(1.0, EmphasisEffect.FxGlow(_emphasis.Fx, fxShown) + bloom);
                var fxOutline = (float)EmphasisEffect.FxOutline(_emphasis.Fx, fxShown);
                var fxColourMix = (float)EmphasisEffect.FxColourMix(_emphasis.Fx, fxShown);
                var fxColour = _emphasisFxColour;
                if (_sign != null)
                {
                    _sign.SetEmphasisFx(fxWhite, _emphasisShown, fxGain, fxDim, fxGlow, fxOutline,
                        fxColourMix, fxColour);
                }

                if (_brightSign != null)
                {
                    _brightSign.SetEmphasisFx(fxWhite, _emphasisShown, fxGain, fxDim, fxGlow, fxOutline,
                        fxColourMix, fxColour);
                }

                return;
            }

            var target = EmphasisEffect.SwellAt(_emphasis.Kind, elapsed, _emphasis.HoldSeconds);
            var shown = SmoothFrameClock.StepFade(_emphasisShown, target, hitch, frameSeconds,
                EmphasisEffect.RiseSeconds(_emphasis.Kind));
            _emphasisShown = (float)shown;
            var gain = (float)EmphasisEffect.Gain(_emphasis.Kind, shown);
            var white = (float)_emphasis.GasWhiteMix;
            var markBloom = (float)(EmphasisEffect.MarkBloom * _emphasisBloomShown);
            if (_sign != null)
            {
                _sign.SetEmphasis(white, _emphasisShown, gain, markBloom);
            }

            if (_brightSign != null)
            {
                _brightSign.SetEmphasis(white, _emphasisShown, gain, markBloom);
            }
        }

        /// <summary>
        /// 1.161.16: send every emphasis effect back to rest when the song pauses. The word
        /// keeps its emphasis colour; the swell, bloom, bulge and ghost copies go away
        /// cleanly and never stay stuck mid-effect.
        /// </summary>
        public void SettleEmphasis()
        {
            if (_emphasisShown <= 0f && _emphasisBloomShown <= 0f && _emphasisGhostShown <= 0f)
            {
                return;
            }

            _emphasisShown = 0f;
            _emphasisBloomShown = 0f;
            _emphasisGhostShown = 0f;
            if (_sign != null)
            {
                _sign.SetEmphasis(0f, 0f, 0f);
                _sign.SetEmphasisFx(0f, 0f, 0f, 0f, 0f, 0f, 0f, Color.white);
                _sign.SetEmphasisGhost(0f);
                _sign.SetEmphasisPose(1f);
            }

            if (_brightSign != null)
            {
                _brightSign.SetEmphasis(0f, 0f, 0f);
                _brightSign.SetEmphasisFx(0f, 0f, 0f, 0f, 0f, 0f, 0f, Color.white);
                _brightSign.SetEmphasisPose(1f);
            }
        }

        /// <summary>Make the word flat and whole before it leaves its surface spot.</summary>
        public void PrepareHudMesh()
        {
            if (!Active)
            {
                return;
            }

            // 1.156.13: docked text keeps the same colour, accent and emphasis rules
            // as the world text.
            if (Curve != null && Curve.HasCurve)
            {
                Curve = null;
                RebuildLodMesh();
            }

            // 1.111.0: a docked piece shows its whole phrase, even if it docks before the
            // first letter is written. A partial base loses words such as 'with' in
            // 'Never a frown with golden brown' from the HUD gap.
            var full = string.IsNullOrEmpty(_fullText) ? 0 : _fullText.Length;
            if (ShownChars != full)
            {
                SetBase(full);
            }

            SetWriteProgress(1f);
        }

        /// <summary>
        /// 1.161.16: move a placed word by a small rigid nudge. Its letters keep their shape
        /// and stay on the same surface; the root and both sign layers follow at once.
        /// </summary>
        public void MoveRigid(Vector3 newPosition, Vector3 newTextCentre, Vector3 newCurveCentre,
            Quaternion newRotation, Vector3 newCurveRight, Vector3 newCurveUp, Vector3 newCurveNormal)
        {
            if (!Active)
            {
                return;
            }

            Position = newPosition;
            _textCentre = newTextCentre;
            _rotation = newRotation;
            if (Curve != null)
            {
                CurveSurfaceCentre = newCurveCentre;
                CurveRight = newCurveRight;
                CurveUp = newCurveUp;
                CurveNormal = newCurveNormal;
            }

            if (_root != null)
            {
                _root.transform.position = newPosition;
                _root.transform.rotation = _root.transform.parent != null
                    ? Quaternion.Inverse(_root.transform.parent.rotation) * newRotation
                    : newRotation;
            }

            var basePosition = SignOrigin(0f);
            if (_sign != null)
            {
                _sign.SetPose(basePosition, newRotation);
            }

            if (_brightSign != null)
            {
                _brightSign.SetPose(basePosition + (newRotation * Vector3.back) * _workshop.BrightLift,
                    newRotation);
            }
        }

        /// <summary>Turn a placed word so its front faces the player, without moving its spot.</summary>
        public void FacePlayer(Quaternion rotation)
        {
            if (!Active || _root == null)
            {
                return;
            }

            _rotation = rotation;
            _root.transform.localRotation = _root.transform.parent != null
                ? Quaternion.Inverse(_root.transform.parent.rotation) * rotation
                : rotation;
            var basePosition = SignOrigin(0f);
            if (_sign != null)
            {
                _sign.SetPose(basePosition, rotation);
            }

            if (_brightSign != null)
            {
                _brightSign.SetPose(basePosition + (rotation * Vector3.back) * _workshop.BrightLift, rotation);
            }
        }

        /// <summary>Remember the world pose where the slide to the dock starts.</summary>
        public void BeginDock()
        {
            if (!Active || _root == null)
            {
                return;
            }

            BeginDock(_root.transform.position, _root.transform.rotation,
                Mathf.Max(0.0001f, _root.transform.localScale.x));
        }

        /// <summary>
        /// 1.109.0: start the slide from a chosen pose. A word behind the camera or too
        /// close starts at a visible screen edge instead, so it never pops in at the HUD.
        /// </summary>
        public void BeginDock(Vector3 fromPosition, Quaternion fromRotation, float fromScale)
        {
            if (!Active || _root == null)
            {
                return;
            }

            Docked = true;
            Hud.Docked = true;
            HudPlaced = false;
            DockProgress = 0f;
            _dockFromPosition = fromPosition;
            _dockFromRotation = fromRotation;
            _dockFromScale = Mathf.Max(0.0001f, fromScale);
            _dockHasCamera = false;
        }

        /// <summary>1.156.15: the camera frame for a head-safe dock fly-in, set once per frame.</summary>
        public void SetDockCamera(Vector3 position, Vector3 forward)
        {
            _dockCameraPosition = position;
            _dockCameraForward = forward;
            _dockHasCamera = true;
        }

        /// <summary>Slide and scale the world sign to the camera-left dock pose.</summary>
        public void UpdateDock(Vector3 targetPosition, Quaternion targetRotation, float targetScale, float dt)
        {
            if (!Active || !Docked || _root == null)
            {
                return;
            }

            DockProgress = Mathf.Clamp01(DockProgress + Mathf.Max(0f, dt) /
                Mathf.Max(0.01f, (float)HudDockRules.SlideSeconds));
            ApplyDockPose(targetPosition, targetRotation, targetScale);
        }

        /// <summary>1.156.15: sync the pose at the current slide progress without advancing it.</summary>
        public void SyncDockPose(Vector3 targetPosition, Quaternion targetRotation, float targetScale)
        {
            if (!Active || !Docked || _root == null)
            {
                return;
            }

            ApplyDockPose(targetPosition, targetRotation, targetScale);
        }

        private void ApplyDockPose(Vector3 targetPosition, Quaternion targetRotation, float targetScale)
        {
            var t = (float)HudDockRules.Ease(DockProgress);
            var position = Vector3.Lerp(_dockFromPosition, targetPosition, t);
            if (_dockHasCamera)
            {
                // 1.156.15: keep the whole fly-in in front of the face. When the head turns
                // during the slide, an old start behind the face is pulled forward to the
                // near comfort depth instead of crossing through the head.
                var safe = VrRules.SafeFlyPoint(
                    new Vec3(_dockFromPosition.x, _dockFromPosition.y, _dockFromPosition.z),
                    new Vec3(targetPosition.x, targetPosition.y, targetPosition.z), t,
                    new Vec3(_dockCameraPosition.x, _dockCameraPosition.y, _dockCameraPosition.z),
                    new Vec3(_dockCameraForward.x, _dockCameraForward.y, _dockCameraForward.z),
                    HudDockRules.EdgeStartNearMetres);
                position = new Vector3((float)safe.X, (float)safe.Y, (float)safe.Z);
            }

            var rotation = Quaternion.Slerp(_dockFromRotation, targetRotation, t);
            var scale = Mathf.Lerp(_dockFromScale, Mathf.Max(0.0001f, targetScale), t);
            _root.transform.position = position;
            _root.transform.rotation = rotation;
            _root.transform.localScale = Vector3.one * scale;
            Position = position;
            _rotation = rotation;
            _textCentre = position;
            RootScale = scale;
        }

        public void Hide()
        {
            if (_sign != null)
            {
                _sign.Hide();
            }

            if (_brightSign != null)
            {
                _brightSign.Hide();
            }
        }

        public void Release()
        {
            Active = false;
            InWindow = false;
            _inView = false;
            Docked = false;
            if (_collider != null)
            {
                _collider.enabled = false;
                if (_root != null)
                {
                    _root.layer = 0;
                }
            }
            WasSeen = false;
            HudSlot = 0;
            HudRow = 0;
            FadingGhost = false;
            HudPlaced = false;
            HudViewportX = HudDockRules.CentreLeftX;
            HudViewportY = 0.5;
            HudCapShare = HudDockRules.CapShare;
            DockProgress = 0f;
            RootScale = 1f;
            LineWordStart = 0;
            LineWordEnd = 0;
            Hud.Active = false;
            Hud.Fading = false;
            Hud.Docked = false;
            Hud.Tag = null;
            Occlusion.Reset();
            NextOcclusionCheck = 0.0;
            if (_root != null)
            {
                _root.transform.localScale = Vector3.one;
            }

            Text = string.Empty;
            Phrase = null;
            _emphasis = default(EmphasisMark);
            _emphasisFxColour = Color.white;
            _emphasisLocalWord = -1;
            _emphasisShown = 0f;
            _emphasisBloomShown = 0f;
            _emphasisGhostShown = 0f;
            _mostRecent = false;
            _recentColour = Color.white;
            _brightColour = Color.white;
            Revealed = 0;
            ShownChars = 0;
            _baseChars = -1;
            _brightChars = -1;
            _brightStart = -1;
            BrightStart = 0;
            BrightCount = 0;
            LodLevel = WordLodLevel.Close;
            Lod.Reset(WordLodLevel.Close);
            LitChars = 0;
            LitWords = 0;
            if (_baseMesh != null)
            {
                _workshop.ReleaseWordMesh(_baseMesh);
                _baseMesh = null;
            }

            if (_brightMesh != null)
            {
                _workshop.ReleaseWordMesh(_brightMesh);
                _brightMesh = null;
            }

            Hide();
            _root.SetActive(false);
        }

        /// <summary>
        /// Show or hide the whole piece without retiring it. The transform and the timing
        /// stay; setting it true again brings the same words back where they were.
        /// </summary>
        public void SetInView(bool visible)
        {
            if (_inView == visible)
            {
                return;
            }

            _inView = visible;
            if (_root != null)
            {
                _root.SetActive(visible && Active);
            }
        }

        /// <summary>
        /// Free the signs, meshes and GameObjects owned by this piece. Used when the piece is
        /// discarded for good, not when it is parked in the spare list.
        /// </summary>
        public void Dispose()
        {
            Active = false;
            if (_baseMesh != null)
            {
                _workshop.ReleaseWordMesh(_baseMesh);
                _baseMesh = null;
            }

            if (_brightMesh != null)
            {
                _workshop.ReleaseWordMesh(_brightMesh);
                _brightMesh = null;
            }

            if (_sign != null)
            {
                _sign.Dispose();
                _sign = null;
            }

            if (_brightSign != null)
            {
                _brightSign.Dispose();
                _brightSign = null;
            }

            if (_root != null)
            {
                UnityEngine.Object.Destroy(_root);
            }
        }

        public bool IsAlive
        {
            get { return _root != null; }
        }

        /// <summary>
        /// True when the piece is really on screen right now: active, in view, not fading out,
        /// its root shown and some of its paint written. The current-line fallback asks this,
        /// not just whether a patch of the line exists, so turning away from the wall brings
        /// the on-screen line on.
        /// </summary>
        public bool IsShowing
        {
            get
            {
                return Active && _inView && !Fading && _root != null && _root.activeSelf &&
                       VisibleAlpha > 0.02f && _writeProgress > 0.01f;
            }
        }

        /// <summary>True while any part of the word is on screen, including its fade.</summary>
        public bool IsVisible
        {
            get { return Active && _root != null && _root.activeSelf && VisibleAlpha > 0.02f; }
        }

        /// <summary>Triangles in the base and bright meshes, for the profiler.</summary>
        public int Triangles
        {
            get
            {
                var count = 0;
                if (_baseMesh != null)
                {
                    count += _baseMesh.Triangles;
                }

                if (_brightMesh != null)
                {
                    count += _brightMesh.Triangles;
                }

                return count;
            }
        }

        /// <summary>Draw calls from the enabled sign renderers, for the profiler.</summary>
        public int DrawCalls
        {
            get
            {
                var count = 0;
                if (_sign != null && _sign.IsShown)
                {
                    count += _sign.DrawCalls;
                }

                if (_brightSign != null && _brightSign.IsShown)
                {
                    count += _brightSign.DrawCalls;
                }

                return count;
            }
        }
    }
}
