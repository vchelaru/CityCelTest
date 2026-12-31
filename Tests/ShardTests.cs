using System.Numerics;
using CarPhysics;
using Effects;
using Xunit;

public class ShardTests
{
    static readonly EffectSettings Settings = EffectSettings.Parse(File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "effects.txt")));

    /// <summary>Level ground, with a wall on the left from this y on.</summary>
    sealed class Level(float wall = 1e9f) : IWorld
    {
        public Vector2 PushOut(Vector2 c, float r) => c.Y + r > wall ? new(0, wall - r - c.Y) : Vector2.Zero;
        public (float, Surface) GroundAt(Vector2 p) => (0, Surface.Road);
    }

    static Smash Hit(float speed) => new(new(2, 0, .6f), -Vector3.UnitX, new(speed, 0, 0), speed, .6f, 0xFF2020C0, 0xFF101060);

    static Shards After(float speed, float seconds = 0)
    {
        var all = new Shards(640, 2500);
        all.Crash(Hit(speed), Settings, new Puffs(64), 0);
        for (int i = 0; i < seconds * 120; i++) all.Step(new Level(), default, default);
        return all;
    }

    [Fact]
    public void A_bump_leaves_nothing_and_a_harder_hit_leaves_more()
    {
        Assert.Equal(0, After(2.2f).Count);
        int some = After(6).Count, many = After(14).Count;
        Assert.InRange(some, 10, 30);
        Assert.InRange(many, some * 2, 70);
        Assert.Equal(many, After(40).Count);
    }

    static void Steps(Shards all, float seconds, Vector2 car = default)
    {
        var road = new Level();
        for (int i = 0; i < seconds * 120; i++) all.Step(road, default, car);
    }

    [Fact]
    public void They_fly_and_then_lie_on_the_road_until_the_car_is_far_away()
    {
        Assert.Contains(After(14, .1f).All, s => s.At.Z > .5f);
        var all = After(14);
        int many = all.Count;
        all.Break(new(0, 1, 1), new(.4f, .02f, .2f), Quaternion.Identity, new(10, 0, 0), 30, Settings);
        Steps(all, 60);
        Assert.Equal((0, many + 30), (all.Count, all.Lying.Length));
        foreach (var c in all.Lying) Assert.InRange(c.Place.Z, 0, .05f);
        int was = all.Changed;
        Steps(all, 2, new(80, 0));
        Assert.Equal((many + 30, was), (all.Lying.Length, all.Changed));                   // nothing is written again
        // the place of the first piece stays the same when the car counts from another point
        var at = all.Lying[0].Place;
        all.MoveOrigin(new(1000, 0));
        Assert.Equal(at.X - 1000, all.Lying[0].Place.X, .001f);
        Steps(all, 1, new(-1000, 0));
        Assert.Equal(many + 30, all.Lying.Length);
        Steps(all, 1, new(-870, 0));
        Assert.Equal(0, all.Lying.Length);
    }

    /// <summary>What was measured before some flew further, in m from the hit: where the middle one lands, what one in a hundred got beyond, and the furthest to a side.</summary>
    [Theory]
    [InlineData(6, .947f, 1.90f, 1.48f)]
    [InlineData(14, 1.687f, 3.64f, 2.32f)]
    [InlineData(20, 2.122f, 4.70f, 2.73f)]
    [InlineData(0, .621f, 1.44f, 1.01f)]                // a pane that breaks
    public void Most_bits_land_near_a_hit_and_some_much_further(float speed, float middle, float far, float beside)
    {
        var all = new Shards(4096, 4096);
        var hit = Hit(speed) with { Velocity = new(-.1f * speed, 0, 0) };                  // the wall throws the car back a little
        for (int i = 0; i < 40; i++)
            if (speed > 0) all.Crash(hit, Settings, new Puffs(64), 0);
            else all.Break(new(2, 0, 1), new(.02f, .4f, .2f), Quaternion.Identity, default, 60, Settings);
        Steps(all, 3);
        Assert.Equal(0, all.Count);
        var lands = all.Lying.ToArray().Select(c => new Vector2(c.Place.X - 2, c.Place.Y).Length()).Order().ToArray();
        Assert.InRange(lands[lands.Length / 2], middle * .95f, middle * 1.05f);
        Assert.InRange(lands.Count(d => d > far) / (float)lands.Length, .06f, .12f);
        Assert.InRange(lands[^1], far * 1.5f, far * 2.6f);
        Assert.True(all.Lying.ToArray().Max(c => MathF.Abs(c.Place.Y)) > beside * 1.3f);          // out from under the car
    }

    [Fact]
    public void New_crashes_take_the_places_of_the_oldest()
    {
        var all = new Shards(640, 5 * After(14).Count);
        void Crash(float x) { all.Crash(Hit(14) with { At = new(x, 0, .6f), Velocity = default }, Settings, new Puffs(64), 0); Steps(all, 4.1f); }
        int At(float x) { int n = 0; foreach (var c in all.Lying) if (MathF.Abs(c.Place.X - x) < 7.5f) n++; return n; }
        for (int k = 0; k < 5; k++) Crash(k * 15 - 30);
        int each = After(14).Count;
        Assert.Equal([each, each, each, each, each], Enumerable.Range(0, 5).Select(k => At(k * 15 - 30)));
        Crash(45);
        Assert.Equal([0, each, each, each, each, each], Enumerable.Range(0, 6).Select(k => At(k * 15 - 30)));
        // of those that are left the oldest still goes first
        Steps(all, 1, new(92, 0));
        Assert.Equal([0, 0, each, each, each], Enumerable.Range(0, 5).Select(k => At(k * 15 - 30)));
        Crash(60);
        Assert.Equal(each, At(0));
        Assert.Equal(each, At(60));
    }

    [Fact]
    public void There_are_never_more_than_there_is_room_for_and_none_is_allocated()
    {
        var all = new Shards(100, 300);
        var puffs = new Puffs(16);
        var world = new Level();
        var copies = new BitCopy[all.Capacity];
        void Once()
        {
            all.Crash(Hit(20), Settings, puffs, 0);
            all.Scrape(new(0, 1, .5f), new(20, 0, 0), -Vector3.UnitY, Settings);
            all.Step(world, default, default);
            all.Write(copies, default);
        }
        for (int i = 0; i < 50; i++) Once();
        Assert.Equal(100, all.Count);
        Assert.Equal(100, all.All.Count());
        Assert.Equal(0, Allocations.Least(Once));
    }

    [Theory]
    [InlineData(20, .4f, true)]                 // along a wall, fast
    [InlineData(4, .4f, false)]                 // slowly
    [InlineData(20, 40, false)]                 // beside it
    public void Sparks_fly_only_while_a_car_scrapes_fast_along_a_wall(float speed, float gap, bool sparks)
    {
        var kei = CarValues.Parse(File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "cars", "kei.txt")));
        var effects = new CarEffects(Settings);
        var car = new Car(kei, new Level(kei.Width / 2 + gap), Handling.Parse(File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "handling.txt")))) { Stepped = effects.Step };
        car.Place(Vector2.Zero, 0);
        while (car.State.Speed < speed) car.Advance(new(1, 0), 1 / 60.0);
        Assert.Equal(0u, effects.Shards.Made);
        for (int i = 0; i < 60; i++) car.Advance(new(.3f, .15f), 1 / 60.0);
        Assert.Equal(sparks, effects.Shards.All.Count(s => s.Kind == ShardKind.Spark) > 10);
    }
}
