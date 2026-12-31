using System.Numerics;
using CarPhysics;
using CityCelTest;
using CityGen;
using Traffic;
using Xunit;
using Xunit.Abstractions;

/// <summary>Benches and planters before old houses: they are no part of the houses, give way to a car and to a strong wind, and stand clear of the lanes. How they are drawn: CityCli/Tests/PushedCarsTests.cs.</summary>
public class LooseTests(ITestOutputHelper output)
{
    sealed class Level : IWorld
    {
        public Vector2 PushOut(Vector2 center, float radius) => default;
        public (float, Surface) GroundAt(Vector2 point) => (0, Surface.Road);
    }

    // a street of each kind that has houses at its edge, with every house that has something loose before it
    const string Text = """
        hub Mura 村 at 0,0 seed=3
        road Omote main 0,0 -> 160,0
        road Nishi street 0,0 -> 0,120
        road Higashi street 160,0 -> 160,120
        road Kita street 0,120 -> 160,120
        road Furui old 0,80 -> 160,80
        road Hoso narrow 80,80 -> 80,120
        area oldtown -20,20 -> 180,140 machiya=3 tsumairi=3 kurashop=3 kura=0
        """;
    static readonly Region Region = RegionBuilder.Build(RegionPlan.Parse(Text));
    static readonly Layout Town = Region.Hubs[0];

    /// <summary>The small car comes at this speed and keeps its foot on the gas for 3 s after it touched the thing.</summary>
    [Theory]
    [InlineData("planter", 0, 15), InlineData("planter", 90, 50), InlineData("shopbench", 0, 15), InlineData("shopbench", 90, 50), InlineData("shopbench", 0, 90)]
    public void A_car_pushes_it_away_and_drives_on(string kind, float degrees, float kmh)
    {
        var things = new Movables([new(kind, default, 0, degrees * MathF.PI / 180)], Things.Kinds);
        var car = new Car(TinyTown.Read("kei"), new Level(), TinyTown.Rules);
        car.Place(new(-300, .3f), 0);
        while (car.Latest.Speed < kmh / 3.6f) car.Advance(new(1, 0), Car.Step);
        float ran = car.Latest.InWorld.X + 300;
        car.Place(new(-ran - 4, .3f), 0);
        while (car.Latest.Speed < kmh / 3.6f) car.Advance(new(1, 0), Car.Step);
        car.Things = things;
        float height = car.Latest.Height, highest = 0, worst = 0;
        car.Struck = b => worst = Math.Max(worst, b.Speed);
        for (int i = 0; i < 120 * 3; i++)
        {
            car.Advance(new(.6f, 0), Car.Step);
            highest = Math.Max(highest, car.Latest.Height - height);
        }
        var (at, turn) = things.Place(0, default);
        output.WriteLine($"{kind} at {at}, up {Vector3.Transform(Vector3.UnitZ, turn).Z:0.00}, car at {car.Latest.InWorld.X:0.0}, rose {highest:0.00}, hit {worst:0.0} m/s");
        Assert.True(at.X > 1, $"it is still at {at}");
        Assert.True(car.Latest.InWorld.X > 3 && car.Latest.Speed > 2, $"the car stands at {car.Latest.InWorld}");
        Assert.InRange(highest, 0, .15f);
        if (kind == "shopbench") Assert.Equal(0, worst);
    }

    /// <summary>From all sides. The wind of an ordinary day is 12 m/s at the ground.</summary>
    [Theory]
    [InlineData("shopbench", 13, 22), InlineData("planter", 19, 32)]
    public void It_stays_in_an_ordinary_wind_and_goes_in_a_storm(string kind, float still, float storm)
    {
        float Moves(float wind, float degrees)
        {
            var things = new Movables([new(kind, default, 0, degrees * MathF.PI / 180)], Things.Kinds) { Wind = new(wind, 0), Air = TinyTown.Rules.WindThings };
            for (int i = 0; i < 120 * 4; i++) things.Step((float)Car.Step, new Level(), default);
            return things.Place(0, default).At.X;
        }
        float most = new[] { 0f, 45, 90, 135 }.Max(d => Moves(storm, d));
        output.WriteLine($"{kind}: {most:0.0} m in 4 s of {storm} m/s");
        foreach (float d in new[] { 0f, 45, 90, 135 }) Assert.Equal(0, Moves(still, d));
        Assert.True(most > .5f, $"{most} m");
    }

