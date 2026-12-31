using System.Numerics;
using CityCelTest;
using CityGen;
using Effects;
using Xunit;

public class SteamTests
{
    static readonly SteamOutlet Chimney = new(new(10, 20, 17), 1, Vector2.Zero, 0, 7), Pool = new(new(0, 0, 1), 1, new(30, 10), MathF.PI / 2, 8);
    static readonly Vector3 Eye = new(-20, 0, 2);
    static readonly Vector2 Light = 3.6f * Vector2.Normalize(new(1, .4f));

    static PuffCopy[] At(float time, SteamOutlet outlet, float amount = 1, Vector3? eye = null, bool seen = true, Vector2? wind = null)
    {
        var copies = new PuffCopy[2048];
        return copies[..Steam.Write(new[] { outlet }, copies, time, amount, wind ?? Light, eye ?? Eye, (_, _) => seen)];
    }

    /// <summary>One puff followed through its life: its number stays the same.</summary>
    static List<PuffCopy> Life(SteamOutlet outlet)
    {
        float number = At(100, outlet).MinBy(p => p.Place.Z).Info.Y;
        return Enumerable.Range(0, 100).Select(i => At(100 + i * .1f, outlet).Where(p => p.Info.Y == number).ToArray()).TakeWhile(p => p.Length > 0).Select(p => p[0]).ToList();
    }

    [Fact]
    public void A_puff_climbs_swells_and_shrinks_to_nothing()
    {
        foreach (var outlet in new[] { Chimney, Pool })
        {
            var life = Life(outlet);
            float most = life.Max(p => p.Place.W);
            Assert.All(life.Zip(life.Skip(1)), p => Assert.True(p.Second.Place.Z > p.First.Place.Z));
            Assert.True(life[0].Place.W < most * .5f && life[^1].Place.W < most * .2f);
            Assert.InRange(life.FindIndex(p => p.Place.W == most), life.Count * .2, life.Count * .5);
        }
    }

    [Fact]
    public void Puffs_of_a_chimney_merge_into_a_stack_that_ends_in_small_ones()
    {
        for (float t = 0; t < 20; t += .37f)
        {
            var puffs = At(t, Chimney);
            var big = puffs.Where(p => p.Place.W > 1).ToArray();
            Assert.NotEmpty(big);
            Assert.All(big, p => Assert.Contains(puffs, o => o.Info.Y != p.Info.Y && Vector3.Distance(new(o.Place.X, o.Place.Y, o.Place.Z), new(p.Place.X, p.Place.Y, p.Place.Z)) < o.Place.W + p.Place.W));
            Assert.True(puffs.MaxBy(p => p.Place.Z).Place.W < big.Max(p => p.Place.W) * .4f);
        }
    }

