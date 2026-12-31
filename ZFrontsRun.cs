using System.Diagnostics;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
namespace CityCelTest;
/// <summary>TEMP, for measuring only: the shop fronts as one model against each on its own, in turns.</summary>
public sealed class FrontsRun(string dir, bool time)
{
    static readonly (string Name, string? Hub, string Road, double At, bool Back)[] Places = [("Sakura", null, "", 0, false), ("Ekimae483", "Sakura", "Ekimae", 483, false), ("Oldroad660", "Sakura", "Old_road", 660, false), ("Shotengai100", "Sakura", "Shotengai", 100, false), ("Shotengai20", "Sakura", "Shotengai", 20, false), ("Tenjin", null, "", 0, false), ("TaniS", "Tenjin", "Tani", 210, false), ("Naka330", "Tenjin", "Naka", 330, false), ("Ura", "Tenjin", "Ura", 170, false)];
    static readonly (string Name, string? Hub, string Road, double At, bool Back)[] Timed = [Places[0], Places[1], Places[3], Places[5]];
    static readonly double[] Hours = [14, 17.7, 21];
    bool _done;
    int _p = -1, _n = 1 << 20;
    Color[] _old = [];
    int _dOld, _tOld;
    static readonly bool Wait = Environment.GetEnvironmentVariable("FRONTS_WAIT") == "1";
    int Rounds => time ? 24 : 0;
    const int Warm = 10, Block = 10;
    readonly List<double> _a = [], _b = []; readonly List<double> _diff = []; readonly List<double> _all = [];
    public bool Next(CityGame game)
    {
        if (_done) return false;
        int last = Warm + 8 + Rounds * 2 * Block;
        if (++_n >= last)
        {
            int count = time ? Timed.Length * 2 : Places.Length * Hours.Length;
            if (++_p == count) { if (time) Console.WriteLine($"ALL {_all.Order().ElementAt(_all.Count / 2):F3}"); _done = true; return false; }
            _n = 0; _a.Clear(); _b.Clear(); _diff.Clear();
            var p = (time ? Timed : Places)[_p % (time ? Timed : Places).Length];
            game.At(Hours[time ? _p / Timed.Length : _p / Places.Length]);
            var (at, heading) = p.Hub == null ? CityRuns.Standing(p.Name, game.Region) : CityRuns.Spot(p.Hub, p.Road, (int)p.At, p.Back, game.Region);
            game.Put(at, heading); game.Wait(2); game.Settle();
        }
        Culling.Apart = _n < Warm + 4 || _n >= Warm + 8 && ((_n - Warm - 8) / Block % 2 == 0);
        game.Drive(default, 0);
        return true;
    }
    public void AfterDraw(GraphicsDevice device, CelRenderer r, long start)
    {
        if (_done) return;
        if (Wait) FrameTimer.Finish();
        double ms = Stopwatch.GetElapsedTime(start).TotalMilliseconds;
        string name = $"{(time ? Timed : Places)[_p % (time ? Timed : Places).Length].Name}_{Hours[time ? _p / Timed.Length : _p / Places.Length]}";
        if (_n == Warm + 3) { _old = Capture.Pixels(device); (_dOld, _tOld) = (r.DrawCalls, r.Triangles); Capture.Save(device, Path.Combine(dir, name + "_old.png")); }
        if (_n == Warm + 7)
        {
            var now = Capture.Pixels(device); int d = 0, most = 0, over = 0;
            for (int i = 0; i < now.Length; i++) { int e = Math.Max(Math.Abs(now[i].R - _old[i].R), Math.Max(Math.Abs(now[i].G - _old[i].G), Math.Abs(now[i].B - _old[i].B))); if (i % 1280 < 240 && i < 1280 * 40) e = 0; if (e > 0) d++; if (e > 8) over++; most = Math.Max(most, e); }
            Capture.Save(device, Path.Combine(dir, name + "_new.png"));
            Console.WriteLine($"{name}: draws {_dOld} -> {r.DrawCalls}, M triangles {_tOld / 1e6:F2} -> {r.Triangles / 1e6:F2}, pixels that differ {d}, by over 8: {over}, most {most}");
        }
        int k = _n - Warm - 8;
        if (!time || k < 0 || k % Block < 2) return;
        (Culling.Apart ? _a : _b).Add(ms);
        if (k % (2 * Block) == 2 * Block - 1) { double A = _a.Order().ElementAt(_a.Count / 2), B = _b.Order().ElementAt(_b.Count / 2); _diff.Add(A - B); _all.Add(A - B); _med.Add((A, B)); _a.Clear(); _b.Clear(); }
        if (_n == Warm + 8 + Rounds * 2 * Block - 1) { Console.WriteLine($"{name}: {(Wait ? "whole frame" : "main thread")} {_med.Select(m => m.A).Order().ElementAt(_med.Count / 2):F2} -> {_med.Select(m => m.B).Order().ElementAt(_med.Count / 2):F2} ms, median of differences {_diff.Order().ElementAt(_diff.Count / 2):F3}, quarter {_diff.Order().ElementAt(_diff.Count / 4):F3} to {_diff.Order().ElementAt(_diff.Count * 3 / 4):F3}"); _med.Clear(); }
    }
    readonly List<(double A, double B)> _med = [];
}
