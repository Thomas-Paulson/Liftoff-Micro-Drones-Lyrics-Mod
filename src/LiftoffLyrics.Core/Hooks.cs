using System;
using System.Collections.Generic;
using System.Reflection;
using System.Text;

namespace LiftoffLyrics.Core
{
    /// <summary>
    /// One method the mod can patch with Harmony. Every field needed to find it by name at
    /// load is written down here: assembly, type, method, signature and where it came from.
    /// </summary>
    public sealed class HookTarget
    {
        public string Id = string.Empty;
        public string Assembly = string.Empty;
        public string TypeName = string.Empty;
        public string MethodName = string.Empty;
        public string Signature = string.Empty;
        public string[] ParameterTypes = new string[0];
        public string ReturnType = "System.Void";
        public string Source = string.Empty;
    }

    /// <summary>The result of looking for one hook target in the assemblies loaded right now.</summary>
    public sealed class HookCheckResult
    {
        public HookTarget Target;
        public bool Found;
        public string State;
        public string ActualAssembly = string.Empty;
        public string Detail = string.Empty;
        public MethodInfo Method;
        public string Line = string.Empty;
    }

    /// <summary>
    /// The two real methods this mod tries to patch, verified against the Unity reference
    /// assembly in tools/refs/lib (UnityEngine.CoreModule.dll, 2021.3.33). The Liftoff game
    /// assemblies are not present here, so no Liftoff type or method is named without a
    /// runtime check. The reference mod (lyrical.lua/main.lua) is a ReSkate Lua plugin: its
    /// camera and draw hooks are callbacks (reskate.camera.get, reskate.on("tick"/"draw")),
    /// not .NET methods, so they cannot be Harmony targets.
    /// </summary>
    public static class HookTargets
    {
        public const string CameraPreCull = "camera-pre-cull";
        public const string CameraPreRender = "camera-pre-render";

        public static List<HookTarget> All()
        {
            return new List<HookTarget>
            {
                new HookTarget
                {
                    Id = CameraPreCull,
                    Assembly = "UnityEngine.CoreModule",
                    TypeName = "UnityEngine.Camera",
                    MethodName = "FireOnPreCull",
                    Signature = "static void FireOnPreCull(UnityEngine.Camera)",
                    ParameterTypes = new[] { "UnityEngine.Camera" },
                    ReturnType = "System.Void",
                    Source = "Unity 2021.3 ref + reference mod camera.get"
                },
                new HookTarget
                {
                    Id = CameraPreRender,
                    Assembly = "UnityEngine.CoreModule",
                    TypeName = "UnityEngine.Camera",
                    MethodName = "FireOnPreRender",
                    Signature = "static void FireOnPreRender(UnityEngine.Camera)",
                    ParameterTypes = new[] { "UnityEngine.Camera" },
                    ReturnType = "System.Void",
                    Source = "Unity 2021.3 ref + reference mod draw"
                }
            };
        }
    }

    /// <summary>
    /// Looks for every hook target by name in whatever assemblies are loaded at runtime.
    /// It never patches anything and never throws. A missing target is written as NOT FOUND
    /// with the assembly, type, method and signature that were wanted.
    /// </summary>
    public static class HookSelfCheck
    {
        public static List<HookCheckResult> Run(IList<HookTarget> targets, IEnumerable<Assembly> assemblies)
        {
            var results = new List<HookCheckResult>();
            var loaded = new List<Assembly>();
            if (assemblies != null)
            {
                foreach (var assembly in assemblies)
                {
                    if (assembly != null && !loaded.Contains(assembly))
                    {
                        loaded.Add(assembly);
                    }
                }
            }

            if (targets == null)
            {
                return results;
            }

            for (var i = 0; i < targets.Count; i++)
            {
                var target = targets[i];
                try
                {
                    results.Add(CheckOne(target, loaded));
                }
                catch (Exception exception)
                {
                    // The self-check itself may never throw into the game's load path.
                    var oneLine = (exception.Message ?? "unknown reflection error")
                        .Replace('\r', ' ').Replace('\n', ' ').Trim();
                    var failed = new HookCheckResult
                    {
                        Target = target,
                        Found = false,
                        State = "NOT FOUND",
                        Detail = "reflection error: " + oneLine
                    };
                    failed.Line = target == null
                        ? "NOT FOUND  Hook (missing target)"
                        : MissingLine(target, failed.Detail);
                    results.Add(failed);
                }
            }

            return results;
        }

