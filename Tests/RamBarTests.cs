using System.Numerics;
using CarPhysics;
using CityCelTest;
using Online;
using Stories;
using Xunit;

/// <summary>What a ram bar takes of a hit, in the city and in the derby alike, and how others hear of it.</summary>
public class RamBarTests
{
    static readonly Vector2 Nose = new(-1, 0), Back = new(1, 0), Side = new(0, 1);          // the way of a push into it

    [Fact]
    public void The_front_takes_nothing_from_a_side_or_a_back_a_quarter_from_a_front_and_all_from_a_wall()
    {
        Assert.Equal((0f, 0f, .25f, 1f), (RamBar.Share(Nose, Side), RamBar.Share(Nose, Back), RamBar.Share(Nose, Nose), RamBar.Share(Nose, null)));
        foreach (var other in new Vector2?[] { Nose, Side, Back, null }) Assert.Equal((1f, 1f), (RamBar.Share(Side, other), RamBar.Share(Back, other)));
    }

    /// <summary>A real crash into a parked car that stands along, across or against the way, and into a wall: the physics say what was met, and so how much the bar takes.</summary>
    [Theory, InlineData(0, 0), InlineData(90, 0), InlineData(-90, 0), InlineData(180, .25f), InlineData(null, 1)]
    public void A_crash_says_what_part_of_the_other_car_it_met(int? degrees, float share)
    {
        var blows = new List<Blow>();
        var things = degrees is { } d ? new Movables([new("car", new(14, 0), 0, d * MathF.PI / 180)], Things.Kinds) : null;
        var car = new Car(TinyTown.Read("kei"), new Ground(degrees == null), TinyTown.Rules) { Things = things, Struck = blows.Add };
        car.Place(default, 0);
        for (int i = 0; i < 480; i++) car.Advance(new(1, 0), Car.Step);
        var worst = blows.MaxBy(b => b.Speed);
        Assert.True(worst.Speed > 2, $"{worst}");
        Assert.Equal((degrees != null, share), (worst.Met != null, RamBar.Share(new(worst.Way.X, worst.Way.Y), worst.Met)));
    }

    sealed class Ground(bool wall) : IWorld
    {
        public Vector2 PushOut(Vector2 c, float r) => wall && c.X + r > 12 ? new(12 - c.X - r, 0) : default;
        public (float, Surface) GroundAt(Vector2 point) => (0, Surface.Road);
    }

    [Fact]
    public void Others_hear_of_the_bar_and_the_package_in_one_byte_and_nonsense_is_nothing()
    {
        var kei = TinyTown.Read("kei");
        foreach (bool bar in new[] { false, true })
            foreach (var load in new LoadSize?[] { null, LoadSize.Small, LoadSize.Medium, LoadSize.Large })
            {
                var bytes = new Extras(load, bar).Bytes();
                Assert.Equal(load == null && !bar ? 0 : 1, bytes.Length);
                Assert.Equal(new(load, bar), Extras.Read(bytes, kei));
            }
        foreach (var bad in new byte[][] { [], [0], [8] }) Assert.Equal(default, Extras.Read(bad, kei));
        Assert.Equal(new(null, true), Extras.Read([4 | 128, 9], kei));      // what a later version says besides is left out
    }

    [Fact]
    public void A_mod_is_paid_once_for_one_car_and_not_with_too_little_money()
    {
        var purse = new Purse(150000);
        var mods = new Mods(purse);
        Assert.True(mods.Buy("kei", Mods.RamBar, 120000));
        Assert.False(mods.Buy("kei", Mods.RamBar, 1000));
        Assert.False(mods.Buy("van", Mods.RamBar, 120000));
        Assert.Equal((30000L, true, false), (purse.Money, mods.Owns("kei", Mods.RamBar), mods.Owns("van", Mods.RamBar)));
    }
}
