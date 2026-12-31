using System.Numerics;
using CarPhysics;
using CityCelTest;
using Effects;
using Xunit;

/// <summary>Wildfires: how far they go, what ends them, and what they never touch.</summary>
public class WildfireTests
{
    static EffectSettings Settings() => EffectSettings.Parse(Recording.Read("effects.txt"));

    /// <summary>Trees 4 to 5 m apart, as dense as the woods of the mountains. seed: where each stands.</summary>
    static List<Fuel> Woods(int seed, float half = Wildfire.Reach)
    {
        var luck = new Random(seed);
        var all = new List<Fuel>();
        for (float x = -half; x <= half; x += 4.5f)
            for (float y = -half; y <= half; y += 4.5f)
            {
                var at = new Vector3(x + luck.NextSingle(), y + luck.NextSingle(), 700);
                all.Add(new((int)(at.X * 4) + seed * 4000, (int)(at.Y * 4), 0, at, 6 + 6 * luck.NextSingle(), 2));
            }
        return all;
    }

    static Fuel Middle(List<Fuel> woods) => woods.MinBy(f => f.At.X * f.At.X + f.At.Y * f.At.Y);

    static Wildfire Fire(List<Fuel> woods, Vector2 wind, EffectSettings s)
    {
        var first = Middle(woods);
        var fire = new Wildfire(new(first.X, first.Y, first.Trunk, wind), default);
        fire.Spread(woods, s);
        return fire;
    }

    static Vector2 Way(int seed, float speed) => new(speed * MathF.Cos(seed), speed * MathF.Sin(seed));

    [Fact]
    public void Every_fire_ends_by_itself_and_most_are_small()
    {
        var s = Settings();
        Assert.Equal(30, s.WildfireLargest);
        s.WildfireLargest = 100000;                                      // nothing else holds it
        var woods = Enumerable.Range(0, 5).Select(i => Woods(i, 60)).ToArray();
        // the hash of each tree in the middle is another one
        var sizes = Enumerable.Range(0, 300).Select(i =>
        {
            var w = woods[i % 5].ConvertAll(f => f with { X = f.X + i * 97 });
            var fire = Fire(w, Way(i, i % 4 * 4), s);
            fire.Pass(3600, false);
            Assert.True(fire.Over(s));
            return fire.Trees!.Length;
        }).Order().ToArray();
        Assert.InRange(sizes[150], 3, 10);
        Assert.True(sizes[^1] < 60, $"{sizes[^1]} trees");              // of 700
    }

    [Fact]
    public void No_fire_takes_more_trees_than_effects_txt_allows()
    {
        var s = Settings();
        (s.WildfireSpread, s.WildfireFades) = (1, 1);
        for (int i = 0; i < 20; i++) Assert.Equal((int)s.WildfireLargest, Fire(Woods(i, 40), Way(i, 5), s).Trees!.Length);
    }

    [Fact]
    public void A_fire_is_the_same_wherever_it_counts_from_and_goes_with_the_wind()
    {
        var s = Settings();
        float along = 0, against = 0;
        for (int i = 0; i < 60; i++)
        {
            var woods = Woods(i, 60);
            var fire = Fire(woods, new(12, 0), s);
            var other = new Wildfire(fire.Start, new(256, -512));
            other.Spread([.. woods.Select(f => f with { At = f.At + new Vector3(-256, 512, 0) }).Reverse()], s);
            Assert.Equal(fire.Trees!.Select(b => (b.Fuel.X, b.Fuel.Y)), other.Trees!.Select(b => (b.Fuel.X, b.Fuel.Y)));
            foreach (var b in fire.Trees!) if (b.Fuel.At.X - Middle(woods).At.X is var d && d > 0) along += d; else against -= d;
        }
        Assert.True(along > 4 * against, $"{along:0} m with it, {against:0} m against it");
    }

    [Fact]
    public void Rain_puts_a_fire_out_and_no_other_tree_catches()
    {
        var s = Settings();
        (s.WildfireSpread, s.WildfireFades) = (1, 1);
        var fire = Fire(Woods(1, 40), new(5, 0), s);
        int Burn() => fire.Trees!.Count(b => fire.Flames(b, s) > 0);
        fire.Pass(20, false);
        Assert.True(Burn() > 3);
        int[] Levels() => [.. fire.Trees!.Select(b => fire.Level(b, s))];
        for (int i = 0; i < 60; i++) fire.Pass(.1f, true);
        Assert.Equal(0, Burn());
        var burnt = Levels();
        Assert.True(burnt.Count(l => l > 0) is > 3 and < 30);
        for (int i = 0; i < 2000; i++) fire.Pass(.1f, i < 100);           // it stays out when the rain stops
        Assert.Equal(burnt, Levels());
        Assert.True(fire.Over(s));
    }

    // ------------------------------------------------------------ what it never touches
    static readonly PuffCopy[] Copies = new PuffCopy[1000];
    static readonly Vector3 Eye = new(0, 0, 500);

