using System.Numerics;
using System.Text.RegularExpressions;
using CarPhysics;
using Effects;
using Xunit;

/// <summary>A car is nothing but its file: a longer, wider, faster one needs no code.</summary>
public class CarFileTests
{
    static readonly string KeiText = File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "cars", "kei.txt"));
    static readonly Handling World = Handling.Parse(File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "handling.txt")));
    static readonly CarValues Kei = CarValues.Parse(KeiText);
    static readonly CarValues Big = CarValues.Parse(Changed(new()
    {
        ["top_speed"] = "180", ["acceleration"] = "12", ["grip"] = "1.15", ["body"] = "coupe", ["length"] = "4.6", ["width"] = "1.84", ["wheelbase"] = "2.7", ["track"] = "1.58",
        ["wheel_radius"] = "0.34", ["tire_width"] = "0.24", ["exhaust_back"] = "2.4", ["exhaust_right"] = "0.6", ["gears"] = "3.1 2.1 1.5 1.1 0.85 0.68", ["least_pull"] = "0.5", ["final_drive"] = "6.4",
        ["pitch_inertia"] = "2.4", ["roll_inertia"] = "0.45",
    }));

    static string Changed(Dictionary<string, string> values)
    {
        string text = KeiText;
        foreach (var (name, value) in values)
        {
            var line = new Regex($@"(?m)^{name}\s+[^#\n]*");
            Assert.Single(line.Matches(text));
            text = line.Replace(text, $"{name}   {value}   ");
        }
        return text;
    }

    sealed class Open : IWorld
    {
        public Vector2 PushOut(Vector2 c, float r) => Vector2.Zero;
        public (float, Surface) GroundAt(Vector2 p) => (0, Surface.Road);
    }

    /// <summary>A thin post.</summary>
    sealed class Post(Vector2 at) : IWorld
    {
        public Vector2 PushOut(Vector2 c, float r)
        {
            var d = c - at;
            float far = d.Length();
            return far >= r || far == 0 ? Vector2.Zero : d / far * (r - far);
        }
        public (float, Surface) GroundAt(Vector2 p) => (0, Surface.Road);
    }

    static Car Drive(CarValues v, float seconds, Func<Car, DriverInput> input, Action<Car>? each = null)
    {
        var car = new Car(v, new Open(), World) { Stepped = each };
        car.Place(Vector2.Zero, 0);
        for (int i = 0; i < seconds * 60; i++) car.Advance(input(car), 1 / 60.0);
        return car;
    }

    [Fact]
    public void It_reaches_its_own_top_speed_through_all_its_gears()
    {
        var car = Drive(Big, 60, _ => new(1, 0));
        Assert.InRange(car.State.Speed * 3.6f, 175, 181);
        Assert.Equal(Big.Gears.Length, car.State.Gear);
        Assert.InRange(Drive(Kei, 60, _ => new(1, 0)).State.Speed * 3.6f, 99, 100.5f);
    }

    [Fact]
    public void Its_wheels_stand_where_the_file_says()
    {
        var car = Drive(Big, 1, _ => new(0, 0));
        var c = car.Contacts;
        Assert.Equal(Big.Wheelbase, Vector2.Distance(c[0].Position, c[2].Position), .01f);
        Assert.Equal(Big.Track, Vector2.Distance(c[0].Position, c[1].Position), .01f);
    }

    [Theory]
    [InlineData(0), InlineData(.25f), InlineData(.5f), InlineData(.75f), InlineData(1)]
    public void No_post_gets_into_its_side_anywhere(float along)
    {
        float x = (along - .5f) * (Big.Length - Big.Width);
        var post = new Vector2(x, Big.Width / 2 - .1f);                              // stands a little inside the left side
        var car = new Car(Big, new Post(post), World);
        car.Place(Vector2.Zero, 0);
        for (int i = 0; i < 30; i++) car.Advance(new(0, 0), 1 / 60.0);
        var s = car.State;
        var d = post - s.Position;
        float side = MathF.Abs(-MathF.Sin(s.Heading) * d.X + MathF.Cos(s.Heading) * d.Y);
        Assert.True(side > Big.Width / 2 - .05f, $"post is {side:F2} m from the middle line");
    }

    [Fact]
    public void Marks_and_exhaust_follow_its_size()
    {
        Assert.Equal(Kei.TireWidth, Widest(Kei), .01f);
        Assert.Equal(Big.TireWidth, Widest(Big), .01f);
        Assert.Equal(-Kei.ExhaustBack, FirstPuff(Kei), .35f);
        Assert.Equal(-Big.ExhaustBack, FirstPuff(Big), .35f);

        Assert.Equal(0, FirstPuff(Kei, off: true));

        static float Widest(CarValues v)
        {
            var effects = new CarEffects(Settings);
            float most = 0;
            Drive(v, 8, c => new(c.State.Speed < 14 && effects.Marks.Laid == 0 ? 1 : -1, 0), effects.Step);
            var v4 = effects.Marks.Vertices;
            Assert.True(effects.Marks.Laid > 4);
            for (int i = 0; i < effects.Marks.Laid * 4; i += 4) most = Math.Max(most, Vector3.Distance(v4[i].Position, v4[i + 1].Position));
            return most;
        }
        static float FirstPuff(CarValues v, bool off = false)
        {
            var effects = new CarEffects(Settings) { Off = off };
            var copies = new PuffCopy[effects.Puffs.Capacity];
            float x = 0;
            Drive(v, 1, _ => default, c => { effects.Step(c); if (x == 0 && effects.Puffs.Write(copies, effects.Time, new(0, 0, 50)) > 0) x = copies[0].Place.X; });
            return x;
        }
    }

    static readonly EffectSettings Settings = EffectSettings.Parse(File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "effects.txt")));

    [Fact]
    public void The_file_that_is_driven_exists() => Assert.True(File.Exists(Path.Combine(AppContext.BaseDirectory, "cars", World.Car + ".txt")));

    [Fact]
    public void Top_speed_changes_nothing_below_sixty()
    {
        var fast = CarValues.Parse(Changed(new() { ["top_speed"] = "125" }));
        var slow = CarValues.Parse(Changed(new() { ["top_speed"] = "70" }));
        CarState Run(CarValues v) => Drive(v, 6, c => new(c.State.Speed * 3.6f < 58 ? 1 : 0, c.State.Position.X > 20 ? .6f : 0)).State;
        Assert.Equal(Run(slow), Run(fast));
    }
}
