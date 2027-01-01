using System.Numerics;
using CarPhysics;
using CityCelTest;
using Xunit;
using Xunit.Abstractions;

/// <summary>A wheel never shows through the body above it.</summary>
public sealed class WheelWellTests(ITestOutputHelper output)
{
    static readonly Handling Rules = Handling.Parse(Recording.Read("handling.txt"));
    static CarValues Read(string name) => CarValues.Parse(Recording.Read("cars", name + ".txt"));

    /// <summary>Waves across the road, on the second half with the left side half a wave ahead, a drop after them, and then a wall.</summary>
    sealed class Course(float high) : IWorld
    {
        const float Waves = 48, Long = 8, Wall = 90;
        public Vector2 PushOut(Vector2 c, float r) => c.X + r > Wall ? new(Wall - c.X - r, 0) : default;
        public (float, Surface) GroundAt(Vector2 p) => (High(p), Surface.Road);
        public GroundPoint GroundAt(Vector2 p, float below) => new(High(p), Surface.Road, new((High(p + new Vector2(.01f, 0)) - High(p - new Vector2(.01f, 0))) / .02f, 0));
        float High(Vector2 p) => p.X is < 0 or > Waves ? 0 : high * (1 - MathF.Cos((p.X / Long + (p.X > Waves / 2 && p.Y > 0 ? .5f : 0)) * MathF.Tau)) + p.X / Waves;
    }

    sealed class Level : IWorld
    {
        public Vector2 PushOut(Vector2 c, float r) => default;
        public (float, Surface) GroundAt(Vector2 p) => (0, Surface.Road);
    }

    [Theory]
    [InlineData("kei")]
    [InlineData("sports")]
    [InlineData("offroad")]
    [InlineData("van")]
    [InlineData("storm")]
    [InlineData("super")]
    [InlineData("oldhatch")]
    public void Over_waves_off_a_drop_and_into_a_wall_the_wheels_stay_in_their_wells(string name)
    {
        var v = Read(name);
        float most = 0, along = 0, pressed = 0;
        foreach (float speed in new[] { 6f, 12, 18 })
        foreach (var sag in new Vector2[] { default, new(.05f, .055f) })               // of a damaged car
        {
            var car = new Car(v, new Course(.35f), Rules);
            car.Place(new(-30, 0), 0);
            for (int i = 0; i < 120 * 20; i++)
            {
                car.Advance(new(Math.Clamp(speed - car.Latest.Speed, -1, 1), 0), Car.Step);
                var s = car.Latest;
                s = s with { Pitch = s.Pitch + sag.X, Roll = s.Roll + sag.Y };
                var body = s.Drawn(v);
                var back = Matrix4x4.Transpose(Matrix4x4.CreateRotationX(body.Roll) * Matrix4x4.CreateRotationY(body.Pitch) * Matrix4x4.CreateRotationZ(s.Heading));
                for (int w = 0; w < 4; w++)
                {
                    var hub = Vector3.Transform(s.Wheel(w, v).Center - new Vector3(s.Position, body.Height), back);
                    most = Math.Max(most, hub.Z - v.WheelRadius);
                    along = Math.Max(along, MathF.Abs(hub.X - (w < 2 ? v.Wheelbase : -v.Wheelbase) / 2 - v.AxlesAhead));
                }
                pressed = Math.Max(pressed, Math.Max(body.Height - s.Height, MathF.Abs(body.Pitch - s.Pitch)));
            }
        }
        output.WriteLine($"{name}: up {most:0.000}, along {along:0.000} m, the body drawn otherwise by up to {pressed:0.00}");
        Assert.True(pressed > .02f, "no wheel came to the top");
        Assert.InRange(most, 0, CarState.WheelRoom + .001f);
        Assert.InRange(along, 0, .001f);
    }

    /// <summary>A road along y with a ramp under one side, and beside it a bank down to a field.</summary>
    sealed class Bank(float steep, float high, float ramp) : IWorld
    {
        public Vector2 PushOut(Vector2 c, float r) => default;
        float High(Vector2 p) => p.X > 4 ? Math.Max((4 - p.X) * steep, -high) : p.X > 0 && p.Y is > 0 and < 8 ? p.Y * ramp : 0;
        public (float, Surface) GroundAt(Vector2 p) => (High(p), Surface.Grass);
        public GroundPoint GroundAt(Vector2 p, float below) => new(High(p), Surface.Grass,
            new((High(p + new Vector2(.01f, 0)) - High(p - new Vector2(.01f, 0))) / .02f, (High(p + new Vector2(0, .01f)) - High(p - new Vector2(0, .01f))) / .02f));
    }

