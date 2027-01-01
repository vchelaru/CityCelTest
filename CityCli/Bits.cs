using System.Collections;
using System.Collections.Concurrent;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text;
using CityGen;

namespace CityCli;

/// <summary>A hash of values with every bit of each number: of all their fields, those that nobody else sees too, so that whoever adds one to a type has it in the hash. Of lines of the plan only the file: a town is the same when it moves down in it.</summary>
sealed class Bits
{
    readonly MemoryStream _all = new();
    readonly BinaryWriter _to;
    readonly Dictionary<object, int> _seen = new(ReferenceEqualityComparer.Instance);              // many strips lie along one line, and many lots at one road: each is written once
    public Bits() => _to = new(_all, Encoding.UTF8);

    public byte[] Hash() { _to.Flush(); return SHA256.HashData(_all.GetBuffer().AsSpan(0, (int)_all.Length)); }

    public Bits Write(object? what)
    {
        switch (what)
        {
            case null: _to.Write((byte)0); return this;
            case string s: _to.Write((byte)1); _to.Write(s); return this;
            case double d: _to.Write(d); return this;
            case float f: _to.Write(f); return this;
            case int i: _to.Write(i); return this;
            case bool b: _to.Write(b); return this;
            case Written w: _to.Write(w.File); return this;                       // streets of two sections meet in another way
            case Drawn: return this;                                                // what follows from it is in the town
            case Curve or Road or BuildingType when !_seen.TryAdd(what, _seen.Count): _to.Write((byte)2); _to.Write(_seen[what]); return this;
            // a long line has thousands of places, and the squares that it is found by follow from them
            case Curve c: _to.Write(Lines.GetValue(c, Of)); return this;
            case (double X, double Y)[] places: _to.Write(places.Length); _to.Write(MemoryMarshal.AsBytes(places.AsSpan())); return this;
            case IEnumerable many:
                _to.Write((byte)3);
                foreach (var one in many) { _to.Write((byte)4); Write(one); }
                _to.Write((byte)5);
                return this;
        }
        var type = what.GetType();
        if (type.IsEnum) { _to.Write(Convert.ToInt64(what)); return this; }
        if (type.IsPrimitive) { _to.Write(Convert.ToString(what, System.Globalization.CultureInfo.InvariantCulture)!); return this; }
        _to.Write((byte)6);
        foreach (var f in Fields.GetOrAdd(type, All)) Write(f.GetValue(what));
        return this;
    }

    public void Write(ReadOnlySpan<byte> bytes) { _to.Write(bytes.Length); _to.Write(bytes); }

    static readonly ConditionalWeakTable<Curve, byte[]> Lines = new();
    static byte[] Of(Curve line)
    {
        var its = new Bits();
        foreach (var f in Fields.GetOrAdd(typeof(Curve), All)) if (!typeof(IDictionary).IsAssignableFrom(f.FieldType)) its.Write(f.GetValue(line));
        return its.Hash();
    }

    static readonly ConcurrentDictionary<Type, FieldInfo[]> Fields = new();
    static FieldInfo[] All(Type of)
    {
        var all = new List<FieldInfo>();
        for (var t = of; t != null && t != typeof(object); t = t.BaseType) all.AddRange(t.GetFields(BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly));
        return [.. all];
    }
}
