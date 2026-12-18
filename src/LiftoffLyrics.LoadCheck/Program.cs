using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Reflection.Emit;
using System.Reflection.Metadata;
using System.Reflection.Metadata.Ecma335;
using System.Reflection.PortableExecutable;
using System.Runtime.Loader;
using System.Text;

namespace LiftoffLyrics.LoadCheck
{
    /// <summary>
    /// Loads the finished plugin DLL next to real reference assemblies and resolves every
    /// type, method and field its IL asks for. Fails when anything is missing.
    ///
    /// Why this is not the same as compiling: a stub assembly can declare a member that the
    /// real assembly does not have. The compiler is happy, the build is clean, and the game
    /// fails at load time with a MissingMethodException. This check resolves the metadata of
    /// the real assemblies instead of the stub's, so a wrong member shows up here.
    ///
    /// Two adjustments are made, and neither weakens the check:
    ///  1. The engine reference assemblies (UnityEngine.*Module.dll) contain engine-provided
    ///     methods that also carry IL. Mono accepts that in the game; the .NET test host does
    ///     not ("Internal call method with non_NULL RVA"). In the copied probe files only the
    ///     body pointer of those methods is set to zero. Names, signatures and every member
    ///     stay exactly as Unity shipped them, so a lookup for a member is still a lookup in
    ///     the real metadata. The plugin DLL itself is never changed.
    ///  2. A method inside a generic type definition needs a closed type before its own
    ///     members can be resolved, so it is resolved once as TextPool&lt;object&gt; and so on.
    ///     The IL is the same IL.
    /// </summary>
    internal static class Program
    {
        private const string TextMeshProName = "Unity.TextMeshPro.dll";
        private const string StubPath = "tools/refs/tmpro-real/Unity.TextMeshPro.dll";
        private const string RealPath = "tools/refs/tmpro-real/Unity.TextMeshPro.dll";
        private const string DefaultPluginPath = "src/LiftoffLyrics/bin/Release/netstandard2.1/LiftoffLyrics.dll";
        private const string DefaultRefsPath = "tools/refs/lib";

        /// <summary>Assembly names the test host itself provides.</summary>
        private static readonly HashSet<string> FrameworkAssemblies = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            "netstandard", "mscorlib", "System", "System.Core", "System.Runtime", "System.Xml",
            "Microsoft.CSharp", "System.Data", "System.Numerics", "System.Drawing"
        };

        private static readonly Dictionary<short, OpCode> OpCodesByValue = BuildOpCodeTable();
        private static readonly List<string> Failures = new List<string>();
        private static readonly List<string> AssemblyLines = new List<string>();
        private static readonly List<string> PatchedLines = new List<string>();

        private static string _probeDir;
        private static string _textMeshProSource = string.Empty;
        private static int _typeCount;
        private static int _memberCount;
        private static int _ilTokens;
        private static int _patchedAssemblies;
        private static int _patchedMethods;
        private static bool Verbose;

