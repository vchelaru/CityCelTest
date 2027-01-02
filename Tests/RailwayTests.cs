using System.Numerics;
using CarPhysics;
using CityCelTest;
using CityGen;
using Traffic;
using Xunit;

/// <summary>A railway past a station, and the streets that run over it.</summary>
public class RailwayTests
{
    /// <summary>A straight street and one that bends, both over the rails.</summary>
    const string Streets = "hub Eki 駅 at 0,0\nroad Hon main -60,0 -> 260,0\nroad Tate street 40,0 -> 40,-130\nroad Mage street 160,0 -> 163,-40 -> 180,-80 -> 170,-130\nroad Ura street 40,-130 -> 170,-130\n";
    const string Rails = "railway -60,-50 -> station -> 260,-50";
    static readonly Region Region = RegionBuilder.Build(RegionPlan.Parse(Streets + "landmark station on Hon at 100 south\n" + Rails));
    static readonly Layout Town = Region.Hubs[0];
    static readonly World Ground = new(Region);

    [Fact]
    public void Streets_that_meet_the_rails_get_a_level_crossing()
    {
        Assert.Empty(PlanCheck.Run(Streets + "landmark station on Hon at 100 south\n" + Rails, null, out _));
        Assert.Equal(["Mage", "Tate"], Town.LevelCrossings.Select(c => c.Road.Name).Order());
        foreach (var s in Town.Sections.Where(s => s.Title.StartsWith("level crossing")))
            Assert.Equal((2, 2), (s.Pieces.Count(p => p.Name == "railsignal"), s.Pieces.Count(p => p.Name == "railgate")));
        Assert.DoesNotContain(Town.Pieces, p => p.Name is "track" or "train");
    }

    /// <summary>A landmark line can name a larger station. It stands on the same land, before the same rails, and nothing of the small one is left.</summary>
    [Fact]
    public void A_large_station_takes_the_place_of_the_small_one()
    {
        string large = Streets + "landmark station on Hon at 100 south = mainstation\n" + Rails;
        Assert.Empty(PlanCheck.Run(large, null, out _));
        var town = RegionBuilder.Build(RegionPlan.Parse(large)).Hubs[0];
        Assert.Single(town.Pieces, p => p.Name == "mainstation");
        Assert.DoesNotContain(town.Pieces, p => p.Name == "station");
        Assert.Equal(Town.Railways.Single().Stop, town.Railways.Single().Stop);
        Assert.Contains(PlanCheck.Run(large.Replace("mainstation", "depato"), null, out _), m => m.Message.Contains("the rails lie behind it"));
    }

    /// <summary>It stands behind the station when the drive begins, goes away over the rails, and comes again. At the ends of the rails it is not seen to come or go in the middle of the town.</summary>
    [Fact]
    public void A_train_comes_stops_at_the_station_and_goes_on()
    {
        var way = Town.Railways.Single();
        var bed = new GroundMap(Town);
        var trip = way.Times;
        Assert.True(way.Stop is { } stop && Math.Abs(way.Line.At(stop.V, 0).X - 100) < 12);
        double stood = 0, gone = 0;
        for (double t = 0; t < trip.Period; t += .1)
        {
            var cars = Enumerable.Range(0, Timetable.Cars).Select(i => trip.Car(i, t)).ToArray();
            if (cars.All(c => c == null)) gone += .1;
            if (cars.All(c => c?.Speed == 0)) stood += .1;
            for (int i = 0; i < cars.Length; i++)
                if (cars[i] is { } here)
                {
                    foreach (double e in new[] { -1, 1 }) Assert.True(bed.IsBed(here.X + e * here.WayX * 4.4, here.Y + e * here.WayY * 4.4));
                    if (i > 0 && cars[i - 1] is { } before) Assert.InRange(Math.Sqrt(Math.Pow(here.X - before.X, 2) + Math.Pow(here.Y - before.Y, 2)), 14, 14.6);
                    // it never jumps, except where the rails end
                    if (trip.Car(i, t + .1) is { } next) Assert.InRange((next.X - here.X) * here.WayX + (next.Y - here.Y) * here.WayY, -.001, 1.41);
                    else Assert.True(way.Line.Locate(here.X, here.Y, out double v, out _) && Math.Min(v - way.Line.A, way.Line.B - v) < Timetable.Half + 1.5);
                }
            if (cars[0] is { } now && trip.Car(0, t + trip.Period) is { } again) Assert.InRange(Math.Abs(now.X - again.X) + Math.Abs(now.Y - again.Y), 0, .001);
        }
        Assert.All(Enumerable.Range(0, Timetable.Cars), i => Assert.Equal(0, trip.Car(i, 0)?.Speed));
        Assert.InRange(stood, 15, 25);
        Assert.InRange(gone, 50, 70);
    }

