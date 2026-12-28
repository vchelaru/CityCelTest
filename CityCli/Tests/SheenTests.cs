using CityCelTest;
using Daylight;
using Microsoft.Xna.Framework;
using Xunit;

namespace CityCli.Tests;

/// <summary>The reflections on the windows of the driven car.</summary>
public class SheenTests
{
    static readonly string Models = Path.Combine(Folder.Real, "Content", "Models", "City");
    static CelModel Model(string name) => new(null, Path.Combine(Models, name + ".mesh"));
    static CarSheen Sheen(CelModel car) => new(car, new Palette(Path.Combine(Models, "palette.txt")));
    static Vector3[] Spots(CelModel m) => m.Corners.Select(c => c.Position).ToArray();
    static bool White(SolidVertex v) => v.Shade == Color.White;
    /// <summary>The white corners at this height of the rear window, from left to right as seen from behind.</summary>
    static float[] Rear(CelModel m) => m.Corners.Where(c => White(c) && MathF.Abs(c.Position.Y) < .6f && c.Position.X < -1.2f && c.Position.Z is > 1 and < 1.2f).Select(c => -c.Position.Y).Order().ToArray();

    [Fact]
    public void Stripes_stand_toward_the_sun_and_are_wider_when_the_pane_faces_it()
    {
        var car = Model("carbody");
        var sheen = Sheen(car);
        float[] At(float degrees) { sheen.Turn(MathHelper.ToRadians(degrees), new(-1, 0, 1)); return Rear(car); }        // the sun is in the west
        float[] east = At(0), north = At(90), west = At(180), south = At(270);
        Assert.Equal(4, east.Length);
        Assert.True(north[0] < east[0] - .2f && east[0] + .2f < south[0], $"{north[0]} {east[0]} {south[0]}");           // left of a car that drives north
        for (int i = 0; i < 4; i += 2) Assert.InRange((east[i + 1] - east[i]) / (west[i + 1] - west[i]), 1.5f, 2.5f);
    }

    [Fact]
    public void Only_the_stripes_on_windows_move_and_never_jump()
    {
        var car = Model("carbody");
        var painted = Spots(car);
        var sheen = Sheen(car);
        var moved = new HashSet<int>();
        void Smooth(int steps, Func<int, (float Heading, Vector3 Sun)> at)
        {
            Vector3[]? last = null;
            for (int i = 0; i <= steps; i++)
            {
                var (heading, sun) = at(i);
                sheen.Turn(heading, sun);
                var now = Spots(car);
                for (int k = 0; k < now.Length; k++)
                {
                    if (now[k] != painted[k]) moved.Add(k);
                    Assert.True(last == null || Vector3.Distance(now[k], last[k]) < .012f, $"corner {k} jumps at step {i}");
                }
                last = now;
            }
        }
        Smooth(800, i => (MathHelper.ToRadians(i - 400), SunPath.Light(14)));               // past a full turn, both ways
        Smooth(2400, i => (1, SunPath.Light(i / 100.0 % 24)));                              // past midnight
        // all but those on the lights
        Assert.Equal(Enumerable.Range(0, painted.Length).Where(k => White(car.Corners[k]) && painted[k].Z > .9f), moved.Order());
    }

    [Fact]
    public void Stripes_stay_on_their_glass()
    {
        var car = Model("carbody");
        var sheen = Sheen(car);
        for (int degrees = 0; degrees < 360; degrees += 5)
        {
            sheen.Turn(MathHelper.ToRadians(degrees), SunPath.Light(14));
            foreach (var stripe in car.Corners.Where(c => White(c) && c.Position.Z > .9f))
            {
                var n = stripe.Normal.ToVector4();
                var inward = -new Vector3(n.X, n.Y, n.Z);
                Assert.True(Enumerable.Range(0, car.Index.Length / 3).Any(t => IsGlass(car.Corners[car.Index[t * 3]]) && Hits(stripe.Position, inward, t)), $"{stripe.Position} at {degrees}");
            }
        }
        static bool IsGlass(SolidVertex v) => v.Shade == new Color(0x5C, 0x98, 0xA8) || v.Shade == new Color(0x22, 0x3F, 0x52);         // glass and glassdark in kit.py
        bool Hits(Vector3 from, Vector3 way, int t)
        {
            Vector3 a = car.Corners[car.Index[t * 3]].Position, b = car.Corners[car.Index[t * 3 + 1]].Position, c = car.Corners[car.Index[t * 3 + 2]].Position;
            var normal = Vector3.Cross(b - a, c - a);
            float d = Vector3.Dot(a - from, normal) / Vector3.Dot(way, normal);
            if (!(d is > 0 and < .04f)) return false;
            var p = from + way * d;
            float Side(Vector3 u, Vector3 v) => Vector3.Dot(Vector3.Cross(v - u, p - u), normal);
            return Side(a, b) >= 0 && Side(b, c) >= 0 && Side(c, a) >= 0;
        }
    }

    [Fact]
    public void In_the_game_only_the_driven_car_changes()
    {
        using var f = new Folder(Folder.Plan[..Folder.Plan.IndexOf("hub Beta")]);
        var (text, code) = f.Draw("sheen");
        Assert.True(code == 0, text);
        int[] now = text.Split('\n').Select(int.Parse).ToArray();
        Assert.True(now[0] > 200 && now[1] > 200, text);           // white pixels of both pictures of the rear window
        Assert.True(now[2] < -40, text);                            // how far their middle moved, in pixels
        Assert.True(now[3] > 200, text);                           // white pixels on the other cars
        Assert.Equal(0, now[4]);                                   // pixels of theirs that changed
    }
}
