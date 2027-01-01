using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Globalization;
using System.IO;
using System.Text;
using System.Threading;
using System.Windows.Forms;
using LiftoffLyrics.Core;
using Microsoft.Win32;
using Timer = System.Windows.Forms.Timer;

namespace LiftoffLyrics.Desktop
{
    /// <summary>
    /// The desktop control window. Plain groups and labels; the mod and this app share
    /// ControlProtocol, so a missing or half-written file changes nothing.
    /// </summary>
    internal sealed class MainForm : Form
    {
        private const double PollMilliseconds = 250.0;
        private readonly bool _pluginFound;
        private readonly string _pathMessage;
        private readonly string _pluginFolder;
        private readonly string _controlFolder;
        private readonly string _commandsFolder;
        private readonly string _statusPath;
        private readonly string _reportPath;
        private readonly ControlAppConnectionGate _connectionGate = new ControlAppConnectionGate();
        private readonly ControlAppPresence _presence;
        private readonly Timer _timer = new Timer();
        private readonly List<Control> _inputs = new List<Control>(32);
        private readonly CultureInfo _inv = CultureInfo.InvariantCulture;

        private bool _connected;
        private bool _updating;
        private long _commandCounter;
        private ControlStatus _lastStatus;

        private Label _lblGame;
        private Label _lblVersion;
        private Label _lblSong;
        private Label _lblSource;
        private Label _lblTime;
        private Label _lblWatcher;
        private Label _lblLyric;
        private Label _lblTiming;
        private Label _lblFirstRun;
        private Label _lblMessage;
        private Label _lblOffset;
        private Label _lblOffsetStatus;
        private Label _lblOffsetHint;
        private Label _lblColour;
        private Label _lblPreset;
        private Label _lblLookInfo;
        private Label _lblFooter;
        private string _statusErrorText = string.Empty;
        private string _noticeShownSignature = string.Empty;

        private NumericUpDown _numTube;
        private NumericUpDown _numGlow;
        private NumericUpDown _numWordHeight;
        private NumericUpDown _numVisible;
        private NumericUpDown _numDistance;
        private NumericUpDown _numFade;
        private ComboBox _cmbLookQuality;
        private ComboBox _cmbStyle;
        private ComboBox _cmbSignStyle;
        private CheckBox _chkPlate;
        private CheckBox _chkShadow;
        private CheckBox _chkHud;
        private CheckBox _chkOcclusion;
        private CheckBox _chkEmphasis;
        private CheckBox _chkRecent;
        private CheckBox _chkEmphasisRecent;
        private Button _btnEmphasisColour;
        private Button _btnRecentColour;
        private CheckBox _chkAiEmphasis;
        private CheckBox _chkAiAuto;
        private CheckBox _chkRememberSpots;
        private CheckBox _chkNextLinePreview;
        private CheckBox _chkRememberSongLook;
        private CheckBox _chkNudgeLine;
        private CheckBox _chkKeepCentreClear;
        private CheckBox _chkQuietWhilePaused;
        private CheckBox _chkHoldFinishedLines;
        private CheckBox _chkRealBloom;
        private CheckBox _chkGameNeon;
        private CheckBox _chkSteepTightWalls;
        private Label _lblAiStatus;
        private TextBox _txtGroqKey;
        private Label _lblGroqStatus;
        private Label _lblDataStatus;
        private DataGridView _gridStoredSongs;
        private Button _btnClearAllStored;
        private Label _lblStoredStatus;
        private List<StoredSongEntry> _storedSongs = new List<StoredSongEntry>();
        private CheckBox _chkTricks;
        private CheckBox _chkDebugPanel;
        private CheckBox _chkDiagnosticLog;
        private CheckBox _chkPlacement;
        private CheckBox _chkGhost;
        private CheckBox _chkGates;
        private CheckBox _chkOsd;
        private CheckBox _chkRememberTiming;
        private NumericUpDown _numCueWords;
        private NumericUpDown _numCueChars;
        private Label _lblDwell;
        private Label _lblReport;
        private TextBox _txtReport;
        private readonly AutoAiGate _autoAiGate = new AutoAiGate();
        private bool _autoAiBusy;
        private bool _autoMode;
        private bool? _autoStartApplied;
        private bool _startHidden;
        private bool _exiting;
        private NotifyIcon _trayIcon;
        private ContextMenuStrip _trayMenu;

        public MainForm() : this(ControlAppPaths.FindPluginFolder(
            AppDomain.CurrentDomain.BaseDirectory, null))
        {
        }

        public MainForm(PluginFolderLocation location)
        {
            _pluginFound = location != null && location.Found &&
                           !string.IsNullOrWhiteSpace(location.PluginFolder);
            _pathMessage = location != null && !string.IsNullOrWhiteSpace(location.Message)
                ? ControlAppText.OneLine(location.Message)
                : "Plugin folder not found. Put LiftoffLyricsControl.exe in BepInEx\\plugins\\LiftoffLyrics.";

            var fallback = AppDomain.CurrentDomain.BaseDirectory;
            string pluginFolder;
            try
            {
                pluginFolder = _pluginFound ? location.PluginFolder : fallback;
                _pluginFolder = pluginFolder;
                _controlFolder = ControlAppPaths.ControlFolder(pluginFolder);
                _commandsFolder = ControlAppPaths.CommandsFolder(pluginFolder);
                _statusPath = ControlAppPaths.StatusPath(pluginFolder);
                _reportPath = ControlAppPaths.ReportPath(pluginFolder);
            }
            catch (Exception exception)
            {
                _pluginFolder = fallback;
                _controlFolder = Path.Combine(fallback, ControlProtocol.FolderName);
                _commandsFolder = Path.Combine(_controlFolder, ControlProtocol.CommandsFolderName);
                _statusPath = Path.Combine(_controlFolder, ControlProtocol.StatusFileName);
                _reportPath = Path.Combine(fallback, "logs", DiagnosticsReportFile.FileName);
                _pluginFound = false;
                _pathMessage = ControlAppText.OneLine("Plugin folder not found: " + exception.Message);
            }

            _presence = new ControlAppPresence(_controlFolder);
            Text = "Liftoff Lyrics Control " + ControlProtocol.AppVersion;
            try
            {
                Font = new Font("Segoe UI", 9F, FontStyle.Regular, GraphicsUnit.Point);
            }
            catch
            {
                Font = SystemFonts.MessageBoxFont;
            }

            AutoScaleDimensions = new SizeF(96F, 96F);
            AutoScaleMode = AutoScaleMode.Dpi;
            AutoScroll = true;
            ClientSize = new Size(780, 716);
            MinimumSize = new Size(804, 768);
            StartPosition = FormStartPosition.CenterScreen;
            BackColor = SystemColors.Control;

            BuildLayout();

            _timer.Interval = (int)PollMilliseconds;
            _timer.Tick += (sender, args) => PollStatus();
            Shown += (sender, args) =>
            {
                try
                {
                    FitToWorkingArea();
                    if (!_pluginFound)
                    {
                        ShowPluginFolderMissing();
                    }
                    else
                    {
                        _presence.Start(UnixNow());
                        PollStatus();
                    }

                    _timer.Start();
                    if (_startHidden)
                    {
                        ShowInTray();
                    }
                }
                catch (Exception exception)
                {
                    ShowErrorLine("Startup error: " + ControlAppText.OneLine(exception.Message));
                }
            };
            FormClosing += (sender, args) =>
            {
                // 1.161.16: with automatic AI on, the X keeps the app in the tray so
                // the next song still gets its marks and refreshes without opening it.
                if (!_exiting && _autoMode)
                {
                    args.Cancel = true;
                    ShowInTray();
                }
            };
            FormClosed += (sender, args) =>
            {
                _timer.Stop();
                _presence.Close();
                DisposeTray();
                SystemEvents.DisplaySettingsChanged -= DisplayChanged;
                SystemEvents.UserPreferenceChanged -= PreferenceChanged;
            };
        }

        protected override void OnLoad(EventArgs e)
        {
            base.OnLoad(e);
            FitToWorkingArea();
            // 1.161.87: the display can change while the app stays open: a scale or
            // resolution change, or a monitor switched off. Re-fit on each change.
            SystemEvents.DisplaySettingsChanged += DisplayChanged;
            SystemEvents.UserPreferenceChanged += PreferenceChanged;
        }

        private void DisplayChanged(object sender, EventArgs e)
        {
            RefitAfterDisplayChange();
        }

        private void PreferenceChanged(object sender, UserPreferenceChangedEventArgs e)
        {
            if (e.Category == UserPreferenceCategory.Desktop ||
                e.Category == UserPreferenceCategory.General ||
                e.Category == UserPreferenceCategory.Window)
            {
                RefitAfterDisplayChange();
            }
        }

        private void RefitAfterDisplayChange()
        {
            try
            {
                if (IsDisposed || Disposing)
                {
                    return;
                }

                if (InvokeRequired)
                {
                    BeginInvoke(new Action(RefitAfterDisplayChange));
                    return;
                }

                FitToWorkingArea();
            }
            catch
            {
            }
        }

        /// <summary>Keep the window inside the screen even at 125%, 150% or 200% DPI.</summary>
        private void FitToWorkingArea()
        {
            try
            {
                var area = Screen.FromControl(this).WorkingArea;
                if (area.Width <= 0 || area.Height <= 0)
                {
                    return;
                }

                if (MinimumSize.Width > area.Width || MinimumSize.Height > area.Height)
                {
                    MinimumSize = Size.Empty;
                }

                var fit = ControlWindowLayout.FitInArea(area.Left, area.Top, area.Width,
                    area.Height, Left, Top, Width, Height);
                var width = (int)Math.Round(fit.Width);
                var height = (int)Math.Round(fit.Height);
                var left = (int)Math.Round(fit.X);
                var top = (int)Math.Round(fit.Y);
                if (width > 0 && height > 0 && (width != Width || height != Height))
                {
                    AutoScroll = true;
                    Width = width;
                    Height = height;
                }

                if (left != Left)
                {
                    Left = left;
                }

                if (top != Top)
                {
                    Top = top;
                }
            }
            catch
            {
            }
        }

