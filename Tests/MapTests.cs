using System.Numerics;
using CarPhysics;
using CityCelTest;
using CityGen;
using Xunit;

/// <summary>The map that M opens: from a pixel to the land, and from there into a lane.</summary>
public class MapTests
{
    static readonly Region Region = RegionTests.Region;
    static readonly World World = new(Region);
    static readonly CarValues Kei = CarValues.Parse(File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "cars", "kei.txt")));

    [Theory]
    [InlineData(1280, 720)]
    [InlineData(960, 720)]
    [InlineData(500, 1100)]
    [InlineData(3000, 400)]
    public void Everything_is_on_the_map_in_any_window_and_a_pixel_leads_back_to_its_place(int width, int height)
    {
        var view = MapView.Fit(MapView.Around(RegionTests.Fixed), width, height);
        var places = RegionTests.Fixed.Hubs.SelectMany(h => new[] { (h.Bounds.X0, h.Bounds.Y0), (h.Bounds.X1, h.Bounds.Y1) }).Concat(RegionTests.Fixed.Freeways.SelectMany(f => Enumerable.Range(0, 50).Select(i => f.Line.At(f.Line.Length * i / 49))));
        foreach (var (x, y) in places)
        {
            var p = view.ToPicture(x, y);
            Assert.True(p.X > 0 && p.X < width && p.Y > 0 && p.Y < height, $"{x},{y} is at pixel {p}");
            Assert.True(Vector2.Distance(new((float)x, (float)y), view.ToLand(p)) < .01f);
        }
        Assert.True(view.ToPicture(0, 100).Y < view.ToPicture(0, 0).Y && view.ToPicture(100, 0).X > view.ToPicture(0, 0).X);       // north up
    }

    /// <summary>As the game has it, with the playground and the countryside.</summary>
    static readonly Region Whole = new Countryside(Countryside.InCity).AddTo(new Playground(Playground.InCity).AddTo(RegionTests.Real()));
    static readonly (int, int)[] Windows = { (1280, 720), (1920, 1080), (2560, 1440), (960, 720), (500, 1100), (1600, 500) };
    static Vector2 Measure(string s) => new(s.Length * 9, 18);                 // about as wide as the letters of the game
    static MapView View(int width, int height) => MapLabels.View(Whole, width, height);

    [Fact]
    public void All_towns_and_roads_lie_above_the_line_with_the_keys_in_any_window()
    {
        foreach (var (width, height) in Windows)
        {
            var (view, free) = (View(width, height), MapLabels.Free(width, height));
            Assert.True(free.Y1 < height - 20);
            Assert.True(view.X0 >= Whole.Plan.Land!.Land.Bounds.X0, $"{width} x {height} shows land that nobody knows");
            foreach (var b in Whole.Hubs.Select(h => h.Bounds))
                Assert.True(free.Holds(view.ToPicture(b.X0, b.Y0)) && free.Holds(view.ToPicture(b.X1, b.Y1)), $"{b} in {width} x {height}");
            foreach (var f in Whole.Freeways)
                for (double s = 0; s < f.Line.Length; s += 50) Assert.True(free.Holds(view.ToPicture(f.Line.At(s).X, f.Line.At(s).Y)), $"{f.Plan.Name} at {s} in {width} x {height}");
        }
    }

    /// <summary>The user saw 52 signs over Watase, such as "Emptyplot" under a tower: every landmark line had one. Nothing can be done at a landmark, so none has a sign, whatever the zoom.</summary>
    [Fact]
    public void Every_town_and_name_of_the_land_is_on_the_map_no_landmark_or_bridge_has_a_sign_and_nothing_covers_another()
    {
        var land = Whole.Plan.Land!.Land;
        string[] named = MapSights.In(Whole).Select(s => s.Name).Order().ToArray();
        Assert.True(named.Length > land.Marks.Count(m => m.Kind is "place" or "pass"));          // and the volcano
        Assert.All(MapSights.In(Whole), s => Assert.Equal("", s.Kind));
        Assert.True(Whole.Plan.Hubs.Sum(h => h.Landmarks.Count) > 50 && Whole.Freeways.Any(f => MapSights.LongBridges(f).Any()));
        var towns = Whole.Hubs.Zip(Whole.Plan.Hubs, MapSights.Around).ToArray();
        foreach (var (width, height) in Windows)
        {
            foreach (var goal in new (Vector2, string)?[] { null, (new((float)Whole.Plan.Hubs[0].X, (float)Whole.Plan.Hubs[0].Y), "A parcel for somebody") })
            {
                var labels = new MapLabels(new[] { Whole }, View(width, height), width, height, Measure, goal);
                string where = $"in {width} x {height}";
                foreach (var h in Whole.Plan.Hubs) Assert.Single(labels.Names, n => n.Style == MapLabels.Style.Town && n.Text == h.Name);
                Assert.Equal(goal == null ? 0 : 1, labels.Names.Count(n => n.Style == MapLabels.Style.Goal));
                Assert.Empty(labels.Signs);
                Assert.Equal(named, labels.Names.Where(n => n.Style == MapLabels.Style.Sight).Select(n => n.Text).Order());
                for (int i = 0; i < labels.Names.Count; i++)
                {
                    Assert.True(MapLabels.Free(width, height).Holds(labels.Names[i].At), $"{labels.Names[i]} {where}");
                    for (int k = 0; k < i; k++) Assert.False(labels.Names[i].At.Overlaps(labels.Names[k].At), $"{labels.Names[i]} and {labels.Names[k]} {where}");
                }
            }
            // and from close by, in each town
            foreach (var t in towns)
                Assert.Empty(new MapLabels(new[] { Whole }, MapLabels.Opening(towns, View(width, height), new((float)t.X0 + 5, (float)t.Y1 - 5), width, height), width, height, Measure).Signs);
        }
    }

    /// <summary>A sign is on the map only where the player can do something: where a spot opens a place or starts a talk. Made-up landmarks of every kind get none.</summary>
    [Fact]
    public void A_sign_stands_only_where_a_spot_waits_and_of_two_that_would_overlap_the_more_important_one_keeps_its_place()
    {
        var region = RegionTests.Copy();
        var town = region.Plan.Hubs.First(h => h.Landmarks.Count > 0);
        int index = region.Plan.Hubs.IndexOf(town);
        var one = town.Landmarks[0];
        town.Landmarks.Clear();
        foreach (var kind in new[] { "station", "shrine", "radiotower", "crane", "pagoda", "school", "greenhouse", "emptyplot", "carpark", "a new one" })
            for (int i = 0; i < 4; i++) town.Landmarks.Add(one with { Type = kind, At = one.At + town.Landmarks.Count });
        var b = region.Hubs[index].Bounds;
        double x = (b.X0 + b.X1) / 2, y = (b.Y0 + b.Y1) / 2;
        // three at one door, the least important first, and one alone
        Sight[] places = [new("paint_shop", x, y, "Hana's Paint Shop"), new("gas_station", x + 1, y, "Kenji's Gas Station"), new(MapSigns.Talk, x + 2, y, "Mika"), new("mod_shop", b.X0 + 5, b.Y0 + 5, "Miko's Mods")];
        foreach (var (width, height) in Windows)
        {
            var whole = MapLabels.View(region, width, height);
            var close = MapLabels.Opening(region.Hubs.Zip(region.Plan.Hubs, MapSights.Around).ToArray(), whole, new((float)b.X0 + 5, (float)b.Y0 + 5), width, height);
            foreach (var view in new[] { whole, close })
            {
                string where = $"in {width} x {height} at {view.Scale}";
                Assert.Empty(new MapLabels(new[] { region }, view, width, height, Measure).Signs);
                var labels = new MapLabels(new[] { region }, view, width, height, Measure, places: places);
                Assert.All(labels.Signs, s => Assert.Contains(s.Sight, places));
                Assert.Equal(labels.Signs.Count, labels.Signs.Select(s => s.Sight).Distinct().Count());
                var all = labels.Names.Select(n => n.At).Concat(labels.Signs.Select(s => s.At)).ToArray();
                for (int i = 0; i < all.Length; i++)
                    for (int k = 0; k < i; k++) Assert.False(all[i].Overlaps(all[k]), $"{all[i]} and {all[k]} {where}");
                if (view != close) continue;
                // the talk is the most important of the three, and stands where it is
                var talk = Assert.Single(labels.Signs, s => s.Sight.Kind == MapSigns.Talk);
                Assert.True(Vector2.Distance(talk.At.Middle, view.ToPicture(x + 2, y)) < 1, where);
                Assert.Contains(labels.Signs, s => s.Sight.Kind == "mod_shop");
            }
        }
    }

    [Fact]
    public void The_map_opens_on_the_town_of_the_car_and_elsewhere_with_the_closest_town_in_view()
    {
        var towns = Whole.Hubs.Zip(Whole.Plan.Hubs, MapSights.Around).ToArray();
        foreach (var (width, height) in Windows)
        {
            var (whole, free) = (View(width, height), MapLabels.Free(width, height));
            foreach (var t in towns)
            {
                var view = MapLabels.Opening(towns, whole, new((float)t.X0 + 5, (float)t.Y1 - 5), width, height);
                Assert.True(free.Holds(view.ToPicture(t.X0, t.Y1)) && free.Holds(view.ToPicture(t.X1, t.Y0)), $"{t} in {width} x {height}");
                Assert.True(view.Scale > whole.Scale * 4);
            }
            foreach (var f in Whole.Freeways)
            {
                var (x, y) = f.Line.At(f.Line.Length / 2);
                var view = MapLabels.Opening(towns, whole, new((float)x, (float)y), width, height);
                Assert.True(free.Holds(view.ToPicture(x, y)), $"the car on {f.Plan.Name} in {width} x {height}");
                Assert.Contains(towns, t => free.Holds(view.ToPicture((t.X0 + t.X1) / 2, (t.Y0 + t.Y1) / 2)));
            }
        }
    }

    [Fact]
    public void Tunnels_are_marked_from_mouth_to_mouth()
    {
        int tunnels = 0;
        foreach (var f in Whole.Freeways)
        {
            var marked = MapSights.Parts(f, "tunnel").ToArray();
            var mouths = f.Over!.Portals.Select(p => p.S).ToArray();
            Assert.Equal(mouths.Length, marked.Length * 2);
            foreach (var (mouth, end) in mouths.Zip(marked.SelectMany(t => new[] { t.From, t.To }))) Assert.Equal(mouth, end, .2);
            tunnels += marked.Length;
        }
        Assert.True(tunnels > 0);
    }

    /// <summary>Whether somebody who doesn't know the game can name them is asked with the sheet of "citycli map --signs", see the citycli skill.</summary>
    [Fact]
    public void Everything_that_a_spot_opens_and_a_talk_has_a_sign_that_looks_like_no_other_and_the_sheet_has_them_all()
    {
        Assert.Equal(Stories.StoryBook.Opened.Concat(Stories.StoryBook.Signs).Append(MapSigns.Talk).Append(MapSigns.Job).Order(), MapSigns.Kinds.Order());
        Assert.False(MapSigns.Has("shrine") || MapSigns.Has("carpark") || MapSigns.Has(""));
        var signs = MapSigns.Kinds.Select(k => MapSigns.Paint(k, 32)).ToArray();
        var (sheet, wide, high) = MapSigns.Sheet(MapSigns.Kinds, 32);
        Assert.Equal(wide * high, sheet.Length);
        for (int i = 0; i < signs.Length; i++)
        {
            Assert.True(signs[i].Count(p => p.W > .9f) > 200);
            for (int k = 0; k < i; k++) Assert.True(signs[i].Zip(signs[k]).Count(p => (p.First - p.Second).Length() > .3f) > 150, $"signs {i} and {k}");
            var (x, y) = MapSigns.OnSheet(i, 32);
            for (int p = 0; p < signs[i].Length; p++)
                if (signs[i][p].W == 1) Assert.Equal(new Vector3(signs[i][p].X, signs[i][p].Y, signs[i][p].Z), sheet[(y + p / 32) * wide + x + p % 32]);
        }
    }

    /// <summary>The circles of talks/places.txt: a car stands in the middle of each and turns there without touching anything.</summary>
    [Fact]
    public void The_circle_of_every_shop_is_on_free_ground()
    {
        var world = new World(Whole);
        var spots = System.Text.RegularExpressions.Regex.Matches(Recording.Read("talks", "places.txt"), @"(?m)^spot (\w+)\n  place (.+)$");
        Assert.True(spots.Count > 3);
        Assert.All(spots, spot =>
        {
            var at = StoryPlaces.Find(Whole.Plan, spot.Groups[2].Value)!.Value;
            Assert.True(world.PushOut(at, 2, world.StreetAt(at)) == default, $"{spot.Groups[1].Value} {at} {world.PushOut(at, 2, world.StreetAt(at))}");
        });
    }

    /// <summary>
    /// Story Mode leaves the player at home beside Aunt Mari's without money, a free repair or another car, so each kind of shop has one of talks/places.txt a short drive
    /// from that parking spot: 600 m by road, which stays inside her town.
    /// </summary>
    [Theory]
    [InlineData("gas_station")]
    [InlineData("paint_shop")]
    [InlineData("repair_shop")]
    [InlineData("mod_shop")]
    public void Each_kind_of_shop_is_a_short_drive_from_the_home_of_the_story(string kind)
    {
        var plan = RegionTests.Region.Plan;
        var home = plan.Hubs.SelectMany(StoryPlaces.Named).Single(p => p.Name == "aunts_parking");
        var route = new Traffic.Route(RoadMapTests.Map);
        var ways = Recording.Read("talks", "places.txt").ReplaceLineEndings("\n").Split("\n\n").Where(b => b.Contains($"\n  opens {kind}"))
            .Select(b => route.Meters(home.Stop, home.Front, StoryPlaces.Find(plan, System.Text.RegularExpressions.Regex.Match(b, @"(?m)^  place (.+)$").Groups[1].Value)!.Value)).ToArray();
        Assert.True(ways.Length > 0 && ways.Min() < 600, $"{kind}: {string.Join(", ", ways.Select(w => $"{w:0} m"))}");
    }

    [Fact]
    public void A_click_near_a_town_street_a_freeway_or_nothing_ends_in_a_lane()
    {
        // Sakura's Shotengai runs north from 62,0. The click is on the sidewalk east of it, where traffic drives south
        var (at, heading) = Land(68, 40, RegionTests.Fixed, RegionTests.FixedWorld);
        Assert.True(Vector2.Distance(at, new(63.7f, 40)) < 1.5f, $"{at}");
        Assert.Equal(-MathF.PI / 2, heading, .001f);

        // beside a freeway, on its left
        var wangan = RegionTests.Fixed.Freeways.First(f => f.Plan.Name == "Wangan").Line;
        var (x, y) = wangan.At(700, 40);
        (at, heading) = Land(x, y, RegionTests.Fixed, RegionTests.FixedWorld);
        Assert.True(wangan.Locate(at.X, at.Y, out double s, out double off) && Math.Abs(s - 700) < 10 && Math.Abs(off - 6.2) < .1, $"{at}");
        Assert.True(Math.Abs(MathF.IEEERemainder(heading - (float)(wangan.Degrees(s) * Math.PI / 180), MathF.Tau)) < .01f);

        // far from every road
        foreach (var (far, up) in new[] { (0, 900), (-5000, -5000), (3000, 800) }) Land(far, up, RegionTests.Fixed, RegionTests.FixedWorld);
    }

    [Fact]
    public void A_click_anywhere_on_the_land_ends_on_the_closest_road_in_a_lane()
    {
        var land = MapView.Around(Region);
        for (double x = land.X0; x < land.X1; x += 710)
            for (double y = land.Y0; y < land.Y1; y += 710) Land(x, y, Region, World);
        foreach (var hub in Region.Hubs)
        {
            // each click looks at every lane of the land, so a large town gets no more of them than a small one
            double step = Math.Max(87, Math.Max(hub.Bounds.X1 - hub.Bounds.X0, hub.Bounds.Y1 - hub.Bounds.Y0) / 8);
            for (double x = hub.Bounds.X0; x < hub.Bounds.X1; x += step)
                for (double y = hub.Bounds.Y0; y < hub.Bounds.Y1; y += step) Land(x, y, Region, World);
        }
    }

    /// <summary>Where a click at this place puts the car, after looking at everything that must be true there.</summary>
    static (Vector2 Position, float Heading) Land(double x, double y, Region region, World world)
    {
        var click = new Vector2((float)x, (float)y);
        var (at, heading) = LaneSpots.Nearest(region, world, Kei, click);
        string where = $"a click at {x:0},{y:0} leads to {at}, heading {heading * 180 / MathF.PI:0}";
        Vector2 ahead = new(MathF.Cos(heading), MathF.Sin(heading)), left = new(-ahead.Y, ahead.X);

        float over = world.StreetAt(at) + 1;
        // no part of the car touches anything or is off the road
        for (float u = -.5f; u <= .5f; u += .1f)
            for (float v = -.5f; v <= .5f; v += .25f)
            {
                var p = at + ahead * (u * Kei.Length) + left * (v * Kei.Width);
                Assert.True(world.GroundAt(p, over).Surface == Surface.Road, where + " and is off the road");
                Assert.True(world.PushOut(p, .05f, over) == Vector2.Zero, where + " and touches something");
            }

        if (region.Hubs.Exists(h => h.Start is { } s && at == new Vector2((float)s.X, (float)s.Y))) return (at, heading);     // a place that is no town has no lanes
        // in a lane of a road that runs that way, left of its middle
        bool lane = region.Freeways.Any(f => f.Line.Locate(at.X, at.Y, out double s, out double off) && Aligned(f.Line.Way(s), out int way) && Math.Min(Math.Abs(way * off - f.Lane(0, s)), Math.Abs(way * off - f.Lane(1, s))) < .05)
            || region.Plan.Hubs.Any(h => h.Roads.Any(r =>
            {
                if (r.Course != null)
                {
                    if (!r.Locate(at.X - h.X, at.Y - h.Y, out double u, out double beside) || u < r.A || u > r.B || !Aligned(r.Way(u), out int side)) return false;
                    return InLane(r, beside * side);
                }
                double along = r.Vertical ? at.Y - h.Y : at.X - h.X, off = r.Vertical ? h.X + r.C - at.X : at.Y - h.Y - r.C;
                if (along < r.A || along > r.B || !Aligned(r.Vertical ? (0, 1) : (1, 0), out int way)) return false;
                return InLane(r, off * way);
            }));
        bool InLane(Road r, double off)
        {
            // the car keeps clear of the lines: at 0 (not in a one-lane street), in the middle of each half of a main road, and at the side
            double half = Kei.Width / 2;
            bool In(double from, double to) => off - half > from && off + half < to;
            return r.Class switch { "avenue" => In(0, 3.6) || In(3.6, 7) || In(7, 10.5), "alley" => Math.Abs(off) + half < 1.4, "main" => off - half > 0 && off + half < 3 || off - half > 3 && off + half < 6, "street" => off - half > 0 && off + half < 3.5, _ => Math.Abs(off) + half < 2.4 };
        }
        Assert.True(lane, where + ", which is no lane");

        // no other road is much closer; the car may have to go a little further for a free place, past a crossing
        float gone = Vector2.Distance(click, at);
        for (float r = 0; r < gone - 22; r += Math.Max(4, r / 15))
            for (int k = 0; k < 90; k++)
                Assert.False(world.GroundAt(click + r * new Vector2(MathF.Cos(k * MathF.Tau / 90), MathF.Sin(k * MathF.Tau / 90))).Surface == Surface.Road, where + $", but a road is {r:0} m from it");
        return (at, heading);

        bool Aligned((double X, double Y) d, out int way) { double dot = d.X * ahead.X + d.Y * ahead.Y; way = Math.Sign(dot); return Math.Abs(dot) > .9999; }
        static double End(Freeway f, double s) => Math.Min(s, f.Line.Length - s);
    }
}
