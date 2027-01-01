using System.Globalization;
using System.Numerics;
using CityCelTest;
using CityGen;

namespace CityCli;

/// <summary>What a driver can notice. Kind: two of the same kind are the same thing to them, such as two houses of one model. At: a point of it that has to be in view. High: how far it stands out of the ground, or 0 for what lies on it.</summary>
/// <param name="Reach">From so many meters on it counts.</param>
/// <param name="Walls">Its own, which don't hide it.</param>
/// <param name="Single">The only one of its kind, named by its place: an ordered lot, a landmark, a crossing. Two car parks are two things; two houses of one model are one.</param>
sealed record Sight(string Kind, Vector3 At, float High, float Reach, Plot? Walls = null, bool Single = false);

/// <summary>Finds the longest stretches of a drive where nothing new comes into view. New is a landmark, an ordered lot, a crossing, water, what "stands" in land.txt, or a building of a model that wasn't seen for a minute.</summary>
sealed class Dull(IReadOnlyList<Sight> sights, IReadOnlyList<(Plot Walls, float Top)> walls, Func<Vector2, float> ground, Func<Vector2, string?> water)
{
    public const float Forgotten = 60, Least = 20;          // s after which it is new again; s from which on a stretch is told
    public const float Quiet = 15;                          // s in a town. With 8 a lane of 60 m is boring, though its end is in sight
    public const float Lens = .7f, Eye = 2.5f;              // half the picture's width at 1 m, as in the game; m over the road
    const float Water = 100;                                // m to water that counts
    /// <summary>Something counts from where it is a tenth as high as it is far away: a house from about 70 m, a castle of 50 m from 500 m.</summary>
    public const float Times = 10;
    /// <summary>The same for half its width, but only up to Aside: a grove 100 m away at the side is nothing new.</summary>
    public const float Aside = 100;
    public const float Crossing = 60;

    /// <summary>Of the sights, the landmarks of the towns and what "stands" on the land.</summary>
    public IReadOnlyList<Sight> Landmarks { get; private init; } = [];
    /// <summary>What the walls are, for people.</summary>
    public IReadOnlyDictionary<Plot, string> Names { get; private init; } = new Dictionary<Plot, string>();

    /// <summary>A place on the way. Clock: seconds of driving, without those that the car stood.</summary>
    public readonly record struct Place(float Clock, Vector2 At, float Height, float Heading);
    /// <summary>From one place of the way to another, by their numbers. Then: what comes into view at its end, or "" when the drive ends there.</summary>
    public readonly record struct Stretch(int From, int To, float Seconds, string Then);

    /// <summary>Something that came into view at a place of the way, by its number, and wasn't in view one place before. Ago: how many seconds before it was in view the last time, or null for never.</summary>
    /// <param name="What">The one of its kind that is in view there, or null for water.</param>
    public readonly record struct Came(int At, string Kind, float? Ago, Sight? What = null)
    {
        /// <summary>The rule: never seen on this way, or not for a minute. All that are new at one place count as one.</summary>
        public bool New => Ago is not { } ago || ago > Forgotten;
    }

    /// <summary>All that comes into view on a way, in its order.</summary>
    public List<Came> Comes(IReadOnlyList<Place> way)
    {
        var seen = new Dictionary<string, float>();
        var comes = new List<Came>();
        for (int i = 0; i < way.Count; i++)
            foreach (var (kind, what) in Seen(way[i]).DistinctBy(s => s.Kind).ToList())
            {
                bool before = seen.TryGetValue(kind, out float then);
                if (!before || i == 0 || then < way[i - 1].Clock) comes.Add(new(i, kind, before ? way[i].Clock - then : null, what));
                seen[kind] = way[i].Clock;
            }
        return comes;
    }

    /// <summary>All of them, the longest first.</summary>
    public List<Stretch> Find(IReadOnlyList<Place> way) => Find(way, Comes(way));

