using System.Numerics;
using CarPhysics;
using CityCelTest;
using CityGen;
using Xunit;
using Xunit.Abstractions;

/// <summary>The paddy valley with its dirt tracks, at its place in the city.</summary>
public class CountrysideTests(ITestOutputHelper output)
{
    static readonly CarValues Kei = CarValues.Parse(Recording.Read("cars", "kei.txt"));
    static readonly Handling Rules = Handling.Parse(Recording.Read("handling.txt"));
    static readonly Region Alone = RegionTests.Region;                       // the city without it
    static readonly World AloneWorld = new(Alone);
    static readonly Countryside Place = new(Countryside.InCity);
    static readonly Region City = Place.AddTo(RegionTests.Real());
    static readonly World Ground = new(City, null, Place);
    static Rect Land => City.Hubs[^1].Bounds;
    static Vector2 At(CarState s) => s.InWorld - Place.At;

    /// <summary>Tires stir up dust where the ground is drawn as dirt or a dry field, and nowhere else. Its grid is coarser than the shapes, so their edges may differ.</summary>
    [Fact]
    public void Only_tracks_and_dry_fields_are_dusty()
    {
        var drawn = Enumerable.Range(0, Countryside.Tiles * Countryside.Tiles).SelectMany(k => Place.Tile(k % Countryside.Tiles, k / Countryside.Tiles))
            .Select(s => (s.Color, At: s.Shape.Aggregate(Vector3.Zero, (sum, c) => sum + c.At) / s.Shape.Length)).ToLookup(s => s.Color, s => Place.Dusty(new(s.At.X, s.At.Y)));
        float Share(string color) => drawn[color].Average(dusty => dusty ? 1f : 0);
        foreach (string color in new[] { "dirt", "wheat", "stubble" }) Assert.True(Share(color) > .9f, $"{color}: {Share(color)}");
        foreach (string color in new[] { "grass", "rice", "water", "litter", "bank" }) Assert.True(Share(color) < .1f, $"{color}: {Share(color)}");
    }

    /// <summary>Rain falls on the surface of the stream and the paddies where it is drawn.</summary>
    [Fact]
    public void Water_is_as_high_as_it_is_drawn()
    {
        var wet = Enumerable.Range(0, Countryside.Tiles * Countryside.Tiles).SelectMany(k => Place.Tile(k % Countryside.Tiles, k / Countryside.Tiles)).Where(s => s.Color == "water")
            .Select(s => s.Shape.Aggregate(Vector3.Zero, (sum, c) => sum + c.At) / s.Shape.Length).ToArray();
        var found = wet.Select(p => (p.Z, At: Place.Ground.WaterAt((double)p.X + Place.At.X, (double)p.Y + Place.At.Y))).Where(w => w.At != null).ToArray();
        Assert.True(found.Length > wet.Length * .8f, $"{found.Length} of {wet.Length}");
        // at the shore the drawn surface bends down to the ground
        float same = found.Average(w => MathF.Abs(w.Z - w.At!.Value.Height) < .03f ? 1f : 0);
        Assert.True(same > .95f, $"{same}");
    }

    /// <summary>The small truck at the farm stands where no road is, and only its house is close.</summary>
    [Fact]
    public void No_tree_burns_beside_a_parked_truck()
    {
        var all = new List<Standing>();
        Ground.Standing(Place.At + new Vector2(56.5f, 1.5f), 3, all);
        var truck = all.Single(s => s.Kind == "truck");
        var near = (World)Ground.From(Place.At);
        var trees = Enumerable.Range(0, 360).Select(i => (Far: 2 + i / 24, Way: i * MathF.Tau / 24)).Select(t => new Effects.Fuel(t.Far, 0, 0,
            new((float)truck.X - Place.At.X + t.Far * MathF.Cos(t.Way), (float)truck.Y - Place.At.Y + t.Far * MathF.Sin(t.Way), truck.Height), 8, 2)).ToList();
        var left = Burnable.Only(trees, near, 5);
        Assert.NotEmpty(left);
        Assert.All(left, f => Assert.True(f.X > 5, $"one {f.X} m from it"));
    }

    /// <summary>What a drive was like. Kick: the hardest push up, in g. Gap: the most that a wheel in the air was above the ground.</summary>
    sealed record Trip(bool Arrived, float Seconds, float Roll, float Off, float Kick, float Air, string Where);

