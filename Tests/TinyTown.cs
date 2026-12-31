using System.Numerics;
using CarPhysics;
using CityCelTest;
using CityGen;
using Traffic;

/// <summary>
/// The town of tiny_town.txt, for every test about a rule of traffic. It never changes with city.txt, and minutes of its traffic take a tenth of a second.
/// Cars can be put where they meet, so that a test needn't wait until they happen to.
/// </summary>
static class TinyTown
{
    public static readonly string Text = Recording.Read("tiny_town.txt");
    public static readonly Region Region = RegionBuilder.Build(RegionPlan.Parse(Text));
    public static readonly World Ground = new(Region);
    public static readonly string[] Names = ["kei", "sports", "van", "offroad", "storm", "super", "oldhatch"];
    public static readonly Handling Rules = Handling.Parse(Recording.Read("handling.txt"));
    public static CarValues Read(string car) => CarValues.Parse(Recording.Read("cars", car + ".txt"));

    /// <summary>As the game has them, but parked cars leave again soon, and there are as many as a test asks for.</summary>
    public static TrafficSettings Settings(int cars, int seed)
    {
        var s = TrafficSettings.Parse(Recording.Read("traffic.txt"));
        (s.Cars, s.Seed, s.StayLeast, s.StayMost, s.TownEach, s.FreewayEach, s.RoadEach) = (cars, seed, 3, 15, 0, 0, 0);
        return s;
    }

    /// <summary>Full of traffic, or with only the cars that are put there.</summary>
    public static TrafficRun Run(int cars, int seed = 1, IEnumerable<Placed>? things = null) => new(Region, Ground, Settings(cars, seed), 65, 50, things);

    /// <summary>Things that lie far away until they are put somewhere.</summary>
    public static IEnumerable<Placed> Far(params string[] kinds) => kinds.Select((k, i) => new Placed(k, new(3000, 20 * i), 0, 0));

    /// <summary>The lane of a road that runs closest to a place, the way that is given in degrees: 0 is east, 90 north.</summary>
    public static (Link Lane, float S) Lane(this TrafficRun run, string road, double x, double y, float degrees)
    {
        var way = Way(degrees);
        var nets = Enumerable.Range(0, run.Cars.Map.Hubs).Select(run.Cars.Map.Hub).Append(run.Cars.Map.Freeway(0));
        var lane = nets.SelectMany(n => n.Links).Where(l => l.Kind == LinkKind.Lane && l.Road == road && Vector2.Dot(l.Way(l.Length / 2), way) > .9f).MinBy(l => l.Closest(x, y).Far)!;
        return (lane, lane.Closest(x, y).S);
    }

    /// <summary>Puts a car there, that goes on along the lanes, and at the first crossing to this side, where it can: 1 left, 0 straight on, -1 right.</summary>
    public static TrafficCar Put(this TrafficRun run, int car, string road, double x, double y, float degrees, int side = 0, float speed = 0)
    {
        var (lane, s) = run.Lane(road, x, y, degrees);
        var way = new List<Link> { lane };
        while (way[^1].Kind == LinkKind.Lane && way[^1].Leaves == null)
            way.Add(way[^1].Next.FirstOrDefault(l => l.Kind == LinkKind.Lane) ?? way[^1].Next.FirstOrDefault(l => l.Kind == LinkKind.Turn && l.Side == side) ?? way[^1].Next.First(l => l.Kind == LinkKind.Turn));
        if (way[^1].Next.Count > 0) way.Add(way[^1].Next[0]);
        run.Cars.Put(run.Cars.All[car], s, speed, way.ToArray());
        return run.Cars.All[car];
    }

    /// <summary>Hits a car once, from the side that is given in degrees from its front, as another car with this speed in m/s would.</summary>
    public static void Shove(this TrafficRun run, TrafficCar c, float degrees, float speed)
    {
        var origin = Car.Near(new((float)c.X, (float)c.Y));
        float to = c.Heading + degrees * MathF.PI / 180 + MathF.PI;
        Vector2 way = new(MathF.Cos(to), MathF.Sin(to)), at = new((float)(c.X - origin.X), (float)(c.Y - origin.Y));
        var hitter = new Hitter { Solid = Things.Kinds["car"].Solid, At = new(at - way * (2 + 1.6f * MathF.Abs(MathF.Cos(degrees * MathF.PI / 180))), c.Height + .5f), Turn = Quaternion.CreateFromAxisAngle(Vector3.UnitZ, to), Mass = 700, Inertia = 1.2f, Velocity = new(way * speed, 0) };
        var near = Ground.From(origin);
        for (int i = 0; i < 120 && !run.Things.Step((float)Car.Step, near, origin, ref hitter); i++) hitter.At += hitter.Velocity * (float)Car.Step;
    }

    /// <summary>Four cars in the middle of four roads, each of which is hit in one of 16 ways. each: before every step.</summary>
    public static TrafficRun Shoved(int how, double seconds, Action<TrafficRun>? each = null)
    {
        var run = Run(4, 1 + how);
        run.Put(0, "Omote", 32, 1.6, 0, 0, 5);
        run.Put(1, "Naka", 64.2, 30, 90, 0, 5);
        run.Put(2, "Yoko", 100, 59, 180, 0, 5);
        run.Put(3, "Migi", 131, 42, -90, 0, 5);
        run.Run(.5);
        for (int i = 0; i < 4; i++) run.Shove(run.Cars.All[i], (how % 8 + i * 2) * 45 + 10, how < 8 ? 6 : 11);
        run.Run(seconds, _ => each?.Invoke(run));
        return run;
    }

    public static Vector2 Way(float degrees) => new(MathF.Cos(degrees * MathF.PI / 180), MathF.Sin(degrees * MathF.PI / 180));

    public static (double X, double Y, float Z, float Heading) At((Link Lane, float S) on, float turn = 0) =>
        on.Lane.At(on.S) is var p && on.Lane.Way(on.S) is var w ? (on.Lane.X + p.X, on.Lane.Y + p.Y, p.Z, MathF.Atan2(w.Y, w.X) + turn) : default;

    /// <summary>Puts a thing there.</summary>
    public static void Lay(this TrafficRun run, int thing, (double X, double Y, float Z, float Heading) at) => Lay(run.Things, thing, at);
    public static void Lay(Movables things, int thing, (double X, double Y, float Z, float Heading) at)
    {
        var o = Car.Near(new((float)at.X, (float)at.Y));
        things.Drive(thing, o, new((float)(at.X - o.X), (float)(at.Y - o.Y), at.Z), Quaternion.CreateFromAxisAngle(Vector3.UnitZ, at.Heading), default);
    }
}
