using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;

namespace LiftoffLyrics.Core
{
    /// <summary>
    /// 1.161.16: real bloom numbers for the neon signs. The sign colour is written as an
    /// HDR emissive value above white so the game's own bloom picks it up. Values are
    /// clamped at a safe ceiling, and the albedo stays dark so only the emission drives
    /// the bloom. Pure math: no Unity types, no allocations, safe to call every frame.
    /// </summary>
    public static class RealBloomPlan
    {
        public const double White = 1.0;
        public const double DayGain = 2.20;
        public const double NightGain = 1.70;
        public const double LayerGain = 1.15;
        public const double MaxEmissive = 6.0;
        public const double GhostGain = 1.45;
        public const double GhostMaxEmissive = 4.0;
        public const double AlbedoShare = 0.06;
        public const double MinBloomIntensity = 0.01;

        /// <summary>Gain for the sign tube: brighter in a bright room, still above white at night.</summary>
        public static double Gain(double night, bool layer)
        {
            var t = Clamp01(night);
            var gain = NightGain + (DayGain - NightGain) * t;
            return layer ? gain * LayerGain : gain;
        }

        /// <summary>Gain for an emphasis ghost copy.</summary>
        public static double Ghost(double night)
        {
            var t = Clamp01(night);
            return GhostGain + 0.35 * t;
        }

        /// <summary>One HDR emissive channel. Non-finite input becomes 0 and the result is clamped.</summary>
        public static float Emissive(float channel, double gain, double max)
        {
            if (float.IsNaN(channel) || float.IsInfinity(channel) || double.IsNaN(gain) || double.IsInfinity(gain))
            {
                return 0f;
            }

            var value = channel * gain;
            if (value <= 0.0)
            {
                return 0f;
            }

            if (double.IsNaN(max) || max <= 0.0)
            {
                return 0f;
            }

            return (float)Math.Min(value, max);
        }

        /// <summary>Clamp an already computed HDR value into 0..max.</summary>
        public static float ClampEmissive(float value, double max)
        {
            if (float.IsNaN(value) || value <= 0f)
            {
                return 0f;
            }

            var ceiling = max > 0.0 ? max : MaxEmissive;
            return value > ceiling ? (float)ceiling : value;
        }

        /// <summary>Dark albedo for an emissive material so emission, not albedo, lights the sign.</summary>
        public static float Albedo(float channel, double gain)
        {
            if (float.IsNaN(channel) || float.IsInfinity(channel) || double.IsNaN(gain) || double.IsInfinity(gain))
            {
                return 0f;
            }

            var lit = Clamp01(channel) * gain;
            return (float)(Clamp01(lit) * AlbedoShare);
        }

        public static float Clamp01(float value)
        {
            if (float.IsNaN(value) || value <= 0f)
            {
                return 0f;
            }

            return value >= 1f ? 1f : value;
        }

        public static double Clamp01(double value)
        {
            if (double.IsNaN(value) || value <= 0.0)
            {
                return 0.0;
            }

            return value >= 1.0 ? 1.0 : value;
        }

        /// <summary>True when at least one RGB channel is strictly above white (after the HDR gain).</summary>
        public static bool IsAboveWhite(float r, float g, float b)
        {
            return r > White || g > White || b > White;
        }

        /// <summary>Short line for the first-run report.</summary>
        public static string Describe()
        {
            return "HDR emissive gain " + DayGain.ToString("0.00", CultureInfo.InvariantCulture) + " day / " +
                   NightGain.ToString("0.00", CultureInfo.InvariantCulture) + " night, ceiling " +
                   MaxEmissive.ToString("0.0", CultureInfo.InvariantCulture) +
                   ", albedo " + AlbedoShare.ToString("0.00", CultureInfo.InvariantCulture);
        }
    }

    /// <summary>What the game probe found for one material or shader with "neon" in its name.</summary>
    public sealed class GameNeonMaterialInfo
    {
        public string Material = string.Empty;
        public string Shader = string.Empty;
        public string EmissionProperty = string.Empty;
        public string EmissionColour = string.Empty;
        public float EmissionIntensity = 1f;
        public float EmissionPeak;
        public bool InScene;
        public bool Usable;
        public string Reason = string.Empty;
    }

