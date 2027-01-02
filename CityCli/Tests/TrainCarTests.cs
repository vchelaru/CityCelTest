using CityCelTest;
using Xunit;

/// <summary>The models of the trains.</summary>
public class TrainCarTests
{
    /// <summary>A train over the land is seen from both sides.</summary>
    [Theory]
    [InlineData("traincar"), InlineData("traincar_front")]
    public void A_car_looks_the_same_from_both_sides(string name)
    {
        var mesh = new MeshFile(CityFiles.Model(name), new Palette(CityFiles.Materials));
        int On(int side) => Enumerable.Range(0, mesh.Index.Length / 3).Count(t => Enumerable.Range(t * 3, 3).All(k => mesh.Corners[mesh.Index[k]].Position.Y * side > 1.3f));
        Assert.True(On(-1) > 200);
        // the plain wall is there on both sides, and can be cut into triangles another way
        Assert.InRange(On(1) - On(-1), 0, 4);
    }
}
