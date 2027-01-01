using System.Numerics;
using CarPhysics;
using CityCelTest;
using CityGen;
using System.Text.RegularExpressions;
using Traffic;
using Xunit;

/// <summary>
/// Ramps on the town of ramp_town.txt: Nobori leaves the side of the main road Iriguchi and joins the road overhead, Kosoku, beside its traffic, and Kudari leaves
/// that one and comes down beside the avenue Showa. Nothing crosses anything at either end.
/// </summary>
public class RampTests
{
    internal sealed class Town
    {
        public readonly Region Region = RegionBuilder.Build(RegionPlan.Parse(Text));
        public readonly World Ground;
        public Layout Hub => Region.Hubs[0];
        public Deck Kosoku => Hub.Decks.First(d => d.Name == "Kosoku");
        public Ramp Up => Hub.Ramps.First(r => r.Deck.Name == "Nobori");
        public Ramp Down => Hub.Ramps.First(r => r.Deck.Name == "Kudari");
        public Town() => Ground = new(Region);
    }
    internal static readonly string Text = Recording.Read("ramp_town.txt");
    static readonly Lazy<Town> Made = new(() => new());
    internal static Town Rampu => Made.Value;
    static readonly CarValues Kei = TinyTown.Read("kei");

    [Fact]
    public void A_ramp_lies_beside_the_road_that_it_leaves_and_beside_the_one_that_it_joins()
    {
        var (up, down, deck) = (Rampu.Up.Deck, Rampu.Down.Deck, Rampu.Kosoku);
        // 60 m beside the north side of Iriguchi, on the ground, and then 60 m beside the left side of the deck, at its height
        for (double s = 0; s <= Ramp.Lane; s += 5)
        {
            var (a, b) = (up.Line.At(s), up.Line.At(up.Line.Length - s));
            Assert.True(Math.Abs(a.X - (-230 + s)) < .05 && Math.Abs(a.Y - (6 + Deck.Parapet + Ramp.Half)) < .05 && Math.Abs(up.At(s).Z) < .01, $"{s} m after its beginning the ramp is at {a.X:0.00},{a.Y:0.00}, {up.At(s).Z:0.00} m high");
            Assert.True(deck.Line.Locate(b.X, b.Y, out double at, out double off) && Math.Abs(off - (deck.Half + Deck.Parapet + Ramp.Half)) < .05 && Math.Abs(at - (425 - s)) < .1, $"{s} m before its end the ramp is {off:0.00} m beside the deck, at {at:0.0}");
            Assert.Equal(deck.At(at).Z, up.At(up.Line.Length - s).Z, 2);
        }
        Assert.Equal(2, Rampu.Hub.Ramps.Count);
        Assert.Equal(("Kosoku", 455, 1), down.Name == "Kudari" ? Rampu.Down.From : default);
        Assert.Equal(("Showa", -295, -1), Rampu.Down.To);
        // a car can take both: no steeper than 1 in 8, and no bend tighter than 25 m
        foreach (var r in new[] { up, down })
        {
            Assert.True(Enumerable.Range(0, (int)r.Line.Length).Max(s => Math.Abs(r.At(s).Slope)) <= Ramp.Steepest);
            Assert.True(r.Line.Tightest().Radius >= Ramp.Tightest);
        }
    }

    /// <summary>The way of a car that changes from one line to another over some meters.</summary>
    static IEnumerable<Vector3> Change(Func<double, (double X, double Y, double Z)> from, Func<double, (double X, double Y, double Z)> to, double length)
    {
        for (double t = 0; t < length; t += 3)
        {
            double f = t / length, mix = f * f * (3 - 2 * f);
            var (a, b) = (from(t), to(t));
            yield return new((float)(a.X + (b.X - a.X) * mix), (float)(a.Y + (b.Y - a.Y) * mix), (float)(a.Z + (b.Z - a.Z) * mix));
        }
    }

