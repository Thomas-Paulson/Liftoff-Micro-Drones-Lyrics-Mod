using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Reflection;
using System.Text;
using System.Threading;
using LiftoffLyrics.Core;
using UnityEngine;

namespace LiftoffLyrics
{
    /// <summary>
    /// 1.161.16: one-time search of the game for its own neon sign material.
    /// The main-thread part looks at loaded scene materials (name, shader, emission
    /// colour and intensity). One background worker reads the loaded assemblies by
    /// reflection and scans the game's asset files by name for "neon" strings, then
    /// stops. The report reads cached strings; nothing here runs on a game frame.
    /// </summary>
    internal static class GameNeonProbe
    {
        private static readonly object Gate = new object();
        private static bool _offlineStarted;
        private static bool _mainScanned;
        private static Material _bestMaterial;
        private static string _materialLine = "not checked yet";
        private static string _reflectionLine = "not checked yet";
        private static string _assetLine = "not checked yet";

        public static Material BestMaterial
        {
            get { return _bestMaterial; }
        }

        public static bool Usable
        {
            get { return _bestMaterial != null; }
        }

        public static string Line
        {
            get
            {
                string materials;
                string reflection;
                string assets;
                lock (Gate)
                {
                    materials = _materialLine;
                    reflection = _reflectionLine;
                    assets = _assetLine;
                }

                return materials + " | " + reflection + " | " + assets;
            }
        }

        public static string MaterialLine
        {
            get { lock (Gate) { return _materialLine; } }
        }

        public static string ReflectionLine
        {
            get { lock (Gate) { return _reflectionLine; } }
        }

        public static string AssetLine
        {
            get { lock (Gate) { return _assetLine; } }
        }

        /// <summary>Start the one background worker; safe to call many times.</summary>
        public static void StartOffline(string dataPath)
        {
            lock (Gate)
            {
                if (_offlineStarted)
                {
                    return;
                }

                _offlineStarted = true;
            }

            try
            {
                var folder = dataPath ?? string.Empty;
                ThreadPool.QueueUserWorkItem(state => ScanOffline(folder));
            }
            catch (Exception exception)
            {
                lock (Gate)
                {
                    _reflectionLine = "assemblies: could not start reflection check: " +
                                      GameNeonPlan.Clip(exception.Message, 80);
                    _assetLine = "asset names: not checked";
                }
            }
        }

        /// <summary>
        /// Main-thread scan of the loaded materials. Returns the best usable game neon
        /// material, or null. Reads only, never changes a game object.
        /// </summary>
        public static Material ScanMain()
        {
            if (_mainScanned)
            {
                return _bestMaterial;
            }

            _mainScanned = true;
            try
            {
                var found = new List<GameNeonMaterialInfo>(8);
                var materials = new List<Material>(64);
                var seen = new HashSet<int>();
                var all = Resources.FindObjectsOfTypeAll<Material>();
                if (all != null)
                {
                    for (var i = 0; i < all.Length; i++)
                    {
                        var material = all[i];
                        if (material == null)
                        {
                            continue;
                        }

                        if ((material.hideFlags & HideFlags.HideAndDontSave) != 0)
                        {
                            // Our own sign materials and Unity internals are hidden this way.
                            continue;
                        }

                        if (seen.Add(material.GetInstanceID()))
                        {
                            materials.Add(material);
                        }
                    }
                }

                // Renderers in the scene may hold material instances as well.
                var renderers = UnityEngine.Object.FindObjectsOfType<Renderer>();
                if (renderers != null)
                {
                    for (var i = 0; i < renderers.Length; i++)
                    {
                        var renderer = renderers[i];
                        if (renderer == null)
                        {
                            continue;
                        }

                        Material[] shared;
                        try
                        {
                            shared = renderer.sharedMaterials;
                        }
                        catch
                        {
                            continue;
                        }

                        if (shared == null)
                        {
                            continue;
                        }

                        for (var m = 0; m < shared.Length; m++)
                        {
                            var material = shared[m];
                            if (material == null || (material.hideFlags & HideFlags.HideAndDontSave) != 0)
                            {
                                continue;
                            }

                            if (seen.Add(material.GetInstanceID()))
                            {
                                materials.Add(material);
                            }

                            MarkInScene(found, material);
                        }
                    }
                }

                var bestScore = 0;
                Material best = null;
                GameNeonMaterialInfo bestInfo = null;
                for (var i = 0; i < materials.Count; i++)
                {
                    var material = materials[i];
                    var materialName = material.name ?? string.Empty;
                    var shader = material.shader;
                    var shaderName = shader != null ? shader.name ?? string.Empty : string.Empty;
                    if (!GameNeonPlan.NameHasNeon(materialName) && !GameNeonPlan.ShaderHasNeon(shaderName))
                    {
                        continue;
                    }

                    if (materialName.StartsWith("LiftoffLyrics", StringComparison.OrdinalIgnoreCase))
                    {
                        continue;
                    }

                    var info = Describe(material, materialName, shaderName);
                    found.Add(info);
                    var score = GameNeonPlan.Score(info);
                    if (score > bestScore)
                    {
                        bestScore = score;
                        best = material;
                        bestInfo = info;
                    }
                }

                _bestMaterial = best;
                _materialLine = GameNeonPlan.FormatMaterials(found, materials.Count);
                if (bestInfo != null && best != null)
                {
                    _materialLine += "; source " + GameNeonPlan.Clip(best.name, 48);
                }
            }
            catch (Exception exception)
            {
                _bestMaterial = null;
                _materialLine = "materials: check failed (" + GameNeonPlan.Clip(exception.Message, 80) +
                                "); keeping our own material";
            }

            return _bestMaterial;
        }

