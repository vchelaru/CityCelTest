using System.Reflection;
using System.Reflection.Emit;
using System.Reflection.Metadata;
using System.Reflection.Metadata.Ecma335;
using System.Text.RegularExpressions;

namespace CityCli.Tests;

/// <summary>
/// The source files that code of ours follows from: it goes through the compiled methods, from some of them to all that they call, and asks the .pdb where each was written.
/// What a method does is followed into every override, and a type that is only used as a value counts too. Constants are compiled into their users, so those are looked for in the text.
/// </summary>
sealed class Sources
{
    const BindingFlags All = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.Static | BindingFlags.DeclaredOnly;
    static readonly Dictionary<short, OpCode> Codes = typeof(OpCodes).GetFields().Select(f => (OpCode)f.GetValue(null)!).ToDictionary(c => c.Value);
    readonly Dictionary<Assembly, MetadataReader> _lines;
    readonly ILookup<MethodInfo, MethodInfo> _overrides;
    readonly HashSet<MethodBase> _seen = [];
    readonly Queue<MethodBase> _next = new();
    /// <summary>The full names of the files, and what led to each.</summary>
    public readonly SortedDictionary<string, string> Files = new(StringComparer.Ordinal);

    /// <summary>Constants of types in other files that these files name, as CelRenderer.Near.</summary>
    public readonly SortedSet<string> Constants = new(StringComparer.Ordinal);
    /// <summary>What all those methods read from other types of ours, as Region.Hubs.</summary>
    public readonly SortedDictionary<string, string> Read = new(StringComparer.Ordinal);

    public Sources(IEnumerable<Assembly> ours, IEnumerable<MethodBase> from)
    {
        _lines = ours.ToDictionary(a => a, a => MetadataReaderProvider.FromPortablePdbStream(File.OpenRead(Path.ChangeExtension(a.Location, ".pdb"))).GetMetadataReader());
        var types = _lines.Keys.SelectMany(a => a.GetTypes()).ToArray();
        _overrides = types.Where(t => !t.IsInterface).SelectMany(t => t.GetMethods(All).Where(m => m.IsVirtual).Select(m => (Of: Plain(m.GetBaseDefinition()), By: m)).Concat(t.IsGenericTypeDefinition ? [] : t.GetInterfaces().Where(i => Ours(i)).SelectMany(i =>
        {
            var map = t.GetInterfaceMap(i);
            return map.InterfaceMethods.Zip(map.TargetMethods, (a, b) => (Of: Plain(a), By: b));
        }))).Where(m => m.Of != m.By && Ours(m.Of.DeclaringType!)).ToLookup(m => m.Of, m => m.By);
        foreach (var m in from) Add(m);
        while (_next.TryDequeue(out var m)) Follow(m);

        var texts = Files.Keys.ToDictionary(f => f, File.ReadAllText);
        foreach (var t in types.Where(t => t.GetFields(All).Any(f => f.IsLiteral) && !t.IsEnum))
        {
            var names = t.GetFields(All).Where(f => f.IsLiteral).Select(f => Regex.Escape(f.Name));
            var used = new Regex($@"\b{Regex.Escape(t.Name)}\.({string.Join('|', names)})\b|using static [\w.]*\b{Regex.Escape(t.Name)};");
            if (Of(t).All(texts.ContainsKey)) continue;
            foreach (var text in texts.Values) foreach (Match found in used.Matches(text)) Constants.Add(found.Value);
        }
    }

    bool Ours(Type t) => _lines.ContainsKey(t.Assembly);
    static MethodInfo Plain(MethodInfo m) => (MethodInfo)Plain((MethodBase)m);
    static MethodBase Plain(MethodBase m) => m.Module.ResolveMethod(m.MetadataToken)!;                    // without its type arguments

    void Add(MethodBase m)
    {
        if (m.DeclaringType is not { } type || !Ours(type) || !_seen.Add(m = Plain(m))) return;
        _next.Enqueue(m);
        type = m.DeclaringType!;
        if (type.TypeInitializer is { } first) Add(first);
        // an iterator or a lambda: nobody calls its steps by name
        if (type.Name[0] == '<' && m.IsConstructor && typeof(System.Collections.IEnumerator).IsAssignableFrom(type)) foreach (var step in type.GetMethods(All)) Add(step);
        if (m is MethodInfo f) foreach (var by in _overrides[f]) Add(by);
    }

