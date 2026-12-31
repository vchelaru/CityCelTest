using System.Numerics;
using CityGen;

namespace CityCelTest;

/// <summary>What stops a car must look like it does. "citycli check" asks here. Reads models, so it is apart from CityChecks.</summary>
public static class LowGround
{
    /// <summary>What stops a car and is lower than this looks like ground, seen over the hood: a curb, a terrace, the edge of a floor.</summary>
    public const float Barrier = .6f;
    const float Eye = 2.2f;                                          // and what hangs higher than this over the ground stops nobody

    /// <summary>
    /// Models that stop a car where nothing tall enough to see does: half a car, a circle this wide, gets all the way into one of their solids and
    /// meets nothing on its way that reaches from below Barrier to above it.
    /// </summary>
    public static IEnumerable<string> LooksOpen(IEnumerable<string> pieces, Func<string, CelModel?> model)
    {
        // reading them takes the most time, so all processors do
        return pieces.Distinct().Order(StringComparer.Ordinal).AsParallel().AsOrdered().Select(Look).OfType<string>();

        string? Look(string name)
        {
            var solids = Catalog.Solids(name);
            if (!solids.Any(r => Math.Min(r.X1 - r.X0, r.Y1 - r.Y0) > 2 * Round) || model(name) is not { Triangles: > 0 } shape || Open(shape, solids) is not var (x, y, area)) return null;
            string where = Catalog.OwnType(name) != null ? $"buildings/{name}.txt" : "CityGen/Catalog.cs";
            return FormattableString.Invariant($"{name} stops cars on {area:0} m2 that look like open ground, around {x:0.#},{y:0.#} of its model. Give it 'solid' lines in {where} that leave this out, or close it with something over {Barrier} m tall");
        }
    }

    const double Round = .8, Cell = .2;

    /// <summary>The middle and the size of what a circle can reach in the solids of a model.</summary>
    static (double X, double Y, double Area)? Open(CelModel model, Rect[] solids)
    {
        double x0 = solids.Min(r => r.X0) - 2, y0 = solids.Min(r => r.Y0) - 2;
        int nx = (int)((solids.Max(r => r.X1) + 2 - x0) / Cell) + 1, ny = (int)((solids.Max(r => r.Y1) + 2 - y0) / Cell) + 1, reach = (int)(Round / Cell);
        var tall = new bool[nx, ny];                                 // no middle of a circle here
        void Tall(double x, double y)
        {
            int i = (int)((x - x0) / Cell), k = (int)((y - y0) / Cell);
            for (int a = Math.Max(i - reach, 0); a <= Math.Min(i + reach, nx - 1); a++)
                for (int b = Math.Max(k - reach, 0); b <= Math.Min(k + reach, ny - 1); b++) if ((a - i) * (a - i) + (b - k) * (b - k) <= reach * reach) tall[a, b] = true;
        }
        for (int t = 0; t < model.Triangles; t++)
        {
            Vector3 a = At(model, t, 0), b = At(model, t, 1), c = At(model, t, 2);
            if (Math.Max(a.Z, Math.Max(b.Z, c.Z)) < Barrier || Math.Min(a.Z, Math.Min(b.Z, c.Z)) > Eye) continue;
            int n = (int)(Math.Max((b - a).Length(), Math.Max((c - a).Length(), (c - b).Length())) / Cell) + 1;
            for (int i = 0; i <= n; i++)
                for (int k = 0; k <= n - i; k++)
                {
                    var p = a + (b - a) * i / n + (c - a) * k / n;
                    if (p.Z >= Barrier && p.Z <= Eye) Tall(p.X, p.Y);
                }
        }
        var seen = new bool[nx, ny];
        var next = new Queue<(int, int)>();
        void Try(int i, int k)
        {
            if (i < 0 || k < 0 || i >= nx || k >= ny || seen[i, k] || tall[i, k]) return;
            seen[i, k] = true;
            next.Enqueue((i, k));
        }
        for (int i = 0; i < nx; i++) { Try(i, 0); Try(i, ny - 1); }
        for (int k = 0; k < ny; k++) { Try(0, k); Try(nx - 1, k); }
        double sx = 0, sy = 0;
        int found = 0;
        while (next.TryDequeue(out var at))
        {
            var (i, k) = at;
            double x = x0 + (i + .5) * Cell, y = y0 + (k + .5) * Cell;
            if (solids.Any(r => r.Grow(-Round).Contains(x, y))) { sx += x; sy += y; found++; }
            Try(i + 1, k);
            Try(i - 1, k);
            Try(i, k + 1);
            Try(i, k - 1);
        }
        return found * Cell * Cell < .5 ? null : (sx / found, sy / found, found * Cell * Cell);

        static Vector3 At(CelModel m, int t, int c) => m.Corners[m.Corner(t, c)].Position is var p ? new(p.X, p.Y, p.Z) : default;
    }
}