    List<Stretch> Find(IReadOnlyList<Place> way, List<Came> comes)
    {
        var news = comes.Where(c => c.New).GroupBy(c => c.At).ToDictionary(g => g.Key, g => g.First().Kind);
        var found = new List<Stretch>();
        int last = 0;
        for (int i = 0; i < way.Count; i++)
        {
            string fresh = news.GetValueOrDefault(i, "");
            if (fresh == "" && i < way.Count - 1) continue;
            if (i > 0) found.Add(new(last, i, way[i].Clock - way[last].Clock, fresh));
            last = i;
        }
        return found.OrderByDescending(s => s.Seconds).ToList();
    }

    /// <summary>
    /// The streets of a town, driven from end to end both ways as fast as their traffic: for each the seconds in stretches of Quiet or more, on the way that has more of them, and the longest of these.
    /// A crossing is new when it comes into view, if it is one of this street where the driver can turn: those of other streets are no choice on this drive. The worst street first. roads: only these.
    /// </summary>
    /// <returns>Why: for people, both ways, the worse one first: a line for each dull stretch with what began and ended it, and one for each thing ordered beside it that never counted. All: every thing by name.</returns>
    public List<(Road Road, float Seconds, float Longest, string From, string To, string[] Why, string[] All)> Streets(Plan hub, IReadOnlyList<Road>? roads = null)
    {
        const float each = .5f;                             // s
        var meets = new Crossings(hub);
        return (roads ?? hub.Roads).Where(r => r.Class != "railway").SelectMany(r => new[] { (Road: r, Side: 1), (Road: r, Side: -1) }).AsParallel().AsOrdered().Select(q =>
        {
            var (r, side) = q;
            // the crossings of this street, under its own name for them: where three streets meet, the city knows only two
            var turns = meets[r].Where(m => m.Plus || m.Minus).Select(m => (At: r.At(m.U, 0) is var (mx, my) ? new Vector2((float)(mx + hub.X), (float)(my + hub.Y)) : default, Name: $"the crossing of {hub.Name} {r.Name} and {m.Other.Name}")).ToList();
            var own = new Dull(sights.Select(s => !Crossed(s) ? s : turns.Find(t => Vector2.Distance(t.At, new(s.At.X, s.At.Y)) < Same) is { Name: { } name } ? s with { Kind = name } : null).OfType<Sight>().ToList(), walls, ground, water) { Names = Names, Landmarks = Landmarks };
            double step = r.Kmh / 3.6 * each;
            var at = Enumerable.Range(0, (int)((r.B - r.A) / step) + 1).Select(i => side > 0 ? r.A + i * step : r.B - i * step).ToList();
            var way = at.Select((u, i) =>
            {
                var ((x, y), (wx, wy)) = (r.At(u, 0), r.Way(u));
                // on the left, as cars drive
                double off = side * r.Half / 2;
                var p = new Vector2((float)(x + hub.X - wy * off), (float)(y + hub.Y + wx * off));
                return new Place(i * each, p, ground(p), MathF.Atan2((float)(wy * side), (float)(wx * side)));
            }).ToList();
            var comes = own.Comes(way);
            var dull = own.Find(way, comes).Where(s => s.Seconds >= Quiet).ToList();
            string Name(int i) => Text($"{at[i]:0}");
            var inOrder = dull.OrderBy(s => s.From).ToList();
            return (r, Seconds: dull.Sum(s => s.Seconds), Longest: dull.Count > 0 ? dull[0].Seconds : 0, From: dull.Count > 0 ? Name(dull[0].From) : "", To: dull.Count > 0 ? Name(dull[0].To) : "",
                Why: own.Why(hub, r, way, comes, inOrder, Name, false), All: own.Why(hub, r, way, comes, inOrder, Name, true));
        }).AsEnumerable().GroupBy(s => s.r).Select(g => g.OrderByDescending(s => s.Seconds).ToList()).Where(g => g[0].Seconds > 0)
            .Select(g => (g[0].r, g[0].Seconds, g[0].Longest, g[0].From, g[0].To, g.SelectMany(s => s.Why).ToArray(), g.SelectMany(s => s.All).ToArray())).OrderByDescending(s => s.Seconds).ToList();
    }

    const float Same = 3;                                   // m between what two roads call their crossing
    static bool Crossed(Sight s) => s.Kind.StartsWith("the crossing of ");

