using System;
using System.Collections.Generic;
using System.Globalization;
using LiftoffLyrics.Core;
using UnityEngine;

namespace LiftoffLyrics
{
    /// <summary>
    /// A movable mouse control window: song controls, the LED look, word sizing, the debug
    /// switches and the live grading of the next word's spots. It is drawn with Unity's
    /// immediate-mode GUI and a small set of generated textures, so it needs no font asset
    /// and no scene object. The keyboard menu on Numpad 0 and every key still work beside it.
    /// </summary>
    internal sealed class MouseWindow
    {
        private const int WindowId = 1947001;

        private readonly Settings _settings;
        private readonly SettingsMenu.IHost _host;
        private readonly LyricRuntime _runtime;
        private Rect _rect = new Rect(60f, 60f, 620f, 660f);
        private Vector2 _scroll;
        private bool _stylesReady;
        private bool _sizedForScreen;
        private int _tab;
        private int _cachedFrame = -1;
        private readonly List<string> _debug = new List<string>(24);
        private readonly List<string> _grades = new List<string>(16);

        private GUIStyle _windowStyle;
        private GUIStyle _title;
        private GUIStyle _subtitle;
        private GUIStyle _section;
        private GUIStyle _label;
        private GUIStyle _big;
        private GUIStyle _muted;
        private GUIStyle _wrap;
        private GUIStyle _wrapMuted;
        private GUIStyle _value;
        private GUIStyle _button;
        private GUIStyle _buttonActive;
        private GUIStyle _accentButton;
        private GUIStyle _tabButton;
        private GUIStyle _tabOn;
        private GUIStyle _card;
        private GUIStyle _line;
        private GUIStyle _slider;
        private GUIStyle _thumb;
        private GUIStyle _scrollbar;
        private GUIStyle _scrollThumb;
        private GUIStyle _windowStyleNarrow;
        private GUIStyle _titleNarrow;
        private GUIStyle _buttonNarrow;
        private GUIStyle _buttonActiveNarrow;
        private GUIStyle _accentButtonNarrow;
        private GUIStyle _tabButtonNarrow;
        private GUIStyle _tabOnNarrow;
        private GUIStyle _cardNarrow;

        private Texture2D _windowTex;
        private Texture2D _cardTex;
        private Texture2D _buttonTex;
        private Texture2D _buttonHoverTex;
        private Texture2D _buttonDownTex;
        private Texture2D _accentTex;
        private Texture2D _accentHoverTex;
        private Texture2D _accentDownTex;
        private Texture2D _trackTex;
        private Texture2D _thumbTex;

        private static readonly Color TextColour = new Color32(232, 238, 248, 255);
        private static readonly Color MutedColour = new Color32(146, 163, 188, 255);
        private static readonly Color AccentColour = new Color32(122, 204, 255, 255);
        private static readonly Color BrightColour = new Color32(247, 250, 255, 255);

        public bool Open { get; private set; }

        public MouseWindow(Settings settings, SettingsMenu.IHost host, LyricRuntime runtime)
        {
            _settings = settings;
            _host = host;
            _runtime = runtime;
        }

        public void Toggle()
        {
            if (Open)
            {
                Close();
            }
            else
            {
                Open = true;
                _cachedFrame = -1;
            }
        }

        public void Close()
        {
            if (!Open)
            {
                return;
            }

            Open = false;
            if (_host != null)
            {
                _host.SaveConfig();
            }
        }

        /// <summary>
        /// 1.156.21: destroy every texture this window made. The styles are marked for a
        /// fresh start, so no texture object lives past plugin shutdown.
        /// </summary>
        public void Dispose()
        {
            Open = false;
            _stylesReady = false;
            DestroyTexture(ref _windowTex);
            DestroyTexture(ref _cardTex);
            DestroyTexture(ref _buttonTex);
            DestroyTexture(ref _buttonHoverTex);
            DestroyTexture(ref _buttonDownTex);
            DestroyTexture(ref _accentTex);
            DestroyTexture(ref _accentHoverTex);
            DestroyTexture(ref _accentDownTex);
            DestroyTexture(ref _trackTex);
            DestroyTexture(ref _thumbTex);
        }

        private static void DestroyTexture(ref Texture2D texture)
        {
            if (texture != null)
            {
                UnityEngine.Object.Destroy(texture);
                texture = null;
            }
        }