        private void BuildLayout()
        {
            var status = new GroupBox
            {
                Text = "Status",
                Location = new Point(12, 10),
                Size = new Size(756, 214)
            };
            Controls.Add(status);

            _lblGame = MakeLabel(status, "Game not running", 16, 24, 230, 20, true);
            _lblGame.ForeColor = Color.Firebrick;
            _lblVersion = MakeLabel(status, "Version: -", 270, 24, 460, 20, false);
            _lblSong = MakeLabel(status, "Song: -", 16, 52, 720, 20, false);
            _lblSource = MakeLabel(status, "Source: -", 16, 78, 720, 20, false);
            _lblTime = MakeLabel(status, "Playback time: -", 16, 104, 335, 20, false);
            _lblWatcher = MakeLabel(status, "Watcher: stopped   Listening: off", 360, 104, 380, 20, false);
            _lblLyric = MakeLabel(status, "Lyric line: -", 16, 132, 430, 20, false);
            _lblTiming = MakeLabel(status, "Timing: -", 454, 132, 282, 20, true);
            _lblFirstRun = MakeLabel(status, "First run: -", 16, 158, 720, 20, false);
            _lblMessage = MakeLabel(status, "Status: -", 16, 184, 720, 20, false);
            foreach (var label in new[] { _lblSong, _lblSource, _lblLyric, _lblTiming, _lblFirstRun, _lblMessage })
            {
                label.AutoEllipsis = true;
            }

            var tabs = new TabControl
            {
                Location = new Point(12, 232),
                Size = new Size(756, 448)
            };
            Controls.Add(tabs);

            BuildSongTab(tabs);
            BuildLookTab(tabs);
            BuildWordsTab(tabs);
            BuildCuesTab(tabs);
            BuildDebugTab(tabs);

            _lblFooter = MakeLabel(this, string.Empty, 12, 688, 756, 20, false);
            _lblFooter.ForeColor = Color.Firebrick;
            _lblFooter.AutoEllipsis = true;
        }

        private void BuildSongTab(TabControl tabs)
        {
            var page = new TabPage("Song");
            tabs.TabPages.Add(page);

            var song = new GroupBox
            {
                Text = "Song",
                Location = new Point(10, 10),
                Size = new Size(728, 152)
            };
            page.Controls.Add(song);

            AddButton(song, "Previous", 16, 30, 110, 32, () => SendAction(ControlProtocol.PreviousSong));
            AddButton(song, "Next", 132, 30, 110, 32, () => SendAction(ControlProtocol.NextSong));
            AddButton(song, "Play / Pause", 248, 30, 120, 32, () => SendAction(ControlProtocol.PlayPause));
            AddButton(song, "Next playlist", 374, 30, 130, 32, () => SendAction(ControlProtocol.NextPlaylist));
            AddButton(song, "Start listening", 16, 78, 142, 32, () => SendAction(ControlProtocol.StartListening));
            AddButton(song, "Stop listening", 164, 78, 142, 32, () => SendAction(ControlProtocol.StopListening));
            AddButton(song, "Tap the beat (F1)", 322, 78, 160, 32,
                () => SendAction(ControlProtocol.TapBeat));
            AddButton(song, "Song list (F8)", 490, 78, 210, 32,
                () => SendAction(ControlProtocol.OpenSongList));

            var timing = new GroupBox
            {
                Text = "Offset (this song)",
                Location = new Point(10, 172),
                Size = new Size(728, 152)
            };
            page.Controls.Add(timing);

            _lblOffset = MakeLabel(timing, "Offset: 0.0 s", 16, 26, 456, 22, true);
            AddButton(timing, "Align first line to now", 480, 22, 230, 30,
                () => SendAction(ControlProtocol.AlignHere));
            AddButton(timing, "1.0 s earlier", 16, 58, 108, 32, () => SendNudge(-1.0));
            AddButton(timing, "0.1 s earlier", 128, 58, 108, 32, () => SendNudge(-0.1));
            AddButton(timing, "0.1 s later", 240, 58, 108, 32, () => SendNudge(0.1));
            AddButton(timing, "1.0 s later", 352, 58, 108, 32, () => SendNudge(1.0));
            AddButton(timing, "Save offset for this recording", 464, 58, 190, 32,
                () => SendAction(ControlProtocol.SaveOffset));
            AddButton(timing, "Reset to 0.0 s", 16, 102, 150, 32,
                () => SendAction(ControlProtocol.ResetOffset));
            _lblOffsetStatus = MakeLabel(timing, "Positive = words later. No song yet.", 178, 108, 534, 20, false);
            _lblOffsetStatus.AutoEllipsis = true;
            _lblOffsetHint = MakeLabel(timing, string.Empty, 16, 130, 696, 18, false);
            _lblOffsetHint.AutoEllipsis = true;
            _lblOffsetHint.ForeColor = SystemColors.GrayText;

            var colour = new GroupBox
            {
                Text = "Line colour",
                Location = new Point(10, 334),
                Size = new Size(728, 76)
            };
            page.Controls.Add(colour);
            _lblColour = MakeLabel(colour, "Current colour: -", 16, 30, 480, 20, false);
            AddButton(colour, "Next line colour", 520, 24, 180, 30,
                () => SendAction(ControlProtocol.NextColour));
        }

