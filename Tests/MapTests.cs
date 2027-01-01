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

    [Fact]
    public void Every_landmark_and_town_is_on_the_map_and_nothing_covers_another_name_or_sign()
    {
        var land = Whole.Plan.Land!.Land;
        // from afar a town has one sign of each kind
        string Sign(Sight s) => s.Town < 0 ? $"{s}" : $"{Whole.Plan.Hubs[s.Town].Name} {(s.Kind is "somemonoya" or "zaimokuya" or "okeya" or "kajiya" or "tateguya" ? "craftsmen" : s.Kind == "gasstand" ? "gas_station" : s.Kind)}";
        var expected = MapSights.In(Whole).Where(s => s.Town < 0 || MapSigns.Has(s.Kind) && s.Kind is not ("carpark" or "bikepark")).Select(Sign).Distinct().Order().ToArray();
        foreach (var kind in new[] { "Watase grandinn", "Watase supermarket", "Watase craftsmen", "Watase gas_station", "Watase diner", "Watase station", "Watase shrine", "Sakura school" }) Assert.Contains(kind, expected);
        int marked = land.Marks.Count(m => m.Kind is "place" or "pass");
        foreach (var (width, height) in Windows)
            foreach (var goal in new (Vector2, string)?[] { null, (new((float)Whole.Plan.Hubs[0].X, (float)Whole.Plan.Hubs[0].Y), "A parcel for somebody") })
            {
                var labels = new MapLabels(new[] { Whole }, View(width, height), width, height, Measure, goal);
                string where = $"in {width} x {height}";
                foreach (var h in Whole.Plan.Hubs) Assert.Single(labels.Names, n => n.Style == MapLabels.Style.Town && n.Text == h.Name);
                Assert.Equal(goal == null ? 0 : 1, labels.Names.Count(n => n.Style == MapLabels.Style.Goal));
                Assert.Equal(expected, labels.Signs.Select(s => Sign(s.Sight)).Order());
                Assert.True(labels.Signs.Count > marked, where);                  // and the volcano, and long bridges
                var all = labels.Names.Select(n => (What: n.Text, n.At)).Concat(labels.Signs.Select(s => (What: s.Sight.Kind, s.At))).ToArray();
                for (int i = 0; i < all.Length; i++)
                {
                    Assert.True(MapLabels.Free(width, height).Holds(all[i].At), $"{all[i]} {where}");
                    for (int k = 0; k < i; k++) Assert.False(all[i].At.Overlaps(all[k].At), $"{all[i]} and {all[k]} {where}");
                }
            }
    }

    [Fact]
    public void A_town_with_many_landmarks_of_every_kind_has_one_sign_of_each_beside_it_and_all_of_them_from_close_by()
    {
        var region = RegionTests.Copy();
        var town = region.Plan.Hubs.First(h => h.Landmarks.Count > 0);
        int index = region.Plan.Hubs.IndexOf(town);
        string[] kinds = { "station", "shrine", "radiotower", "crane", "pagoda", "school", "grandinn", "supermarket", "zaimokuya", "factory", "gasstand", "diner" };
        var one = town.Landmarks[0];
        town.Landmarks.Clear();
        foreach (var kind in kinds.Concat(new[] { "somemonoya", "carpark", "bikepark", "no sign" }))
            for (int i = 0; i < 4; i++) town.Landmarks.Add(one with { Type = kind, At = one.At + town.Landmarks.Count });
        foreach (var (width, height) in Windows)
        {
            var whole = MapLabels.View(region, width, height);
            var labels = new MapLabels(new[] { region }, whole, width, height, Measure);
            string where = $"in {width} x {height}";
            var own = labels.Signs.Where(s => s.Sight.Town == index).ToArray();
            Assert.Equal(kinds.Order(), own.Select(s => s.Sight.Kind).Select(k => k == "somemonoya" ? "zaimokuya" : k).Order());
            var all = labels.Names.Select(n => n.At).Concat(labels.Signs.Select(s => s.At)).ToArray();
            for (int i = 0; i < all.Length; i++)
                for (int k = 0; k < i; k++) Assert.False(all[i].Overlaps(all[k]), $"{all[i]} and {all[k]} {where}");
            // in rows, not in one long one
            Assert.True(own.Max(s => s.At.X1) - own.Min(s => s.At.X0) < own[0].At.Size.X * 7, where);

            var close = MapLabels.Opening(region.Hubs.Zip(region.Plan.Hubs, MapSights.Around).ToArray(), whole, new((float)region.Hubs[index].Bounds.X0 + 5, (float)region.Hubs[index].Bounds.Y0 + 5), width, height);
            Assert.Equal(town.Landmarks.Count, new MapLabels(new[] { region }, close, width, height, Measure).Signs.Count(s => s.Sight.Town == index));
        }
    }

    [Fact]
    public void A_sign_of_a_town_stands_closer_to_it_or_its_name_than_to_any_other_town()
    {
        foreach (var (width, height) in Windows)
        {
            var view = View(width, height);
            var labels = new MapLabels(new[] { Whole }, view, width, height, Measure);
            foreach (var (sight, at) in labels.Signs.Where(s => s.Sight.Town >= 0))
            {
                float Far(int i)
                {
                    var (b, name) = (Whole.Hubs[i].Bounds, labels.Names.First(n => n.Text == Whole.Plan.Hubs[i].Name).At);
                    var (p, q) = (view.ToPicture(b.X0, b.Y1), view.ToPicture(b.X1, b.Y0));
                    return Math.Min(Gap(at, name), Gap(at, new(p.X, p.Y, q.X, q.Y)));
                }
                // a second sign of a town stands beyond the first
                float own = Far(sight.Town) - (labels.Signs.Count(s => s.Sight.Town == sight.Town) - 1) * at.Size.X;
                for (int i = 0; i < Whole.Hubs.Count; i++) if (i != sight.Town) Assert.True(own < Far(i), $"{sight} is as close to {Whole.Plan.Hubs[i].Name} in {width} x {height}");
            }
        }
        static float Gap(Box a, Box b) => new Vector2(Math.Max(Math.Max(a.X0 - b.X1, b.X0 - a.X1), 0), Math.Max(Math.Max(a.Y0 - b.Y1, b.Y0 - a.Y1), 0)).Length();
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

    [Fact]
    public void Every_kind_of_landmark_has_a_sign_that_looks_like_no_other_and_a_new_one_gets_that_of_a_building()
    {
        string[] own = Catalog.Own.Select(t => t.Name).ToArray(), known = Plan.LandmarkTypes.Except(own).ToArray();
        Assert.All(known, k => Assert.True(MapSigns.Has(k), k));
        var signs = known.Concat(new[] { "castle", "volcano", "pass", "bridge", "place", "paint_shop", "gas_station", "repair_shop", "mod_shop", "grandinn", "supermarket", "zaimokuya", "factory", "diner", "carpark", "something new" }).Select(k => MapSigns.Paint(k, 28)).ToArray();
        for (int i = 0; i < signs.Length; i++)
        {
            Assert.True(signs[i].Count(p => p.W > .9f) > 150);
            for (int k = 0; k < i; k++) Assert.True(signs[i].Zip(signs[k]).Count(p => (p.First - p.Second).Length() > .3f) > 150, $"signs {i} and {k}");
        }
        Assert.Equal(signs[^1], MapSigns.Paint("another one", 28));
        foreach (var craft in new[] { "okeya", "kajiya", "tateguya", "somemonoya" }) Assert.Equal(MapSigns.Paint("zaimokuya", 28), MapSigns.Paint(craft, 28));
        Assert.Equal(MapSigns.Paint("gas_station", 28), MapSigns.Paint("gasstand", 28));
        Assert.Equal(MapSigns.Paint("mod_shop", 28), MapSigns.Paint("modshop", 28));
        Assert.Equal(MapSigns.Paint("carpark", 28), MapSigns.Paint("bikepark", 28));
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
