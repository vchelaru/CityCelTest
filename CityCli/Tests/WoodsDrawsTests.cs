using CityCelTest;
using Microsoft.Xna.Framework;
using Xunit;
using Flat = System.Numerics.Vector2;

namespace CityCli.Tests;

/// <summary>The trees of the squares far away, all squares in two draws for each model (WoodsDraws). No graphics.</summary>
public class WoodsDrawsTests
{
    static readonly Dictionary<string, (CelModel Round, CelModel Plain)> Models = LandWoods.Models.ToDictionary(n => n, n => (One(n, false), One(n, true)));
    static CelModel One(string name, bool plain) => LandWoods.Model(null, name, Folder.Materials, plain).Last(m => m != null)!;

    /// <summary>A square with so many trees, of which the first ones are shown, and of those the first ones round.</summary>
    static Batch Square(string model, Flat from, int trees, int shown, int round)
    {
        var copies = Enumerable.Range(0, trees).Select(i => new Copy(new Vector4(i, from.X / 1000 + i * 2, 3, i * .1f), Copy.Leaning(.01f * i, 0))).ToArray();
        // every part of the land has its own models of them
        var (full, plain) = from.X > 2000 ? (One(model, false), One(model, true)) : Models[model];
        return new Batch(full, copies, false, part: true, cell: float.PositiveInfinity, trees: true) { From = from, Full = 1, Far = plain, Shown = shown, Round = round };
    }

    static Batch[] Land() =>
    [
        Square("distant_cedars", new(0, 0), 50, 40, 10), Square("distant_tree", new(0, 0), 20, 20, 0), Square("distant_cedars", new(1280, 0), 60, 30, 30),
        Square("distant_cedars", new(2560, 1280), 70, 0, 0), Square("distant_woods_1", new(1280, 0), 9, 5, 2), Square("distant_cedars", new(2560, 2560), 80, 80, 7),
    ];

    /// <summary>Into Watase 74 of 709 draws were the woods far away: two for each square and model, 22,000 trees in all.</summary>
    [Fact]
    public void All_squares_of_a_model_are_two_draws_with_the_same_trees()
    {
        var land = Land();
        var woods = new WoodsDraws();
        var origin = new Flat(1000, -2000);
        Assert.True(woods.Fit(land, origin));

        // cedars round and plain, single trees plain only, leaves round and plain
        Assert.Equal(3, woods.Kinds.Count);
        Assert.Equal(1 + 5, DrawCount.Of(land, default));
        Assert.Equal(land.Sum(b => b.Shown), woods.Count);
        foreach (var kind in woods.Kinds)
        {
            var same = land.Where(b => b.Model.Name == kind.First.Model.Name && b.Shown > 0).ToArray();
            Assert.Same(same[0], kind.First);
            Assert.Equal(kind, woods.With(same[0]));
            foreach (var other in same.Skip(1)) Assert.Null(woods.With(other));
            static IEnumerable<string> Text(IEnumerable<Copy> copies) => copies.Select(c => $"{c.Place} {c.Paint} {c.Lean}");
            IEnumerable<Copy> Shown(Func<Batch, Range> which) => same.SelectMany(b => b.Places[which(b)].Select(c => c.By(new(b.From.X - origin.X, b.From.Y - origin.Y, 0))));
            Assert.Equal(Text(Shown(b => ..b.Round)), Text(woods.Copies[kind.Start..(kind.Start + kind.Round)]));
            Assert.Equal(Text(Shown(b => b.Round..b.Shown)), Text(woods.Copies[(kind.Start + kind.Round)..(kind.Start + kind.Round + kind.Plain)]));
        }
        Assert.Null(woods.With(land[3]));                                   // nothing of it is shown
    }

    [Fact]
    public void The_list_is_made_again_only_when_another_tree_is_shown()
    {
        var land = Land();
        var woods = new WoodsDraws();
        var origin = new Flat(1000, -2000);
        Assert.True(woods.Fit(land, origin));
        Assert.False(woods.Fit(land, origin));
        Assert.False(woods.Fit(land.Append(Square("distant_cherry", default, 5, 0, 0)).ToArray(), origin));
        Assert.Equal(1, woods.Made);

        land[0].Shown--;
        Assert.True(woods.Fit(land, origin));
        Assert.Equal(land.Sum(b => b.Shown), woods.Count);
        land[2].Round--;
        Assert.True(woods.Fit(land, origin));
        land[5].Places[3].Lean = Copy.Burnt(1);                             // a fire, see BurntTrees
        land[5].Changed++;
        Assert.True(woods.Fit(land, origin));
        Assert.Contains(woods.Copies[..woods.Count], c => c.Lean == Copy.Burnt(1));
        var first = woods.Copies[0];
        Assert.True(woods.Fit(land, origin + new Flat(1024, 0)));           // the car's origin jumped: the copies count from there
        Assert.Equal(first.Place.X - 1024, woods.Copies[0].Place.X);
        Assert.False(woods.Fit(land, origin + new Flat(1024, 0)));
        land[1].Shown = 0;
        Assert.True(woods.Fit(land, origin + new Flat(1024, 0)));
        Assert.Equal(2, woods.Kinds.Count);
    }
}
