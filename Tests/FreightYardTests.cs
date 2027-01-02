using System.Numerics;
using CarPhysics;
using CityCelTest;
using CityGen;
using Xunit;

/// <summary>A freight yard beside a railway: its loading tracks, what stands on them, and the way in for trucks.</summary>
public class FreightYardTests
{
    static readonly string Plan = File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "..", "..", "..", "..", "Tests", "freight_town.txt"));
    static readonly Lazy<Region> Made = new(() => RegionBuilder.Build(RegionPlan.Parse(Plan)));
    static Layout Town => Made.Value.Hubs[0];
    static Layout.Section Yard(Layout town) => town.Sections.Single(s => s.Landmark?.Type == "freightyard");
    const double Wide = 1.37;                                        // half of the widest car

    [Fact]
    public void Its_plan_has_no_mistakes() => Assert.Empty(PlanCheck.Run(Plan, null, out _));

    /// <summary>Each ends on the rails of the railway, in line with them, bends no tighter than those may, and lies 3.8 m from the next one where wagons stand.</summary>
    [Fact]
    public void Its_tracks_come_off_the_railway()
    {
        var way = Town.Railways.Single();
        Assert.Equal(2, way.Sidings.Count);
        for (int i = 0; i < 2; i++)
        {
            var track = way.Sidings[i];
            var (x, y) = track.Line.At(track.Line.Length);
            Assert.True(way.Line.Locate(x, y, out double v, out double off) && Math.Abs(off) < .05, $"track {i + 1} ends {off:0.00} m beside the railway");
            var (a, b) = (track.Line.Way(track.Line.Length), way.Line.Way(v));
            Assert.True(Math.Abs(a.X * b.Y - a.Y * b.X) < .01, "it ends at an angle");
            for (double s = 4; s < track.Line.Length - 4; s += 2)
            {
                var (p, q) = (track.Line.Way(s - 4), track.Line.Way(s + 4));
                double radius = 8 / Math.Max(Math.Abs(p.X * q.Y - p.Y * q.X), 1e-9);
                Assert.True(radius > 95, $"track {i + 1} has a radius of {radius:0} m at {s:0} m");
            }
            for (double s = track.From; s < track.To; s += 2)
                if (track.Line.At(s) is var (px, py) && way.Line.Locate(px, py, out _, out double beside)) Assert.Equal(RailRules.Apart * (i + 1), Math.Abs(beside), .05);
        }
    }

    /// <summary>No wagon, container or vehicle stands in another one, and the trains that pass touch none.</summary>
    [Fact]
    public void What_stands_there_has_its_room()
    {
        var pieces = Yard(Town).Pieces.SelectMany(p => p.Solids().Select(r => (p.Name, Land: r))).ToArray();
        Assert.Equal(7, pieces.Count(p => p.Name.StartsWith("flatcar_")));
        for (int i = 0; i < pieces.Length; i++)
            for (int k = 0; k < i; k++)
                Assert.False(pieces[i].Land.Overlaps(pieces[k].Land, .02), $"{pieces[i].Name} stands in {pieces[k].Name}, at {pieces[i].Land.Around.X0:0},{pieces[i].Land.Around.Y0:0}");
        var way = Town.Railways.Single().Line;
        foreach (var (name, land) in Town.Pieces.SelectMany(p => p.Solids().Select(r => (p.Name, r))))
            foreach (var (x, y) in land.Corners)
                if (way.Locate(x, y, out double v, out double off) && v > way.A && v < way.B) Assert.True(Math.Abs(off) > Wide + .3 || name.StartsWith("rail"), $"{name} is {Math.Abs(off):0.0} m from the middle of the railway");
        // the wagons stand on their rails, short of where the tracks come together
        foreach (var w in Yard(Town).Pieces.Where(p => p.Name.StartsWith("flatcar_")))
            Assert.Contains(Town.Railways.Single().Sidings, t => t.Line.Locate(w.X, w.Y, out double s, out double off) && Math.Abs(off) < .05 && s - 10 > t.From && s + 10 < t.To);
    }

    /// <summary>From the street through both gates, on the wheels and without touching anything.</summary>
    [Theory]
    [InlineData(-12), InlineData(12)]
    public void One_can_drive_into_it(double beside)
    {
        var (mark, ground) = (Yard(Town).Landmark!, new World(Made.Value));
        var car = new Car(TinyTown.Read("kei"), ground, TinyTown.Rules);
        var (x, y) = mark.Road.At(mark.At + beside, 0);
        car.Place(new((float)x, (float)y), -MathF.PI / 2, 0);                       // it lies south of its street
        for (int i = 0; i < 120 * 12 && y - car.Latest.InWorld.Y < 20; i++)
        {
            car.Advance(new(car.Latest.Speed < 4 ? 1 : 0, 0), Car.Step);
            Assert.Equal(0, car.Knocked);
        }
        Assert.True(y - car.Latest.InWorld.Y >= 20, $"it came {y - car.Latest.InWorld.Y:0.0} m far");
    }

    /// <summary>With a street behind its one end, its tracks come off at the other one.</summary>
    [Fact]
    public void Its_tracks_take_the_end_that_is_free()
    {
        double Joins(string plan) => RegionBuilder.Build(RegionPlan.Parse(plan)).Hubs[0].Railways.Single() is var way && way.Sidings[0].Line is var t && t.At(t.Length) is var (x, _) ? x : 0;
        Assert.True(Joins(Plan) > 420);
        string street = Plan + "road Oku street 450,0 -> 450,-130\nroad Yama street 450,-130 -> 180,-130\n";
        Assert.Empty(PlanCheck.Run(street, null, out _));
        Assert.True(Joins(street) < 300);
        Assert.Contains(PlanCheck.Run(street + "road Naka street 270,0 -> 270,-130\n", null, out _), m => m.Message.Contains("need room beside the railway on one side") && m.Message.Contains("Oku crosses") && m.Message.Contains("Naka crosses"));
    }

    [Theory]
    [InlineData("-> freightyard ->", "->", "no railway of this hub runs past it")]
    [InlineData("landmark freightyard on Hon at 360 south", "", "this hub has none: add a line 'landmark freightyard on ...'")]
    [InlineData("-> freightyard ->", "-> freightyard -> freightyard ->", "railway <x,y>")]
    public void Check_says_plainly_what_is_missing(string from, string to, string says)
    {
        var mistakes = PlanCheck.Run(Plan.Replace(from, to), null, out _);
        Assert.True(mistakes.Any(m => m.Message.Contains(says)), string.Join("\n", mistakes.Select(m => m.Message)));
    }

    [Theory]
    [InlineData("land 40 20\ntracks 4\nwidth 9\ndepth 9", "tracks <1 to 3>"), InlineData("tracks 1\nwidth 9\ndepth 9", "'tracks' is for landmarks")]
    public void A_type_with_wrong_tracks_is_named(string text, string says) => Assert.Contains(says, Assert.Throws<FormatException>(() => BuildingType.Parse("mill", text)).Message);
}