    /// <summary>First the lamps, then the barriers, and both long before the train. They open once it has passed.</summary>
    [Fact]
    public void Barriers_are_down_while_the_train_is_on_a_crossing()
    {
        var way = Town.Railways.Single();
        for (int i = 0; i < way.Crossings.Count; i++)
        {
            var c = way.Crossings[i];
            double since = 0, open = 0;                              // s that the barrier has been down
            bool passed = false;
            var lamps = new HashSet<int>();
            Assert.Equal(4, way.Posts.Count(p => p.Crossing == i));
            // from a moment when it is open
            double begin = Enumerable.Range(0, 1000).Select(n => n * .1).First(t => way.Times.At(i, t) == default);
            for (double t = begin; t < begin + way.Times.Period; t += .1)
            {
                var now = way.Times.At(i, t);
                since = now.Down == 1 ? since + .1 : 0;
                if (now.Lit > 0) lamps.Add(now.Lit);
                if (now == default) open += .1;
                if (now.Down > 0 && !passed) Assert.Equal(2, lamps.Count);
                bool on = Enumerable.Range(0, Timetable.Cars).Any(n => way.Times.Car(n, t) is { } car && c.Road.Locate(car.X, car.Y, out double u, out double off) && Math.Abs(off) < c.Road.Half + 7 && Math.Abs(u - c.U) < 3);
                if (on) Assert.True(since > (passed ? 0 : 4), $"{c.Road.Name}: the barrier is down for {since:0.0} s when the train comes at {t:0.0} s");
                passed |= on;
            }
            Assert.True(passed);
            Assert.True(open > 30, $"{c.Road.Name} is open for {open:0} s");
        }
    }

    [Theory]
    [InlineData("landmark shrine on Hon at 100 south\n" + Rails, "this hub has none")]
    [InlineData("landmark station on Hon at 100 south\nrailway 60,-120 -> station -> 270,-50", "bends too tightly")]
    [InlineData("railway 20,-20 -> 60,-110", "at an angle of 24 degrees")]
    [InlineData("railway -60,-8 -> 100,-14 -> 270,-20", "from where Hon meets it")]
    [InlineData("railway -60,-60 -> 45,-60", "the railway ends on Tate")]
    [InlineData("road Oku street 100,0 -> 100,-60\nrailway -60,-60 -> 270,-60", "Oku ends on the railway")]
    [InlineData("railway -60,-9 -> 30,-9", "too close beside Hon")]
    [InlineData("railway -900,-60 -> 270,-60", "leaves the town")]
    [InlineData("heights x 0 200\nheights y -130 0 0\nheights y 0 0 0\nrailway -20,-60 -> 220,-60", "only runs on level ground")]
    public void Check_says_plainly_where_rails_cannot_run(string lines, string says)
    {
        var mistakes = PlanCheck.Run(Streets + lines, null, out _);
        Assert.True(mistakes.Any(m => m.Message.Contains(says)), string.Join("\n", mistakes.Select(m => m.Message)));
    }

