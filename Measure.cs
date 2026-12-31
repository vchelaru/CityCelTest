using System.Diagnostics;
using System.Globalization;
using Daylight;

namespace CityCelTest;

/// TEMPORARY measuring harness of the branch far-measure. Never to main.
/// --measure, with MEASURE="base|far500|far500.trees": variants in turns at the places of budget.txt (MEASURE_PLACES=Tenjin,freeway for some).
/// farN: nothing farther than N m is drawn. .ground, .trees, .city: only that kind is cut.
public sealed class Measure
{
    static readonly string[] Variants = (Environment.GetEnvironmentVariable("MEASURE") ?? "base|far500").Split('|');
    static readonly string[]? Only = Environment.GetEnvironmentVariable("MEASURE_PLACES")?.Split(',');
    static readonly int Turns = int.Parse(Environment.GetEnvironmentVariable("MEASURE_TURNS") ?? "16");
    const int InTurn = 12, Skipped = 4, Warm = 40;
    static string _now = "base";
    static float _end = float.MaxValue;
    static string _kind = "";
    public static bool Has(string flag) => _now.Split(',').Contains(flag);

    static void Set(string variant)
    {
        _now = variant;
        (_end, _kind) = (float.MaxValue, "");
        foreach (string f in variant.Split(','))
            if (f.StartsWith("far")) { var w = f[3..].Split('.'); _end = float.Parse(w[0], CultureInfo.InvariantCulture); _kind = w.Length > 1 ? w[1] : ""; }
    }
    public static string Class(Batch b) => b.Model.Ground ? "ground" : b.Trees || b.Full > 0 ? "trees" : "city";
    /// <summary>m from the eye: nothing of this batch is drawn farther away.</summary>
    public static float End(Batch b) => _kind == "" || _kind == Class(b) ? _end : float.MaxValue;
    public static float EndOf(string kind) => _kind == "" || _kind == kind ? _end : float.MaxValue;

    readonly (string Name, string Time)[] _places = File.ReadAllLines(Path.Combine(CityFiles.FindRoot(), "budget.txt")).Select(l => l.Split('#')[0]).Where(l => l.Trim().Length > 0)
        .Select(l => l.Split(',', StringSplitOptions.TrimEntries)).Select(w => (w[0], w[1])).Where(p => Only == null || Only.Contains(p.Item1)).ToArray();
    sealed class Kept { public readonly List<double>[] Whole = [new(), new()], Cpu = [new(), new()]; public readonly List<double>[,] ByTurn = new List<double>[2, Turns]; public long Draws, Triangles, N; public readonly List<double>[] Laps = Enumerable.Range(0, Parts).Select(_ => new List<double>()).ToArray(); }
    Kept[] _kept = [];
    int _place = -1, _n = int.MaxValue - 1, _variant;
    long _last;
    static int One => Variants.Length * InTurn;
    static int All => Warm + 2 * Turns * One;
    bool Wait => (_n - Warm) / (Turns * One) == 0;
    int Turn => (_n - Warm) / One % Turns;

    static readonly string[] Subs = ["before", "choose", "cull", "fix", "upload", "clouds", "puffs", "panels", "story", "dashpre", "minimap", "route", "gumupdate", "gumdraw", "gum2", "hudrest", "c.around", "c.view", "c.walls", "c.trees", "c.hidden", "c.beams", "c.take", "c.runs", "c.shadow"];
    static readonly int Parts = Enum.GetValues<FramePart>().Length + Subs.Length;
    internal static void Sub(string name) { if (!On) return; long now = Stopwatch.GetTimestamp(); _parts[Parts - Subs.Length + Array.IndexOf(Subs, name)] += Stopwatch.GetElapsedTime(_sub, now).TotalMilliseconds; _sub = now; }
    internal static void Add(string name, long ticks) { if (On) _parts[Parts - Subs.Length + Array.IndexOf(Subs, name)] += ticks * 1000.0 / Stopwatch.Frequency; }
    internal static void SubStart() => _sub = Stopwatch.GetTimestamp();
    static long _sub;
    static string PartName(int i) => i < Parts - Subs.Length ? ((FramePart)i).ToString() : "(" + Subs[i - Parts + Subs.Length] + ")";
    static readonly double[] _parts = new double[Parts];
    static long _lap;
    public static bool On;
    public static int GumDraws, Said;
    internal static void Did(FramePart part)
    {
        if (!On) return;
        long now = Stopwatch.GetTimestamp();
        _parts[(int)part] += Stopwatch.GetElapsedTime(_lap, now).TotalMilliseconds;
        _lap = now;
    }

