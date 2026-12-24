using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using LiftoffLyrics.Core;
using UnityEngine;

namespace LiftoffLyrics
{
    /// <summary>
    /// 1.161.16: one-time check for a real bloom pass in the running game. It looks for
    /// an enabled post-processing layer with a Bloom profile or an enabled AmplifyBloom
    /// component on an HDR game camera. Only when that is confirmed does the mod switch
    /// the neon signs to HDR emissive values and hide the painted halo. Cached: no work
    /// on any game frame.
    /// </summary>
    internal static class RealBloomProbe
    {
        private static bool _scanned;
        private static bool _active;
        private static string _detail = "not checked yet";
        private static string _effectName = string.Empty;

        public static bool Active
        {
            get { return _active; }
        }

        public static string Detail
        {
            get { return _detail; }
        }

        public static string EffectName
        {
            get { return _effectName; }
        }

        /// <summary>Forget the result on a scene change so a new map's camera is checked again.</summary>
        public static void Reset()
        {
            _scanned = false;
            _active = false;
            _detail = "not checked yet";
            _effectName = string.Empty;
        }

        public static void ScanMainOnce()
        {
            if (_scanned)
            {
                return;
            }

            _scanned = true;
            try
            {
                Scan();
            }
            catch (Exception exception)
            {
                _active = false;
                _detail = "real bloom: check failed (" + GameNeonPlan.Clip(exception.Message, 80) +
                          "); keeping our own material and halo";
                _effectName = string.Empty;
            }
        }

