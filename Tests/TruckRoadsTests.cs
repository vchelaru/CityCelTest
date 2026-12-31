using CityGen;
using Traffic;
using Xunit;

/// <summary>Where delivery trucks drive: the links that are marked wide.</summary>
public class TruckRoadsTests
{
    /// <summary>
    /// A truck never parks, so from every wide link a way over wide ones leads out of the town. Here a round of old streets is wide enough, but only a lane
    /// leads to it: a truck that appeared in the round found no way on and was taken away, as in Jokamachi.
    /// </summary>
    [Fact]
    public void A_round_of_wide_streets_behind_a_narrow_lane_is_not_for_trucks()
    {
        var region = RegionBuilder.Build(RegionPlan.Parse("""
            hub Machi 小町 at 0,0
            road Omote main   -60,0  -> 190,0
            road Nishi main   0,0    -> 0,110
            road Migi  main   130,0  -> 130,110
            road Kita  main   0,110  -> 130,110

            hub Oku 奥 at 730,0 seed=2
            road Iri    main   0,0    -> 80,0
            road Hoso   lane   80,0   -> 80,60
            road Minami old    20,60  -> 140,60
            road Kita   old    20,140 -> 140,140
            road Nishi  old    20,60  -> 20,140
            road Higashi old   140,60 -> 140,140

            hub Hashi 端 at -730,0 seed=3
            road Hiro  main   0,0    -> 130,0
            road Iri   main   0,0    -> 0,65
            road Oku   main   0,65   -> 70,65
            road Soto  main   70,0   -> 70,65

            freeway Toge 峠線 Machi.Omote east -> Oku.Iri west
            freeway Hama 浜線 Machi.Omote west -> Hashi.Hiro east
            """));
        var map = new RoadMap(region);
        var nets = Enumerable.Range(0, map.Hubs).Select(map.Hub).Concat(Enumerable.Range(0, map.Freeways).Select(map.Freeway)).ToArray();
        var round = map.Hub(1).Links.Where(l => l.Road is "Minami" or "Kita" or "Nishi" or "Higashi" && l.Kind == LinkKind.Lane).ToList();
        Assert.True(round.Count >= 8 && round.All(l => !l.Narrow), $"{round.Count} lanes in the round, {round.Count(l => l.Narrow)} narrow");
        Assert.Contains(map.Hub(1).Links, l => l.Road == "Hoso" && l.Narrow);
        Assert.Empty(round.Where(l => l.Wide).Select(l => l.Road).Distinct());
        // between the other two towns, which have no such trap, they still drive
        Assert.Contains(map.Hub(0).Links, l => l.Wide);
        Assert.Contains(map.Hub(2).Links, l => l.Wide);
        // from every wide link a wide one leads on, or the wide beginning of the next network
        Assert.All(nets.SelectMany(n => n.Links).Where(l => l.Wide), l => Assert.True(l.Leaves is { } g ? map.Over(l).Wide : l.Next.Exists(o => o.Wide), $"{l.Network.Name}.{l.Road}"));
    }
}
