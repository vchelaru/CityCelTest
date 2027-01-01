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

    /// <summary>The land under the buildings of a landmark. Null: it has none.</summary>
    static Rect? Stands(Layout town, LandmarkPlan mark)
    {
        var on = town.Sections.Where(s => s.Landmark == mark).SelectMany(s => s.Pieces).Where(p => Catalog.IsBuilding(p.Name)).Select(p => p.ToWorld(Catalog.Footprint(p.Name))).ToArray();
        return on.Length == 0 ? null : on.Aggregate(Both);
    }

    static Rect Both(Rect a, Rect b) => new(Math.Min(a.X0, b.X0), Math.Min(a.Y0, b.Y0), Math.Max(a.X1, b.X1), Math.Max(a.Y1, b.Y1));

    /// <summary>A town with its landmarks, which may stand outside of its streets.</summary>
    public static Rect Around(Layout town, Plan plan) => plan.Landmarks.Select(m => Stands(town, m)).OfType<Rect>().Aggregate(town.Bounds, Both);

    public static IEnumerable<Sight> In(Region region)
    {
        for (int i = 0; i < region.Plan.Hubs.Count; i++)
        {
            var hub = region.Plan.Hubs[i];
            foreach (var m in hub.Landmarks.OrderBy(m => m.Road.At(m.At, 0).X))
            {
                var (x, y) = m.Road.At(m.At, 0);
                (x, y) = Stands(region.Hubs[i], m) is { } on ? ((on.X0 + on.X1) / 2, (on.Y0 + on.Y1) / 2) : (x + hub.X, y + hub.Y);
                yield return new(m.Type, x, y, "", i);
            }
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
    public enum Style { Town, Goal, Sight, Street }
    /// <summary>Angle: how far it is turned, only for a street.</summary>
    public readonly record struct Name(string Text, Box At, float Size, Style Style, float Angle = 0);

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

    /// <summary>What the map opens with. In a town: all of it. Elsewhere: the car in the middle, and as much as it takes to see the closest town.</summary>
    public static MapView Opening(IReadOnlyList<Rect> towns, MapView whole, Vector2 car, int width, int height)
    {
        var (free, unit) = (Free(width, height), Unit(width, height));
        var middle = free.Middle;
        double x = car.X, y = car.Y, scale = 1.2 * unit;
        if (towns.Where(t => t.Grow(30).Contains(car.X, car.Y)).OrderBy(t => t.X1 - t.X0).Cast<Rect?>().FirstOrDefault() is { } town)
        {
            (x, y) = ((town.X0 + town.X1) / 2, (town.Y0 + town.Y1) / 2);
            scale = Math.Min(MapView.Fit(town.Grow(35), (int)free.X1, (int)free.Y1).Scale, 4 * unit);
        }
        else if (towns.Count > 0)
        {
            var (tx, ty) = towns.Select(t => (X: (t.X0 + t.X1) / 2 - x, Y: (t.Y0 + t.Y1) / 2 - y)).MinBy(t => t.X * t.X + t.Y * t.Y);
            scale = Math.Min(scale, Math.Min((middle.X - 90 * unit) / Math.Abs(tx), (middle.Y - 70 * unit) / Math.Abs(ty)));
        }
        return new MapView(x - middle.X / scale, y + middle.Y / scale, scale).Within(whole, width, height);
    }

    readonly List<Box> _taken = new();
    readonly List<Vector2> _roads = new();
    readonly Box _free;
    readonly float _unit;

    /// <summary>measure: how large a text is at size 1. places: what the player can drive into. streets: what gets a name as soon as it is wide enough, beside the car.</summary>
    public MapLabels(IReadOnlyList<Region> regions, MapView view, int width, int height, Func<string, Vector2> measure, (Vector2 Place, string Name)? goal = null, IReadOnlyList<Sight>? places = null, IReadOnlyList<MapStreet>? streets = null, Vector2? car = null)
    {
        (_free, _unit) = (Free(width, height), Unit(width, height));
        double step = 4 * _unit / view.Scale;
        var seen = view.Seen(width, height);
        foreach (var f in regions.SelectMany(r => r.Freeways))
            for (double s = 0; s < f.Line.Length; s += step)
            {
                var (x, y) = f.Line.At(s);
                if (seen.Contains(x, y)) _roads.Add(On((x, y)));
                else s += Math.Max(Math.Max(Math.Max(seen.X0 - x, x - seen.X1), Math.Max(seen.Y0 - y, y - seen.Y1)) - step, 0);      // it can't be back in view sooner
            }

        var towns = new List<(string Name, Box At, Sight[] Sights)>();
        var alone = new List<Sight>();
        foreach (var region in regions)
        {
            // what the player can drive into has a sign of its own, and its building needs no other
            var sights = MapSights.In(region).Where(s => s.Town < 0 || places?.Any(p => Math.Abs(p.X - s.X) + Math.Abs(p.Y - s.Y) < 35) != true).ToArray();
            for (int i = 0; i < region.Hubs.Count; i++)
            {
                var b = region.Hubs[i].Bounds;
                var (a, c) = (On((b.X0, b.Y1)), On((b.X1, b.Y0)));
                var box = new Box(a.X, a.Y, c.X, c.Y);
                if (!_free.Overlaps(box)) continue;
                // from close by its landmarks stand where they are, and its name has to lie on it
                var own = sights.Where(s => s.Town == i).ToArray();
                if (Near(box))
                {
                    alone.AddRange(own);
                    var all = MapSights.Around(region.Hubs[i], region.Plan.Hubs[i]);
                    var (p, q) = (On((all.X0, all.Y1)), On((all.X1, all.Y0)));
                    box = new(p.X, p.Y, q.X, q.Y);
                }
                towns.Add((region.Plan.Hubs[i].Name, box, Near(box) ? [] : MapSigns.FromAfar(own).ToArray()));
            }
            alone.AddRange(sights.Where(s => s.Town < 0));
        }
        alone.RemoveAll(s => !_free.Holds(On((s.X, s.Y))));
        foreach (var t in towns) if (!Near(t.At)) _taken.Add(t.At);
        if (goal is { } g) _taken.Add(Box.At(On((g.Place.X, g.Place.Y)), new(32 * _unit)));
        foreach (var s in places ?? [])
        {
            var at = On((s.X, s.Y));
            if (!_free.Holds(at)) continue;
            var there = Box.At(at, new(32 * _unit));
            if ((Fits(there) ? there : Beside(Box.At(at, new(6 * _unit)), there.Size, false, 60)) is { } free) Signs.Add((s, Take(free)));
        }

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
        var plates = towns.Select(t => Near(t.At) ? Over(t.Name, t.At) : Put(t.Name, t.At, 1.3f, Style.Town, 60)).ToArray();
        if (goal is { } to && _free.Holds(On((to.Place.X, to.Place.Y)))) Put(to.Name, Box.At(On((to.Place.X, to.Place.Y)), new(32 * _unit)), 1.1f, Style.Goal, 60);
        foreach (var (t, plate) in towns.Zip(plates))
        {
            if (t.Sights.Length == 0) continue;
            var others = towns.Zip(plates).Where(o => o.First != t).SelectMany(o => new[] { o.First.At, o.Second ?? o.First.At }).ToArray();
            Group(t.Sights, t.At, plate ?? t.At, others);
        }
        foreach (var (at, name) in named) Put(name, at, 1, Style.Sight, 0);
        if (car is { } driver) _taken.Add(Box.At(On((driver.X, driver.Y)), new(30 * _unit)));
        foreach (var s in streets ?? []) if (s.Half * 2 * view.Scale > 5.5f * _unit) Along(s);

        // the signs of a town together, in one row or several: a large town has more than fit into one
        void Group(Sight[] signs, Box town, Box plate, Box[] others)
        {
            // close to the town or to its name, so that nobody takes it for one of the next town
            if ((Shaped(10, town, plate) ?? Shaped(90, town)) is not var (at, across)) return;
            Take(at);
            for (int i = 0; i < signs.Length; i++)
            {
                int x = i % across, y = i / across;
                Signs.Add((signs[i], new(at.X0 + x * sign.X, at.Y0 + y * sign.Y, at.X0 + (x + 1) * sign.X, at.Y0 + (y + 1) * sign.Y)));
            }

            (Box At, int Across)? Shaped(float most, params Box[] beside)
            {
                (float Cost, Box At, int Across)? best = null;
                for (int rows = 1, last = 0; rows <= signs.Length; rows++)
                {
                    int across = (signs.Length + rows - 1) / rows;
                    if (across == last) continue;                                // only an empty row more
                    last = across;
                    float far = Math.Max(Math.Max(across, rows) - 4, 0);         // the end of a long row is far from its town
                    foreach (var b in beside)
                        if (Closest(b, sign * new Vector2(across, rows), false, most, others) is var (cost, free) && (best == null || cost + far < best.Value.Cost)) best = (cost + far, free, across);
                }
                return best is { } found ? (found.At, found.Across) : null;
            }
        }
        bool Near(Box town) => Math.Max(town.Size.X, town.Size.Y) > 240 * _unit;
        // at the upper edge of what is in view of the town
        Box? Over(string text, Box town)
        {
            var room = measure(text) * 1.3f * _unit + new Vector2(10, 4) * _unit;
            float x0 = Math.Max(town.X0, _free.X0), x1 = Math.Min(town.X1, _free.X1), y = Math.Max(town.Y0 - room.Y - 4 * _unit, _free.Y0 + 8 * _unit);
            for (int i = 0; i < 5; i++, y += room.Y)
                foreach (float part in new[] { .5f, .3f, .7f })
                    if (Box.At(new(x0 + (x1 - x0) * part, y + room.Y / 2), room) is var at && Fits(at)) { Names.Add(new(text, Take(at), 1.3f * _unit, Style.Town)); return at; }
            return null;
        }
        // on its road, as close to the middle of what is in view as there is room
        void Along(MapStreet street)
        {
            float size = .85f * _unit;
            var text = measure(street.Name) * size;
            int first = -1, last = -1;
            for (int i = 0; i < street.Points.Length; i++)
                if (_free.Holds(On((street.Points[i].X, street.Points[i].Y)))) { if (first < 0) first = i; last = i; }
            if (first < 0 || (last - first) * MapStreet.Apart * view.Scale < text.X + 12 * _unit) return;
            int middle = (first + last) / 2, half = Math.Max((int)(text.X / 2 / view.Scale / MapStreet.Apart), 1);
            for (int k = 0; k <= last - first; k++)
            {
                int i = middle + (k % 2 == 0 ? k / 2 : -(k + 1) / 2);
                if (i - half < first || i + half > last) continue;
                var (a, b) = (On((street.Points[i - half].X, street.Points[i - half].Y)), On((street.Points[i + half].X, street.Points[i + half].Y)));
                var at = On((street.Points[i].X, street.Points[i].Y));
                if (Vector2.Distance((a + b) / 2, at) > 5 * _unit) continue;                     // a bend
                var way = Vector2.Normalize(b - a);
                if (way.X < -.01f || Math.Abs(way.X) <= .01f && way.Y > 0) way = -way;           // to read from the left, or upward
                var box = Box.At(at, new Vector2(Math.Abs(way.X) * text.X + Math.Abs(way.Y) * text.Y, Math.Abs(way.Y) * text.X + Math.Abs(way.X) * text.Y));
                if (!Fits(box)) continue;
                Names.Add(new(street.Name, Take(box), size, Style.Street, MathF.Atan2(way.Y, way.X)));
                return;
            }
        }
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
