using CityGen;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics.PackedVector;
using Flat = System.Numerics.Vector2;
namespace CityCelTest;

/// <summary>Prototype. FARLOOK=0: today, 1: boxes in the colors of the buildings, 2: boxes in one hazy color.</summary>
static class FarTowns
{
    public static readonly int Look = int.Parse(Environment.GetEnvironmentVariable("FARLOOK") ?? "0");
    static readonly Dictionary<string, (float X0, float Y0, float X1, float Y1, float Top, (Color, Color, Color) Wall, (Color, Color, Color) Roof)> _shapes = new();
    static readonly Dictionary<Layout, Batch> _made = new(ReferenceEqualityComparer.Instance as IEqualityComparer<Layout>);
    public static int Count, Triangles;

    static (float, float, float, float, float, (Color, Color, Color), (Color, Color, Color)) Shape(string name)
    {
        if (_shapes.TryGetValue(name, out var s)) return s;
        var file = CityFiles.Model("far_" + name);
        var m = new CelModel(null, File.Exists(file) ? file : CityFiles.Model(name));
        var wall = new Dictionary<(Color, Color, Color), float>(); var roof = new Dictionary<(Color, Color, Color), float>();
        for (int t = 0; t < m.Reflections; t++)
        {
            SolidVertex a = m.Corners[m.Corner(t)], b = m.Corners[m.Corner(t, 1)], c = m.Corners[m.Corner(t, 2)];
            var n = Vector3.Cross(b.Position - a.Position, c.Position - a.Position);
            float area = n.Length(); if (area < 1e-6f) continue;
            var to = Math.Abs(n.Z) / area < .3f ? wall : roof;
            var key = (a.Light, a.Mid, a.Shade);
            to[key] = to.GetValueOrDefault(key) + area;
        }
        var w = wall.MaxBy(k => k.Value).Key;
        return _shapes[name] = (m.Box.Min.X, m.Box.Min.Y, m.Box.Max.X, m.Box.Max.Y, m.Box.Max.Z, w, roof.Count > 0 ? roof.MaxBy(k => k.Value).Key : w);
    }

    static Batch Make(ToGraphics graphics, BuiltRegion built, Layout hub)
    {
        var v = new List<SolidVertex>(); var ix = new List<int>();
        var mist = (new Color(148, 178, 206), new Color(132, 162, 194), new Color(112, 142, 178));
        void Quad(Vector3 a, Vector3 b, Vector3 c, Vector3 d, (Color L, Color M, Color S) color)
        {
            var n = Vector3.Normalize(Vector3.Cross(b - a, c - a));
            int o = v.Count;
            foreach (var p in new[] { a, b, c, d }) v.Add(new SolidVertex { Position = p, Normal = new NormalizedShort4(new Vector4(n, 0)), Light = color.L, Mid = color.M, Shade = color.S });
            ix.AddRange(new[] { o, o + 1, o + 2, o, o + 2, o + 3 });
        }
        foreach (var p in hub.Pieces.Where(p => Catalog.IsBuilding(p.Name)))
        {
            var (x0, y0, x1, y1, top, wall, roof) = Shape(p.Name);
            if (Look == 2) (wall, roof) = (mist, mist);
            float ground = (float)((p.Base ?? hub.Relief?.At(p.X, p.Y) ?? 0) + p.Z);
            Vector3 At(float x, float y, float z) { var (dx, dy) = Piece.Rotate(x, y, p.Turn); return new((float)(p.X + dx), (float)(p.Y + dy), z); }
            var c = new[] { (x0, y0), (x1, y0), (x1, y1), (x0, y1) };
            for (int i = 0; i < 4; i++) { var (a, b) = (c[i], c[(i + 1) % 4]); Quad(At(a.Item1, a.Item2, 0), At(b.Item1, b.Item2, 0), At(b.Item1, b.Item2, ground + top), At(a.Item1, a.Item2, ground + top), wall); }
            Quad(At(x0, y0, ground + top), At(x1, y0, ground + top), At(x1, y1, ground + top), At(x0, y1, ground + top), roof);
        }
        var m = new CelModel(graphics, v.ToArray(), ix.ToArray(), []);
        return new Batch(m, new[] { Vector4.Zero }, false) { From = m.From, Tinted = Look == 2 ? Tinted.Mountain : Tinted.City };
    }

    public static Batch[] Around(ToGraphics graphics, IWorldSource source, Flat car)
    {
        var all = new List<Batch>(); (Count, Triangles) = (0, 0);
        if (Look > 0)
            for (int i = 0; i < source.Regions.Count; i++)
            {
                if (Surroundings.Distance(source.Regions[i].Land, car) > 9000) continue;
                var built = source.Ask(i).Result;
                foreach (var hub in built.Region.Hubs)
                {
                    if (Surroundings.Distance(hub.Bounds, car) <= Surroundings.Far || !hub.Pieces.Any(p => Catalog.IsBuilding(p.Name))) continue;
                    if (!_made.TryGetValue(hub, out var b)) _made[hub] = b = Make(graphics, built, hub);
                    all.Add(b); Count++; Triangles += b.Model.Triangles;
                }
            }
        return all.ToArray();
    }

    /// <summary>Places on the freeways of the first region from which a town 4000 to 6500 m away is ahead.</summary>
    public static void Search(IWorldSource source)
    {
        var region = source.Ask(0).Result.Region;
        foreach (var f in region.Freeways)
            foreach (bool back in new[] { false, true })
                for (double share = .1; share < .95; share += .1)
                {
                    double s = f.Line.Length * share; var a = f.Line.At(s); var b = f.Line.At(Math.Min(s + 5, f.Line.Length));
                    double way = Math.Atan2(b.Y - a.Y, b.X - a.X) + (back ? Math.PI : 0);
                    foreach (var (h, r) in source.Regions.Take(12).SelectMany((r, i) => r.Plan.Hubs.Select(h => (h, i))).Where(h => h.h.Name is "Tenjin" or "Shinto" && h.i > 0))
                    {
                        double d = Math.Sqrt(Math.Pow(h.X - a.X, 2) + Math.Pow(h.Y - a.Y, 2)), off = Math.IEEERemainder(Math.Atan2(h.Y - a.Y, h.X - a.X) - way, 2 * Math.PI) * 180 / Math.PI;
                        if (d is > 4100 and < 6500 && Math.Abs(off) < 24) Console.WriteLine($"{f.Plan.Name} {(back ? "back" : "on")} {share:F1} at {a.X:F0},{a.Y:F0} -> {h.Name} of {r}: {d:F0} m, {off:F0} degrees left");
                    }
                }
    }
}
