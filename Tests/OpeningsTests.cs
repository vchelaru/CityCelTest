using System.Numerics;
using CarPhysics;
using CityCelTest;
using CityGen;
using Traffic;
using Xunit;
using Xunit.Abstractions;

/// <summary>The openings in the barrier of the freeways, where a car can turn around or cross.</summary>
public class OpeningsTests(ITestOutputHelper output)
{
    static readonly Region Real = RegionTests.Region, Level = RegionTests.Fixed;
    static readonly World Ground = new(Real);
    static IEnumerable<Freeway> Divided => Real.Freeways.Where(f => !f.Narrow);
    public static TheoryData<string> Cars => new("kei", "sports", "offroad", "van", "storm", "super", "oldhatch");

    static double Middle((double From, double To) o) => (o.From + o.To) / 2;

    [Fact]
    public void Every_freeway_has_openings_no_farther_apart_than_its_bends_slopes_and_tunnels_ask_for()
    {
        Assert.Equal(["Wangan", "Aozora", "Yunagi", "Wangan_kita"], Divided.Select(f => f.Plan.Name));
        Assert.All(Real.Freeways.Where(f => f.Narrow), f => Assert.Empty(f.Openings));
        foreach (var f in Divided.Concat(Level.Freeways))
        {
            string all = $"{f.Plan.Name}: {string.Join(' ', f.Openings.Select(o => Middle(o).ToString("0")))} of {f.Line.Length:0}";
            output.WriteLine(all);
            Assert.True(f.Openings.Count > 0, all);
            Assert.All(f.Openings, o => Assert.True(Openings.Fits(f, Middle(o)) && Math.Abs(o.To - o.From - Openings.Length) < .01, all));
            var at = f.Openings.Select(Middle).Prepend(0).Append(f.Line.Length).ToArray();
            for (int i = 1; i < at.Length; i++)
            {
                if (i > 1 && i < at.Length - 1) Assert.True(at[i] - at[i - 1] >= Openings.Least - .01, all);
                if (at[i] - at[i - 1] <= Openings.Most + .01) continue;
                var (from, to) = Room(at, i);
                for (double s = from; s <= to; s += 5) Assert.False(Openings.Fits(f, s), $"{all}: one could be at {s:0}");
            }
        }
        // the user asked for them on the big bridge
        var wangan = Divided.First();
        Assert.Contains(wangan.Openings, o => wangan.Over!.Kind(Middle(o)) == "bridge" && Math.Abs(wangan.Over.At(Middle(o)).Slope) < .01);
    }

    /// <summary>Where one more could stand before the place i: as far from the openings on both sides as they have to be. The two ends of the freeway are no openings and ask for no distance.</summary>
    static (double From, double To) Room(double[] at, int i) => (at[i - 1] + (i > 1 ? Openings.Least : 0), at[i] - (i < at.Length - 1 ? Openings.Least : 0));

    /// <summary>A freeway that climbs for its first kilometers has its first opening far from its beginning. One more next to that opening would be too close to it.</summary>
    [Fact]
    public void Room_for_one_more_keeps_its_distance_from_the_openings_and_not_from_the_ends()
    {
        double[] late = [0, 3610, 4255, 5004], one = [0, 2000, 5000];
        Assert.Equal((0, 3110), Room(late, 1));
        Assert.Equal((4110, 3755), Room(late, 2));
        Assert.Equal((4755, 5004), Room(late, 3));
        Assert.Equal((0, 1500), Room(one, 1));
        Assert.Equal((2500, 5000), Room(one, 2));
        Assert.Equal((0, 5000), Room([0, 5000], 1));
    }

    [Fact]
    public void None_is_in_a_tunnel_or_at_its_mouth()
    {
        foreach (var f in Divided)
            foreach (var o in f.Openings)
                for (double s = o.From - 130; s <= o.To + 130; s += 2) Assert.NotEqual("tunnel", f.Over!.Kind(s));
    }

    [Fact]
    public void Nothing_stands_in_one_and_both_lamps_beside_it_are_there()
    {
        foreach (var region in new[] { Real, Level })
            foreach (var f in region.Freeways)
            {
                var on = region.Land.Pieces.Where(p => Catalog.Kind(p.Name) is "lamp" or "gantry").Select(p => (Piece: p, On: p.Solids().Select(s => s.Around).Select(r => ((r.X0 + r.X1) / 2, (r.Y0 + r.Y1) / 2)).DefaultIfEmpty((p.X, p.Y)).First()))
                    .Where(p => f.Line.Locate(p.On.Item1, p.On.Item2, out _, out double off) && Math.Abs(off) < .3).Select(p => (p.Piece, S: f.Line.Locate(p.On.Item1, p.On.Item2, out double s, out _) ? s : 0)).ToArray();
                foreach (var (from, to) in f.Openings)
                {
                    Assert.All(on, p => Assert.False(p.S > from - .5 && p.S < to + .5, $"{p.Piece.Name} stands in the opening of {f.Plan.Name} at {from:0}"));
                    var lamps = on.Where(p => p.Piece.Name == "lamp").Select(p => p.S).ToArray();
                    Assert.InRange(lamps.Where(s => s > to).Min() - lamps.Where(s => s < from).Max(), 39, 43);
                }
            }
    }

