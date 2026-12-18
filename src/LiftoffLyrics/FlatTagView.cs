using System;
using System.Collections.Generic;
using System.Diagnostics;
using LiftoffLyrics.Core;
using UnityEngine;

namespace LiftoffLyrics
{
    /// <summary>
    /// A panel on the monitor that shows where the words are, for checking the look and the
    /// timing before the headset goes on. It is a drawing, not a second camera: every block
    /// of words is projected to the screen and drawn as flat text, using the placement the
    /// real painters already did. The panel is only for the game window.
    ///
    /// It never starts or talks to VR. If the game camera reports stereo rendering (the
    /// headset is on), the panel switches itself off and stays off for that frame.
    /// </summary>
    internal sealed class FlatTagView : MonoBehaviour
    {
        private readonly List<BlockInfo> _blocks = new List<BlockInfo>(32);
        private GUIStyle _style;
        private GUIStyle _caption;
        private GUIStyle _demo;
        private GUIStyle _demoCaption;
        private Color _panelColour = new Color(0.03f, 0.04f, 0.06f, 0.88f);

        public SurfacePainter Painter;
        public MidairView Midair;
        public Camera ViewCamera;
        public string Caption = string.Empty;

        /// <summary>The shared guard: a fault in the panel turns the panel off, not the game.</summary>
        public FaultGuard Guard;

        private Action _drawStep;
        private static readonly double MsPerTick = 1000.0 / Stopwatch.Frequency;

        /// <summary>Called with the milliseconds this panel spent drawing, when it is on.</summary>
        public Action<double> DrawCost;

        /// <summary>0 = off, 1 = walls, 2 = gates.</summary>
        public int Mode { get; private set; }

        public void Next()
        {
            Mode = (Mode + 1) % 3;
        }

        public void Off()
        {
            Mode = 0;
        }

        private void OnGUI()
        {
            if (Mode == 0)
            {
                return;
            }

            var started = Stopwatch.GetTimestamp();
            try
            {
                if (Guard != null)
                {
                    if (_drawStep == null)
                    {
                        _drawStep = Draw;
                    }

                    Guard.Run(Parts.FlatPanel, _drawStep);
                    return;
                }

                try
                {
                    Draw();
                }
                catch (Exception)
                {
                    // The monitor panel is an entry point too. It never throws into the game.
                    Mode = 0;
                }
            }
            finally
            {
                if (DrawCost != null)
                {
                    var ms = (Stopwatch.GetTimestamp() - started) * MsPerTick;
                    DrawCost(ms);
                }
            }
        }

        private void Draw()
        {
            if (Mode == 0)
            {
                return;
            }

            var cam = ViewCamera;
            if (cam == null)
            {
                return;
            }

            // The headset is on: no panel on the mirror, nothing else to do.
            if (cam.stereoEnabled)
            {
                Mode = 0;
                return;
            }

            if (Event.current == null || Event.current.type != EventType.Repaint)
            {
                return;
            }

            var width = Mathf.Min(Screen.width * 0.46f, 880f);
            var height = width * 0.5625f;
            var panel = new Rect(16f, 16f, width, height);

            var old = GUI.color;
            GUI.color = _panelColour;
            GUI.DrawTexture(panel, Texture2D.whiteTexture);
            GUI.color = old;

            DrawBorder(panel);

            if (_style == null)
            {
                _style = new GUIStyle(GUI.skin.label)
                {
                    wordWrap = false,
                    alignment = TextAnchor.MiddleCenter,
                    richText = false,
                    clipping = TextClipping.Overflow
                };
            }

            if (_caption == null)
            {
                _caption = new GUIStyle(GUI.skin.label)
                {
                    fontSize = 13,
                    alignment = TextAnchor.UpperLeft
                };
            }

            _blocks.Clear();
            if (Mode == 1 && Painter != null)
            {
                Painter.CollectBlocks(_blocks);
            }
            else if (Mode == 2 && Midair != null)
            {
                Midair.CollectBlocks(_blocks);
            }

            var drawn = 0;
            for (var i = 0; i < _blocks.Count; i++)
            {
                var block = _blocks[i];
                if (string.IsNullOrEmpty(block.Text))
                {
                    continue;
                }

                var rows = Mathf.Max(1, block.Rows);
                var vp = cam.WorldToViewportPoint(block.Position);
                if (vp.z <= 0.05f)
                {
                    continue;
                }

                var top = cam.WorldToViewportPoint(block.Position + Vector3.up * (block.RowHeight * rows));
                var y0 = (1f - vp.y) * panel.height;
                var y1 = (1f - top.y) * panel.height;
                var blockPixels = Mathf.Abs(y1 - y0);
                if (blockPixels < 2f)
                {
                    continue;
                }

                var rowPixels = blockPixels / rows;
                var x = panel.x + vp.x * panel.width;
                var y = panel.y + y0;

                _style.fontSize = Mathf.Clamp(Mathf.RoundToInt(rowPixels * 0.78f), 7, 32);
                var colour = block.Colour;
                colour.a = Mathf.Clamp01(block.Alpha);
                _style.normal.textColor = colour;

                var box = new Rect(x - panel.width * 0.45f, y - blockPixels * 0.5f,
                    panel.width * 0.9f, blockPixels);
                GUI.Label(box, block.Text, _style);
                drawn++;
            }

            if (Mode == 1)
            {
                DrawHighlightDemo(panel);
            }

            var modeName = Mode == 1 ? "walls" : "gates";
            var captionText = "FLAT TEST - " + modeName + " - " + drawn + " block(s)" +
                              (Caption.Length > 0 ? " - " + Caption : string.Empty) +
                              "\nNumpad *: walls / gates / off";
            _caption.normal.textColor = new Color(0.95f, 0.95f, 0.95f, 0.95f);
            GUI.Label(new Rect(panel.x + 8f, panel.y + 6f, panel.width - 16f, 40f), captionText, _caption);
        }

