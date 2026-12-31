using System.Numerics;
using CarPhysics;
using CityCelTest;
using Damage;
using Xunit;

/// <summary>What hits leave on a car, on a box with the sizes of the small car, and what the physics says about a hit.</summary>
public sealed class DamageTests
{
    static readonly CarForm Form = new(3, 1.48f, .89f, 1.55f, .98f, -.95f, .62f, .29f, .21f, .87f, 1.40f, .61f);
    static readonly CarBody Box = new(Form, Faces(new(-1.5f, -.74f, .2f), new(1.5f, .74f, .9f)), []);

    static Face[] Faces(Vector3 a, Vector3 b)
    {
        var all = new List<Face>();
        void Quad(Vector3 p, Vector3 q, Vector3 r, Vector3 s)
        {
            var n = Vector3.Normalize(Vector3.Cross(q - p, r - p));
            all.Add(new(p, q, r, n, n, n, 0, Stuff.Paint));
            all.Add(new(p, r, s, n, n, n, 0, Stuff.Paint));
        }
        Vector3 At(int x, int y, int z) => new(x == 0 ? a.X : b.X, y == 0 ? a.Y : b.Y, z == 0 ? a.Z : b.Z);
        Quad(At(1, 0, 0), At(1, 1, 0), At(1, 1, 1), At(1, 0, 1));
        Quad(At(0, 1, 0), At(0, 0, 0), At(0, 0, 1), At(0, 1, 1));
        Quad(At(1, 1, 0), At(0, 1, 0), At(0, 1, 1), At(1, 1, 1));
        Quad(At(0, 0, 0), At(1, 0, 0), At(1, 0, 1), At(0, 0, 1));
        Quad(At(0, 0, 1), At(1, 0, 1), At(1, 1, 1), At(0, 1, 1));
        return [.. all];
    }

    static Hit Post(float y, float speed = 10) => new(new(1.5f, y, .5f), -Vector3.UnitX, speed, .2f);
    static readonly Hit Side = new(new(0, .74f, .5f), -Vector3.UnitY, 10, 1.4f, .75f);

    static CarDamage After(params Hit[] hits)
    {
        var car = new CarDamage(Box);
        foreach (var h in hits) car.Take(h);
        return car;
    }

    /// <summary>How far the front has moved back at most, around this place across the car.</summary>
    static float Dent(CarDamage car, float y) => Enumerable.Range(0, Box.Rest.Length).Where(i => Box.Rest[i].X > 1.49f && MathF.Abs(Box.Rest[i].Y - y) < .12f).Max(i => Box.Rest[i].X - car.Now[i].X);

    [Fact]
    public void A_dent_is_where_the_hit_was()
    {
        var car = After(Post(.3f));
        Assert.InRange(Dent(car, .3f), .1f, .5f);
        Assert.InRange(Dent(car, -.6f), -.01f, .01f);
    }

    [Fact]
    public void Every_hit_makes_it_worse_and_none_goes_through_the_car()
    {
        var car = new CarDamage(Box);
        float deep = 0, condition = 100;
        for (int i = 0; i < 4; i++)
        {
            car.Take(Post(.3f));
            Assert.True(Dent(car, .3f) > deep && car.Condition < condition, $"hit {i + 1}: {Dent(car, .3f)} after {deep}");
            (deep, condition) = (Dent(car, .3f), car.Condition);
        }
        for (int i = 0; i < 20; i++) car.Take(Post(.3f, 20));
        Assert.InRange(Dent(car, .3f), deep, .6f);
    }

    [Fact]
    public void The_same_hits_in_the_same_order_make_the_same_car()
    {
        var car = After(Post(.3f), Side);
        car.Repair(.5f);
        car.Take(Post(-.4f));
        var again = new CarDamage(Box, car.Events);
        Assert.Equal(car.Now, again.Now);
        Assert.Equal(car.Marks, again.Marks);
        Assert.Equal(car.Condition, again.Condition);
    }

    [Fact]
    public void A_repair_takes_back_its_share_and_a_full_one_everything()
    {
        var car = After(Post(.3f), Side);
        float deep = Dent(car, .3f), condition = car.Condition;
        car.Repair(.5f);
        Assert.Equal((100 + condition) / 2, car.Condition, 3);
        Assert.InRange(Dent(car, .3f), deep * .3f, deep * .7f);
        car.Repair(1);
        Assert.Equal(Box.Rest, car.Now);
        Assert.Empty(car.Marks);
        Assert.Equal(100, car.Condition);
    }

