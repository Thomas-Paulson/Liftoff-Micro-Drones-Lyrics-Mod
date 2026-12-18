using UnityEngine;

namespace LiftoffLyrics
{
    /// <summary>
    /// A sample of the light at one point in the level: the colour the light has there, how
    /// bright it is, how dark the room is, and how warm the light is.
    /// </summary>
    internal struct NeonLight
    {
        public Color Colour;
        public float Luminance;
        public float Night;
        public float Warmth;

        public static NeonLight Neutral
        {
            get
            {
                return new NeonLight
                {
                    Colour = new Color(0.72f, 0.74f, 0.80f),
                    Luminance = 0.6f,
                    Night = 0.3f,
                    Warmth = 0f
                };
            }
        }
    }

    /// <summary>
    /// Reads the scene's own light: the ambient colour, the sun, and the nearest lamp to each
    /// sign. Refreshed a few times a second, never per frame, so the glow follows the room
    /// without cost.
    /// </summary>
    internal sealed class NeonLightProbe
    {
        private const float Range = 14f;
        private const int MaxLights = 24;

        private readonly Light[] _lights = new Light[MaxLights];
        private int _lightCount;
        private double _nextRefresh;

        public int LightCount
        {
            get { return _lightCount; }
        }

        /// <summary>Re-read the lights in the scene. Done every few seconds, not every frame.</summary>
        public void Refresh(double now, bool force)
        {
            if (!force && now < _nextRefresh)
            {
                return;
            }

            _nextRefresh = now + 3.0;
            _lightCount = 0;
            Light[] found;
            try
            {
                found = Object.FindObjectsOfType<Light>();
            }
            catch (System.Exception)
            {
                return;
            }

            for (var i = 0; i < found.Length && _lightCount < MaxLights; i++)
            {
                var light = found[i];
                if (light == null || !light.enabled || light.intensity <= 0.01f)
                {
                    continue;
                }

                _lights[_lightCount++] = light;
            }
        }

        /// <summary>The light that reaches a sign at this point, facing this way.</summary>
        public NeonLight At(Vector3 point, Vector3 normal)
        {
            var ambient = RenderSettings.ambientLight;
            var ambientStrength = 0.45f * Mathf.Max(0.1f, RenderSettings.ambientIntensity);
            var colour = ambient * ambientStrength;
            var luminance = colour.grayscale;

            var sun = RenderSettings.sun;
            if (sun != null && sun.enabled && sun.intensity > 0.01f)
            {
                var facing = Mathf.Clamp01(Vector3.Dot(normal, -sun.transform.forward) * 0.5f + 0.5f);
                var add = sun.color * (sun.intensity * (0.25f + 0.75f * facing) * 0.35f);
                colour += add;
                luminance += add.grayscale;
            }

            for (var i = 0; i < _lightCount; i++)
            {
                var light = _lights[i];
                if (light == null || !light.enabled)
                {
                    continue;
                }

                var toLight = light.transform.position - point;
                var distance = toLight.magnitude;
                if (distance > Range || (light.type != LightType.Directional && distance > light.range))
                {
                    continue;
                }

                var facing = light.type == LightType.Directional
                    ? Mathf.Clamp01(Vector3.Dot(normal, -light.transform.forward) * 0.5f + 0.5f)
                    : Mathf.Clamp01(Vector3.Dot(normal, -toLight / Mathf.Max(0.01f, distance)) * 0.5f + 0.5f);
                var falloff = light.type == LightType.Directional
                    ? 1f
                    : 1f / (1f + distance * distance * 0.30f);
                var add = light.color * (light.intensity * falloff * (0.30f + 0.70f * facing) * 0.55f);
                colour += add;
                luminance += add.grayscale;
            }

            var sample = new NeonLight();
            sample.Colour = colour;
            sample.Luminance = Mathf.Clamp(luminance, 0.05f, 4f);

            // A dark room: the halo opens up and the glass runs cooler.
            sample.Night = Mathf.Clamp01(1f - sample.Luminance * 1.1f);
            var chroma = (colour.r - colour.b) / Mathf.Max(0.05f, colour.grayscale);
            sample.Warmth = Mathf.Clamp(chroma, -1f, 1f);
            return sample;
        }
    }
}