        public void Draw()
        {
            if (!Open || _settings == null || _host == null)
            {
                return;
            }

            EnsureStyles();
            if (!_sizedForScreen)
            {
                _sizedForScreen = true;
                // 1.119.0: on a tiny or high-DPI screen the window must still fit; the card
                // scrolls inside it. The old 420 minimum could push it off the screen.
                _rect.width = Mathf.Min(640f, Mathf.Max(120f, Screen.width - 40f));
                _rect.height = Mathf.Min(680f, Mathf.Max(120f, Screen.height - 40f));
                if (Screen.width > 0) { _rect.width = Mathf.Min(_rect.width, Screen.width); }
                if (Screen.height > 0) { _rect.height = Mathf.Min(_rect.height, Screen.height); }
                _rect.x = Mathf.Clamp(_rect.x, 0f, Mathf.Max(0f, Screen.width - _rect.width));
                _rect.y = Mathf.Clamp(_rect.y, 0f, Mathf.Max(0f, Screen.height - _rect.height));
            }

            if (_cachedFrame != Time.frameCount)
            {
                _cachedFrame = Time.frameCount;
                _debug.Clear();
                _grades.Clear();
                if (_runtime != null)
                {
                    _runtime.WindowRefreshLines(_debug, _grades);
                }
            }

            // The window and its controls use our own styles for this call only, so the
            // game's own GUI is unchanged after it returns.
            var skin = GUI.skin;
            var oldWindow = skin.window;
            var oldLabel = skin.label;
            var oldButton = skin.button;
            var oldBox = skin.box;
            var oldSlider = skin.horizontalSlider;
            var oldThumb = skin.horizontalSliderThumb;
            var oldScrollbar = skin.verticalScrollbar;
            var oldScrollThumb = skin.verticalScrollbarThumb;
            var oldScrollUp = skin.verticalScrollbarUpButton;
            var oldScrollDown = skin.verticalScrollbarDownButton;
            var normalTitle = _title;
            var normalButton = _button;
            var normalButtonActive = _buttonActive;
            var normalAccent = _accentButton;
            var normalTab = _tabButton;
            var normalTabOn = _tabOn;
            var normalCard = _card;
            try
            {
                var narrow = Narrow;
                if (narrow)
                {
                    _title = _titleNarrow;
                    _button = _buttonNarrow;
                    _buttonActive = _buttonActiveNarrow;
                    _accentButton = _accentButtonNarrow;
                    _tabButton = _tabButtonNarrow;
                    _tabOn = _tabOnNarrow;
                    _card = _cardNarrow;
                }

                var frame = narrow ? _windowStyleNarrow : _windowStyle;
                skin.window = frame;
                skin.label = _label;
                skin.button = _button;
                skin.box = _card;
                skin.horizontalSlider = _slider;
                skin.horizontalSliderThumb = _thumb;
                skin.verticalScrollbar = _scrollbar;
                skin.verticalScrollbarThumb = _scrollThumb;
                skin.verticalScrollbarUpButton = GUIStyle.none;
                skin.verticalScrollbarDownButton = GUIStyle.none;
                _rect = GUI.Window(WindowId, _rect, WindowContents, GUIContent.none, frame);
            }
            finally
            {
                _title = normalTitle;
                _button = normalButton;
                _buttonActive = normalButtonActive;
                _accentButton = normalAccent;
                _tabButton = normalTab;
                _tabOn = normalTabOn;
                _card = normalCard;
                skin.window = oldWindow;
                skin.label = oldLabel;
                skin.button = oldButton;
                skin.box = oldBox;
                skin.horizontalSlider = oldSlider;
                skin.horizontalSliderThumb = oldThumb;
                skin.verticalScrollbar = oldScrollbar;
                skin.verticalScrollbarThumb = oldScrollThumb;
                skin.verticalScrollbarUpButton = oldScrollUp;
                skin.verticalScrollbarDownButton = oldScrollDown;
            }

            _rect.x = Mathf.Clamp(_rect.x, 0f, Mathf.Max(0f, Screen.width - 120f));
            _rect.y = Mathf.Clamp(_rect.y, 0f, Mathf.Max(0f, Screen.height - 60f));
        }