    /// <summary>
    /// 1.161.16: pure rules for the game neon material probe. The plugin does the Unity
    /// and reflection work; this class matches names, picks the best material, extracts
    /// printable names from asset files and formats the plain report lines.
    /// </summary>
    public static class GameNeonPlan
    {
        public static readonly string[] EmissionProperties =
        {
            "_EmissionColor", "_EmissiveColor", "_Emission", "_EmissionTint", "_EmitColor"
        };

        public static readonly string[] IntensityProperties =
        {
            "_EmissionIntensity", "_EmissiveIntensity", "_EmissionStrength", "_GlowIntensity"
        };

        public static bool NameHasNeon(string name)
        {
            return !string.IsNullOrEmpty(name) &&
                   name.IndexOf("neon", StringComparison.OrdinalIgnoreCase) >= 0;
        }

        public static bool ShaderHasNeon(string shaderName)
        {
            return NameHasNeon(shaderName);
        }

        /// <summary>Can the mod put this game material on its own mesh?</summary>
        public static bool IsUsable(string materialName, string shaderName, string emissionProperty, out string reason)
        {
            if (string.IsNullOrEmpty(shaderName))
            {
                reason = "shader is missing";
                return false;
            }

            if (shaderName.IndexOf("InternalError", StringComparison.OrdinalIgnoreCase) >= 0 ||
                shaderName.IndexOf("error", StringComparison.OrdinalIgnoreCase) >= 0 && shaderName.Length <= 16)
            {
                reason = "shader failed to load (InternalError)";
                return false;
            }

            if (string.IsNullOrEmpty(emissionProperty))
            {
                reason = "no emission colour property";
                return false;
            }

            reason = string.Empty;
            return true;
        }

        /// <summary>Pick the best usable neon material: a neon-named material first, then a neon shader.</summary>
        public static int Score(GameNeonMaterialInfo info)
        {
            if (info == null || !info.Usable)
            {
                return -1;
            }

            var score = 1;
            if (ShaderHasNeon(info.Shader))
            {
                score += 2;
            }

            if (NameHasNeon(info.Material))
            {
                score += 4;
            }

            if (info.InScene)
            {
                score += 1;
            }

            return score;
        }

        public static GameNeonMaterialInfo Pick(IList<GameNeonMaterialInfo> candidates)
        {
            if (candidates == null)
            {
                return null;
            }

            GameNeonMaterialInfo best = null;
            var bestScore = 0;
            for (var i = 0; i < candidates.Count; i++)
            {
                var score = Score(candidates[i]);
                if (score > bestScore)
                {
                    bestScore = score;
                    best = candidates[i];
                }
            }

            return best;
        }

        /// <summary>One plain sentence about the materials found in the running game.</summary>
        public static string FormatMaterials(IList<GameNeonMaterialInfo> found, int scanned)
        {
            var checkedText = scanned.ToString(CultureInfo.InvariantCulture) + " loaded material(s)";
            if (found == null || found.Count == 0)
            {
                return "materials: no material or shader named neon in " + checkedText +
                       "; keeping our own material";
            }

            GameNeonMaterialInfo usable = null;
            GameNeonMaterialInfo unusable = null;
            for (var i = 0; i < found.Count; i++)
            {
                if (found[i].Usable)
                {
                    if (usable == null || Score(found[i]) > Score(usable))
                    {
                        usable = found[i];
                    }
                }
                else if (unusable == null)
                {
                    unusable = found[i];
                }
            }

            if (usable != null)
            {
                return "materials: " + found.Count.ToString(CultureInfo.InvariantCulture) +
                       " neon name(s) in " + checkedText + "; usable " + Clip(usable.Material, 48) +
                       " (shader " + Clip(usable.Shader, 64) + ", " + usable.EmissionProperty + " " +
                       usable.EmissionColour + ", intensity " +
                       usable.EmissionIntensity.ToString("0.00", CultureInfo.InvariantCulture) + ")";
            }

            return "materials: " + found.Count.ToString(CultureInfo.InvariantCulture) +
                   " neon name(s) in " + checkedText + "; not usable: " +
                   Clip(unusable != null ? unusable.Material : "?", 48) + " (" +
                   (unusable != null && !string.IsNullOrEmpty(unusable.Reason) ? unusable.Reason : "no reason") +
                   "); keeping our own material";
        }