    /// <summary>Steers along a track at a speed, as a driver who looks ahead.</summary>
    static Trip Follow(Countryside.Track t, float kmh, int way, float from, float length, CarValues? values = null)
    {
        var car = new Car(values ?? Kei, Ground, Rules);
        var (p, d) = t.On(from);
        car.Place(p + Place.At, MathF.Atan2(d.Y * way, d.X * way));
        float s = from, gone = 0, roll = 0, off = 0, kick = 0, air = 0, flying = 0, time = 0, rising = 0;
        string where = "";
        while (gone < length)
        {
            var at = At(car.Latest);
            float ahead = 0;
            while (ahead < 3 && Vector2.Dot(at - t.On(s).At, t.On(s).Way * way) > .25f) { s += .25f * way; gone += .25f; ahead += .25f; }
            float speed = car.Latest.Speed;
            var to = t.On(s + way * (2.5f + speed * .45f)).At - at;
            float turn = MathF.IEEERemainder(MathF.Atan2(to.Y, to.X) - car.Latest.Heading, MathF.Tau);
            // slower where it bends, and braking for it in time
            float wanted = kmh / 3.6f;
            for (float u = 0; u < 45; u += 3)
            {
                float bend = MathF.Acos(Math.Clamp(Vector2.Dot(t.On(s + way * (u - 4)).Way, t.On(s + way * (u + 4)).Way), -1, 1)) / 8;
                wanted = Math.Min(wanted, MathF.Sqrt(3.5f / Math.Max(bend, .001f) + 2 * 3 * Math.Max(u - 3, 0)));
            }
            car.Advance(new(Math.Clamp((wanted - speed) * .8f, -1, 1), Math.Clamp(turn * 2.2f, -1, 1), true), Car.Step);
            time += (float)Car.Step;
            var now = car.Latest;
            float push = (car.Motion.Rising - rising) / (float)Car.Step / 9.81f + 1;
            rising = car.Motion.Rising;
            if (time > .5f && push > kick) (kick, where) = (push, $"{At(now).X:0},{At(now).Y:0}");
            roll = Math.Max(roll, MathF.Abs(MathF.IEEERemainder(now.Roll, MathF.Tau)));
            off = Math.Max(off, Vector2.Distance(At(now), t.On(s).At));
            flying = car.Contacts.ToArray().Any(c => c.Touches) ? 0 : flying + (float)Car.Step;
            air = Math.Max(air, flying);
            if (time > length / (kmh / 3.6f) * 3 + 15 || roll > 1.4f) return new(false, time, roll, off, kick, air, $"{At(now).X:0},{At(now).Y:0}");
        }
        return new(true, time, roll, off, kick, air, where);
    }

    [Theory]
    [InlineData(20)]
    [InlineData(40)]
    [InlineData(60)]
    public void The_car_drives_every_track_both_ways(int kmh)
    {
        foreach (var t in Place.Tracks)
            foreach (int way in new[] { 1, -1 })
            {
                var trip = Follow(t, kmh, way, t.Closed || way > 0 ? 3 : t.Points.Length - 3, t.Closed ? t.Points.Length : t.Points.Length - 8);
                output.WriteLine($"{t.Name} {(way > 0 ? "on" : "back")} {kmh}: {trip}");
                Assert.True(trip.Arrived && trip.Roll < .5f && trip.Off < 2.6f && trip.Kick < 6, $"{t.Name} {way}: {trip}");
            }
    }

    [Theory]
    [InlineData("sports", 30)]
    [InlineData("sports", 50)]
    [InlineData("offroad", 40)]
    [InlineData("offroad", 70)]
    [InlineData("van", 30)]
    [InlineData("van", 50)]
    // the sports car is low: on a crest its belly hits the ground
    public void The_other_cars_drive_every_track_too(string name, int kmh)
    {
        var values = CarValues.Parse(Recording.Read("cars", name + ".txt"));
        foreach (var t in Place.Tracks)
            foreach (int way in new[] { 1, -1 })
            {
                var trip = Follow(t, kmh, way, t.Closed || way > 0 ? 3 : t.Points.Length - 3, t.Closed ? t.Points.Length : t.Points.Length - 8, values);
                output.WriteLine($"{t.Name} {(way > 0 ? "on" : "back")} {kmh}: {trip}");
                Assert.True(trip.Arrived && trip.Roll < .5f && trip.Off < 2.6f && trip.Kick < (name == "sports" ? 10 : 6), $"{t.Name} {way}: {trip}");
            }
    }

