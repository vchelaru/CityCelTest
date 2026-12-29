using System.Numerics;
using CityGen;

namespace CityCelTest;

/// <summary>Something to steer toward: a landmark of a town, a place of the land, or a long bridge. Kind: which sign it gets. Town: the hub it stands in, or -1.</summary>
public readonly record struct Sight(string Kind, double X, double Y, string Name = "", int Town = -1);

/// <summary>What the map that M opens marks. All of it follows from city.txt, land.txt and the roads as they are built. No graphics.</summary>
public static class MapSights
{
    /// <summary>Meters from which on a bridge is a sight.</summary>
    const double LongBridge = 300;

    /// <summary>Where the road lies in a tunnel, or on a bridge, from one of its meters to another.</summary>
    public static IEnumerable<(double From, double To)> Parts(Freeway road, string kind)
    {
        if (road.Over is not { } over) yield break;
        const double step = 8;                                    // none is shorter
        double from = over.Kind(0) == kind ? 0 : -1;
        for (double s = 0; s < road.Line.Length; s += step)
        {
            double a = s, b = Math.Min(s + step, road.Line.Length);
            if (over.Kind(a) == kind == (over.Kind(b) == kind)) continue;
            while (b - a > .1) if (over.Kind((a + b) / 2) == kind == (from >= 0)) a = (a + b) / 2; else b = (a + b) / 2;
            if (from < 0) from = b;
            else { yield return (from, a); from = -1; }
        }
        if (from >= 0) yield return (from, road.Line.Length);
    }

    public static IEnumerable<(double From, double To)> LongBridges(Freeway road) => Parts(road, "bridge").Where(b => b.To - b.From >= LongBridge);

    public static IEnumerable<Sight> In(Region region)
    {
        for (int i = 0; i < region.Plan.Hubs.Count; i++)
        {
            var hub = region.Plan.Hubs[i];
            foreach (var m in hub.Landmarks.Select(m => (m.Type, At: m.Road.At(m.At, 0))).OrderBy(m => m.At.X)) yield return new(m.Type, m.At.X + hub.X, m.At.Y + hub.Y, "", i);
        }
        foreach (var f in region.Freeways)
            foreach (var (a, b) in LongBridges(f))
                if (f.Line.At((a + b) / 2) is var (x, y)) yield return new("bridge", x, y);
        if (region.Plan.Land?.Land is not { } land) yield break;
        foreach (var m in land.Marks)
        {
            string name = m.Name.Replace('_', ' ');
            if (m.Kind == "place") yield return new(MapSigns.Has(name.ToLowerInvariant()) ? name.ToLowerInvariant() : "place", m.At.X, m.At.Y, name);
            else if (m.Kind == "pass") yield return new("pass", m.At.X, m.At.Y, name);
            else if (m.Kind == "peak" && land.Ranges.Exists(r => r.Power > 2 && (r.Nodes[0].At - m.At).Length < 50)) yield return new("volcano", m.At.X, m.At.Y, name);
        }
    }

    /// <summary>The land that the map has to show of a region.</summary>
    public static Rect Around(Region region) => In(region).Aggregate(MapView.Around(region, 0), (r, s) => new(Math.Min(r.X0, s.X), Math.Min(r.Y0, s.Y), Math.Max(r.X1, s.X), Math.Max(r.Y1, s.Y)));
}

/// <summary>Part of a picture, in pixels, y down.</summary>
public readonly record struct Box(float X0, float Y0, float X1, float Y1)
{
    public static Box At(Vector2 middle, Vector2 size) => new(middle.X - size.X / 2, middle.Y - size.Y / 2, middle.X + size.X / 2, middle.Y + size.Y / 2);
    public Vector2 Middle => new((X0 + X1) / 2, (Y0 + Y1) / 2);
    public Vector2 Size => new(X1 - X0, Y1 - Y0);
    public bool Overlaps(Box o) => X0 < o.X1 && o.X0 < X1 && Y0 < o.Y1 && o.Y0 < Y1;
    public bool Holds(Box o) => o.X0 >= X0 && o.Y0 >= Y0 && o.X1 <= X1 && o.Y1 <= Y1;
    public bool Holds(Vector2 p) => p.X >= X0 && p.X <= X1 && p.Y >= Y0 && p.Y <= Y1;
}

/// <summary>Where the names and signs go on the open map, so that none covers another and as few roads as possible are hidden. No graphics.</summary>
public sealed class MapLabels
{
    public enum Style { Town, Goal, Sight }
    public readonly record struct Name(string Text, Box At, float Size, Style Style);

    public readonly List<Name> Names = new();
    public readonly List<(Sight Sight, Box At)> Signs = new();

    /// <summary>How large a pixel of a window of 1280 x 720 is. In a narrow window letters stay readable.</summary>
    public static float Unit(int width, int height) => Math.Max(Math.Min(width / 1280f, height / 720f), .75f);

    /// <summary>What the window has for the land. Below it is the line with the keys.</summary>
    public static Box Free(int width, int height) => new(0, 0, width, height - 32 * Unit(width, height));

    /// <summary>The land in the free part of the window.</summary>
    public static MapView View(Rect land, int width, int height)
    {
        var free = Free(width, height);
        float edge = 18 * Unit(width, height);                                   // half a sign
        var view = MapView.Fit(land, (int)(free.X1 - 2 * edge), (int)(free.Y1 - 2 * edge));
        return view with { X0 = view.X0 - edge / view.Scale, Y1 = view.Y1 + edge / view.Scale };
    }

