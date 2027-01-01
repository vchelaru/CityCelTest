using System.Numerics;
using CarPhysics;
using CityCelTest;
using Xunit;

namespace CityCli.Tests;

public class HailTests
{
    static readonly CloudPlan Plan = CloudPlan.Parse(File.ReadAllText(Path.Combine(Folder.Real, "clouds.txt")));
    const float Step = 1 / 120f;

    /// <summary>Level ground at 0, and a roof 6 m over it from x 0 on.</summary>
    sealed class Roofed : IWorld
    {
        public Vector2 PushOut(Vector2 c, float r) => default;
        public (float, Surface) GroundAt(Vector2 p) => (0, Surface.Road);
        public GroundPoint GroundAt(Vector2 p, float below) => new(p.X >= 0 && below > 6 ? 6 : 0, Surface.Road);
    }

    static Hail After(float falls, Vector2 wind, float seconds = 10)
    {
        var hail = new Hail();
        hail.Begin(falls, wind);
        for (int i = 0; i < seconds * 120; i++) hail.Step(Step, falls, wind, Plan.Hail, Plan.Rain);
        return hail;
    }

    static RainLine[] Seen(Hail hail, Vector3 eye, Vector3 ahead)
    {
        var to = new RainLine[Hail.Most(Plan.Hail, Plan.Rain)];
        var roofs = new RainRoofs();
        roofs.Use(new Roofed(), default, Plan);
        return to[..hail.Write(to, Plan.Hail, Plan.Rain, eye, ahead, default, roofs, default)];
    }

    /// <summary>A mark is drawn before the car makes a step, and clouds.txt may get another size while the game runs.</summary>
    [Fact]
    public void Hail_is_there_right_after_it_begins()
    {
        var hail = new Hail();
        hail.Begin(1, default);
        Assert.True(Seen(hail, new(-30, 0, 2), -Vector3.UnitX).Count(Flies) > 100);
        Assert.NotEmpty(OnRoof(hail));
    }

    /// <summary>A lake, whose ground lies 35 cm below its surface.</summary>
    sealed class Lake : IWorld
    {
        public Vector2 PushOut(Vector2 c, float r) => default;
        public (float, Surface) GroundAt(Vector2 p) => (-.35f, Surface.Grass);
        public (float Height, Vector2 Slope)? WaterAt(Vector2 p) => (0, default);
    }

    [Fact]
    public void Hail_jumps_off_water_once_and_does_not_lie_on_it()
    {
        var hail = After(1, default);
        var to = new RainLine[Hail.Most(Plan.Hail, Plan.Rain)];
        int Lies(IWorld world)
        {
            var roofs = new RainRoofs();
            roofs.Use(world, default, world);
            var all = to[..hail.Write(to, Plan.Hail, Plan.Rain, new(-30, 0, 2), -Vector3.UnitX, default, roofs, default)].Where(g => !Flies(g)).ToArray();
            Assert.All(all, g => Assert.True(g.From.Z > -2));
            return all.Length;
        }
        Assert.InRange(Lies(new Lake()), 20, Lies(new Roofed()) * .15f);
    }

    /// <summary>The ground gets white while it hails, stays so for a moment, and is as before when the grains have melted.</summary>
    [Fact]
    public void The_ground_gets_white_and_melts_with_the_grains()
    {
        var hail = new Hail();
        hail.Begin(0, default);
        float Later(float falls, float seconds)
        {
            for (int i = 0; i < seconds * 120; i++) hail.Step(Step, falls, default, Plan.Hail, Plan.Rain);
            return hail.Lying(Plan.Hail, Plan.Rain);
        }
        float half = Plan.Hail.Stays / 2;
        Assert.Equal(0, Later(0, 1));
        Assert.InRange(Later(1, half), .2f, .6f);
        Assert.InRange(Later(1, half + 2), .99f, 1);
        Assert.InRange(Later(0, half), .4f, .8f);
        Assert.Equal(0, Later(0, half + 2));
    }

