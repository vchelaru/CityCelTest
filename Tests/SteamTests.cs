using System.Numerics;
using CityCelTest;
using CityGen;
using Effects;
using Xunit;

public class SteamTests
{
    static readonly SteamOutlet Chimney = new(new(10, 20, 17), 1, Vector2.Zero, 0, 7), Pool = new(new(0, 0, 1), 1, new(30, 10), MathF.PI / 2, 8);
    static readonly Vector3 Eye = new(-20, 0, 2);

    static PuffCopy[] At(float time, SteamOutlet outlet, float amount = 1, Vector3? eye = null, bool seen = true, bool solid = false)
    {
        var copies = new PuffCopy[2048];
        return copies[..Steam.Write(new[] { outlet }, copies, time, amount, eye ?? Eye, (_, _) => seen, solid)];
    }

    /// <summary>One puff followed through its life: its number stays the same.</summary>
    static List<PuffCopy> Life(SteamOutlet outlet, bool solid = false)
    {
        float number = At(100, outlet, solid: solid).MinBy(p => p.Place.Z).Info.Z;
        return Enumerable.Range(0, 100).Select(i => At(100 + i * .1f, outlet, solid: solid).Where(p => p.Info.Z == number).ToArray()).TakeWhile(p => p.Length > 0).Select(p => p[0]).ToList();
    }

    [Fact]
    public void A_puff_rises_spreads_and_fades_out()
    {
        var life = Life(Chimney);
        Assert.InRange(life.Count, 40, 75);
        Assert.All(life.Zip(life.Skip(1)), p => Assert.True(p.Second.Place.Z > p.First.Place.Z && p.Second.Place.W > p.First.Place.W));
        Assert.True(life[^1].Place.Z > Chimney.At.Z + 8);
        Assert.True(life[^1].Info.X < life.Max(p => p.Info.X) / 10);
    }

    [Fact]
    public void A_solid_puff_climbs_swells_and_shrinks_to_nothing_without_fading()
    {
        foreach (var outlet in new[] { Chimney, Pool })
        {
            var life = Life(outlet, true);
            float most = life.Max(p => p.Place.W);
            Assert.All(life, p => Assert.Equal(1, p.Info.X));
            Assert.All(life.Zip(life.Skip(1)), p => Assert.True(p.Second.Place.Z > p.First.Place.Z));
            Assert.True(life[0].Place.W < most * .5f && life[^1].Place.W < most * .2f);
            Assert.InRange(life.FindIndex(p => p.Place.W == most), life.Count * .2, life.Count * .5);
        }
    }

    [Fact]
    public void Solid_puffs_of_a_chimney_merge_into_a_stack_that_ends_in_small_ones()
    {
        for (float t = 0; t < 20; t += .37f)
        {
            var puffs = At(t, Chimney, solid: true);
            var big = puffs.Where(p => p.Place.W > 1).ToArray();
            Assert.NotEmpty(big);
            Assert.All(big, p => Assert.Contains(puffs, o => o.Info.Z != p.Info.Z && Vector3.Distance(new(o.Place.X, o.Place.Y, o.Place.Z), new(p.Place.X, p.Place.Y, p.Place.Z)) < o.Place.W + p.Place.W));
            Assert.True(puffs.MaxBy(p => p.Place.Z).Place.W < big.Max(p => p.Place.W) * .4f);
        }
    }

    [Fact]
    public void Solid_puffs_get_small_far_away_and_close_to_the_eye()
    {
        float Biggest(Vector3 eye) => At(33, Chimney, eye: eye, solid: true).Select(p => p.Place.W).DefaultIfEmpty(0).Max();
        Assert.True(Biggest(new(-295, 0, 2)) < Biggest(new(-150, 0, 2)) * .5f);
        Assert.All(At(33, Chimney, solid: true), p => Assert.DoesNotContain(At(33, Chimney, eye: new(p.Place.X, p.Place.Y, p.Place.Z), solid: true), o => o.Info.Z == p.Info.Z));
    }