    /// <summary>From the outer lane of Iriguchi up Nobori, along the deck, down Kudari and into the outer lane of Showa.</summary>
    internal static List<Vector3> Way(Town town)
    {
        var (up, down, deck) = (town.Up.Deck, town.Down.Deck, town.Kosoku);
        (double, double, double) On(Deck d, double s, double off = 0) => d.Line.At(s, off) is var (x, y) ? (x, y, d.At(s).Z) : default;
        var way = new List<Vector3>();
        for (double x = -290; x < -230; x += 3) way.Add(new((float)x, 4.4f, 0));
        way.AddRange(Change(t => (-230 + t, 4.4, 0), t => On(up, t), Ramp.Lane));
        for (double s = Ramp.Lane; s < up.Line.Length - Ramp.Lane; s += 3) way.Add(On(up, s) is var (x, y, z) ? new((float)x, (float)y, (float)z) : default);
        way.AddRange(Change(t => On(up, up.Line.Length - Ramp.Lane + t), t => On(deck, 425 - Ramp.Lane + t, 2.1), Ramp.Lane));
        for (double s = 425; s < 455; s += 3) way.Add(On(deck, s, 2.1) is var (x, y, z) ? new((float)x, (float)y, (float)z) : default);
        way.AddRange(Change(t => On(deck, 455 + t, 2.1), t => On(down, t), Ramp.Lane));
        for (double s = Ramp.Lane; s < down.Line.Length - Ramp.Lane; s += 3) way.Add(On(down, s) is var (x, y, z) ? new((float)x, (float)y, (float)z) : default);
        way.AddRange(Change(t => On(down, down.Line.Length - Ramp.Lane + t), t => (-295 + Ramp.Lane - t, 560 - 8.7, 0), Ramp.Lane));
        for (double x = -295; x > -340; x -= 3) way.Add(new((float)x, 560 - 8.7f, 0));
        return way;
    }

