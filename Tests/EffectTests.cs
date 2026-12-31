using System.Numerics;
using CarPhysics;
using Effects;
using Xunit;

public class EffectTests
{
    static readonly CarValues Kei = CarValues.Parse(File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "cars", "kei.txt")));
    static readonly Handling World = Handling.Parse(File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "handling.txt")));
    static readonly EffectSettings Settings = EffectSettings.Parse(File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "effects.txt")));

    /// <summary>An eye that no puff is close to.</summary>
    static readonly Vector3 Above = new(0, 0, 50);

    /// <summary>Level ground that can sink away under the car.</summary>
    sealed class Level : IWorld
    {
        public float Height;
        public Surface Surface;
        public float Wall = float.MaxValue;                 // to the east
        public Vector2 PushOut(Vector2 c, float r) => c.X + r > Wall ? new(Wall - c.X - r, 0) : Vector2.Zero;
        public (float, Surface) GroundAt(Vector2 p) => (Height, Surface);
    }

    /// <summary>The strongest mark and smoke of any wheel in part of a drive, and what was laid.</summary>
    sealed record Seen(float Mark, float Smoke, CarEffects Effects, CarState End);

    static Seen Drive(Func<double, DriverInput> input, double seconds, double from = 0, int fps = 60, Level? world = null, Action<double, Car>? each = null)
    {
        var car = new Car(Kei, world ?? new Level(), World);
        car.Place(Vector2.Zero, 0);
        var effects = new CarEffects(Settings);
        float mark = 0, smoke = 0;
        int steps = 0;
        car.Stepped = c =>
        {
            effects.Step(c);
            double t = ++steps * Car.Step;
            each?.Invoke(t, c);
            if (t <= from) return;
            foreach (var w in c.Contacts)
            {
                mark = Math.Max(mark, CarEffects.MarkStrength(w, 1));
                smoke = Math.Max(smoke, CarEffects.SmokeStrength(w, Settings.SmokeFrom));
            }
        };
        for (int i = 0; i < Math.Round(seconds * fps); i++) car.Advance(input((double)i / fps), 1.0 / fps);
        return new(mark, smoke, effects, car.State);
    }

    static Seen Drop(float height)
    {
        var world = new Level { Height = height };
        return Drive(_ => default, 1.5, world: world, each: (_, _) => world.Height = 0);
    }

    [Fact]
    public void A_harder_landing_leaves_a_stronger_mark()
    {
        float low = Drop(.4f).Mark, middle = Drop(.7f).Mark, high = Drop(1.1f).Mark;
        Assert.True(low > .05f && middle > low + .1f && high > middle + .1f, $"{low}, {middle}, {high}");
        Assert.Equal(0, Drop(0).Mark);
    }

    [Fact]
    public void A_wheel_in_the_air_leaves_nothing_and_breaks_the_line()
    {
        var world = new Level();
        int laid = -1, inAir = 0;
        // sliding on the ground, then the ground is gone for a moment
        var seen = Drive(t => new(t < 4.6 ? 1 : 0, t < 4.6 ? 0 : 1), 6.5, world: world, each: (t, c) =>
        {
            if (t > 5.4) world.Height = -.6f;
            bool air = true;
            foreach (var w in c.Contacts)
            {
                air &= !w.Touches;
                if (!w.Touches) Assert.Equal(0, CarEffects.MarkStrength(w, 1));
            }
            if (air) inAir++;
        });
        Assert.True(inAir > 10, $"in the air for {inAir} steps");
        // no piece spans the gap: every piece is short, and lies at one height
        var v = seen.Effects.Marks.Vertices;
        laid = seen.Effects.Marks.Laid;
        Assert.True(laid > 20);
        bool above = false, below = false;
        for (int i = 0; i < laid; i++)
        {
            Assert.Equal(v[i * 4].Position.Z, v[i * 4 + 2].Position.Z);
            Assert.True(Vector3.Distance(v[i * 4].Position, v[i * 4 + 2].Position) < .6f);
            above |= v[i * 4].Position.Z == 0;
            below |= v[i * 4].Position.Z < 0;
        }
        Assert.True(above && below);
    }

    [Fact]
    public void Hard_stops_and_slides_mark_but_calm_driving_does_not()
    {
        Assert.True(Drive(t => new(t < 4.6 ? 1 : -1, 0), 6, 4.7).Mark > .1f, "hard stop");
        Assert.True(Drive(t => new(t < 4.6 ? 1 : 0, t < 4.6 ? 0 : 1), 6, 4.7).Mark > .3f, "off the gas in a turn");
        Assert.Equal(0, Drive(t => new(t < 4.6 ? 1 : .5f, 0), 8, 5).Mark);                                  // cruising
        Assert.Equal(0, Drive(t => new(t < 1.8 ? 1 : .25f, t < 2.2 ? 0 : .3f), 4, 2.1).Mark);               // a gentle corner
        Assert.Equal(0, Drive(t => new(t < 4.6 ? 1 : t < 5 ? 0 : -.35f, 0), 7, 4.9).Mark);                  // gentle braking
    }

    [Fact]
    public void Smoke_starts_later_than_marks()
    {
        WheelContact Sliding(float speed, Surface surface = Surface.Road) => new(Vector2.Zero, 0, surface, Vector2.UnitX, 1, speed, 0);
        float marks = 0, smokes = 0;
        for (float s = 0; s < 12; s += .1f)
        {
            if (marks == 0 && CarEffects.MarkStrength(Sliding(s), 1) > 0) marks = s;
            if (smokes == 0 && CarEffects.SmokeStrength(Sliding(s), Settings.SmokeFrom) > 0) smokes = s;
        }
        Assert.True(marks > 0 && smokes > marks * 2, $"marks from {marks} m/s, smoke from {smokes}");
        Assert.Equal(0, CarEffects.SmokeStrength(Sliding(20, Surface.Grass), Settings.SmokeFrom));
        var slide = Drive(t => new(t < 12 ? 1 : 0, t < 12 ? 0 : 1), 14, 12);
        Assert.True(slide.Smoke > .1f && slide.Smoke < slide.Mark);
    }

    [Theory]
    [InlineData(30)]
    [InlineData(144)]
    public void Frame_rate_does_not_change_the_marks(int fps)
    {
        // whole seconds only, which every frame rate hits exactly
        static DriverInput Lap(double t) => new(t < 5 ? 1 : 0, t < 5 ? 0 : 1);
        Marks a = Drive(Lap, 7, fps: 60).Effects.Marks, b = Drive(Lap, 7, fps: fps).Effects.Marks;
        Assert.True(a.Laid > 50);
        Assert.Equal(a.Laid, b.Laid);
        for (int i = 0; i < a.Laid * 4; i++)
        {
            Assert.True(Vector3.Distance(a.Vertices[i].Position, b.Vertices[i].Position) < .02f);
            Assert.Equal(a.Vertices[i].Info.X, b.Vertices[i].Info.X, .01f);
        }
    }

    [Fact]
    public void A_line_has_no_jumps_in_strength()
    {
        // hits of single steps, as from a curb
        var marks = new Marks(64);
        for (int i = 0; i < 40; i++) marks.Add(0, new(new(i * .13f, 0), 0, Surface.Road, Vector2.UnitX, 1, 5, 0), .13f, i is 10 or 12 or 15 ? .8f : 0, i);
        Assert.True(marks.Laid > 3);
        for (int i = 0; i + 1 < marks.Laid; i++)
        {
            Assert.Equal(marks.Vertices[i * 4 + 2].Position, marks.Vertices[i * 4 + 4].Position);
            Assert.Equal(marks.Vertices[i * 4 + 2].Info.X, marks.Vertices[i * 4 + 4].Info.X);
        }
        Assert.Equal(0, marks.Vertices[0].Info.X);
        // and it fades out over a distance
        float length = marks.Vertices[(marks.Laid - 1) * 4 + 2].Position.X - marks.Vertices[0].Position.X;
        Assert.InRange(length, 1, 1.6f);
        Assert.Equal(0, marks.Vertices[(marks.Laid - 1) * 4 + 2].Info.X);
    }

    [Fact]
    public void A_line_cut_off_by_a_jump_ends_in_a_tip()
    {
        var marks = new Marks(64);
        for (int i = 0; i < 20; i++) marks.Add(0, new(new(i * .13f, 0), 0, Surface.Road, Vector2.UnitX, i < 15 ? 1 : 0, 5, 0), .13f, i < 15 ? .8f : 0, i);
        var end = marks.Vertices[(marks.Laid - 1) * 4 + 2];
        Assert.Equal(0, end.Info.X);
        Assert.InRange(end.Position.X, 14 * .13f + .1f, 14 * .13f + .4f);
    }

    [Fact]
    public void A_line_goes_on_at_a_step_in_the_ground()
    {
        var marks = new Marks(64);
        for (int i = 0; i < 30; i++) marks.Add(0, new(new(i * .13f, 0), i < 15 ? 0 : .14f, Surface.Road, Vector2.UnitX, 1, 5, 0), .13f, i < 20 ? .8f : 0, i);
        int steps = 0;
        for (int i = 0; i < marks.Laid; i++)
        {
            var v = marks.Vertices;
            Assert.Equal(v[i * 4].Position.Z, v[i * 4 + 2].Position.Z);             // never a ramp
            if (i == 0) continue;
            Assert.Equal(v[i * 4 - 2].Position.X, v[i * 4].Position.X);
            Assert.Equal(v[i * 4 - 2].Info.X, v[i * 4].Info.X);
            if (v[i * 4 - 2].Position.Z != v[i * 4].Position.Z) steps++;
        }
        Assert.Equal(1, steps);
    }

    [Fact]
    public void The_oldest_marks_make_room_for_new_ones()
    {
        var marks = new Marks(8);
        for (int i = 0; i < 100; i++) marks.Add(0, new(new(i * .1f, 0), 0, Surface.Road, Vector2.UnitX, 1, 5, 0), .13f, 1, i);
        Assert.True(marks.Laid > 16);
        var numbers = Enumerable.Range(0, 8).Select(i => (int)marks.Vertices[i * 4].Info.Z).Order().ToArray();
        // the newest piece is only begun, and still shows the one it will replace
        Assert.All(numbers, n => Assert.InRange(n, marks.Laid - 9, marks.Laid - 1));
        Assert.Equal(8, marks.Changed() is var (first, last) ? last - first + (marks.Laid - last) : 0);
    }

    [Theory]
    [InlineData(0, 1)]
    [InlineData(1, 0)]
    public void Amounts_of_zero_make_no_puffs(float smoke, float exhaust)
    {
        var settings = EffectSettings.Parse(File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "effects.txt")));
        (settings.SmokeAmount, settings.ExhaustAmount) = (smoke, exhaust);
        var car = new Car(Kei, new Level(), World);
        car.Place(Vector2.Zero, 0);
        var effects = new CarEffects(settings);
        car.Stepped = effects.Step;
        for (int i = 0; i < 840; i++) car.Advance(new(i < 720 ? 1 : 0, i < 720 ? 0 : 1), 1 / 60.0);
        var copies = new PuffCopy[effects.Puffs.Capacity];
        int n = effects.Puffs.Write(copies, effects.Time, Above);
        Assert.True(n > 0);
        Assert.All(copies.Take(n), c => Assert.Equal(smoke > 0 ? 0 : 1, c.Info.X));
    }

    /// <summary>Into the side of a car that stands, a parked one or one of the traffic. Its puffs, and the pieces of its marks: only the tires of the driven car leave none here.</summary>
    static (int Puffs, float Marks, long Bytes, Movables Things) HitSide(string kind, float kmh, Surface surface = Surface.Road, bool effect = true)
    {
        var things = new Movables([new(kind, new(kmh > 20 ? 40 : 8, 0), 0, MathF.PI / 2)], CityCelTest.Things.Kinds);
        var car = new Car(Kei, new Level { Surface = surface }, World) { Things = things };
        car.Place(Vector2.Zero, 0);
        var effects = new CarEffects(Settings);
        if (effect) car.Stepped = effects.Step;
        long bytes = 0;
        bool hit = false;
        for (int i = 0; i < 960; i++)
        {
            if (!hit && things.Awake > 0) (hit, bytes) = (true, GC.GetAllocatedBytesForCurrentThread());
            car.Advance(new(!hit && car.Latest.Speed * 3.6f < kmh ? kmh > 20 ? 1 : .3f : 0, 0), Car.Step);
        }
        bytes = GC.GetAllocatedBytesForCurrentThread() - bytes;
        float laid = effects.Marks.Vertices.Take(effects.Marks.Laid * 4).Where(v => MathF.Abs(v.Position.Y) > .8f).Select(v => v.Info.X).DefaultIfEmpty(0).Max();
        return (effects.Puffs.Others!.Made, laid, bytes, things);
    }

    [Theory]
    [InlineData("car")]
    [InlineData("carbody")]
    [InlineData("taxibody")]
    public void A_car_that_is_hit_from_the_side_smokes_and_marks_but_not_from_a_nudge(string kind)
    {
        var hard = HitSide(kind, 50);
        var nudge = HitSide(kind, 5);
        var grass = HitSide(kind, 50, Surface.Grass);
        Assert.True(hard.Puffs >= 12 && hard.Marks > .1f, $"{hard}");
        Assert.True(nudge.Things.Place(0, default).At.X > 8.02f, "the nudge has to move it");
        Assert.Equal((0, 0f), (nudge.Puffs, nudge.Marks));
        Assert.Equal(0, grass.Puffs);
        // no garbage, and the cars move as they do without
        var without = HitSide(kind, 50, effect: false);
        long Least(bool effect) => Allocations.Least(() => HitSide(kind, 50, effect: effect).Bytes, of: 4);
        Assert.Equal(Least(false), Least(true));
        Assert.Equal(without.Things.Place(0, default), hard.Things.Place(0, default));
    }

    /// <summary>Smoke of the driven car and of the one that it runs into, over the second after the hit. heading: of that one. Null: a wall instead.</summary>
    static (int Own, int Other, Vector2 End) Crash(float kmh, float? heading, Surface surface = Surface.Road, float amount = 1)
    {
        var things = new Movables(heading is { } h ? [new("carbody", new(60, .15f), 0, h)] : [], CityCelTest.Things.Kinds);
        var car = new Car(Kei, new Level { Surface = surface, Wall = heading == null ? 60 : float.MaxValue }, World) { Things = things };
        car.Place(Vector2.Zero, 0);
        var settings = EffectSettings.Parse(File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "effects.txt")));
        (settings.ExhaustAmount, settings.HitSmoke) = (0, amount);
        var effects = new CarEffects(settings);
        int before = 0, since = 0;
        car.Stepped = c => { if (since == 0 && c.Knocked == 0) before = effects.Puffs.Made; else since++; effects.Step(c); };
        for (int i = 0; i < 6000 && since < 120; i++) car.Advance(new(since == 0 && car.Latest.Speed * 3.6f < kmh ? 1 : 0, 0), Car.Step);
        Assert.Equal(120, since);
        return (effects.Puffs.Made - before, effects.Puffs.Others!.Made, car.Latest.Position);
    }

    [Theory]
    [InlineData(MathF.PI)]
    [InlineData(0f)]
    [InlineData(MathF.PI / 2)]
    [InlineData(null)]
    public void A_hard_hit_smokes_on_both_cars_whatever_its_direction_and_a_bump_does_not(float? heading)
    {
        var (bump, middle, hard) = (Crash(8, heading), Crash(heading == null ? 16 : 35, heading), Crash(65, heading));          // a wall takes twice as much speed as a car
        Assert.Equal((0, 0), (bump.Own, bump.Other));
        Assert.True(middle.Own > 0 && hard.Own > middle.Own * 1.3f && hard.Own >= 60, $"own: {middle.Own}, {hard.Own}");
        if (heading != null) Assert.True(middle.Other > 0 && hard.Other > middle.Other * 1.3f && hard.Other >= 60, $"other: {middle.Other}, {hard.Other}");
        Assert.Equal((0, 0), (Crash(65, heading, Surface.Grass).Own, Crash(65, heading, Surface.Grass).Other));
        Assert.Equal(0, Crash(65, heading, amount: 0).Own);
    }

    /// <summary>A car on loose ground, which gives dust of colors 1 and 2 (with alpha), at full gas for some seconds. Only puffs of dust are made.</summary>
    static (CarEffects Effects, Car Car, long Bytes) Dusts(float seconds, float dust = 1, Surface surface = Surface.Sidewalk, float rain = 0, float amount = 1, float gas = 1)
    {
        var settings = EffectSettings.Parse(File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "effects.txt")));
        (settings.ExhaustAmount, settings.SmokeAmount, settings.WheelDust) = (0, 0, amount);
        var car = new Car(Kei, new Level { Surface = surface }, World);
        car.Place(Vector2.Zero, 0);
        var effects = new CarEffects(settings) { Ground = _ => new(dust, 0xFF000001, 0xFF000002, false) };
        effects.Water.Rain = rain;
        car.Stepped = effects.Step;
        long bytes = Allocations.Of(() => { for (int i = 0; i < seconds * 60; i++) car.Advance(new(gas, 0), 1 / 60.0); });
        return (effects, car, bytes);
    }

    [Fact]
    public void Wheels_throw_up_dust_behind_the_car_on_dry_dirt_only_and_more_with_speed()
    {
        int soon = Dusts(2).Effects.Puffs.Made, later = Dusts(4).Effects.Puffs.Made - soon;
        Assert.True(soon > 5 && later > soon * 1.5f, $"{soon}, {later}");
        Assert.Equal(0, Dusts(4, surface: Surface.Road).Effects.Puffs.Made);
        Assert.Equal(0, Dusts(4, dust: 0).Effects.Puffs.Made);
        Assert.Equal(0, Dusts(4, rain: .1f).Effects.Puffs.Made);
        Assert.Equal(0, Dusts(4, amount: 0).Effects.Puffs.Made);
        Assert.Equal(0, Dusts(4, gas: 0).Effects.Puffs.Made);                  // it stands
        var (effects, car, _) = Dusts(6);
        var copies = new PuffCopy[effects.Puffs.Capacity];
        int n = effects.Puffs.Write(copies, effects.Time, Above);
        Assert.True(n > 20);
        Assert.All(copies.Take(n), p => Assert.Equal((0xFF000001u, 0xFF000002u), (p.Light, p.Shade)));
        Assert.All(copies.Take(n), p => Assert.True(p.Place.X < car.Latest.Position.X, "ahead of the middle of the car"));
        // no garbage: only what the car makes without it
        Assert.Equal(Allocations.Least(() => Dusts(4, amount: 0).Bytes), Allocations.Least(() => Dusts(4).Bytes));
    }

    [Fact]
    public void A_tire_that_slides_or_spins_throws_up_dust_at_any_speed()
    {
        static WheelContact Tire(float sideways, float lengthwise, Surface surface = Surface.Grass, float load = 1) => new(default, 0, surface, Vector2.UnitX, load, sideways, lengthwise);
        Assert.Equal(0, CarEffects.DustStrength(Tire(0, 0), 0));
        Assert.True(CarEffects.DustStrength(Tire(6, 0), 0) > .3f && CarEffects.DustStrength(Tire(0, 6), 0) > .3f);
        Assert.Equal(0, CarEffects.DustStrength(Tire(6, 0, Surface.Road), 20));
        Assert.Equal(0, CarEffects.DustStrength(Tire(6, 0, load: 0), 20));      // in the air
    }

    [Fact]
    public void A_car_that_is_hit_on_dirt_and_one_of_another_player_throw_up_dust_too()
    {
        var things = new Movables([new("carbody", new(40, 0), 0, MathF.PI / 2)], CityCelTest.Things.Kinds);
        var car = new Car(Kei, new Level { Surface = Surface.Sidewalk }, World) { Things = things };
        car.Place(Vector2.Zero, 0);
        var settings = EffectSettings.Parse(File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "effects.txt")));
        settings.SmokeAmount = 0;
        var effects = new CarEffects(settings) { Ground = _ => new(1, 0xFF000001, 0xFF000002, false) };
        car.Stepped = effects.Step;
        for (int i = 0; i < 960; i++) car.Advance(new(things.Awake == 0 && i < 600 ? 1 : 0, 0), Car.Step);
        Assert.True(effects.Puffs.Others!.Made > 3, $"{effects.Puffs.Others.Made} of the one that was hit");

        // another player drives past, faster and slower than what stirs up dust, and through the air
        things.SetGuests(Movables.Guest(Kei));
        int Passes(float speed, float height)
        {
            effects.Clear();
            for (int i = 0; i < 240; i++)
            {
                things.Settle(things.GuestAt(0));
                things.Drive(things.GuestAt(0), default, new(car.Latest.Position.X + i * speed * (float)Car.Step, 20, height), Quaternion.Identity, new(speed, 0, 0));
                effects.Step(car);
            }
            return effects.Puffs.Others.Made;
        }
        Assert.True(Passes(15, 0) > 20);
        Assert.Equal((0, 0), (Passes(2, 0), Passes(15, 2)));
    }

    /// <summary>EffectBuffers writes the tire smoke first, which is what casts a shadow, and then the rest.</summary>
    [Fact]
    public void Smoke_of_the_driven_car_and_of_shoved_ones_is_written_once_and_apart_from_the_exhaust()
    {
        var puffs = new Puffs(8, 8);
        puffs.Add(default, default, PuffKind.Smoke, .8f, .4f, 0);
        puffs.Add(default, default, PuffKind.Exhaust, .8f, .1f, 0);
        puffs.Others!.Add(new(5, 0, 0), default, PuffKind.Smoke, .8f, .4f, 0);
        var copies = new PuffCopy[puffs.Capacity];
        int smoke = puffs.Write(copies, .3f, Above, true), rest = puffs.Write(copies.AsSpan(smoke), .3f, Above, false);
        Assert.Equal((2, 1), (smoke, rest));
        Assert.Equal([0f, 0, 1], copies.Take(3).Select(c => c.Info.X));
        Assert.True(copies[1].Place.X > 4, "the shoved car's smoke is in the part that casts a shadow");
    }

    [Fact]
    public void A_puff_swells_shrinks_to_nothing_and_stays_low()
    {
        foreach (var kind in new[] { PuffKind.Smoke, PuffKind.Exhaust })
        {
            var puffs = new Puffs(8);
            puffs.Add(default, new(0, 0, .5f), kind, .8f, .4f, 0);
            var copies = new PuffCopy[8];
            var life = Enumerable.Range(1, 200).Select(i => puffs.Write(copies, i * .01f, Above) > 0 ? copies[0].Place : default).TakeWhile(p => p.W > 0).ToList();
            float most = life.Max(p => p.W);
            Assert.InRange(life.FindIndex(p => p.W == most), life.Count * .2, life.Count * .5);
            Assert.True(life[^1].W < most * .1f);
            Assert.All(life, p => Assert.True(p.Z + p.W < 1));
        }
    }

    [Fact]
    public void A_harder_slide_makes_more_and_bigger_smoke()
    {
        static PuffCopy[] Smoke(float speed)
        {
            var effects = new CarEffects(Settings);
            for (int i = 0; i < 180; i++) effects.Smoke(0, new(Vector2.Zero, 0, Surface.Road, Vector2.UnitX, 1, speed, 0));
            var copies = new PuffCopy[effects.Puffs.Capacity];
            return copies[..effects.Puffs.Write(copies, .2f, Above)];
        }
        PuffCopy[] soft = Smoke(9), hard = Smoke(16);
        Assert.Empty(Smoke(7));
        Assert.True(soft.Length > 1 && hard.Length > soft.Length * 1.5f, $"{soft.Length}, {hard.Length}");
        Assert.True(hard.Average(p => p.Place.W) > soft.Average(p => p.Place.W) * 1.3f);
    }

    [Theory]
    [InlineData(1)]
    [InlineData(-1)]
    public void Full_steering_at_full_gas_is_no_slide_at_any_speed(float steer)
    {
        foreach (double from in new[] { 0, 2, 4, 8, 25 })
        {
            var turn = Drive(t => new(1, t < from ? 0 : steer), from + 3);
            Assert.True(turn.Smoke == 0, $"smoke of {turn.Smoke} after {from} s of gas");
            Assert.True(turn.Mark > .1f);
        }
    }

    [Fact]
    public void Smoke_builds_up_over_a_second_and_ends_soon_after_the_slide()
    {
        var effects = new CarEffects(Settings);
        var copies = new PuffCopy[effects.Puffs.Capacity];
        // for this long, at one spot: how many puffs there are, and how big the biggest came out
        (int Count, float Size) Slide(float seconds, float grips = 0)
        {
            effects.Clear();
            for (float t = 0; t < seconds + grips; t += (float)Car.Step) effects.Smoke(0, new(Vector2.Zero, 0, Surface.Road, Vector2.UnitX, 1, t < seconds ? 20 : 0, 0));
            int n = effects.Puffs.Write(copies, .17f, Above);
            return (n, copies.Take(n).Select(p => p.Place.W).DefaultIfEmpty(0).Max());
        }
        var (chirp, begins, half, full) = (Slide(.15f), Slide(.35f), Slide(.6f), Slide(1.2f));
        Assert.Equal(0, chirp.Count);
        Assert.True(begins.Count is > 0 and < 7, $"{begins.Count}");
        Assert.True(half.Count > begins.Count * 2 && full.Count > half.Count * 2, $"{begins}, {half}, {full}");
        Assert.True(full.Size > begins.Size * 1.8f, $"{begins}, {half}, {full}");
        var after = Slide(1.2f, .6f);
        Assert.True(after.Count > full.Count && after.Count < full.Count * 1.6f, $"{full}, {after}");
        Assert.Equal(after.Count, Slide(1.2f, 3).Count);
    }

    [Theory]
    [InlineData("kei", 88)]
    [InlineData("van", 88)]
    [InlineData("offroad", 88)]
    [InlineData("storm", 88)]
    [InlineData("oldhatch", 88)]
    [InlineData("super", 100)]                                         // from 88 it stands before the longer braking is over
    [InlineData("sports", 88)]
    public void Hard_braking_smokes_more_the_longer_it_lasts(string name, float kmh)
    {
        var values = CarValues.Parse(File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "cars", name + ".txt")));
        // puffs made until now, by braking this hard for some seconds and then rolling
        int Brake(float seconds, float pedal = 1, float wait = 0, Surface surface = Surface.Road)
        {
            var settings = EffectSettings.Parse(File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "effects.txt")));
            settings.ExhaustAmount = 0;
            var car = new Car(values, new Level { Surface = surface }, World);
            car.Place(Vector2.Zero, 0);
            for (int i = 0; i < 3000 && car.State.Speed < kmh / 3.6f; i++) car.Advance(new(1, 0), 1 / 60.0);
            Assert.True(car.State.Speed > 15, $"{car.State.Speed}");
            var effects = new CarEffects(settings);
            car.Stepped = effects.Step;
            for (int i = 0; i < seconds * 60; i++) car.Advance(new(car.State.Speed > .3f ? -pedal : 0, 0), 1 / 60.0);
            for (int i = 0; i < wait * 60; i++) car.Advance(default, 1 / 60.0);
            return effects.Puffs.Made;
        }
        int tap = Brake(.2f, wait: 1), half = Brake(.5f), longer = Brake(1.5f), stop = Brake(6);
        Assert.Equal(0, tap);
        Assert.InRange(half, 1, 16);
        Assert.True(longer > half * 3 && stop > longer, $"{half}, {longer}, {stop}");
        Assert.Equal(stop, Brake(9));                                       // none while it stands
        Assert.Equal(0, Brake(3, .35f));                                    // gentle braking
        Assert.True(Brake(1.5f, .75f) < longer, "a pedal pressed less");
        Assert.Equal(0, Brake(3, surface: Surface.Grass));
    }

    [Theory]
    [InlineData("kei", 95)]
    [InlineData("van", 100)]
    [InlineData("offroad", 110)]
    [InlineData("storm", 100)]
    [InlineData("sports", 180)]
    [InlineData("super", 200)]
    [InlineData("oldhatch", 120)]
    public void Full_steering_at_top_speed_smokes_but_calmer_turns_do_not(string name, float top)
    {
        var values = CarValues.Parse(File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "cars", name + ".txt")));
        // puffs made in some seconds from a speed
        int Turn(float kmh, float seconds, Func<float, float> steer, float gas = 1)
        {
            var settings = EffectSettings.Parse(File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "effects.txt")));
            settings.ExhaustAmount = 0;
            var car = new Car(values, new Level(), World);
            car.Place(Vector2.Zero, 0);
            for (int i = 0; i < 6000 && car.State.Speed < kmh / 3.6f; i++) car.Advance(new(1, 0), 1 / 60.0);
            var effects = new CarEffects(settings);
            car.Stepped = effects.Step;
            for (int i = 0; i < seconds * 60; i++) car.Advance(new(gas, steer(i / 60f)), 1 / 60.0);
            return effects.Puffs.Made;
        }
        int soon = Turn(top, .7f, _ => 1), later = Turn(top, 1.5f, _ => 1);
        Assert.Equal(0, Turn(top, .3f, _ => 1));
        Assert.InRange(soon, 1, 16);
        Assert.True(later > soon * 2, $"{soon}, {later}");
        Assert.Equal(0, Turn(top, 3, t => t < .3f ? 1 : t < .6f ? -1 : 0));     // a quick lane change
        Assert.Equal(0, Turn(top, 3, _ => .5f, .4f));
        Assert.Equal(0, Turn(45, 2, _ => .6f, .3f));                            // a corner in town
        if (name is not ("sports" or "super")) Assert.Equal(0, Turn(20, 1.5f, _ => 1));          // whose tails come around
    }

    /// <summary>A long pull and then a skid.</summary>
    static (CarEffects Effects, Car Car) Skid(Vector2 from)
    {
        var car = new Car(Kei, new Level(), World);
        car.Place(default, 0, origin: from);
        var effects = new CarEffects(Settings);
        car.Stepped = effects.Step;
        for (int i = 0; i < 300; i++) car.Advance(new(i < 276 ? 1 : 0, i < 276 ? 0 : 1), 1 / 60.0);
        return (effects, car);
    }

    [Fact]
    public void Marks_and_puffs_are_the_same_far_from_the_middle_of_the_world()
    {
        CarEffects here = Skid(default).Effects, there = Skid(new(102_400, 71_680)).Effects;
        Assert.True(here.Marks.Laid is > 50 and < 4096);
        Assert.Equal(here.Marks.Laid, there.Marks.Laid);
        Assert.Equal(here.Marks.Vertices.Take(here.Marks.Laid * 4), there.Marks.Vertices.Take(here.Marks.Laid * 4));
        PuffCopy[] a = new PuffCopy[512], b = new PuffCopy[512];
        Assert.True(here.Puffs.Write(a, here.Time, Above) > 3);
        there.Puffs.Write(b, there.Time, Above);
        Assert.Equal(a, b);
    }

    [Fact]
    public void Marks_and_puffs_stay_in_place_when_the_origin_moves_on()
    {
        const float start = 2_001;                                          // it passes 2 km during the skid
        var (effects, car) = Skid(new(start, 0));
        float x = car.Latest.Origin.X;
        Assert.Equal(2_048, x);
        int last = effects.Marks.Changed()!.Value.Last;
        var v = effects.Marks.Vertices.Take((last + 1) * 4).ToArray();
        for (int i = 0; i < v.Length; i++) Assert.InRange(v[i].Position.X + x, start - 3, car.Latest.InWorld.X + 3);
        for (int i = 0; i <= last; i++) Assert.True(Vector3.Distance(v[i * 4].Position, v[i * 4 + 2].Position) < 1);
        var puffs = new PuffCopy[512];
        int n = effects.Puffs.Write(puffs, effects.Time, Above);
        Assert.All(puffs.Take(n), p => Assert.InRange(p.Place.X + x, start - 3, car.Latest.InWorld.X + 3));
        // the skid is on both sides of the move
        Assert.Contains(v, c => c.Info.X > .1f && c.Position.X + x < 2_047);
        Assert.Contains(v, c => c.Info.X > .1f && c.Position.X + x > 2_049);
        effects.Follow(default);
        Assert.Equal((0, effects.Marks.Laid - 1), effects.Marks.Changed());  // all of them go to the graphics card again
    }

    /// <summary>Numbers from before the car reported its tires: watching them must not move it.</summary>
    [Fact]
    public void The_car_drives_as_it_did_before()
    {
        var world = new Bumpy();
        var then = CarValues.Parse(File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "cars", "kei.txt")));
        (then.Spring, then.Damping, then.RollInertia, then.WheelDrop, then.Braking, then.BrakeFront) = (2.2f, .4f, .3f, .09f, 8, .78f);      // the suspension and brakes it had
        var car = new Car(then, world, World);
        car.Place(Vector2.Zero, 0);
        for (int i = 0; i < 540; i++) car.Advance(new(i < 280 ? 1 : i < 340 ? 0 : i < 400 ? -1 : .7f, i < 280 ? 0 : i < 400 ? 1 : -.6f), 1 / 60.0);
        var s = car.State;
        Assert.Equal("56.543 20.012 1.075 9.703 -0.002 5305", FormattableString.Invariant($"{s.Position.X:F3} {s.Position.Y:F3} {s.Heading:F3} {s.Speed:F3} {s.Height:F3} {s.Rpm:F0}"));
    }

    sealed class Bumpy : IWorld
    {
        public Vector2 PushOut(Vector2 c, float r) => Vector2.Zero;
        public (float, Surface) GroundAt(Vector2 p) => p.X is > 30 and < 36 ? (.14f, Surface.Sidewalk) : (0, Surface.Road);
    }

    /// <summary>A plane that rises to the north.</summary>
    sealed class Bank(float degrees) : IWorld
    {
        public Vector2 PushOut(Vector2 c, float r) => Vector2.Zero;
        public (float, Surface) GroundAt(Vector2 p) => (p.Y * MathF.Tan(degrees * MathF.PI / 180), Surface.Road);
    }

    static readonly CarValues[] Cars = Array.ConvertAll(new[] { "kei", "sports", "offroad", "van", "storm", "super", "oldhatch" }, n => CarValues.Parse(File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "cars", n + ".txt"))));

    /// <summary>How far a point of the world is from where a place on the car is drawn.</summary>
    static float Off(Vector3 seen, Vector3 onCar, Car car)
    {
        var s = car.Latest.Drawn(car.Values);
        var turn = Quaternion.CreateFromAxisAngle(Vector3.UnitZ, s.Heading) * Quaternion.CreateFromAxisAngle(Vector3.UnitY, s.Pitch) * Quaternion.CreateFromAxisAngle(Vector3.UnitX, s.Roll);
        return Vector3.Distance(seen, new Vector3(s.Position, s.Height) + Vector3.Transform(onCar, turn));
    }

    const float Young = .02f;                   // seconds after which a new puff is large enough to show

    /// <summary>Lets it go across a slope for a second, where it leans and falls on its side, and gives each new puff.</summary>
    static void Fall(CarValues values, float slope, float heading, CarEffects effects, Action<Car> step, Action<Car, Vector3> puff)
    {
        var car = new Car(values, new Bank(slope), World);
        car.Place(Vector2.Zero, heading * MathF.PI / 180);
        var copies = new PuffCopy[effects.Puffs.Capacity];
        car.Stepped = c =>
        {
            int before = effects.Puffs.Made;
            step(c);
            int made = effects.Puffs.Made - before, n = effects.Puffs.Write(copies, effects.Time + Young, Above, false);
            for (int i = n - made; i < n; i++) puff(c, new(copies[i].Place.X, copies[i].Place.Y, copies[i].Place.Z));
        };
        for (int i = 0; i < 90; i++) car.Advance(new(0, 0), 1 / 60.0);
    }

    [Theory]
    [InlineData(0, 0)]
    [InlineData(28, 0)]                         // falls to the right
    [InlineData(28, 180)]                       // to the left
    [InlineData(20, 90)]                        // uphill
    [InlineData(28, 45)]
    public void The_exhaust_comes_out_of_every_pipe_however_the_car_leans(float slope, float heading)
    {
        foreach (var v in Cars)
        {
            var effects = new CarEffects(Settings);
            var seen = new int[v.ExhaustRight.Length];
            Fall(v, slope, heading, effects, effects.Step, (c, puff) =>
            {
                int pipe = Enumerable.Range(0, seen.Length).MinBy(i => Off(puff, v.Exhaust(i), c));
                Assert.True(Off(puff, v.Exhaust(pipe), c) < .04f, $"{v.Name}: {Off(puff, v.Exhaust(pipe), c):F2} m off, roll {c.Latest.Roll:F2}, pitch {c.Latest.Pitch:F2}");
                seen[pipe]++;
            });
            Assert.True(seen.Min() > 2 && seen.Max() - seen.Min() <= 1, $"{v.Name}: {string.Join(" and ", seen)}");
        }
    }

    /// <summary>All of them: tire smoke, exhaust, steam from the hood, and those of other cars. A fire holds together at first, see A_fire_holds_together.</summary>
    [Fact]
    public void Every_puff_drifts_with_the_wind_that_pushes_the_car()
    {
        Vector2[] At(Vector2 wind, float after)
        {
            var effects = new CarEffects(Settings);
            var car = new Car(Kei, new Level(), World) { Wind = wind };
            car.Place(Vector2.Zero, 0);
            effects.Step(car);
            foreach (var kind in Enum.GetValues<PuffKind>()) if (kind != PuffKind.Fire) effects.Puffs.Add(default, default, kind, 1, .3f, effects.Time);
            effects.Puffs.Others!.Add(default, default, PuffKind.Smoke, 1, .3f, effects.Time);
            var copies = new PuffCopy[effects.Puffs.Capacity];
            return copies[..effects.Puffs.Write(copies, effects.Time + after, Above)].Select(c => new Vector2(c.Place.X, c.Place.Y)).ToArray();
        }
        foreach (var wind in new Vector2[] { new(3.4f, 1.3f), new(-60, 80) })
            foreach (var after in new[] { .1f, .6f })
            {
                var drift = At(wind, after).Zip(At(default, after), (blown, still) => blown - still).ToArray();
                Assert.True(drift.Length >= 5, "all of them, and exhaust as long as it lasts");
                // at first the air has to take it along, and it never overtakes the wind
                Assert.All(drift, d => Assert.InRange(Vector2.Dot(d, wind) / wind.LengthSquared(), after * (after < .3f ? .1f : .5f), after));
                Assert.All(drift, d => Assert.InRange(MathF.Abs(d.X * wind.Y - d.Y * wind.X) / wind.LengthSquared(), 0, .001f));
            }
    }

    [Fact]
    public void A_bent_pipe_blows_from_its_end_and_the_way_that_it_points()
    {
        var effects = new CarEffects(Settings) { Pipes = [new(new(-1.5f, -.3f, .1f), -Vector3.UnitZ), new(new(-1.4f, .5f, .2f), Vector3.UnitY)], Sag = new(.05f, -.05f) };
        var car = new Car(Kei, new Level(), World);
        car.Place(Vector2.Zero, 0);
        car.Stepped = effects.Step;
        var copies = new PuffCopy[effects.Puffs.Capacity];
        Vector3 down = default, left = default;
        int seen = 0;
        for (int i = 0; i < 600; i++)
        {
            int before = effects.Puffs.Made;
            car.Advance(new(0, 0), Car.Step);
            if (effects.Puffs.Made == before) continue;
            Vector3 At(float after) { var p = copies[effects.Puffs.Write(copies, effects.Time + after, Above, false) - 1].Place; return new(p.X, p.Y, p.Z); }
            Vector3 first = At(Young), moves = At(.1f) - first;
            // hung to the left side up and the nose up, a pipe behind on the right is lower
            if (first.Y < 0) { Assert.InRange(Vector3.Distance(first, new(-1.5f, -.3f, .1f - 1.5f * .05f - .3f * .05f)), 0, .03f); down += moves; }
            else { Assert.InRange(Vector3.Distance(first, new(-1.4f, .5f, .2f - 1.4f * .05f + .5f * .05f)), 0, .03f); left += moves; }
            seen++;
        }
        Assert.True(seen > 20);
        Assert.True(down.Z < -MathF.Abs(down.X) && down.Z < -MathF.Abs(down.Y), $"{down}");
        Assert.True(left.Y > MathF.Abs(left.X) && left.Y > MathF.Abs(left.Z), $"{left}");
    }

    [Theory, InlineData(28, 0), InlineData(28, 180), InlineData(20, 90)]
    public void Steam_comes_out_of_the_hood_of_a_car_that_leans(float slope, float heading)
    {
        foreach (var v in Cars)
        {
            int seen = 0;
            var effects = new CarEffects(Settings);
            Fall(v, slope, heading, effects, c => effects.Fume(c, 1), (c, puff) =>
            {
                float off = Off(puff, new(v.Length * .4f, v.Width * .3f, v.SideHeight), c);
                Assert.True(off < .2f, $"{v.Name}: {off:F2} m off, roll {c.Latest.Roll:F2}");         // the puffs of a cloud are .11 m apart
                seen++;
            });
            Assert.True(seen > 9);
        }
    }

    /// <summary>A small car that burned for so many seconds. The last one is what shows then.</summary>
    static (CarEffects Effects, PuffCopy[] Balls) Fire(float seconds, float amount = 1, float smoke = 1, Vector2 wind = default, bool burns = true, float after = 0)
    {
        var text = File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "effects.txt"));
        foreach (var (name, x) in new[] { ("fire_amount", amount), ("fire_smoke", smoke) }) text = System.Text.RegularExpressions.Regex.Replace(text, $@"(?m)^({name}\s+)\S+", $"${{1}}{x.ToString(System.Globalization.CultureInfo.InvariantCulture)}");
        var effects = new CarEffects(EffectSettings.Parse(text));
        var car = new Car(Kei, new Level(), World) { Wind = wind };
        car.Place(new(0, 40), 0);
        float due = 0;
        for (int i = 0; i < seconds * 120; i++) { effects.Step(car); Burn(effects, 0, burns, ref due); }
        var copies = new PuffCopy[effects.Puffs.Capacity];
        return (effects, copies[..effects.Puffs.Write(copies, effects.Time + after, Above)].Where(c => c.Info.X == (float)PuffKind.Fire).ToArray());
    }

    static void Burn(CarEffects effects, int wreck, bool burns, ref float due) => effects.Burn(wreck, new(0, 0, .7f), new(.15f, 0, 0), new(0, .4f, 0), .45f, default, burns, ref due);

    /// <summary>As BallPS: the warmest place of a ball is below.</summary>
    static bool Hot(PuffCopy c) => .9f - .75f * (c.Place.Z - c.Place.W - c.Info.Y) + .5f > .16f;

    [Fact]
    public void A_wreck_burns_below_and_smokes_above_and_the_smoke_goes_with_the_wind()
    {
        PuffCopy[] still = Fire(5).Balls, blown = Fire(5, wind: new(4, 0)).Balls;
        Assert.InRange(still.Length, 12, 32);
        Assert.True(still.Count(Hot) > 5 && still.Count(c => !Hot(c)) > 5);
        Assert.All(still.Where(Hot), c => Assert.True(c.Place.Z < 3, $"{c.Place}"));
        Assert.All(still, c => Assert.True(MathF.Abs(c.Place.X) < 1.2f, $"{c.Place}"));
        Assert.True(blown.Max(c => c.Place.X) > still.Max(c => c.Place.X) + 2);
        // each has its amount
        Assert.DoesNotContain(Fire(5, amount: 0).Balls, Hot);
        Assert.DoesNotContain(Fire(5, burns: false).Balls, Hot);
        Assert.True(Fire(5, amount: 1.5f).Balls.Where(Hot).Max(c => c.Place.Z) > still.Where(Hot).Max(c => c.Place.Z) + .4f);
        Assert.True(Fire(5, smoke: .5f).Balls.Max(c => c.Place.Z) < still.Max(c => c.Place.Z) - .8f);
    }

    /// <summary>The user saw it rise straight up first. As far as it has moved after a second, it has gone at least a third of that way after half of the height.</summary>
    [Theory]
    [InlineData(1)]
    [InlineData(3.6f)]
    [InlineData(12)]
    public void The_wind_bends_the_smoke_from_the_fire_on(float speed)
    {
        // in the mean of many moments: how far the balls of each height are from where they would be in still air
        float Moved(float from, float to) => Enumerable.Range(0, 20).SelectMany(i => Fire(4 + i * .07f, wind: new(speed, 0)).Balls).Where(c => c.Place.Z - .7f is var z && z > from && z < to).Average(c => c.Place.X);
        float just = Moved(.45f, .85f), above = Moved(.9f, 1.5f);
        Assert.True(just > .12f * speed && above > just + .12f * speed, $"{just:0.00} m just above the fire, {above:0.00} m higher up");
    }

    /// <summary>What burns is one mass and no pile of balls: each reaches far into another one, in every moment and wind.</summary>
    [Fact]
    public void A_fire_holds_together()
    {
        foreach (float wind in new[] { 0f, 3.6f, 9 })
            for (float at = 4; at < 5; at += .13f)
            {
                var balls = Fire(at, wind: new(wind, 0)).Balls;
                var hot = balls.Where(Hot).ToArray();
                List<PuffCopy> mass = [hot[^1]];
                for (int i = 0; i < mass.Count; i++) mass.AddRange(balls.Where(c => !mass.Contains(c) && Apart(c, mass[i]) < .85f).ToArray());
                Assert.True(hot.All(mass.Contains), $"wind {wind}, {at:F1} s: {hot.Count(mass.Contains)} of {hot.Length}");
            }
        static float Apart(PuffCopy a, PuffCopy b) => Vector3.Distance(new(a.Place.X, a.Place.Y, a.Place.Z), new(b.Place.X, b.Place.Y, b.Place.Z)) / (a.Place.W + b.Place.W);
    }

    [Fact]
    public void A_fire_goes_out_when_the_wreck_is_gone()
    {
        Assert.Equal(2, Fire(.1f).Balls.Length);                             // those that stay
        Assert.Empty(Fire(.1f, after: .2f).Balls);
        Assert.Empty(Fire(5, after: 5).Balls);
    }

    [Fact]
    public void Fires_never_take_the_place_of_other_puffs_and_make_no_garbage()
    {
        var effects = Fire(0).Effects;
        effects.Puffs.Add(default, default, PuffKind.Exhaust, .8f, .1f, effects.Time);
        var due = new float[8];
        var copies = new PuffCopy[effects.Puffs.Capacity];
        void Go() { for (int i = 0; i < 2400; i++) for (int k = 0; k < 8; k++) Burn(effects, k, true, ref due[k]); effects.Puffs.Write(copies, effects.Time, Above); }
        Assert.Equal(0, Allocations.Least(Go));
        Assert.True(effects.Puffs.Fires!.Made > 512);
        Assert.Equal((1, 0), (effects.Puffs.Made, effects.Puffs.Others!.Made));
        Assert.Single(copies[..effects.Puffs.Write(copies, effects.Time + .3f, Above)], c => c.Info.X == (float)PuffKind.Exhaust);
    }
}