    /// <summary>Both ways over both crossings in a lane at 40 km/h, on the wheels all the time and past every post.</summary>
    [Fact]
    public void A_car_drives_over_the_rails_without_a_bump()
    {
        foreach (var c in Town.LevelCrossings)
            foreach (int way in new[] { -1, 1 })
            {
                var car = new Car(TinyTown.Read("kei"), Ground, TinyTown.Rules);
                float lane = (float)(c.Road.Vertical ? way : -way) * 1.6f;
                Vector2 Spot(double u) { var (x, y) = c.Road.At(u, lane); return new((float)x, (float)y); }
                double at = c.U - way * 14;
                var ahead = Spot(at + way) - Spot(at);
                car.Place(Spot(at), MathF.Atan2(ahead.Y, ahead.X), 0);
                for (int i = 0; i < 120 * 6 && way * (at - c.U) < 14; i++)
                {
                    c.Road.Locate(car.Latest.InWorld.X, car.Latest.InWorld.Y, out at, out _);
                    var to = Spot(at + way * 6) - car.Latest.InWorld;
                    float turn = MathF.IEEERemainder(MathF.Atan2(to.Y, to.X) - car.Latest.Heading, MathF.Tau);
                    car.Advance(new(car.Latest.Speed < 11.1f ? 1 : 0, Math.Clamp(turn * 2, -1, 1)), Car.Step);
                    Assert.InRange(car.Latest.Height, -.03f, .03f);
                    Assert.Equal(0, car.Knocked);
                }
                Assert.True(way * (at - c.U) >= 14, $"{c.Road.Name}: stood {at - c.U:0.0} m from the rails");
            }
    }

    /// <summary>Whoever drives into a post on the sidewalk is stopped by it, and nothing solid reaches over the street.</summary>
    [Fact]
    public void Posts_are_solid_where_they_stand()
    {
        foreach (var post in Town.Pieces.Where(p => p.Name is "railsignal" or "railgate"))
        {
            var solid = post.Solids().Single().Around;
            Assert.NotEqual(Vector2.Zero, Ground.PushOut(new((float)(solid.X0 + solid.X1) / 2, (float)(solid.Y0 + solid.Y1) / 2), .3f));
        }
        foreach (var c in Town.LevelCrossings)
            for (double u = c.U - 12; u <= c.U + 12; u += .5)
                for (double off = .3 - c.Road.Half; off < c.Road.Half; off += .4)
                {
                    var (x, y) = c.Road.At(u, off);
                    Assert.Equal(Vector2.Zero, Ground.PushOut(new((float)x, (float)y), .2f));
                }
    }

    [Fact]
    public void Nothing_is_built_painted_or_parked_on_the_rails()
    {
        var rails = Town.Strips.Where(s => s.Kind is "ballast" or "deck").SelectMany(s => s.Plots()).ToArray();
        Assert.All(Town.Pieces, p => Assert.DoesNotContain(p.Solids(), s => rails.Any(r => r.Overlaps(s, .05))));
        foreach (var kind in new[] { "line", "dash" }) Assert.DoesNotContain(Town.Lands(kind), m => rails.Any(r => r.Overlaps(m, .01)));
    }

    /// <summary>With the street alone the traffic has a parking space at that place.</summary>
    [Theory]
    [InlineData("", true)]
    [InlineData("\nrailway 0,-63 -> 200,-63", false)]
    public void Traffic_does_not_park_on_a_crossing(string rails, bool parks)
    {
        var region = RegionBuilder.Build(RegionPlan.Parse("hub A A at 0,0\nroad Hon main 0,0 -> 200,0\nroad Tate street 40,0 -> 40,-130\nroad Yoko street 160,0 -> 160,-130\nroad Ura street 40,-130 -> 160,-130" + rails));
        var lanes = new RoadMap(region).Hub(0);
        Assert.NotEmpty(lanes.Spaces);
        Assert.Equal(parks, lanes.Spaces.Any(s => s.In.At(s.In.Length) is var p && Math.Abs(s.In.X + p.X - 40) < 6 && Math.Abs(s.In.Y + p.Y + 63) < 7));
    }

    /// <summary>The bed is as low as the road, where it crosses the sidewalks too, so that nothing steps up beside the rails.</summary>
    [Fact]
    public void The_whole_bed_lies_as_low_as_the_road()
    {
        foreach (var bed in Town.Strips.Where(s => s.Kind is "ballast" or "deck").SelectMany(s => s.Plots()).Select(p => p.Around))
            Assert.Equal(0, Ground.GroundAt(new((float)(bed.X0 + bed.X1) / 2, (float)(bed.Y0 + bed.Y1) / 2), 1).Height);
    }

    [Fact]
    public void Traffic_drives_over_the_rails()
    {
        var run = new TrafficRun(Region, Ground, TinyTown.Settings(12, 1), 100, -60);
        var over = new HashSet<string>();
        run.Run(240, _ => { foreach (var c in run.Cars.All) if (Town.LevelCrossings.Find(o => o.Road.At(o.U, 0) is var (x, y) && Math.Abs(x - c.X) + Math.Abs(y - c.Y) < 3) is { } on) over.Add(on.Road.Name); });
        Assert.Equal(2, over.Count);
        Assert.Empty(run.Off);
        Assert.Empty(run.Stands);
        Assert.Equal(0, run.Hits);
    }

