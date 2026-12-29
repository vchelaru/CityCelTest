using System.Numerics;
using CarPhysics;
using CityCelTest;
using Traffic;
using Xunit;
using Xunit.Abstractions;

/// <summary>What people on the sidewalks may and may not do, in the tiny town and around a car that goes where the test wants it.</summary>
public class PeopleTests(ITestOutputHelper say)
{
    static PeopleSettings Settings(int people, int seed = 1)
    {
        var s = PeopleSettings.Parse(Recording.Read("people.txt"));
        (s.People, s.Seed) = (people, seed);
        return s;
    }

    static People Crowd(TrafficRun run, int people, int seed = 1) => new(run.Cars.Map, Settings(people, seed), run.Cars.All) { World = TinyTown.Ground };

    static Player Car(double x, double y, float z, float heading, float speed) => new(x, y, z, heading, 3.6f, 1.6f, speed * new Vector2(MathF.Cos(heading), MathF.Sin(heading)));

    [Fact]
    public void They_stay_on_sidewalks_and_crossings_and_out_of_everything_solid()
    {
        var run = TinyTown.Run(0);
        var people = Crowd(run, 60);
        var walkers = new HashSet<int>();
        int crossed = 0;
        for (int i = 0; i < 120 * 120; i++)
        {
            people.Move(new(65, 50, 500, 0, 3, 1.5f, default), i * CarPhysics.Car.Step);
            if (i % 30 != 0) continue;
            foreach (var p in people.All.Where(p => p.Does != Does.Away))
            {
                var at = new Vector2((float)p.X, (float)p.Y);
                Assert.True(TinyTown.Ground.PushOut(at, .2f, p.Z + .3f).Length() < .05f, $"{p.Kind.Name} is in something at {p.X:F1},{p.Y:F1}, {p.Does}");
                bool road = TinyTown.Ground.GroundAt(at, p.Z + 1).Surface == Surface.Road;
                if (road) crossed++;
                Assert.True(!road || p.Way!.Over != null || p.Way.Crossing != null || p.Way.A.Ways.Concat(p.Way.B.Ways).Any(w => w.Over != null), $"{p.Kind.Name} is on the road at {p.X:F1},{p.Y:F1}");
                if (p.Does == Does.Walks) walkers.Add(p.Number);
            }
        }
        say.WriteLine($"{walkers.Count} walked, {crossed} times somebody was on a crossing, {people.All.Count(p => p.Does == Does.Away)} away");
        Assert.True(walkers.Count > 30 && crossed > 50);
        Assert.All(people.All, p => Assert.Equal(0, p.Frights));
    }

    /// <summary>A car hunts them, over sidewalks and through whatever is in the way, as nobody could really drive.</summary>
    [Theory]
    [InlineData(5)]
    [InlineData(15)]
    [InlineData(40)]
    public void No_car_ever_touches_them(float speed)
    {
        var run = TinyTown.Run(0);
        var people = Crowd(run, 60, (int)speed);
        double x = 65, y = 50;
        float heading = 0, closest = float.MaxValue;
        for (int i = 0; i < 60 * 120; i++)
        {
            var prey = people.All.Where(p => p.Does is Does.Walks or Does.Waits or Does.Talks).MinBy(p => Math.Abs(p.X - x) + Math.Abs(p.Y - y));
            if (prey != null) heading += Math.Clamp(MathF.IEEERemainder((float)Math.Atan2(prey.Y - y, prey.X - x) - heading, MathF.Tau), -.02f, .02f);
            float turn = heading;
            x += speed * Math.Cos(turn) / 120;
            y += speed * Math.Sin(turn) / 120;
            var at = Car(x, y, .1f, heading, speed);
            people.Move(at, i / 120.0);
            var car = Danger.Of(at);
            foreach (var p in people.All.Where(p => p.Does != Does.Away))
            {
                Assert.False(car.Covers(p.X, p.Y, p.Z, .2f), $"{p.Kind.Name} at {car.In(p.X, p.Y)} from the car, {p.Z:F2} high, {p.Does}, second {i / 120.0:F2}");
                closest = Math.Min(closest, Vector2.Distance(car.In(p.X, p.Y), default));
            }
        }
        say.WriteLine($"{people.All.Sum(p => p.Frights)} leaps, closest {closest:F2} m from the middle");
        Assert.True(people.All.Sum(p => p.Frights) > 10);
    }

