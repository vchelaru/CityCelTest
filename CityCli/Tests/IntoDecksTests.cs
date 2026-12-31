using CityGen;
using Xunit;

namespace CityCli.Tests;

public class IntoDecksTests
{
    [Theory]
    [InlineData(7, 1)]
    [InlineData(25, 0)]
    public void A_tree_that_reaches_into_a_road_on_columns_is_named(double beside, int found)
    {
        City.Open();
        var region = RegionBuilder.Build(RegionPlan.Parse("hub Alpha A at 0,0\nroad Main main -200,-60 -> 200,-60\ndeck High 8.4 -180,0,0 -> -90,0,6 -> 90,0,6 -> 180,0,0"));
        region.Hubs[0].Sections[0].Pieces.Add(new("crown_camphor_1_12", 0, beside, 0, 0));
        Assert.Equal(found, IntoDecks.Find(region, 0, new()).Count(m => m.Message.Contains($"at 0,{beside} reaches ")));
    }
}