    /// <summary>With a freeway the town is closed all around. Its railings stand beside the rails and behind their ends, and a car on the bed can't leave either.</summary>
    [Fact]
    public void Railings_of_a_town_with_a_freeway_leave_the_rails_free()
    {
        var region = RegionBuilder.Build(RegionPlan.Parse(Streets + "landmark station on Hon at 100 south\n" + Rails + "\nhub B B at 1500,0\nroad S main 0,0 -> 100,0\nroad T street 50,0 -> 50,60\nfreeway F F Eki.Hon east -> B.S west"));
        var town = region.Hubs[0];
        var bed = town.Lands("ballast", "deck").ToArray();
        Assert.Contains(town.Fences, f => f.Shut);
        Assert.Empty(town.Fences.Where(f => Enumerable.Range(0, 41).Any(k => Array.Exists(bed, b => b.Contains(f.X0 + (f.X1 - f.X0) * k / 40, f.Y0 + (f.Y1 - f.Y0) * k / 40)))));
        Assert.Empty(CityChecks.Escapes(region, new(region)));
    }

    /// <summary>Traffic waits for the train at the line, and nobody stops on the rails: not in a queue either, and not for the lights right behind them.</summary>
    [Theory]
    [InlineData("landmark station on Hon at 100 south\n" + Rails, 9, 400, 20)]
    [InlineData("railway -60,-16.1 -> 260,-16.1", 9, 400, 20)]                       // too close to Hon for a car between them
    [InlineData("the real town", 70, 260, 30)]
    public void No_car_is_on_a_crossing_while_the_train_is(string rails, int cars, int seconds, int least)
    {
        var region = rails == "the real town" ? RegionTests.Region : RegionBuilder.Build(RegionPlan.Parse(Streets + rails));
        var way = region.Hubs[0].Railways.Single();
        var (hub, first) = (region.Plan.Hubs[0], way.Crossings[way.Crossings.Count / 2]);
        var middle = first.Road.At(first.U, 0);
        var run = new TrafficRun(region, new World(region), TinyTown.Settings(cars, 1), hub.X + middle.X, hub.Y + middle.Y);
        int waited = 0, over = 0, step = 0;
        var on = new bool[run.Cars.All.Count];
        // the trains of the line over the land that goes through the town, or else the town's own
        var through = region.Rails.Find(r => r.Times != null && r.Towns.Exists(t => t.Hub == 0))?.Times;
        IEnumerable<(double X, double Y, double Half)> Trains(double now) => through == null
            ? Enumerable.Range(0, Timetable.Cars).Select(i => way.Times.Car(i, now)).Where(t => t != null).Select(t => (t!.Value.X, t.Value.Y, Timetable.Half))
            : through.Trains.SelectMany((t, n) => t.Kind.Cars.Select((c, i) => through.Car(n, i, now) is var p ? (p.X - hub.X, p.Y - hub.Y, c.Half) : default));
        run.Run(seconds, now =>
        {
            if (step++ % 8 != 0) return;
            foreach (var c in run.Cars.All.Where(c => c.Doing == Doing.Driving))
            {
                if (c.Why == "waits for a train") waited++;
                bool was = on[c.Number];
                on[c.Number] = false;
                for (float d = c.Kind.Tail; d <= c.Kind.Nose; d += .3f)
                {
                    double x = c.X + d * MathF.Cos(c.Heading) - hub.X, y = c.Y + d * MathF.Sin(c.Heading) - hub.Y;
                    if (!way.Line.Locate(x, y, out double v, out double off) || Math.Abs(off) > 2.9) continue;      // up to the barriers
                    on[c.Number] = true;
                    Assert.True(c.Speed > .3f, $"car {c.Number} stands on the rails at {x:0},{y:0} after {now:0} s: {c.Why}");
                    foreach (var t in Trains(now))
                        Assert.False(way.Line.Locate(t.X, t.Y, out double at, out double aside) && Math.Abs(aside) < 2 && Math.Abs(at - v) < t.Half + 1, $"car {c.Number} is where the train is, after {now:0} s");
                }
                if (on[c.Number] && !was) over++;
            }
        });
        Assert.True(waited > 0 && over > least, $"{over} cars drove over the rails");
        Assert.Empty(run.Red);
        Assert.Empty(run.Off);
        Assert.Empty(run.Touched);
        Assert.Empty(run.Stands);
    }