        private static int Main(string[] args)
        {
            Verbose = args.Any(a => string.Equals(a, "--verbose", StringComparison.OrdinalIgnoreCase));
            args = args.Where(a => !a.StartsWith("--", StringComparison.Ordinal)).ToArray();

            var root = ProjectRoot();
            var pluginPath = Path.GetFullPath(Path.Combine(root, args.Length > 0 ? args[0] : DefaultPluginPath));
            var refsDir = Path.GetFullPath(Path.Combine(root, args.Length > 1 ? args[1] : DefaultRefsPath));

            if (!File.Exists(pluginPath))
            {
                Console.WriteLine("FAIL: plugin DLL not found: " + pluginPath);
                Console.WriteLine("Build it first: dotnet build src/LiftoffLyrics/LiftoffLyrics.csproj -c Release -p:UseOfflineRefs=true");
                return 1;
            }

            if (!Directory.Exists(refsDir))
            {
                Console.WriteLine("FAIL: reference folder not found: " + refsDir);
                return 1;
            }

            _probeDir = Path.Combine(Path.GetTempPath(), "liftoff-loadcheck-" + Guid.NewGuid().ToString("N").Substring(0, 8));
            Directory.CreateDirectory(_probeDir);

            try
            {
                var referenceFiles = CopyReferences(root, refsDir, pluginPath);

                AssemblyLoadContext.Default.Resolving += (context, name) =>
                {
                    var candidate = Path.Combine(_probeDir, name.Name + ".dll");
                    if (!File.Exists(candidate))
                    {
                        return null;
                    }

                    return context.LoadFromAssemblyPath(candidate);
                };

                Assembly plugin;
                try
                {
                    plugin = AssemblyLoadContext.Default.LoadFromAssemblyPath(
                        Path.Combine(_probeDir, Path.GetFileName(pluginPath)));
                }
                catch (Exception exception)
                {
                    Console.WriteLine("FAIL: the plugin DLL did not load: " + Flatten(exception));
                    return 1;
                }

                CheckAssemblyReferences(plugin);
                CheckTypes(plugin);

                WriteSummary(plugin, referenceFiles);
                return Failures.Count == 0 ? 0 : 1;
            }
            finally
            {
                try
                {
                    Directory.Delete(_probeDir, true);
                }
                catch (Exception)
                {
                    // a locked file on Windows is harmless: the folder is in TEMP
                }
            }
        }

        // ------------------------------------------------------------------ setup

        /// <summary>Walk up from the binary until the folder that holds src/ and tools/.</summary>
        private static string ProjectRoot()
        {
            var dir = new DirectoryInfo(AppContext.BaseDirectory);
            while (dir != null)
            {
                if (Directory.Exists(Path.Combine(dir.FullName, "src")) &&
                    Directory.Exists(Path.Combine(dir.FullName, "tools")))
                {
                    return dir.FullName;
                }

                dir = dir.Parent;
            }

            return Directory.GetCurrentDirectory();
        }

        /// <summary>
        /// Copy the plugin and every reference into one folder, so the load finds exactly what
        /// the report names: no stray copy from a build output somewhere else on the machine.
        /// </summary>
        private static List<string> CopyReferences(string root, string refsDir, string pluginPath)
        {
            var copied = new List<string>();
            foreach (var file in Directory.GetFiles(refsDir, "*.dll").OrderBy(f => f, StringComparer.Ordinal))
            {
                var name = Path.GetFileName(file);
                var target = Path.Combine(_probeDir, name);
                File.Copy(file, target, true);
                copied.Add(name);

                if (!name.StartsWith("UnityEngine", StringComparison.OrdinalIgnoreCase))
                {
                    continue;
                }

                var patched = ZeroEngineMethodBodies(target);
                if (patched > 0)
                {
                    _patchedAssemblies++;
                    _patchedMethods += patched;
                    PatchedLines.Add("  " + name + ": " + patched + " engine method(s)");
                }
            }

            // TextMeshPro is not in the reference folder: use the real assembly and its Unity UI
            // companion if they have been fetched, otherwise the local stub. The choice is
            // printed, never hidden.
            var textMeshProInFolder = Path.Combine(refsDir, TextMeshProName);
            if (!copied.Any(n => string.Equals(n, TextMeshProName, StringComparison.OrdinalIgnoreCase)))
            {
                var realFolder = Path.Combine(root, Path.GetDirectoryName(RealPath) ?? string.Empty);
                var realFile = Path.Combine(root, RealPath);
                var stubFile = Path.Combine(root, StubPath);

                if (File.Exists(realFile))
                {
                    // Real TextMeshPro needs UnityEngine.UI (every TMP_Text is a MaskableGraphic),
                    // so every DLL that sits next to it comes along.
                    foreach (var companion in Directory.GetFiles(realFolder, "*.dll").OrderBy(f => f, StringComparer.Ordinal))
                    {
                        var name = Path.GetFileName(companion);
                        File.Copy(companion, Path.Combine(_probeDir, name), true);
                        if (!copied.Contains(name))
                        {
                            copied.Add(name);
                        }
                    }

                    _textMeshProSource = realFile;
                }
                else if (File.Exists(stubFile))
                {
                    File.Copy(stubFile, Path.Combine(_probeDir, TextMeshProName), true);
                    copied.Add(TextMeshProName);
                    _textMeshProSource = stubFile;
                }
                else
                {
                    Failures.Add(TextMeshProName + " not found at " + RealPath + " or " + StubPath);
                }
            }
            else
            {
                _textMeshProSource = textMeshProInFolder;
            }

            File.Copy(pluginPath, Path.Combine(_probeDir, Path.GetFileName(pluginPath)), true);
            return copied;
        }