    [Fact]
    public void The_streaks_of_a_post_run_across_the_front_and_along_the_hood()
    {
        var car = After(Post(.3f));
        Vector3 front = default, hood = default;                     // how long the edges of the marks are, along each axis
        foreach (var m in car.Marks.Where(m => m.Tone == Tone.Bare))
        {
            Vector3 At(Vector2 share) { Vector3 a = Corner(0), b = Corner(1), c = Corner(2); return a + (b - a) * share.X + (c - a) * share.Y; }
            Vector3 Corner(int k) => Box.Rest[Box.Corners[m.Triangle * 3 + k]];
            var long1 = Vector3.Abs(At(m.B) - At(m.A)) + Vector3.Abs(At(m.C) - At(m.B)) + Vector3.Abs(At(m.A) - At(m.C));
            if (Box.FaceNormals[m.Triangle].X > .9f) front += long1;
            if (Box.FaceNormals[m.Triangle].Z > .9f) hood += long1;
        }
        Assert.True(front.Y > front.Z * 1.5f, $"front {front}");
        Assert.True(hood.X > hood.Y * 1.5f, $"hood {hood}");
    }

    /// <summary>One that belongs to nothing still counts as the place that a hit touches first.</summary>
    [Fact]
    public void Every_corner_belongs_to_a_triangle() =>
        Assert.All(new[] { Box, Mirrors }, body => Assert.Equal(Enumerable.Range(0, body.Rest.Length), body.Corners.Distinct().Order()));

    [Fact]
    public void A_nudge_leaves_nothing()
    {
        var car = After(Post(0, 2));
        Assert.Equal(Box.Rest, car.Now);
        Assert.Empty(car.Events);
    }

    // ---- what the physics says
    sealed class Level(Func<Vector2, float, Vector2> push) : IWorld
    {
        public Vector2 PushOut(Vector2 c, float r) => push(c, r);
        public (float, Surface) GroundAt(Vector2 point) => (0, Surface.Road);
    }

    static Blow Drive(Func<Vector2, float, Vector2> push, Movables? things = null)
    {
        var blows = new List<Blow>();
        var car = new Car(CarValues.Parse(Recording.Read("cars", "kei.txt")), new Level(push), Handling.Parse(Recording.Read("handling.txt"))) { Things = things, Struck = blows.Add };
        car.Place(default, 0);
        for (int i = 0; i < 480; i++) car.Advance(new(1, 0), Car.Step);
        return blows.DefaultIfEmpty().MaxBy(b => b.Speed);
    }

    [Fact]
    public void A_wall_ahead_is_wide_and_a_post_is_not()
    {
        var wall = Drive((c, r) => c.X + r > 12 ? new(12 - c.X - r, 0) : default);
        Assert.True(wall.Speed > 5 && wall.Wide > 5 && wall.Way.X < -.99f, $"{wall}");
        Assert.InRange(wall.At.X, 1.3f, 1.7f);
        Vector2 post = new(12, .1f);
        var thin = Drive((c, r) => (c - post).Length() is var far && far < r + .12f ? Vector2.Normalize(c - post) * (r + .12f - far) : default);
        Assert.True(thin.Speed > 5 && thin.Wide < .6f && thin.Way.X < -.8f, $"{thin}");
        Assert.InRange(thin.At.Y, 0, .3f);
    }

    /// <summary>The chips flew off beside the car, and the dent was on the wrong side, when it hit the end of a wall.</summary>
    [Theory]
    [InlineData(-1)]
    [InlineData(1)]
    public void The_end_of_a_wall_hits_the_side_of_the_front_that_it_covers(int side)
    {
        // from .15 m on the other side of the middle on, without an end
        var blow = Drive((c, r) => c.X + r > 12 && c.Y * side + r > -.15f ? new(12 - c.X - r, 0) : default);
        Assert.True(blow.Speed > 5 && blow.At.Y * side > 1, $"{blow}");
        On(blow, y => y * side is > -.3f and < .8f);
    }