        /// <summary>Forget only the scene result on a map change; the offline result stays.</summary>
        public static void ResetScene()
        {
            _mainScanned = false;
            _bestMaterial = null;
            lock (Gate)
            {
                _materialLine = "not checked yet";
            }
        }

        private static void MarkInScene(List<GameNeonMaterialInfo> found, Material material)
        {
            for (var i = 0; i < found.Count; i++)
            {
                if (string.Equals(found[i].Material, material.name, StringComparison.Ordinal) &&
                    string.Equals(found[i].Shader, material.shader != null ? material.shader.name : string.Empty,
                        StringComparison.Ordinal))
                {
                    found[i].InScene = true;
                    return;
                }
            }
        }

        private static GameNeonMaterialInfo Describe(Material material, string materialName, string shaderName)
        {
            var info = new GameNeonMaterialInfo
            {
                Material = materialName,
                Shader = shaderName,
                EmissionIntensity = 1f
            };
            for (var i = 0; i < GameNeonPlan.EmissionProperties.Length; i++)
            {
                var property = GameNeonPlan.EmissionProperties[i];
                if (!material.HasProperty(property))
                {
                    continue;
                }

                try
                {
                    var colour = material.GetColor(property);
                    info.EmissionProperty = property;
                    info.EmissionColour = FormatColour(colour);
                    info.EmissionPeak = Math.Max(Math.Abs(colour.r), Math.Max(Math.Abs(colour.g), Math.Abs(colour.b))) *
                                        Math.Abs(colour.a);
                }
                catch
                {
                    info.EmissionProperty = property;
                    info.EmissionColour = "unreadable";
                }

                break;
            }

            for (var i = 0; i < GameNeonPlan.IntensityProperties.Length; i++)
            {
                var property = GameNeonPlan.IntensityProperties[i];
                if (!material.HasProperty(property))
                {
                    continue;
                }

                try
                {
                    var value = material.GetFloat(property);
                    if (!float.IsNaN(value) && !float.IsInfinity(value))
                    {
                        info.EmissionIntensity = value;
                    }
                }
                catch
                {
                    // Keep the default intensity.
                }

                break;
            }

            string reason;
            info.Usable = GameNeonPlan.IsUsable(materialName, shaderName, info.EmissionProperty, out reason);
            info.Reason = reason;
            return info;
        }

        private static string FormatColour(Color colour)
        {
            return "(" + colour.r.ToString("0.00", CultureInfo.InvariantCulture) + ", " +
                   colour.g.ToString("0.00", CultureInfo.InvariantCulture) + ", " +
                   colour.b.ToString("0.00", CultureInfo.InvariantCulture) + ", " +
                   colour.a.ToString("0.00", CultureInfo.InvariantCulture) + ")";
        }

        // ------------------------------------------------------------ background worker

        private static void ScanOffline(string dataPath)
        {
            try
            {
                var reflection = ScanAssemblies();
                lock (Gate)
                {
                    _reflectionLine = reflection;
                }
            }
            catch (Exception exception)
            {
                lock (Gate)
                {
                    _reflectionLine = "assemblies: check failed (" + GameNeonPlan.Clip(exception.Message, 80) + ")";
                }
            }

            try
            {
                var assets = ScanAssetFiles(dataPath);
                lock (Gate)
                {
                    _assetLine = assets;
                }
            }
            catch (Exception exception)
            {
                lock (Gate)
                {
                    _assetLine = "asset names: check failed (" + GameNeonPlan.Clip(exception.Message, 80) + ")";
                }
            }

        }