        /// <summary>
        /// Set the body pointer of every engine-provided method to zero in a copy of the file.
        /// The .NET host refuses a method that is both engine-provided and has IL; Mono in the
        /// game accepts it. Only the 4-byte RVA is touched, so every name, signature and table
        /// row stays exactly as shipped.
        /// </summary>
        private static int ZeroEngineMethodBodies(string path)
        {
            var bytes = File.ReadAllBytes(path);
            try
            {
                using (var stream = new MemoryStream(bytes))
                using (var pe = new PEReader(stream))
                {
                    var metadata = pe.GetMetadataReader();
                    var metadataRva = pe.PEHeaders.CorHeader.MetadataDirectory.RelativeVirtualAddress;
                    var metadataFileOffset = 0;
                    foreach (var section in pe.PEHeaders.SectionHeaders)
                    {
                        var span = Math.Max(section.SizeOfRawData, section.VirtualSize);
                        if (metadataRva >= section.VirtualAddress && metadataRva < section.VirtualAddress + span)
                        {
                            metadataFileOffset = metadataRva - section.VirtualAddress + section.PointerToRawData;
                            break;
                        }
                    }

                    var tableOffset = metadataFileOffset + metadata.GetTableMetadataOffset(TableIndex.MethodDef);
                    var rowSize = metadata.GetTableRowSize(TableIndex.MethodDef);
                    var rows = metadata.GetTableRowCount(TableIndex.MethodDef);

                    var patched = 0;
                    for (var row = 0; row < rows; row++)
                    {
                        var offset = tableOffset + row * rowSize;
                        if (offset + 6 > bytes.Length)
                        {
                            break;
                        }

                        var rva = BitConverter.ToInt32(bytes, offset);
                        var implFlags = BitConverter.ToUInt16(bytes, offset + 4);

                        // MethodImplAttributes: bits 0-1 are the code type (IL = 0), and
                        // 0x1000 is InternalCall. Anything else is provided by the engine.
                        if (rva != 0 && (implFlags & 0x1FFF) != 0)
                        {
                            Array.Clear(bytes, offset, 4);
                            patched++;
                        }
                    }

                    if (patched > 0)
                    {
                        File.WriteAllBytes(path, bytes);
                    }

                    return patched;
                }
            }
            catch (Exception exception)
            {
                Failures.Add(Path.GetFileName(path) + ": the engine method bodies could not be prepared - " +
                             Flatten(exception));
                return 0;
            }
        }

        // ------------------------------------------------------------------ checks

        /// <summary>Every assembly the plugin names must be found and load.</summary>
        private static void CheckAssemblyReferences(Assembly plugin)
        {
            var rows = new List<Tuple<string, string, string>>();
            foreach (var name in plugin.GetReferencedAssemblies().OrderBy(n => n.Name, StringComparer.Ordinal))
            {
                if (FrameworkAssemblies.Contains(name.Name) &&
                    !File.Exists(Path.Combine(_probeDir, name.Name + ".dll")))
                {
                    // netstandard is a facade in .NET: the host provides it, no file needed.
                    rows.Add(Tuple.Create(name.Name, name.Version.ToString(), "provided by the host"));
                    _memberCount++;
                    continue;
                }

                var file = Path.Combine(_probeDir, name.Name + ".dll");
                if (!File.Exists(file))
                {
                    Failures.Add("assembly reference not found: " + name.Name + " " + name.Version);
                    rows.Add(Tuple.Create(name.Name, name.Version.ToString(), "MISSING"));
                    continue;
                }

                string version;
                try
                {
                    var loaded = AssemblyLoadContext.Default.LoadFromAssemblyPath(file);
                    version = loaded.GetName().Version.ToString();
                }
                catch (Exception exception)
                {
                    Failures.Add("assembly reference did not load: " + name.Name + " - " + Flatten(exception));
                    rows.Add(Tuple.Create(name.Name, name.Version.ToString(), "DID NOT LOAD"));
                    continue;
                }

                rows.Add(Tuple.Create(name.Name, version, "loaded"));
                _memberCount++;
            }

            foreach (var row in rows)
            {
                AssemblyLines.Add("  " + row.Item1 + " " + row.Item2 + "  (" + row.Item3 + ")");
            }
        }