    /// <summary>The lot of a building as a "lot" line of the plan names it: its street, the one whose lots begin closest to it, the position along that and the side. "" for what stands at no street of the town.</summary>
    public static string Lot(Plan hub, Sight s)
    {
        const double far = 50;                              // m behind where the lots of a street begin
        var (best, text) = (far, "");
        foreach (var r in hub.Roads.Where(r => r.Class != "railway"))
            if (r.Locate(s.At.X - hub.X, s.At.Y - hub.Y, out double u, out double off) && Math.Abs(off) - r.Front < best) (best, text) = (Math.Abs(off) - r.Front, Text($"on {r.Name} at {u:0} {(off > 0 ? r.Sides.Plus : r.Sides.Minus)}"));
        return text;
    }

    const int Named = 6;                                    // of one list in Why
    const float Beside = 40;                                // m from the way: what is ordered there and never comes into view is told

    /// <summary>
    /// For people, the dull stretches of one drive along a street, in its order: what was new where each begins and ends, what came into view between and why it didn't count,
    /// and what is ordered beside it without ever counting. A model is named with its lot. at: the meters of a place along the street. all: every thing by name, and else one line for a stretch.
    /// </summary>
    string[] Why(Plan hub, Road road, IReadOnlyList<Place> way, List<Came> comes, List<Stretch> dull, Func<int, string> at, bool all)
    {
        if (dull.Count == 0) return [Text($"{road.Name} from {at(0)} to {at(way.Count - 1)}: something new at least every {Quiet:0} s")];
        string Told(Came c) => c.What is { Single: false } s && !Crossed(s) && Lot(hub, s) is { Length: > 0 } lot ? $"{c.Kind} {lot}" : c.Kind;
        static string Some(IEnumerable<string> all) => all.ToList() is var list && list.Count > Named ? $"{string.Join(", ", list.Take(Named))} and {list.Count - Named} more" : string.Join(", ", list);
        var lines = new List<string> { Text($"{road.Name} from {at(0)} to {at(way.Count - 1)} at {road.Kmh:0} km/h, as a road of the kind \"{road.Class}\", {way[^1].Clock:0} s:") };
        string New(int i)
        {
            var news = comes.Where(c => c.At == i && c.New).Select(Told).ToList();
            string when = Text($"  {way[i].Clock:0} s, at {at(i)}: ");
            if (news.Count == 0) return when + (i == 0 ? "nothing in view as the drive begins" : "the drive ends");
            return when + (news.Count == 1 ? $"new: {news[0]}" : $"{news.Count} new at the same moment, which count as one: {Some(news)}");
        }
        string First(int i) => comes.Where(c => c.At == i && c.New).Select(Told).ToList() is { Count: > 0 } news ? news[0] + (news.Count > 1 ? $" and {news.Count - 1} more at the same moment, which count as one" : "") : "";
        foreach (var s in dull)
        {
            var between = way.Skip(s.From).Take(s.To - s.From + 1).ToList();
            float Far(Sight sight) => between.Min(p => Vector2.Distance(p.At, new(sight.At.X, sight.At.Y)));
            var inView = comes.Select(c => c.Kind).ToHashSet();
            var never = sights.Where(c => c.Single && !inView.Contains(c.Kind) && Far(c) < Beside).Select(c => $"    never in view: {c.Kind}, {Unseen(c, way)}").ToList();
            if (!all)
            {
                int again = comes.Where(c => c.At > s.From && c.At <= s.To && !c.New).Select(c => c.Kind).Distinct().Count();
                lines.Add(Text($"  {s.Seconds:0} s, at {at(s.From)} to {at(s.To)}: after {(First(s.From) is { Length: > 0 } a ? a : "the start, with nothing in view")}, until {(First(s.To) is { Length: > 0 } b ? b : "the drive ends")}. Not new: {again} {(again == 1 ? "model" : "models")} seen in the {Forgotten:0} s before"));
                lines.AddRange(never);
                continue;
            }
            if (lines[^1] != New(s.From)) lines.Add(New(s.From));
            lines.Add(Text($"  {way[s.From].Clock:0} to {way[s.To].Clock:0} s, at {at(s.From)} to {at(s.To)}: nothing new for {s.Seconds:0} s"));
            var old = comes.Where(c => c.At > s.From && c.At <= s.To && !c.New).Select(Told).Distinct().ToList();
            if (old.Count > 0) lines.Add(Text($"    came into view, and is not new because the same was in view in the {Forgotten:0} s before: {Some(old)}"));
            lines.AddRange(never);
            lines.Add(New(s.To));
        }
        return [.. lines];
    }