    /// <summary>A post, a corner or the end of a wall, wherever and from whichever side it hits: the ends of what it touches may meet, but for the rounding.</summary>
    [Fact]
    public void Something_narrow_can_hit_anywhere()
    {
        var random = new Random(1);
        float Any(float most) => (random.NextSingle() * 2 - 1) * most;
        for (int i = 0; i < 100_000; i++)
        {
            float way = Any(MathF.PI);
            var (at, along) = new Blow(new(Any(4), Any(3), .5f), new(MathF.Cos(way), MathF.Sin(way), 0), 8, random.NextSingle() * 1.5f, 1).On(3.2f, 1.4f);
            Assert.InRange(at.X, -1.6f, 1.6f);
            Assert.InRange(at.Y, -.7f, .7f);
            Assert.InRange(along, 0, .8f);
        }
    }

    [Fact]
    public void A_car_that_is_hit_off_center_is_hit_on_itself()
    {
        var blow = Drive((_, _) => default, new Movables([new("car", new(12, .9f), 0, 0)], Things.Kinds));
        On(blow, y => y is > 0 and < .8f);
    }

    /// <summary>Both ends of the place on the kei are there, and at its front.</summary>
    static void On(Blow blow, Func<float, bool> there)
    {
        var kei = CarValues.Parse(Recording.Read("cars", "kei.txt"));
        var (at, along) = blow.On(kei.Length, kei.Width);
        Assert.True(along > .1f && at.X > 1.2f && there(at.Y - along) && there(at.Y + along), $"{at} {along} of {blow}");
    }

    /// <summary>Off a terrace with the right wheels first.</summary>
    static List<Blow> Off(float high, float edge = .5f)
    {
        var blows = new List<Blow>();
        var car = new Car(CarValues.Parse(Recording.Read("cars", "kei.txt")), new Terrace(p => p.X < 6 || p.Y > edge ? high : 0), Handling.Parse(Recording.Read("handling.txt"))) { Struck = blows.Add };
        car.Place(default, 0, high);
        for (int i = 0; i < 600; i++) car.Advance(new(1, 0), Car.Step);
        return blows;
    }

    [Fact]
    public void A_car_that_falls_on_its_roof_is_hit_there_and_one_that_falls_on_its_wheels_is_not()
    {
        var roof = Off(5).MaxBy(b => b.Speed);
        Assert.True(roof.Speed > 4 && roof.Way.Z < -.9f && roof.At.Z > 1.3f && roof.Slides is { } s && s.Length() > 3, $"{roof}");
        Assert.Empty(Off(1, 9));
    }

    [Fact]
    public void A_parked_car_that_is_pushed_off_a_terrace_is_hit_by_the_ground()
    {
        var falls = new List<Blow>();
        var things = new Movables([new("car", new(12, .4f), 3, 1.2f)], Things.Kinds) { Hurt = (_, b) => { if (b.Slides != null) falls.Add(b); } };
        var car = new Car(CarValues.Parse(Recording.Read("cars", "kei.txt")), new Terrace(p => p.X < 13 ? 3 : 0), Handling.Parse(Recording.Read("handling.txt"))) { Things = things };
        car.Place(default, 0, 3);
        for (int i = 0; i < 700; i++) car.Advance(new(i < 230 ? 1 : -1, 0), Car.Step);
        var side = falls.MaxBy(b => b.Speed);
        Assert.True(side.Speed > 4 && side.At.Y < -.6f && side.Way.Y > .6f, $"{side}");
    }

    [Fact]
    public void A_harder_fall_on_the_roof_dents_it_more_and_leaves_the_rest()
    {
        float Roof(float speed)
        {
            var car = After(new Hit(new(0, 0, .9f), -Vector3.UnitZ, speed, Slides: new(5, 0, 0)));
            Assert.All(Enumerable.Range(0, Box.Rest.Length).Where(i => Box.Rest[i].Z < .3f), i => Assert.Equal(Box.Rest[i], car.Now[i]));
            return Enumerable.Range(0, Box.Rest.Length).Max(i => Box.Rest[i].Z - car.Now[i].Z);
        }
        Assert.Equal(0, Roof(.4f));
        Assert.True(Roof(1.2f) > .01f && Roof(5) > 2 * Roof(1.2f), $"{Roof(1.2f)} {Roof(5)}");
    }

    sealed class Terrace(Func<Vector2, float> height) : IWorld
    {
        public Vector2 PushOut(Vector2 c, float r) => default;
        public (float, Surface) GroundAt(Vector2 point) => (height(point), Surface.Road);
    }