    [Fact]
    public void It_gets_back_to_a_track_from_the_fields_the_ditch_and_the_stream()
    {
        var stuck = new List<string>();
        int n = 0;
        for (float x = -185; x <= 185; x += 18.5f)
            for (float y = -185; y <= 185; y += 18.5f)
                foreach (float degrees in new[] { 20f, 200f })
                {
                    var from = new Vector2(x, y);
                    if (Place.Wooded(from) || Place.ToTrack(from) < 3 || Ground.PushOut(from + Place.At, 2) != Vector2.Zero) continue;
                    n++;
                    if (!Out(from, degrees)) stuck.Add($"{x},{y} heading {degrees}");
                }
        foreach (float y in new[] { -150f, -100f, -60f, 0f, 50f, 90f }) { n++; if (!Out(new(6 + 9 * MathF.Sin((y + 40) / 62), y), 90)) stuck.Add($"stream at {y}"); }
        var loop = Place.Tracks[0];
        for (float s = loop.Closest(new(-26, -112)); s < loop.Closest(new(-31, -50)); s += 12) { n++; var (p, w) = loop.On(s); if (!Out(p + new Vector2(w.Y, -w.X) * 3.3f, MathF.Atan2(w.Y, w.X) * 180 / MathF.PI)) stuck.Add($"ditch at {p}"); }
        output.WriteLine($"{n} places, stuck: {string.Join("; ", stuck)}");
        Assert.True(n > 60);
        Assert.Empty(stuck);

        // toward the closest track with the gas down, and back a little when it stands still
        bool Out(Vector2 from, float degrees) => Place.Tracks.SelectMany(t => t.Points.Where((_, i) => i % 40 == 0).Append(t.Points.MinBy(p => Vector2.DistanceSquared(p, from))))
            .OrderBy(p => Vector2.DistanceSquared(p, from)).Take(6).Any(goal => Returns(from, degrees, goal));

        bool Returns(Vector2 from, float degrees, Vector2 goal)
        {
            var car = new Car(Kei, Ground, Rules);
            car.Place(from + Place.At, degrees * MathF.PI / 180);
            float slow = 0, back = 0;
            for (int i = 0; i < 120 * 40; i++)
            {
                var s = car.Latest;
                if (Place.ToTrack(At(s)) < 1.5f) return true;
                var to = goal - At(s);
                float turn = MathF.IEEERemainder(MathF.Atan2(to.Y, to.X) - s.Heading, MathF.Tau);
                slow = MathF.Abs(s.Speed) < .4f ? slow + 1 / 120f : 0;
                if (slow > 1.2f) (back, slow) = (back > 0 ? 0 : 1.6f, 0);
                back -= 1 / 120f;
                car.Advance(back > 0 ? new(-1, -Math.Clamp(turn * 2, -1, 1)) : new(s.Speed > 9 ? 0 : 1, Math.Clamp(turn * 2, -1, 1)), Car.Step);
                if (MathF.Abs(MathF.IEEERemainder(s.Roll, MathF.Tau)) > 1.3f) return false;
            }
            return false;
        }
    }

    [Fact]
    public void The_ground_has_no_steps_and_its_slope_no_jumps()
    {
        float step = 0, bend = 0;
        string where = "";
        foreach (float y in new[] { -163.13f, -90.4f, -20.7f, 41.2f, 74.9f, 110.6f })
        {
            var last = Ground.GroundAt(Place.At + new Vector2(-203, y), 100);
            for (float x = -203; x < 203; x += .002f)
            {
                var g = Ground.GroundAt(Place.At + new Vector2(x, y), 100);
                if (MathF.Abs(g.Height - last.Height) > step) (step, where) = (MathF.Abs(g.Height - last.Height), $"{x:0.0},{y}");
                bend = Math.Max(bend, Vector2.Distance(g.Slope, last.Slope));
                last = g;
            }
        }
        float steep = 0;
        for (float x = -200; x < 200; x += .5f)
            for (float y = -200; y < 200; y += .5f)
                if (Ground.GroundAt(Place.At + new Vector2(x, y), 100).Slope.Length() is var s && s > steep) (steep, where) = (s, $"{where.Split(' ')[0]} and {x},{y}: {s:0.00}");
        output.WriteLine($"in 2 mm: {step * 1000:0.0} mm up, slope changes by {bend:0.0000}, steepest at {where}");
        Assert.True(step < .005f && bend < .025f, $"{step} {bend}");
    }

