using System.Numerics;
using CarPhysics;
using CityCelTest;
using Effects;
using Xunit;

public class LeafTests
{
    static readonly string Text = File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "effects.txt"));
    static readonly EffectSettings Ground = EffectSettings.Parse(Text);
    /// <summary>With nothing on the ground at first, to count what trees lose.</summary>
    static readonly EffectSettings Settings = EffectSettings.Parse(System.Text.RegularExpressions.Regex.Replace(Text, @"(?m)^ground_leaves\s+\S+", "ground_leaves 0"));

    /// <summary>Level ground with the crowns and the loose ground that a test names.</summary>
    sealed class Land(Loose loose, params BitKind[] falls) : ILeafWorld
    {
        public float Wall = float.MaxValue;                 // all that is east of it is a building
        public GroundPoint GroundAt(Vector2 p, float below) => new(0, Surface.Grass);
        public bool IsSolid(Vector3 p) => p.X > Wall;
        public Loose LooseAt(Vector2 p) => loose;
        public void Crowns(Vector2 around, float reach, List<Crown> into)
        {
            for (int i = 0; i < 24; i++) if (falls.Length > 0) into.Add(new(new(i * 9 - 108, i % 2 * 24 - 12, 6), 3, 2, falls[i % falls.Length], 1, 2, 3, 4));
        }
    }
    static Land Trees => new(default, BitKind.Leaf);
    static readonly Vector3 Eye = new(0, 0, 1.5f);

    /// <summary>How many of each kind began in each second.</summary>
    static List<Dictionary<BitKind, int>> Begun(ILeafWorld world, float wind, int seconds, EffectSettings? settings = null)
    {
        var leaves = new Leaves(1000);
        var known = new HashSet<uint>();
        var all = new List<Dictionary<BitKind, int>>();
        for (int s = 0, step = 0; s < seconds; s++)
        {
            all.Add(new());
            for (int i = 0; i < 30; i++, step++)
            {
                leaves.Move(world, settings ?? Settings, new(wind, 0), Eye, step * Leaves.Step);
                foreach (var b in leaves.All) if (known.Add(b.Number)) all[^1][b.Kind] = all[^1].GetValueOrDefault(b.Kind) + 1;
            }
        }
        return all;
    }
    static int Sum(List<Dictionary<BitKind, int>> of, BitKind kind) => of.Sum(s => s.GetValueOrDefault(kind));

    [Fact]
    public void Without_wind_nothing_flies_and_in_light_wind_a_single_leaf_now_and_then()
    {
        var dusty = new Land(new(1, 1, 2, true), BitKind.Leaf);
        Assert.All(Begun(dusty, 0, 60), s => Assert.Empty(s));
        var light = Begun(dusty, 3.6f, 60);
        Assert.InRange(Sum(light, BitKind.Leaf), 8, 30);
        Assert.All(light, s => Assert.True(s.Values.Sum() <= 2 && s.Keys.All(k => k == BitKind.Leaf)));
    }

    [Fact]
    public void Medium_wind_has_gusts_with_gaps_and_strong_wind_has_none()
    {
        int[] Leaves(float wind) => Begun(Trees, wind, 60).Select(s => s.GetValueOrDefault(BitKind.Leaf)).ToArray();
        var medium = Leaves(12);
        Assert.InRange(medium.Count(n => n <= 1), 20, 50);
        Assert.InRange(medium.Count(n => n >= 10), 5, 25);
        var strong = Leaves(22);
        Assert.All(strong, n => Assert.True(n > 20));
        Assert.True(strong.Max() > strong.Min() * 1.3f);                       // but gusts
        Assert.True(Leaves(30).Average() > strong.Average() * 2);
    }

    [Fact]
    public void Cherries_lose_more_than_other_trees_in_a_gust()
    {
        int petals = Sum(Begun(new Land(default, BitKind.Petal), 15, 20), BitKind.Petal), leaves = Sum(Begun(Trees, 15, 20), BitKind.Leaf);
        Assert.True(petals > leaves * 2.5f);
    }

    // ------------------------------------------------------------ thrown by cars
    /// <summary>One tree and one bush on level ground.</summary>
    sealed class Garden(BitKind falls) : ILeafWorld
    {
        public static readonly Vector3 Tree = new(0, 0, 6), Bush = new(0, 30, .5f);
        public GroundPoint GroundAt(Vector2 p, float below) => new(0, Surface.Grass);
        public bool IsSolid(Vector3 p) => false;
        public Loose LooseAt(Vector2 p) => default;
        static void Near(Crown c, Vector2 around, float reach, List<Crown> into) { if (Vector2.Distance(new(c.At.X, c.At.Y), around) < reach) into.Add(c); }
        public void Crowns(Vector2 around, float reach, List<Crown> into) => Near(new(Tree, 3, 2, falls, 1, 2, 3, 4), around, reach, into);
        public void Bushes(Vector2 around, float reach, List<Crown> into) => Near(new(Bush, 1.2f, .5f, BitKind.Leaf, 1, 2, 3, 4), around, reach, into);
    }

    static Leaves Shaken(BitKind falls, float speed, float away = .5f)
    {
        var leaves = new Leaves(1000);
        leaves.Shake(new Garden(falls), Settings, new(away, 0, .5f), .9f, speed);
        return leaves;
    }

    [Fact]
    public void A_harder_hit_shakes_more_leaves_out_of_the_crown_and_none_when_the_trunk_is_elsewhere()
    {
        var soft = Shaken(BitKind.Leaf, 5);
        var hard = Shaken(BitKind.Leaf, 15);
        Assert.InRange(soft.Count, 20, hard.Count / 2);
        Assert.All(hard.All, b => Assert.True(Vector2.Distance(new(b.At.X, b.At.Y), default) <= 3 && b.At.Z is > 3.9f and < 8));
        Assert.Equal(0, Shaken(BitKind.Leaf, 1.5f).Count);
        Assert.Equal(0, Shaken(BitKind.Leaf, 15, 1.5f).Count);
    }

    [Theory, InlineData(BitKind.Petal), InlineData(BitKind.Needle)]
    public void A_cherry_loses_petals_and_a_cedar_needles(BitKind falls)
    {
        var shaken = Shaken(falls, 15);
        Assert.True(shaken.Count > Shaken(BitKind.Leaf, 15).Count);
        Assert.All(shaken.All, b => Assert.Equal(falls, b.Kind));
    }

    [Fact]
    public void The_wind_takes_shaken_leaves_along_and_without_wind_they_come_down_at_the_tree()
    {
        (float Far, float High) After(float wind)
        {
            var leaves = Shaken(BitKind.Leaf, 15);
            for (int i = 0; i < 240; i++) leaves.Move(new Garden(BitKind.Leaf), Settings, new(wind, 0), Eye, i * Leaves.Step);
            var thrown = leaves.All.Where(b => b.Number <= 250).ToArray();
            return (thrown.Average(b => b.At.X), thrown.Average(b => b.At.Z));
        }
        var (calm, windy) = (After(0), After(6));
        Assert.InRange(calm.Far, -1.5f, 1.5f);
        Assert.True(calm.High < .5f && windy.Far > 10, $"{calm} {windy}");
    }

    /// <summary>Drives a car of 3 by 1.5 m to the east, as far beside the bush as this, from 8 m before it to 8 m past it.</summary>
    static Leaves Through(float speed, float beside, Action<Leaves, float>? each = null)
    {
        var (leaves, world, half) = (new Leaves(1000), new Garden(BitKind.Leaf), new Vector3(1.5f, .75f, .8f));
        for (float x = -8; x < 8; x += speed * Leaves.Step)
        {
            var at = new Vector3(x, Garden.Bush.Y + beside, 0);
            leaves.Body = (at, half, 0);
            leaves.Brush(world, Settings, at, half, 0, new(speed, 0));
            each?.Invoke(leaves, x);
        }
        return leaves;
    }

    [Fact]
    public void A_car_throws_leaves_up_behind_itself_in_a_bush_and_more_when_it_is_faster()
    {
        Through(12, 0, (leaves, x) => { if (x < 0) Assert.Equal(0, leaves.Count); });
        int slow = Through(4, 0).Count, fast = Through(12, 0).Count;
        Assert.InRange(slow, 5, fast / 2);
        Assert.All(Through(12, 0).All, b => Assert.True(b.Velocity.Z > 0 && MathF.Abs(b.At.X) < 1.3f));
        Assert.InRange(Through(12, 0).All.Average(b => b.Velocity.X), 3, 9);              // they stay behind
        Assert.Equal(0, Through(12, 3).Count);
        Assert.Equal(0, Through(1, 0).Count);
    }

    [Fact]
    public void Shaking_a_tree_and_driving_through_a_bush_allocate_nothing()
    {
        var (leaves, world) = (new Leaves(2500), new Garden(BitKind.Leaf));
        void Throw()
        {
            leaves.Shake(world, Settings, new(.5f, 0, .5f), .9f, 15);
            leaves.LookAgain();
            leaves.Body = (Garden.Bush, Vector3.One, 0);
            leaves.Brush(world, Settings, Garden.Bush + new Vector3(.5f, 0, -.5f), new(1.5f, .75f, .8f), 0, new(12, 0));
        }
        Throw();
        Assert.Equal(0, Allocations.Least(Throw));
        Assert.True(leaves.Count > 100);
    }

    [Fact]
    public void Nothing_looks_large_right_before_the_eye()
    {
        var eye = new Vector3(0, 12, 2);                 // in line with a row of the trees
        var leaves = new Leaves(1000);
        var copies = new BitCopy[1000];
        int near = 0;
        for (int i = 0; i < 900; i++)
        {
            leaves.Move(Trees, Settings, new(32, 0), eye, i * Leaves.Step);
            var (n, _) = leaves.Write(copies, i * Leaves.Step, eye, new(0, 0, -5000), Vector3.One, 0);
            foreach (var c in copies.AsSpan(0, n))
            {
                float far = Vector3.Distance(new(c.Place.X, c.Place.Y, c.Place.Z), eye);
                if (far < 3.5f) near++;
                Assert.True(c.Place.W < far * .065f);
            }
        }
        Assert.True(near > 50);
    }

    [Fact]
    public void Only_a_storm_takes_twigs()
    {
        Assert.Equal(0, Sum(Begun(Trees, 19, 20), BitKind.Twig));
        Assert.InRange(Sum(Begun(Trees, 32, 20), BitKind.Twig), 60, 600);
    }

    [Fact]
    public void Only_what_is_near_flies()
    {
        BitKind[] In(Land land) => Begun(land, 32, 60).SelectMany(s => s.Keys).Distinct().Order().ToArray();
        Assert.Equal([], In(new(default)));                                              // neither trees nor dry ground
        Assert.Equal([BitKind.Dust], In(new(new(.35f, 1, 2, false))));                   // an open road
        Assert.Equal([BitKind.Petal, BitKind.Twig], In(new(default, BitKind.Petal)));
        Assert.Equal([BitKind.Paper], In(new(new(0, 0, 0, true))));
        Assert.InRange(Sum(Begun(new Land(new(0, 0, 0, true)), 32, 180), BitKind.Paper), 1, 8);        // and little of that
    }

    [Theory]
    [InlineData("crown_cherry_1_8", BitKind.Petal, "cherry_top"), InlineData("crown_ginkgo_1_12", BitKind.Leaf, "ginkgo_top"), InlineData("woods_1", BitKind.Leaf, "leaf"), InlineData("cedars", BitKind.Needle, "cedar")]
    public void What_falls_has_the_kind_and_the_color_of_its_tree(string piece, BitKind falls, string material) => Assert.Equal((falls, material), LeafSorts.Of(piece));

    [Fact]
    public void Dust_comes_from_dry_fields_and_sand_but_not_from_rice_or_woods()
    {
        float Dust(int kind, string crop = "")
        {
            var kinds = new float[LandLook.Values];
            Array.Fill(kinds, -1);
            if (kind >= 0) kinds[kind] = 1;
            return LeafSorts.OnLand(kinds, crop).Dust;
        }
        Assert.Equal(1, Dust(LandLook.Farm, "wheat"));
        Assert.Equal(1, Dust(1));
        foreach (float none in new[] { Dust(LandLook.Farm, "rice"), Dust(LandLook.Woods), Dust(LandLook.Rock), Dust(-1) }) Assert.Equal(0, none);
    }

    /// <summary>Loose ground up to a line, and a road beyond it.</summary>
    sealed class Verge : ILeafWorld
    {
        public GroundPoint GroundAt(Vector2 p, float below) => new(0, p.Y < 3 ? Surface.Grass : Surface.Road);
        public bool IsSolid(Vector3 p) => false;
        public Loose LooseAt(Vector2 p) => p.Y < 3 ? new(1, 1, 2, false) : default;
        public void Crowns(Vector2 around, float reach, List<Crown> into) { }
    }

    [Fact]
    public void No_puff_of_a_cloud_starts_on_the_road_beside_loose_ground()
    {
        var leaves = new Leaves(2500);
        var seen = new HashSet<uint>();
        for (int i = 0; i < 900; i++)
        {
            leaves.Move(new Verge(), Settings, new(0, 25), Eye, i * Leaves.Step);
            foreach (var b in leaves.All) if (seen.Add(b.Number)) Assert.True(b.At.Y < 3 + 25 * Leaves.Step, $"{b.At}");
        }
        Assert.True(seen.Count > 200);
    }

    [Fact]
    public void Nothing_loose_lies_on_a_paved_road_or_a_rock_face()
    {
        Assert.False(LeafSorts.Holds(new(0, Surface.Road)));
        Assert.False(LeafSorts.Holds(new(0, Surface.Grass, new(.5f, -.6f))));
        Assert.True(LeafSorts.Holds(new(0, Surface.Grass, new(.1f, .2f))));
        Assert.True(LeafSorts.Holds(new(0, Surface.Sidewalk)));                     // a dirt track
    }

    /// <summary>However the wind changes, nothing moves farther in a step than the faster of the winds takes it, and its speed changes little by little.</summary>
    [Fact]
    public void Nothing_jumps_when_the_wind_changes()
    {
        var leaves = new Leaves(1000);
        var land = new Land(new(1, 1, 2, false), BitKind.Leaf);
        var was = new Dictionary<uint, (Vector3 At, Vector3 Velocity)>();
        var winds = new Vector2[] { new(25, 0), new(0, -25), new(40, 0), new(-40, 0), new(3, 0), default };
        int seen = 0;
        for (int i = 0; i < 30 * 4 * winds.Length; i++)
        {
            leaves.Move(land, Settings, winds[i / 120], Eye, i * Leaves.Step);
            foreach (var b in leaves.All)
                if (was.TryGetValue(b.Number, out var w))
                {
                    seen++;
                    Assert.InRange(Vector3.Distance(b.At, w.At), 0, 50 * Leaves.Step);
                    Assert.InRange(new Vector2(b.Velocity.X - w.Velocity.X, b.Velocity.Y - w.Velocity.Y).Length(), 0, 12);
                }
            was = leaves.All.ToDictionary(b => b.Number, b => (b.At, b.Velocity));
        }
        Assert.True(seen > 20000);
    }

    [Fact]
    public void A_leaf_sinks_lies_for_a_while_and_gets_small_before_it_goes()
    {
        var leaves = new Leaves(1000);
        var sizes = new Dictionary<uint, List<float>>();
        var lay = new HashSet<uint>();
        var copies = new BitCopy[1000];
        for (int i = 0; i < 30 * 90; i++)
        {
            leaves.Move(Trees, Settings, new(3.6f, 0), Eye, i * Leaves.Step);
            foreach (var b in leaves.All) if (b.At.Z < .1f && b.Velocity == Vector3.Zero) lay.Add(b.Number);
            // the copies have no number, so each is found by its place. One that is too small has none
            var (n, _) = leaves.Write(copies, i * Leaves.Step, Eye, new(0, 0, -5000), Vector3.One, 0);
            foreach (var b in leaves.All)
            {
                float size = 0;
                for (int k = 0; k < n; k++) if (Vector3.Distance(new(copies[k].Place.X, copies[k].Place.Y, copies[k].Place.Z), b.At) < .001f) size = copies[k].Place.W;
                (sizes.TryGetValue(b.Number, out var l) ? l : sizes[b.Number] = new()).Add(size);
            }
        }
        Assert.InRange(lay.Count, 10, 40);
        var still = leaves.All.Select(b => b.Number).ToHashSet();
        foreach (var n in lay.Where(n => !still.Contains(n)).Take(8))
        {
            var l = sizes[n];
            Assert.All(l.Zip(l.Skip(1)), p => Assert.InRange(MathF.Abs(p.First - p.Second), 0, l.Max() * .2f));
            Assert.True(l[0] < l.Max() * .3f && l[^1] < l.Max() * .3f);
        }
    }

    [Fact]
    public void Nothing_flies_through_the_car_or_out_of_the_far_side_of_a_building()
    {
        var half = new Vector3(2, 1, 1.5f);
        for (float x = -6; x <= 6; x += .1f)
        {
            var at = Leaves.Beside(new(x, .3f, .8f), Vector3.Zero, half, 0, 1) / half;
            Assert.True(at.Length() > .98f);
        }
        Assert.Equal(new Vector3(9, 0, 1), Leaves.Beside(new(9, 0, 1), Vector3.Zero, half, 0, 1));
        // from the crowns west of the wall. What goes in is gone before it could come out again, 20 m farther
        var land = Trees;
        land.Wall = 20;
        var leaves = new Leaves(1000);
        var west = new HashSet<uint>();
        int went = 0;
        for (int i = 0; i < 300; i++)
        {
            leaves.Move(land, Settings, new(25, 0), Eye, i * Leaves.Step);
            foreach (var b in leaves.All)
            {
                if (b.At.X < 15) west.Add(b.Number);
                if (b.At.X > 20 && west.Contains(b.Number)) went++;
                if (west.Contains(b.Number)) Assert.True(b.At.X < 45);
            }
        }
        Assert.True(went > 20);
    }

    // ------------------------------------------------------------ on the ground
    /// <summary>A road along the trees that rises to the east, with a curb at its north side.</summary>
    sealed class Street(params BitKind[] falls) : ILeafWorld
    {
        public const float Rises = .1f, Curb = 14;
        public static float High(Vector2 p) => p.X * Rises + (p.Y > Curb ? .15f : 0);
        public GroundPoint GroundAt(Vector2 p, float below) => new(High(p), p.Y > Curb ? Surface.Sidewalk : Surface.Road, new(Rises, 0));
        public bool IsSolid(Vector3 p) => false;
        public Loose LooseAt(Vector2 p) => default;
        public void Crowns(Vector2 around, float reach, List<Crown> into)
        {
            for (int i = -40; i < 40; i++) if (falls.Length > 0 && Vector2.Distance(new(i * 9, 8), around) < reach) into.Add(new(new(i * 9, 8, High(new(i * 9, 8)) + 6), 3, 2, falls[0], 1, 2, 3, 4));
        }
    }
    static bool Lies((uint Number, BitKind Kind, Vector3 At, Vector3 Velocity) b) => MathF.Abs(b.At.Z - Street.High(new(b.At.X, b.At.Y)) - .03f) < .01f;

    /// <summary>A minute of wind: how many lie on the ground on average, how many of them move, and which part of the seconds has at least one that moves.</summary>
    static (float Lie, float Move, float Busy) Minute(float wind)
    {
        var leaves = new Leaves(2500);
        float lie = 0, move = 0;
        int busy = 0;
        for (int i = 0; i < 1800; i++)
        {
            leaves.Move(new Street(BitKind.Leaf), Ground, new(wind, 0), Eye, i * Leaves.Step);
            var down = leaves.All.Where(b => Lies(b) && Vector3.Distance(b.At, Eye) < 40).ToArray();
            int runs = down.Count(b => b.Velocity.Length() > .3f);
            (lie, move) = (lie + down.Length / 1800f, move + runs / 1800f);
            if (runs > 0) busy++;
        }
        return (lie, move, busy / 1800f);
    }

    [Fact]
    public void On_the_road_most_leaves_run_in_medium_wind_few_in_light_wind_and_strong_wind_lifts_them()
    {
        var (light, medium, strong) = (Minute(3.6f), Minute(9), Minute(24));
        Assert.InRange(light.Lie, 10, 80);
        Assert.InRange(light.Move, .02f, 2);
        Assert.True(light.Busy < .7f);
        Assert.True(medium.Move > light.Move * 4);
        Assert.InRange(medium.Lie, 10, 110);
        Assert.True(strong.Lie < medium.Lie / 2);
    }

    [Theory, InlineData(6), InlineData(8), InlineData(15)]
    public void In_one_gust_at_least_half_of_those_close_by_run(float wind)
    {
        var leaves = new Leaves(2500);
        var (near, ran) = (new HashSet<uint>(), new HashSet<uint>());
        for (int i = 0; i < 120; i++)
        {
            leaves.Move(new Street(BitKind.Leaf), Ground, new(wind, 0), Eye, i * Leaves.Step);
            foreach (var b in leaves.All.Where(b => Lies(b) && Vector3.Distance(b.At, Eye) < 25))
            {
                if (i == 5) near.Add(b.Number);
                if (b.Velocity.Length() > .3f) ran.Add(b.Number);
            }
        }
        Assert.True(near.Count > 20 && near.Count(ran.Contains) >= near.Count / 2);
    }

    [Fact]
    public void Strong_wind_lifts_what_lies_there()
    {
        var leaves = new Leaves(2500);
        for (int i = 0; i < 30; i++) leaves.Move(new Street(BitKind.Leaf), Ground, new(3, 0), Eye, i * Leaves.Step);
        var lay = leaves.All.Where(Lies).Select(b => b.Number).ToHashSet();
        for (int i = 30; i < 120; i++) leaves.Move(new Street(BitKind.Leaf), Ground, new(24, 0), Eye, i * Leaves.Step);
        var now = leaves.All.Where(b => lay.Contains(b.Number)).ToArray();
        Assert.True(now.Length > 40);
        Assert.True(now.Count(Lies) < now.Length * .3f);
    }

    [Fact]
    public void A_leaf_runs_a_short_way_and_rests_flat_on_the_slope_and_stops_at_a_curb()
    {
        var leaves = new Leaves(2500);
        var moved = new Dictionary<uint, List<bool>>();
        var copies = new BitCopy[2500];
        int flat = 0;
        // to the north, over the curb
        for (int i = 0; i < 900; i++)
        {
            leaves.Move(new Street(BitKind.Leaf), Ground, new(3, 8), Eye, i * Leaves.Step);
            foreach (var b in leaves.All)
            {
                float high = b.At.Z - Street.High(new(b.At.X, b.At.Y));
                Assert.True(high > -.16f || MathF.Abs(b.At.Y - Street.Curb) < 1);
                (moved.TryGetValue(b.Number, out var l) ? l : moved[b.Number] = new()).Add(b.Velocity.Length() > .3f);
            }
            var (n, _) = leaves.Write(copies, i * Leaves.Step, Eye, new(0, 0, -5000), Vector3.One, 0);
            foreach (var c in copies.AsSpan(0, n))
            {
                if (MathF.Abs(c.Place.Z - Street.High(new(c.Place.X, c.Place.Y)) - .03f) > .001f || i > 0) continue;
                flat++;
                var up = Vector3.Transform(Vector3.UnitZ, new Quaternion(c.Turn.X, c.Turn.Y, c.Turn.Z, c.Turn.W));
                Assert.True(Vector3.Dot(up, Vector3.Normalize(new(-Street.Rises, 0, 1))) > .9999f);
            }
        }
        Assert.True(flat > 20);
        // most of them ran and rested more than once
        Assert.True(moved.Values.Count(l => l.Zip(l.Skip(1)).Count(p => p.First != p.Second) >= 4) > 20);
        Assert.True(leaves.All.Count(b => Lies(b) && b.At.Y is > Street.Curb - 1.5f and < Street.Curb) > 5);
    }

    [Fact]
    public void Leaves_lie_there_before_anybody_comes_and_none_appears_close_by()
    {
        var leaves = new Leaves(2500);
        var known = new HashSet<uint>();
        var street = new Street(BitKind.Petal);
        int came = 0;
        for (int i = 0; i < 900; i++)
        {
            var eye = new Vector3(i * .5f - 200, 0, i * .05f - 18.5f);
            leaves.Move(street, Ground, default, eye, i * Leaves.Step);
            foreach (var b in leaves.All)
                if (known.Add(b.Number) && i > 0)
                {
                    came++;
                    Assert.True(Vector3.Distance(b.At, eye) > 60);
                }
        }
        Assert.True(came > 200);
        // and back: those that are still there are not doubled
        int near = leaves.Count;
        for (int i = 0; i < 40; i++) leaves.Move(street, Ground, default, new(250 - i % 2 * 5, 0, 26.5f), 30 + i * Leaves.Step);
        Assert.InRange(leaves.Count, near * .9f, near * 1.1f);
    }

    [Fact]
    public void Nothing_lies_where_no_tree_loses_leaves()
    {
        var leaves = new Leaves(2500);
        for (int i = 0; i < 60; i++) leaves.Move(new Street(), Ground, new(3.6f, 0), Eye, i * Leaves.Step);
        Assert.Equal(0, leaves.Count);
    }
}
