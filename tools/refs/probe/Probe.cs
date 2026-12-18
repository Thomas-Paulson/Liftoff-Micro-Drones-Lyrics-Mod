// Offline type-check probe.
//
// This file is not part of the plugin. It exists so that the plugin's API surface can be
// compiled on a machine that does not have Liftoff: Micro Drones installed.
// If this project builds, every Unity / BepInEx / TMP member that the plugin uses exists
// with the expected signature in real reference assemblies.
//
// Build:  /tmp/dotnet/dotnet build tools/refs/probe/Probe.csproj -c Release
using System;
using System.Collections.Generic;
using System.IO;
using BepInEx;
using BepInEx.Configuration;
using TMPro;
using UnityEngine;
using UnityEngine.TextCore.LowLevel;

namespace ProbeNs
{
    [BepInPlugin("com.example.probe", "Probe", "1.0.0")]
    public class ProbePlugin : BaseUnityPlugin
    {
        private ConfigEntry<float> _textHeight;
        private Camera _cam;

        private void Awake()
        {
            _textHeight = Config.Bind("Style", "TextHeight", 0.12f, "World height of one text row, in metres.");
            Logger.LogInfo("probe awake");
            Logger.LogWarning("probe warning");
            Logger.LogError("probe error");

            var go = new GameObject("probe");
            go.hideFlags = HideFlags.HideAndDontSave;
            DontDestroyOnLoad(go);
            go.SetActive(true);
            go.layer = 0;
            go.AddComponent<ProbeBehaviour>();
            Camera.onPreCull += OnPreCull;
        }

        private void OnPreCull(Camera cam)
        {
            if (cam != null && cam.cameraType == CameraType.Game) _cam = cam;
        }

        private void Update()
        {
            float dt = Time.deltaTime;
            float now = Time.time;
            float un = Time.unscaledDeltaTime;
            int frame = Time.frameCount;
            bool playing = Application.isPlaying;
            string dataPath = Application.persistentDataPath;
            Logger.LogInfo(string.Format("{0} {1} {2} {3} {4} {5}", dt, now, un, frame, playing, dataPath));

            if (Input.GetKeyDown(KeyCode.F5) || Input.GetKeyDown(KeyCode.F6) ||
                Input.GetKeyDown(KeyCode.F7) || Input.GetKeyDown(KeyCode.F8) ||
                Input.GetKeyDown(KeyCode.F9) || Input.GetKeyDown(KeyCode.F10) ||
                Input.GetKeyDown(KeyCode.F11))
            {
                Logger.LogInfo("f key");
            }
            if (Input.GetKey(KeyCode.LeftShift) || Input.GetKey(KeyCode.RightShift)) Logger.LogInfo("shift");

            if (_cam == null)
            {
                _cam = Camera.main;
                Camera[] all = Camera.allCameras;
                for (int i = 0; i < all.Length; i++)
                {
                    Camera c = all[i];
                    if (c == null || !c.enabled) continue;
                    if (c.cameraType != CameraType.Game) continue;
                    if (c.targetTexture != null) continue;
                    if (_cam == null || c.depth > _cam.depth) _cam = c;
                }
            }
            if (_cam == null) return;

            Transform ct = _cam.transform;
            Vector3 origin = ct.position;
            Vector3 forward = ct.forward;
            float fov = _cam.fieldOfView;
            int px = _cam.pixelWidth;
            int py = _cam.pixelHeight;
            Vector3 sp = _cam.WorldToScreenPoint(origin + forward * 2f);
            Logger.LogInfo(string.Format("{0} {1} {2} {3} {4} {5} {6} {7}", fov, px, py, sp, forward, ct.right, ct.up, ct.rotation));
        }

        private void ScanWorld()
        {
            int mask = ~0 & ~(1 << LayerMask.NameToLayer("Ignore Raycast"));
            int named = LayerMask.GetMask("Default", "Terrain");
            QueryTriggerInteraction q = QueryTriggerInteraction.Ignore;
            RaycastHit hit;
            if (!Physics.Raycast(Vector3.zero, Vector3.forward, out hit, 12f, mask, q)) return;

            Vector3 p = hit.point;
            Vector3 n = hit.normal;
            float d = hit.distance;
            Collider col = hit.collider;
            Bounds b = col.bounds;
            Vector3 bc = b.center;
            Vector3 be = b.extents;
            Vector3 bs = b.size;
            string cn = col.name;
            Transform ctr = col.transform;
            Logger.LogInfo(string.Format("{0} {1} {2} {3} {4} {5} {6} {7} {8}", p, n, d, bc, be, bs, cn, ctr, named));

            // Surface basis: text lies on the surface, upright for the viewer.
            Vector3 right = Vector3.ProjectOnPlane(Camera.main.transform.right, n).normalized;
            if (right.sqrMagnitude < 0.01f) right = Vector3.ProjectOnPlane(Camera.main.transform.forward, n).normalized;
            Vector3 up = Vector3.Cross(n, right).normalized;
            Quaternion rot = Quaternion.LookRotation(n, up);
            Quaternion e = Quaternion.Euler(-12f, 20f, 0f);
            float dot = Vector3.Dot(n, (Camera.main.transform.position - p).normalized);
            float w = Mathf.Clamp(be.magnitude, 0.3f, 2.5f);
            float h = Mathf.Clamp01(dot) + Mathf.Lerp(0.1f, 0.4f, 0.5f) + Mathf.Abs(1f) + Mathf.Min(1, 2) + Mathf.Max(1, 2) + Mathf.FloorToInt(2.7f);
            Logger.LogInfo(string.Format("{0} {1} {2} {3} {4} {5}", right, up, rot, e, w, h));

            Light[] lights = UnityEngine.Object.FindObjectsOfType<Light>();
            for (int i = 0; i < lights.Length; i++)
            {
                Light l = lights[i];
                if (l == null || !l.enabled) continue;
                Logger.LogInfo(string.Format("{0} {1} {2} {3}", l.color, l.intensity, l.range, l.type));
            }
            Color ambient = RenderSettings.ambientLight;
            Logger.LogInfo(ambient.ToString());
        }

