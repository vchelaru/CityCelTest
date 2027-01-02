using System.Numerics;
using CarPhysics;
using CityCelTest;
using CityGen;
using Xunit;

/// <summary>The platform behind a station: where the train stops, and nowhere in its way.</summary>
public class PlatformTests
{
    const string Streets = "hub Eki 駅 at 0,0\nroad Hon main -60,0 -> 260,0\nroad Tate street 40,0 -> 40,-130\nroad Mage street 170,0 -> 170,-130\nroad Ura street 40,-130 -> 170,-130\n",
        Station = "landmark station on Hon at 100 south\n", Rails = "railway -60,-50 -> station -> 260,-50\n";
    static Layout Town(string lines) => RegionBuilder.Build(RegionPlan.Parse(Streets + lines)).Hubs[0];

    static string Text(string file) => File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "..", "..", "..", "..", "Tests", file));
    static readonly Lazy<Region> Loop = new(() =>
        PlanCheck.Run(Text("rail_world.txt"), null, out var region, land: new Landscape(new Land(Text("rail_world_land.txt")))) is { Count: 0 } && region != null ? region
            : throw new InvalidOperationException("the rail world has mistakes"));

    /// <summary>How far both ends of a car are from the edge of the platform, by the corner that is closer, and where along the platform. Less than 0: in it.</summary>
    static IEnumerable<(double Free, double S)> Corners(Platform p, double x, double y, double wayX, double wayY, double half, double wide)
    {
        foreach (int a in new[] { -1, 1 })
            yield return new[] { -1, 1 }.Select(b =>
            {
                p.Line.Locate(x + a * half * wayX - b * wide * wayY, y + a * half * wayY + b * wide * wayX, out double s, out double off);
                return (Platform.Edge - p.Side * off, s);
            }).MinBy(c => c.Item1);
    }

    /// <summary>The town's own train: all of it stands beside the platform, and it touches it nowhere on its way.</summary>
    [Theory]
    [InlineData(""), InlineData(" width=2"), InlineData(" width=5.5")]
    public void The_whole_train_stands_beside_it(string width)
    {
        var town = Town(Station + Rails + "platform side" + width);
        var (p, times) = (town.Platforms.Single(), town.Railways.Single().Times);
        bool stood = false;
        for (double t = 0; t < times.Period; t += .1)
            for (int i = 0; i < Timetable.Cars; i++)
                if (times.Car(i, t) is { } c)
                    foreach (var (free, s) in Corners(p, c.X, c.Y, c.WayX, c.WayY, Timetable.Half, 1.35))
                    {
                        if (c.Speed == 0) { stood = true; Assert.InRange(s, p.S0 + 1, p.S1 - 1); Assert.InRange(free, .1, .2); }
                        else if (s > p.S0 && s < p.S1) Assert.True(free > .05, $"a car is {free:0.00} m from the platform at {t:0.0} s");
                    }
        Assert.True(stood);
    }

    /// <summary>The same for the trains of a railway over the land, both ways and with freight, in all three towns.</summary>
    [Fact]
    public void Trains_over_the_land_keep_clear_of_it_and_stop_there()
    {
        var (region, line) = (Loop.Value, Loop.Value.Rails.Single());
        var times = line.Times!;
        var stood = new HashSet<int>();
        int beside = 0;
        for (int i = 0; i < times.Trains.Count; i++)
            for (double t = 0; t < times.Period; t += .5)
            {
                double s = line.Within(times.At(i, t).S);
                int at = line.Towns.FindIndex(a => s > a.From - 200 && s < a.To + 200);
                if (at < 0) continue;
                int hub = line.Towns[at].Hub;
                var p = region.Hubs[hub].Platforms.Single();
                for (int k = 0; k < times.Trains[i].Kind.Cars.Length; k++)
                {
                    var c = times.Car(i, k, t);
                    foreach (var (free, along) in Corners(p, c.X, c.Y, c.WayX, c.WayY, times.Trains[i].Kind.Cars[k].Half, 1.37))
                    {
                        if (along <= p.S0 || along >= p.S1) { Assert.False(c.Speed == 0 && times.Trains[i].Kind.Stops, "a car stands beside no platform"); continue; }
                        if (Math.Abs(free) > 5) continue;
                        beside++;
                        Assert.True(free > .05, $"a {times.Trains[i].Kind.Name} train is {free:0.00} m from the platform at {t:0.0} s");
                        if (c.Speed == 0) stood.Add(hub);
                    }
                }
            }
        Assert.True(beside > 100);
        Assert.Equal(3, stood.Count);
    }

    /// <summary>It is as high as the floor of the train, and a car that drives against it stops at its side.</summary>
    [Fact]
    public void It_is_solid()
    {
        var region = RegionBuilder.Build(RegionPlan.Parse(Streets + Station + Rails + "platform side"));
        var (p, ground) = (region.Hubs[0].Platforms.Single(), new World(region));
        for (double s = p.S0 + .5; s < p.S1; s += 2)
            foreach (double off in new[] { Platform.Edge + .1, p.Back - .1 })
            {
                var (x, y) = p.At(s, off);
                Assert.Equal(Platform.High, ground.GroundAt(new((float)x, (float)y), 3).Height, .001);
            }
        var car = new Car(TinyTown.Read("kei"), ground, TinyTown.Rules);
        var (from, to) = (p.At(p.S0 + 8, -8), p.At(p.S0 + 8, p.Back));
        car.Place(new((float)from.X, (float)from.Y), MathF.Atan2((float)(to.Y - from.Y), (float)(to.X - from.X)), 0);
        double nearest = -99;
        for (int i = 0; i < 120 * 5; i++)
        {
            car.Advance(new(car.Latest.Speed < 6 ? 1 : 0, 0), Car.Step);
            p.Line.Locate(car.Latest.InWorld.X, car.Latest.InWorld.Y, out _, out double off);
            nearest = Math.Max(nearest, p.Side * off);
        }
        Assert.InRange(nearest, -4, Platform.Edge - .5);
    }

    /// <summary>Houses, trees and fences leave its land free, and a street that needs it is named.</summary>
    [Theory]
    [InlineData("landmark station on Hon at 100 south\n"), InlineData("landmark station on Hon at 100 south = mainstation\n")]
    public void Nothing_else_stands_on_it(string station)
    {
        Assert.Empty(PlanCheck.Run(Streets + station + Rails + "platform side width=4", null, out _));
        var town = Town(station + Rails + "platform side width=4");
        var p = town.Platforms.Single();
        var land = town.Strips.Where(s => s.Kind == "pave_sidewalk" && s.Line == p.Line).SelectMany(s => s.Plots()).ToArray();
        Assert.NotEmpty(land);
        foreach (var piece in town.Pieces)
            foreach (var solid in piece.Solids())
                Assert.False(land.Any(l => l.Overlaps(solid, .05)), $"{piece.Name} at {piece.X:0.0},{piece.Y:0.0} stands in the platform");
        // its name hangs on both boards, over it and toward the track
        var letters = town.Pieces.Where(q => q.Name.StartsWith("lettering_") && p.Boards.Any(b => p.At(b, p.Back - Platform.BoardBack) is var (x, y) && Math.Abs(x - q.X) + Math.Abs(y - q.Y) < .3)).ToArray();
        Assert.Equal(2, letters.Length);
    }

    [Theory]
    [InlineData(Station + "platform side", "no railway of this hub runs past one")]
    [InlineData(Station + "railway -60,-50 -> 30,-60 -> 260,-50\nplatform side", "no railway of this hub runs past one")]
    [InlineData(Station + Rails + "platform side width=1.5", "2 to 8 m wide")]
    [InlineData(Station + Rails + "platform side\nplatform side", "a platform already")]
    [InlineData(Station + Rails + "platform middle", "platform side [width=<m>]")]
    [InlineData(Station + "road Oku street 122,0 -> 122,-130\n" + Rails + "platform side", "Oku runs through it")]
    public void Check_says_plainly_what_is_wrong(string lines, string says)
    {
        var mistakes = PlanCheck.Run(Streets + lines, null, out _);
        Assert.True(mistakes.Any(m => m.Message.Contains(says)), string.Join("\n", mistakes.Select(m => m.Message)));
    }

    /// <summary>A town that asks for none keeps its rails where they were, right behind the station.</summary>
    [Fact]
    public void Without_the_line_nothing_changes()
    {
        var (plain, with) = (Town(Station + Rails), Town(Station + Rails + "platform side"));
        Assert.Empty(plain.Platforms);
        double Off(Layout t) => t.Railways.Single() is var w ? -w.Line.At(w.Stop!.Value.V, 0).Y : 0;
        Assert.Equal(CityBuilder.StationDepth + PlatformPlan.Usual + Platform.Edge - 13.6, Off(with) - Off(plain), .05);
    }
}
