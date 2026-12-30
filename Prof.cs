using System.Diagnostics;
using System.Globalization;

namespace CityCelTest;

/// TEMPORARY measuring harness of the branch speed-measure. Never to main.
/// SPEED_VARIANTS: variants separated by |, each a list of flags separated by commas. The first should be "base".
public static class Prof
{
    [System.Runtime.InteropServices.DllImport("libSDL2-2.0.0.dylib")] public static extern void SDL_GL_GetDrawableSize(IntPtr window, out int w, out int h);
    [System.Runtime.InteropServices.DllImport("libSDL2-2.0.0.dylib")] public static extern void SDL_GetWindowSize(IntPtr window, out int w, out int h);
    [System.Runtime.InteropServices.DllImport("libSDL2-2.0.0.dylib")] public static extern uint SDL_GetWindowFlags(IntPtr window);

    public static readonly bool On = Environment.GetEnvironmentVariable("SPEED_VARIANTS") != null;
    static readonly string[][] Variants = (Environment.GetEnvironmentVariable("SPEED_VARIANTS") ?? "base").Split('|').Select(v => v.Split(',')).ToArray();
    static readonly string Out = Environment.GetEnvironmentVariable("SPEED_OUT") ?? "/dev/null";
    static readonly int Turns = int.Parse(Environment.GetEnvironmentVariable("SPEED_TURNS") ?? "8"), InTurn = int.Parse(Environment.GetEnvironmentVariable("SPEED_FRAMES") ?? "12");
    const int Skipped = 4;
    public static readonly string? Shots = Environment.GetEnvironmentVariable("SPEED_SHOTS");
    public static readonly string[]? Only = Environment.GetEnvironmentVariable("SPEED_PLACES")?.Split(',');

    static string[] _flags = Variants[0];
    public static int Variant;
    public static bool Has(string flag) => Array.IndexOf(_flags, flag) >= 0;
    public static float Super => Has("super1") ? 1 : Has("super15") ? 1.5f : 2;
    public static int Msaa => Has("msaa0") ? 0 : Has("msaa2") ? 2 : Has("msaa8") ? 8 : 4;
    public static int ShadowSize => Has("sh1024") ? 1024 : 2048;
    public static float Plain => Has("plain2") ? 2 : Has("plain1") ? 1 : 0;

    public static string Class(Batch b) => b.Model.Ground ? "ground" : b.Trees || b.Full > 0 ? "trees" : b.Tinted is Tinted.Clouds or Tinted.Mountain ? "backdrop" : "city";
    /// no + pass, or no + pass + . + class
    public static bool Skip(string pass, Batch? b = null) => On && (Has("no" + pass) || b != null && (Has("no" + pass + "." + Class(b)) || Has("no." + Class(b))));

    // ---- laps of the main thread, in ms of this frame
    static readonly string[] Names = { "update", "surround", "advance", "traffic", "people", "follow", "prep", "cull", "walls", "hide", "cullshadow", "upload", "shadow", "scene", "lines", "resolve", "ui", "rest" };
    static readonly double[] Now = new double[Names.Length];
    static long _t;
    public static void Start() => _t = Stopwatch.GetTimestamp();
    public static void Lap(string name)
    {
        long n = Stopwatch.GetTimestamp();
        Now[Array.IndexOf(Names, name)] += Stopwatch.GetElapsedTime(_t, n).TotalMilliseconds;
        _t = n;
    }
    public static long Stamp() => Stopwatch.GetTimestamp();
    public static void Add(string name, long since) => Now[Array.IndexOf(Names, name)] += Stopwatch.GetElapsedTime(since).TotalMilliseconds;

    // ---- the frames
    sealed class Kept { public readonly List<double> Whole = new(), Cpu = new(); public readonly List<double>[] ByTurn = Enumerable.Range(0, Turns).Select(_ => new List<double>()).ToArray(); public readonly List<double>[] Laps = Names.Select(_ => new List<double>()).ToArray(); public int Draws, Triangles; }
    static Kept[] _kept = [];
    static int _n = -1;
    static long _last;
    static StreamWriter? _w;
    public static int All => Variants.Length * Turns * InTurn;