        private void BuildLookTab(TabControl tabs)
        {
            var page = new TabPage("Look");
            page.AutoScroll = true;
            tabs.TabPages.Add(page);

            var look = new GroupBox
            {
                Text = "Word look",
                Location = new Point(10, 10),
                Size = new Size(728, 470)
            };
            page.Controls.Add(look);

            MakeLabel(look, "Word style (default LED):", 16, 24, 240, 20, false);
            _cmbStyle = new ComboBox
            {
                Location = new Point(270, 20),
                Size = new Size(140, 24),
                DropDownStyle = ComboBoxStyle.DropDownList
            };
            _cmbStyle.Items.AddRange(ControlSettings.StyleNames);
            _cmbStyle.SelectedItem = ControlSettings.StyleDefault;
            _cmbStyle.SelectedIndexChanged += (sender, args) =>
            {
                if (_updating || !_connected || _cmbStyle.SelectedItem == null)
                {
                    return;
                }

                SendSet(ControlSettings.StyleKey, _cmbStyle.SelectedItem.ToString());
            };
            Register(look, _cmbStyle);
            MakeLabel(look, "Sign style (default Neon):", 424, 24, 164, 20, false);
            _cmbSignStyle = new ComboBox
            {
                Location = new Point(590, 20),
                Size = new Size(124, 24),
                DropDownStyle = ComboBoxStyle.DropDownList
            };
            _cmbSignStyle.Items.AddRange(ControlSettings.SignStyleNames);
            _cmbSignStyle.SelectedItem = ControlSettings.SignStyleDefault;
            _cmbSignStyle.SelectedIndexChanged += (sender, args) =>
            {
                if (_updating || !_connected || _cmbSignStyle.SelectedItem == null)
                {
                    return;
                }

                SendSet(ControlSettings.SignStyleKey, _cmbSignStyle.SelectedItem.ToString());
            };
            Register(look, _cmbSignStyle);
            MakeLabel(look, "Look quality (default Normal):", 16, 58, 240, 20, false);
            _cmbLookQuality = new ComboBox
            {
                Location = new Point(270, 54),
                Size = new Size(140, 24),
                DropDownStyle = ComboBoxStyle.DropDownList
            };
            _cmbLookQuality.Items.AddRange(ControlSettings.LookQualities);
            _cmbLookQuality.SelectedItem = ControlSettings.LookQualityDefault;
            _cmbLookQuality.SelectedIndexChanged += (sender, args) =>
            {
                if (_updating || !_connected || _cmbLookQuality.SelectedItem == null)
                {
                    return;
                }

                SendSet(ControlSettings.LookQualityKey, _cmbLookQuality.SelectedItem.ToString());
            };
            Register(look, _cmbLookQuality);

            _chkPlate = MakeCheck(look, "Backing plate (default on)", 16, 90, 230, 24,
                ControlSettings.PlateKey);
            _chkPlate.Checked = true;
            _chkShadow = MakeCheck(look, "Shadow and spill (default on)", 260, 90, 260, 24,
                ControlSettings.ShadowKey);
            _chkShadow.Checked = true;

            MakeLabel(look, "Tube thickness (default 0.032):", 16, 126, 250, 20, false);
            _numTube = MakeNumber(look, 270, 122, 96, 3,
                (decimal)ControlSettings.TubeThicknessMin, (decimal)ControlSettings.TubeThicknessMax,
                0.001M, (decimal)ControlSettings.TubeThicknessDefault, ControlSettings.TubeThicknessKey);

            MakeLabel(look, "Glow strength (default 1.00):", 16, 162, 250, 20, false);
            _numGlow = MakeNumber(look, 270, 158, 96, 2,
                (decimal)ControlSettings.GlowStrengthMin, (decimal)ControlSettings.GlowStrengthMax,
                0.05M, (decimal)ControlSettings.GlowStrengthDefault, ControlSettings.GlowStrengthKey);

            _chkEmphasis = MakeCheck(look, "Emphasis colour, gold (default on)", 16, 200, 250, 24,
                ControlSettings.EmphasisColourKey);
            _chkEmphasis.Checked = ControlSettings.EmphasisColourDefault;
            _chkRecent = MakeCheck(look, "Most recent word colour (default off)", 270, 200, 250, 24,
                ControlSettings.MostRecentColourKey);
            _chkRecent.Checked = ControlSettings.MostRecentColourDefault;
            // 1.161.16: one click turns both colour switches on or off and shows their state.
            _chkEmphasisRecent = new CheckBox
            {
                Text = "Both colours on",
                Location = new Point(526, 200),
                Size = new Size(200, 24),
                UseVisualStyleBackColor = true
            };
            _chkEmphasisRecent.CheckedChanged += (sender, args) =>
            {
                if (_updating || !_connected)
                {
                    return;
                }

                var next = ControlSettings.PairNext(_chkEmphasis.Checked, _chkRecent.Checked);
                SendSet(ControlSettings.EmphasisColourKey, next ? "on" : "off");
                SendSet(ControlSettings.MostRecentColourKey, next ? "on" : "off");
                _chkEmphasisRecent.Checked = next;
            };
            Register(look, _chkEmphasisRecent);
            _chkEmphasisRecent.Checked = ControlSettings.PairOn(
                ControlSettings.EmphasisColourDefault, ControlSettings.MostRecentColourDefault);
            // Colour pickers beside the two switches: the chosen hex reaches the mod.
            _btnEmphasisColour = MakeColourButton(look, "Emphasis colour", 16, 228, 250, 24,
                ControlSettings.EmphasisColourHexKey, ControlSettings.EmphasisColourHexDefault);
            _btnRecentColour = MakeColourButton(look, "Most recent colour", 270, 228, 250, 24,
                ControlSettings.MostRecentColourHexKey, ControlSettings.MostRecentColourHexDefault);
            _chkAiEmphasis = MakeCheck(look, "AI emphasis (uses Groq) (default off)", 16, 264, 300, 24,
                ControlSettings.AiEmphasisKey);
            _chkAiEmphasis.Checked = ControlSettings.AiEmphasisDefault;
            AddLocalButton(look, "Make AI marks", 324, 262, 130, 28, RunMakeAiMarks);
            _chkRememberSpots = MakeCheck(look, "Remember lyric spots (default off)", 466, 264, 240, 24,
                ControlSettings.RememberSpotsKey);
            _chkRememberSpots.Checked = ControlSettings.RememberSpotsDefault;
            _chkNextLinePreview = MakeCheck(look, "Faint next line preview (default off)", 16, 292, 360, 24,
                ControlSettings.NextLinePreviewKey);
            _chkNextLinePreview.Checked = ControlSettings.NextLinePreviewDefault;
            _chkRememberSongLook = MakeCheck(look, "Remember song look (default off)", 392, 292, 330, 24,
                ControlSettings.RememberSongLookKey);
            _chkRememberSongLook.Checked = ControlSettings.RememberSongLookDefault;
            _chkNudgeLine = MakeCheck(look, "Nudge the current line (default off)", 16, 320, 360, 24,
                ControlSettings.NudgeLineKey);
            _chkNudgeLine.Checked = ControlSettings.NudgeLineDefault;
            _chkKeepCentreClear = MakeCheck(look, "Keep the middle of the view clear (default off)",
                16, 348, 360, 24, ControlSettings.KeepCentreClearKey);
            _chkKeepCentreClear.Checked = ControlSettings.KeepCentreClearDefault;
            _chkQuietWhilePaused = MakeCheck(look,
                "Quiet while paused or in a menu (default off)",
                392, 348, 330, 24, ControlSettings.QuietWhilePausedKey);
            _chkQuietWhilePaused.Checked = ControlSettings.QuietWhilePausedDefault;
            _chkHoldFinishedLines = MakeCheck(look,
                "Hold finished lines a little longer (default off)",
                16, 376, 480, 24, ControlSettings.HoldFinishedLinesKey);
            _chkHoldFinishedLines.Checked = ControlSettings.HoldFinishedLinesDefault;
            _chkRealBloom = MakeCheck(look,
                "Real bloom (HDR emissive) (default on)",
                16, 404, 330, 24, ControlSettings.RealBloomKey);
            _chkRealBloom.Checked = ControlSettings.RealBloomDefault;
            _chkGameNeon = MakeCheck(look,
                "Use game neon material (default off)",
                360, 404, 352, 24, ControlSettings.UseGameNeonMaterialKey);
            _chkGameNeon.Checked = ControlSettings.UseGameNeonMaterialDefault;
            _chkSteepTightWalls = MakeCheck(look,
                "Steep wall words in tight areas (default off)",
                16, 432, 480, 24, ControlSettings.SteepTightWallsKey);
            _chkSteepTightWalls.Checked = ControlSettings.SteepTightWallsDefault;
            _lblAiStatus = MakeLabel(look, "AI marks: off", 392, 322, 330, 20, false);
            _lblAiStatus.AutoEllipsis = true;
            _lblLookInfo = MakeLabel(look,
                "Palette: -   Fit box: -   Song look: no saved look; start preset",
                500, 376, 212, 20, false);
            _lblLookInfo.AutoEllipsis = true;

            var groq = new GroupBox
            {
                Text = "Groq API key (AI emphasis)",
                Location = new Point(10, 488),
                Size = new Size(728, 118)
            };
            page.Controls.Add(groq);
            MakeLabel(groq,
                "API key (saved only on this PC in %APPDATA%\\LiftoffLyrics\\groq.key, never in the repo):",
                16, 22, 696, 20, false);
            _txtGroqKey = new TextBox
            {
                Location = new Point(16, 46),
                Size = new Size(480, 24),
                UseSystemPasswordChar = true,
                MaxLength = 256
            };
            try
            {
                _txtGroqKey.Text = EmphasisAi.ResolveKey();
            }
            catch
            {
                _txtGroqKey.Text = string.Empty;
            }
            groq.Controls.Add(_txtGroqKey);
            AddLocalButton(groq, "Save key", 506, 44, 96, 28, SaveGroqKey);
            _chkAiAuto = MakeCheck(groq, "Add AI emphasis automatically (default off)",
                16, 70, 480, 22, ControlSettings.AiEmphasisAutoKey);
            _chkAiAuto.Checked = ControlSettings.AiEmphasisAutoDefault;
            _chkAiAuto.CheckedChanged += (sender, args) =>
            {
                if (_updating)
                {
                    return;
                }

                if (!_chkAiAuto.Checked)
                {
                    _autoAiGate.ObserveOff();
                }
            };
            var hasKey = false;
            try
            {
                hasKey = EmphasisAi.ResolveKey().Length > 0;
            }
            catch
            {
                hasKey = false;
            }
            _lblGroqStatus = MakeLabel(groq,
                hasKey
                    ? "Groq key saved on this PC (outside the repo). Leave it empty and save to remove it."
                    : "No Groq key saved yet. Paste your key and press Save key.",
                16, 96, 696, 18, false);
            _lblGroqStatus.AutoEllipsis = true;

            var size = new GroupBox
            {
                Text = "Word size",
                Location = new Point(10, 614),
                Size = new Size(728, 112)
            };
            page.Controls.Add(size);
            MakeLabel(size, "Preset (default Medium):", 16, 26, 260, 20, false);
            AddButton(size, "Small", 16, 60, 116, 32, () => SendPreset("Small"));
            AddButton(size, "Medium", 140, 60, 116, 32, () => SendPreset("Medium"));
            AddButton(size, "Large", 264, 60, 116, 32, () => SendPreset("Large"));
            _lblPreset = MakeLabel(size, "Current word size: Medium 0.35 m", 400, 66, 312, 20, false);
            _lblPreset.AutoEllipsis = true;

            var data = new GroupBox
            {
                Text = "Data backup",
                Location = new Point(10, 734),
                Size = new Size(728, 112)
            };
            page.Controls.Add(data);
            MakeLabel(data, "Save and restore your data files, folders and settings together. Works with the game closed.",
                16, 22, 696, 20, false);
            AddLocalButton(data, "Export data", 16, 48, 140, 32, RunExportData);
            AddLocalButton(data, "Import data", 166, 48, 140, 32, RunImportData);
            _lblDataStatus = MakeLabel(data, "Data: choose Export data or Import data.", 16, 84, 696, 20, false);
            _lblDataStatus.AutoEllipsis = true;

            var remembered = new GroupBox
            {
                Text = "Remembered song data",
                Location = new Point(10, 854),
                Size = new Size(728, 268)
            };
            page.Controls.Add(remembered);
            MakeLabel(remembered,
                "Songs the mod remembers in LineSpots.txt and SongLooks.txt. Clears take effect on the next song.",
                16, 22, 696, 20, false);
            _gridStoredSongs = new DataGridView
            {
                AllowUserToAddRows = false,
                AllowUserToDeleteRows = false,
                AllowUserToResizeRows = false,
                AutoGenerateColumns = false,
                BackgroundColor = SystemColors.Window,
                BorderStyle = BorderStyle.FixedSingle,
                ColumnHeadersHeightSizeMode = DataGridViewColumnHeadersHeightSizeMode.DisableResizing,
                EditMode = DataGridViewEditMode.EditProgrammatically,
                Location = new Point(16, 46),
                MultiSelect = false,
                ReadOnly = true,
                RowHeadersVisible = false,
                SelectionMode = DataGridViewSelectionMode.FullRowSelect,
                Size = new Size(696, 142)
            };
            _gridStoredSongs.Columns.Add(new DataGridViewTextBoxColumn
            {
                HeaderText = "Song",
                Name = "Song",
                ReadOnly = true,
                Width = 400
            });
            _gridStoredSongs.Columns.Add(new DataGridViewTextBoxColumn
            {
                HeaderText = "Line spots",
                Name = "LineSpots",
                ReadOnly = true,
                Width = 90
            });
            _gridStoredSongs.Columns.Add(new DataGridViewTextBoxColumn
            {
                HeaderText = "Saved look",
                Name = "SavedLook",
                ReadOnly = true,
                Width = 90
            });
            _gridStoredSongs.Columns.Add(new DataGridViewButtonColumn
            {
                HeaderText = "Clear",
                Name = "Clear",
                Text = "Clear",
                UseColumnTextForButtonValue = true,
                Width = 80
            });
            _gridStoredSongs.CellContentClick += OnStoredSongCellClick;
            remembered.Controls.Add(_gridStoredSongs);
            AddLocalButton(remembered, "Clear all stored song data", 16, 196, 220, 32, RunClearAllStoredSongs);
            _btnClearAllStored = FindClearAllButton(remembered);
            _lblStoredStatus = MakeLabel(remembered, "", 16, 236, 696, 20, false);
            _lblStoredStatus.AutoEllipsis = true;
            RefreshStoredSongs();
        }

        private static Button FindClearAllButton(Control parent)
        {
            for (var i = 0; i < parent.Controls.Count; i++)
            {
                var button = parent.Controls[i] as Button;
                if (button != null && button.Text == "Clear all stored song data")
                {
                    return button;
                }
            }

            return null;
        }