        private static string ScanAssemblies()
        {
            var matches = new List<string>(32);
            var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            var assemblies = AppDomain.CurrentDomain.GetAssemblies();
            var typeCount = 0;
            var scanned = 0;
            for (var a = 0; a < assemblies.Length && scanned < 400; a++)
            {
                Assembly assembly;
                try
                {
                    assembly = assemblies[a];
                }
                catch
                {
                    continue;
                }

                if (assembly == null || assembly.IsDynamic)
                {
                    continue;
                }

                scanned++;
                var assemblyName = assembly.GetName().Name ?? string.Empty;
                if (assemblyName.StartsWith("LiftoffLyrics", StringComparison.OrdinalIgnoreCase) ||
                    assemblyName.StartsWith("BepInEx", StringComparison.OrdinalIgnoreCase))
                {
                    continue;
                }

                Type[] types;
                try
                {
                    types = assembly.GetTypes();
                }
                catch (ReflectionTypeLoadException partial)
                {
                    types = partial.Types;
                }
                catch
                {
                    continue;
                }

                if (types == null)
                {
                    continue;
                }

                for (var t = 0; t < types.Length && typeCount < 12000 && matches.Count < 32; t++)
                {
                    var type = types[t];
                    if (type == null)
                    {
                        continue;
                    }

                    typeCount++;
                    var typeName = type.FullName ?? type.Name ?? string.Empty;
                    if (GameNeonPlan.NameHasNeon(typeName))
                    {
                        AddMatch(matches, seen, assemblyName + ":" + typeName);
                        continue;
                    }

                    var ns = type.Namespace ?? string.Empty;
                    if (ns.StartsWith("System", StringComparison.Ordinal) ||
                        ns.StartsWith("Microsoft", StringComparison.Ordinal))
                    {
                        continue;
                    }

                    try
                    {
                        var members = type.GetMembers(BindingFlags.Public | BindingFlags.NonPublic |
                                                      BindingFlags.Instance | BindingFlags.Static |
                                                      BindingFlags.DeclaredOnly);
                        for (var m = 0; m < members.Length && matches.Count < 32; m++)
                        {
                            var member = members[m];
                            if (member != null && GameNeonPlan.NameHasNeon(member.Name))
                            {
                                AddMatch(matches, seen, assemblyName + ":" + typeName + "." + member.Name);
                            }
                        }
                    }
                    catch
                    {
                        // A type with unreadable members does not stop the scan.
                    }
                }
            }

            return GameNeonPlan.FormatReflection(matches, scanned, typeCount);
        }

        private static void AddMatch(List<string> matches, HashSet<string> seen, string text)
        {
            if (seen.Add(text))
            {
                matches.Add(text);
            }
        }

        private static string ScanAssetFiles(string dataPath)
        {
            var names = new List<string>(32);
            var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            if (string.IsNullOrEmpty(dataPath) || !Directory.Exists(dataPath))
            {
                return "asset names: game data folder not found";
            }

            var files = new List<string>(32);
            try
            {
                var root = new DirectoryInfo(dataPath);
                var all = root.GetFiles();
                for (var i = 0; i < all.Length && files.Count < 24; i++)
                {
                    var file = all[i];
                    var name = file.Name;
                    if (name.EndsWith(".assets", StringComparison.OrdinalIgnoreCase) ||
                        name.EndsWith(".bundle", StringComparison.OrdinalIgnoreCase) ||
                        name.EndsWith(".unity3d", StringComparison.OrdinalIgnoreCase) ||
                        string.Equals(name, "globalgamemanagers", StringComparison.OrdinalIgnoreCase) ||
                        string.Equals(name, "globalgamemanagers.assets", StringComparison.OrdinalIgnoreCase) ||
                        name.StartsWith("level", StringComparison.OrdinalIgnoreCase))
                    {
                        files.Add(file.FullName);
                    }
                }
            }
            catch
            {
                // Return what was found.
            }

            var scannedFiles = 0;
            const int MaxBytesPerFile = 24 * 1024 * 1024;
            for (var i = 0; i < files.Count; i++)
            {
                byte[] bytes;
                try
                {
                    using (var stream = new FileStream(files[i], FileMode.Open, FileAccess.Read, FileShare.ReadWrite))
                    {
                        var length = (int)Math.Min(stream.Length, MaxBytesPerFile);
                        bytes = new byte[length];
                        var offset = 0;
                        while (offset < length)
                        {
                            var read = stream.Read(bytes, offset, length - offset);
                            if (read <= 0)
                            {
                                break;
                            }

                            offset += read;
                        }

                        if (offset < length)
                        {
                            Array.Resize(ref bytes, offset);
                        }
                    }
                }
                catch
                {
                    continue;
                }

                scannedFiles++;
                var found = GameNeonPlan.ExtractNeonNames(bytes, 32);
                for (var n = 0; n < found.Length && names.Count < 32; n++)
                {
                    if (seen.Add(found[n]))
                    {
                        names.Add(found[n]);
                    }
                }
            }

            names.Sort(StringComparer.OrdinalIgnoreCase);
            return GameNeonPlan.FormatAssets(names, scannedFiles);
        }
    }
}