    [Fact]
    public void Puffs_get_small_far_away_and_close_to_the_eye()
    {
        float Biggest(Vector3 eye) => At(33, Chimney, eye: eye).Select(p => p.Place.W).DefaultIfEmpty(0).Max();
        Assert.True(Biggest(new(-295, 0, 2)) < Biggest(new(-150, 0, 2)) * .5f);
        Assert.All(At(33, Chimney), p => Assert.DoesNotContain(At(33, Chimney, eye: new(p.Place.X, p.Place.Y, p.Place.Z)), o => o.Info.Y == p.Info.Y));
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
    public void Steam_is_there_at_once() => Assert.InRange(At(0, Chimney).Length, 38, 46);

    [Fact]
    public void The_amount_sets_how_many_puffs_there_are_and_zero_turns_steam_off()
    {
        Assert.Empty(At(33, Chimney, 0));
        Assert.InRange(At(33, Chimney, 2).Length, At(33, Chimney).Length * 1.7, At(33, Chimney).Length * 2.3);
    }

    [Fact]
    public void Outlets_that_are_far_away_or_out_of_view_make_no_puffs()
    {
        Assert.Empty(At(33, Chimney, seen: false));
        Assert.Empty(At(33, Chimney, eye: new(-400, 0, 2)));
    }

    [Fact]
    public void All_puffs_stay_inside_the_ball_that_is_checked_against_the_view()
    {
        foreach (var o in new[] { Chimney, Pool, Chimney with { Strength = .35f } })
            foreach (var wind in new[] { default, Light, Light * 28 })
            for (float t = 0; t < 20; t += .37f)
            {
                var (center, radius) = Steam.Around(o, wind);
                Assert.All(At(t, o, wind: wind), p => Assert.True(Vector3.Distance(center, new(p.Place.X, p.Place.Y, p.Place.Z)) + p.Place.W <= radius));
            }
    }

    [Fact]
    public void Steam_goes_straight_up_in_still_air_and_leans_the_way_the_wind_blows()
    {
        Vector2 Top(Vector2 wind) => At(33, Chimney, wind: wind).OrderByDescending(p => p.Place.Z).Take(12).Aggregate(Vector2.Zero, (sum, p) => sum + new Vector2(p.Place.X - 10, p.Place.Y - 20) / 12);
        Assert.InRange(Top(default).Length(), 0, 1);
        Assert.InRange(Top(new(0, -3.6f)).Y, -6, -3);
        Assert.InRange(Top(new(-100, 0)).X, -32, -15);
    }

    /// <summary>It rose straight up for two meters and only then went with the wind.</summary>
    [Fact]
    public void The_wind_bends_steam_right_above_the_chimney()
    {
        var low = Enumerable.Range(0, 60).SelectMany(t => At(t * .37f, Chimney)).Where(p => p.Place.Z - Chimney.At.Z is > 1 and < 2).ToArray();
        Assert.True(low.Average(p => Along(p, Chimney, Light)) > .45f, $"{low.Average(p => Along(p, Chimney, Light))}");
    }

    static float Along(PuffCopy p, SteamOutlet o, Vector2 wind) => Vector2.Dot(new Vector2(p.Place.X - o.At.X, p.Place.Y - o.At.Y), Vector2.Normalize(wind));

    [Theory]
    [InlineData(3.6f, 0, 1)]
    [InlineData(30, 2.5f, 6)]
    [InlineData(90, 8, 25)]
    public void Steam_leans_more_in_more_wind_and_lies_flat_in_a_storm(float speed, float least, float most)
    {
        var wind = Vector2.Normalize(Light) * speed;
        var puffs = Enumerable.Range(0, 20).SelectMany(t => At(t * .37f, Chimney, wind: wind)).ToArray();
        Assert.InRange(puffs.Max(p => Along(p, Chimney, wind)) / puffs.Max(p => p.Place.Z - Chimney.At.Z), least, most);
        // it is gone sooner, and there are no more puffs for it
        var air = new SteamAir();
        air.Blow(wind, 1);
        air.Blow(wind, 2);
        Assert.InRange(7 / (air.Clock - 1), speed > 80 ? .5f : speed > 20 ? 2 : 6.99f, speed > 80 ? 1.5f : speed > 20 ? 3 : 7.01f);
        Assert.InRange(At(50, Chimney, wind: wind).Length, 38, 46);
    }

    [Fact]
    public void A_storm_tears_the_steam_of_a_pool_into_low_streaks_that_race_and_end_just_beyond_it()
    {
        var wind = Vector2.UnitX * 90;
        var air = new SteamAir();
        air.Blow(wind, 1);
        for (int i = 1; i < 60; i++)
        {
            var puffs = At(air.Clock, Pool, wind: wind);
            Assert.All(puffs, p => Assert.True(p.Place.Z < 2 && p.Place.X < 5 + 4));
            // each has the next one of its streak beside it along the wind
            Assert.All(puffs.Where(p => p.Place.W > .3f), p => Assert.Contains(puffs, o => o.Info.Y != p.Info.Y && Math.Abs(o.Place.X - p.Place.X) is > .3f and < 1 && Math.Abs(o.Place.Y - p.Place.Y) < .5f));
            air.Blow(wind, 1 + i / 60f);
            var next = At(air.Clock, Pool, wind: wind).ToDictionary(p => p.Info.Y, p => p.Place.X);
            Assert.All(puffs.Where(p => next.ContainsKey(p.Info.Y)), p => Assert.True((next[p.Info.Y] - p.Place.X) * 60 > 15));
        }
    }

    /// <summary>Speeds in m/s, and the turn in degrees.</summary>
    [Theory]
    [InlineData(3.6f, 90, 0)]
    [InlineData(90, 3.6f, 0)]
    [InlineData(90, 90, 180)]
    [InlineData(90, 90, 90)]
    [InlineData(3.6f, 3.6f, 180)]
    [InlineData(.001f, 90, 180)]
    public void No_puff_jumps_when_the_wind_changes_at_once(float from, float to, float turn)
    {
        var (sin, cos) = MathF.SinCos(turn * MathF.PI / 180);
        Vector2 before = new(from, 0), after = to * new Vector2(cos, sin);
        foreach (var outlet in new[] { Chimney, Pool })
        {
            var air = new SteamAir();
            for (int i = 1; i <= 60; i++) air.Blow(before, i / 60f);
            var last = Now();
            for (int i = 61; i <= 480; i++)
            {
                air.Blow(after, i / 60f);
                var now = Now();
                foreach (var (number, p) in now)
                    // no faster than a wind of 90 m/s
                    if (last.TryGetValue(number, out var old)) Assert.InRange(Vector3.Distance(new(p.X, p.Y, p.Z), new(old.X, old.Y, old.Z)), 0, 1.5f);
                    else Assert.InRange(p.W, 0, .8f);
                last = now;
                // it swings round, and never stands up on the way
                if (from == to && to > 80 && outlet == Chimney) Assert.InRange(now.Values.Max(p => new Vector2(p.X - outlet.At.X, p.Y - outlet.At.Y).Length()), 20, 40);
            }
            Assert.InRange(Vector2.Distance(air.Wind, after), 0, .01f * Math.Max(from, to));
            Dictionary<float, Vector4> Now() => At(air.Clock, outlet, wind: air.Wind).ToDictionary(p => p.Info.Y, p => p.Place);
        }
    }

    [Fact]
    public void The_ball_that_is_checked_against_the_view_holds_the_steam_in_every_wind()
    {
        foreach (var o in new[] { Chimney, Pool, Pool with { Area = new(35, 17) }, Chimney with { Strength = .35f } })
            for (int speed = 0; speed <= 100; speed += 5)
                for (float t = 0; t < 8; t += .77f)
                {
                    var wind = speed * new Vector2(MathF.Cos(t), MathF.Sin(t));
                    var (center, radius) = Steam.Around(o, wind);
                    Assert.All(At(t, o, wind: wind), p => Assert.True(Vector3.Distance(center, new(p.Place.X, p.Place.Y, p.Place.Z)) + p.Place.W <= radius));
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
        var region = RegionTests.Real();
        var steaming = region.Hubs.SelectMany(h => h.Pieces).Where(p => Catalog.OwnType(p.Name)?.Steam.Count > 0).ToArray();
        var outlets = region.Hubs.SelectMany((h, i) => SteamOutlets.Of(region.Plan.Hubs[i].Name, h, (_, _) => .15f)).ToArray();
        Assert.NotEmpty(steaming);
        Assert.Equal(steaming.Sum(p => Catalog.OwnType(p.Name)!.Steam.Count), outlets.Length);
        Assert.Equal(outlets.Length, outlets.Select(o => o.Seed).Distinct().Count());
        // on the footprint of a building, whichever way it is turned
        Assert.All(outlets, o => Assert.Contains(steaming, p => p.ToWorld(Catalog.Footprint(p.Name)).Contains(o.At.X, o.At.Y)));
        Assert.All(outlets, o => Assert.True(o.At.Z > .15f));
    }
}
