using System;
using UnityEngine;
using UnityEngine.UI;

namespace LiftoffLyrics
{
    /// <summary>
    /// The shared, independent drawing path: a world-space Canvas with Unity's built-in
    /// Text. It needs no TextMeshPro, no font asset and no custom shader, so a broken TMP
    /// setup cannot stop the words from appearing. Every call is guarded by the caller.
    /// </summary>
    internal static class CanvasTextPath
    {
        public static Font ResolveFont(int size)
        {
            Font font = null;
            try
            {
                // Unity 2022.3 renamed the built-in legacy font to LegacyRuntime.ttf.
                font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            }
            catch (Exception)
            {
                font = null;
            }

            if (font == null)
            {
                try
                {
                    font = Resources.GetBuiltinResource<Font>("Arial.ttf");
                }
                catch (Exception)
                {
                    font = null;
                }
            }

            if (font == null)
            {
                try
                {
                    font = Font.CreateDynamicFontFromOSFont(
                        new[] { "Arial", "Segoe UI", "Tahoma", "Helvetica", "DejaVu Sans" }, size);
                }
                catch (Exception)
                {
                    font = null;
                }
            }

            return font;
        }

        public static GameObject CreateCanvas(string name, Transform parent, float width, float height, float scale)
        {
            var go = new GameObject(name, typeof(RectTransform));
            if (parent != null)
            {
                go.transform.SetParent(parent, false);
            }

            var rect = go.GetComponent<RectTransform>();
            rect.sizeDelta = new Vector2(width, height);
            rect.localPosition = Vector3.zero;
            rect.localRotation = Quaternion.identity;
            rect.localScale = new Vector3(scale, scale, scale);

            var canvas = go.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.WorldSpace;
            canvas.sortingOrder = 50;
            canvas.enabled = true;
            return go;
        }

        public static Text CreateText(GameObject canvasGo, string name, Font font, int fontSize, Color colour,
            TextAnchor alignment)
        {
            var child = new GameObject(name, typeof(RectTransform));
            child.transform.SetParent(canvasGo.transform, false);
            var rect = child.GetComponent<RectTransform>();
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = Vector2.zero;
            rect.offsetMax = Vector2.zero;
            rect.pivot = new Vector2(0.5f, 0.5f);

            var text = child.AddComponent<Text>();
            text.font = font;
            text.fontSize = fontSize;
            text.fontStyle = FontStyle.Normal;
            text.alignment = alignment;
            text.color = colour;
            text.text = string.Empty;
            text.supportRichText = false;
            text.raycastTarget = false;
            text.horizontalOverflow = HorizontalWrapMode.Overflow;
            text.verticalOverflow = VerticalWrapMode.Overflow;
            text.lineSpacing = 1.1f;
            text.enabled = true;
            return text;
        }
    }
}
