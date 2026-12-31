using CityCelTest;
using Xunit;

namespace CityCli.Tests;

public class CasterIndexTests
{
    [Theory, InlineData("townhouse", .5), InlineData("car", .7), InlineData("tree_1_7", .95)]
    public void Shadows_have_the_same_triangles_with_fewer_corners(string model, double most)
    {
        CityFiles.FindRoot();
        var file = new MeshFile(CityFiles.Model(model), new Palette(CityFiles.Materials));
        var (v, all) = (file.Corners, file.Index);
        var joined = CelModel.ByPlace(v, all);
        Assert.Equal(all.Length, joined.Length);
        for (int i = 0; i < all.Length; i++)
        {
            Assert.Equal(v[all[i]].Position, v[joined[i]].Position);
            // or a shadow would grow by a reflection or a decal, or lose what lies next to one
            Assert.Equal(Palette.IsReflection(v[all[i]]), Palette.IsReflection(v[joined[i]]));
            Assert.Equal(v[all[i]].Normal.ToVector4().W > .1f, v[joined[i]].Normal.ToVector4().W > .1f);
        }
        Assert.InRange(joined.Distinct().Count(), 1, (int)(most * all.Distinct().Count()));
    }
}