        private static void Scan()
        {
            var hdr = false;
            var cameraName = "none";
            var cameras = Camera.allCameras;
            if (cameras != null)
            {
                for (var i = 0; i < cameras.Length; i++)
                {
                    var camera = cameras[i];
                    if (camera != null && camera.enabled && camera.cameraType == CameraType.Game && camera.allowHDR)
                    {
                        hdr = true;
                        cameraName = string.IsNullOrEmpty(camera.name) ? "game camera" : camera.name;
                        break;
                    }
                }
            }

            Type layerType = null;
            Type amplifyType = null;
            Type volumeType = null;
            Type bloomType = null;
            var assemblies = AppDomain.CurrentDomain.GetAssemblies();
            for (var a = 0; a < assemblies.Length; a++)
            {
                Type[] types;
                try
                {
                    types = assemblies[a].GetTypes();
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

                for (var t = 0; t < types.Length; t++)
                {
                    var type = types[t];
                    if (type == null)
                    {
                        continue;
                    }

                    var name = type.Name;
                    if (string.Equals(name, "PostProcessLayer", StringComparison.Ordinal))
                    {
                        if (layerType == null)
                        {
                            layerType = type;
                        }
                    }
                    else if (string.Equals(name, "AmplifyBloom", StringComparison.Ordinal))
                    {
                        if (amplifyType == null)
                        {
                            amplifyType = type;
                        }
                    }
                    else if (string.Equals(name, "PostProcessVolume", StringComparison.Ordinal))
                    {
                        if (volumeType == null)
                        {
                            volumeType = type;
                        }
                    }
                    else if (string.Equals(name, "Bloom", StringComparison.Ordinal) &&
                             !string.IsNullOrEmpty(type.Namespace) &&
                             type.Namespace.IndexOf("PostProcessing", StringComparison.OrdinalIgnoreCase) >= 0)
                    {
                        if (bloomType == null)
                        {
                            bloomType = type;
                        }
                    }
                }
            }

            var layerOn = HasEnabledComponent(layerType);
            var amplifyOn = HasEnabledComponent(amplifyType);
            var profileFound = false;
            var profileBloomOn = false;
            if (layerOn && volumeType != null)
            {
                CheckProfiles(volumeType, bloomType, out profileFound, out profileBloomOn);
            }

            var pipelineBloom = layerOn && profileFound && profileBloomOn;
            var amplifyBloom = amplifyOn;
            if (!hdr)
            {
                _active = false;
                _detail = (pipelineBloom || amplifyBloom)
                    ? "real bloom: a bloom pass is loaded but the game camera has HDR off; keeping the halo"
                    : "real bloom: no bloom pass found on an HDR game camera; keeping the halo";
                return;
            }

            if (pipelineBloom)
            {
                _active = true;
                _effectName = "PostProcessLayer";
                _detail = "real bloom: active on HDR camera " + GameNeonPlan.Clip(cameraName, 40) +
                          " (" + (layerType != null ? layerType.Name : "PostProcessLayer") +
                          " + Bloom profile); HDR emissive on, painted halo off";
                return;
            }

            if (amplifyBloom)
            {
                _active = true;
                _effectName = "AmplifyBloom";
                _detail = "real bloom: active on HDR camera " + GameNeonPlan.Clip(cameraName, 40) +
                          " (" + (amplifyType != null ? amplifyType.Name : "AmplifyBloom") +
                          "); HDR emissive on, painted halo off";
                return;
            }

            _active = false;
            _effectName = string.Empty;
            if (layerOn && !profileFound)
            {
                _detail = "real bloom: PostProcessLayer found but no Bloom profile confirmed; keeping the halo";
            }
            else if (layerOn)
            {
                _detail = "real bloom: PostProcessLayer found but Bloom is off or zero in its profile; keeping the halo";
            }
            else
            {
                _detail = "real bloom: no enabled game bloom found; keeping the halo";
            }
        }

        private static bool HasEnabledComponent(Type type)
        {
            if (type == null)
            {
                return false;
            }

            try
            {
                var objects = UnityEngine.Object.FindObjectsOfType(type);
                if (objects == null)
                {
                    return false;
                }

                for (var i = 0; i < objects.Length; i++)
                {
                    var behaviour = objects[i] as Behaviour;
                    if (behaviour != null && behaviour.enabled && behaviour.gameObject != null &&
                        behaviour.gameObject.activeInHierarchy)
                    {
                        return true;
                    }
                }
            }
            catch
            {
                return false;
            }

            return false;
        }

        private static void CheckProfiles(Type volumeType, Type bloomType, out bool found, out bool bloomOn)
        {
            found = false;
            bloomOn = false;
            try
            {
                var volumes = UnityEngine.Object.FindObjectsOfType(volumeType);
                if (volumes == null)
                {
                    return;
                }

                for (var i = 0; i < volumes.Length; i++)
                {
                    var volume = volumes[i];
                    if (volume == null)
                    {
                        continue;
                    }

                    var behaviour = volume as Behaviour;
                    if (behaviour != null && !behaviour.enabled)
                    {
                        continue;
                    }

                    var weight = ReadMember(volume, "weight");
                    if ((weight is float && (float)weight <= 0f) || (weight is double && (double)weight <= 0.0))
                    {
                        continue;
                    }

                    var profile = ReadMember(volume, "sharedProfile") ?? ReadMember(volume, "profile");
                    if (profile == null)
                    {
                        continue;
                    }

                    var settings = ReadMember(profile, "settings") as IEnumerable;
                    if (settings == null)
                    {
                        continue;
                    }

                    found = true;
                    foreach (var item in settings)
                    {
                        if (item == null)
                        {
                            continue;
                        }

                        // PostProcessing v2 stores the effect settings directly in the
                        // profile list; an older stack wraps them in a value override.
                        var effect = item;
                        var itemType = item.GetType();
                        var direct = (bloomType != null && bloomType.IsInstanceOfType(item)) ||
                                     string.Equals(itemType.Name, "Bloom", StringComparison.Ordinal);
                        if (!direct)
                        {
                            effect = ReadMember(item, "value");
                            if (effect == null)
                            {
                                continue;
                            }
                        }

                        var effectType = effect.GetType();
                        var isBloom = (bloomType != null && bloomType.IsInstanceOfType(effect)) ||
                                      string.Equals(effectType.Name, "Bloom", StringComparison.Ordinal);
                        if (!isBloom)
                        {
                            continue;
                        }

                        var active = ReadBool(effect, "active", true);
                        var intensity = ReadBloomIntensity(effect);
                        if (active && intensity > RealBloomPlan.MinBloomIntensity)
                        {
                            bloomOn = true;
                            return;
                        }
                    }
                }
            }
            catch
            {
                // Leave the conservative answer: no confirmed bloom.
            }
        }

        private static float ReadBloomIntensity(object bloom)
        {
            var value = ReadMember(bloom, "intensity");
            if (value == null)
            {
                return 0f;
            }

            if (value is float)
            {
                return (float)value;
            }

            var inner = ReadMember(value, "value");
            if (inner is float)
            {
                return (float)inner;
            }

            if (inner is double)
            {
                return (float)(double)inner;
            }

            return 0f;
        }

        private static object ReadMember(object target, string name)
        {
            if (target == null || string.IsNullOrEmpty(name))
            {
                return null;
            }

            var type = target.GetType();
            try
            {
                var property = type.GetProperty(name, BindingFlags.Public | BindingFlags.Instance);
                if (property != null && property.CanRead && property.GetIndexParameters().Length == 0)
                {
                    return property.GetValue(target, null);
                }

                var field = type.GetField(name, BindingFlags.Public | BindingFlags.Instance);
                if (field != null)
                {
                    return field.GetValue(target);
                }
            }
            catch
            {
                return null;
            }

            return null;
        }

        private static bool ReadBool(object target, string name, bool fallback)
        {
            var value = ReadMember(target, name);
            if (value is bool)
            {
                return (bool)value;
            }

            return fallback;
        }
    }
}
