using System.Numerics;
using CarPhysics;
using CityCelTest;
using CityGen;
using Xunit;
using Xunit.Abstractions;

/// <summary>The hubs together, and the freeways between them.</summary>
public class RegionTests(ITestOutputHelper output)
{
    public static readonly string Text = File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "city.txt"));
    /// <summary>The sections of its towns.</summary>
    public static readonly (string Name, string Text)[] Sections = CityFiles.Sections(CityFiles.PlanTexts(Path.Combine(AppContext.BaseDirectory, "city.txt")));
    public static readonly Landscape Landscape = OnFiles();
    public static readonly Drawn Drawn = Drawn.Parse(File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "drawn.txt")));
    public static readonly Region Region = Real();
    static readonly World World = new(Region);
    /// <summary>A copy of the plan for what must not change by itself, so that editing city.txt breaks nothing here.</summary>
    public static readonly string FixedText = File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "plan.txt"));
    public static readonly Region Fixed = Build(FixedText);
    public static readonly World FixedWorld = new(Fixed);
    static readonly CarValues Kei = CarValues.Parse(File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "cars", "kei.txt")));
    static Region Build(string text) => RegionBuilder.Build(RegionPlan.Parse(text));

    /// <summary>The region of the fixed plan, made anew: level and small, for what is true in any city.</summary>
    public static Region Copy() => Build(FixedText);

    /// <summary>The region of city.txt on the land of land.txt, made anew.</summary>
    public static Region Real()
    {
        var plan = RegionPlan.Parse(Text, Sections);
        plan.Land = Landscape;
        plan.Drawn = Drawn;
        return RegionBuilder.Build(plan);
    }

    static Landscape OnFiles()
    {
        Kept.Only = File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "land.txt"));        // other tests make small lands at the same time
        Kept.Folder = Path.Combine(AppContext.BaseDirectory, "Content", "Land");
        return new(new Land(Kept.Only));
    }

    [Fact]
    public void The_first_hub_alone_is_laid_out_as_it_was_before_there_were_more()
    {
        var hub = RegionPlan.Parse(FixedText).Hubs[0];
        Assert.Equal(File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "hub1_layout.txt")).Trim(), CityBuilder.Build(hub).ToText().Trim());
    }

    [Fact]
    public void A_freeway_takes_away_from_a_hub_only_what_is_in_its_way()
    {
        // the first hub with freeways: nothing new, and nothing gone but at the two ends of the main road and on the hills around
        // built by the region too, which sets out the benches and planters before the houses that are left
        var plan = RegionPlan.Parse(FixedText);
        plan.Hubs.RemoveRange(1, plan.Hubs.Count - 1);
        plan.Freeways.Clear();
        var hub = RegionBuilder.Build(plan).Hubs[0];
        var alone = hub.Pieces.Select(Key).ToHashSet();
        Assert.Contains(hub.Pieces, p => Catalog.IsLoose(p.Name));
        var now = Fixed.Hubs[0].Pieces.Select(Key).ToHashSet();
        Assert.Subset(alone, now);
        var gone = hub.Pieces.Where(p => !now.Contains(Key(p)) && Catalog.Kind(p.Name) is not ("hill" or "tower" or "mountain")).ToList();
        Assert.All(gone, p => Assert.True(Math.Abs(p.Y) < 26 && p.X is < 12 or > 178, $"{p} is gone"));
        // a lot goes as a whole: no signs without their house
        var houses = hub.Sections.Where(s => s.Title.StartsWith("lot ") && s.Pieces.Exists(p => Catalog.IsBuilding(p.Name))).Select(s => s.Title).ToHashSet();
        Assert.All(Fixed.Hubs[0].Sections.Where(s => houses.Contains(s.Title)), s => Assert.Contains(s.Pieces, p => Catalog.IsBuilding(p.Name)));
        Assert.True(Fixed.Hubs[0].Sections.Count(s => houses.Contains(s.Title)) < houses.Count);
    }

    static string Key(Piece p) => $"{p.Name} {p.X:F2} {p.Y:F2} {p.Z:F2} {p.Turn} {string.Join(',', p.Paint)}";

    [Fact]
    public void A_moved_hub_takes_its_contents_along_and_nothing_else()
    {
        const string at = "at -1200,740";
        Assert.Contains(at, FixedText);
        var moved = Build(FixedText.Replace(at, "at -1210,755"));
        for (int i = 0; i < Fixed.Hubs.Count; i++)
        {
            if (Fixed.Plan.Hubs[i].Name != "Midori") { Assert.Equal(Fixed.Hubs[i].ToText(), moved.Hubs[i].ToText()); continue; }
            // what the freeways take away at the ends may differ a little
            var (x, y) = (Fixed.Plan.Hubs[i].X, Fixed.Plan.Hubs[i].Y);
            bool Inside(Piece p) => Catalog.Kind(p.Name) is not ("hill" or "tower") && p.Y > y + 15 && p.Y < y + 155;
            var before = Fixed.Hubs[i].Pieces.Where(Inside).Select(p => Key(p with { X = p.X - 10, Y = p.Y + 15 })).ToList();
            Assert.True(before.Count > 200);
            Assert.Empty(before.Except(moved.Hubs[i].Pieces.Select(Key)));
        }
    }

    [Fact]
    public void Every_hub_can_be_reached_from_every_other() => Assert.Empty(CityChecks.Unreachable(Region, World));

    [Fact]
    public void Nothing_stands_on_a_freeway_or_its_ends()
    {
        var freeways = new GroundMap(Region.Land);
        Assert.True(Region.Freeways.TrueForAll(f => f.Line.At(300) is var (x, y) && freeways.IsRoad(x, y)));
        Assert.Empty(CityChecks.OnRoads(Region));
        foreach (var p in Region.Land.Pieces.Where(p => Catalog.Kind(p.Name) is "lamp" or "gantry"))
            foreach (var r in p.Solids().Select(s => s.Around).DefaultIfEmpty(new Rect(p.X, p.Y, p.X, p.Y)))
                Assert.True(Region.Freeways.Any(f => f.Line.Locate((r.X0 + r.X1) / 2, (r.Y0 + r.Y1) / 2, out _, out double off) && Math.Abs(off) < .28), $"{p} does not stand on the barrier");
    }

    [Fact]
    public void Every_street_stays_on_the_level_ground_of_its_town() => Assert.Empty(CityChecks.OffLevel(Region.Plan));

    /// <summary>The slope around Yunohana, Midori and Yatsuda lifted three rivers up to 2 m over the ground beside them.</summary>
    [Fact]
    public void No_town_lifts_a_river_over_the_ground_beside_it() => Assert.Empty(CityChecks.Lifted(Region.Plan));

    /// <summary>12 rivers did, along 4.5 km in all: on the sides of mountains, and where their level was evened over a dip.</summary>
    [Fact]
    public void No_river_stands_over_the_ground_beside_it() => Assert.Empty(CityChecks.Raised(Region.Plan));

    /// <summary>6.1 of 57 km did: kept 2.5 m over the sea also far from it, held at a town's height while the land fell away, and with a rail on a wall wherever the land lay 1.6 m lower.</summary>
    [Fact]
    public void No_road_stands_on_a_bank_without_a_reason() => Assert.Empty(CityChecks.Banks(Region));

    [Fact]
    public void Every_street_of_every_hub_has_room_to_pass() => Assert.Empty(CityChecks.Blocked(Region, World));

    [Fact]
    public void A_car_drives_from_the_street_onto_the_floor_of_the_hot_spring()
    {
        float rise = (float)Region.Hubs.Single(h => h.Pieces.Any(p => p.Name == "hotspring")).Rise;
        var spring = Region.All.SelectMany(l => l.Pieces).Single(p => p.Name == "hotspring");
        var edge = spring.ToWorld(Catalog.Footprint("hotspring"));
        var car = new Car(Kei, World, Handling.Parse(File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "handling.txt"))));
        car.Place(new((float)edge.X1 + 3, (float)edge.Y1 - 22), 110 * MathF.PI / 180);
        for (int i = 0; i < 4 * 60 && !edge.Grow(-1.5).Contains(car.State.InWorld.X, car.State.InWorld.Y); i++) car.Advance(new(.6f, 0), 1 / 60f);
        Assert.True(edge.Grow(-1.5).Contains(car.State.InWorld.X, car.State.InWorld.Y), $"it stopped at {car.State.InWorld}");
        Assert.InRange(car.State.Height, rise + GroundMap.Curb - .03f, rise + GroundMap.Curb + .03f);
        Assert.True(car.State.Speed > 3);
    }

    [Fact]
    public void No_car_gets_out_of_a_town() => Assert.Empty(CityChecks.Escapes(Region, World));

    /// <summary>A town that thins out on the land has no railings, and a car drives on over the fields where a street ends. The others keep theirs.</summary>
    [Fact]
    public void A_car_drives_out_of_an_open_town_over_the_land()
    {
        var plan = Region.Plan;
        Assert.Equal(["Sakura", "Shinto", "Shima", "Jokamachi", "Playground", "Watase"], plan.Hubs.Where(plan.Open).Select(h => h.Name));
        for (int i = 0; i < plan.Hubs.Count; i++) Assert.Equal(!plan.Open(plan.Hubs[i]), Region.Hubs[i].Fences.Exists(f => f.Shut));
        int sakura = plan.Hubs.FindIndex(plan.Open);
        var (hub, bounds) = (plan.Hubs[sakura], Region.Hubs[sakura].Bounds);
        var (x, y) = hub.Roads.Find(r => r.Name == "River_road")!.At(12, 0);
        const float heading = 170 * MathF.PI / 180;
        var car = new Car(Kei, World, Handling.Parse(File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "handling.txt"))));
        car.Place(new((float)(hub.X + x), (float)(hub.Y + y)), heading);
        for (int i = 0; i < 90 * 60 && bounds.Grow(30).Contains(car.State.InWorld.X, car.State.InWorld.Y); i++) car.Advance(new(.5f, Math.Clamp(MathF.IEEERemainder(heading - car.State.Heading, MathF.Tau) * 2, -1, 1)), 1 / 60f);
        Assert.False(bounds.Grow(30).Contains(car.State.InWorld.X, car.State.InWorld.Y), $"it stopped at {car.State.InWorld}, {car.State.Speed} m/s, town {bounds}");
    }

    /// <summary>Wherever the edge of a town lies, and its railings with it. A railing right on a whole meter, where the check looks, once stopped nobody.</summary>
    [Theory]
    [InlineData(0)]
    [InlineData(.25)]
    [InlineData(.5)]
    [InlineData(.75)]
    public void No_car_gets_out_of_a_town_whose_edge_has_moved(double by)
    {
        var moved = new Region { Plan = Region.Plan, Land = Region.Land };
        moved.Freeways.AddRange(Region.Freeways);
        moved.Mouths.AddRange(Region.Mouths);
        for (int i = 0; i < Region.Hubs.Count; i++)
        {
            var hub = Region.Hubs[i].Moved(0, 0);
            if (Region.Plan.Open(Region.Plan.Hubs[i])) { moved.Hubs.Add(hub); continue; }           // it has none
            hub.Fences.RemoveAll(Ring().Contains);
            var b = hub.Bounds;
            hub.Bounds = new(b.X0 - by, b.Y0 - by, b.X1 + by, b.Y1 + by);
            hub.Fences.AddRange(Ring());
            List<Fence> Ring() => TownEdge.Railings(Region.Plan.Hubs[i], hub, Region.Freeways, Region.Mouths.Select(m => m.Area)).ToList();
            moved.Hubs.Add(hub);
        }
        Assert.Empty(CityChecks.Escapes(moved, new(moved)));
    }

    /// <summary>With its middle exactly on a railing a circle has no nearest side, and still can't stay there.</summary>
    [Fact]
    public void A_railing_pushes_out_what_stands_right_on_it()
    {
        foreach (var f in Region.Hubs.SelectMany(h => h.Fences).Where(f => f.Shut && f.X0 == f.X1 && f.X0 % .5 == 0).Take(20))
            Assert.InRange(World.PushOut(new((float)f.X0, (float)(f.Y0 + f.Y1) / 2), .7f).Length(), .7f, 2);
    }

    [Fact]
    public void Without_its_railings_a_car_gets_out_of_Tenjin_at_mark_11()
    {
        var open = new Region { Plan = Region.Plan, Land = Region.Land };
        open.Freeways.AddRange(Region.Freeways);
        open.Hubs.AddRange(Region.Hubs.Select((h, i) => Region.Plan.Hubs[i].Name == "Tenjin" ? h.Moved(0, 0) : h));
        var canal = open.Hubs.Single(h => h.Canals.Count > 0);
        canal.Fences.RemoveAll(f => canal.Canals.TrueForAll(c => !c.Area.Grow(.3).Contains(f.X0, f.Y0) || !c.Area.Grow(.3).Contains(f.X1, f.Y1)));
        Assert.Contains("245,-214", Assert.Single(CityChecks.Escapes(open, new(open))).Message);
    }

    /// <summary>For the rain: every river has a surface over its ground, except where a road leads across.</summary>
    [Fact]
    public void Rivers_are_open_to_the_sky_beside_their_bridges()
    {
        int under = 0, open = 0;
        foreach (var f in Region.Freeways)
            for (double s = 0; s < f.Line.Length; s += 4)
            {
                if (f.Over!.Kind(s) != "bridge") continue;
                Vector2 At(double off) => f.Line.At(s, off) is var (x, y) ? new((float)x, (float)y) : default;
                Assert.Null(World.WaterAt(At(0)));
                under++;
                if (World.WaterAt(At(f.HalfAt(s) + 6)) is not { } w) continue;
                open++;
                Assert.InRange(w.Height - World.GroundAt(At(f.HalfAt(s) + 6), float.MaxValue).Height, 0, LandTile.Shallow + .001f);
            }
        Assert.True(under > 50 && open > 20, $"{under} {open}");
    }

    [Fact]
    public void Every_freeway_can_be_driven_both_ways_at_full_speed() => Assert.Empty(CityChecks.Drive(Region, World, Kei, Handling.Parse(File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "handling.txt")))));

    [Theory]
    [InlineData(true, 0)]
    [InlineData(true, 1)]
    [InlineData(false, 0)]
    [InlineData(false, 1)]
    public void The_road_has_no_gap_step_or_sharp_corner_along_the_tour(bool forward, int lane)
    {
        var path = new Tour(Fixed, forward, lane).Path;
        for (int i = 0; i < path.Count; i++)
        {
            Vector2 a = path[i], b = path[(i + 1) % path.Count], c = path[(i + 2) % path.Count], d = Vector2.Normalize(b - a), side = new(-d.Y, d.X);
            Assert.True(Vector2.Dot(d, Vector2.Normalize(c - b)) > MathF.Cos(.03f), $"a corner at {b}");
            for (float t = 0; t < 1; t += .05f)
                foreach (float off in new[] { -1f, 0, 1 })
                    Assert.True(FixedWorld.GroundAt(Vector2.Lerp(a, b, t) + side * off) == (0, Surface.Road), $"no road at {Vector2.Lerp(a, b, t) + side * off}");
        }
    }

    [Theory]
    [InlineData(true, 1, 72)]
    [InlineData(true, 0, 110)]
    [InlineData(true, 1, 110)]
    [InlineData(false, 0, 110)]
    [InlineData(false, 1, 110)]
    public void A_car_drives_the_whole_tour_without_leaving_the_road_or_touching_anything(bool forward, int lane, float kmh)
    {
        var tour = new Tour(Fixed, forward, lane);
        var world = new CityChecks.Watched(FixedWorld);
        var car = new Car(Kei, world, Handling.Parse(File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "handling.txt"))));
        int start = tour.Legs[0].From + 1;
        tour.Begin(start);
        car.Place(tour.Path[start], tour.Heading(start));
        float time = 0, fastest = 0, since = 0;
        int leg = 0;
        // once around, and the first leg again at full speed
        for (int left = tour.Legs.Count + 1; left > 0 && time < 900;)
        {
            car.Advance(tour.Follow(car.State, kmh / 3.6f), 1 / 60f);
            time += 1 / 60f;
            fastest = Math.Max(fastest, car.State.Speed * 3.6f);
            Assert.True(world.Trouble == null, world.Trouble);
            var (freeway, from, to) = tour.Legs[leg];
            if (since == 0 && tour.At >= from && tour.At < to) since = time;
            if (since == 0 || tour.At >= from && tour.At < to) continue;
            output.WriteLine($"{freeway.Plan.Name}: {freeway.Line.Length:0} m in {time - since:0.0} s");
            (since, leg) = (0, (leg + 1) % tour.Legs.Count);
            left--;
        }
        output.WriteLine($"fastest {fastest:0.0} km/h, {time:0} s");
        Assert.True(time < 900);
        Assert.True(kmh < 100 || fastest > 97, $"only {fastest} km/h");
    }
}
