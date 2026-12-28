using System.Diagnostics;
using System.Runtime.InteropServices;
namespace CityCelTest;
/// TEMPORARY
public static class Prof
{
    [DllImport("/System/Library/Frameworks/OpenGL.framework/OpenGL")] public static extern void glFinish();
    public static readonly bool Split = Environment.GetEnvironmentVariable("SPLIT") == "1";
    public static readonly string Out = Environment.GetEnvironmentVariable("PROF") ?? "/dev/null";
    public static readonly string[] Pass = { "cull", "c0", "c1", "c2", "c3", "solid", "fx", "lines", "gum" };
    public static int At; public static int[] Draws = new int[9]; public static long[] Tris = new long[9]; public static double[] Ms = new double[9];
    public static Dictionary<(int, string), (int D, long T)> Models = new();
    public static bool Census; static long _t; public static StreamWriter? W; static int _gc;
    public static void Begin() { Array.Clear(Draws); Array.Clear(Tris); Array.Clear(Ms); Models.Clear(); _t = Stopwatch.GetTimestamp(); At = 0; }
    public static void Next(int p) { if (Split) glFinish(); long n = Stopwatch.GetTimestamp(); Ms[At] += Stopwatch.GetElapsedTime(_t, n).TotalMilliseconds; _t = n; At = p; }
    public static void Draw(string name, int tris) { Draws[At]++; Tris[At] += tris; if (Census) { var v = Models.GetValueOrDefault((At, name)); Models[(At, name)] = (v.D + 1, v.T + tris); } }
    public static void Row(int frame, string where, double update, double cpu, double finish, double whole)
    {
        W ??= new StreamWriter(Out);
        if (frame == 0) W.WriteLine("frame,variant,x,y,update,cpu,finish,whole,gc," + string.Join(",", Pass.Select(p => "d_" + p)) + "," + string.Join(",", Pass.Select(p => "t_" + p)) + "," + string.Join(",", Pass.Select(p => "m_" + p)) + ",cull,upload,copies,seen,asked");
        int gc = GC.CollectionCount(0) + GC.CollectionCount(1) * 1000 + GC.CollectionCount(2) * 1000000;
        W.WriteLine(FormattableString.Invariant($"{frame},{Variant},{where},{update:F3},{cpu:F3},{finish:F3},{whole:F3},{gc - _gc},{string.Join(",", Draws)},{string.Join(",", Tris)},{string.Join(",", Ms.Select(m => m.ToString("F3")))},{CullMs:F3},{UploadMs:F3},{Copies},{Seen?.Count ?? 0},{Asked}"));
        _gc = gc;
        if (Census && Variant == 0 && Draws.Sum() > _most) { _most = Draws.Sum(); File.WriteAllLines(Out + ".census", Models.OrderByDescending(m => m.Value.D).Select(m => $"{frame},{Pass[m.Key.Item1]},{m.Key.Item2},{m.Value.D},{m.Value.T}")); }
    }
    static int _most;
    public static readonly int Stride = int.Parse(Environment.GetEnvironmentVariable("STRIDE") ?? "2");
    // variants separated by |, each a list of passes or pass:model to leave out, or double, doublebound, super1, msaa0
    static readonly string[][] _variants = (Environment.GetEnvironmentVariable("SKIP") ?? "").Split('|').Select(v => v.Split(',')).ToArray();
    static readonly int _reps = int.Parse(Environment.GetEnvironmentVariable("REPS") ?? "1");
    static string[] _skip = _variants[0]; public static int Variant; static int _turn = -1;
    public static float FarView => Has("near300") ? 300 : Has("near600") ? 600 : float.PositiveInfinity;
    public static double CullMs, UploadMs; public static int Copies;
    public static void Culled() { long n = Stopwatch.GetTimestamp(); CullMs = Stopwatch.GetElapsedTime(_t, n).TotalMilliseconds; _up = n; }
    public static void Uploaded(int n) { UploadMs = Stopwatch.GetElapsedTime(_up).TotalMilliseconds; Copies = n; }
    static long _up;
    public static HashSet<(Batch, int)>? Seen; public static bool NeedSeen; public static int Asked;
    public static bool Has(string v) => Array.IndexOf(_skip, v) >= 0;
    /// Steps through the variants, true while the pose stays
    public static bool NextVariant()
    {
        int all = _variants.Length * _reps;
        _turn = (_turn + 1) % all;
        Variant = (_turn + _turn / _variants.Length) % _variants.Length;
        _skip = _variants[Variant];
        if (_turn == 0) NeedSeen = _variants.Any(v => Array.IndexOf(v, "occ") >= 0);
        return _turn > 0;
    }
    public static bool Skip(string name) => _skip.Length > 0 && _skip[0] != "" && (Array.IndexOf(_skip, Pass[At]) >= 0 || Array.IndexOf(_skip, Pass[At] + ":" + name) >= 0);

    /// n more Tenjins in a square east of the first
    public static string Synth(string text, int n)
    {
        var lines = text.Split('\n').ToList();
        int a = lines.FindIndex(l => l.StartsWith("hub Tenjin ")), b = lines.FindIndex(a + 1, l => l.StartsWith("hub ") || l.StartsWith("freeway ") || l.StartsWith("sea "));
        var block = lines.GetRange(a + 1, b - a - 1);
        int side = (int)Math.Ceiling(Math.Sqrt(n)), k = 0;
        for (int j = 0; j < side; j++)
            for (int i = 0; i < side && k < n; i++, k++)
            {
                lines.Insert(b++, $"hub T{k} T{k} at {540 + (i - side / 2) * 700},{3400 + j * 740} seed={8 + k}");
                lines.InsertRange(b, block); b += block.Count;
            }
        return string.Join('\n', lines);
    }
}