        /// <summary>
        /// The ten-second check: one piece with the first word bright, then half, then all.
        /// The dim base is the whole phrase and the bright words are drawn over it, which is
        /// the same split the world pieces use. It is a drawing, so it does not need a song.
        /// </summary>
        private void DrawHighlightDemo(Rect panel)
        {
            if (_demo == null)
            {
                _demo = new GUIStyle(GUI.skin.label)
                {
                    fontSize = 18,
                    alignment = TextAnchor.MiddleLeft,
                    richText = false,
                    clipping = TextClipping.Overflow
                };
                _demoCaption = new GUIStyle(_caption)
                {
                    fontSize = 12,
                    alignment = TextAnchor.UpperLeft
                };
            }

            var strip = new Rect(panel.x, panel.yMax - 74f, panel.width, 74f);
            var old = GUI.color;
            GUI.color = new Color(0f, 0f, 0f, 0.55f);
            GUI.DrawTexture(strip, Texture2D.whiteTexture);
            GUI.color = old;

            var phase = (int)(Time.unscaledTime % 9.0 / 3.0);
            var lit = phase == 0 ? 1 : (phase == 1 ? 2 : 4);
            const string full = "we can burn brighter";
            var prefix = lit >= 4 ? full : (lit == 2 ? "we can" : "we");

            var baseColor = new Color(1f, 1f, 1f, 0.42f);
            _demo.normal.textColor = baseColor;
            GUI.Label(new Rect(strip.x + 12f, strip.y + 8f, strip.width - 24f, 26f), full, _demo);
            _demo.normal.textColor = Color.white;
            GUI.Label(new Rect(strip.x + 12f, strip.y + 8f, strip.width - 24f, 26f), prefix, _demo);

            _demoCaption.normal.textColor = new Color(0.95f, 0.95f, 0.95f, 0.95f);
            var label = phase == 0 ? "first word lit" : (phase == 1 ? "half lit" : "all lit");
            GUI.Label(new Rect(strip.x + 12f, strip.y + 38f, strip.width - 24f, 30f),
                "HIGHLIGHT TEST - " + label + " - base dim, bright layer full colour (3 s each)",
                _demoCaption);
        }

        private static void DrawBorder(Rect panel)
        {
            var old = GUI.color;
            GUI.color = new Color(1f, 1f, 1f, 0.35f);
            GUI.DrawTexture(new Rect(panel.x, panel.y, panel.width, 1f), Texture2D.whiteTexture);
            GUI.DrawTexture(new Rect(panel.x, panel.yMax - 1f, panel.width, 1f), Texture2D.whiteTexture);
            GUI.DrawTexture(new Rect(panel.x, panel.y, 1f, panel.height), Texture2D.whiteTexture);
            GUI.DrawTexture(new Rect(panel.xMax - 1f, panel.y, 1f, panel.height), Texture2D.whiteTexture);
            GUI.color = old;
        }
    }
}