        private void EnsureStyles()
        {
            if (_stylesReady)
            {
                return;
            }

            _stylesReady = true;
            _windowTex = RoundedTexture(32, 9, new Color32(15, 20, 30, 252), new Color32(52, 69, 98, 255));
            _cardTex = RoundedTexture(24, 6, new Color32(23, 31, 45, 255), new Color32(42, 56, 80, 255));
            _buttonTex = RoundedTexture(24, 6, new Color32(32, 44, 64, 255), new Color32(58, 78, 110, 255));
            _buttonHoverTex = RoundedTexture(24, 6, new Color32(43, 60, 87, 255), new Color32(82, 116, 160, 255));
            _buttonDownTex = RoundedTexture(24, 6, new Color32(33, 88, 136, 255), new Color32(88, 172, 232, 255));
            _accentTex = RoundedTexture(24, 6, new Color32(32, 104, 158, 255), new Color32(74, 166, 232, 255));
            _accentHoverTex = RoundedTexture(24, 6, new Color32(44, 133, 197, 255), new Color32(116, 199, 255, 255));
            _accentDownTex = RoundedTexture(24, 6, new Color32(24, 79, 122, 255), new Color32(68, 154, 216, 255));
            _trackTex = RoundedTexture(16, 4, new Color32(34, 45, 64, 255), new Color32(48, 63, 88, 255));
            _thumbTex = RoundedTexture(16, 4, new Color32(102, 190, 255, 255), new Color32(160, 220, 255, 255));

            _windowStyle = new GUIStyle(GUI.skin.window);
            _windowStyle.normal.background = _windowTex;
            _windowStyle.hover.background = _windowTex;
            _windowStyle.active.background = _windowTex;
            _windowStyle.focused.background = _windowTex;
            _windowStyle.border = new RectOffset(12, 12, 12, 12);
            _windowStyle.padding = new RectOffset(14, 14, 12, 12);
            _windowStyle.margin = new RectOffset(0, 0, 0, 0);
            _windowStyle.overflow = new RectOffset(0, 0, 0, 0);

            _title = LabelStyle(16, FontStyle.Bold, BrightColour, TextAnchor.MiddleLeft);
            _title.margin = new RectOffset(0, 8, 0, 0);
            _subtitle = LabelStyle(10, FontStyle.Bold, MutedColour, TextAnchor.MiddleRight);
            _big = LabelStyle(15, FontStyle.Bold, BrightColour, TextAnchor.UpperLeft);
            _big.wordWrap = true;
            _section = LabelStyle(10, FontStyle.Bold, AccentColour, TextAnchor.MiddleLeft);
            _section.margin = new RectOffset(1, 0, 8, 4);
            _label = LabelStyle(12, FontStyle.Normal, TextColour, TextAnchor.MiddleLeft);
            _muted = LabelStyle(11, FontStyle.Normal, MutedColour, TextAnchor.MiddleLeft);
            _wrap = LabelStyle(12, FontStyle.Normal, TextColour, TextAnchor.UpperLeft);
            _wrap.wordWrap = true;
            _wrapMuted = LabelStyle(11, FontStyle.Normal, MutedColour, TextAnchor.UpperLeft);
            _wrapMuted.wordWrap = true;
            _value = LabelStyle(11, FontStyle.Bold, TextColour, TextAnchor.MiddleRight);

            _button = ButtonStyle(_buttonTex, _buttonHoverTex, _buttonDownTex, TextColour);
            _buttonActive = ButtonStyle(_buttonDownTex, _accentHoverTex, _accentDownTex, BrightColour);
            _accentButton = ButtonStyle(_accentTex, _accentHoverTex, _accentDownTex, BrightColour);
            _tabButton = ButtonStyle(_cardTex, _buttonHoverTex, _buttonDownTex, MutedColour);
            _tabOn = ButtonStyle(_accentTex, _accentHoverTex, _accentDownTex, BrightColour);
            _tabButton.margin = new RectOffset(2, 2, 2, 2);
            _tabOn.margin = new RectOffset(2, 2, 2, 2);
            _tabOn.fontSize = 12;
            _tabButton.fontSize = 12;

            _card = new GUIStyle(GUI.skin.box);
            _card.normal.background = _cardTex;
            _card.border = new RectOffset(10, 10, 10, 10);
            _card.padding = new RectOffset(14, 14, 8, 12);
            _card.margin = new RectOffset(0, 0, 8, 8);

            // Narrow copies keep every label, button and key hint inside a 120 px window.
            _windowStyleNarrow = new GUIStyle(_windowStyle);
            _windowStyleNarrow.border = new RectOffset(8, 8, 8, 8);
            _windowStyleNarrow.padding = new RectOffset(6, 6, 6, 6);
            _titleNarrow = new GUIStyle(_title);
            _titleNarrow.fontSize = 13;
            _buttonNarrow = new GUIStyle(_button);
            _buttonNarrow.padding = new RectOffset(3, 3, 4, 4);
            _buttonNarrow.margin = new RectOffset(1, 1, 1, 1);
            _buttonNarrow.fontSize = 10;
            _buttonActiveNarrow = new GUIStyle(_buttonNarrow);
            _buttonActiveNarrow.normal.background = _buttonDownTex;
            _buttonActiveNarrow.hover.background = _accentHoverTex;
            _buttonActiveNarrow.active.background = _accentDownTex;
            _buttonActiveNarrow.focused.background = _buttonDownTex;
            _buttonActiveNarrow.normal.textColor = BrightColour;
            _buttonActiveNarrow.focused.textColor = BrightColour;
            _accentButtonNarrow = new GUIStyle(_buttonNarrow);
            _accentButtonNarrow.normal.background = _accentTex;
            _accentButtonNarrow.hover.background = _accentHoverTex;
            _accentButtonNarrow.active.background = _accentDownTex;
            _accentButtonNarrow.focused.background = _accentTex;
            _accentButtonNarrow.normal.textColor = BrightColour;
            _accentButtonNarrow.focused.textColor = BrightColour;
            _tabButtonNarrow = new GUIStyle(_tabButton);
            _tabButtonNarrow.padding = new RectOffset(2, 2, 3, 3);
            _tabButtonNarrow.margin = new RectOffset(1, 1, 1, 1);
            _tabButtonNarrow.fontSize = 10;
            _tabOnNarrow = new GUIStyle(_tabButtonNarrow);
            _tabOnNarrow.normal.background = _accentTex;
            _tabOnNarrow.hover.background = _accentHoverTex;
            _tabOnNarrow.active.background = _accentDownTex;
            _tabOnNarrow.focused.background = _accentTex;
            _tabOnNarrow.normal.textColor = BrightColour;
            _tabOnNarrow.focused.textColor = BrightColour;
            _cardNarrow = new GUIStyle(_card);
            _cardNarrow.border = new RectOffset(6, 6, 6, 6);
            _cardNarrow.padding = new RectOffset(6, 6, 6, 8);
            _cardNarrow.margin = new RectOffset(0, 0, 4, 4);

            _line = LabelStyle(1, FontStyle.Normal, new Color32(0, 0, 0, 0), TextAnchor.MiddleCenter);
            _line.normal.background = _trackTex;
            _line.fixedHeight = 1f;
            _line.margin = new RectOffset(0, 0, 6, 6);

            _slider = new GUIStyle(GUI.skin.horizontalSlider);
            _slider.normal.background = _trackTex;
            _slider.hover.background = _trackTex;
            _slider.active.background = _trackTex;
            _slider.focused.background = _trackTex;
            _slider.border = new RectOffset(4, 4, 4, 4);
            _slider.margin = new RectOffset(6, 6, 10, 10);
            _slider.fixedHeight = 8f;

            _thumb = new GUIStyle(GUI.skin.horizontalSliderThumb);
            _thumb.normal.background = _thumbTex;
            _thumb.hover.background = _thumbTex;
            _thumb.active.background = _thumbTex;
            _thumb.focused.background = _thumbTex;
            _thumb.border = new RectOffset(4, 4, 4, 4);
            _thumb.fixedWidth = 12f;
            _thumb.fixedHeight = 16f;

            _scrollbar = new GUIStyle(GUI.skin.verticalScrollbar);
            _scrollbar.normal.background = _trackTex;
            _scrollbar.fixedWidth = 10f;
            _scrollbar.border = new RectOffset(3, 3, 3, 3);
            _scrollThumb = new GUIStyle(GUI.skin.verticalScrollbarThumb);
            _scrollThumb.normal.background = _thumbTex;
            _scrollThumb.hover.background = _thumbTex;
            _scrollThumb.active.background = _thumbTex;
            _scrollThumb.fixedWidth = 8f;
            _scrollThumb.border = new RectOffset(3, 3, 3, 3);
        }

