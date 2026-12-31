using CityCelTest;
using Effects;
using Microsoft.Xna.Framework;
using Xunit;
using Flat = System.Numerics.Vector2;

namespace CityCli.Tests;

/// <summary>How the copies of trees tell the shader that they have burnt.</summary>
public class BurntTreesTests
{
    static readonly EffectSettings Settings;
    static readonly PieceModels Models;
    static readonly Flat From = new(512, 1024);

    static BurntTreesTests()
    {
        CityFiles.FindRoot();
        Settings = EffectSettings.Parse(File.ReadAllText(Path.Combine(CityFiles.Root, "effects.txt")));
        Models = new(null, new(CityFiles.Materials));
        foreach (string piece in new[] { "cedars", "shrub" }) foreach (var _ in Models.Load(piece)) { }
    }

    /// <summary>A row of pieces of cedars, 12 m apart, and a bush. from: what they count from.</summary>
    static Batch[] Woods(Flat from) =>
    [
        new(Models["cedars"].Model, [.. Enumerable.Range(0, 12).Select(i => new Copy(new(512 + 12 * i - from.X, 1024 - from.Y, 5, .3f), Copy.Leaning(.1f, 0)))], true, trees: true) { From = from },
        new(Models["shrub"].Model, [new(new Vector4(512 - from.X, 1036 - from.Y, 5, 0))], true, trees: true) { From = from, Small = true },
    ];

    static int[] Levels(Batch[] batches) => [.. batches.SelectMany(b => b.Places.Select(c => (int)c.Lean / 4))];

    [Fact]
    public void Burnt_trees_stay_burnt_when_other_copies_of_them_are_shown_and_are_whole_after_Clear()
    {
        var (near, burnt) = (Woods(From), new BurntTrees());
        burnt.Show(near);
        var fuels = BurntTrees.Around(near, From, Wildfire.Reach, From);
        Assert.Equal(1 + 5 * near[0].Places.Count(c => c.Place.X < 120), fuels.Count(f => f.X < 4 * (512 + 120) || f.High < 3));
        var fire = new Wildfire(new(fuels[7].X, fuels[7].Y, fuels[7].Trunk, new(5, 0)), From);
        fire.Spread(fuels, Settings);
        burnt.Add(fire);
        foreach (var b in fire.Trees!) burnt.Burn(b.Fuel, 7);
        int trunks = Levels(near).Sum(l => Enumerable.Range(0, 5).Count(k => (l >> 3 * k & 7) == 7));
        Assert.True(trunks == fire.Trees.Length && trunks > 0);
        // those can't burn once more
        Assert.Equal(fuels.Count - trunks, BurntTrees.Around(near, From, Wildfire.Reach, From).Count);

        var far = Woods(new(0, 2048));
        burnt.Show(far);
        Assert.Equal(Levels(near), Levels(far));
        burnt.Clear();
        Assert.All(far.SelectMany(b => b.Places), c => Assert.Equal(0, c.Lean));
        burnt.Show(near = Woods(From));
        Assert.All(near.SelectMany(b => b.Places), c => Assert.Equal(0, c.Lean));
    }

    [Fact]
    public void In_the_game_a_tree_burns_and_R_makes_it_whole()
    {
        using var f = new Folder(Folder.Plan[..Folder.Plan.IndexOf("hub Beta")]);
        var (text, code) = f.Draw("wildfire");
        Assert.True(code == 0 && Array.ConvertAll(text.Split(' '), int.Parse) is [0, > 0, 0], text);
    }

    /// <summary>The game plays as the host, and as a guest, with one that has no picture. Over 2 s, because both talk by the real time.</summary>
    [Theory]
    [InlineData("wildfire-host", "newcomer: 1 of True, True\nasked: 2@0, 2, at 812.34 and -1.5\nby the same wreck: , 2\nagain: , 2\nrain: 2\nasked in the rain: , 2\nR: whole, 0")]
    [InlineData("wildfire-guest", "own: 1\njoined: 2, 0\nasks: 1, burns 0\ntold: 1, burnt True, all True\nR: 1\nstill burnt True\nhost's R: 0, burnt 0")]
    public void Players_see_the_fires_of_the_host(string game, string all)
    {
        using var f = new Folder(Folder.Plan[..Folder.Plan.IndexOf("hub Beta")]);
        var (text, code) = f.Draw(game);
        Assert.Equal((all, 0), (text, code));
    }
}