    public bool Next(CityGame game)
    {
        On = true;
        if (++_n >= All)
        {
            if (_place >= 0) Tell();
            if (++_place == _places.Length) return false;
            _n = 0;
            _kept = Variants.Select(_ => new Kept()).ToArray();
            foreach (var k in _kept) for (int w = 0; w < 2; w++) for (int t = 0; t < Turns; t++) k.ByTurn[w, t] = new();
            var p = _places[_place];
            game.At(Day.Clock(p.Time)!.Value);
            var (at, heading) = CityRuns.Standing(p.Name, game.Region);
            game.Put(at, heading);
            game.Wait(2);
            game.Settle();
        }
        _variant = _n < Warm ? 0 : ((_n - Warm) / InTurn + Turn) % Variants.Length;       // another order in each turn
        Set(Variants[_variant]);
        game.Drive(default, 1 / 60f);
        return true;
    }

    public void AfterDraw(long start, CelRenderer renderer)
    {
        Did(FramePart.Hud);
        double cpu = Stopwatch.GetElapsedTime(start).TotalMilliseconds;
        if (_n < Warm || Wait) FrameTimer.Finish();
        long now = Stopwatch.GetTimestamp();
        if (_n >= Warm && (_n - Warm) % InTurn >= Skipped)
        {
            var k = _kept[_variant];
            int w = Wait ? 0 : 1;
            double ms = Stopwatch.GetElapsedTime(_last, now).TotalMilliseconds;
            k.Whole[w].Add(ms);
            k.ByTurn[w, Turn].Add(ms);
            k.Cpu[w].Add(cpu);
            k.Draws += renderer.DrawCalls;
            k.Triangles += renderer.Triangles;
            k.N++;
            if (Wait) for (int i = 0; i < Parts; i++) k.Laps[i].Add(_parts[i]);
        }
        Array.Clear(_parts);
        _lap = Stopwatch.GetTimestamp();
        _last = now;
    }

    static double Median(List<double> l) { if (l.Count == 0) return 0; var s = l.OrderBy(x => x).ToArray(); return s[s.Length / 2]; }

    void Tell()
    {
        var p = _places[_place];
        Console.WriteLine($"== {p.Name} {p.Time}");
        for (int v = 0; v < Variants.Length; v++)
        {
            var k = _kept[v];
            string Paired(int w)
            {
                var pairs = Enumerable.Range(0, Turns).Select(t => Median(k.ByTurn[w, t]) - Median(_kept[0].ByTurn[w, t])).OrderBy(x => x).ToList();
                return FormattableString.Invariant($"{Median(k.Whole[w]),6:F2} ({pairs[pairs.Count / 2]:+0.00;-0.00} +-{(pairs[pairs.Count * 3 / 4] - pairs[pairs.Count / 4]) / 2:F2})");
            }
            Console.WriteLine(FormattableString.Invariant($"  {Variants[v],-22} waiting {Paired(0)}  as played {Paired(1)}  main thread draw {Median(k.Cpu[0]),5:F2} / {Median(k.Cpu[1]),5:F2}  {(double)k.Draws / k.N,4:F0} draws {k.Triangles / (double)k.N / 1e6,5:F2} M"));
            Console.WriteLine("      " + string.Join(" ", Enumerable.Range(0, Parts).Where(i => Median(k.Laps[i]) >= .05).Select(i => FormattableString.Invariant($"{PartName(i)}:{Median(k.Laps[i]):F2}"))));
        }
    }
}