    [Fact]
    public void A_parked_car_hits_the_side_that_met_it()
    {
        // its middle is .9 m to the left, so it reaches only the left part of the front
        var blow = Drive((_, _) => default, new Movables([new("car", new(12, .9f), 0, 0)], Things.Kinds));
        Assert.True(blow.Speed > 3 && blow.Way.X < -.9f && blow.At.X > 1.2f, $"{blow}");
        Assert.InRange(blow.At.Y, .8f, 1);
        Assert.InRange(blow.Wide, 1.2f, 1.7f);
    }

    [Fact]
    public void The_parked_car_is_hit_too_and_so_is_the_one_that_it_is_pushed_into()
    {
        var things = new Movables([new("car", new(12, .9f), 0, 0), new("car", new(15.6f, .9f), 0, 0)], Things.Kinds);
        var blows = new List<(int Car, Blow Blow)>();
        things.Hurt = (car, blow) => blows.Add((car, blow));
        Drive((_, _) => default, things);
        var tail = blows.Where(b => b.Car == 0 && b.Blow.At.X < 0).MaxBy(b => b.Blow.Speed).Blow;
        Assert.True(tail.Speed > 3 && tail.Way.X > .9f && tail.At.X < -1.2f, $"{tail}");
        Assert.InRange(tail.At.Y, -1, -.8f);                        // the middle of the car that drove into it
        Assert.InRange(tail.Wide, 1.2f, 1.7f);
        var nose = blows.Where(b => b.Car == 0 && b.Blow.At.X > 0).MaxBy(b => b.Blow.Speed).Blow;
        var next = blows.Where(b => b.Car == 1).MaxBy(b => b.Blow.Speed).Blow;
        Assert.True(nose.Way.X < -.9f && next.Way.X > .9f && next.At.X < -1.2f && next.Speed > 1, $"{nose} {next}");
    }

    [Theory, InlineData(CarBody.Fine), InlineData(CarBody.Coarse)]
    public void The_cuts_leave_no_holes(float cell)
    {
        // boxes of the size of those on the truck, with corners that are nowhere on the grid
        foreach (var (at, size) in new[] { (new Vector3(-.85f, -.25f, .74f), .6f), (new(-1.46f, -.56f, .74f), .52f), (new(-1.38f, .11f, .74f), .46f), (new(-.21f, -.53f, .74f), .46f) })
        {
            var faces = Faces(at, at + new Vector3(size));
            var body = new CarBody(Form, faces, [], cell);
            float area = Enumerable.Range(0, body.Triangles).Sum(t => Vector3.Cross(Corner(t, 1) - Corner(t, 0), Corner(t, 2) - Corner(t, 0)).Length() / 2);
            Assert.Equal(5 * size * size, area, 3);                 // they have no bottom
            Vector3 Corner(int t, int k) => body.Rest[body.Corners[t * 3 + k]];
        }
    }

    /// <summary>The box with two mirrors, near the windshield.</summary>
    internal static readonly CarBody Mirrors = new(Form, [.. Faces(new(-1.5f, -.74f, .2f), new(1.5f, .74f, .9f)), .. Faces(new(.45f, .80f, .92f), new(.55f, 1.0f, 1.1f)), .. Faces(new(.45f, -1.0f, .92f), new(.55f, -.80f, 1.1f))], []);

    [Fact]
    public void A_mirror_droops_only_from_a_hit_close_to_it_or_a_very_hard_one()
    {
        float Loosest(Hit hit) { var car = new CarDamage(Mirrors); car.Take(hit); return Math.Max(car.Loose[(int)Part.LeftMirror], car.Loose[(int)Part.RightMirror]); }
        Hit Rear(float speed) => new(new(-1.5f, .2f, .5f), Vector3.UnitX, speed, 1.4f, .75f);
        Assert.InRange(Loosest(Rear(8.3f)), 0, .1f);
        Assert.InRange(Loosest(Rear(20)), .5f, 9);
        Assert.InRange(Loosest(new(new(.5f, .74f, .5f), -Vector3.UnitY, 8.3f, .2f)), .5f, 9);
    }