    // ------------------------------------------------------------ the car that is driven
    /// <summary>It stands in its lane of Tate, before the rails or on them (u: from their middle, towards the south), and may go on when `goes` says so.</summary>
    static DriveRun Drive(string folder, double u, float seconds, Func<double, float> gas)
    {
        var c = Town.LevelCrossings.Single(o => o.Road.Name == "Tate");
        var traffic = System.Text.RegularExpressions.Regex.Replace(Recording.Read("traffic.txt"), @"(?m)^cars(\s+)\S+", "cars${1}1");
        var run = new DriveRun(folder, _ => Ground);
        var at = new Vector2((float)c.Road.At(c.U, 0).X - 1.6f, (float)(c.Road.At(c.U, 0).Y - u));
        run.Begin([("handling.txt", Recording.Read("handling.txt")), ("cars/kei.txt", Recording.Read("cars", "kei.txt"))], [("city.txt", Streets)],
            Things.InGame(new(5000, 5000), 0, TrafficSettings.Parse(traffic), TrainBodies.Bodies), traffic, at, -MathF.PI / 2, _ => 0);
        for (int i = 0; i < seconds * 120; i++) run.Go(new(gas(i * Car.Step), 0));
        return run;
    }

    static double When(Func<Warning, bool> so, double after = 0)
    {
        var way = Town.Railways.Single();
        int tate = way.Crossings.ToList().FindIndex(c => c.Road.Name == "Tate");
        for (double t = after; t < after + way.Times.Period; t += .05) if (so(way.Times.At(tate, t))) return t;
        throw new InvalidOperationException("never");
    }

    [Fact]
    public void A_closed_barrier_stops_the_car_and_an_open_one_does_not()
    {
        var folder = Directory.CreateTempSubdirectory("barrier").FullName;
        double down = When(w => w.Down >= 1), up = When(w => w.Down <= 0, down);
        double y = Town.LevelCrossings.Single(o => o.Road.Name == "Tate") is var c ? c.Road.At(c.U, 0).Y : 0;
        using var run = Drive(Path.Combine(folder, "1"), -14, (float)up + 6, t => t > down && t < down + 5 || t > up ? 1 : 0);
        var before = run.Steps[(int)((up - 5) * 120)];
        Assert.InRange(before.InWorld.Y, y + 2, y + 10);                    // it drove against the barrier and is still before it
        Assert.True(run.Steps.Skip((int)(down * 120)).Take(600).Max(s => s.Motion.Velocity.Length()) > 2);
        Assert.True(run.Steps[^1].InWorld.Y < y - 5, $"still at {run.Steps[^1].InWorld}");
        Assert.All(run.Steps, s => Assert.InRange(s.Height, -.1f, .1f));
        run.Dispose();
        Assert.Equal(run.Steps, Session.Read(run.Path).Replay(_ => Ground));
        Directory.Delete(folder, true);
    }

    /// <summary>u: how far from the middle of the rails it stands. At 3 only its tail is on them.</summary>
    [Theory]
    [InlineData(-2.5)]
    [InlineData(0)]
    [InlineData(3)]
    public void The_train_pushes_a_car_that_stands_on_the_rails_out_of_its_way(double u)
    {
        var folder = Directory.CreateTempSubdirectory("train").FullName;
        double up = When(w => w.Down <= 0, When(w => w.Down >= 1));
        using var run = Drive(Path.Combine(folder, "1"), u, (float)up + 3, _ => 0);
        var way = Town.Railways.Single();
        float hit = run.Steps.Max(s => s.Motion.Velocity.Length());
        Assert.InRange(hit, 2, 25);
        for (int i = 0; i < Timetable.Cars; i++)
            for (int n = 0; n < run.Steps.Count; n += 10)
                if (way.Times.Car(i, n * Car.Step) is { } t)
                {
                    var to = run.Steps[n].InWorld - new Vector2((float)t.X, (float)t.Y);
                    Vector2 along = new((float)t.WayX, (float)t.WayY);
                    Assert.False(Math.Abs(Vector2.Dot(to, along)) < Timetable.Half - 1 && Math.Abs(to.X * along.Y - to.Y * along.X) < 1, $"the car is inside the train after {n * Car.Step:0.0} s");
                }
        Directory.Delete(folder, true);
    }

