using CityGen;
using Xunit;

namespace CityCli.Tests;

/// <summary>What stands along the lanes of 3 m, in its real models: wares, pots and benches have no body that stops a car, so only a picture would show one driving through them.</summary>
public class NarrowLaneTests
{
    [Fact]
    public void A_car_in_the_middle_of_a_narrow_lane_touches_nothing()
    {
        City.Open();
        var region = City.Build();
        var (shapes, car) = (new Shapes(), City.Car().Values);
        var spots = region.Hubs.Zip(region.Plan.Hubs).SelectMany(h => Tight.Roads(h.Second).SelectMany(r => Tight.Of(h.Second, h.First, r, shapes, car))).ToList();
        Assert.True(spots.Exists(s => s.Piece != "") && spots.Exists(s => s.Into != null), $"{spots.Count} places");
        Assert.Empty(shapes.Missing);
        Assert.Empty(spots.Where(s => s.Left < Tight.Least).Select(s => $"{s.Road.Name} at {s.U:0}, into {s.Into}: {s.Piece}, {s.Left:0.00} m left"));
    }

    /// <summary>A lane from one street to another, with nothing beside it but this piece.</summary>
    static (Plan Hub, Layout Town) With(string piece, double x, double y)
    {
        City.Open();
        var region = RegionBuilder.Build(RegionPlan.Parse("hub Alpha A at 500,0\nroad South street -80,0 -> 80,0\nroad North street -80,80 -> 80,80\nroad Lane narrow 0,0 -> 0,80\narea park -80,0 -> 80,80 built=0"));
        var town = region.Hubs[0];
        foreach (var s in town.Sections) s.Pieces.Clear();
        town.Sections[0].Pieces.Add(new(piece, 500 + x, y, 0, 0));
        return (region.Plan.Hubs[0], town);
    }

    static List<Tight.Spot> Spots((Plan Hub, Layout Town) at) => Tight.Of(at.Hub, at.Town, Tight.Roads(at.Hub).Single(), new(), City.Car().Values);

    [Theory]
    [InlineData(1.2, true)]
    [InlineData(2.6, false)]
    public void A_crate_in_a_lane_is_named_where_it_stands(double beside, bool close)
    {
        var least = Spots(With("crate", beside, 40)).Where(s => s.Into == null).MinBy(s => s.Left)!;
        Assert.Equal((close, "crate", true), (least.Left < Tight.Least, least.Piece, Math.Abs(least.U - 40) < 3));
    }

    [Fact]
    public void Poles_across_a_street_are_in_the_way_only_of_those_who_turn_there()
    {
        var at = With("pole_a", 6, 0);
        foreach (int y in new[] { -3, -1, 2 }) at.Town.Sections[0].Pieces.Add(new("pole_a", 506, y, 0, 0));
        var around = Spots(at).Where(s => s.Into == "South").ToList();
        Assert.Equal(2, around.Count);
        Assert.Contains(around, s => s.Left < Tight.Least && s.Piece == "pole_a");
        Assert.Contains(around, s => s.Left > Tight.Least);
    }

    [Fact]
    public void Check_names_what_is_too_close_and_a_model_that_nobody_can_measure()
    {
        string Said(string piece) { var (hub, town) = With(piece, 1.2, 40); return Assert.Single(Tight.Town.Of(hub, town, new()).Mistakes()).Message; }
        Assert.StartsWith("a crate leaves a car only ", Said("crate"));
        Assert.Contains("because the model unheard_of isn't exported yet", Said("unheard_of"));
    }
}