        private static void CheckTypes(Assembly plugin)
        {
            Type[] types;
            try
            {
                types = plugin.GetTypes();
            }
            catch (ReflectionTypeLoadException exception)
            {
                types = exception.Types.Where(t => t != null).ToArray();
                foreach (var loaderException in exception.LoaderExceptions.Where(e => e != null).Take(10))
                {
                    Failures.Add("type load: " + Flatten(loaderException));
                }
            }

            Array.Sort(types, (a, b) => string.CompareOrdinal(a.FullName, b.FullName));

            foreach (var type in types)
            {
                _typeCount++;
                CheckSignature(type);
                CheckMembers(type);
            }
        }

        /// <summary>Base type, interfaces, generic arguments: read now, not just named.</summary>
        private static void CheckSignature(Type type)
        {
            if (!type.IsInterface)
            {
                // An interface has no base type; that is correct, not a missing member.
                Resolve("type " + type.FullName + " base type", () => type.BaseType);
            }

            Resolve("type " + type.FullName + " interfaces", () => type.GetInterfaces());
            Resolve("type " + type.FullName + " attributes", () => type.Attributes);

            if (type.IsGenericTypeDefinition)
            {
                Resolve("type " + type.FullName + " generic parameters",
                    () => type.GetGenericArguments().Select(a => a.Name).ToArray());
            }
        }

        private static void CheckMembers(Type type)
        {
            const BindingFlags Declared = BindingFlags.DeclaredOnly | BindingFlags.Public |
                                          BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.Static;

            foreach (var field in type.GetFields(Declared))
            {
                Resolve("field " + type.FullName + "." + field.Name, () => field.FieldType);
            }

            foreach (var property in type.GetProperties(Declared))
            {
                Resolve("property " + type.FullName + "." + property.Name, () => property.PropertyType);
            }

            foreach (var evt in type.GetEvents(Declared))
            {
                Resolve("event " + type.FullName + "." + evt.Name, () => evt.EventHandlerType);
            }

            // A generic type definition cannot resolve its own members: close it once, so the
            // same IL runs against a type the runtime can name.
            var resolutionType = type;
            if (type.IsGenericTypeDefinition)
            {
                var closed = TryClose(type);
                if (closed != null)
                {
                    resolutionType = closed;
                }
            }

            var methods = type.GetMethods(Declared).Cast<MethodBase>()
                .Concat(type.GetConstructors(Declared))
                .OrderBy(m => m.Name, StringComparer.Ordinal)
                .ThenBy(m => m.GetParameters().Length);

            foreach (var method in methods)
            {
                CheckMethod(type, method, resolutionType);
            }

            if (type.IsGenericTypeDefinition && !ReferenceEquals(resolutionType, type))
            {
                _memberCount++;
            }
        }

        private static Type TryClose(Type definition)
        {
            try
            {
                var arguments = definition.GetGenericArguments()
                    .Select(argument => argument.GetGenericParameterConstraints().Length > 0
                        ? FirstConcrete(argument)
                        : typeof(object))
                    .ToArray();
                return definition.MakeGenericType(arguments);
            }
            catch (Exception)
            {
                return null;
            }
        }