    /// <summary>One that rolled down a bank stood on its wheels at its foot, while its body was drawn rolled over and its wheels meters beside it (issue 83).</summary>
    [Theory]
    [InlineData("kei")]
    [InlineData("sports")]
    [InlineData("offroad")]
    [InlineData("van")]
    [InlineData("storm")]
    [InlineData("super")]
    [InlineData("oldhatch")]
    public void Down_a_bank_and_over_the_wheels_stay_in_their_wells_and_the_body_where_it_is(string name)
    {
        var v = Read(name);
        float beside = 0, along = 0, up = 0, down = 0, other = 0;
        int over = 0;
        foreach (float steep in new[] { 2f, 4 })
        foreach (float ramp in new[] { 0, .5f })
        foreach (float speed in new[] { 12f, 20, 28, 36 })
        foreach (float turn in new[] { .9f, 1.3f })
        {
            var car = new Car(v, new Bank(steep, 8, ramp), Rules);
            car.Place(new Vector2(1, 0) - new Vector2(MathF.Cos(turn), MathF.Sin(turn)) * speed * 6, turn);
            for (int i = 0; i < 120 * 14; i++)
            {
                car.Advance(new(Math.Clamp(speed - car.Latest.Speed, -1, 1), car.Latest.Position.Y > 0 ? 1 : 0), Car.Step);
                var s = car.Latest;
                var body = s.Drawn(v);
                if (MathF.Cos(s.Pitch) * MathF.Cos(s.Roll) < .5f) over++;
                other = Math.Max(other, Math.Max(MathF.Abs(body.Height - s.Height), Math.Max(MathF.Abs(body.Pitch - s.Pitch), MathF.Abs(body.Roll - s.Roll))));
                var back = Matrix4x4.Transpose(Matrix4x4.CreateRotationX(body.Roll) * Matrix4x4.CreateRotationY(body.Pitch) * Matrix4x4.CreateRotationZ(s.Heading));
                for (int w = 0; w < 4; w++)
                {
                    var hub = Vector3.Transform(s.Wheel(w, v).Center - new Vector3(s.Position, body.Height), back)
                        - new Vector3((w < 2 ? v.Wheelbase : -v.Wheelbase) / 2 + v.AxlesAhead, w % 2 == 0 ? v.Track / 2 : -v.Track / 2, v.WheelRadius);
                    (beside, along) = (Math.Max(beside, MathF.Abs(hub.Y)), Math.Max(along, MathF.Abs(hub.X)));
                    (up, down) = (Math.Max(up, hub.Z), Math.Max(down, -hub.Z));
                }
            }
        }
        output.WriteLine($"{name}: {over} steps on a side or the roof, a wheel up to {beside:0.000} m beside its well, {along:0.000} along, {up:0.000} up, {down:0.000} down, the body drawn otherwise by {other:0.00}");
        Assert.True(over > 100, "none tipped over");
        Assert.InRange(other, 0, .3f);
        Assert.InRange(beside, 0, CarState.WheelAside + .001f);
        Assert.InRange(along, 0, .001f);
        Assert.InRange(up, 0, CarState.WheelRoom + .001f);
        Assert.InRange(down, 0, v.WheelDrop + .001f);
    }

    [Fact]
    public void In_normal_driving_the_body_is_drawn_where_it_is()
    {
        foreach (string name in new[] { "kei", "sports", "offroad", "van", "storm", "super", "oldhatch" })
        {
            var v = Read(name);
            var car = new Car(v, new Level(), Rules);
            car.Place(default, 0);
            for (int i = 0; i < 120 * 12; i++)
            {
                car.Advance(new(i < 600 ? 1 : i < 1100 ? .3f : -1, i is > 600 and < 900 ? .4f : 0), Car.Step);
                Assert.Equal(car.Latest, car.Latest.Drawn(v));
            }
        }
    }