    /// <summary>Why something is in view from no place of a way: the first of the reasons that holds at the place closest to it where the ones before don't.</summary>
    string Unseen(Sight s, IReadOnlyList<Place> way)
    {
        var flat = new Vector2(s.At.X, s.At.Y);
        var close = way.Where(p => Vector2.Distance(p.At, flat) < s.Reach).ToList();
        if (close.Count == 0) return Text($"{s.High:0.#} m high, so that it counts from {s.Reach:0} m on, and the drive comes no closer than {way.Min(p => Vector2.Distance(p.At, flat)):0} m");
        var ahead = close.Where(p => Ahead(flat - p.At, new(MathF.Cos(p.Heading), MathF.Sin(p.Heading)))).ToList();
        if (ahead.Count == 0) return Text($"{s.High:0.#} m high, so that it counts from {s.Reach:0} m on, and from there on it is beside or behind the car, outside the picture");
        var by = ahead.Select(p => Hides(new(p.At, p.Height + Eye), s.At + new Vector3(0, 0, s.High), s.Walls, Near(p.At))).Where(h => h != null).Select(h => h!.Value.Hill ? "a hill" : h.Value.Walls is { } w && Names.TryGetValue(w, out var name) ? name : "a building").Distinct().ToList();
        return $"hidden by {string.Join(", ", by.Take(Named))}";
    }

    public IEnumerable<string> InView(Place p) => Seen(p).Select(s => s.Kind);

    IEnumerable<(string Kind, Sight? What)> Seen(Place p)
    {
        var eye = new Vector3(p.At, p.Height + Eye);
        var ahead = new Vector2(MathF.Cos(p.Heading), MathF.Sin(p.Heading));
        var near = Near(p.At);
        foreach (var s in sights)
        {
            var to = new Vector2(s.At.X, s.At.Y) - p.At;
            if (to.LengthSquared() < s.Reach * s.Reach && Ahead(to, ahead) && Hides(eye, s.At + new Vector3(0, 0, s.High), s.Walls, near) == null) yield return (s.Kind, s);
        }
        var waters = new HashSet<string>();
        for (float far = 10; far <= Water; far += 10)
            for (int k = -3; k <= 3; k++)
            {
                var at = p.At + far * (ahead + new Vector2(-ahead.Y, ahead.X) * (Lens * .95f * k / 3));
                if (water(at) is { } name && !waters.Contains(name) && Hides(eye, new(at, ground(at) + .5f), null, near) == null) waters.Add(name);
            }
        foreach (var name in waters) yield return (name, null);
    }

    /// <summary>The buildings that can hide something from a place.</summary>
    public (Plot Walls, float Top)[] Near(Vector2 at) => walls.Where(w => Vector2.Distance(new((float)w.Walls.X, (float)w.Walls.Y), at) < 1000).ToArray();

    public static bool Ahead(Vector2 to, Vector2 ahead) => Vector2.Dot(to, ahead) is > 1 and var far && MathF.Abs(to.X * ahead.Y - to.Y * ahead.X) < Lens * far;

    /// <summary>What hides a point: one of the buildings near the eye or, without Walls, a hill. Null: nothing does. Trees hide nothing here. own: what the point belongs to.</summary>
    public (Plot? Walls, bool Hill)? Hides(Vector3 from, Vector3 top, Plot? own, (Plot Walls, float Top)[] near)
    {
        Vector2 a = new(from.X, from.Y), b = new(top.X, top.Y);
        float far = Vector2.Distance(a, b);
        foreach (var (plot, high) in near)
        {
            if (plot == own || !plot.Meets((a.X, a.Y), (b.X, b.Y))) continue;
            var (x, y) = plot.Closest(a.X, a.Y);
            float t = Vector2.Distance(a, new((float)x, (float)y)) / far;
            if (high > from.Z + (top.Z - from.Z) * t) return (plot, false);
        }
        for (float m = 5; m < far - 5; m += 5) if (ground(Vector2.Lerp(a, b, m / far)) > from.Z + (top.Z - from.Z) * m / far) return (null, true);
        return null;
    }

