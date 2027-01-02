using System.Numerics;
using CarPhysics;
using CityCelTest;
using CityGen;
using Traffic;
using Xunit;

/// <summary>Where roads over the land run over the rails of a railway, in crossing_world.txt: one over two tracks and one over a single one.</summary>
public class RoadCrossingTests
{
    static string Text(string file) => File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "..", "..", "..", "..", "Tests", file));
    static Region Build(string land) => PlanCheck.Run(Text("crossing_world.txt"), null, out var region, land: new Landscape(new Land(land))) is { Count: 0 } && region != null ? region : throw new InvalidOperationException("crossing_world.txt has mistakes");
    static readonly Lazy<Region> World = new(() => Build(Text("crossing_world_land.txt")));
    static RailLine Line => World.Value.Rails.Single();

    /// <summary>What "citycli check" says of things in the way of cars: nothing.</summary>
    [Fact]
    public void Nothing_of_a_crossing_stands_on_the_road() => Assert.Empty(CityChecks.OnRoads(World.Value));

    /// <summary>A line that is told to cross on a bridge or in a tunnel does not meet the road at its level.</summary>
    [Theory]
    [InlineData("bridge", "over"), InlineData("tunnel", "under")]
    public void The_word_for_the_way_decides_how_a_road_is_met(string word, string how)
    {
        string plan = Text("crossing_world.txt");
        plan = plan[..plan.IndexOf("rails Sen")] + $"rails Sen 線 freight 700,-700 -> {word} 700,1500\n";
        PlanCheck.Run(plan, null, out var region, land: new Landscape(new Land(Text("crossing_world_land.txt"))));
        Assert.True(region != null, plan);
        Assert.All(region!.Rails.Single().Meets, m => Assert.Equal(how, m.How));
    }

    /// <summary>With the side of the road that the driver has to their left, seen from the lamps: they stand there, and the barriers together close the whole road.</summary>
    [Fact]
    public void Lamps_and_barriers_stand_on_both_sides_of_the_rails()
    {
        Assert.Equal(["Hata", "Hara"], Line.Crossings.Select(c => c.Meet.Road.Plan.Name));
        Assert.Equal([2, 1], Line.Crossings.Select(c => Line.Aside(c.Meet.S) > 0 ? 2 : 1));
        foreach (var c in Line.Crossings)
        {
            var road = c.Meet.Road;
            Assert.Equal(["railgate", "railgate", "railsignal", "railsignal"], c.Posts.Select(p => p.Name).Order());
            foreach (var p in c.Posts)
            {
                Assert.True(road.Line.Locate(p.X, p.Y, out double s, out double off));
                Assert.True(Line.Line.Locate(p.X, p.Y, out double at, out double beside));
                Assert.InRange(Math.Abs(off) - road.HalfAt(s), .2, 1.2);
                Assert.InRange(Math.Abs(beside) - Line.Bed.HalfAt(at), .5, 2);
                // who drives toward the rails has the lamps on the left
                int drives = Math.Sign(c.Meet.At - s);
                Assert.Equal(p.Name == "railsignal" ? drives : -drives, Math.Sign(off));
                // its barrier ends in the middle of the road
                var (x, y) = Piece.Rotate(p.Name == "railsignal" ? 3.8 : -3.42, 0, p.Turn);
                Assert.True(road.Line.Locate(p.X + x, p.Y + y, out _, out double ends) && Math.Abs(ends) < .87, $"{p.Name} ends {ends:0.00} m from the middle of a road of {2 * road.HalfAt(s):0.0} m");
                Assert.InRange(p.Base!.Value - road.Z(s), -.3, .3);
            }
            var section = World.Value.Land.Sections.Single(s => s.Pieces.Contains(c.Posts[0]));
            Assert.Equal(4, section.Pieces.Count(p => p.Name == "railfence"));
            Assert.Equal(2, section.Strips.Count(s => s.Kind == "line"));
        }
    }

    /// <summary>As the standard has it: 35 s of warning, and for the last 20 of them nobody can drive in. The barrier on the driver's left is the first.</summary>
    [Fact]
    public void It_is_shut_from_long_before_each_train_until_it_has_passed()
    {
        var times = Line.Times!;
        const double step = .25;
        for (int n = 0; n < Line.Crossings.Count; n++)
        {
            var c = Line.Crossings[n];
            double lit = 0, down = 0, open = 0, left = 0;
            int trains = 0;
            bool was = false;
            for (double t = -times.Period / 2; t < times.Period; t += step)
            {
                var now = Line.Warns.At(n, t);
                (lit, down) = (now.Lit > 0 ? lit + step : 0, now.Down == 1 ? down + step : 0);
                Assert.True(now.Left >= now.Down);
                if (now.Left == 1 && now.Down < 1) left += step;
                if (now == default) open += step;
                bool on = Enumerable.Range(0, times.Trains.Count).Any(k => Enumerable.Range(0, times.Trains[k].Kind.Cars.Length).Any(i =>
                    times.Car(k, i, t) is var car && c.Meet.Road.Line.Locate(car.X, car.Y, out double at, out double off) && Math.Abs(at - c.Meet.At) < 5 && Math.Abs(off) < c.Meet.Road.Half + times.Trains[k].Kind.Cars[i].Half));
                if (on && t > 0) Assert.True(now is { Down: 1, Lit: > 0 }, $"{c.Meet.Road.Plan.Name} at {t:0.0} s: {now}");
                if (on && !was && t > 0) { trains++; Assert.True(lit >= 34.5 && down >= 19.5, $"{c.Meet.Road.Plan.Name} at {t:0.0} s: {lit:0.0} s of lamps, {down:0.0} s of barriers"); }
                was = on;
            }
            // two trains, each there and back
            Assert.InRange(trains, 2, 4);
            Assert.True(left > 3);
            Assert.InRange(open / (1.5 * times.Period), .5, .95);
        }
    }

    /// <summary>They wait at the line, also where two trains come after each other, and nobody stops on the rails.</summary>
    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    public void Traffic_waits_for_the_train_and_then_drives_on(int number)
    {
        var (c, times) = (Line.Crossings[number], Line.Times!);
        var (x, y) = c.Meet.Road.Line.At(c.Meet.At);
        var run = new TrafficRun(World.Value, new World(World.Value), TinyTown.Settings(24, 1), x, y);
        int waited = 0, over = 0, step = 0;
        var on = new bool[run.Cars.All.Count];
        run.Run(400, now =>
        {
            if (step++ % 8 != 0) return;
            foreach (var car in run.Cars.All.Where(o => o.Doing == Doing.Driving))
            {
                if (car.Why == "waits for a train") waited++;
                bool was = on[car.Number];
                on[car.Number] = false;
                for (float d = car.Kind.Tail; d <= car.Kind.Nose; d += .3f)
                {
                    double px = car.X + d * MathF.Cos(car.Heading), py = car.Y + d * MathF.Sin(car.Heading);
                    if (!Line.Line.Locate(px, py, out double s, out double off) || Math.Abs(off) > Line.Bed.HalfAt(s) + .7 || Math.Abs(s - c.Meet.S) > 20) continue;
                    on[car.Number] = true;
                    Assert.True(car.Speed > .3f, $"car {car.Number} stands on the rails at {px:0},{py:0} after {now:0} s: {car.Why}");
                    Assert.True(Line.Warns.At(number, now).Down < 1, $"car {car.Number} is on the rails behind closed barriers after {now:0} s");
                }
                if (on[car.Number] && !was) over++;
            }
        });
        Assert.True(waited > 0 && over > 5, $"{over} cars drove over the rails, waited {waited}");
        Assert.Empty(run.Red);
        Assert.Empty(run.Off);
        Assert.Empty(run.Touched);
        Assert.Empty(run.Stands);
    }

    [Fact]
    public void Its_barriers_are_solid_while_they_are_down()
    {
        var things = new Movables([.. TrainBodies.For([World.Value.Plan])], Things.Kinds);
        var bodies = new TrainBodies(things);
        bodies.Use(World.Value);
        var c = Line.Crossings[0];
        int Solid(double t)
        {
            var (x, y) = c.Meet.Road.Line.At(c.Meet.At - 25);
            bodies.Move(t, x, y);
            return Enumerable.Range(0, things.Count).Count(i => things.Kind(i) == TrainBodies.Barrier && things.Place(i, default).At is var at && Math.Abs(at.Z - c.Meet.Road.Z(c.Meet.At)) < 2
                && c.Meet.Road.Line.Locate(at.X, at.Y, out double s, out double off) && Math.Abs(s - c.Meet.At) < 20 && Math.Abs(off) < c.Meet.Road.Half);
        }
        double When(Func<Warning, bool> so) => Enumerable.Range(0, 4000).Select(i => i * .25).First(t => so(Line.Warns.At(0, t)));
        Assert.Equal(0, Solid(When(w => w == default)));
        // those that it comes to, and not the two behind the rails
        Assert.Equal(2, Solid(When(w => w.Down == 1)));
    }

    /// <summary>Both ways over both of them in a lane at 50 km/h, on the wheels all the time.</summary>
    [Fact]
    public void A_car_drives_over_the_rails_of_a_country_road_without_a_bump()
    {
        var ground = new World(World.Value);
        foreach (var c in Line.Crossings)
            foreach (int way in new[] { -1, 1 })
            {
                var road = c.Meet.Road;
                float z = (float)road.Z(c.Meet.At), before = float.NaN;
                for (double s = -15; s <= 15; s += .1)
                    foreach (double wheel in new[] { -.7, .7 })
                    {
                        var (x, y) = road.Line.At(c.Meet.At + s, way * (road.Lane(0, c.Meet.At) + wheel));
                        float height = ground.GroundAt(new((float)x, (float)y), z + 1).Height;
                        Assert.InRange(height - road.Z(c.Meet.At + s), -.03, .03);
                        if (wheel < 0) { if (!float.IsNaN(before)) Assert.InRange(Math.Abs(height - before), 0, .02f); before = height; }
                    }
            }
    }

    /// <summary>The rails lie level. In a road that climbs across them there would be a step, so the line goes over it or under it. Without a hill, and with some of several heights.</summary>
    [Fact]
    public void Only_a_road_that_is_almost_flat_is_crossed_at_grade()
    {
        var seen = new List<(string How, double Climbs)>();
        foreach (int high in new[] { 0, 20, 26, 32, 44, 60 })
        {
            var region = high == 0 ? World.Value : Build(Text("crossing_world_land.txt") + $"\nrange Oka 丘 950,-300,{high},420 950,450,{high},420\n");
            var hata = region.Rails.Single().Meets.Single(m => m.Road.Plan.Name == "Hata");
            seen.Add((hata.How, Enumerable.Range(-25, 50).Max(i => Math.Abs(hata.Road.Z(hata.At + i + 1) - hata.Road.Z(hata.At + i)))));
        }
        string all = string.Join(", ", seen.Select(s => $"{s.How} {s.Climbs * 1000:0}"));
        Assert.True(seen.Exists(s => s.How == "level") && seen.Exists(s => s.How != "level"), all);
        Assert.True(seen.TrueForAll(s => s.How != "level" || s.Climbs < .03), all);
    }
}