    /// <summary>The speckles in the shader stay where they are on the land when it counts from another point.</summary>
    [Fact]
    public void Speckles_stay_when_the_origin_moves()
    {
        const double at = 98765.4;
        const float room = .21f;
        double Cell(double origin) => RainBuffers.Among(origin, room) + (at - origin) / room;
        double moved = Math.Abs(Cell(98304) - Cell(98816)) % 1024;
        Assert.InRange(Math.Min(moved, 1024 - moved), 0, .01);
    }

    /// <summary>A freeway 8 m up, from x 40 to 50, all along y.</summary>
    static (float, float)? Freeway(double x, double y) => x is >= 40 and < 50 ? (8, 7) : null;

    /// <summary>The road under a deck is clean, and the one on top of it and those beside it are white, also after the eye went on, and none stays where the eye jumped to.</summary>
    [Fact]
    public void Ground_under_a_deck_is_clean()
    {
        var decks = new HailDecks();
        void See(double x, Func<double, double, (float, float)?> deck, int pictures = 400) { for (int i = 0; i < pictures; i++) decks.Follow(x, 3, this, deck, (_, _, _, _) => { }); }
        See(0, Freeway);
        Assert.False(decks.Waits);
        Assert.Equal((1, 0, 0, 0), (decks.Covers(45, 0, 0), decks.Covers(45, 0, 8), decks.Covers(30, 0, 0), decks.Covers(60, 0, 0)));
        // 60 m farther: the rest of the map comes in, and what repeats after 256 m is another place
        See(60, Freeway);
        Assert.Equal((1, 0, 0), (decks.Covers(45, 0, 0), decks.Covers(30, 0, 0), decks.Covers(170, 0, 0)));
        // a jump: nothing of before, also in the first picture
        See(60 + 512, (_, _) => null, 1);
        Assert.Equal(0, decks.Covers(45 + 512, 0, 0));
    }

    static bool Flies(RainLine g) => g.Way.Length() > .01f;

    /// <summary>One 4 times as large falls twice as fast, and the wind slants it half as much. The real speeds: about 4 to 11 m/s below 2.5 cm, 11 to 18 up to 4.4 cm.</summary>
    [Fact]
    public void Large_grains_fall_faster_and_slant_less()
    {
        Assert.Equal(2, Plan.Hail.Speed(4) / Plan.Hail.Speed(1), .001f);
        Assert.InRange(Plan.Hail.Speed(.7f), 4, 11);
        Assert.InRange(Plan.Hail.Speed(3.5f), 11, 18);
        var flying = Seen(After(1, new(15, 0)), new(-30, 0, 2), -Vector3.UnitX).Where(Flies).ToArray();
        foreach (var (size, _, _) in Plan.Hail.Sizes)
        {
            var these = flying.Where(g => MathF.Abs(g.Wide - size * .01f * Plan.Hail.Large) < 1e-4f).ToArray();
            Assert.NotEmpty(these);
            Assert.All(these, g => Assert.Equal(15 / Plan.Hail.Speed(size), -g.Way.X / g.Way.Z, .01f));
        }
    }

    [Fact]
    public void A_light_hail_has_only_small_grains_and_fewer()
    {
        RainLine[] light = Seen(After(.1f, default), new(-30, 0, 2), -Vector3.UnitX), hard = Seen(After(1, default), new(-30, 0, 2), -Vector3.UnitX);
        Assert.Empty(Seen(After(0, default), new(-30, 0, 2), -Vector3.UnitX));
        Assert.True(light.Length > 100 && light.Length < hard.Length * .7f, $"{light.Length} {hard.Length}");
        Assert.True(light.Max(g => g.Wide) < .01f * Plan.Hail.Large && hard.Max(g => g.Wide) > .03f * Plan.Hail.Large);
    }