    [Fact]
    public void The_steam_style_is_soft_or_puffs_and_a_typo_is_refused()
    {
        string text = File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "effects.txt"));
        string With(string style) => System.Text.RegularExpressions.Regex.Replace(text, @"(?m)^steam_style\s+\S+", "steam_style " + style);
        Assert.False(EffectSettings.Parse(With("soft")).SolidSteam);
        Assert.True(EffectSettings.Parse(With("puffs")).SolidSteam);
        Assert.Contains("soft or puffs, not 'puff'", Assert.Throws<FormatException>(() => EffectSettings.Parse(With("puff"))).Message);
    }

    [Fact]
    public void Steam_of_a_pool_stays_low_and_over_the_pool()
    {
        var puffs = At(50, Pool);
        Assert.True(puffs.Length > 15);
        // turned a quarter: 10 wide and 30 deep, and the wind moves it a little
        Assert.All(puffs, p => Assert.True(p.Place.Z is >= 1 and < 5.5f && p.Place.X is > -5.5f and < 8.5f && p.Place.Y is > -15.5f and < 17));
        Assert.True(puffs.Max(p => p.Place.Y) - puffs.Min(p => p.Place.Y) > 15);
    }

    [Fact]
    public void The_same_time_gives_the_same_steam_and_two_outlets_never_move_in_step()
    {
        Assert.Equal(At(33, Chimney), At(33, Chimney));
        var other = At(33, Chimney with { Seed = 9 });
        Assert.All(At(33, Chimney), p => Assert.DoesNotContain(other, o => Math.Abs(o.Place.Z - p.Place.Z) < .001f));
    }

    [Fact]
    public void Steam_is_there_at_once() => Assert.InRange(At(0, Chimney).Length, 14, 22);

    [Fact]
    public void The_amount_sets_how_many_puffs_there_are_and_zero_turns_steam_off()
    {
        Assert.Empty(At(33, Chimney, 0));
        Assert.InRange(At(33, Chimney, 2).Length, At(33, Chimney).Length * 1.7, At(33, Chimney).Length * 2.3);
    }

    [Fact]
    public void Outlets_that_are_far_away_or_out_of_view_make_no_puffs_and_come_in_slowly()
    {
        Assert.Empty(At(33, Chimney, seen: false));
        Assert.Empty(At(33, Chimney, eye: new(-400, 0, 2)));
        float Strongest(float x) => At(33, Chimney, eye: new(x, 0, 2)).Max(p => p.Info.X);
        Assert.True(Strongest(-295) < Strongest(-250) * .5f);
        Assert.True(Strongest(-250) < Strongest(-150));
    }

    [Fact]
    public void All_puffs_stay_inside_the_ball_that_is_checked_against_the_view()
    {
        foreach (var o in new[] { Chimney, Pool, Chimney with { Strength = .35f } })
            for (float t = 0; t < 20; t += .37f)
            {
                var (center, radius) = Steam.Around(o);
                foreach (bool solid in new[] { false, true })
                    Assert.All(At(t, o, solid: solid), p => Assert.True(Vector3.Distance(center, new(p.Place.X, p.Place.Y, p.Place.Z)) + p.Place.W <= radius));
            }
    }

    [Fact]
    public void A_building_type_says_where_its_steam_comes_out()
    {
        const string size = "width 8\ndepth 9\n";
        Assert.Empty(BuildingType.Parse("plain", size).Steam);
        var two = BuildingType.Parse("bath", size + "steam -2.5 7 7.4 .4\nsteam 0 4 .3 1 6 3 # a pool\n").Steam;
        Assert.Equal(new SteamLine[] { new(-2.5, 7, 7.4, .4, 0, 0), new(0, 4, .3, 1, 6, 3) }, two);
        foreach (var bad in new[] { "steam 1 2 3", "steam 1 2 3 0", "steam 1 2 3 1 5", "steam 1 2 x 1" })
            Assert.Contains("plain.txt:3: write it as: steam", Assert.Throws<FormatException>(() => BuildingType.Parse("plain", size + bad)).Message);
    }

    [Fact]
    public void Every_copy_of_a_building_steams_at_the_right_place_in_its_own_rhythm()
    {
        var region = RegionBuilder.Build(RegionPlan.Parse(File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "city.txt"))));
        var steaming = region.Hubs.SelectMany(h => h.Pieces).Where(p => Catalog.OwnType(p.Name)?.Steam.Count > 0).ToArray();
        var outlets = SteamOutlets.Of(region, (_, _) => .15f);
        Assert.NotEmpty(steaming);
        Assert.Equal(steaming.Sum(p => Catalog.OwnType(p.Name)!.Steam.Count), outlets.Length);
        Assert.Equal(outlets.Length, outlets.Select(o => o.Seed).Distinct().Count());
        // on the footprint of a building, whichever way it is turned
        Assert.All(outlets, o => Assert.Contains(steaming, p => p.ToWorld(Catalog.Footprint(p.Name)).Contains(o.At.X, o.At.Y)));
        Assert.All(outlets, o => Assert.True(o.At.Z > .15f));
    }
}