    /// <summary>A car on the freeway: where it is along it and to the left of it.</summary>
    static (double S, double Off) On(Freeway f, Car car) => f.Line.Locate(car.Latest.InWorld.X, car.Latest.InWorld.Y, out double s, out double off) ? (s, off) : (double.NaN, double.NaN);

    static Car Place(string name, IWorld world, Freeway f, double s, double off, int way)
    {
        var car = new Car(TinyTown.Read(name), world, TinyTown.Rules);
        var (x, y) = f.Line.At(s, off);
        car.Place(new((float)x, (float)y), (float)(f.Line.Degrees(s) * Math.PI / 180) + (way > 0 ? 0 : MathF.PI), (float)f.Z(s));
        return car;
    }

    /// <summary>The world, which notes when it stops the car.</summary>
    sealed class Touched : IWorld
    {
        public string? Trouble;
        public Vector2 PushOut(Vector2 c, float r) => Note(Ground.PushOut(c, r), c);
        public Vector2 PushOut(Vector2 c, float r, float height) => Note(Ground.PushOut(c, r, height), c);
        public (float Height, Surface Surface) GroundAt(Vector2 p) => Ground.GroundAt(p);
        public GroundPoint GroundAt(Vector2 p, float below) => Ground.GroundAt(p, below);
        Vector2 Note(Vector2 push, Vector2 c)
        {
            if (push != Vector2.Zero) Trouble ??= $"hits something at {c.X:0},{c.Y:0}";
            return push;
        }
    }

    /// <summary>From the inner lane into the lanes of the other direction at a walking pace, without touching anything. The road is wide enough for all but the van, which has to back up once.</summary>
    [Theory, MemberData(nameof(Cars))]
    public void A_car_turns_around_through_each_of_them(string name)
    {
        double most = 0, wide = 0;
        foreach (var f in Divided)
            foreach (var o in f.Openings)
                foreach (int way in new[] { 1, -1 })
                {
                    var watched = new Touched();
                    double start = way > 0 ? o.From + 2 : o.To - 2, low = start, high = start;
                    var car = Place(name, watched, f, start, way * f.Lane(0, start), way);
                    float goal = car.Latest.Heading + MathF.PI, left = 1;
                    float t = 0, back = 0;                                  // s that it still backs up
                    int times = 0;
                    for (; t < 20 && MathF.Abs(left) > .1f; t += (float)Car.Step)
                    {
                        left = MathF.IEEERemainder(goal - car.Latest.Heading, MathF.Tau);
                        if (back > 0) { back -= (float)Car.Step; car.Advance(new(-.6f, 1), Car.Step); }
                        else car.Advance(new(car.Latest.Speed < 2.8f ? .5f : 0, -1), Car.Step);
                        var (s, off) = On(f, car);
                        wide = Math.Max(wide, -off * way);
                        if (name == "van" && times == 0 && -off * way > 6.5) (times, back) = (1, 1.8f);
                        if (Math.Abs(off) < 1.2 + TinyTown.Read(name).Length / 2) (low, high) = (Math.Min(low, s), Math.Max(high, s));
                    }
                    string where = $"{name} on {f.Plan.Name} at {Middle(o):0}";
                    Assert.True(watched.Trouble == null, $"{where}: {watched.Trouble}");
                    Assert.True(t < 19 && On(f, car).Off * way < -1.2, $"{where}: it didn't turn around");
                    most = Math.Max(most, high - low);
                }
        output.WriteLine($"{name}: {most:0.0} m along the barrier, its middle {wide:0.0} m from it");
    }