    [Fact]
    public void A_car_drives_up_one_ramp_and_down_the_other_at_60_without_touching_anything()
    {
        var (off, high, hits, arrives) = OverheadRoadTests.Drive(Rampu.Ground, Way(Rampu), 60 / 3.6f);
        Assert.True(arrives && off < 1 && high < .12f && !hits, $"{off:0.00} m beside its way, {high:0.00} m above or below it, {(hits ? "hits something" : "hits nothing")}, {(arrives ? "arrives" : "doesn't arrive")}");
    }

    /// <summary>Where the two lie side by side there is one road: no wall, and the wall of each begins where they part.</summary>
    [Fact]
    public void No_wall_stands_between_a_ramp_and_the_road_beside_it()
    {
        var works = Works.In(Rampu.Region).First();
        var (up, deck) = (Rampu.Up.Deck, Rampu.Kosoku);
        // upright faces over the line between the two, seen along the deck
        int Walls(double from, double to) => works.Faces.Count(f => f.Color == "concrete" && Math.Abs(f.A.Z - f.C.Z) > .5f && new[] { f.A, f.C }.All(p =>
            deck.Line.Locate(p.X + works.At.X, p.Y + works.At.Y, out double s, out double off) && s > from && s < to && off > deck.Half - .1 && off < deck.Edge + .1 && p.Z > deck.At(s).Z - .1));
        Assert.Equal(0, Walls(387, 423));
        Assert.True(Walls(300, 350) > 10);
        // and the road is whole from the middle of the deck to the far edge of the ramp, before its lane narrows
        for (double off = 0; off < deck.Edge + 2 * Ramp.Half - .1; off += .5)
            Assert.Contains(works.Faces, f => f.Color == "road" && deck.Line.At(390, off) is var (x, y) && Inside(f, new((float)(x - works.At.X), (float)(y - works.At.Y))));
        static bool Inside(Playground.Face f, Vector2 p)
        {
            Vector2[] c = [new(f.A.X, f.A.Y), new(f.B.X, f.B.Y), new(f.C.X, f.C.Y), new(f.D.X, f.D.Y)];
            return Enumerable.Range(0, 4).All(i => (c[(i + 1) % 4].X - c[i].X) * (p.Y - c[i].Y) - (c[(i + 1) % 4].Y - c[i].Y) * (p.X - c[i].X) >= -1e-3f) || Enumerable.Range(0, 4).All(i => (c[(i + 1) % 4].X - c[i].X) * (p.Y - c[i].Y) - (c[(i + 1) % 4].Y - c[i].Y) * (p.X - c[i].X) <= 1e-3f);
        }
    }

    /// <summary>The lane doesn't begin or end as a step of the wall: over 30 m it grows out of the edge of the road, and narrows into it, and the outer wall comes along.</summary>
    [Fact]
    public void The_lane_of_a_ramp_narrows_to_nothing_over_30_m_where_it_begins_and_where_it_ends()
    {
        var (up, deck) = (Rampu.Up.Deck, Rampu.Kosoku);
        double length = up.Line.Length;
        // from its middle to the left edge of its road: all of it, half of it 15 m before the end, and the edge of the deck at the end
        foreach (var (s, left) in new[] { (0, -up.Edge), (15, (up.Half - up.Edge) / 2), (Ramp.Taper, up.Half), (100, up.Half), (length - Ramp.Taper, up.Half), (length - 15, (up.Half - up.Edge) / 2), (length, -up.Edge) })
            Assert.Equal(left, up.Left(s), 6);
        var works = Works.In(Rampu.Region).First();
        // how far the outer wall of the ramp stands from the edge of the deck's road, so far along the deck
        double Wall(double at) => works.Faces.Where(f => f.Color == "concrete" && Math.Abs(f.A.Z - f.C.Z) > .5f).SelectMany(f => new[] { f.A, f.C })
            .Select(p => deck.Line.Locate(p.X + works.At.X, p.Y + works.At.Y, out double s, out double off) && Math.Abs(s - at) < 1.1 && off > deck.Half - .1 && off < deck.Half + 6 && p.Z > deck.At(s).Z - .1 ? off - deck.Half : double.NaN)
            .Where(off => !double.IsNaN(off)).DefaultIfEmpty(double.NaN).Min();
        Assert.InRange(Wall(425 - Ramp.Taper - 10), 2 * Ramp.Half, 2 * Ramp.Half + Deck.Parapet + .05);
        Assert.InRange(Wall(425 - 15), Ramp.Half - .3, Ramp.Half + .5);
        Assert.InRange(Wall(425), -.05, .3);
        // and the ground that a car drives on ends at that wall: 4 m out there is road 40 m before the end, and nothing 5 m before it
        bool Carries(double at, double off) => deck.Line.At(at, off) is var (x, y) && Rampu.Ground.DeckAt(new((float)x, (float)y)) is { } road && Math.Abs(road.Top - deck.At(at).Z) < .2;
        Assert.True(Carries(385, deck.Half + 4));
        Assert.True(Carries(420, deck.Half - 1));
        Assert.False(Carries(420, deck.Half + 4));
    }

    /// <summary>Beside the lane of a ramp the edge line of a road on the ground is dashes, as it is on a deck: the solid line stops there and begins again behind it.</summary>
    [Fact]
    public void Beside_a_ramp_the_edge_line_of_the_road_is_dashes()
    {
        var marks = Rampu.Hub.Sections.SelectMany(s => s.Marks).ToList();
        // Nobori leaves the north side of Iriguchi from -230 to -170, and Kudari joins the south side of Showa from -235 to -295
        foreach (var (y, from, to) in new[] { (6 - .28, -230.0, -170.0), (560 - 10.5 + .28, -295.0, -235.0) })
        {
            Assert.DoesNotContain(marks, m => m.Kind == "line" && m.Area.Y0 < y && m.Area.Y1 > y && m.Area.X0 < to - .01 && m.Area.X1 > from + .01);
            Assert.Contains(marks, m => m.Kind == "dash" && m.Area.Y0 < y && m.Area.Y1 > y && Math.Abs(m.Area.X0 - from) < .01 && Math.Abs(m.Area.X1 - to) < .01);
            Assert.Contains(marks, m => m.Kind == "line" && m.Area.Y0 < y && m.Area.Y1 > y && Math.Abs(m.Area.X1 - from) < .01);
            Assert.Contains(marks, m => m.Kind == "line" && m.Area.Y0 < y && m.Area.Y1 > y && Math.Abs(m.Area.X0 - to) < .01);
        }
    }

    // ------------------------------------------------------------ traffic
    static TrafficRun Run(int cars) => new(Rampu.Region, Rampu.Ground, TinyTown.Settings(cars, 1), -100, 270);

    /// <summary>The lanes from 60 m before Nobori leaves Iriguchi, up it, along the deck, down Kudari and on along Showa.</summary>
    static Link[] OverBoth(TrafficRun run)
    {
        var net = run.Cars.Map.Hub(0);
        var way = new List<Link> { net.Links.First(l => l.Road == "Iriguchi" && l.Next.Exists(o => o.Road == "Nobori")) };
        foreach (string road in new[] { "Nobori", "Kosoku", "Kudari", "Showa" })
        {
            way.Add(way[^1].Next.First(l => l.Road == road));
            while (!way[^1].Next.Exists(l => l.Road != road && (road != "Kosoku" || l.Road == "Kudari")) && road != "Showa") way.Add(way[^1].Next.First(l => l.Road == road));
        }
        return way.ToArray();
    }

    [Fact]
    public void Lanes_lead_from_the_outer_lane_onto_the_ramp_and_from_its_end_into_the_outer_lane_with_no_crossing()
    {
        var run = Run(0);
        var way = OverBoth(run);
        Assert.DoesNotContain(way, l => l.Kind == LinkKind.Turn);
        // the last 60 m of a ramp are a change of lanes, as on a freeway
        Assert.Equal(["Nobori", "Kudari"], way.Where(l => l.Kind == LinkKind.Shift).Select(l => l.Road));
        Assert.All(way.Where(l => l.Kind == LinkKind.Shift), l => Assert.Equal(Ramp.Lane, l.Length, 0));
        // one line without a jump, on the road all the way
        foreach (var (a, b) in way.Zip(way.Skip(1))) Assert.True(Vector3.Distance(a.At(a.Length), b.At(0)) < .3f, $"{a.Road} ends {Vector3.Distance(a.At(a.Length), b.At(0)):0.0} m from where {b.Road} begins");
        Assert.Empty(CityChecks.Uneven(Rampu.Region, run.Cars.Map, Rampu.Ground).Select(m => m.Message));
        // and the route finder takes them: from Iriguchi to Showa over the deck, since the way around has three lights
        var found = new Router(run.Cars.Map).Find(way[0], new Goal(way[^1]), out float seconds);
        Assert.NotNull(found);
        Assert.Contains(found, l => l.Road == "Nobori");
        Assert.Contains(found, l => l.Road == "Kudari");
        Assert.InRange(seconds, 30, 80);
    }

    [Fact]
    public void A_car_of_the_traffic_drives_up_one_ramp_and_down_the_other_without_stopping()
    {
        var run = Run(1);
        var way = OverBoth(run);
        var car = run.Cars.All[0];
        run.Cars.Put(car, 20, 11, way);
        float slowest = 99, highest = 0;
        string where = "";
        run.Run(75, _ =>
        {
            if (car.On == way[^1] || !way.Contains(car.On!)) return;
            if (car.Speed < slowest) (slowest, where) = (car.Speed, $"on {car.On?.Road} at {car.X:0},{car.Y:0}: {car.Why}");
            highest = Math.Max(highest, car.Height);
        });
        Assert.True(car.On == way[^1] || !way.Contains(car.On!), $"after 75 s the car is on {car.On?.Road}");
        Assert.InRange(highest, 7.5f, 7.8f);
        Assert.True(slowest > 8, $"it slowed down to {slowest * 3.6f:0} km/h {where}");
        Assert.Empty(run.Touched);
        Assert.Empty(run.Off);
    }

    /// <summary>Whoever comes up the ramp lets those on the deck go first, and then joins behind them.</summary>
    [Fact]
    public void A_car_on_a_ramp_waits_for_a_gap_in_the_lane_that_it_joins()
    {
        var run = Run(4);
        var way = OverBoth(run);
        int shift = Array.FindIndex(way, l => l.Kind == LinkKind.Shift);
        var (joins, lane) = (run.Cars.All[0], way[shift + 1]);
        // three in a row on the deck, which pass the end of the ramp while the fourth arrives there
        var deck = run.Cars.Map.Hub(0).Links.First(l => l.Next.Contains(lane) && l.Road == "Kosoku");
        for (int i = 1; i <= 3; i++) run.Cars.Put(run.Cars.All[i], deck.Length - (float)Ramp.Lane - 18 - (i - 2) * 9, 8, [deck, lane, .. way[(shift + 2)..]]);
        run.Cars.Put(joins, way[shift - 1].Length - 18, 8, way[(shift - 1)..]);
        float closest = 99;
        bool waited = false;
        run.Run(30, _ =>
        {
            waited |= joins.On == way[shift - 1] && joins.Speed < 4;
            for (int i = 1; i <= 3; i++) closest = Math.Min(closest, (float)Math.Sqrt((joins.X - run.Cars.All[i].X) * (joins.X - run.Cars.All[i].X) + (joins.Y - run.Cars.All[i].Y) * (joins.Y - run.Cars.All[i].Y)));
        });
        Assert.True(waited, "it didn't slow down before the end of its lane");
        Assert.Empty(run.Touched);
        Assert.True(closest > 3.9f, $"it came as close as {closest:0.0} m to a car on the deck");
        // behind all three
        Assert.True(Enumerable.Range(1, 3).All(i => run.Cars.All[i].Y > joins.Y), "it is not behind the three");
    }

    /// <summary>Five minutes of the town's own traffic: cars choose the ramps by themselves, and nobody gets stuck on one or touches another car there.</summary>
    [Fact]
    public void The_traffic_of_the_town_takes_the_ramps_by_itself()
    {
        var run = Run(30);
        var took = new HashSet<(int, string)>();
        run.Run(300, _ => { foreach (var c in run.Cars.All) if (c.On is { Road: "Nobori" or "Kudari" } on) took.Add((c.Number, on.Road)); });
        Assert.Contains(took, t => t.Item2 == "Nobori");
        Assert.Contains(took, t => t.Item2 == "Kudari");
        Assert.DoesNotContain(run.Stands, s => s.Where.Contains("Nobori") || s.Where.Contains("Kudari") || s.Where.Contains("Kosoku"));
        Assert.DoesNotContain(run.Touched.Concat(run.Off).Concat(run.Gone), t => t.Contains("Nobori") || t.Contains("Kudari") || t.Contains("Kosoku"));
    }

    /// <summary>The player's car, driven by the route finder: it comes from the freeway and wants to Showa.</summary>
    [Fact]
    public void From_the_freeway_the_route_leads_up_the_ramp_and_down_to_the_avenue_at_60_without_a_stop()
    {
        var town = Rampu;
        var map = new RoadMap(town.Region);
        var lane = map.Freeway(0).Links.First(l => l.Leaves is { Forward: true, Lane: 1 });
        var (p, way) = (lane.At(lane.Length - 120), lane.Way(lane.Length - 120));
        var traffic = Regex.Replace(Recording.Read("traffic.txt"), @"(?m)^(cars|\w+_each)(\s+)\S+", m => $"{m.Groups[1]}{m.Groups[2]}{(m.Groups[1].Value == "cars" ? 1 : 0)}");
        string folder = Path.Combine(Path.GetTempPath(), $"drive_{Guid.NewGuid():N}");
        try
        {
            using var run = new DriveRun(folder, _ => town.Ground);
            run.Begin([("handling.txt", Recording.Read("handling.txt")), ("cars/kei.txt", Recording.Read("cars", "kei.txt"))], [("city.txt", Text)],
                Things.InGame(new(5000, 5000), 0, TrafficSettings.Parse(traffic)), traffic, new((float)(lane.X + p.X), (float)(lane.Y + p.Y)), MathF.Atan2(way.Y, way.X), _ => p.Z);
            var driver = new Driver(map, run.Traffic, new(-400, 630), 60 / 3.6f, run.Car);
            float slowest = 99, highest = 0, since = 0;
            var where = Vector2.Zero;
            while (!(run.Car.Latest.InWorld.X < -300 && run.Car.Latest.InWorld.Y > 540) && run.Steps.Count < 120 * 150)
            {
                run.Go(driver.Next(run.Car));
                if ((since += 1 / 120f) > 8 && run.Car.Latest.Speed * 3.6f < slowest) (slowest, where) = (run.Car.Latest.Speed * 3.6f, run.Car.Latest.InWorld);
                highest = Math.Max(highest, run.Car.Latest.Height);
            }
            Assert.True(run.Car.Latest.InWorld.X < -300 && run.Car.Latest.InWorld.Y > 540, $"it is at {run.Car.Latest.InWorld}: {driver.Why}");
            Assert.InRange(highest, 7.5f, 7.9f);
            // it eases off where it moves over into the next lane, as it does when it changes lanes on a freeway
            Assert.True(slowest > 45, $"it slowed down to {slowest:0} km/h at {where}");
        }
        finally { Directory.Delete(folder, true); }
    }

    // ------------------------------------------------------------ what check says
    /// <summary>A plan of a few roads with one ramp from the main road Omote up to the deck Ue, and what is wrong with it.</summary>
    static string Wrong(string ramp, string more = "") => string.Join(" | ", PlanCheck.Run($"""
        hub A あ at 0,0
        road Omote main -300,0 -> 200,0
        road Tate main 200,-150 -> 200,350
        road Shita main -300,-150 -> 200,-150
        road Kita main -300,350 -> 200,350
        road Nishi street -300,-150 -> -300,350
        deck Ue 8.4 0,-144,0 -> 0,-100,4 -> 0,-60,7.6 -> 0,280,7.6 -> 0,310,4 -> 0,344,0
        ramp Nobori {ramp}
        {more}
        """, null, out _).Select(m => $"{m.Line}: {m.Message}"));

    [Fact]
    public void Check_says_nothing_about_a_ramp_that_works() => Assert.Equal("", Wrong("Omote at -250 north -> Ue at 380 left"));

    [Theory]
    // too steep: 7.6 m up on 54 m
    [InlineData("Omote at -120 north -> Ue at 220 left", "8: Nobori is too steep near", "a car needs 1 in 8 or flatter", "Move the place where it leaves Omote and the one where it joins Ue", "m further apart")]
    // too short to merge: the crossing with Tate lies in its lane, and the end of the deck
    [InlineData("Omote at 150 north -> Ue at 380 left", "8: Nobori leaves Omote at 150 with too little room to leave", "from 150 to 210, and Tate crosses and Omote ends there", "Write 122 in place of 150")]
    [InlineData("Omote at -250 north -> Ue at 500 left", "8: Nobori joins Ue at 500 with too little room to merge", "Ue ends there", "Write 488 in place of 500")]
    // not from every road, and only on the side where the traffic drives that way
    [InlineData("Nishi at 100 east -> Ue at 380 left", "8: Nobori leaves or joins Nishi, which is a street: a ramp needs an avenue or a main road")]
    [InlineData("Omote at -250 left -> Ue at 380 left", "8: 'left' is not a side of Omote: north or south")]
    [InlineData("Omoet at -250 north -> Ue at 380 left", "8: there is no road or deck 'Omoet' above this line. A ramp leaves or joins one of: Omote, Tate, Shita, Kita, Ue")]
    public void Check_names_what_is_wrong_with_a_ramp_and_what_to_write(string ramp, params string[] says)
    {
        string wrong = Wrong(ramp);
        Assert.All(says, s => Assert.True(wrong.Contains(s), wrong));
    }

    [Fact]
    public void Check_names_the_building_that_a_ramp_runs_through()
    {
        Assert.Contains("9: the konbini stands where the ramp Nobori runs: move it along Omote, or move that one", Wrong("Omote at -250 north -> Ue at 380 left", "lot on Omote at -150 north = konbini"));
        Assert.Contains("9: the shrine needs the land from -161 to -139 along Omote, 25 m deep, and the ramp Nobori runs over it: move one of them", Wrong("Omote at -250 north -> Ue at 380 left", "landmark shrine on Omote at -150 north"));
    }
}