    /// <summary>Under the roof none falls and none lies, though the eye is there.</summary>
    [Fact]
    public void There_is_no_hail_under_a_roof()
    {
        var all = Seen(After(1, default), new(5, 0, 2), -Vector3.UnitX).Select(g => g.From + new Vector3(5, 0, 2)).ToArray();
        Assert.True(all.Count(p => p.X < 0) > 100);
        Assert.DoesNotContain(all, p => p.X > .3f && p.Z < 5.9f);
    }

    /// <summary>Rain turns into hail: together they fall as hard as before, and no grain that is in the air jumps.</summary>
    [Fact]
    public void Rain_turns_into_hail_without_a_jump()
    {
        var rain = new Rain();
        rain.Begin(1, default, Plan.Rain);
        var hail = new Hail();
        hail.Begin(0, default);
        float goes = Plan.Hail.Speed(3.5f) * Step + .001f;
        var before = Array.Empty<RainLine>();
        for (int i = 0; i < 160; i++)
        {
            float was = hail.Falls;
            rain.Step(Step, 0, default, Plan.Rain);
            hail.Step(Step, 1, default, Plan.Hail, Plan.Rain);
            Assert.Equal(1, rain.Falls + hail.Falls, .001f);
            Assert.InRange(hail.Falls - was, 0, .02f);
            if (i % 8 > 1) continue;
            var now = Seen(hail, new(-30, 0, 2), -Vector3.UnitX).Where(Flies).ToArray();
            // each that was there, and is not at the ground or beside the picture, is there again a little lower
            if (i % 8 == 1) foreach (var g in before.Where(g => g.Strength > .3f && g.From.X < -6 && g.From.Z > -1.5f && MathF.Abs(g.From.Y) < 3)) Assert.Contains(now, n => n.Wide == g.Wide && Vector3.Distance(n.From, g.From) <= goes);
            before = now;
        }
        Assert.Equal(1, hail.Falls);
    }

    /// <summary>Grains jump up from the ground to no more than their speed takes them, most lie on it, and some seconds after the hail they have melted.</summary>
    [Fact]
    public void Grains_jump_then_lie_and_melt()
    {
        var hail = After(1, default);
        float[] High() => [.. Seen(hail, new(-30, 0, 2), -Vector3.UnitX).Where(g => !Flies(g)).Select(g => g.From.Z + 2 - g.Wide * .45f)];
        var high = High();
        float most = MathF.Pow(Plan.Hail.Jumps * 1.5f, 2) / 2 / 9.81f;
        Assert.InRange(high.Max(), most * .5f, most + .001f);
        Assert.InRange(high.Count(h => h < .001f), high.Length * .7f, high.Length * .98f);
        Assert.True(high.Min() > -.001f);
        void Stops(float seconds) { for (int i = 0; i < seconds * 120; i++) hail.Step(Step, 0, default, Plan.Hail, Plan.Rain); }
        Stops(3);
        Assert.InRange(High().Length, high.Length * .2f, high.Length * .8f);
        Stops(Plan.Hail.Stays);
        Assert.Empty(High());
    }

    /// <summary>What lies there stays at its place on the land while the eye moves on.</summary>
    [Fact]
    public void Lying_grains_stay_where_they_are()
    {
        var hail = After(1, default);
        Vector3[] Lying(Vector3 eye) => [.. Seen(hail, eye, -Vector3.UnitX).Where(g => !Flies(g)).Select(g => g.From + eye)];
        var after = Lying(new(-32, .7f, 2.3f));
        var some = Lying(new(-30, 0, 2)).Where(p => p.X is < -38 and > -42 && MathF.Abs(p.Y) < 2).ToArray();
        Assert.NotEmpty(some);
        foreach (var p in some) Assert.Contains(after, a => Vector3.Distance(a, p) < .001f);
    }