    /// <summary>All of a region that the map has to show, but no farther to the west than the land is known. To the east there is only sea.</summary>
    public static MapView View(Region region, int width, int height)
    {
        var view = View(MapSights.Around(region), width, height);
        return region.Plan.Land is { } on ? view with { X0 = Math.Max(view.X0, on.Land.Bounds.X0) } : view;
    }

    readonly List<Box> _taken = new();
    readonly List<Vector2> _roads = new();
    readonly Box _free;
    readonly float _unit;

    /// <summary>measure: how large a text is at size 1.</summary>
    public MapLabels(IReadOnlyList<Region> regions, MapView view, int width, int height, Func<string, Vector2> measure, (Vector2 Place, string Name)? goal = null)
    {
        (_free, _unit) = (Free(width, height), Unit(width, height));
        double step = 4 * _unit / view.Scale;
        foreach (var f in regions.SelectMany(r => r.Freeways))
            for (double s = 0; s < f.Line.Length; s += step) _roads.Add(On(f.Line.At(s)));

        var towns = new List<(string Name, Box At, Sight[] Sights)>();
        var alone = new List<Sight>();
        foreach (var region in regions)
        {
            var sights = MapSights.In(region).ToArray();
            for (int i = 0; i < region.Hubs.Count; i++)
            {
                var b = region.Hubs[i].Bounds;
                var (a, c) = (On((b.X0, b.Y1)), On((b.X1, b.Y0)));
                towns.Add((region.Plan.Hubs[i].Name, new(a.X, a.Y, c.X, c.Y), sights.Where(s => s.Town == i).ToArray()));
            }
            alone.AddRange(sights.Where(s => s.Town < 0));
        }
        foreach (var t in towns) _taken.Add(t.At);
        if (goal is { } g) _taken.Add(Box.At(On((g.Place.X, g.Place.Y)), new(32 * _unit)));

        // what stands at a place of its own, then the names of the towns, which are the most important ones, then what can stand beside a town
        var sign = new Vector2(28 * _unit);
        var named = new List<(Box Sign, string Name)>();
        foreach (var s in alone)
        {
            var at = On((s.X, s.Y));
            var there = Box.At(at, sign);
            if (!Fits(there) || _roads.Exists(there.Holds)) there = Beside(Box.At(at, new(6 * _unit)), sign, false, 60) ?? there;      // the road stays in sight
            Signs.Add((s, Take(there)));
            if (s.Name != "") named.Add((there, s.Name));
        }
        var plates = towns.Select(t => Put(t.Name, t.At, 1.3f, Style.Town, 60)).ToArray();
        if (goal is { } to) Put(to.Name, Box.At(On((to.Place.X, to.Place.Y)), new(32 * _unit)), 1.1f, Style.Goal, 60);
        foreach (var (t, plate) in towns.Zip(plates))
        {
            if (t.Sights.Length == 0) continue;
            var row = new Vector2(sign.X * t.Sights.Length, sign.Y);
            var others = towns.Zip(plates).Where(o => o.First != t).SelectMany(o => new[] { o.First.At, o.Second ?? o.First.At }).ToArray();
            // close to the town or to its name, so that nobody takes it for one of the next town
            if ((new[] { t.At, plate ?? t.At }.Select(b => Closest(b, row, false, 10, others)).Where(c => c != null).MinBy(c => c!.Value.Cost)?.At ?? Closest(t.At, row, false, 90, others)?.At) is not { } at) continue;
            Take(at);
            for (int i = 0; i < t.Sights.Length; i++) Signs.Add((t.Sights[i], new(at.X0 + i * sign.X, at.Y0, at.X0 + (i + 1) * sign.X, at.Y1)));
        }
        foreach (var (at, name) in named) Put(name, at, 1, Style.Sight, 0);

        Vector2 On((double X, double Y) p) => view.ToPicture(p.X, p.Y);
        Box? Put(string text, Box to, float size, Style style, float most)
        {
            var room = measure(text) * size * _unit + new Vector2(10, 4) * _unit;
            var at = Beside(to, room, true, most);
            if (at is { } free) Names.Add(new(text, Take(free), size * _unit, style));
            return at;
        }
    }

    Box Take(Box b) { _taken.Add(b); return b; }
    bool Fits(Box b) => _free.Holds(b) && !_taken.Exists(t => t.Overlaps(b));

    /// <summary>The best free place for something of this size beside a box, up to so far from it. Null: there is none.</summary>
    Box? Beside(Box to, Vector2 size, bool below, float most) => Closest(to, size, below, most)?.At;

    (float Cost, Box At)? Closest(Box to, Vector2 size, bool below, float most, Box[]? others = null)
    {
        (float Cost, Box At)? best = null;
        var reach = Box.At(to.Middle, to.Size + 2 * size + new Vector2(2 * (most + 2) * _unit));
        var roads = _roads.Where(reach.Holds).ToArray();
        for (float gap = 2; gap <= most + 2 && (best == null || best.Value.Cost > gap * .25f); gap += 8)      // further away it can't cost less
            for (int i = -2; i <= 2; i++)
                for (int k = -2; k <= 2; k++)
                {
                    if (Math.Max(Math.Abs(i), Math.Abs(k)) < 2) continue;
                    var at = Box.At(to.Middle + new Vector2(i, k) / 2 * ((to.Size + size) / 2 + new Vector2(gap * _unit)), size);
                    if (!Fits(at)) continue;
                    float cost = gap * .25f + 3 * roads.Count(at.Holds) + (i == 0 ? k > 0 == below ? 0 : 1 : k == 0 ? 1.5f : 2);
                    if (others != null && Box.At(at.Middle, at.Size + new Vector2(24 * _unit)) is var near && others.Any(near.Overlaps)) cost += 10;
                    if (best == null || cost < best.Value.Cost) best = (cost, at);
                }
        return best;
    }
}