    [Fact]
    public void Every_such_house_of_any_town_gets_its_own()
    {
        foreach (var (kind, thing) in new[] { ("machiya", "shopbench"), ("kurashop", "shopbench"), ("tsumairi", "planter") })
        {
            var houses = Town.Pieces.Where(p => Catalog.Kind(p.Name) == kind).ToList();
            Assert.True(houses.Count > 2, $"{houses.Count} {kind}");
            Assert.All(houses, h => Assert.Contains(Town.Pieces, p => p.Name == thing && p.Turn == h.Turn && Math.Abs(Math.Sqrt(Math.Pow(p.X - h.X, 2) + Math.Pow(p.Y - h.Y, 2)) - Catalog.Before(h.Name).Select(t => Math.Sqrt(t.X * t.X + t.Y * t.Y)).Single()) < .01));
        }
    }

    [Fact]
    public void It_stands_in_the_world_until_it_is_hit_or_blown_and_is_back_after_a_restart()
    {
        var world = new World(Region);
        var parked = WorldArea.Of(new(Region), 0).Parked.Where(s => Catalog.IsLoose(s.Kind)).ToArray();
        Assert.Equal(Town.Pieces.Count(p => Catalog.IsLoose(p.Name)), parked.Length);
        var s = parked.First(p => p.Kind == "shopbench");
        var at = new Vector2((float)s.X, (float)s.Y);
        Assert.NotEqual(default, world.PushOut(at, .1f, s.Height));
        Assert.True(MathF.Abs(world.GroundAt(at, s.Height + 1).Height - s.Height) < .02f, "it stands on the ground");
        var things = new Movables([], Things.Kinds) { Wind = new(30, 0), Air = TinyTown.Rules.WindThings };
        var origin = Car.Near(at);
        var far = new Hitter { Solid = Things.Kinds["cone"].Solid, At = new(at - origin + new Vector2(0, 3), s.Height + 50), Turn = Quaternion.Identity, Mass = 1, Inertia = 1 };
        for (int i = 0; i < 240; i++) things.Step((float)Car.Step, world.From(origin).Without(things.Gone), origin, ref far);
        Assert.Contains(Enumerable.Range(0, things.PushedCount), k => things.Stood(k).Kind == "shopbench");
        things.Reset();
        Assert.Equal(0, things.PushedCount);
    }

    /// <summary>The widest cars are trucks. Drivers go on in the middle of their lane, as if nothing stood there.</summary>
    [Fact]
    public void No_car_that_keeps_to_its_lane_touches_one()
    {
        const float half = .85f;
        var boxes = Town.Pieces.Where(p => Catalog.IsLoose(p.Name)).SelectMany(p => p.Solids()).Select(r => r.Around).ToList();
        float closest = float.MaxValue;
        foreach (var l in new RoadMap(Region).Hub(0).Links)
            for (float s = 0; s <= l.Length; s += .5f)
            {
                var p = l.At(s);
                var at = new Vector2((float)l.X + p.X, (float)l.Y + p.Y);
                foreach (var b in boxes) closest = Math.Min(closest, Vector2.Distance(at, new((float)Math.Clamp(at.X, b.X0, b.X1), (float)Math.Clamp(at.Y, b.Y0, b.Y1))));
            }
        output.WriteLine($"{closest:0.00} m from the middle of a lane");
        Assert.True(closest > half, $"{closest:0.00} m from the middle of a lane");
    }
}