        private static GUIStyle LabelStyle(int size, FontStyle fontStyle, Color colour, TextAnchor anchor)
        {
            var style = new GUIStyle(GUI.skin.label);
            style.fontSize = size;
            style.fontStyle = fontStyle;
            style.alignment = anchor;
            style.wordWrap = false;
            style.richText = false;
            style.normal.textColor = colour;
            style.hover.textColor = colour;
            style.active.textColor = colour;
            style.focused.textColor = colour;
            style.padding = new RectOffset(0, 0, 1, 1);
            style.margin = new RectOffset(0, 0, 2, 2);
            return style;
        }

        private static GUIStyle ButtonStyle(Texture2D normal, Texture2D hover, Texture2D active, Color text)
        {
            var style = new GUIStyle(GUI.skin.button);
            style.normal.background = normal;
            style.normal.textColor = text;
            style.hover.background = hover;
            style.hover.textColor = BrightColour;
            style.active.background = active;
            style.active.textColor = BrightColour;
            style.focused.background = normal;
            style.focused.textColor = text;
            style.border = new RectOffset(8, 8, 8, 8);
            style.padding = new RectOffset(10, 10, 6, 6);
            style.margin = new RectOffset(3, 3, 3, 3);
            style.fontSize = 12;
            style.fontStyle = FontStyle.Bold;
            style.alignment = TextAnchor.MiddleCenter;
            return style;
        }

        private static Texture2D RoundedTexture(int size, int radius, Color fill, Color border)
        {
            var texture = new Texture2D(size, size, TextureFormat.RGBA32, false);
            texture.name = "LiftoffLyricsControlWindow";
            texture.wrapMode = TextureWrapMode.Clamp;
            texture.filterMode = FilterMode.Bilinear;
            texture.hideFlags = HideFlags.HideAndDontSave;
            var pixels = new Color[size * size];
            var half = size * 0.5f;
            for (var y = 0; y < size; y++)
            {
                for (var x = 0; x < size; x++)
                {
                    var qx = Mathf.Abs(x + 0.5f - half) - (half - radius);
                    var qy = Mathf.Abs(y + 0.5f - half) - (half - radius);
                    var outside = Mathf.Sqrt(Mathf.Max(qx, 0f) * Mathf.Max(qx, 0f) +
                                             Mathf.Max(qy, 0f) * Mathf.Max(qy, 0f));
                    var inside = Mathf.Min(Mathf.Max(qx, qy), 0f);
                    var distance = outside + inside - radius;
                    var alpha = Mathf.Clamp01(0.5f - distance);
                    var pixel = distance > -1.6f ? border : fill;
                    pixel.a *= alpha;
                    pixels[y * size + x] = pixel;
                }
            }

            texture.SetPixels(pixels);
            texture.Apply();
            return texture;
        }

        private void WindowContents(int id)
        {
            var close = false;
            GUILayout.BeginVertical(GUILayout.ExpandHeight(true));
            try
            {
                DrawHeader(ref close);
                DrawTabs();
                DrawCard();
                DrawFooter(ref close);
            }
            finally
            {
                GUILayout.EndVertical();
            }

            if (close)
            {
                Close();
            }

            GUI.DragWindow(new Rect(0f, 0f, Mathf.Max(0f, _rect.width - 44f), 32f));
        }

        private void DrawHeader(ref bool close)
        {
            GUILayout.BeginHorizontal(GUILayout.Height(30f));
            GUILayout.Label(ControlWindowLayout.HeaderTitle(_rect.width), _title);
            if (ControlWindowLayout.ShowHeaderExtras(_rect.width))
            {
                GUILayout.Label("CONTROL", _subtitle);
                GUILayout.FlexibleSpace();
                GUILayout.Label("v" + Plugin.PluginVersion, _muted);
                GUILayout.Space(6f);
            }
            else
            {
                GUILayout.FlexibleSpace();
            }

            if (GUILayout.Button("X", _button, GUILayout.Width(28f), GUILayout.Height(22f)))
            {
                close = true;
            }

            GUILayout.EndHorizontal();
            GUILayout.Box(GUIContent.none, _line, GUILayout.Height(1f), GUILayout.ExpandWidth(true));
        }

        private void DrawTabs()
        {
            if (Narrow)
            {
                // Two short rows, so every tab name fits at 120 px and on high DPI screens.
                GUILayout.BeginHorizontal();
                Tab(0, "Song");
                Tab(1, "Look");
                GUILayout.EndHorizontal();
                GUILayout.BeginHorizontal();
                Tab(2, "Words");
                Tab(3, "Debug");
                GUILayout.EndHorizontal();
                return;
            }

            GUILayout.BeginHorizontal(GUILayout.Height(34f));
            Tab(0, "Song");
            Tab(1, "Look");
            Tab(2, "Words");
            Tab(3, "Debug");
            GUILayout.EndHorizontal();
        }

        private void Tab(int index, string name)
        {
            if (GUILayout.Button(name, _tab == index ? _tabOn : _tabButton, GUILayout.Height(30f),
                    GUILayout.ExpandWidth(true)))
            {
                _tab = index;
                _scroll = Vector2.zero;
            }
        }