        public static string FormatReflection(IList<string> matches, int assemblies, int types)
        {
            var where = assemblies.ToString(CultureInfo.InvariantCulture) + " assembly(ies), " +
                        types.ToString(CultureInfo.InvariantCulture) + " type(s)";
            if (matches == null || matches.Count == 0)
            {
                return "assemblies: no type or member named neon in " + where;
            }

            var sb = new StringBuilder();
            sb.Append("assemblies: ").Append(matches.Count.ToString(CultureInfo.InvariantCulture))
              .Append(" neon name(s) in ").Append(where).Append(": ");
            var shown = Math.Min(matches.Count, 4);
            for (var i = 0; i < shown; i++)
            {
                if (i > 0)
                {
                    sb.Append(", ");
                }

                sb.Append(Clip(matches[i], 48));
            }

            if (matches.Count > shown)
            {
                sb.Append(" (+").Append((matches.Count - shown).ToString(CultureInfo.InvariantCulture)).Append(" more)");
            }

            return sb.ToString();
        }

        public static string FormatAssets(IList<string> names, int files)
        {
            var where = files.ToString(CultureInfo.InvariantCulture) + " asset file(s)";
            if (names == null || names.Count == 0)
            {
                return "asset names: no neon name in " + where;
            }

            var sb = new StringBuilder();
            sb.Append("asset names: ").Append(names.Count.ToString(CultureInfo.InvariantCulture))
              .Append(" neon name(s) in ").Append(where).Append(": ");
            var shown = Math.Min(names.Count, 8);
            for (var i = 0; i < shown; i++)
            {
                if (i > 0)
                {
                    sb.Append(", ");
                }

                sb.Append(Clip(names[i], 40));
            }

            if (names.Count > shown)
            {
                sb.Append(" (+").Append((names.Count - shown).ToString(CultureInfo.InvariantCulture)).Append(" more)");
            }

            return sb.ToString();
        }

        /// <summary>True when a type name looks like a post-processing bloom layer or effect.</summary>
        public static bool LooksLikeBloomType(string typeName)
        {
            if (string.IsNullOrEmpty(typeName))
            {
                return false;
            }

            return typeName.IndexOf("PostProcessLayer", StringComparison.OrdinalIgnoreCase) >= 0 ||
                   typeName.IndexOf("AmplifyBloom", StringComparison.OrdinalIgnoreCase) >= 0 ||
                   string.Equals(typeName, "Bloom", StringComparison.OrdinalIgnoreCase);
        }

        /// <summary>
        /// Pull printable ASCII runs that contain "neon" out of an asset file. No Unity
        /// call, no allocation per byte beyond the small runs, bounded by max names.
        /// </summary>
        public static string[] ExtractNeonNames(byte[] bytes, int max)
        {
            if (bytes == null || bytes.Length == 0 || max <= 0)
            {
                return new string[0];
            }

            var names = new List<string>();
            var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            var run = new StringBuilder(64);
            for (var i = 0; i <= bytes.Length; i++)
            {
                var b = i < bytes.Length ? bytes[i] : (byte)0;
                if (b >= 0x20 && b <= 0x7E)
                {
                    if (run.Length < 96)
                    {
                        run.Append((char)b);
                    }

                    continue;
                }

                if (run.Length >= 4)
                {
                    var text = run.ToString();
                    if (NameHasNeon(text) && seen.Add(text))
                    {
                        names.Add(text);
                        if (names.Count >= max)
                        {
                            break;
                        }
                    }
                }

                run.Length = 0;
            }

            names.Sort(StringComparer.OrdinalIgnoreCase);
            return names.ToArray();
        }

        public static string Clip(string text, int max)
        {
            if (string.IsNullOrEmpty(text))
            {
                return "-";
            }

            var clean = text.Replace('\r', ' ').Replace('\n', ' ').Trim();
            if (clean.Length <= max)
            {
                return clean;
            }

            return clean.Substring(0, max - 3) + "...";
        }
    }
}