        private void RefreshStoredSongs()
        {
            var result = SongDataManager.List(_pluginFolder);
            _storedSongs = result.Songs;
            _gridStoredSongs.Rows.Clear();
            if (!result.Ok)
            {
                _gridStoredSongs.Enabled = false;
                if (_btnClearAllStored != null)
                {
                    _btnClearAllStored.Enabled = false;
                }

                _lblStoredStatus.Text = ControlAppText.OneLine(result.Message);
                return;
            }

            _gridStoredSongs.Enabled = true;
            for (var i = 0; i < result.Songs.Count; i++)
            {
                var song = result.Songs[i];
                var row = _gridStoredSongs.Rows.Add(
                    song.DisplayName,
                    song.LineSpotCount.ToString(CultureInfo.InvariantCulture),
                    song.HasSavedLook ? "Yes" : "No",
                    "Clear");
                _gridStoredSongs.Rows[row].Tag = song.Key;
            }

            if (_btnClearAllStored != null)
            {
                _btnClearAllStored.Enabled = result.Songs.Count > 0;
            }

            _lblStoredStatus.Text = ControlAppText.OneLine(result.Songs.Count == 0
                ? result.Message
                : "Stored song data: " + result.Songs.Count.ToString(CultureInfo.InvariantCulture) + " song(s).");
        }

        private void OnStoredSongCellClick(object sender, DataGridViewCellEventArgs e)
        {
            if (e.RowIndex < 0 || e.ColumnIndex < 0)
            {
                return;
            }

            if (!string.Equals(_gridStoredSongs.Columns[e.ColumnIndex].Name, "Clear", StringComparison.Ordinal))
            {
                return;
            }

            var row = _gridStoredSongs.Rows[e.RowIndex];
            var key = row.Tag as string;
            if (string.IsNullOrEmpty(key))
            {
                return;
            }

            var display = Convert.ToString(row.Cells["Song"].Value, CultureInfo.InvariantCulture);
            var question = SongDataManager.ClearOneQuestionPrefix + display + "?" +
                Environment.NewLine + Environment.NewLine +
                "This removes its line spots and saved look from LineSpots.txt and SongLooks.txt." +
                SongDataManager.ClearOneNote;
            var answer = MessageBox.Show(this, question, SongDataManager.ClearTitle,
                MessageBoxButtons.YesNo, MessageBoxIcon.Question, MessageBoxDefaultButton.Button2);
            if (answer != DialogResult.Yes)
            {
                _lblStoredStatus.Text = "Clear cancelled. Nothing was changed.";
                return;
            }

            var result = SongDataManager.ClearSong(_pluginFolder, key, DateTime.UtcNow);
            RefreshStoredSongs();
            if (!string.IsNullOrEmpty(result.Message))
            {
                _lblStoredStatus.Text = ControlAppText.OneLine(result.Message);
            }
        }

        private void RunClearAllStoredSongs()
        {
            var question = SongDataManager.ClearAllQuestion +
                Environment.NewLine + Environment.NewLine +
                "This removes every song from LineSpots.txt and SongLooks.txt." +
                SongDataManager.ClearAllNote;
            var answer = MessageBox.Show(this, question, SongDataManager.ClearTitle,
                MessageBoxButtons.YesNo, MessageBoxIcon.Question, MessageBoxDefaultButton.Button2);
            if (answer != DialogResult.Yes)
            {
                _lblStoredStatus.Text = "Clear cancelled. Nothing was changed.";
                return;
            }

            var result = SongDataManager.ClearAll(_pluginFolder, DateTime.UtcNow);
            RefreshStoredSongs();
            if (!string.IsNullOrEmpty(result.Message))
            {
                _lblStoredStatus.Text = ControlAppText.OneLine(result.Message);
            }
        }

        private void BuildWordsTab(TabControl tabs)
        {
            var page = new TabPage("Words & HUD");
            tabs.TabPages.Add(page);

            var words = new GroupBox
            {
                Text = "Words on the level",
                Location = new Point(10, 10),
                Size = new Size(728, 192)
            };
            page.Controls.Add(words);

            MakeLabel(words, "Word height in metres (default 0.35):", 16, 28, 360, 20, false);
            _numWordHeight = MakeNumber(words, 390, 24, 110, 2,
                (decimal)ControlSettings.WordHeightMin, (decimal)ControlSettings.WordHeightMax,
                0.01M, (decimal)ControlSettings.WordHeightDefault, ControlSettings.WordHeightKey);

            MakeLabel(words, "Max visible words (default 12, 1 to 24):", 16, 64, 360, 20, false);
            _numVisible = MakeNumber(words, 390, 60, 110, 0,
                ControlSettings.MaxVisibleWordsMin, ControlSettings.MaxVisibleWordsMax,
                1M, ControlSettings.MaxVisibleWordsDefault, ControlSettings.MaxVisibleWordsKey);

            MakeLabel(words, "Max search distance in metres (default 200):", 16, 100, 360, 20, false);
            _numDistance = MakeNumber(words, 390, 96, 110, 0,
                (decimal)ControlSettings.MaxDistanceMin, (decimal)ControlSettings.MaxDistanceMax,
                10M, (decimal)ControlSettings.MaxDistanceDefault, ControlSettings.MaxDistanceKey);

            MakeLabel(words, "Fade out in seconds (default 1.20):", 16, 136, 360, 20, false);
            _numFade = MakeNumber(words, 390, 132, 110, 2,
                (decimal)ControlSettings.FadeOutMin, (decimal)ControlSettings.FadeOutMax,
                0.05M, (decimal)ControlSettings.FadeOutDefault, ControlSettings.FadeOutKey);

            var hud = new GroupBox
            {
                Text = "HUD and word behaviour",
                Location = new Point(10, 214),
                Size = new Size(728, 270)
            };
            page.Controls.Add(hud);

            _chkHud = MakeCheck(hud, "HUD docking (default on)", 16, 28, 360, 24,
                ControlSettings.HudDockingKey);
            _chkHud.Checked = true;
            _chkOcclusion = MakeCheck(hud, "Occlusion docking over 35% hidden (default on)", 16, 62,
                500, 24, ControlSettings.OcclusionDockingKey);
            _chkOcclusion.Checked = true;
            _chkTricks = new CheckBox
            {
                Text = "Tricks mode: fixed words, collision, no HUD, 10 s (default off)",
                Location = new Point(16, 96),
                Size = new Size(680, 24),
                UseVisualStyleBackColor = true
            };
            _chkTricks.CheckedChanged += (sender, args) =>
            {
                if (_updating || !_connected)
                {
                    return;
                }

                SendSet(ControlSettings.ModeKey, _chkTricks.Checked ? "Tricks" : "Normal");
            };
            Register(hud, _chkTricks);
            _chkGates = MakeCheck(hud, "Midair gate words (default off, Numpad 3)", 16, 130, 460, 24,
                ControlSettings.MidairGatesKey);
            _chkOsd = MakeCheck(hud, "On-screen lyrics (default off, Numpad 2)", 16, 164, 460, 24,
                ControlSettings.OsdLyricsKey);
        }

        private void BuildCuesTab(TabControl tabs)
        {
            var page = new TabPage("Cues");
            tabs.TabPages.Add(page);

            var cues = new GroupBox
            {
                Text = "Timing memory and cues",
                Location = new Point(10, 10),
                Size = new Size(728, 240)
            };
            page.Controls.Add(cues);

            _chkRememberTiming = MakeCheck(cues, "Remember timing per song (on or off, default on)",
                16, 28, 420, 24, ControlSettings.RememberTimingKey);
            _chkRememberTiming.Checked = ControlSettings.RememberTimingDefault;

            MakeLabel(cues, "Words per cue (default 3, 1 to 6):", 16, 68, 360, 20, false);
            _numCueWords = MakeNumber(cues, 390, 64, 110, 0,
                ControlSettings.CueWordsMin, ControlSettings.CueWordsMax, 1M,
                ControlSettings.CueWordsDefault, ControlSettings.CueWordsKey);

            MakeLabel(cues, "Max characters per cue (default 15, 6 to 40):", 16, 104, 360, 20, false);
            _numCueChars = MakeNumber(cues, 390, 100, 110, 0,
                ControlSettings.CueCharsMin, ControlSettings.CueCharsMax, 1M,
                ControlSettings.CueCharsDefault, ControlSettings.CueCharsKey);

            MakeLabel(cues, "Word stay time: shortest 0.3 to 3.0 s, longest 1.0 to 8.0 s (longest at least shortest):",
                16, 142, 690, 20, false);
            AddButton(cues, "Change word stay time", 16, 176, 220, 32, CycleDwell);
            _lblDwell = MakeLabel(cues, "Word stay: 1.2 - 8.0 s (shortest 0.3 to 3.0, longest 1.0 to 8.0)",
                250, 182, 460, 20, false);
            _lblDwell.AutoEllipsis = true;

            var nudge = new GroupBox
            {
                Text = "Nudge the current line (turn the Look tab switch on too)",
                Location = new Point(10, 260),
                Size = new Size(728, 146)
            };
            page.Controls.Add(nudge);
            AddButton(nudge, "Left", 16, 28, 100, 32,
                () => SendAction(ControlProtocol.NudgeLineLeft));
            AddButton(nudge, "Right", 126, 28, 100, 32,
                () => SendAction(ControlProtocol.NudgeLineRight));
            AddButton(nudge, "Turn left", 236, 28, 106, 32,
                () => SendAction(ControlProtocol.NudgeLineTurnLeft));
            AddButton(nudge, "Turn right", 352, 28, 106, 32,
                () => SendAction(ControlProtocol.NudgeLineTurnRight));
            AddButton(nudge, "Reset line", 16, 72, 140, 32,
                () => SendAction(ControlProtocol.ResetLineSpot));
            AddButton(nudge, "Reset song", 166, 72, 140, 32,
                () => SendAction(ControlProtocol.ResetSongSpots));
            MakeLabel(nudge, "Keys: [ and ] slide, ; and ' turn, Backspace resets this line, Ctrl+Backspace resets the song.",
                322, 78, 392, 20, false).AutoEllipsis = true;
        }

        private void SaveGroqKey()
        {
            var key = _txtGroqKey != null ? (_txtGroqKey.Text ?? string.Empty) : string.Empty;
            string error;
            var ok = EmphasisAi.SaveKey(key, out error);
            if (!ok)
            {
                _lblGroqStatus.Text = "Groq key not saved: " + ControlAppText.OneLine(error);
                return;
            }

            if (key.Trim().Length == 0)
            {
                _lblGroqStatus.Text = "Groq key removed from this PC.";
            }
            else
            {
                _lblGroqStatus.Text =
                    "Groq key saved on this PC (outside the repo). Leave it empty and save to remove it.";
                try
                {
                    _txtGroqKey.Text = EmphasisAi.ResolveKey();
                }
                catch
                {
                }
            }
        }