        private void DrawCard()
        {
            GUILayout.BeginVertical(_card, GUILayout.ExpandHeight(true));
            _scroll = GUILayout.BeginScrollView(_scroll, false, true, GUILayout.ExpandHeight(true));
            try
            {
                switch (_tab)
                {
                    case 1:
                        DrawLook();
                        break;
                    case 2:
                        DrawWords();
                        break;
                    case 3:
                        DrawDebug();
                        break;
                    default:
                        DrawSong();
                        break;
                }
            }
            finally
            {
                GUILayout.EndScrollView();
                GUILayout.EndVertical();
            }
        }

        private void DrawFooter(ref bool close)
        {
            var key = _settings.KeyControlWindow.Value.ToString();
            if (Narrow)
            {
                GUILayout.Label(ControlWindowLayout.FooterHint(key, _rect.width), _wrapMuted);
                if (GUILayout.Button(ControlWindowLayout.CloseButtonText(_rect.width), _accentButton,
                        GUILayout.Width(ControlWindowLayout.CloseButtonWidth(_rect.width)),
                        GUILayout.Height(30f)))
                {
                    close = true;
                }

                return;
            }

            GUILayout.BeginHorizontal(GUILayout.Height(34f));
            GUILayout.Label(ControlWindowLayout.FooterHint(key, _rect.width), _muted);
            GUILayout.FlexibleSpace();
            if (GUILayout.Button(ControlWindowLayout.CloseButtonText(_rect.width), _accentButton,
                    GUILayout.Width(ControlWindowLayout.CloseButtonWidth(_rect.width)),
                    GUILayout.Height(30f)))
            {
                close = true;
            }

            GUILayout.EndHorizontal();
        }

        private void DrawSong()
        {
            Section("FIRST RUN");
            GUILayout.Label(UserMessages.Clean(_host.FirstRunLine, 180), _wrapMuted);
            GUILayout.Space(8f);
            Section("NOW PLAYING");
            // 1.119.0: long or emoji titles are shortened cleanly so they never spill over
            // the buttons or the window edge.
            GUILayout.Label(UserMessages.Clean(_host.SongName, 60), _big);
            GUILayout.Label("Playlist: " + UserMessages.Clean(_host.PlaylistName, 60), _wrapMuted);
            GUILayout.Label("Player: " + _host.MusicState, _wrap);
            GUILayout.Space(8f);

            BeginRow();
            if (GUILayout.Button("Play / Pause", _accentButton, GUILayout.Height(34f)))
            {
                _host.ToggleMusic();
                _host.Changed("Music");
            }

            if (GUILayout.Button("Previous", _button, GUILayout.Height(34f)))
            {
                _host.PreviousSong();
                _host.Changed("Previous song");
            }

            if (GUILayout.Button("Next", _button, GUILayout.Height(34f)))
            {
                _host.NextSong();
                _host.Changed("Next song");
            }

            if (GUILayout.Button("Next playlist", _button, GUILayout.Height(34f)))
            {
                _host.NextPlaylist();
                _host.Changed("Playlist");
            }

            EndRow();
            BeginRow();
            if (GUILayout.Button("Tap the beat", _button, GUILayout.Height(32f)) && _runtime != null)
            {
                _runtime.WindowTapBeat();
            }

            if (GUILayout.Button("Song list", _button, GUILayout.Height(32f)) && _runtime != null)
            {
                _runtime.WindowOpenSongList();
            }

            EndRow();

            GUILayout.Space(8f);
            Section("OFFSET (THIS SONG)");
            var offset = _runtime != null ? _runtime.WindowOffsetLabel : "0.0 s";
            var timing = _runtime != null ? _runtime.WindowTimingLabel : "-";
            GUILayout.Label("Offset: " + offset, _big);
            GUILayout.Label("Timing: " + timing, _big);
            GUILayout.Label("Positive = words later, negative = earlier. Saved timing is kept for " +
                            "this recording in LyricOffsets.txt.", _wrapMuted);
            GUILayout.Space(4f);
            if (GUILayout.Button("Align first line to now", _accentButton, GUILayout.Height(32f)) &&
                _runtime != null)
            {
                _runtime.WindowAlignFirstLine();
            }

            GUILayout.Label("Press or click once as the first sung line starts when the audio has " +
                            "an extra intro.", _wrapMuted);
            BeginRow();
            if (GUILayout.Button("1.0 s earlier", _button, GUILayout.Height(32f)) && _runtime != null)
            {
                _runtime.WindowNudge(-1.0);
            }

            if (GUILayout.Button("0.1 s earlier", _button, GUILayout.Height(32f)) && _runtime != null)
            {
                _runtime.WindowNudge(-0.1);
            }

            if (GUILayout.Button("0.1 s later", _button, GUILayout.Height(32f)) && _runtime != null)
            {
                _runtime.WindowNudge(0.1);
            }

            if (GUILayout.Button("1.0 s later", _button, GUILayout.Height(32f)) && _runtime != null)
            {
                _runtime.WindowNudge(1.0);
            }

            EndRow();
            BeginRow();
            if (GUILayout.Button("Save offset for this recording", _accentButton, GUILayout.Height(32f)) &&
                _runtime != null)
            {
                _runtime.WindowSaveOffset();
            }

            if (GUILayout.Button("Reset to 0.0 s", _button, GUILayout.Height(32f)) && _runtime != null)
            {
                _runtime.WindowForgetOffset();
            }

            EndRow();
            GUILayout.Label("Status: " + UserMessages.Clean(
                    _runtime != null ? _runtime.WindowOffsetStatus : "no song yet", 100),
                _wrapMuted);

            GUILayout.Space(8f);
            Section("WORDS");
            GUILayout.Label("Words appear in the world as 3D signs, following the song " +
                            "playing in the player or browser.", _wrapMuted);
            GUILayout.Space(4f);
            if (GUILayout.Button("Line colour: " + _host.ColourName, _button,
                    GUILayout.Height(32f)))
            {
                _host.CycleColour();
            }
        }