    /// <summary>All balls of a tree while it burns and smokes, in every wind.</summary>
    static IEnumerable<(Vector3 At, float Radius)> Balls(Fuel tree, List<FireproofCar> cars)
    {
        var s = Settings();
        for (int w = 0; w < 6; w++)
        {
            var fire = Fire([tree], default, s);
            for (; !fire.Over(s); fire.Pass(.7f, false))
                for (int n = fire.Write(Copies, default, Way(w, w * 6), Eye, s, cars, (_, _) => true); n > 0; n--)
                    yield return (new(Copies[n - 1].Place.X, Copies[n - 1].Place.Y, Copies[n - 1].Place.Z), Copies[n - 1].Place.W);
        }
    }

    [Fact]
    public void The_wind_bends_the_column_of_a_tree_from_the_fire_on()
    {
        var s = Settings();
        List<(float Up, float Along)> balls = [];
        for (float t = 14; t < 30; t += .4f)
        {
            var fire = Fire([new(1, 2, 0, default, 10, 4)], default, s);
            fire.Pass(t, false);
            foreach (var c in Copies.AsSpan(0, fire.Write(Copies, default, new(3.6f, 0), Eye, s, [], (_, _) => true))) balls.Add((c.Place.Z - 4.2f, c.Place.X));
        }
        float Leans(float from, float to) => balls.Where(b => b.Up > from && b.Up < to) is var some ? some.Average(b => b.Along) / some.Average(b => b.Up) : 0;
        float low = Leans(1, 4), high = Leans(8, 14);
        Assert.True(high > .3f && low > .85f * high, $"{low:0.00} below, {high:0.00} above");
    }

    /// <summary>Nothing may look as if somebody were hurt. A wreck stands against the trunk below the crown, or in a bush that is as high as its windows.</summary>
    [Fact]
    public void No_ball_of_a_burning_tree_or_bush_touches_a_car()
    {
        foreach (var (high, wide) in new[] { (1.6f, 1.1f), (3, 1.5f), (6, 2), (12, 4) })
            foreach (var kind in Traffic.CarKind.All)
                foreach (float far in new[] { 0, 1, 2.5f, 4 })
                {
                    var tree = new Fuel(1, 2, 0, default, high, wide);
                    var corners = kind.Body.Solid.Corners;
                    var (least, most) = (corners.Aggregate(Vector3.Min), corners.Aggregate(Vector3.Max));
                    var turn = Quaternion.CreateFromYawPitchRoll(.1f, .1f, far);
                    var middle = new Vector3(far, 0, 0) + Vector3.Transform(kind.Body.Solid.Center + (least + most) / 2, turn);
                    var car = new FireproofCar(middle, (most - least) / 2, turn);
                    float closest = float.MaxValue;
                    int balls = 0;
                    foreach (var (at, radius) in Balls(tree, [car]))
                    {
                        balls++;
                        // by itself: the closest of many points of the car's box
                        var own = Vector3.Transform(at - middle, Quaternion.Inverse(turn));
                        closest = Math.Min(closest, Vector3.Distance(own, Vector3.Clamp(own, -car.Half, car.Half)) - radius);
                    }
                    Assert.True(closest > .29f && balls > 100, $"{high} m high, {kind.Model} {far} m from it: {closest:0.00} m, {balls} balls");
                    if (far < 1 && high < 4) Assert.Contains(Balls(tree, []), b => car.Apart(b.At) < b.Radius);       // it would
                }
    }

    [Fact]
    public void Nothing_burns_close_to_a_building_or_a_road()
    {
        const float clear = 15;
        var near = (World)TinyTown.Ground.From(default);
        var all = new List<Fuel>();
        for (float x = -150; x < 350; x += 3) for (float y = -150; y < 350; y += 3) all.Add(new((int)x * 4, (int)y * 4, 0, new(x, y, 0), 8, 2));
        var left = Burnable.Only([.. all], near, clear);
        Assert.InRange(left.Count, 1000, all.Count - 1000);
        foreach (var f in left)
        {
            var p = new Vector2(f.At.X, f.At.Y);
            for (float r = 1; r < clear; r += 3.5f)
                for (int i = 0; i < 12; i++)
                {
                    var q = p + Way(i, r);
                    Assert.True(near.Clear(q, 1) > 0, $"a building {r} m from {p}");
                    if (r < 4) Assert.True(near.GroundAt(q, 2).Surface != Surface.Road, $"a road {r} m from {p}");
                }
        }
    }

    [Fact]
    public void A_fire_allocates_nothing_from_frame_to_frame()
    {
        var s = Settings();
        var fire = Fire(Woods(1, 40), new(5, 0), s);
        fire.Pass(20, false);
        List<FireproofCar> cars = [new(default, Vector3.One, Quaternion.Identity)];
        List<Vector4> lights = [];
        Func<Vector3, float, bool> sees = (_, _) => true;
        int n = 0;
        Assert.Equal(0, Allocations.Least(() => { n = fire.Write(Copies, default, default, Eye, s, cars, sees); lights.Clear(); fire.Shine(lights, default, s); fire.Pass(.1f, false); }));
        Assert.True(n > 0 && lights.Count > 0);
        fire.Pass(3600, false);
        Assert.Equal(0, fire.Write(Copies, default, default, Eye, s, cars, sees));
    }
}
