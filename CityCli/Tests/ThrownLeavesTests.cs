using Xunit;

namespace CityCli.Tests;

public class ThrownLeavesTests
{
    [Fact]
    public void A_hit_shakes_a_tree_and_the_car_and_a_pushed_one_throw_leaves_out_of_bushes()
    {
        using var f = new Folder(Folder.Plan[..Folder.Plan.IndexOf("hub Beta")]);
        var (text, code) = f.Draw("thrown-leaves");
        Assert.True(code == 0, text);
        Assert.True(Array.ConvertAll(text.Split(' '), int.Parse) is [> 100, > 30, > 10], text);
    }
}
