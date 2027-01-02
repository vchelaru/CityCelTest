using CityGen;
using Microsoft.Xna.Framework;

namespace CityCelTest;

/// <summary>The tracks of the railways over the land. Their banks, cuts, bridges and tunnels are made as those of a road are, see LandMesh.</summary>
sealed partial class CityMesh
{
    /// <summary>The bed of each railway outside of the towns, with one or two tracks on it. For each 1920 m one model, with a section for every 240 m.</summary>
    public IEnumerable<CelModel?> Beds(ToGraphics? graphics)
    {
        const int together = 8;
        foreach (var rail in _region.Rails)
        {
            var open = _region.Open(rail);
            var level = rail.Meets.Where(m => m.How == "level").Select(m => m.Road.HalfAt(m.At) / Math.Sin(m.Angle * Math.PI / 180) is var half ? (From: m.S - half, To: m.S + half, m.Road) : default).ToArray();
            var cuts = Cuts(rail.Bed).Concat(level.SelectMany(l => new[] { l.From, l.To })).Concat(rail.Doubles.SelectMany(d => new[] { rail.Within(d.From), rail.Within(d.To) })).Order().ToArray();
            var sections = new List<int>();
            int before = 0;
            for (double from = 0; from < rail.Length; from += Chunk)
            {
                yield return null;
                foreach (var (a, b) in open)
                    foreach (var (s0, s1) in Between(cuts, Math.Max(a, from), Math.Min(b, from + Chunk)))
                        if (s1 > s0) Bed(rail, s0, s1, level);
                foreach (var (a, b) in open) Sleepers(rail, Math.Max(a, from), Math.Min(b, from + Chunk), level);
                _dry = false;
                if (_i.Count / 3 > before) sections.Add(_i.Count / 3 - before);
                before = _i.Count / 3;
                if (((int)(from / Chunk) + 1) % together != 0 && from + Chunk < rail.Length) continue;
                foreach (var step in Take(graphics, sections.ToArray())) yield return step;
                sections.Clear();
                before = 0;
            }
        }
    }

    /// <summary>In place of a car whose model isn't made yet: a plain box on its rails, as long as that one will be.</summary>
    public static CelModel StandIn(ToGraphics graphics, Palette palette, float half)
    {
        var mesh = new CityMesh(palette);
        (Vector3 From, Vector3 To, string Color)[] boxes = [(new(-half + .25f, -1.3f, 1.1f), new(half - .25f, 1.3f, 3.6f), "gray"), (new(-half + 1.5f, -.9f, .25f), new(half - 1.5f, .9f, 1.1f), "black")];
        foreach (var (a, b, color) in boxes)
        {
            Vector3 P(int x, int y, int z) => new(x > 0 ? b.X : a.X, y > 0 ? b.Y : a.Y, z > 0 ? b.Z : a.Z);
            mesh.Quad(P(0, 0, 1), P(1, 0, 1), P(1, 1, 1), P(0, 1, 1), color);
            mesh.Quad(P(0, 0, 0), P(1, 0, 0), P(1, 0, 1), P(0, 0, 1), color);
            mesh.Quad(P(1, 1, 0), P(0, 1, 0), P(0, 1, 1), P(1, 1, 1), color);
            mesh.Quad(P(1, 0, 0), P(1, 1, 0), P(1, 1, 1), P(1, 0, 1), color);
            mesh.Quad(P(0, 1, 0), P(0, 0, 0), P(0, 0, 1), P(0, 1, 1), color);
        }
        return new(graphics, mesh._v.ToArray(), mesh._i.ToArray(), []);
    }
    CityMesh(Palette palette) => (_region, _ground, _palette) = (null!, null!, palette);