    /// <summary>Of a whole city. high: how high a model is.</summary>
    public static Dull Of(Region region, Func<Vector2, float> ground, Func<string, float> high)
    {
        var sights = new List<Sight>();
        var landmarks = new List<Sight>();
        var walls = new List<(Plot, float)>();
        var names = new Dictionary<Plot, string>();
        void Add(string kind, Piece p, Plot? own, bool town, double half = 0, bool single = false)
        {
            // in front of the middle of its front wall: a house in a row shows no more
            var (dx, dy) = Piece.Rotate(0, -.5, p.Turn);
            var at = new Vector2((float)(p.X + dx), (float)(p.Y + dy));
            sights.Add(new(kind, new(at, town ? ground(at) : (float)(p.Base ?? ground(at))), high(p.Name), Math.Max(high(p.Name) * Times, (float)Math.Min(half * Times, Aside)), own, single));
        }
        var stands = region.Stands.Select(s => FormattableString.Invariant($"{s.What} at {s.At.X:0},{s.At.Y:0}")).ToHashSet();
        for (int i = 0; i <= region.Hubs.Count; i++)
        {
            bool town = i < region.Hubs.Count;
            var layout = town ? region.Hubs[i] : region.Land;
            string hub = town ? region.Plan.Hubs[i].Name + " " : "";
            foreach (var s in layout.Sections)
            {
                var own = new Dictionary<Piece, Plot?>();
                foreach (var p in s.Pieces.Where(p => Catalog.IsBuilding(p.Name)))
                {
                    var plot = p.ToPlot(Catalog.Walls(p.Name));
                    if (plot.Straight) plot = new(new(plot.Box.X0 - p.X, plot.Box.Y0 - p.Y, plot.Box.X1 - p.X, plot.Box.Y1 - p.Y), p.X, p.Y, 1, 0);         // so that X, Y says where it is
                    own[p] = plot;
                    names[plot] = s.Order is { } by ? $"the {by.Type} of line {by.Line}" : FormattableString.Invariant($"the {Catalog.Kind(p.Name)} at {p.X - (town ? region.Plan.Hubs[i].X : 0):0},{p.Y - (town ? region.Plan.Hubs[i].Y : 0):0}{(town ? $" in {region.Plan.Hubs[i].Name}" : " of the land")}");
                    walls.Add((plot, ground(new((float)p.X, (float)p.Y)) + high(p.Name)));
                    Add(p.Name, p, plot, town);
                    if (s.Order is { } o) Add(FormattableString.Invariant($"the {o.Type} ordered on {hub}{o.Road.Name} at {o.At:0.#}"), p, plot, town, single: true);
                }
                if ((s.Landmark != null || !town && stands.Contains(s.Title)) && s.Pieces.MaxBy(p => high(p.Name)) is { } main)
                {
                    double half = Math.Max(s.Pieces.Max(p => p.X) - s.Pieces.Min(p => p.X), s.Pieces.Max(p => p.Y) - s.Pieces.Min(p => p.Y)) / 2;
                    Add(s.Landmark is { } l ? FormattableString.Invariant($"{hub}{l.Type} on {l.Road.Name} at {l.At:0.#}") : s.Title, main, own.GetValueOrDefault(main), town, half, true);
                    landmarks.Add(sights[^1]);
                }
            }
            if (!town) continue;
            var plan = region.Plan.Hubs[i];
            var meets = new Crossings(plan);
            var told = new List<Vector2>();
            foreach (var r in plan.Roads)
                foreach (var m in meets[r])
                {
                    var (x, y) = r.At(m.U, 0);
                    var at = new Vector2((float)(x + plan.X), (float)(y + plan.Y));
                    // where one road ends at the end of another there is only a corner
                    bool Ends(Road road, double u) => u - road.A < 2 || road.B - u < 2;
                    if (Ends(r, m.U) && Ends(m.Other, m.V) && meets[r].Count(o => Math.Abs(o.U - m.U) < 2) < 2 || told.Exists(t => Vector2.Distance(t, at) < 2)) continue;
                    told.Add(at);
                    sights.Add(new($"the crossing of {hub}{r.Name} and {m.Other.Name}", new(at, ground(at)), .5f, Crossing, Single: true));
                }
        }
        return new(sights, walls, ground, at => WaterAt(region, at)) { Landmarks = landmarks, Names = names };
    }

