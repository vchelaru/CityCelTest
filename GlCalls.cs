using System.Reflection;
using System.Reflection.Emit;
using Microsoft.Xna.Framework.Graphics;

namespace CityCelTest;

/// <summary>
/// For --costs --gl: counts the calls that MonoGame makes into OpenGL, by name. A count is the same however busy the computer is, and each call costs the main thread
/// time, in a browser far more than on a desktop. It puts a counter in front of every function that MonoGame's desktop version has looked up, so not in a played game and not in a browser.
/// </summary>
static class GlCalls
{
    public static long[] Counts = [];
    static string[] _names = [];
    static Delegate[] _real = [];
    static readonly long[] _before = new long[1024], _until = new long[1024];
    static bool _held;

    /// <summary>The functions that our own code calls, see Instances: counted with the others.</summary>
    internal static int Own(string name)
    {
        Array.Resize(ref _names, _names.Length + 1);
        Array.Resize(ref Counts, Counts.Length + 1);
        _names[^1] = name;
        return _names.Length - 1;
    }

    public static bool On { get; private set; }

    public static void Begin()
    {
        if (On || OperatingSystem.IsBrowser()) return;
        On = true;
        var gl = typeof(GraphicsDevice).Assembly.GetType("MonoGame.OpenGL.GL") ?? throw new InvalidOperationException("MonoGame has no MonoGame.OpenGL.GL");
        var fields = gl.GetFields(BindingFlags.Static | BindingFlags.NonPublic | BindingFlags.Public).Where(f => typeof(Delegate).IsAssignableFrom(f.FieldType) && f.GetValue(null) != null).ToArray();
        int first = _names.Length;
        _names = [.. _names, .. fields.Select(f => f.Name)];
        Array.Resize(ref Counts, _names.Length);
        _real = new Delegate[_names.Length];
        for (int i = 0; i < fields.Length; i++)
        {
            int n = first + i;
            var real = _real[n] = (Delegate)fields[i].GetValue(null)!;
            var invoke = fields[i].FieldType.GetMethod("Invoke")!;
            var types = invoke.GetParameters().Select(p => p.ParameterType).ToArray();
            var method = new DynamicMethod("Counted" + fields[i].Name, invoke.ReturnType, types, typeof(GlCalls).Module, true);
            var il = method.GetILGenerator();
            // Counts[n]++
            il.Emit(OpCodes.Ldsfld, typeof(GlCalls).GetField(nameof(Counts))!);
            il.Emit(OpCodes.Ldc_I4, n);
            il.Emit(OpCodes.Ldelema, typeof(long));
            il.Emit(OpCodes.Dup);
            il.Emit(OpCodes.Ldind_I8);
            il.Emit(OpCodes.Ldc_I4_1);
            il.Emit(OpCodes.Conv_I8);
            il.Emit(OpCodes.Add);
            il.Emit(OpCodes.Stind_I8);
            // return ((T)_real[n]).Invoke(...)
            il.Emit(OpCodes.Ldsfld, typeof(GlCalls).GetField(nameof(_real), BindingFlags.Static | BindingFlags.NonPublic)!);
            il.Emit(OpCodes.Ldc_I4, n);
            il.Emit(OpCodes.Ldelem_Ref);
            il.Emit(OpCodes.Castclass, fields[i].FieldType);
            for (int a = 0; a < types.Length; a++) il.Emit(OpCodes.Ldarg, a);
            il.Emit(OpCodes.Callvirt, invoke);
            il.Emit(OpCodes.Ret);
            fields[i].SetValue(null, method.CreateDelegate(fields[i].FieldType));
            _ = real;
        }
    }

    public static void Count(int own) => Counts[own]++;

    /// <summary>From here on, for Lines.</summary>
    public static void Mark()
    {
        Array.Copy(Counts, _before, Counts.Length);
        _held = false;
    }

    /// <summary>Up to here, for Since and Lines: what is called after it, until the next Mark, is whoever measures and not the game. Costs waits for its own question to the card, thousands of calls.</summary>
    public static void Hold()
    {
        Array.Copy(Counts, _until, Counts.Length);
        _held = true;
    }

    static long Counted(int i) => (_held ? _until[i] : Counts[i]) - _before[i];

    public static long Since() { long all = 0; for (int i = 0; i < Counts.Length; i++) all += Counted(i); return all; }

    /// <summary>What was called since Mark, in so many frames: the sum, then the most frequent ones.</summary>
    public static IEnumerable<string> Lines(int frames, double draws, int most = 14)
    {
        double all = Since() / (double)frames;
        yield return FormattableString.Invariant($"  OpenGL: {all:0} calls a frame, {all / Math.Max(draws, 1):0.0} for each of {draws:0} draws");
        foreach (var (name, count) in _names.Select((name, i) => (name, Counted(i))).Where(c => c.Item2 > 0).OrderByDescending(c => c.Item2).Take(most))
            yield return FormattableString.Invariant($"    {name,-34} {count / (double)frames,8:0.#}");
    }
}