        private void DrawLook()
        {
            Section("WORD STYLE");
            GUILayout.Label(_host.StyleName, _big);
            if (GUILayout.Button("Next word style (F6)", _button, GUILayout.Height(32f)))
            {
                _host.CycleStyle();
                _host.Changed("Style " + _host.StyleName.Replace(" (no words)", string.Empty));
            }

            GUILayout.Space(6f);
            Section("COLOUR & SIZE");
            if (GUILayout.Button("Line colour: " + _host.ColourName, _button, GUILayout.Height(32f)))
            {
                _host.CycleColour();
            }

            if (GUILayout.Button("Word size: " + _host.PresetName, _button, GUILayout.Height(32f)))
            {
                _host.CyclePreset();
                _host.Changed("Preset");
            }

            GUILayout.Label("Palette: " + (_runtime != null ? _runtime.WindowPalette : _settings.Palette.Value),
                _wrapMuted);
            GUILayout.Label("Fit box: " +
                            Format(_runtime != null ? _runtime.WindowFitBox : _settings.MaxBlockWidth.Value, "0.00") +
                            " m   Song look: " +
                            (_runtime != null && _runtime.WindowSongLookSaved
                                ? "saved for this song"
                                : "no saved look; start preset"), _wrapMuted);
            var emphasisOn = _runtime != null ? _runtime.WindowEmphasis : _settings.EmphasisColour.Value;
            if (GUILayout.Button("Accent colour, gold: " + OnOff(emphasisOn),
                    emphasisOn ? _buttonActive : _button, GUILayout.Height(32f)))
            {
                _settings.EmphasisColour.Value = !_settings.EmphasisColour.Value;
                _host.Changed("Emphasis colour " + OnOff(_settings.EmphasisColour.Value));
                if (_runtime != null)
                {
                    _runtime.WindowEmphasisChanged();
                    _runtime.WindowRefreshTextLook();
                }
            }

            var recentOn = _runtime != null ? _runtime.WindowRecent : _settings.MostRecentColour.Value;
            if (GUILayout.Button("Recent word colour: " + OnOff(recentOn),
                    recentOn ? _buttonActive : _button, GUILayout.Height(32f)))
            {
                _settings.MostRecentColour.Value = !_settings.MostRecentColour.Value;
                _host.Changed("Most recent word colour " + OnOff(_settings.MostRecentColour.Value));
                if (_runtime != null)
                {
                    _runtime.WindowRecentChanged();
                    _runtime.WindowRefreshTextLook();
                }
            }


            Section("LED LOOK");
            if (GUILayout.Button("Look quality: " + _settings.NeonLookQualityName.Value,
                    _button, GUILayout.Height(32f)))
            {
                NeonLookQuality kind;
                if (!NeonLookProfiles.TryParse(_settings.NeonLookQualityName.Value, out kind))
                {
                    kind = NeonLookQuality.Normal;
                }

                kind = (NeonLookQuality)(((int)kind + 1) % 3);
                _settings.NeonLookQualityName.Value = NeonLookProfiles.For(kind).Name;
                _host.Changed("Neon look quality " + _settings.NeonLookQualityName.Value);
            }

            BeginRow();
            if (GUILayout.Button("Backing plate: " + OnOff(_settings.NeonPlate.Value),
                    _settings.NeonPlate.Value ? _buttonActive : _button, GUILayout.Height(32f)))
            {
                _settings.NeonPlate.Value = !_settings.NeonPlate.Value;
                _host.Changed("Neon backing plate " + OnOff(_settings.NeonPlate.Value));
            }

            if (GUILayout.Button("Shadow and spill: " + OnOff(_settings.NeonShadow.Value),
                    _settings.NeonShadow.Value ? _buttonActive : _button, GUILayout.Height(32f)))
            {
                _settings.NeonShadow.Value = !_settings.NeonShadow.Value;
                _host.Changed("Neon shadow " + OnOff(_settings.NeonShadow.Value));
            }

            EndRow();

            var tube = SliderRow("Tube thickness", _settings.NeonTubeThickness.Value, 0.012f, 0.060f,
                "0.000", string.Empty);
            if (Mathf.Abs(tube - _settings.NeonTubeThickness.Value) > 0.0015f)
            {
                _settings.NeonTubeThickness.Value = Mathf.Round(tube * 1000f) / 1000f;
                _host.Changed("Neon tube thickness " +
                              Format(_settings.NeonTubeThickness.Value, "0.000"));
            }

            var glow = SliderRow("Glow strength", _settings.NeonGlowStrength.Value, 0f, 2f,
                "0.00", string.Empty);
            if (Mathf.Abs(glow - _settings.NeonGlowStrength.Value) > 0.02f)
            {
                _settings.NeonGlowStrength.Value = Mathf.Round(glow * 100f) / 100f;
                _host.Changed("Neon glow strength " +
                              Format(_settings.NeonGlowStrength.Value, "0.00"));
            }
        }