    static string? WaterAt(Region region, Vector2 at)
    {
        if (region.Hubs.Exists(h => h.Canals.Exists(c => c.Area.Contains(at.X, at.Y)))) return "a canal";
        if (region.Plan.Seas.Exists(s => s.Contains(at.X, at.Y))) return "the sea";
        if (region.Plan.Land?.Land is not { } land) return null;
        if (land.StreamAt(at.X, at.Y) is >= 0 and var stream && land.StreamBy(at.X, at.Y, 0) >= 0) return $"the river {land.Streams[stream].Name}";
        if (land.Lakes.Find(l => Inside(l.Edge, at)) is { } lake) return $"the lake {lake.Name}";
        return land.Shore(at.X, at.Y) < 0 ? "the sea" : null;
    }

    static bool Inside(CityGen.Spot[] ring, Vector2 p)
    {
        bool inside = false;
        for (int i = 0, k = ring.Length - 1; i < ring.Length; k = i++)
            if (ring[i].Y > p.Y != ring[k].Y > p.Y && p.X < (ring[k].X - ring[i].X) * (p.Y - ring[i].Y) / (ring[k].Y - ring[i].Y) + ring[i].X) inside = !inside;
        return inside;
    }

    /// <summary>For people: the worst of the stretches that end after a step of a drive.</summary>
    public string Report(IReadOnlyList<SessionStep> steps, int from, Region region, Func<int, string> clock)
    {
        const int most = 5;
        var (longest, dull) = Long(steps, from, region, clock);
        if (longest == 0) return "";
        if (dull.Count == 0) return Text($"something new came into view at least every {MathF.Ceiling(longest):0} s\n");
        return Text($"nothing new came into view for {Least:0} s or more, {(dull.Count == 1 ? "once" : $"{dull.Count} times")}{(dull.Count > most ? $", the longest {most}" : "")}:\n")
            + string.Concat(dull.Take(most).Select(d => $"  {d.Text}\n"));
    }

    static string Text(FormattableString s) => s.ToString(CultureInfo.InvariantCulture);

    /// <summary>The stretches of Least or more that end after a step of a drive, the longest first, with the place where each begins, as "shot" takes it. Longest: also of those that are shorter.</summary>
    public (float Longest, List<(float Seconds, string Place, string Text)> Stretches) Long(IReadOnlyList<SessionStep> steps, int from, Region region, Func<int, string> clock)
    {
        int every = (int)MathF.Round(.5f / (float)CarPhysics.Car.Step);
        var way = new List<(Place Place, SessionStep Step)>();
        float driven = 0;
        for (int i = 0; i < steps.Count; i++)
        {
            var s = steps[i];
            if (s.Motion.Velocity.Length() > .3f) driven += (float)CarPhysics.Car.Step;
            if (i % every == 0 || i == steps.Count - 1) way.Add((new(driven, s.InWorld, s.Height, s.Heading), s));
        }
        var all = Find(way.ConvertAll(w => w.Place)).Where(s => way[s.To].Step.Number > from).ToList();
        if (all.Count == 0) return (0, []);
        string Where(int i) => CityCli.Spot.Name(region, way[i].Step.InWorld, way[i].Step.Heading);
        return (all[0].Seconds, all.Where(s => s.Seconds >= Least).Select(s => (s.Seconds, Where(s.From),
            Text($"{s.Seconds:0} s, {clock(way[s.From].Step.Number)} to {clock(way[s.To].Step.Number)}: from {Where(s.From)} to {Where(s.To)}, then {(s.Then == "" ? "the drive ended" : s.Then)}"))).ToList());
    }
}