    static string Name(Type t) => t.DeclaringType is { } around ? $"{Name(around)}+{t.Name}" : t.Name;

    string? FileOf(MethodBase m)
    {
        var lines = _lines[m.Module.Assembly];
        var row = MetadataTokens.MethodDefinitionHandle(m.MetadataToken & 0xffffff).ToDebugInformationHandle();
        var info = lines.GetMethodDebugInformation(row);
        if (info.SequencePointsBlob.IsNil) return null;
        return lines.GetString(lines.GetDocument(info.Document.IsNil ? info.GetSequencePoints().First().Document : info.Document).Name);
    }

    /// <summary>The files that a type is written in.</summary>
    string[] Of(Type t)
    {
        var files = t.GetMethods(All).Concat<MethodBase>(t.GetConstructors(All)).Select(FileOf).OfType<string>().Where(f => !f.Contains("/obj/") && !f.Contains("\\obj\\")).Distinct().ToArray();
        if (files.Length > 0) return files;
        var written = new Regex($@"\b(class|struct|record|interface|enum)\s+{Regex.Escape(t.Name)}\b");
        return _lines[t.Assembly].Documents.Select(d => _lines[t.Assembly].GetString(_lines[t.Assembly].GetDocument(d).Name)).Where(f => File.Exists(f) && written.IsMatch(File.ReadAllText(f))).ToArray();
    }

    void Follow(MethodBase m)
    {
        string by = $"{m.DeclaringType!.Name}.{m.Name}";
        if (FileOf(m) is { } file) Files.TryAdd(file, by);
        if (m.GetMethodBody() is not { } body) return;
        foreach (var v in body.LocalVariables) Use(v.LocalType, by);
        var il = body.GetILAsByteArray()!;
        Type[]? types = m.DeclaringType!.IsGenericType ? m.DeclaringType.GetGenericArguments() : null, own = m.IsGenericMethod ? m.GetGenericArguments() : null;
        for (int i = 0; i < il.Length;)
        {
            short value = il[i++];
            if (value == 0xfe) value = (short)(0xfe00 | il[i++]);
            var code = Codes[value];
            if (code.OperandType is OperandType.InlineMethod or OperandType.InlineField or OperandType.InlineType or OperandType.InlineTok)
            {
                switch (m.Module.ResolveMember(BitConverter.ToInt32(il, i), types, own))
                {
                    case MethodBase to:
                        if (to.IsSpecialName && to.Name.StartsWith("get_") && to.DeclaringType != m.DeclaringType) Read.TryAdd($"{Name(to.DeclaringType!)}.{to.Name[4..]}", by);
                        if (to.DeclaringType is { } d) Use(d, by);
                        if (to.IsGenericMethod) foreach (var a in to.GetGenericArguments()) Use(a, by);
                        Add(to);
                        break;
                    case FieldInfo f: if (f.DeclaringType != m.DeclaringType) Read.TryAdd($"{Name(f.DeclaringType!)}.{f.Name}", by); Use(f.DeclaringType!, by); if (f.IsStatic && Ours(f.DeclaringType!) && f.DeclaringType!.TypeInitializer is { } first) Add(first); break;
                    case Type t: Use(t, by); break;
                }
            }
            i += code.OperandType switch
            {
                OperandType.InlineNone => 0, OperandType.ShortInlineBrTarget or OperandType.ShortInlineI or OperandType.ShortInlineVar => 1, OperandType.InlineVar => 2,
                OperandType.InlineI8 or OperandType.InlineR => 8, OperandType.InlineSwitch => 4 + 4 * BitConverter.ToInt32(il, i), _ => 4,
            };
        }
    }

    readonly HashSet<Type> _used = [];
    void Use(Type t, string by)
    {
        if (t.HasElementType) { Use(t.GetElementType()!, by); return; }
        if (t.IsGenericType) foreach (var a in t.GetGenericArguments()) Use(a, by);
        if (t.IsGenericParameter || !Ours(t) || !_used.Add(t)) return;
        // one that is written in several files is only as good as the methods that are called
        if (Of(t) is [var file]) Files.TryAdd(file, $"{t.Name}, used by {by}");
    }
}