        private void RunMakeAiMarks()
        {
            if (_lastStatus == null)
            {
                _lblAiStatus.Text = "AI marks: no status from the plugin yet.";
                return;
            }

            if (!_lastStatus.AiEmphasis)
            {
                _lblAiStatus.Text = "AI marks: turn on AI emphasis (uses Groq) first.";
                return;
            }

            if (_autoAiBusy)
            {
                return;
            }

            _autoAiBusy = true;
            RunAiMarks(_lastStatus.LyricPath, false);
        }

        /// <summary>
        /// 1.161.16: one try per song state for the auto option. Off does nothing. On
        /// runs the Groq request on a background thread so the game is never blocked.
        /// </summary>
        private void StepAutoAi()
        {
            if (_lastStatus == null || _autoAiBusy)
            {
                return;
            }

            if (!_lastStatus.AiEmphasis || !_lastStatus.AiEmphasisAuto)
            {
                _autoAiGate.ObserveOff();
                return;
            }

            var lyricPath = _lastStatus.LyricPath ?? string.Empty;
            var stamp = AutoRefreshFiles.Stamp(lyricPath);
            var saved = EmphasisAi.HasSavedMarks(lyricPath);
            if (!_autoAiGate.ShouldRun(lyricPath, stamp, _lastStatus.AiEmphasis,
                    _lastStatus.AiEmphasisAuto, saved))
            {
                return;
            }

            _autoAiBusy = true;
            RunAiMarks(lyricPath, true);
        }

        private void RunAiMarks(string lyricPath, bool automatic)
        {
            var worker = new Thread(delegate()
            {
                string message;
                try
                {
                    EmphasisAi.MakeMarksFromFile(lyricPath, out message);
                }
                catch (Exception)
                {
                    message = "Make AI marks failed; rule-based emphasis is used.";
                }

                var text = ControlAppText.OneLine(message ?? string.Empty);
                var logLine = automatic ? AutoAiPlan.LogLine(text) : string.Empty;
                Action show = delegate
                {
                    _lblAiStatus.Text = text;
                    _autoAiBusy = false;
                    if (automatic)
                    {
                        SendNote(logLine);
                    }
                };
                if (IsHandleCreated && !IsDisposed)
                {
                    try
                    {
                        BeginInvoke(show);
                        return;
                    }
                    catch (Exception)
                    {
                    }
                }

                _autoAiBusy = false;
            });
            worker.IsBackground = true;
            worker.Name = automatic ? "LiftoffLyricsControl auto AI" : "LiftoffLyricsControl AI marks";
            worker.Start();
        }

        /// <summary>
        /// 1.161.16: on keeps the app in the tray and registers one Windows start entry;
        /// off returns to the normal window. A missing registry never stops the app.
        /// </summary>
        private void SyncAutoMode(ControlStatus status)
        {
            var next = status != null && status.AiEmphasis && status.AiEmphasisAuto;
            _autoMode = next;
            ApplyAutoStart(next);
            if (!next)
            {
                _autoAiGate.ObserveOff();
            }

            UpdateTrayForAutoMode();
        }

        private void ApplyAutoStart(bool on)
        {
            if (_autoStartApplied.HasValue && _autoStartApplied.Value == on)
            {
                return;
            }

            _autoStartApplied = on;
            try
            {
                using (var key = Registry.CurrentUser.CreateSubKey(AutoAiPlan.RunKeyPath))
                {
                    if (key == null)
                    {
                        return;
                    }

                    if (on)
                    {
                        var command = AutoAiPlan.BuildStartCommand(Application.ExecutablePath);
                        if (command.Length > 0)
                        {
                            key.SetValue(AutoAiPlan.RunValueName, command);
                        }
                    }
                    else
                    {
                        key.DeleteValue(AutoAiPlan.RunValueName, false);
                    }
                }
            }
            catch (Exception)
            {
            }
        }

        public void StartHiddenMode()
        {
            _startHidden = true;
        }

        private void EnsureTray()
        {
            if (_trayIcon != null)
            {
                return;
            }

            _trayMenu = new ContextMenuStrip();
            _trayMenu.Items.Add("Open", null, (sender, args) => RestoreFromTray());
            _trayMenu.Items.Add("Exit", null, (sender, args) => ExitFromTray());
            _trayIcon = new NotifyIcon();
            _trayIcon.Icon = SystemIcons.Application;
            _trayIcon.Text = "Liftoff Lyrics Control " + ControlProtocol.AppVersion;
            _trayIcon.ContextMenuStrip = _trayMenu;
            _trayIcon.DoubleClick += (sender, args) => RestoreFromTray();
        }

        private void UpdateTrayForAutoMode()
        {
            try
            {
                if (_autoMode || _startHidden)
                {
                    EnsureTray();
                    _trayIcon.Visible = true;
                }
                else if (_trayIcon != null)
                {
                    _trayIcon.Visible = false;
                }
            }
            catch (Exception)
            {
            }
        }

        private void ShowInTray()
        {
            try
            {
                EnsureTray();
                _trayIcon.Visible = true;
                ShowInTaskbar = false;
                Hide();
            }
            catch (Exception)
            {
            }
        }

        private void RestoreFromTray()
        {
            try
            {
                ShowInTaskbar = true;
                Show();
                WindowState = FormWindowState.Normal;
                Activate();
            }
            catch (Exception)
            {
            }
        }

        private void ExitFromTray()
        {
            _exiting = true;
            Close();
        }

        private void DisposeTray()
        {
            try
            {
                if (_trayIcon != null)
                {
                    _trayIcon.Visible = false;
                    _trayIcon.Dispose();
                    _trayIcon = null;
                }

                if (_trayMenu != null)
                {
                    _trayMenu.Dispose();
                    _trayMenu = null;
                }
            }
            catch (Exception)
            {
            }
        }

        private void RunExportData()
        {
            if (!_pluginFound)
            {
                _lblDataStatus.Text = "Export data: plugin folder not found.";
                return;
            }

            string path;
            using (var dialog = new SaveFileDialog())
            {
                dialog.Title = SongDataTransfer.ExportTitle;
                dialog.Filter = "Liftoff Lyrics data (*.txt)|*.txt|All files (*.*)|*.*";
                dialog.FileName = SongDataTransfer.DefaultFileName;
                dialog.OverwritePrompt = true;
                if (dialog.ShowDialog(this) != DialogResult.OK)
                {
                    return;
                }

                path = dialog.FileName;
            }

            string message;
            if (!SongDataTransfer.Export(_pluginFolder, path, ControlProtocol.AppVersion, DateTime.UtcNow, out message))
            {
                _lblDataStatus.Text = ControlAppText.OneLine(message);
                return;
            }

            _lblDataStatus.Text = ControlAppText.OneLine(message);
        }

        private void RunImportData()
        {
            if (!_pluginFound)
            {
                _lblDataStatus.Text = "Import data: plugin folder not found.";
                return;
            }

            string path;
            using (var dialog = new OpenFileDialog())
            {
                dialog.Title = SongDataTransfer.ImportTitle;
                dialog.Filter = "Liftoff Lyrics data (*.txt)|*.txt|All files (*.*)|*.*";
                dialog.CheckFileExists = true;
                if (dialog.ShowDialog(this) != DialogResult.OK)
                {
                    return;
                }

                path = dialog.FileName;
            }

            if (!ConfirmImportWhilePlaying())
            {
                return;
            }

            var result = SongDataTransfer.Import(_pluginFolder, path, DateTime.UtcNow);
            if (result.NeedsNewerConfirmation)
            {
                var listed = result.NewerPaths.Length > 5
                    ? string.Join("\n", result.NewerPaths, 0, 5) + "\n..."
                    : string.Join("\n", result.NewerPaths);
                var answer = MessageBox.Show(this,
                    SongDataTransfer.NewerLocalQuestion + "\n\n" + listed,
                    SongDataTransfer.ImportTitle, MessageBoxButtons.YesNo,
                    MessageBoxIcon.Question, MessageBoxDefaultButton.Button2);
                if (answer != DialogResult.Yes)
                {
                    _lblDataStatus.Text = "Import cancelled. The newer files were not changed.";
                    return;
                }

                result = SongDataTransfer.Import(_pluginFolder, path, DateTime.UtcNow, true);
            }

            _lblDataStatus.Text = ControlAppText.OneLine(result.Message);
            RefreshStoredSongs();
        }

        private bool ConfirmImportWhilePlaying()
        {
            if (!_connected || _lastStatus == null || !_lastStatus.Playing)
            {
                return true;
            }

            var answer = MessageBox.Show(this, SongDataTransfer.PlayingQuestion,
                SongDataTransfer.ImportTitle, MessageBoxButtons.YesNo,
                MessageBoxIcon.Question, MessageBoxDefaultButton.Button2);
            if (answer == DialogResult.Yes)
            {
                return true;
            }

            _lblDataStatus.Text = "Import cancelled. Stop the song, then click Import data again.";
            return false;
        }

        private void CycleDwell()
        {
            var shortest = _lastStatus != null ? _lastStatus.DwellShortest : 1.2;
            var longest = _lastStatus != null ? _lastStatus.DwellLongest : 8.0;
            var next = ControlSettings.NextDwellPair((float)shortest, (float)longest);
            SendSet(ControlSettings.DwellPairKey, next);
        }

