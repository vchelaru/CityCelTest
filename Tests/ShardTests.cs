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
        var all = new Shards(640);
        all.Crash(Hit(speed), Settings, new Puffs(64), 0);
        for (int i = 0; i < seconds * 120; i++) all.Step(new Level(), default);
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

    [Fact]
    public void They_fly_land_on_the_road_and_are_gone_after_a_while()
    {
        Assert.Contains(After(14, .1f).All, s => s.At.Z > .5f);
        var lie = After(14, 1.1f).All.ToArray();
        Assert.NotEmpty(lie);
        Assert.Contains(lie, s => s.Rests);
        Assert.All(lie.Where(s => s.Rests), s => Assert.InRange(s.At.Z, 0, .05f));
        Assert.Equal(0, After(14, 5).Count);
    }

    [Fact]
    public void Glass_lies_for_some_seconds()
    {
        var all = new Shards(640);
        all.Break(new(0, 1, 1), new(.4f, .02f, .2f), Quaternion.Identity, new(10, 0, 0), 30, Settings);
        Assert.Equal(30, all.Count);
        for (int i = 0; i < 4 * 120; i++) all.Step(new Level(), default);
        Assert.Equal(30, all.Count);
        for (int i = 0; i < 6 * 120; i++) all.Step(new Level(), default);
        Assert.Equal(0, all.Count);
    }

    [Fact]
    public void There_are_never_more_than_there_is_room_for_and_none_is_allocated()
    {
        var all = new Shards(100);
        var puffs = new Puffs(16);
        var world = new Level();
        var copies = new BitCopy[all.Capacity];
        void Once()
        {
            all.Crash(Hit(20), Settings, puffs, 0);
            all.Scrape(new(0, 1, .5f), new(20, 0, 0), -Vector3.UnitY, Settings);
            all.Step(world, default);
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