    [Fact]
    public void What_is_drawn_lies_on_what_the_car_drives_on_without_gaps()
    {
        double area = 0;
        float most = 0, track = 0, open = 0;
        int triangles = 0;
        string where = "", onTrack = "";
        for (int i = 0; i < Countryside.Tiles; i++)
            for (int j = 0; j < Countryside.Tiles; j++)
                foreach (var (shape, color) in Place.Tile(i, j))
                {
                    triangles += shape.Length - 2;
                    for (int k = 1; k + 1 < shape.Length; k++) area += ((double)(shape[k].At.X - shape[0].At.X) * (shape[k + 1].At.Y - shape[0].At.Y) - (double)(shape[k].At.Y - shape[0].At.Y) * (shape[k + 1].At.X - shape[0].At.X)) / 2;
                    var middle = shape.Aggregate(Vector3.Zero, (a, c) => a + c.At) / shape.Length;
                    if (color == "water" || Vector2.Distance(new(middle.X, middle.Y), new(6, -38.5f)) < 4) continue;       // under water, or under the bridge
                    float off = MathF.Abs(middle.Z - Place.Height(new(middle.X, middle.Y)));
                    if (off > most) (most, where) = (off, $"{middle.X:0.0},{middle.Y:0.0} {color}");
                    if (color != "bank") open = Math.Max(open, off);
                    if (color is "dirt" or "verge") if (off > track) (track, onTrack) = (off, $"{middle.X:0.0},{middle.Y:0.0} {color}");
                }
        output.WriteLine($"{triangles} triangles, {area:0.00} m2, off by at most {most * 1000:0} mm, {open * 1000:0} mm where it is not steep, on tracks {track * 1000:0} mm, worst at {where} and {onTrack}");
        Assert.Equal(4 * Countryside.Half * Countryside.Half, area, 1.0);
        Assert.True(most < .12f && open < .1f && track < .03f, $"{most} {track}");
    }

    [Fact]
    public void Nothing_solid_stands_on_a_track_and_every_model_is_known()
    {
        foreach (var t in Place.Tracks)
            for (int s = 0; s < t.Points.Length; s++)
                Assert.True(Ground.PushOut(t.Points[s] + Place.At, 1.7f) == Vector2.Zero, $"{t.Name} at {t.Points[s]}");
        Assert.Empty(City.Hubs[^1].Pieces.Select(p => p.Name).Distinct().Except(Countryside.Models));
        output.WriteLine(string.Join(", ", City.Hubs[^1].Pieces.GroupBy(p => p.Name).Select(g => $"{g.Key} {g.Count()}")));
    }

    [Fact]
    public void The_city_is_as_it_was_and_nothing_else_stands_there()
    {
        for (int i = 0; i < Alone.Hubs.Count; i++) Assert.Equal(Alone.Hubs[i].ToText(), City.Hubs[i].ToText());
        // only the railings of the road that passes it follow the ground there
        static string But(Layout land) => string.Join('\n', land.ToText().Split('\n').Where(l => !l.StartsWith("rail ")));
        Assert.Equal(But(Alone.Land), But(City.Land));
        var land = Land.Grow(5);
        var inside = Alone.All.SelectMany(l => l.Pieces).Where(p => land.Grow(p.Name == "hill" ? 65 : 10).Contains(p.X, p.Y)).ToArray();
        output.WriteLine(string.Join("; ", inside.Take(20)));
        Assert.Empty(inside);
        Assert.DoesNotContain(Alone.All.SelectMany(l => l.Marks), m => m.Area.Overlaps(land));
        Assert.False(new Playground(Playground.InCity).AddTo(new Region { Plan = new RegionPlan(), Land = new Layout { Bounds = default } }).Hubs[0].Bounds.Overlaps(Land.Grow(40)));
    }

    [Fact]
    public void A_click_on_it_leads_to_its_start_and_clicks_elsewhere_where_they_did()
    {
        var both = Place.AddTo(new Playground(Playground.InCity).AddTo(RegionTests.Copy()));
        var before = new Playground(Playground.InCity).AddTo(RegionTests.Copy());
        World with = new(both, null, Place), without = new(before);
        for (double x = Land.X0; x <= Land.X1; x += 73)
            for (double y = Land.Y0; y <= Land.Y1; y += 73)
                Assert.Equal((Countryside.Start.Position + Place.At, Countryside.Start.Heading), LaneSpots.Nearest(both, with, Kei, new((float)x, (float)y)));
        void Same(double x, double y) => Assert.Equal(LaneSpots.Nearest(before, without, Kei, new((float)x, (float)y)), LaneSpots.Nearest(both, with, Kei, new((float)x, (float)y)));
        foreach (var hub in before.Hubs)
            for (double x = hub.Bounds.X0; x <= hub.Bounds.X1; x += 71)
                for (double y = hub.Bounds.Y0; y <= hub.Bounds.Y1; y += 71) Same(x, y);
        foreach (var f in before.Freeways)
            for (double s = 0; s < f.Line.Length; s += 170)
                foreach (int off in new[] { -150, 0, 150 }) { var (x, y) = f.Line.At(s, off); Same(x, y); }
        // and the car stands on the ground there
        var car = new Car(Kei, Ground, Rules);
        car.Place(Countryside.Start.Position + Place.At, Countryside.Start.Heading);
        Assert.Equal(Place.Height(Countryside.Start.Position) + (float)City.Hubs[^1].Rise, car.Latest.Height, .1f);
    }
}