    /// <summary>A piece of it: ballast, the strip beside it on both sides, and the rails.</summary>
    void Bed(RailLine rail, double s0, double s1, (double From, double To, Freeway Road)[] level)
    {
        const double gauge = .62, half = .045, slope = 10;             // as in a town, see Track
        var f = rail.Bed;
        double mid = (s0 + s1) / 2;
        string kind = f.Over!.Kind(mid);
        _dry = kind == "tunnel";
        if (!Array.Exists(level, l => mid > l.From && mid < l.To))
        {
            double h0 = f.HalfAt(s0), h1 = f.HalfAt(s1), wide = kind == "" ? Landscape.Verge : Landscape.Aside;
            Quad(On(f, s0, -h0, 0), On(f, s1, -h1, 0), On(f, s1, h1, 0), On(f, s0, h0, 0), "ballast");
            foreach (int side in new[] { -1, 1 })
            {
                float e0 = kind == "" ? (float)_region.Edge(f, s0, side) : 0, e1 = kind == "" ? (float)_region.Edge(f, s1, side) : 0;
                Vector3 a = On(f, s0, side * h0, 0), b = On(f, s1, side * h1, 0), c = On(f, s1, side * (h1 + wide), e1), d = On(f, s0, side * (h0 + wide), e0), down = new(0, 0, -1);
                string color = kind == "" ? "verge" : "concrete";
                if (side < 0) Quad(d, c, b, a, color); else Quad(a, b, c, d, color);
                if (kind != "") continue;
                if (side < 0) Quad(d + down, c + down, c, d, color); else Quad(c + down, d + down, d, c, color);
            }
        }
        double Top(double s) => Railway.Flush + (Railway.Top - Railway.Flush) * Math.Clamp(level.Select(l => Math.Max(l.From - s, s - l.To) / slope).DefaultIfEmpty(1).Min(), 0, 1);
        // a road that rises a little across the rails has them in its surface all the same
        double In(double s, double off)
        {
            foreach (var l in level)
                if (1 - Math.Max(l.From - s, s - l.To) / slope is var share and > 0 && f.Line.At(s, off) is var (x, y) && l.Road.Line.Locate(x, y, out double at, out _)) return (l.Road.Z(at) - f.Z(s)) * Math.Min(share, 1);
            return 0;
        }
        foreach (int track in rail.Aside(mid) > 0 ? [-1, 1] : new[] { 0 })
        {
            double t0 = track * rail.Aside(s0), t1 = track * rail.Aside(s1);
            foreach (double r in new[] { -gauge, gauge })
            {
                float z0 = (float)(Top(s0) + In(s0, t0 + r)), z1 = (float)(Top(s1) + In(s1, t1 + r));
                Vector3 a = On(f, s0, t0 + r - half, z0), b = On(f, s1, t1 + r - half, z1), c = On(f, s1, t1 + r + half, z1), d = On(f, s0, t0 + r + half, z0), down = new(0, 0, -(float)Railway.Top);
                Quad(a, b, c, d, "chrome");
                Quad(a + down, b + down, b, a, "chrome");
                Quad(c + down, d + down, d, c, "chrome");
            }
        }
    }

    /// <summary>Only what is seen of them from above: there are 1,400 to the kilometer. Where two tracks part, one is as long as both need.</summary>
    void Sleepers(RailLine rail, double from, double to, (double From, double To, Freeway Road)[] level)
    {
        const double apart = .7, wide = .24, half = 1.1;
        const float up = .06f;
        var f = rail.Bed;
        for (double s = Math.Ceiling(from / apart) * apart; s + wide < to; s += apart)
        {
            if (Array.Exists(level, l => s + wide > l.From - 5 && s < l.To + 5)) continue;
            double aside = rail.Aside(s);
            _dry = f.Over!.Kind(s) == "tunnel";
            void Lie(double right, double left) => Quad(On(f, s, right, up), On(f, s + wide, right, up), On(f, s + wide, left, up), On(f, s, left, up), "wood");
            if (aside < half + .1) Lie(-aside - half, aside + half);
            else foreach (int track in new[] { -1, 1 }) Lie(track * aside - half, track * aside + half);
        }
    }
}