        private void BuildDebugTab(TabControl tabs)
        {
            var page = new TabPage("Debug");
            tabs.TabPages.Add(page);

            var debug = new GroupBox
            {
                Text = "Debug switches",
                Location = new Point(10, 10),
                Size = new Size(728, 226)
            };
            page.Controls.Add(debug);

            _chkDebugPanel = MakeCheck(debug, "Diagnostic panel (default off)", 16, 28, 360, 24,
                ControlSettings.DebugPanelKey);
            _chkPlacement = MakeCheck(debug, "Placement overlay (default off)", 16, 62, 360, 24,
                ControlSettings.PlacementOverlayKey);
            _chkGhost = MakeCheck(debug, "Ghost line (default off)", 16, 96, 360, 24,
                ControlSettings.GhostLineKey);
            _chkDiagnosticLog = MakeCheck(debug, "Diagnostic log (default off; adds detail for 120 s)",
                16, 130, 460, 24, ControlSettings.DiagnosticLogKey);
            AddButton(debug, "Placement self-test", 16, 174, 190, 32,
                () => SendAction(ControlProtocol.SelfTest));
            AddButton(debug, "Reset all settings to defaults", 220, 174, 260, 32,
                () => SendAction(ControlProtocol.ResetSettings));

            var report = new GroupBox
            {
                Text = "Report",
                Location = new Point(10, 246),
                Size = new Size(728, 250)
            };
            page.Controls.Add(report);
            _lblReport = MakeLabel(report, "logs\\report.txt: not loaded", 16, 28, 680, 22, false);
            AddLocalButton(report, "Show report", 16, 56, 120, 32, ShowReport);
            AddLocalButton(report, "Open report", 146, 56, 120, 32, OpenReport);
            _txtReport = new TextBox
            {
                Location = new Point(16, 98),
                Size = new Size(696, 136),
                Multiline = true,
                ReadOnly = true,
                ScrollBars = ScrollBars.Vertical,
                WordWrap = false,
                Font = new Font(FontFamily.GenericMonospace, 8.5F, FontStyle.Regular, GraphicsUnit.Point)
            };
            report.Controls.Add(_txtReport);
        }