        private void DrawWords()
        {
            Section("WORDS ON THE LEVEL");
            var height = SliderRow("Word height", _settings.WordHeight.Value, 0.10f, 1.20f,
                "0.00", " m");
            if (Mathf.Abs(height - _settings.WordHeight.Value) > 0.005f)
            {
                _settings.WordHeight.Value = Mathf.Round(height * 100f) / 100f;
                if (_runtime != null)
                {
                    _runtime.WindowWordHeightChanged();
                }

                _host.Changed("Word height " + Format(_settings.WordHeight.Value, "0.00") + " m");
            }

            var visible = Mathf.RoundToInt(SliderRow("Max visible words (1 to 24)",
                _settings.MaxVisibleWords.Value, 1f, 24f, "0", string.Empty));
            if (visible != _settings.MaxVisibleWords.Value)
            {
                _settings.MaxVisibleWords.Value = visible;
                _host.Changed("Max visible words " + visible);
            }

            var distance = SliderRow("Max search distance", _settings.MaxDistance.Value, 1f, 350f,
                "0", " m");
            if (Mathf.Abs(distance - _settings.MaxDistance.Value) > 1f)
            {
                _settings.MaxDistance.Value = Mathf.Round(distance);
                if (_runtime != null)
                {
                    _runtime.WindowMaxDistanceChanged();
                }

                _host.Changed("Max distance " + Format(_settings.MaxDistance.Value, "0") + " m");
            }

            var fade = SliderRow("Fade out", _settings.FadeSeconds.Value, 0.05f, 3f,
                "0.00", " s");
            if (Mathf.Abs(fade - _settings.FadeSeconds.Value) > 0.02f)
            {
                _settings.FadeSeconds.Value = Mathf.Round(fade * 100f) / 100f;
                _host.Changed("Fade out " + Format(_settings.FadeSeconds.Value, "0.00") + " s");
            }

            BeginRow();
            if (GUILayout.Button("HUD docking: " + OnOff(_settings.HudDocking.Value),
                    _settings.HudDocking.Value ? _buttonActive : _button, GUILayout.Height(32f)))
            {
                _settings.HudDocking.Value = !_settings.HudDocking.Value;
                _host.Changed("HUD docking " + OnOff(_settings.HudDocking.Value));
            }

            if (GUILayout.Button("Occlusion docking: " + OnOff(_settings.HudOcclusionDocking.Value),
                    _settings.HudOcclusionDocking.Value ? _buttonActive : _button, GUILayout.Height(32f)))
            {
                _settings.HudOcclusionDocking.Value = !_settings.HudOcclusionDocking.Value;
                _host.Changed("Occlusion docking " + OnOff(_settings.HudOcclusionDocking.Value));
            }

            EndRow();
            if (GUILayout.Button("Timing memory (on or off): " + OnOff(_settings.RememberTiming.Value),
                    _settings.RememberTiming.Value ? _buttonActive : _button, GUILayout.Height(32f)))
            {
                _settings.RememberTiming.Value = !_settings.RememberTiming.Value;
                _host.Changed("Timing memory " + OnOff(_settings.RememberTiming.Value));
            }

            BeginRow();
            if (GUILayout.Button("Words per cue (1 to 6): " + _settings.CueWords.Value.ToString(),
                    _button, GUILayout.Height(32f)))
            {
                _settings.CueWords.Value = ControlSettings.NextCueWords(_settings.CueWords.Value);
                _host.Changed("A cue is " + _settings.CueWords.Value +
                              (_settings.CueWords.Value == 1 ? " word." : " words."));
            }

            if (GUILayout.Button("Max characters per cue (6 to 40): " + _settings.CueChars.Value.ToString(),
                    _button, GUILayout.Height(32f)))
            {
                _settings.CueChars.Value = ControlSettings.NextCueChars(_settings.CueChars.Value);
                _host.Changed("A cue stops at " + _settings.CueChars.Value + " characters.");
            }

            EndRow();
            if (GUILayout.Button("Word stay (shortest 0.3-3.0, longest 1.0-8.0 s): " +
                                 Format(_settings.DwellShortest.Value, "0.0") +
                                 " - " + Format(_settings.DwellLongest.Value, "0.0") + " s",
                    _button, GUILayout.Height(32f)))
            {
                double shortest;
                double longest;
                if (ControlSettings.TryParseDwellPair(ControlSettings.NextDwellPair(
                        _settings.DwellShortest.Value, _settings.DwellLongest.Value), out shortest,
                        out longest))
                {
                    _settings.DwellShortest.Value = (float)shortest;
                    _settings.DwellLongest.Value = (float)longest;
                    _host.Changed("A word piece stays " + Format(_settings.DwellShortest.Value, "0.0") +
                                  " - " + Format(_settings.DwellLongest.Value, "0.0") + " s.");
                }
            }

            Section("SPAWNING");
            GUILayout.Label("New words go to the free spot nearest the centre of your view, " +
                            "within the search distance. A spot is free again after its word has faded out.", _wrapMuted);
        }

