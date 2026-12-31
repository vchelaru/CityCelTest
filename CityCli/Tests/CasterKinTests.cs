using CityCelTest;
using Microsoft.Xna.Framework;
using Xunit;

namespace CityCli.Tests;

public class CasterKinTests
{
    static CelModel Model(string name) => new(null, CityFiles.Model(name), Folder.Materials);
    static Batch Standing(CelModel model, bool moves = false) => new(model, [new Copy(new Vector4(1, 2, 0, 0)), new Copy(new Vector4(30, 2, 0, 0))], true, moves, part: true);

    /// <summary>Each word of a street's signs took a draw in every shadow map, 27 of Sakura's 132, for shadows that are the same.</summary>
    [Fact]
    public void Signs_that_differ_in_their_letters_throw_their_shadows_in_one_draw()
    {
        CityFiles.FindRoot();
        CelModel dentist = Model("blade_歯科"), karaoke = Model("blade_カラオケ"), pole = Model("pole_a");
        Assert.Equal(dentist.CasterShape, karaoke.CasterShape);
        Assert.NotEqual(dentist.CasterShape, pole.CasterShape);

        Batch[] all = [Standing(dentist), Standing(pole), Standing(karaoke), Standing(karaoke, moves: true)];
        Assert.Equal(1, CasterKin.Join(all));
        var first = all[0].Model.Triangles <= all[2].Model.Triangles ? all[0] : all[2];
        var other = first == all[0] ? all[2] : all[0];
        Assert.Equal([all[0], all[2]], first.Casters.OrderBy(b => Array.IndexOf(all, b)));
        Assert.Empty(other.Casters);
        Assert.Equal([all[1]], all[1].Casters);
        Assert.Equal([all[3]], all[3].Casters);             // what moves may get another model at any time
    }
}