    /// <summary>From one inner lane to the other one, as a car that chases somebody would.</summary>
    [Theory, MemberData(nameof(Cars))]
    public void A_car_slips_through_at_60(string name)
    {
        var f = Divided.First();
        var o = f.Openings[^1];
        var watched = new Touched();
        var car = Place(name, watched, f, o.From - 130, f.Lane(0, o.From), 1);
        while (On(f, car) is var at && at.S < o.To + 20)
        {
            double Want(double s) { double t = Math.Clamp((s - o.From + 12) / (o.To - o.From + 24), 0, 1); return f.Lane(0, s) * (1 - 2 * t * t * (3 - 2 * t)); }
            double far = at.S + 5 + car.Latest.Speed * .35;
            var (x, y) = f.Line.At(far, Want(far));
            var to = new Vector2((float)x, (float)y) - car.Latest.InWorld;
            float turn = MathF.IEEERemainder(MathF.Atan2(to.Y, to.X) - car.Latest.Heading, MathF.Tau);
            car.Advance(new(car.Latest.Speed < 60 / 3.6f ? 1 : 0, Math.Clamp(turn * 3, -1, 1)), Car.Step);
            Assert.True(watched.Trouble == null, $"{name}: {watched.Trouble}, {at.S - o.From:0.0} m behind its beginning");
        }
        Assert.True(car.Latest.Speed > 55 / 3.6f && On(f, car).Off < -1.5);
    }

    /// <summary>Head-on, and a little to each side: it stops or glances off, and never ends up in the barrier or on it.</summary>
    [Theory, MemberData(nameof(Cars))]
    public void A_car_that_hits_an_end_crashes(string name)
    {
        var f = Divided.First();
        var o = f.Openings[^1];
        foreach (double off in new[] { 0, .3, -.6 })
        {
            // as fast as it gets in the length of the opening
            var car = Place(name, Ground, f, o.From + 2, off, 1);
            while (On(f, car).S < o.To - 3) car.Advance(new(1, 0), Car.Step);
            float half = TinyTown.Read(name).Width / 2, least = car.Latest.Speed, high = 0;
            for (float t = 0; t < 2; t += (float)Car.Step)
            {
                car.Advance(default, Car.Step);
                least = Math.Min(least, car.Latest.Speed);
                var (s, aside) = On(f, car);
                high = Math.Max(high, car.Latest.Height - (float)f.Z(s));
                Assert.False(s > o.To + 1 && Math.Abs(aside) < half + .1, $"{name} got into the barrier");
            }
            output.WriteLine($"{name} {off}: {least * 3.6f:0} km/h, {high:0.00} m up");
            Assert.True(off != 0 || least < 2, $"{name} went on at {least * 3.6:0} km/h");
            Assert.True(high < .5f, $"{name} flew {high:0.0} m up");
        }
    }

    /// <summary>Who stands across an opening, or drives through it, is somebody in the way like anywhere else.</summary>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void The_traffic_brakes_for_a_player_in_an_opening_and_then_goes_on(bool crosses)
    {
        var f = Level.Freeways[0];
        double at = Middle(f.Openings[0]);
        var set = TinyTown.Settings(40, 1);
        var (mx, my) = f.Line.At(at);
        var run = new TrafficRun(Level, RegionTests.FixedWorld, set, mx, my);
        // a car in each lane, which gets there while the player is on its side
        var forward = run.Cars.Map.Freeway(0).Links.Where(l => l.Kind == LinkKind.Lane).ToArray();
        int count = 0;
        foreach (int way in new[] { 1, -1 })
            for (int lane = 0; lane < 2; lane++)
            {
                double s = at - way * ((crosses && way < 0 ? 250 : 100) + 8 * lane);
                var (x, y) = f.Line.At(s, way * f.Lane(lane, s));
                var on = forward.MinBy(l => l.Closest(x, y).Far)!;
                var ways = new List<Link> { on };
                while (ways[^1].Leaves == null) ways.Add(ways[^1].Next.First(l => l.Kind == LinkKind.Lane));
                run.Cars.Put(run.Cars.All[count++], on.Closest(x, y).S, 18, ways.ToArray());
            }
        const double until = 30;
        float across = (float)((f.Line.Degrees(at) + 90) * Math.PI / 180);
        run.Player = t =>
        {
            // it stands in both inner lanes, or creeps from one side of the road to the other and back
            double off = crosses ? 6 * Math.Cos(t / until * 2 * Math.PI) : 0;
            var (x, y) = f.Line.At(at, off);
            return new(x, y, t < until ? 0 : 500, across, 6.5f, 1.7f, default);
        };
        var stood = new HashSet<int>();
        run.Run(until, _ => { for (int i = 0; i < count; i++) if (run.Cars.All[i].Why.Contains("you")) stood.Add(i); });
        output.WriteLine($"stopped by the player: {string.Join(' ', stood)}");
        Assert.True(stood.Count >= 2);
        Assert.Empty(run.IntoPlayer);
        run.Run(40);
        Assert.All(run.Cars.All.Take(count), c => Assert.False(f.Line.Locate(c.X, c.Y, out double s, out _) && Math.Abs(s - at) < 60, $"car {c.Number} stays there: {c.Why}"));
        Assert.Empty(run.Touched);
        Assert.Empty(run.Off);
    }
}