        private void DrawDebug()
        {
            Section("DEBUG SWITCHES");
            GUILayout.Label("F10 opens the placement self-test and writes logs\\report.txt. Close it with F10 or Esc.", _wrapMuted);
            Section("TOOL KEYS");
            GUILayout.Label("Write the first run report: " + ToolKey(_settings, _settings != null ? _settings.KeyReport.Value : KeyCode.F7), _muted);
            GUILayout.Label("Run the 12 second demo proof: " + ToolKey(_settings, _settings != null ? _settings.KeyProof.Value : KeyCode.KeypadPeriod), _muted);
            GUILayout.Label("All words off and on (cost meter): " + ToolKey(_settings, _settings != null ? _settings.KeyWordsToggle.Value : KeyCode.KeypadEquals), _muted);
            GUILayout.Label("The placement debug overlay: " + ToolKey(_settings, _settings != null ? _settings.KeyPlacementDebug.Value : KeyCode.F9), _muted);
            GUILayout.Label("The placement self-test screen: " + ToolKey(_settings, _settings != null ? _settings.KeySelfTest.Value : KeyCode.F10), _muted);
            BeginRow();
            if (GUILayout.Button("Diagnostic panel: " +
                                 (_runtime != null && _runtime.WindowPanelOn ? "on" : "off"),
                    _runtime != null && _runtime.WindowPanelOn ? _buttonActive : _button,
                    GUILayout.Height(32f)))
            {
                _host.TogglePanel();
            }

            if (GUILayout.Button("Placement overlay: " +
                                 (_runtime != null && _runtime.WindowPlacementDebugOn ? "on" : "off"),
                    _runtime != null && _runtime.WindowPlacementDebugOn ? _buttonActive : _button,
                    GUILayout.Height(32f)))
            {
                if (_runtime != null)
                {
                    _runtime.WindowTogglePlacementDebug();
                }
            }

            EndRow();

            BeginRow();
            if (GUILayout.Button("Diagnostic log: " +
                                 (_runtime != null && _runtime.WindowDiagnosticLogOn ? "on" : "off"),
                    _runtime != null && _runtime.WindowDiagnosticLogOn ? _buttonActive : _button,
                    GUILayout.Height(32f)))
            {
                if (_runtime != null)
                {
                    _runtime.WindowToggleDiagnosticLog();
                }
            }

            GUILayout.Label("Diagnostic log adds detail for " + LogPolicy.DiagnosticSeconds +
                            " s, then turns itself off.", _wrapMuted);
            EndRow();

            BeginRow();
            if (GUILayout.Button("Ghost line: " +
                                 (_runtime != null && _runtime.WindowGhostOn ? "on" : "off"),
                    _runtime != null && _runtime.WindowGhostOn ? _buttonActive : _button,
                    GUILayout.Height(32f)))
            {
                if (_runtime != null)
                {
                    _runtime.WindowToggleGhost();
                }
            }

            if (GUILayout.Button("Placement self-test", _button, GUILayout.Height(32f)))
            {
                if (_runtime != null)
                {
                    _runtime.WindowToggleSelfTest();
                }
            }

            EndRow();

            BeginRow();
            if (GUILayout.Button("Gate words: " +
                                 (_runtime != null && _runtime.WindowMidairOn ? "on" : "off"),
                    _runtime != null && _runtime.WindowMidairOn ? _buttonActive : _button,
                    GUILayout.Height(32f)))
            {
                if (_runtime != null)
                {
                    _runtime.WindowToggleMidair();
                }
            }

            if (GUILayout.Button("On-screen lyrics: " +
                                 (_runtime != null && _runtime.WindowOsdOn ? "on" : "off"),
                    _runtime != null && _runtime.WindowOsdOn ? _buttonActive : _button,
                    GUILayout.Height(32f)))
            {
                if (_runtime != null)
                {
                    _runtime.WindowToggleOsd();
                }
            }

            EndRow();

            BeginRow();
            if (GUILayout.Button("Reset all settings to defaults", _button, GUILayout.Height(32f)))
            {
                if (_runtime != null)
                {
                    _runtime.WindowResetSettings();
                }
            }

            EndRow();

            Section("STATUS");
            if (_debug.Count == 0)
            {
                GUILayout.Label("No status yet.", _muted);
            }
            else
            {
                for (var i = 0; i < _debug.Count; i++)
                {
                    GUILayout.Label(_debug[i], _wrap);
                }
            }

            GUILayout.Space(4f);
            Section("RANKED SPOTS FOR THE NEXT WORDS");
            if (_grades.Count == 0)
            {
                GUILayout.Label("No ranked spots yet.", _muted);
            }
            else
            {
                for (var i = 0; i < _grades.Count; i++)
                {
                    GUILayout.Label(_grades[i], _wrapMuted);
                }
            }

            // A little tail room so the last line scrolls clear of the card edge.
            GUILayout.Space(8f);
        }

        private static string ToolKey(Settings settings, KeyCode key)
        {
            if (key == KeyCode.KeypadPeriod)
            {
                return "Numpad .";
            }

            if (key == KeyCode.KeypadEquals)
            {
                return "Numpad =";
            }

            return key.ToString();
        }

        private float SliderRow(string name, float value, float min, float max, string format,
            string unit)
        {
            if (Narrow)
            {
                GUILayout.Label(name + ": " + Format(value, format) + unit, _wrap);
                var narrowResult = GUILayout.HorizontalSlider(value, min, max, GUILayout.Height(18f),
                    GUILayout.ExpandWidth(true));
                GUILayout.Space(4f);
                return narrowResult;
            }

            GUILayout.BeginHorizontal();
            GUILayout.Label(name, _label, GUILayout.Width(160f));
            var result = GUILayout.HorizontalSlider(value, min, max, GUILayout.Height(18f),
                GUILayout.ExpandWidth(true));
            GUILayout.Label(Format(result, format) + unit, _value, GUILayout.Width(68f));
            GUILayout.EndHorizontal();
            return result;
        }

        private bool Narrow
        {
            get { return ControlWindowLayout.IsNarrow(_rect.width); }
        }

        private void BeginRow()
        {
            if (Narrow)
            {
                GUILayout.BeginVertical();
            }
            else
            {
                GUILayout.BeginHorizontal();
            }
        }

        private void EndRow()
        {
            if (Narrow)
            {
                GUILayout.EndVertical();
            }
            else
            {
                GUILayout.EndHorizontal();
            }
        }

        private static string Format(float value, string format)
        {
            return value.ToString(format, CultureInfo.InvariantCulture);
        }

        private static string OnOff(bool value)
        {
            return value ? "on" : "off";
        }

        private void Section(string text)
        {
            GUILayout.Label(text, _section);
        }
    }
}