    [Fact]
    public void A_part_that_fell_off_comes_to_rest_on_the_road_and_the_car_pushes_it()
    {
        var things = new Movables(Things.Parts.Take(1), Things.Kinds);
        var thrown = new Movables.Thrown(0, new(.3f, 1.5f, .25f), 5.5f, default, new(9, 0, .4f), Quaternion.CreateFromAxisAngle(Vector3.UnitX, .3f), new(1, .5f, 2), new(2, 3, 1));
        Assert.Equal(thrown, Things.Thrown(name => Things.ToText(thrown).Split(' ').First(w => w.StartsWith(name + "="))[(name.Length + 1)..]));
        things.Throw(thrown);
        var road = new Level((_, _) => default);
        for (int i = 0; i < 480; i++) things.Step((float)Car.Step, road);
        var (at, _) = things.Place(0, default);
        Assert.True(!things.IsAwake(0) && at.X is > 9.2f and < 11.5f && MathF.Abs(at.Z) < .3f, $"{at}");
        Drive((_, _) => default, things);
        Assert.True(things.Place(0, default).At.X > at.X + 2, $"{at} {things.Place(0, default).At}");
    }

    [Fact]
    public void A_part_that_is_taken_away_sleeps_at_once_and_is_in_nobodys_way()
    {
        var things = new Movables(Things.Parts.Take(1), Things.Kinds);
        things.Throw(new(0, new(1, 1, .1f), 3, default, new(9, 0, .1f), Quaternion.Identity, default, default));
        for (int i = 0; i < 240; i++) things.Step((float)Car.Step, new Level((_, _) => default));
        Assert.False(things.IsAwake(0));
        things.Throw(new(0, new(.06f), 1, default, new(0, 0, Movables.Nowhere), Quaternion.Identity, default, default));
        Assert.False(things.IsAwake(0));
        Assert.True(things.Place(0, default).At.Z < -900);
    }

    [Fact]
    public void What_falls_off_is_off_until_it_is_repaired()
    {
        var car = new CarDamage(Mirrors);
        Assert.Empty(car.Off);
        for (int i = 0; i < 3; i++) car.Take(new(new(.5f, .74f, .5f), -Vector3.UnitY, 10, .2f));
        Assert.Equal([(int)Part.LeftMirror], car.Off);
        Assert.All(Enumerable.Range(0, Mirrors.Triangles), t => Assert.Equal(car.Gone(t), car.PieceOf(t) == (int)Part.LeftMirror));
        car.Repair(1);
        Assert.Empty(car.Off);
    }

    /// <summary>A side hit beside a wheel: 1 on the left.</summary>
    static Hit AtWheel(int side, float x, float speed = 14) => new(new(x, side * .74f, .5f), new(0, -side, 0), speed, 1.4f, .75f);

    static CarDamage Traffic(params Hit[] hits)
    {
        var car = new CarDamage(Box) { GivesUp = 50, Holds = 1.3f };
        foreach (var h in hits) car.Take(h);
        return car;
    }

    [Fact]
    public void A_car_of_the_traffic_is_a_wreck_after_enough_hits_and_the_driven_one_never()
    {
        var car = Traffic();
        int hits = 0;
        for (; !car.Wreck && hits < 50; hits++) car.Take(Post(.3f));
        Assert.InRange(hits, 2, 8);
        Assert.True(Traffic(Post(.3f, 30)).Wreck, "one very hard hit does it too");
        Assert.False(Traffic(Post(.3f)).Wreck);
        var driven = After([.. Enumerable.Repeat(AtWheel(1, .89f, 20), 12)]);
        Assert.Equal((0, false), (driven.Condition, driven.Wreck));
        Assert.DoesNotContain(driven.Off, p => p >= CarDamage.Wheel);
        car.Repair(1);
        Assert.False(car.Wreck);
    }

    [Theory, InlineData(1), InlineData(-1)]
    public void A_wreck_loses_the_wheels_on_the_side_of_the_hits_and_hangs_down_there(int side)
    {
        int wheel = side == 1 ? 0 : 1;
        int[] Lost(CarDamage c) => [.. c.Off.Where(p => p >= CarDamage.Wheel).Select(p => p - CarDamage.Wheel)];
        var car = Traffic([.. Enumerable.Repeat(AtWheel(side, .89f), 5)]);
        Assert.Equal([wheel], Lost(car));
        Assert.True(car.Lies.Sag.X * side < 0 && car.Lies.Sag.Y > 0 && car.Lies.Down > 0, $"{car.Lies}");
        for (int i = 0; i < 5; i++) car.Take(AtWheel(side, -.95f));
        Assert.Equal([wheel, wheel + 2], Lost(car));
        // as long as it can drive it has all of them, whatever they took
        var drives = new CarDamage(Box) { GivesUp = 1e-6f, Holds = 0 };
        drives.Take(AtWheel(side, .89f, 5));
        Assert.Empty(Lost(drives));
        Assert.Equal((default, 0), drives.Lies);
    }
}