    [Fact]
    public void They_think_about_it_and_then_walk_on()
    {
        var run = TinyTown.Run(0);
        var people = Crowd(run, 1);
        var p = people.All[0];
        var way = Ways(run).First(w => w.Over == null && w.Length > 30);
        people.Move(Car(way.A.X, way.A.Y, .1f, 0, 0), 0);
        people.Put(p, way, false, 12);
        var on = way.At(false, 13) - way.At(false, 12);
        float heading = MathF.Atan2(-on.Y, -on.X);                             // at them from ahead
        double x = p.X + on.X / on.Length() * 25, y = p.Y + on.Y / on.Length() * 25;
        var did = new List<Does>();
        for (int i = 0; i < 12 * 120; i++)
        {
            if (i < 400) (x, y) = (x + 14 * Math.Cos(heading) / 120, y + 14 * Math.Sin(heading) / 120);
            people.Move(Car(x, y, .1f, heading, i < 400 ? 14 : 0), 0);
            if (did.Count > 0 && did[^1] == p.Does) continue;
            if (p.Does == Does.Leaps) Assert.InRange(Math.Sqrt((p.X - x) * (p.X - x) + (p.Y - y) * (p.Y - y)), 8, 16);          // in time, but not too early
            did.Add(p.Does);
        }
        Assert.Equal([Does.Walks, Does.Leaps, Does.Minds, Does.Walks], did.Take(4));
    }

    [Fact]
    public void Two_beside_each_other_land_in_two_places()
    {
        var run = TinyTown.Run(0);
        var people = Crowd(run, 2);
        var way = Ways(run).First(w => w.Over == null && w.Length > 30);
        people.Move(Car(way.A.X, way.A.Y, .1f, 0, 0), 0);                      // nobody comes or goes for a car that is close already
        people.Put(people.All[0], way, false, 12);
        people.Put(people.All[1], way, true, way.Length - 12);
        var on = way.At(false, 13) - way.At(false, 12);
        float heading = MathF.Atan2(-on.Y, -on.X);
        // both are to the same side of it
        double x = people.All[1].X * 1.1 - people.All[0].X * .1 + on.X / on.Length() * 14, y = people.All[1].Y * 1.1 - people.All[0].Y * .1 + on.Y / on.Length() * 14;
        for (int i = 0; i < 240; i++) people.Move(Car(x += 14 * Math.Cos(heading) / 120, y += 14 * Math.Sin(heading) / 120, .1f, heading, 14), 0);
        Assert.All(people.All, p => Assert.Equal(Does.Minds, p.Does));
        Assert.InRange(Vector2.Distance(new((float)people.All[0].X, (float)people.All[0].Y), new((float)people.All[1].X, (float)people.All[1].Y)), .5f, 9);
    }

    /// <summary>Traffic that keeps to the road never makes anybody leap: whoever crosses has waited until there was time.</summary>
    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    public void They_cross_only_when_no_car_comes(int seed)
    {
        var run = TinyTown.Run(14, seed);
        var people = Crowd(run, 80, seed);
        int step = 0, crossed = 0;
        var frights = new int[people.All.Count];
        var why = new List<string>();
        run.Run(180, now =>
        {
            people.Move(new(65, 50, 500, 0, 3, 1.5f, default), now);
            if (step++ % 60 == 0) crossed += people.All.Count(p => p.Does == Does.Walks && p.Way!.Over != null);
            foreach (var p in people.All) if (p.Frights > frights[p.Number]) { frights[p.Number] = p.Frights; why.Add($"{now:F1} s: {p.Kind.Name} at {p.X:F1},{p.Y:F1}, across {p.Way?.Over?.Name}, way {p.Way?.Road}, near {Near(run, p)}"); }
        });
        foreach (var w in why) say.WriteLine(w);
        say.WriteLine($"{crossed} on a crossing");
        Assert.Empty(why);
        Assert.True(crossed > 50);
    }

    static string Near(TrafficRun run, Person p)
    {
        var c = run.Cars.All.MinBy(c => Math.Abs(c.X - p.X) + Math.Abs(c.Y - p.Y))!;
        return $"a car at {c.X:F1},{c.Y:F1}, heading {c.Heading:F1}, {c.Speed:F1} m/s, {c.Doing} {c.Why}";
    }

    static IEnumerable<Walkway> Ways(TrafficRun run)
    {
        var map = run.Cars.Map;
        foreach (var w in Walkways.Steps(map.Plan(0), map.Layout(0), map.Hub(0))) if (w != null) return w.All;
        return [];
    }
}