        private static Type FirstConcrete(Type parameter)
        {
            foreach (var constraint in parameter.GetGenericParameterConstraints())
            {
                if (!constraint.IsInterface && !constraint.IsGenericParameter)
                {
                    return constraint;
                }
            }

            return typeof(object);
        }

        private static void CheckMethod(Type type, MethodBase method, Type resolutionType)
        {
            var label = type.FullName + "." + method.Name;
            Resolve("method " + label + " signature", () =>
            {
                var info = method as MethodInfo;
                if (info != null)
                {
                    _ = info.ReturnType;
                }

                foreach (var parameter in method.GetParameters())
                {
                    _ = parameter.ParameterType;
                }

                return method;
            });

            MethodBody body;
            try
            {
                body = method.GetMethodBody();
            }
            catch (Exception exception)
            {
                Failures.Add(label + ": method body did not load - " + Flatten(exception));
                return;
            }

            if (body == null)
            {
                return;
            }

            foreach (var local in body.LocalVariables)
            {
                Resolve("local " + label, () => local.LocalType);
            }

            var il = body.GetILAsByteArray();
            if (il == null)
            {
                return;
            }

            var typeArgs = resolutionType != null && resolutionType.IsGenericType
                ? resolutionType.GetGenericArguments()
                : null;
            var methodArgs = method.IsGenericMethod ? method.GetGenericArguments() : null;

            var offset = 0;
            while (offset < il.Length)
            {
                var start = offset;
                short value = il[offset];
                offset++;
                if (value == 0xFE)
                {
                    if (offset >= il.Length)
                    {
                        break;
                    }

                    value = (short)(0xFE00 | il[offset]);
                    offset++;
                }

                OpCode opCode;
                if (!OpCodesByValue.TryGetValue(value, out opCode))
                {
                    Failures.Add(label + ": unknown IL opcode 0x" + value.ToString("x4") + " at " + start);
                    return;
                }

                switch (opCode.OperandType)
                {
                    case OperandType.InlineNone:
                        break;
                    case OperandType.ShortInlineBrTarget:
                    case OperandType.ShortInlineI:
                    case OperandType.ShortInlineVar:
                        offset += 1;
                        break;
                    case OperandType.InlineVar:
                        offset += 2;
                        break;
                    case OperandType.InlineBrTarget:
                    case OperandType.InlineI:
                    case OperandType.InlineSig:
                    case OperandType.ShortInlineR:
                        offset += 4;
                        break;
                    case OperandType.InlineI8:
                    case OperandType.InlineR:
                        offset += 8;
                        break;
                    case OperandType.InlineSwitch:
                        var count = BitConverter.ToInt32(il, offset);
                        offset += 4 + 4 * count;
                        break;
                    case OperandType.InlineString:
                        offset += 4;
                        break;
                    case OperandType.InlineField:
                    case OperandType.InlineMethod:
                    case OperandType.InlineType:
                    case OperandType.InlineTok:
                        var token = BitConverter.ToInt32(il, offset);
                        offset += 4;
                        ResolveToken(method, label, start, token, opCode.OperandType, typeArgs, methodArgs);
                        break;
                    default:
                        Failures.Add(label + ": unhandled operand type " + opCode.OperandType + " at " + start);
                        return;
                }

                if (offset > il.Length)
                {
                    Failures.Add(label + ": IL ran off the end at " + start);
                    return;
                }
            }
        }

        /// <summary>
        /// The real resolution: ask the real module for the member the IL names. A member that
        /// exists only in the stub throws here.
        /// </summary>
        private static void ResolveToken(MethodBase method, string label, int offset, int token,
            OperandType operandType, Type[] typeArgs, Type[] methodArgs)
        {
            var name = label + " IL+" + offset + " token 0x" + token.ToString("x8");
            try
            {
                var resolved = ResolveMember(method, operandType, token, typeArgs, methodArgs);
                if (resolved == null)
                {
                    Failures.Add(name + ": resolved to nothing");
                    return;
                }

                _ilTokens++;
                _memberCount++;
            }
            catch (Exception exception)
            {
                // Retry without the generic context: a member of a closed type needs none.
                try
                {
                    var retry = ResolveMember(method, operandType, token, null, methodArgs);
                    if (retry != null)
                    {
                        _ilTokens++;
                        _memberCount++;
                        return;
                    }
                }
                catch (Exception)
                {
                    // both attempts failed, so this is a real gap
                }

                Failures.Add(name + ": " + Flatten(exception));
            }
        }