    /// <summary>Before the update of a frame. False: this place is done.</summary>
    public static bool Next()
    {
        _n++;
        if (_n == 0) _kept = Variants.Select(_ => new Kept()).ToArray();
        if (_n >= All) { _n = -1; return false; }
        int turn = _n / (Variants.Length * InTurn);
        Variant = (_n / InTurn + turn) % Variants.Length;            // another order in each turn
        _flags = Variants[Variant];
        Array.Clear(Now);
        return true;
    }

    public static bool Shooting => Shots != null && _n >= 0 && _n / (Variants.Length * InTurn) == 0 && _n % InTurn == InTurn - 1;
    public static string Name => string.Join(",", _flags);

    /// <summary>After drawing.</summary>
    public static void After(long start, CelRenderer renderer)
    {
        double cpu = Stopwatch.GetElapsedTime(start).TotalMilliseconds;
        if (!Has("nofinish")) FrameTimer.Finish();
        long now = Stopwatch.GetTimestamp();
        if (_n % InTurn >= Skipped)
        {
            var k = _kept[Variant];
            k.Whole.Add(Stopwatch.GetElapsedTime(_last, now).TotalMilliseconds);
            k.ByTurn[_n / (Variants.Length * InTurn)].Add(k.Whole[^1]);
            k.Cpu.Add(cpu);
            for (int i = 0; i < Names.Length; i++) k.Laps[i].Add(Now[i]);
            (k.Draws, k.Triangles) = (renderer.DrawCalls, renderer.Triangles);
        }
        _last = now;
    }

    static double Median(List<double> l) { if (l.Count == 0) return 0; var s = l.OrderBy(x => x).ToArray(); return s[s.Length / 2]; }
    static double Low(List<double> l) { if (l.Count == 0) return 0; var s = l.OrderBy(x => x).ToArray(); return s[s.Length / 5]; }

    public static void Tell(string place, string size)
    {
        bool fresh = !File.Exists(Out);
        _w ??= new StreamWriter(Out, true);
        if (fresh) _w.WriteLine("place,size,variant,n,whole,whole20,delta,paired,spread,cpudraw,draws,Mtris," + string.Join(",", Names));
        double first = Median(_kept[0].Whole);
        Console.WriteLine($"== {place} {size}");
        for (int v = 0; v < Variants.Length; v++)
        {
            var k = _kept[v];
            double whole = Median(k.Whole);
            var pairs = Enumerable.Range(0, Turns).Select(t => Median(k.ByTurn[t]) - Median(_kept[0].ByTurn[t])).OrderBy(x => x).ToList();
            double paired = Median(pairs), spread = (pairs[pairs.Count * 3 / 4] - pairs[pairs.Count / 4]) / 2;
            string name = string.Join("+", Variants[v]);
            string laps = string.Join(",", k.Laps.Select(l => Median(l).ToString("F3", CultureInfo.InvariantCulture)));
            _w.WriteLine(FormattableString.Invariant($"{place},{size},{name},{k.Whole.Count},{whole:F3},{Low(k.Whole):F3},{whole - first:F3},{paired:F3},{spread:F3},{Median(k.Cpu):F3},{k.Draws},{k.Triangles / 1e6:F2},{laps}"));
            Console.WriteLine(FormattableString.Invariant($"  {name,-28} {whole,6:F2} ms, paired {paired,6:+0.00;-0.00} +-{spread:F2}, low {Low(k.Whole):F2}, cpu draw {Median(k.Cpu):F2}, {k.Draws} draws, {k.Triangles / 1e6:F1} M"));
        }
        _w.Flush();
        var b = _kept[0];
        Console.WriteLine("  laps of base: " + string.Join(", ", Names.Select((nm, i) => FormattableString.Invariant($"{nm} {Median(b.Laps[i]):F2}"))));
    }
}