        private void BuildText()
        {
            Font osFont = Font.CreateDynamicFontFromOSFont("Segoe UI", 64);
            Font builtin = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            Font font = osFont != null ? osFont : builtin;
            if (font == null) return;

            // Legacy TextMesh path (always available in a built Unity player).
            var go = new GameObject("lyricRow");
            var tm = go.AddComponent<TextMesh>();
            tm.font = font;
            tm.text = "hello world";
            tm.fontSize = 64;
            tm.characterSize = 0.1f;
            tm.anchor = TextAnchor.MiddleCenter;
            tm.alignment = TextAlignment.Center;
            tm.color = new Color(1f, 0.6f, 0.2f, 0.8f);
            tm.offsetZ = 0.01f;
            tm.richText = false;
            var mr = go.GetComponent<MeshRenderer>();
            if (mr != null)
            {
                Material shared = mr.sharedMaterial;
                shared.EnableKeyword("OUTLINE_ON");
                shared.SetFloat("_OutlineWidth", 0.2f);
                shared.SetColor("_OutlineColor", Color.black);
                shared.color = Color.white;
            }

            float lineHeightPx = font.lineHeight;
            CharacterInfo ci;
            bool got = font.GetCharacterInfo('M', out ci, 64, FontStyle.Normal);
            float advance = got ? ci.advance : lineHeightPx;
            Material fontMat = font.material;

            // TextMeshPro path (needs the game's Unity.TextMeshPro.dll at runtime).
            var tgo = new GameObject("lyricRowTmp");
            var tmp = tgo.AddComponent<TextMeshPro>();
            TMP_FontAsset fa = TMP_Settings.defaultFontAsset;
            if (fa == null)
            {
                fa = TMP_FontAsset.CreateFontAsset(font, 64, 6, GlyphRenderMode.SDFAA, 512, 512, AtlasPopulationMode.Dynamic, false);
            }
            if (fa != null)
            {
                tmp.font = fa;
                tmp.fontSize = 36f;
                tmp.enableAutoSizing = false;
                tmp.fontSizeMin = 8f;
                tmp.fontSizeMax = 72f;
                tmp.alignment = TextAlignmentOptions.Center;
                tmp.fontStyle = FontStyles.Bold;
                tmp.color = new Color(0.4f, 1f, 0.9f, 0.9f);
                tmp.richText = false;
                tmp.enableWordWrapping = false;
                tmp.overflowMode = TextOverflowModes.Overflow;
                tmp.characterSpacing = 0f;
                tmp.lineSpacing = 0f;
                tmp.margin = new Vector4(0.1f, 0.1f, 0.1f, 0.1f);
                tmp.enableKerning = true;
                tmp.text = "hello world";
                tmp.ForceMeshUpdate(true, true);
                Vector2 pref = tmp.GetPreferredValues("hello world");
                Vector2 pref2 = tmp.GetPreferredValues();
                Renderer tr = tmp.renderer;
                Material tmpMat = tmp.fontSharedMaterial;
                if (tmpMat != null)
                {
                    tmpMat.EnableKeyword("OUTLINE_ON");
                    tmpMat.SetFloat("_OutlineWidth", 0.25f);
                    tmpMat.SetColor("_OutlineColor", new Color(0, 0, 0, 1));
                    tmpMat.SetFloat("_FaceDilate", 0.1f);
                }
                Logger.LogInfo(string.Format("{0} {1} {2} {3} {4} {5} {6} {7}", pref, pref2, tr, tmpMat, fa.material, fa.atlasTexture, fa.faceInfo.lineHeight, advance));
                var t2 = tgo.GetComponent<TMP_Text>();
                if (t2 != null) t2.text = "again";
                var shader = Shader.Find("TextMeshPro/Distance Field");
                if (shader != null) Logger.LogInfo(shader.name);
            }

            Logger.LogInfo(string.Format("{0} {1} {2}", lineHeightPx, fontMat, mr));
            UnityEngine.Object.Destroy(go);
            UnityEngine.Object.Destroy(tgo);
        }

        private void ReadFiles()
        {
            string dir = Path.Combine(Application.persistentDataPath, "lyrics");
            if (!Directory.Exists(dir)) Directory.CreateDirectory(dir);
            string[] files = Directory.GetFiles(dir, "*.lrc", SearchOption.AllDirectories);
            for (int i = 0; i < files.Length; i++)
            {
                string text = File.ReadAllText(files[i]);
                Logger.LogInfo(text.Length.ToString());
            }
            var list = new List<string>(files);
            list.Sort(StringComparer.OrdinalIgnoreCase);
        }
    }

    public class ProbeBehaviour : MonoBehaviour
    {
        private void Update()
        {
            transform.position = transform.position + Vector3.one * Time.deltaTime;
            transform.rotation = Quaternion.identity;
            transform.localScale = Vector3.one * 0.1f;
        }
    }
}