    [Theory]
    [InlineData("car")]
    [InlineData("taxi")]
    [InlineData("truck")]
    [InlineData("carbody_boxtruck")]
    public void The_wheels_of_a_car_that_is_hit_stay_in_their_wells(string kind)
    {
        float most = 0, leans = 0;
        foreach (float kmh in new[] { 40f, 90 })
            foreach (float turn in new[] { 0, MathF.PI / 2, MathF.PI })
            {
                var car = new Car(Read("kei"), new Level(), Rules);
                car.Place(default, 0);
                while (car.Latest.Speed * 3.6f < kmh) car.Advance(new(1, 0), Car.Step);
                var things = new Movables([new(kind, new(car.Latest.InWorld.X + 5, 0), 0, turn)], Things.Kinds);
                car.Things = things;
                for (int i = 0; i < 360; i++)
                {
                    car.Advance(default, Car.Step);
                    var ((at, stands), (body, leaning)) = (things.Place(0, default), things.Leaning(0, default, 1, new(.05f, .055f)));      // and it sags from damage
                    leans = Math.Max(leans, things.Lean(0).Length());
                    foreach (var w in things.Kind(0).Wheels)
                    {
                        var hub = w with { Z = things.Kind(0).WheelRadius };
                        var off = Vector3.Transform(at + Vector3.Transform(hub, stands) - body, Quaternion.Inverse(leaning)) - hub;
                        most = Math.Max(most, Math.Max(off.Z, MathF.Abs(off.X)));
                    }
                }
            }
        output.WriteLine($"{kind}: leans up to {leans * 57.3f:0.0} degrees, a wheel off by {most:0.000} m");
        Assert.True(leans > .1f);
        Assert.InRange(most, 0, CarState.WheelRoom + .005f);
    }

    /// <summary>With a tire at the top of its room, the body still has something above its outer edge: the lip of the well.</summary>
    [Fact]
    public void Every_model_has_that_room_in_its_wells()
    {
        foreach (string name in new[] { "kei", "sports", "offroad", "van", "storm", "super", "oldhatch" })
        {
            var v = Read(name);
            Check(v.Body, v.Wheel, v.WheelRadius, [new(v.Wheelbase / 2 + v.AxlesAhead, v.Track / 2, 0), new(-v.Wheelbase / 2 + v.AxlesAhead, v.Track / 2, 0)]);
        }
        foreach (var k in Traffic.CarKind.All) Check(k.Model, k.Wheel, k.Radius, k.Body.Wheels);

        void Check(string body, string wheel, float radius, Vector3[] at)
        {
            var car = Corners(body);
            float half = Corners(wheel).Where(c => c.Z > radius * .95f).Max(c => c.Y);             // of the tire's width, near its top
            foreach (var w in at.Where(w => w.Y > 0))
            {
                float lip = Highest(car, new(w.X, w.Y + half - .015f), 2 * radius + .2f) - 2 * radius;
                output.WriteLine($"{body}, axle at {w.X:0.00}: the lip ends {lip:0.000} m above the tire, which is {half:0.000} m wide on each side");
                Assert.True(lip >= CarState.WheelRoom, $"{body}: only {lip:0.000} m");
            }
        }
    }

    /// <summary>Three for each triangle of a model, as CelModel reads it.</summary>
    static Vector3[] Corners(string model)
    {
        using var r = new BinaryReader(File.OpenRead(Path.Combine(AppContext.BaseDirectory, model + ".mesh")));
        int corners = r.ReadInt32(), indices = r.ReadInt32();
        r.ReadBytes(4 + 24);
        var at = new Vector3[corners];
        for (int i = 0; i < corners; i++)
        {
            at[i] = new(r.ReadSingle(), r.ReadSingle(), r.ReadSingle());
            r.ReadBytes(12);
        }
        return Enumerable.Range(0, indices).Select(_ => at[r.ReadInt32()]).ToArray();
    }

    /// <summary>The highest place of a model over a point, below a limit.</summary>
    static float Highest(Vector3[] corners, Vector2 p, float below)
    {
        float high = 0;
        for (int t = 0; t < corners.Length; t += 3)
        {
            var (a, b, c) = (corners[t], corners[t + 1], corners[t + 2]);
            float d = (b.X - a.X) * (c.Y - a.Y) - (c.X - a.X) * (b.Y - a.Y);
            if (MathF.Abs(d) < 1e-9f) continue;
            float s = ((p.X - a.X) * (c.Y - a.Y) - (c.X - a.X) * (p.Y - a.Y)) / d, u = ((b.X - a.X) * (p.Y - a.Y) - (p.X - a.X) * (b.Y - a.Y)) / d;
            if (s >= 0 && u >= 0 && s + u <= 1 && a.Z + s * (b.Z - a.Z) + u * (c.Z - a.Z) is var z && z < below) high = Math.Max(high, z);
        }
        return high;
    }
}