    /// <summary>On a roof of 4 x 1.6 m, 1.4 m over the ground.</summary>
    static Vector3[] OnRoof(Hail hail)
    {
        var skin = new RainSkin([(new(-2, -.8f, 1.4f), new(2, -.8f, 1.4f), new(2, .8f, 1.4f)), (new(-2, -.8f, 1.4f), new(2, .8f, 1.4f), new(-2, .8f, 1.4f))]);
        var to = new RainLine[Hail.Most(Plan.Hail, Plan.Rain)];
        var roofs = new RainRoofs();
        roofs.Use(new Roofed(), default, Plan);
        return [.. to[..hail.OnCar(to, Plan.Hail, Plan.Rain, new(-30, 0, 3), skin, Matrix4x4.CreateTranslation(0, 0, -3), roofs)].Select(g => g.From + new Vector3(0, 0, 3))];
    }

    /// <summary>Grains lie on the roof of a standing car, each at a place of its own. When it drives off the air takes them all, and none comes back while it brakes.</summary>
    [Fact]
    public void Grains_lie_on_the_car_until_it_drives_fast()
    {
        var hail = After(1, default);
        void Drives(float seconds, float speed) { for (int i = 0; i < seconds * 120; i++) hail.Step(Step, 1, default, Plan.Hail, Plan.Rain, default, new(speed, 0, 0)); }
        var lying = OnRoof(hail).Where(p => p.Z < 1.45f).ToArray();
        Assert.True(lying.Length > 100, $"{lying.Length}");
        int close = lying.SelectMany((p, i) => lying.Take(i).Select(q => Vector3.Distance(p, q))).Count(d => d < .02f);
        Assert.True(close < lying.Length * lying.Length / 2f * MathF.PI * .0004f / 6.4f * 1.5f + 5, $"{close} pairs");
        Drives(3, 28);
        var fast = OnRoof(hail);
        Assert.True(fast.Length < lying.Length / 2 && fast.Average(p => p.X) < -.3f, $"{fast.Length} {fast.Average(p => p.X)}");
        Drives(1, 0);
        Assert.True(OnRoof(hail).Length < lying.Length * .6f);
        Drives(5, 0);
        Assert.InRange(OnRoof(hail).Length, lying.Length * .8f, lying.Length * 1.3f);
    }

    [Fact]
    public void The_same_drive_has_the_same_hail()
    {
        RainLine[] Drive()
        {
            var hail = new Hail();
            hail.Begin(0, default);
            for (int i = 0; i < 900; i++) hail.Step(Step, i < 500 ? 1 : .4f, new(i * .01f, 3), Plan.Hail, Plan.Rain, default, new(i * .02f, 0, 0));
            return Seen(hail, new(-30, 0, 2), -Vector3.UnitX);
        }
        Assert.Equal(Drive(), Drive());
    }

    /// <summary>The clouds and the gray sky are those of rain, and the haze is thinner.</summary>
    [Fact]
    public void Hail_has_less_haze_than_rain()
    {
        HazeNow After(float thin) { var haze = new HazeNow(); haze.Settle(1, Plan.Rain, thin); return haze; }
        var (rain, hail) = (After(1), After(Plan.Hail.Haze));
        Assert.Equal(rain.Wet, hail.Wet);
        Assert.True(hail.Shown.Most < rain.Shown.Most - .1f && hail.Shown.Deep > rain.Shown.Deep && hail.OnClouds < rain.OnClouds);
    }
}

[Collection("pictures")]
public class HailPictureTests
{
    /// <summary>Mark 113: each grain is drawn at least a pixel wide, so mountain sides kilometers away were full of white dots. Near the eye the grains stay.</summary>
    [Fact]
    public void Grains_lie_by_the_eye_and_none_is_drawn_on_land_kilometers_away()
    {
        using var f = new Folder(Folder.Plan[..Folder.Plan.IndexOf("hub Beta")], here: false);
        var (text, code) = f.Draw("hail-far");
        Assert.True(code == 0, text);
        var n = text.Split(' ').Select(int.Parse).ToArray();
        Assert.True(n[1] > n[0] + 300, text);
        Assert.True(n[3] < n[2] + 1500, text);             // 9954 with the grains, 671 without: the rest are those that fall past the eye
    }
}