        private void ShowReport()
        {
            string error;
            var text = DiagnosticsReportFile.Read(_reportPath, out error);
            if (text == null)
            {
                if (string.IsNullOrEmpty(error) ||
                    error.IndexOf("not found", StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    _lblReport.Text = "logs\\report.txt: not found. Run F10 in the game to write it.";
                }
                else
                {
                    _lblReport.Text = "logs\\report.txt: " + ControlAppText.OneLine(error) +
                                      ". Check the file is not locked, then try again.";
                }

                _txtReport.Text = string.Empty;
                return;
            }

            _lblReport.Text = "logs\\report.txt: " + text.Length.ToString(_inv) + " characters";
            _txtReport.Text = text.Replace("\r\n", "\n").Replace("\n", Environment.NewLine);
            _txtReport.SelectionStart = 0;
            _txtReport.SelectionLength = 0;
        }

        private void OpenReport()
        {
            if (!File.Exists(_reportPath))
            {
                _lblReport.Text = "logs\\report.txt: not found. Run F10 in the game to write it.";
                return;
            }

            try
            {
                Process.Start(new ProcessStartInfo
                {
                    FileName = _reportPath,
                    UseShellExecute = true
                });
                _lblReport.Text = "logs\\report.txt: opened";
            }
            catch (Exception exception)
            {
                _lblReport.Text = "logs\\report.txt: " + ControlAppText.OneLine(exception.Message) +
                                  ". Check the file is not locked, then try again.";
            }
        }

        private Label MakeLabel(Control parent, string text, int x, int y, int width, int height,
            bool bold)
        {
            var label = new Label
            {
                Text = text,
                Location = new Point(x, y),
                Size = new Size(width, height),
                UseMnemonic = false,
                Font = bold ? new Font(Font, FontStyle.Bold) : Font
            };
            parent.Controls.Add(label);
            return label;
        }

        private void AddButton(Control parent, string text, int x, int y, int width, int height,
            Action click)
        {
            var button = new Button
            {
                Text = text,
                Location = new Point(x, y),
                Size = new Size(width, height),
                UseVisualStyleBackColor = true
            };
            button.Click += (sender, args) =>
            {
                if (_connected)
                {
                    click();
                }
            };
            Register(parent, button);
        }

        private void AddLocalButton(Control parent, string text, int x, int y, int width, int height,
            Action click)
        {
            var button = new Button
            {
                Text = text,
                Location = new Point(x, y),
                Size = new Size(width, height),
                UseVisualStyleBackColor = true
            };
            button.Click += (sender, args) =>
            {
                try
                {
                    click();
                }
                catch (Exception exception)
                {
                    ShowErrorLine("Report error: " + ControlAppText.OneLine(exception.Message));
                }
            };
            parent.Controls.Add(button);
        }

        private NumericUpDown MakeNumber(Control parent, int x, int y, int width, int decimals,
            decimal min, decimal max, decimal increment, decimal value, string key)
        {
            var number = new NumericUpDown
            {
                Location = new Point(x, y),
                Size = new Size(width, 24),
                DecimalPlaces = decimals,
                Minimum = min,
                Maximum = max,
                Increment = increment,
                Value = value
            };
            KeyPressEventHandler keyFilter = (sender, e) =>
            {
                if (char.IsControl(e.KeyChar))
                {
                    return;
                }

                var separator = CultureInfo.CurrentCulture.NumberFormat.NumberDecimalSeparator;
                var text = number.Text ?? string.Empty;
                var ch = e.KeyChar.ToString();
                var allowed = char.IsDigit(e.KeyChar) ||
                              (decimals > 0 && ch == separator &&
                               text.IndexOf(separator, StringComparison.Ordinal) < 0);
                if (!allowed)
                {
                    e.Handled = true;
                    ShowErrorLine(decimals > 0
                        ? "Numbers only: digits and one decimal point."
                        : "Numbers only: digits.");
                    return;
                }

                try
                {
                    var edit = number.Controls.Count > 0 ? number.Controls[0] as TextBox : null;
                    var start = edit != null ? edit.SelectionStart : 0;
                    var length = edit != null ? edit.SelectionLength : 0;
                    if (start >= 0 && start + length <= text.Length)
                    {
                        var candidate = text.Remove(start, length).Insert(start, ch);
                        string problem;
                        if (!ControlNumberInput.AllowsTyping(candidate, min, max, decimals,
                                CultureInfo.CurrentCulture, out problem))
                        {
                            e.Handled = true;
                            ShowErrorLine(problem);
                        }
                    }
                }
                catch (Exception exception)
                {
                    e.Handled = true;
                    ShowErrorLine("Number refused: " + ControlAppText.OneLine(exception.Message));
                }
            };
            number.KeyPress += keyFilter;
            if (number.Controls.Count > 0)
            {
                number.Controls[0].KeyPress += keyFilter;
            }

            number.Validating += (sender, e) =>
            {
                decimal parsed;
                string problem;
                if (!ControlNumberInput.Validate(number.Text, min, max, decimals,
                        CultureInfo.CurrentCulture, out parsed, out problem))
                {
                    e.Cancel = true;
                    var edit = number.Controls.Count > 0 ? number.Controls[0] as TextBox : null;
                    if (edit != null)
                    {
                        edit.Select(0, edit.Text != null ? edit.Text.Length : 0);
                    }

                    ShowErrorLine(problem);
                }
            };
            number.ValueChanged += (sender, args) =>
            {
                if (_updating || !_connected)
                {
                    return;
                }

                SendSet(key, number.Value.ToString(_inv));
            };
            Register(parent, number);
            return number;
        }

        private CheckBox MakeCheck(Control parent, string text, int x, int y, int width, int height,
            string key)
        {
            var box = new CheckBox
            {
                Text = text,
                Location = new Point(x, y),
                Size = new Size(width, height),
                UseVisualStyleBackColor = true
            };
            box.CheckedChanged += (sender, args) =>
            {
                if (_updating || !_connected)
                {
                    return;
                }

                SendSet(key, box.Checked ? "on" : "off");
            };
            Register(parent, box);
            return box;
        }

        private sealed class ColourButtonTag
        {
            public string Name = string.Empty;
            public string Key = string.Empty;
            public string FallbackHex = string.Empty;
        }

        /// <summary>One colour picker button: shows the chosen hex and sends it to the mod. 1.161.87: the click handler updates the button text as well as the swatch, so the label never shows the old hex after a colour change.</summary>
        private Button MakeColourButton(Control parent, string name, int x, int y, int width, int height,
            string key, string fallbackHex)
        {
            var button = new Button
            {
                Location = new Point(x, y),
                Size = new Size(width, height),
                UseVisualStyleBackColor = false,
                Text = name + ": #" + fallbackHex.ToUpperInvariant(),
                Tag = new ColourButtonTag { Name = name, Key = key, FallbackHex = fallbackHex }
            };
            ApplyColourPreview(button, fallbackHex);
            button.Click += (sender, args) =>
            {
                if (_updating || !_connected)
                {
                    return;
                }

                var tag = button.Tag as ColourButtonTag;
                if (tag == null)
                {
                    return;
                }

                var currentHex = tag.FallbackHex;
                if (_lastStatus != null)
                {
                    currentHex = tag.Key == ControlSettings.EmphasisColourHexKey
                        ? _lastStatus.EmphasisColourHex
                        : _lastStatus.MostRecentColourHex;
                }

                var current = ColourHex.SafeColour(currentHex, tag.FallbackHex);
                using (var dialog = new ColorDialog())
                {
                    dialog.FullOpen = true;
                    dialog.Color = ColourFromHex(current, tag.FallbackHex);
                    if (dialog.ShowDialog(this) != DialogResult.OK)
                    {
                        return;
                    }

                    var chosen = HexColour(dialog.Color);
                    SetColourButton(button, chosen);
                    SendSet(tag.Key, chosen);
                }
            };
            Register(parent, button);
            return button;
        }

        private static Color ColourFromHex(string hex, string fallback)
        {
            var safe = ColourHex.SafeColour(hex, fallback);
            return Color.FromArgb(
                int.Parse(safe.Substring(0, 2), NumberStyles.HexNumber, CultureInfo.InvariantCulture),
                int.Parse(safe.Substring(2, 2), NumberStyles.HexNumber, CultureInfo.InvariantCulture),
                int.Parse(safe.Substring(4, 2), NumberStyles.HexNumber, CultureInfo.InvariantCulture));
        }

        private static string HexColour(Color colour)
        {
            return colour.R.ToString("x2", CultureInfo.InvariantCulture) +
                   colour.G.ToString("x2", CultureInfo.InvariantCulture) +
                   colour.B.ToString("x2", CultureInfo.InvariantCulture);
        }

        private static void SetColourButton(Button button, string hex)
        {
            var tag = button != null ? button.Tag as ColourButtonTag : null;
            if (tag == null)
            {
                return;
            }

            var safe = ColourHex.SafeColour(hex, tag.FallbackHex);
            var text = tag.Name + ": #" + safe.ToUpperInvariant();
            if (button.Text != text)
            {
                button.Text = text;
            }

            ApplyColourPreview(button, safe);
        }

        private static void ApplyColourPreview(Button button, string hex)
        {
            var tag = button != null ? button.Tag as ColourButtonTag : null;
            if (tag == null)
            {
                return;
            }

            var colour = ColourFromHex(hex, tag.FallbackHex);
            var brightness = 0.299 * colour.R + 0.587 * colour.G + 0.114 * colour.B;
            var fore = brightness > 140.0 ? Color.Black : Color.White;
            if (button.BackColor != colour)
            {
                button.BackColor = colour;
            }

            if (button.ForeColor != fore)
            {
                button.ForeColor = fore;
            }
        }

        private void Register(Control parent, Control input)
        {
            parent.Controls.Add(input);
            _inputs.Add(input);
        }

        private void PollStatus()
        {
            try
            {
                if (!_pluginFound)
                {
                    ShowPluginFolderMissing();
                    return;
                }

                var now = UnixNow();
                // 1.156.39: a fresh status file from a crashed game must not keep a
                // stale "Game running" state. Check the game process on every poll.
                var gameRunning = IsGameProcessRunning();
                if (_pluginFound)
                {
                    _presence.Touch(now);
                }

                if (!gameRunning)
                {
                    _connectionGate.SawGameAbsent(now);
                }

                var result = ControlStatusReader.Read(_statusPath, now);
                if (result == null)
                {
                    KeepCurrentOrStale(now);
                    return;
                }

                switch (result.State)
                {
                    case ControlStatusReadState.Ok:
                        ClearStatusError();
                        if (!gameRunning)
                        {
                            ShowNotConnected(false);
                            ShowStatusError("Game is not running; the status file is left from the last session.");
                            return;
                        }

                        if (_connectionGate.IsOldSession(result.Status))
                        {
                            ShowNotConnected(true);
                            return;
                        }

                        ApplyStatusSafely(result.Status);
                        return;
                    case ControlStatusReadState.Missing:
                        if (gameRunning && _connected && _lastStatus != null &&
                            now - _lastStatus.UpdatedUnix <= ControlProtocol.StatusStaleSeconds)
                        {
                            return;
                        }

                        var missingGameRunning = IsGameProcessRunning();
                        ShowNotConnected(missingGameRunning);

                        return;
                    case ControlStatusReadState.Stale:
                        ShowNotConnected(IsGameProcessRunning());
                        ShowStatusError("Status file is old; waiting for the mod.");
                        return;
                    case ControlStatusReadState.Busy:
                        KeepCurrentOrStale(now);
                        ShowStatusError(ControlAppText.OneLine(result.Message));
                        return;
                    case ControlStatusReadState.Invalid:
                        KeepCurrentOrStale(now);
                        if (result.Message.StartsWith("Protocol ", StringComparison.Ordinal))
                        {
                            ShowStatusError("Plugin and app do not match. " + ControlAppText.OneLine(result.Message));
                        }
                        else
                        {
                            ShowStatusError("Status file is corrupt: " + ControlAppText.CorruptDetail(result.Message));
                        }

                        return;
                    case ControlStatusReadState.Unreadable:
                        KeepCurrentOrStale(now);
                        ShowStatusError("Status read failed: " + ControlAppText.OneLine(result.Message));
                        return;
                    default:
                        KeepCurrentOrStale(now);
                        return;
                }
            }
            catch (Exception exception)
            {
                ShowStatusError("Status error: " + ControlAppText.OneLine(exception.Message));
            }
        }

        private void ApplyStatusSafely(ControlStatus status)
        {
            if (status == null)
            {
                return;
            }

            try
            {
                ApplyStatus(status);
            }
            catch (Exception exception)
            {
                ShowErrorLine("Status apply failed: " + ControlAppText.OneLine(exception.Message));
            }
        }

        private void KeepCurrentOrStale(double now)
        {
            if (!IsGameProcessRunning())
            {
                ShowNotConnected(false);
                return;
            }

            if (_connected && _lastStatus != null &&
                now - _lastStatus.UpdatedUnix <= ControlProtocol.StatusStaleSeconds)
            {
                return;
            }

            ShowNotConnected(IsGameProcessRunning());
        }

        private static bool IsGameProcessRunning()
        {
            try
            {
                var processes = Process.GetProcessesByName("Liftoff Micro Drones");
                try
                {
                    return processes != null && processes.Length > 0;
                }
                finally
                {
                    if (processes != null)
                    {
                        for (var i = 0; i < processes.Length; i++)
                        {
                            processes[i].Dispose();
                        }
                    }
                }
            }
            catch
            {
                return false;
            }
        }

        private static double UnixNow()
        {
            return (DateTime.UtcNow - new DateTime(1970, 1, 1, 0, 0, 0, DateTimeKind.Utc)).TotalSeconds;
        }

        private void ShowDisconnected()
        {
            ShowNotConnected(false);
        }

        private void ShowNotConnected(bool gameRunning)
        {
            ClearStatusError();
            _connected = false;
            _lastStatus = null;
            if (gameRunning)
            {
                _lblGame.Text = "Game running - waiting for status";
                _lblGame.ForeColor = Color.DarkGoldenrod;
                _lblMessage.Text = "Status: waiting for the mod status file";
            }
            else
            {
                _lblGame.Text = "Game not running";
                _lblGame.ForeColor = Color.Firebrick;
                _lblMessage.Text = "Status: -";
            }

            _lblVersion.Text = "Version: -";
            _lblSong.Text = "Song: -";
            _lblSource.Text = "Source: -";
            _lblTime.Text = "Playback time: -";
            _lblWatcher.Text = "Watcher: stopped   Listening: off";
            _lblLyric.Text = "Lyric line: -";
            _lblTiming.Text = "Timing: -";
            if (_lblFirstRun != null) { _lblFirstRun.Text = "First run: -"; }
            _lblColour.Text = "Current colour: -";
            _lblOffset.Text = "Offset: 0.0 s";
            _lblOffsetStatus.Text = "Positive = words later. No song yet.";
            _lblOffsetHint.Text = string.Empty;
            _lblPreset.Text = "Current preset: Medium 0.35 m, fit 2.80 m";
            if (_lblLookInfo != null)
            {
                _lblLookInfo.Text = "Palette: -   Fit box: -   Song look: no saved look; start preset";
            }

            if (_lblDwell != null)
            {
                _lblDwell.Text = "Word stay: 1.2 - 8.0 s (shortest 0.3 to 3.0, longest 1.0 to 8.0)";
            }

            SetInputsEnabled(false);
        }

        private void ShowPluginFolderMissing()
        {
            _connected = false;
            _lastStatus = null;
            _lblGame.Text = "Plugin folder not found";
            _lblGame.ForeColor = Color.Firebrick;
            _lblVersion.Text = "Version: -";
            _lblSong.Text = "Song: -";
            _lblSource.Text = "Source: -";
            _lblTime.Text = "Playback time: -";
            _lblWatcher.Text = "Watcher: stopped   Listening: off";
            _lblLyric.Text = "Lyric line: -";
            _lblTiming.Text = "Timing: -";
            if (_lblFirstRun != null) { _lblFirstRun.Text = "First run: -"; }
            _lblMessage.Text = "Status: -";
            _lblColour.Text = "Current colour: -";
            _lblOffset.Text = "Offset: 0.0 s";
            _lblOffsetStatus.Text = "Positive = words later. No song yet.";
            _lblOffsetHint.Text = string.Empty;
            _lblPreset.Text = "Current preset: Medium 0.35 m, fit 2.80 m";
            if (_lblLookInfo != null)
            {
                _lblLookInfo.Text = "Palette: -   Fit box: -   Song look: no saved look; start preset";
            }

            if (_lblDwell != null)
            {
                _lblDwell.Text = "Word stay: 1.2 - 8.0 s (shortest 0.3 to 3.0, longest 1.0 to 8.0)";
            }

            SetInputsEnabled(false);
            ShowErrorLine(_pathMessage);
        }

        /// <summary>Show a short one-line error in the footer instead of crashing.</summary>
        public void ShowErrorLine(string message)
        {
            try
            {
                if (_lblFooter != null && !IsDisposed)
                {
                    _lblFooter.Text = ControlAppText.OneLine(message);
                }
            }
            catch
            {
            }
        }

        /// <summary>Show a status-file error and remember its text so a later good status clears it.</summary>
        private void ShowStatusError(string message)
        {
            ShowErrorLine(message);
            _statusErrorText = ControlAppText.OneLine(message);
        }

        /// <summary>Clear the footer only when it still holds the last status-file error.</summary>
        private void ClearStatusError()
        {
            if (_statusErrorText.Length == 0)
            {
                return;
            }

            try
            {
                if (_lblFooter != null && !IsDisposed && _lblFooter.Text == _statusErrorText)
                {
                    _lblFooter.Text = string.Empty;
                }
            }
            catch
            {
            }

            _statusErrorText = string.Empty;
        }

        private void ApplyStatus(ControlStatus status)
        {
            var wasConnected = _connected;
            _connected = true;
            _lastStatus = status;
            _lblGame.Text = "Game running";
            _lblGame.ForeColor = Color.ForestGreen;
            var pluginVersion = ValueOrDash(status.Version);
            var versionMismatch = !string.Equals(status.Version, ControlProtocol.AppVersion,
                StringComparison.Ordinal);
            _lblVersion.Text = "Version: " + pluginVersion + "   App: " + ControlProtocol.AppVersion +
                               (versionMismatch ? "   VERSION MISMATCH" : string.Empty);
            _lblSong.Text = "Song: " + ValueOrDash(status.Song);
            _lblSource.Text = "Source: " + ValueOrDash(status.Source) +
                              (string.IsNullOrEmpty(status.SourceDetail)
                                  ? string.Empty
                                  : " (" + status.SourceDetail + ")");
            _lblTime.Text = "Playback time: " + TimeText(status);
            _lblWatcher.Text = "Watcher: " + (status.WatcherRunning ? "running" : "stopped") +
                               "   Listening: " + (status.Listening ? "on" : "off");
            _lblLyric.Text = "Lyric line: " + ValueOrDash(status.LyricLine);
            _lblTiming.Text = "Timing: " + ValueOrDash(status.TimingMode);
            _lblFirstRun.Text = "First run: " + ValueOrDash(status.FirstRunState);
            var messageLine = "Status: " + ValueOrDash(status.StatusMessage);
            if (!string.IsNullOrEmpty(status.LastError))
            {
                messageLine += "   Last error: " + status.LastError;
            }

            _lblMessage.Text = messageLine;
            _lblOffset.Text = "Offset: " + ValueOrDash(status.OffsetLabel);
            _lblOffsetStatus.Text = "Positive = words later. " + ValueOrDash(status.OffsetStatus);
            _lblOffsetHint.Text = status.OffsetHint ?? string.Empty;
            if (!string.IsNullOrEmpty(status.OffsetNotice))
            {
                var noticeSignature = LegacyNoticeGate.Signature(_pluginFolder);
                var noticeStatePath = LegacyNoticeGate.StatePath(_controlFolder);
                var noticeSaved = LegacyNoticeGate.ReadSaved(noticeStatePath);
                if (LegacyNoticeGate.ShouldShowOnce(status.OffsetNotice, noticeSignature,
                        noticeSaved, _noticeShownSignature))
                {
                    _noticeShownSignature = noticeSignature;
                    LegacyNoticeGate.Save(noticeStatePath, noticeSignature);
                    try
                    {
                        MessageBox.Show(this, status.OffsetNotice, "Liftoff Lyrics",
                            MessageBoxButtons.OK, MessageBoxIcon.Information);
                    }
                    catch
                    {
                    }
                }
            }
            _lblColour.Text = "Current colour: " + ValueOrDash(status.Colour);
            _lblPreset.Text = "Current preset: " + ValueOrDash(status.Preset) +
                              ", fit " + status.FitBox.ToString("0.00", _inv) + " m";
            if (_lblLookInfo != null)
            {
                _lblLookInfo.Text = "Palette: " + ValueOrDash(status.Palette) +
                                    "   Fit box: " + status.FitBox.ToString("0.00", _inv) + " m" +
                                    "   Song look: " +
                                    (status.HasSavedLook ? "saved for this song" : "no saved look; start preset");
            }

            // 1.156.39: say plainly when a setting changed in memory but the config
            // write failed; never let the app look like the value was saved.
            if (!status.SettingsSaved)
            {
                var saveError = string.IsNullOrEmpty(status.SettingsError)
                    ? "the settings file could not be written"
                    : status.SettingsError;
                ShowStatusError("Setting not saved: " + ControlAppText.OneLine(saveError) +
                                ". It works now but will be lost when the game closes.");
            }

            // 1.156.45: always show the plugin and app versions; never hide a mismatch.
            if (versionMismatch)
            {
                ShowStatusError("Version mismatch: plugin is " + pluginVersion + ", app is " +
                                ControlProtocol.AppVersion + ". Use one release for both.");
            }

            if (!wasConnected)
            {
                SetInputsEnabled(true);
            }

            _updating = true;
            try
            {
                SetChoice(_cmbLookQuality, status.LookQuality);
                SetStyleChoice(_cmbStyle, status.Style);
                SetSignStyleChoice(_cmbSignStyle, status.SignStyle);
                SetNumber(_numTube, status.TubeThickness);
                SetNumber(_numGlow, status.GlowStrength);
                SetNumber(_numWordHeight, status.WordHeight);
                SetNumber(_numVisible, status.MaxVisibleWords);
                SetNumber(_numDistance, status.MaxDistance);
                SetNumber(_numFade, status.FadeOut);
                _chkPlate.Checked = status.Plate;
                _chkShadow.Checked = status.Shadow;
                _chkEmphasis.Checked = status.EmphasisColour;
                _chkRecent.Checked = status.MostRecentColour;
                _chkEmphasisRecent.Checked = ControlSettings.PairOn(status.EmphasisColour,
                    status.MostRecentColour);
                SetColourButton(_btnEmphasisColour, status.EmphasisColourHex);
                SetColourButton(_btnRecentColour, status.MostRecentColourHex);
                _chkAiEmphasis.Checked = status.AiEmphasis;
                _chkAiAuto.Checked = status.AiEmphasisAuto;
                _chkRememberSpots.Checked = status.RememberSpots;
                _chkNextLinePreview.Checked = status.NextLinePreview;
                _chkRememberSongLook.Checked = status.RememberSongLook;
                _chkNudgeLine.Checked = status.NudgeLine;
                _chkKeepCentreClear.Checked = status.KeepCentreClear;
                _chkQuietWhilePaused.Checked = status.QuietWhilePaused;
                _chkHoldFinishedLines.Checked = status.HoldFinishedLines;
                _chkRealBloom.Checked = status.RealBloom;
                _chkGameNeon.Checked = status.UseGameNeonMaterial;
                _chkSteepTightWalls.Checked = status.SteepTightWalls;
                _chkHud.Checked = status.HudDocking;
                _chkOcclusion.Checked = status.OcclusionDocking;
                string modeName;
                _chkTricks.Checked = ControlSettings.TryParseMode(status.Mode, out modeName) &&
                                     modeName == "Tricks";
                _chkDebugPanel.Checked = status.DebugPanel;
                _chkDiagnosticLog.Checked = status.DiagnosticLog;
                _chkPlacement.Checked = status.PlacementOverlay;
                _chkGhost.Checked = status.GhostLine;
                _chkGates.Checked = status.MidairGates;
                _chkOsd.Checked = status.OsdLyrics;
                _chkRememberTiming.Checked = status.RememberTiming;
                SetNumber(_numCueWords, status.CueWords);
                SetNumber(_numCueChars, status.CueChars);
                _lblDwell.Text = "Word stay: " + status.DwellShortest.ToString("0.0", _inv) +
                                 " - " + status.DwellLongest.ToString("0.0", _inv) +
                                 " s (shortest 0.3 to 3.0, longest 1.0 to 8.0)";
            }
            finally
            {
                _updating = false;
            }

            SyncAutoMode(status);
            StepAutoAi();
        }

        private static string ValueOrDash(string value)
        {
            return string.IsNullOrEmpty(value) ? "-" : value;
        }

        private static string TimeText(ControlStatus status)
        {
            if (!status.HasPosition || status.Position < 0.0)
            {
                return "not available";
            }

            var position = FormatTime(status.Position);
            if (status.Duration > 0.0)
            {
                return position + " / " + FormatTime(status.Duration);
            }

            return position;
        }

        private static string FormatTime(double seconds)
        {
            if (double.IsNaN(seconds) || double.IsInfinity(seconds) || seconds < 0.0)
            {
                return "0:00";
            }

            if (seconds > 359999.0)
            {
                seconds = 359999.0;
            }

            var total = (int)Math.Floor(seconds);
            return (total / 60).ToString(CultureInfo.InvariantCulture) + ":" +
                   (total % 60).ToString("00", CultureInfo.InvariantCulture);
        }

        private void SetChoice(ComboBox box, string value)
        {
            if (box.Focused)
            {
                return;
            }

            string canonical;
            if (!ControlSettings.TryParseLookQuality(value, out canonical))
            {
                canonical = ControlSettings.LookQualityDefault;
            }

            var index = box.Items.IndexOf(canonical);
            if (index >= 0 && box.SelectedIndex != index)
            {
                box.SelectedIndex = index;
            }
        }

        private void SetStyleChoice(ComboBox box, string value)
        {
            if (box.Focused)
            {
                return;
            }

            string canonical;
            if (!ControlSettings.TryParseStyle(value, out canonical))
            {
                canonical = ControlSettings.StyleDefault;
            }

            var index = box.Items.IndexOf(canonical);
            if (index >= 0 && box.SelectedIndex != index)
            {
                box.SelectedIndex = index;
            }
        }

        private void SetSignStyleChoice(ComboBox box, string value)
        {
            if (box.Focused)
            {
                return;
            }

            string canonical;
            if (!ControlSettings.TryParseSignStyle(value, out canonical))
            {
                canonical = ControlSettings.SignStyleDefault;
            }

            var index = box.Items.IndexOf(canonical);
            if (index >= 0 && box.SelectedIndex != index)
            {
                box.SelectedIndex = index;
            }
        }

        private static void SetNumber(NumericUpDown number, double value)
        {
            if (number == null || number.Focused || double.IsNaN(value) || double.IsInfinity(value))
            {
                return;
            }

            try
            {
                var low = (double)number.Minimum;
                var high = (double)number.Maximum;
                if (value < low)
                {
                    value = low;
                }

                if (value > high)
                {
                    value = high;
                }

                var next = (decimal)value;
                if (next != number.Value)
                {
                    number.Value = next;
                }
            }
            catch
            {
            }
        }

        private void SetInputsEnabled(bool enabled)
        {
            for (var i = 0; i < _inputs.Count; i++)
            {
                _inputs[i].Enabled = enabled;
            }
        }

        private void SendAction(string action)
        {
            Send(new ControlCommand { Action = action });
        }

        private void SendNudge(double seconds)
        {
            Send(new ControlCommand
            {
                Action = ControlProtocol.Nudge,
                Value = seconds.ToString("0.0", _inv)
            });
        }

        private void SendPreset(string name)
        {
            Send(new ControlCommand { Action = ControlProtocol.Preset, Value = name });
        }

        private void SendSet(string key, string value)
        {
            Send(new ControlCommand { Action = ControlProtocol.Set, Key = key, Value = value });
        }

        private void SendNote(string line)
        {
            var clean = ControlAppText.OneLine(line ?? string.Empty);
            if (clean.Length == 0)
            {
                return;
            }

            Send(new ControlCommand { Action = ControlProtocol.Note, Value = clean });
        }

        private void Send(ControlCommand command)
        {
            if (!_connected)
            {
                return;
            }

            try
            {
                ControlCommandWriter.Write(_commandsFolder, command, Process.GetCurrentProcess().Id,
                    ref _commandCounter);
                if (_statusErrorText.Length == 0)
                {
                    _lblFooter.Text = string.Empty;
                }
            }
            catch (Exception exception)
            {
                ShowErrorLine("Command failed: " + exception.Message);
            }
        }
    }
}
