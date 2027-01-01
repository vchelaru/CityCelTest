using CityCelTest;
using Microsoft.Xna.Framework;
using Xunit;

namespace CityCli.Tests;

public class FarKinTests
{
    static CelModel Model(string name) => new(null, CityFiles.Model(name), Folder.Materials);
    static Batch Standing(string name, bool moves = false) => new(Model(name), [new Copy(new Vector4(1, 2, 0, 0)), new Copy(new Vector4(30, 2, 0, 0))], true, moves, part: true) { Far = Model("far_" + name) };

    /// <summary>Each word of a town's signs took a draw from afar, in the solids and in the outlines, though all words of one length look the same there.</summary>
    [Fact]
    public void Signs_that_look_the_same_from_afar_are_one_draw_there()
    {
        CityFiles.FindRoot();
        Batch[] all = [Standing("blade_歯科"), Standing("blade_カラオケ"), Standing("blade_寿司"), Standing("ramen"), Standing("blade_内科", moves: true)];
        Assert.Equal(all[0].Far!.Look, all[2].Far!.Look);
        Assert.NotEqual(all[0].Far!.Look, all[1].Far!.Look);                // four letters, four blocks
        Assert.NotEqual(0ul, all[3].Far!.Look);

        Assert.Equal(1, FarKin.Join(all));
        var (first, other) = all[0].Afar!.Length > 0 ? (all[0], all[2]) : (all[2], all[0]);
        Assert.Equal([all[0], all[2]], first.Afar!.OrderBy(b => Array.IndexOf(all, b)));
        Assert.Empty(other.Afar!);
        Assert.Null(all[1].Afar);
        Assert.Null(all[3].Afar);
        Assert.Null(all[4].Afar);                                           // what moves may get another model at any time
    }

    /// <summary>The trades of old shops differ in their words, which are blocks from afar. A home that the game makes in code has no file to compare: asking for it stopped the game.</summary>
    [Fact]
    public void Trades_of_one_length_are_one_draw_from_afar_and_homes_made_in_code_stay_their_own()
    {
        CityFiles.FindRoot();
        Batch[] all = [Standing("trade_茶_お茶"), Standing("trade_酒_地酒"), Standing("trade_そば_手打そば"), Standing("home_74"), Standing("rowhome"), Standing("machiya_64"), Standing("machiya_74")];
        Assert.Equal(1, FarKin.Join(all));
        Assert.Equal(2, all[..2].Max(b => b.Afar!.Length));
        foreach (var b in all[2..]) Assert.Null(b.Afar);
        Assert.Equal(0ul, all[3].Far!.Look);
    }
}