        private static HookCheckResult CheckOne(HookTarget target, List<Assembly> assemblies)
        {
            var result = new HookCheckResult { Target = target };
            if (target == null)
            {
                result.State = "NOT FOUND";
                result.Line = "NOT FOUND  Hook (missing target)";
                return result;
            }

            Type foundType = null;
            Assembly foundAssembly = null;
            var looked = 0;
            for (var a = 0; a < assemblies.Count; a++)
            {
                Type[] types;
                try
                {
                    types = assemblies[a].GetTypes();
                }
                catch (ReflectionTypeLoadException exception)
                {
                    types = exception.Types;
                }
                catch (Exception)
                {
                    continue;
                }

                looked++;
                if (types == null)
                {
                    continue;
                }

                for (var t = 0; t < types.Length; t++)
                {
                    var type = types[t];
                    if (type == null || !string.Equals(type.FullName, target.TypeName, StringComparison.Ordinal))
                    {
                        continue;
                    }

                    foundType = type;
                    foundAssembly = assemblies[a];
                    break;
                }

                if (foundType != null)
                {
                    break;
                }
            }

            if (foundType == null)
            {
                result.Found = false;
                result.State = "NOT FOUND";
                result.Detail = "type " + target.TypeName + " not found in loaded assemblies";
                result.Line = MissingLine(target, result.Detail);
                return result;
            }

            var method = FindMethod(foundType, target);
            if (method == null)
            {
                result.Found = false;
                result.State = "NOT FOUND";
                result.Detail = "method " + target.Signature + " not found on " + target.TypeName;
                result.Line = MissingLine(target, result.Detail);
                return result;
            }

            result.Found = true;
            result.State = "PASS";
            result.Method = method;
            result.ActualAssembly = foundAssembly != null ? foundAssembly.GetName().Name : target.Assembly;
            var isStatic = method.IsStatic ? "static " : "instance ";
            var visibility = method.IsPublic ? "public" : (method.IsFamily ? "protected" : "non-public");
            result.Detail = "found in " + result.ActualAssembly + " as " + visibility + " " + isStatic +
                            method.ReturnType.FullName + " " + method.Name + "(" + Parameters(method) + ")";
            result.Line = "PASS  Hook " + target.Id + ": " + target.Assembly + " / " + target.TypeName +
                          " / " + target.MethodName + " / " + target.Signature + " found in " +
                          result.ActualAssembly + ". Source: " + target.Source;
            return result;
        }

        private static MethodInfo FindMethod(Type type, HookTarget target)
        {
            MethodInfo[] methods;
            try
            {
                methods = type.GetMethods(BindingFlags.Public | BindingFlags.NonPublic |
                                          BindingFlags.Static | BindingFlags.Instance);
            }
            catch (Exception)
            {
                return null;
            }

            for (var i = 0; i < methods.Length; i++)
            {
                var method = methods[i];
                if (!string.Equals(method.Name, target.MethodName, StringComparison.Ordinal))
                {
                    continue;
                }

                if (!string.Equals(method.ReturnType.FullName, target.ReturnType, StringComparison.Ordinal))
                {
                    continue;
                }

                var parameters = method.GetParameters();
                var wanted = target.ParameterTypes ?? new string[0];
                if (parameters.Length != wanted.Length)
                {
                    continue;
                }

                var matches = true;
                for (var p = 0; p < parameters.Length; p++)
                {
                    if (!string.Equals(parameters[p].ParameterType.FullName, wanted[p], StringComparison.Ordinal))
                    {
                        matches = false;
                        break;
                    }
                }

                if (matches)
                {
                    return method;
                }
            }

            return null;
        }

        private static string Parameters(MethodInfo method)
        {
            var parameters = method.GetParameters();
            var text = new StringBuilder(64);
            for (var i = 0; i < parameters.Length; i++)
            {
                if (i > 0)
                {
                    text.Append(", ");
                }

                text.Append(parameters[i].ParameterType.FullName);
            }

            return text.ToString();
        }

        private static string MissingLine(HookTarget target, string detail)
        {
            return "NOT FOUND  Hook " + target.Id + ": " + target.Assembly + " / " + target.TypeName +
                   " / " + target.MethodName + " / " + target.Signature + " was not found in loaded assemblies (" +
                   detail + "). Source: " + target.Source;
        }
    }
}