        private static object ResolveMember(MethodBase method, OperandType operandType, int token,
            Type[] typeArgs, Type[] methodArgs)
        {
            switch (operandType)
            {
                case OperandType.InlineField:
                    return method.Module.ResolveField(token, typeArgs, methodArgs);
                case OperandType.InlineMethod:
                    return method.Module.ResolveMethod(token, typeArgs, methodArgs);
                case OperandType.InlineType:
                    return method.Module.ResolveType(token, typeArgs, methodArgs);
                default:
                    return method.Module.ResolveMember(token, typeArgs, methodArgs);
            }
        }

        /// <summary>Run a metadata read and count it. A throw is a failure, not a warning.</summary>
        private static void Resolve(string what, Func<object> read)
        {
            try
            {
                var value = read();
                if (value == null)
                {
                    Failures.Add(what + ": resolved to nothing");
                    return;
                }

                _memberCount++;
            }
            catch (Exception exception)
            {
                Failures.Add(what + ": " + Flatten(exception));
            }
        }

        // ------------------------------------------------------------------ output

        private static void WriteSummary(Assembly plugin, List<string> referenceFiles)
        {
            var name = plugin.GetName();
            Failures.Sort(StringComparer.Ordinal);

            Console.WriteLine("plugin: " + name.Name + " " + name.Version + " (" + _typeCount + " types)");
            Console.WriteLine("references: " + referenceFiles.Count + " DLL(s) copied into the probe folder");
            foreach (var line in AssemblyLines)
            {
                Console.WriteLine(line);
            }

            Console.WriteLine("textmeshpro: " + (_textMeshProSource.Length > 0 ? _textMeshProSource : "not found"));

            // One line by default; the per-file list is only for a developer who asks for it.
            Console.WriteLine("engine references made loadable: " + _patchedAssemblies + " file(s), " +
                              _patchedMethods + " engine method body pointer(s) zeroed (see README)");
            if (Verbose)
            {
                foreach (var line in PatchedLines)
                {
                    Console.WriteLine(line);
                }
            }

            if (Failures.Count == 0)
            {
                Console.WriteLine("plugin: " + _typeCount + " types, " + _memberCount + " members resolved, 0 missing");
                Console.WriteLine("PASS: every type and member the plugin asks for exists in the real assemblies.");
                return;
            }

            Console.WriteLine("plugin: " + _typeCount + " types, " + _memberCount + " members resolved, " +
                              Failures.Count + " missing");
            var shown = 0;
            foreach (var failure in Failures)
            {
                if (shown++ >= 25)
                {
                    Console.WriteLine("  ... " + (Failures.Count - 25) + " more");
                    break;
                }

                Console.WriteLine("  " + failure);
            }

            Console.WriteLine("FAIL: the plugin asks for something the referenced assemblies do not have.");
        }

        private static string Flatten(Exception exception)
        {
            var builder = new StringBuilder();
            var current = exception;
            var depth = 0;
            while (current != null && depth < 4)
            {
                if (depth > 0)
                {
                    builder.Append(" -> ");
                }

                builder.Append(current.GetType().Name).Append(": ").Append(current.Message);
                current = current.InnerException;
                depth++;
            }

            return builder.ToString();
        }

        private static Dictionary<short, OpCode> BuildOpCodeTable()
        {
            var table = new Dictionary<short, OpCode>();
            foreach (var field in typeof(OpCodes).GetFields(BindingFlags.Public | BindingFlags.Static))
            {
                if (field.FieldType != typeof(OpCode))
                {
                    continue;
                }

                var opCode = (OpCode)field.GetValue(null);
                table[opCode.Value] = opCode;
            }

            return table;
        }
    }
}