    /// <summary>The barrier in front of it is down, but it stops only those that come from outside.</summary>
    [Fact]
    public void A_car_between_the_barriers_gets_out()
    {
        var folder = Directory.CreateTempSubdirectory("between").FullName;
        double down = When(w => w.Down >= 1);
        using var run = Drive(Path.Combine(folder, "1"), 0, (float)down + 3, t => t > down ? 1 : 0);
        Assert.Equal(run.Steps[0].InWorld.Y, run.Steps[(int)(down * 120) - 1].InWorld.Y, .01f);
        Assert.True(run.Steps[0].InWorld.Y - run.Steps[^1].InWorld.Y > 6);
        Directory.Delete(folder, true);
    }

    /// <summary>Whoever is past the line of one barrier, but came when it was down, doesn't drive through it from there. The rails cross this street aslant, so its two barriers are not beside each other.</summary>
    [Fact]
    public void A_closed_barrier_stays_solid_for_a_car_that_came_later()
    {
        var things = new Movables(TrainBodies.Bodies, Things.Kinds);
        var trains = new TrainBodies(things);
        trains.Use(TrainBodies.Of(Region));
        var c = Town.LevelCrossings.Single(o => o.Road.Name == "Tate");
        var (x, y) = c.Road.At(c.U, 0);
        int Solid(double at, double seconds)
        {
            trains.Move(seconds, x, at);
            return Enumerable.Range(0, things.Count).Count(i => things.Kind(i) == TrainBodies.Barrier && things.Place(i, default).At.Z > -1);
        }
        double open = When(w => w.Lit == 0 && w.Down <= 0), down = When(w => w.Down >= 1, open), up = When(w => w.Down <= 0, down);
        Assert.Equal(0, Solid(y + 20, open));
        Assert.Equal(2, Solid(y + 20, down));                                   // those that it comes to
        Assert.Equal(2, Solid(y, down + .1));
        Assert.Equal(0, Solid(y, up));
        Assert.Equal(0, Solid(y, down + Town.Railways.Single().Times.Period));                               // the next time it stood on the rails before
    }

    /// <summary>A thing that somebody left on the rails sleeps until the train comes, and then flies away from it.</summary>
    [Fact]
    public void The_train_pushes_things_that_lie_on_the_rails_out_of_its_way()
    {
        var way = Town.Railways.Single();
        var on = way.Crossings[0].Road.At(way.Crossings[0].U, 0);
        var at = new Vector2((float)on.X, (float)on.Y);
        var things = new Movables([.. TrainBodies.Bodies, new Placed("barrel", at, 0, 0)], Things.Kinds);
        var trains = new TrainBodies(things);
        trains.Use(TrainBodies.Of(Region));
        var origin = Car.Near(at);
        for (int i = 0; i < 120 * way.Times.Period; i++)
        {
            things.Step((float)Car.Step, Ground.From(origin), origin);
            trains.Move(i * Car.Step, at.X, at.Y);
        }
        var lies = things.Place(things.Count - 1, default).At;
        Assert.InRange(Vector2.Distance(new(lies.X, lies.Y), at), 4, 200);
        Assert.InRange(lies.Z, -.5f, 2);
    }

    /// <summary>A town further out in the land has its crossings there too.</summary>
    [Fact]
    public void Rails_move_with_their_town()
    {
        var there = RegionBuilder.Build(RegionPlan.Parse((Streets + "landmark station on Hon at 100 south\n" + Rails).Replace("at 0,0", "at 5000,-3000")));
        var (x, y) = Town.LevelCrossings[0].Road.At(Town.LevelCrossings[0].U, 0);
        var g = new World(there).GroundAt(new((float)x + 5000, (float)y - 3000 + 6), 1);
        Assert.True(new GroundMap(there.Hubs[0]).IsBed(x + 5000, y - 3000));
        Assert.True(g.Height < .2f);
    }
}
